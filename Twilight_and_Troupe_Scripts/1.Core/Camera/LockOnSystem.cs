using System;
using UnityEngine;

/// <summary>
/// 작성자 : 김형진
/// 락온 타깃의 탐색/유지/해제/전환을 전담한다.
/// 락온 상태(IsLockedOn, CurrentTarget)의 소유자는 이 클래스 하나다 -
/// PlayerInputHandler는 버튼 눌림(OnLockOn)과 Look 입력만 발행하고,
/// PlayerController(회전)와 CameraRig(카메라)는 여기서 읽기만 한다.
/// (기존에는 InputHandler가 IsLockOn 토글 상태를 들고 있었지만, 타깃 사망/거리 초과처럼
///  시스템이 강제 해제해야 하는 경우 입력 쪽 상태와 실제 상태가 어긋나는 문제가 있어 소유권을 옮겼다.)
///
/// 락온은 카메라/조준 연출이라 로컬 전용이다 - Mirror 동기화 대상이 아니다.
///
/// 후보는 적뿐 아니라 다운된 아군도 포함한다(ResolveCandidate 참고) - 아군을 부활시키려면
/// 먼저 조준을 걸 수 있어야 한다. 그래서 스캔 레이어(_enemyLayerMask)에도 Player를 같이 넣어야 한다.
/// </summary>
public class LockOnSystem : MonoBehaviour
{
    [Header("References")]
    [SerializeField] private PlayerInputHandler _inputHandler;
    [Tooltip("각도 판정의 기준이 되는 카메라 리그. 화면 중앙에 가까운 적을 우선하기 위해 필요하다.")]
    [SerializeField] private CameraRig _cameraRig;
    [Tooltip("이 락온의 소유 플레이어. 다운된 아군 후보에서 자기 자신을 제외하는 데만 쓴다. 비우면 부모 계층에서 찾는다.")]
    [SerializeField] private PlayerController _ownerPlayer;

    [Header("Target Search")]
    [Tooltip("락온 후보를 찾을 레이어 (적 + 다운된 아군을 걸려면 Player도 포함). PlayerController의 처형 스캔과 같은 레이어를 쓰면 된다.")]
    [SerializeField] private LayerMask _enemyLayerMask;
    [Tooltip("락온 진입이 가능한 최대 거리.")]
    [SerializeField] private float _acquireRange = 15f;
    [Tooltip("락온이 자동 해제되는 거리. 진입 거리보다 커야(히스테리시스) 경계에서 락온이 붙었다 떨어졌다 하지 않는다.")]
    [SerializeField] private float _releaseRange = 20f;
    [Tooltip("카메라 정면 기준 이 각도(도) 안에 있는 대상만 진입 후보로 삼는다 - 화면 밖 옆 적이 잡혀 카메라가 홱 도는 것을 방지.")]
    [SerializeField] private float _maxAcquireAngle = 60f;
    [Tooltip("타깃 선정 점수에서 각도 1도당 페널티 (거리 1m당 페널티는 1로 고정). 클수록 '화면 중앙에 가까운 적' 우선, 작을수록 '가까운 적' 우선.")]
    [SerializeField] private float _anglePenaltyPerDegree = 0.35f;
    [Tooltip("한 번에 스캔 가능한 최대 후보 콜라이더 수 (버퍼 크기 - 처형 스캔과 같은 NonAlloc 패턴).")]
    [SerializeField] private int _maxCandidates = 16;

    [Header("Line of Sight")]
    [Tooltip("시야 차단 판정에 쓸 레이어 (벽/지형만). 적 레이어를 포함하면 적끼리 서로를 가려서 안 된다.")]
    [SerializeField] private LayerMask _occlusionMask;
    [Tooltip("타깃이 가려진 뒤 이 시간(초)까지는 락온을 유지한다 - 기둥 하나 스칠 때마다 풀리면 못 쓴다.")]
    [SerializeField] private float _occlusionGrace = 0.5f;

    [Header("Target Point")]
    [Tooltip("적 루트 트랜스폼은 보통 발밑이라, 카메라가 바라볼 지점을 이만큼 올린다 (가슴 높이).")]
    [SerializeField] private float _targetHeightOffset = 1.2f;

    [Header("Target Switch")]
    [Tooltip("락온 중 Look 입력의 좌우 크기가 이 값을 넘으면 타깃 전환으로 판정 (우스틱 튕기기 / 마우스 플릭).")]
    [SerializeField] private float _switchFlickThreshold = 0.7f;
    [Tooltip("타깃 전환 최소 간격(초) - 스틱 한 번 튕김에 여러 번 넘어가는 것을 방지.")]
    [SerializeField] private float _switchCooldown = 0.3f;

    /// <summary>현재 락온 중인지. CurrentTarget 존재 여부와 항상 일치한다.</summary>
    public bool IsLockedOn => CurrentTarget != null;

    /// <summary>현재 락온 타깃 (적 EnemyController의 트랜스폼). 없으면 null.</summary>
    public Transform CurrentTarget { get; private set; }

    /// <summary>타깃이 바뀔 때(획득/전환/해제) 알린다. 해제 시 null이 넘어온다 - UI 마커 등이 구독.</summary>
    public event Action<Transform> OnTargetChanged;

    private Collider[] _candidateBuffer;
    // CurrentTarget이 적일 때만 값이 있다(아군이면 null). SetTarget에서 한 번만 찾아 캐싱한다 -
    // ValidateCurrentTarget이 매 프레임 도는데 거기서 매번 GetComponent를 다시 하면 낭비다.
    private EnemyController _currentTargetEnemy;
    // CurrentTarget이 다운된 아군일 때만 값이 있다(적이면 null). 캐싱 이유는 위와 같다.
    private PlayerController _currentTargetPlayer;
    private float _occludedTime;      // 현재 타깃이 연속으로 가려져 있던 시간
    private float _lastSwitchTime;
    private Vector2 _lookInput;
    private bool _switchInputHeld;    // 플릭 1회당 1전환 - 스틱을 계속 기울이고 있어도 연속 전환되지 않게.

    private void Awake()
    {
        if (_inputHandler == null) _inputHandler = GetComponent<PlayerInputHandler>();
        if (_ownerPlayer == null) _ownerPlayer = GetComponentInParent<PlayerController>();
        _candidateBuffer = new Collider[_maxCandidates];

        if (_occlusionMask == 0)
            Debug.LogWarning($"[{gameObject.name}] LockOnSystem의 OcclusionMask가 비어 있습니다 - 시야 차단 해제가 동작하지 않습니다. 벽/지형 레이어를 지정하세요.", this);

        // 못 찾아도 치명적이지 않다(다운된 아군 후보에서 자기 제외가 안 될 뿐) - 그래도 조용히 넘어가면
        // "왜 내 캐릭터가 락온 후보로 잡히지" 같은 증상의 원인을 찾기 어려우므로 알린다.
        if (_ownerPlayer == null)
            Debug.LogWarning($"[{gameObject.name}] LockOnSystem이 소유 PlayerController를 찾지 못했습니다 - 다운된 아군 락온 시 자기 자신이 후보에 섞일 수 있습니다.", this);
    }

    private void OnEnable()
    {
        _inputHandler.OnLockOn += HandleLockOnPressed;
        _inputHandler.OnLook += HandleLook;
    }

    private void OnDisable()
    {
        _inputHandler.OnLockOn -= HandleLockOnPressed;
        _inputHandler.OnLook -= HandleLook;
    }

    private void Update()
    {
        if (!IsLockedOn) return;

        ValidateCurrentTarget();
        if (!IsLockedOn) return; // 위에서 해제됐으면 전환 처리도 스킵.

        HandleSwitchInput();
    }

    /// <summary>현재 타깃의 조준점(가슴 높이). 락온 중이 아닐 때 호출하면 안 된다.</summary>
    public Vector3 GetTargetPoint() => GetTargetPoint(CurrentTarget);

    private Vector3 GetTargetPoint(Transform target) => target.position + Vector3.up * _targetHeightOffset;

    // ─────────────────────────────────────────────
    // 입력
    // ─────────────────────────────────────────────

    private void HandleLockOnPressed()
    {
        if (IsLockedOn)
        {
            SetTarget(null); // 토글 해제.
            return;
        }

        // 쓰러진 동안에는 새로 걸지 못하게 막는다. ValidateCurrentTarget이 해제는 하지만,
        // 이 입력은 PlayerController의 행동 잠금(IsActionInputLocked)을 거치지 않고 직접 들어오므로
        // 막지 않으면 다운된 채로 다시 조준을 걸 수 있다.
        if (_ownerPlayer != null && (_ownerPlayer.IsIncapacitated || _ownerPlayer.IsReviving)) return;

        Transform best = FindBestTarget();
        if (best != null) SetTarget(best);
        // 후보가 없으면 아무 일도 안 일어난다. (TODO: 소울라이크 표준은 빈 토글 시 카메라를 캐릭터 정면으로 리센터 - CameraRig에 리센터 기능이 생기면 여기서 호출.)
    }

    private void HandleLook(Vector2 input) => _lookInput = input;

    /// <summary>락온 중 Look 입력을 좌우로 튕기면 그 방향의 이웃 타깃으로 전환한다.</summary>
    private void HandleSwitchInput()
    {
        float x = _lookInput.x;

        if (Mathf.Abs(x) < _switchFlickThreshold)
        {
            _switchInputHeld = false; // 스틱이 중립으로 돌아와야 다음 플릭을 받는다.
            return;
        }

        if (_switchInputHeld) return;
        if (Time.time - _lastSwitchTime < _switchCooldown) return;

        Transform next = FindSwitchTarget(Mathf.Sign(x));
        if (next != null)
        {
            SetTarget(next);
            _lastSwitchTime = Time.time;
        }
        _switchInputHeld = true; // 전환 실패(그쪽에 적 없음)여도 플릭은 소비 - 스틱을 계속 기울인 채 적이 나타나는 순간 갑자기 전환되는 것을 방지.
    }

    // ─────────────────────────────────────────────
    // 유지 / 해제
    // ─────────────────────────────────────────────

    private void ValidateCurrentTarget()
    {
        // 내가 쓰러지면(다운/사망) 락온을 놓는다. 조준을 유지하면 카메라가 타깃을 계속 붙잡고,
        // PlayerController의 회전도 락온을 따라 돌아 쓰러진 채로 몸이 도는 그림이 된다.
        // 부활 모션 중(IsReviving)까지 묶어서 보는 이유는, 일어나는 도중에 조준이 되살아나면
        // 그 사이 카메라가 홱 돌아가기 때문이다 - 다시 걸고 싶으면 일어난 뒤 직접 누르면 된다.
        if (_ownerPlayer != null && (_ownerPlayer.IsIncapacitated || _ownerPlayer.IsReviving))
        {
            SetTarget(null);
            return;
        }

        // 파괴(유니티 null) 또는 풀 반환(비활성화) 감지.
        // TODO: EnemyController에 사망/풀 반환 이벤트가 생기면 폴링 대신 구독으로 교체할 것
        //       (IsDead 풀 재사용 P0 건과 같은 뿌리 - 이벤트 없이는 재사용된 "다른 적"을 그대로 락온하는 버그 가능성이 남는다).
        if (CurrentTarget == null || !CurrentTarget.gameObject.activeInHierarchy)
        {
            SetTarget(null);
            return;
        }

        // 적이 죽으면 곧바로 해제한다 - 사망 직후에도 despawn 지연(EnemyController._despawnDelay) 동안은
        // 오브젝트가 계속 활성 상태라 위 activeInHierarchy 검사만으로는 못 거른다.
        if (_currentTargetEnemy != null && _currentTargetEnemy.CurrentState == EnemyState.Dead)
        {
            SetTarget(null);
            return;
        }

        // 아군 타깃은 "다운된 동안"만 유효하다(ResolveCandidate의 진입 조건과 같다).
        // 일으켜 세우는 데 성공했거나 시간이 다 돼 사망으로 넘어갔으면 조준을 놓는다 -
        // 진입 조건만 있고 유지 조건이 없으면 부활시킨 뒤에도 아군에게 계속 조준이 걸린 채로 남는다.
        if (_currentTargetPlayer != null && !_currentTargetPlayer.IsDowned)
        {
            SetTarget(null);
            return;
        }

        // 거리 초과 (진입 거리보다 넉넉한 해제 거리 - 히스테리시스).
        if (Vector3.Distance(transform.position, CurrentTarget.position) > _releaseRange)
        {
            SetTarget(null);
            return;
        }

        // 시야 차단 - 유예 시간 동안은 유지.
        if (IsOccluded(GetTargetPoint()))
        {
            _occludedTime += Time.deltaTime;
            if (_occludedTime >= _occlusionGrace) SetTarget(null);
        }
        else
        {
            _occludedTime = 0f;
        }
    }

    private bool IsOccluded(Vector3 targetPoint)
    {
        if (_occlusionMask == 0) return false; // 마스크 미지정이면 차단 판정 자체를 끈다 (Awake에서 경고 출력).
        Vector3 from = _cameraRig != null ? _cameraRig.transform.position : transform.position + Vector3.up * _targetHeightOffset;
        return Physics.Linecast(from, targetPoint, _occlusionMask, QueryTriggerInteraction.Ignore);
    }

    private void SetTarget(Transform target)
    {
        if (CurrentTarget == target) return;
        CurrentTarget = target;
        // ResolveCandidate가 적이면 그 루트 트랜스폼을 그대로 돌려주므로 GetComponent로 충분하다(InParent 아님).
        _currentTargetEnemy = target != null ? target.GetComponent<EnemyController>() : null;
        _currentTargetPlayer = target != null ? target.GetComponent<PlayerController>() : null;
        _occludedTime = 0f;
        OnTargetChanged?.Invoke(target);
    }

    // ─────────────────────────────────────────────
    // 탐색
    // ─────────────────────────────────────────────

    /// <summary>
    /// 락온 진입 시 최적 타깃을 찾는다. 점수 = 거리(m) + 카메라 정면과의 각도(도) * 페널티, 낮을수록 우선.
    /// 거리만으로 뽑으면 화면 밖 옆 적이 잡혀 카메라가 홱 돌아가므로 각도를 반드시 섞는다.
    /// </summary>
    private Transform FindBestTarget()
    {
        _cameraRig.GetPlanarDirections(out Vector3 camForward, out _);

        Transform best = null;
        float bestScore = float.MaxValue;

        int count = Physics.OverlapSphereNonAlloc(transform.position, _acquireRange, _candidateBuffer, _enemyLayerMask, QueryTriggerInteraction.Ignore);
        for (int i = 0; i < count; i++)
        {
            Transform candidate = ResolveCandidate(_candidateBuffer[i]);
            if (candidate == null) continue;

            Vector3 toTarget = candidate.position - transform.position;
            float distance = toTarget.magnitude;
            toTarget.y = 0f;

            float angle = Vector3.Angle(camForward, toTarget);
            if (angle > _maxAcquireAngle) continue;          // 화면 밖(시야각 밖) 적은 진입 후보에서 제외.
            if (IsOccluded(GetTargetPoint(candidate))) continue; // 벽 뒤 적 제외.

            float score = distance + angle * _anglePenaltyPerDegree;
            if (score < bestScore)
            {
                bestScore = score;
                best = candidate;
            }
        }

        return best;
    }

    /// <summary>
    /// 타깃 전환: 카메라->현재 타깃 방향을 기준으로, 요청 방향(sign: -1 왼쪽 / +1 오른쪽)에 있는
    /// 후보 중 각도가 가장 가까운 이웃을 고른다. 전환은 진입보다 조건을 느슨하게 - 시야각 제한 없이 거리와 가림만 본다.
    /// </summary>
    private Transform FindSwitchTarget(float sign)
    {
        Vector3 toCurrent = CurrentTarget.position - transform.position;
        toCurrent.y = 0f;

        Transform best = null;
        float bestAngle = float.MaxValue;

        int count = Physics.OverlapSphereNonAlloc(transform.position, _acquireRange, _candidateBuffer, _enemyLayerMask, QueryTriggerInteraction.Ignore);
        for (int i = 0; i < count; i++)
        {
            Transform candidate = ResolveCandidate(_candidateBuffer[i]);
            if (candidate == null || candidate == CurrentTarget) continue;

            Vector3 toCandidate = candidate.position - transform.position;
            toCandidate.y = 0f;

            float signedAngle = Vector3.SignedAngle(toCurrent, toCandidate, Vector3.up);
            if (Mathf.Sign(signedAngle) != sign) continue;       // 요청한 쪽에 있는 후보만.
            if (IsOccluded(GetTargetPoint(candidate))) continue;

            float absAngle = Mathf.Abs(signedAngle);
            if (absAngle < bestAngle)
            {
                bestAngle = absAngle;
                best = candidate;
            }
        }

        return best;
    }

    /// <summary>
    /// 스캔에 걸린 콜라이더를 락온 가능한 대상(EnemyController 또는 다운된 아군 PlayerController의
    /// 루트 트랜스폼)으로 환원한다. 처형 스캔(PlayerController.TryPerformExecution)과 같은
    /// GetComponentInParent 패턴 - 한 대상이 콜라이더를 여러 개 가져도 항상 같은 트랜스폼으로
    /// 모이므로 중복 제거를 겸한다.
    /// </summary>
    private Transform ResolveCandidate(Collider collider)
    {
        EnemyController enemy = collider.GetComponentInParent<EnemyController>();
        if (enemy != null)
        {
            if (!enemy.gameObject.activeInHierarchy) return null;
            if (enemy.CurrentState == EnemyState.Dead) return null; // 죽은 적은 despawn 전까지도 후보에서 뺀다.
            return enemy.transform;
        }

        // 적이 아니면 다운된 아군인지 본다 - 부활시키려면 먼저 조준을 걸 수 있어야 한다.
        // 자기 자신과 멀쩡한 아군은 후보에서 뺀다 (WeaponHitBox의 아군 부활 판정과 같은 조건).
        PlayerController player = collider.GetComponentInParent<PlayerController>();
        if (player != null)
        {
            if (player == _ownerPlayer) return null;
            if (!player.IsDowned) return null;
            if (!player.gameObject.activeInHierarchy) return null;
            return player.transform;
        }

        return null;
    }
}