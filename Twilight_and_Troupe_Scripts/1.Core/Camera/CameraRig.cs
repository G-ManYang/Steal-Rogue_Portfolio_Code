using UnityEngine;

/// <summary>
/// 작성자 : 김형진
/// 카메라 리그: 위치는 항상 타깃(플레이어)을 따라가고,
/// 회전은 Look 입력이 있을 때만 갱신한다 (입력 없으면 마지막 각도 그대로 유지).
/// Cinemachine을 쓸 경우, 이 오브젝트를 Virtual Camera의 Follow/LookAt 타깃으로 지정한다.
/// </summary>
public class CameraRig : MonoBehaviour
{
    [Header("References")]
    [SerializeField] private Transform _target; // 따라갈 대상 (Player)
    [SerializeField] private PlayerInputHandler _inputHandler;
    [SerializeField] private LockOnSystem _lockOnSystem;

    [Header("Position Settings")]
    [SerializeField] private Vector3 _positionOffset = new Vector3(0f, 1.6f, 0f);
    [SerializeField] private float _positionFollowSpeed = 20f;

    [Header("Rotation Settings")]
    [SerializeField] private float _yawSpeed = 180f;   // 좌우 회전 속도 (도/초)
    [SerializeField] private float _pitchSpeed = 120f;  // 상하 회전 속도 (도/초)
    [SerializeField] private float _minPitch = -30f;
    [SerializeField] private float _maxPitch = 60f;

    [Header("LockOn Rotation Settings")]
    [Tooltip("락온 중 타깃을 향해 카메라가 돌아가는 보간 속도. 낮으면 타깃 전환 시 부드럽지만 굼뜨고, 높으면 즉각적이지만 홱 돈다.")]
    [SerializeField] private float _lockOnRotationSpeed = 8f;
    [Tooltip("락온 중 피치 하한 - 타깃과 고저차가 커도 카메라가 바닥/하늘을 보지 않게 제한한다.")]
    [SerializeField] private float _lockOnMinPitch = -15f;
    [SerializeField] private float _lockOnMaxPitch = 45f;

    [Header("Shake Settings")]
    [Tooltip("실제로 흔들 대상 - 리그의 자식 카메라. 리그 자신을 흔들면 추종/락온 회전의 기준 위치가 함께 흔들리므로 자식만 흔든다. " +
             "비우면 Awake에서 자식 계층의 Camera를 찾아 쓴다.")]
    [SerializeField] private Transform _shakeTarget;
    [Tooltip("흔들림이 잦아들 때까지의 시간(초). 길게 잡으면 타격감보다 멀미가 된다.")]
    [SerializeField] private float _shakeDuration = 0.25f;
    [Tooltip("최대 세기(strength=1)로 흔들 때의 흔들림 폭(m). 카메라 로컬 기준 좌우/상하로 이 범위 안에서 튄다.")]
    [SerializeField] private float _shakeMagnitude = 0.25f;

    // 수정자: 상후 [필드 추가 / Camera Speed 옵션(GameOptionsData)을 배율로 받아 수동 조작 회전 속도에 반영하기 위해 / 기본 1(옵션 미적용 시 지금 감도 그대로)]
    private float _speedMultiplier = 1f;

    private float _yaw;
    private float _pitch;
    private Vector2 _lookInput;
    // Look 입력을 받아들일지. 사망처럼 화면을 고정해야 하는 구간에서 PlayerController가 꺼둔다.
    private bool _isLookEnabled = true;

    private float _shakeRemainingTime;
    private float _shakeTotalTime;        // 감쇠 비율 계산 기준 - PlayShake 시점의 지속시간을 그대로 보관한다.
    private float _currentShakeMagnitude;
    private Vector3 _shakeBaseLocalPosition; // 흔들림이 끝나면 정확히 돌아올 원래 로컬 위치 (인스펙터에 배치된 값).

    #region LifeCycle

    private void Awake()
    {
        Vector3 euler = transform.eulerAngles;
        _yaw = euler.y;
        _pitch = euler.x;

        // 흔들 대상이 지정되지 않았으면 자식 카메라를 쓴다 (Find 계열이 아니라 자기 계층 탐색이라 런타임 금지 API에 해당하지 않는다).
        if (_shakeTarget == null)
        {
            Camera childCamera = GetComponentInChildren<Camera>();
            if (childCamera != null) _shakeTarget = childCamera.transform;
        }

        if (_shakeTarget == null)
        {
            Debug.LogError($"[{gameObject.name}] CameraRig의 ShakeTarget이 비어 있고 자식에 Camera도 없어 흔들림 연출이 동작하지 않습니다.", this);
        }
        else
        {
            _shakeBaseLocalPosition = _shakeTarget.localPosition;
        }

        // 아래 두 참조는 비어 있어도 예외가 나지 않고 조용히 멈춘다(위치 추종은 early return, 회전은 구독 자체를 건너뜀).
        // 카메라가 안 따라오거나 안 도는 증상만 남아 원인을 찾기 어려우므로 진입 시점에 명시적으로 알린다.
        if (_target == null)
        {
            Debug.LogError($"[{gameObject.name}] CameraRig의 Target이 비어 있어 카메라가 대상을 따라가지 않습니다. " +
                           "외형(Visual)이 아니라 실제로 이동하는 오브젝트를 지정하세요 - 외형을 지정하면 캐릭터를 교체할 때마다 다시 물려야 합니다.", this);
        }

        if (_inputHandler == null)
        {
            Debug.LogError($"[{gameObject.name}] CameraRig의 InputHandler가 비어 있어 카메라 회전 입력이 연결되지 않습니다.", this);
        }
    }

    private void OnEnable()
    {
        if (_inputHandler != null)
            _inputHandler.OnLook += HandleLook;

        // 정적 이벤트라 CombatManager 인스턴스가 아직 없어도 구독이 성립한다 (생성 순서에 의존하지 않는다).
        CombatManager.OnCameraShakeRequested += HandleCameraShakeRequested;
    }

    private void OnDisable()
    {
        if (_inputHandler != null)
            _inputHandler.OnLook -= HandleLook;

        CombatManager.OnCameraShakeRequested -= HandleCameraShakeRequested;
    }

    private void HandleLook(Vector2 input)
    {
        // 조작이 잠긴 동안(사망 등)은 입력을 흘려버린다.
        if (!_isLookEnabled)
        {
            _lookInput = Vector2.zero;
            return;
        }

        // LockOn 중에는 카메라 회전을 직접 조작하지 않는다 - 같은 Look 입력이 LockOnSystem에서 타깃 전환(좌우 플릭)으로 쓰인다.
        if (_lockOnSystem != null && _lockOnSystem.IsLockedOn)
        {
            _lookInput = Vector2.zero;
            return;
        }

        _lookInput = input;
    }


    /// <summary>
    /// Look 입력 수신 여부를 전환한다. 사망 화면처럼 시점을 고정해야 하는 구간에서 꺼둔다.
    /// 끌 때 남은 입력값을 즉시 비우는 것이 핵심이다 - Look 이벤트가 더 이상 오지 않으면
    /// _lookInput이 마지막 값에 고정돼, 조작을 막았는데도 카메라가 한 방향으로 계속 도는 상태가 된다.
    /// </summary>
    /// <param name="isEnabled">true면 평소대로 입력을 받고, false면 무시한다.</param>
    public void SetLookEnabled(bool isEnabled)
    {
        _isLookEnabled = isEnabled;

        if (!isEnabled) _lookInput = Vector2.zero;
    }

    private void LateUpdate()
    {
        FollowPosition();
        UpdateRotation();
        UpdateShake(); // 리그의 추종/회전이 끝난 뒤, 자식 카메라의 로컬 위치만 흔든다.
    }

    #endregion

    private void FollowPosition()
    {
        if (_target == null) return;

        Vector3 desiredPosition = _target.position + _positionOffset;
        transform.position = Vector3.Lerp(transform.position, desiredPosition, _positionFollowSpeed * Time.deltaTime);
    }

    private void UpdateRotation()
    {
        // 락온 중: 타깃을 향해 부드럽게 회전한다. _yaw/_pitch 내부 상태를 계속 갱신해 두는 것이 핵심 -
        // 그래야 락온이 풀리는 순간에도 카메라가 원래 각도로 홱 되돌아가지 않고 그 자리에서 자연스럽게 수동 조작으로 이어진다.
        if (_lockOnSystem != null && _lockOnSystem.IsLockedOn)
        {
            Vector3 toTarget = _lockOnSystem.GetTargetPoint() - transform.position;
            if (toTarget.sqrMagnitude < 0.0001f) return;

            Vector3 targetEuler = Quaternion.LookRotation(toTarget).eulerAngles;
            float targetYaw = targetEuler.y;
            float targetPitch = targetEuler.x > 180f ? targetEuler.x - 360f : targetEuler.x; // 0~360 -> -180~180
            targetPitch = Mathf.Clamp(targetPitch, _lockOnMinPitch, _lockOnMaxPitch);

            _yaw = Mathf.LerpAngle(_yaw, targetYaw, _lockOnRotationSpeed * Time.deltaTime);
            _pitch = Mathf.Lerp(_pitch, targetPitch, _lockOnRotationSpeed * Time.deltaTime);

            transform.rotation = Quaternion.Euler(_pitch, _yaw, 0f);
            return;
        }

        // 입력이 없으면 (Vector2.zero) 각도를 그대로 유지 - 아무 것도 하지 않는다.
        if (_lookInput.sqrMagnitude < 0.0001f) return;

        // 수정자: 상후 [수동 조작 속도에 _speedMultiplier 곱하기 / Camera Speed 옵션 반영 / 락온 자동 추적(_lockOnRotationSpeed)은 별개로 두고 이 두 줄에만 적용]
        _yaw += _lookInput.x * _yawSpeed * _speedMultiplier * Time.deltaTime;
        _pitch -= _lookInput.y * _pitchSpeed * _speedMultiplier * Time.deltaTime; // 위로 밀면 위를 보도록 반전
        _pitch = Mathf.Clamp(_pitch, _minPitch, _maxPitch);

        transform.rotation = Quaternion.Euler(_pitch, _yaw, 0f);
    }

    #region Shake

    /// <summary>CombatManager의 흔들림 요청을 실제 연출로 옮긴다 (요청자는 카메라를 직접 알지 못한다).</summary>
    private void HandleCameraShakeRequested(float strength)
    {
        PlayShake(strength);

        // TODO: 상후 - OnCameraShakeRequested는 "누구 때문에 흔들리는지" 정보가 없는 전역 이벤트라,
        // 코옵 파트너가 맞아도 내 카메라·컨트롤러가 같이 반응함. PlayerNetworkAuthority가 붙어도
        // 이 문제는 안 풀림(그건 원격 CameraRig를 끄는 것뿐이라 반대 방향은 그대로임).
        // Player2 테스트 전에 CombatManager 쪽에 발생 주체(플레이어 참조 등) 정보를 추가하는 별도 작업이 필요함
        HapticFeedbackController.Play(lowFrequency: strength, highFrequency: strength * 0.5f);
    }


    /// <summary>
    /// 카메라를 짧게 흔든다 (큰 피해를 입은 순간의 타격감 연출용).
    /// 이미 더 센 흔들림이 진행 중이면 덮어쓰지 않는다 - 큰 일격 직후 들어온 잔챙이 피해가
    /// 연출을 약하게 갈아치우는 것을 막기 위해서다.
    /// </summary>
    /// <param name="strength">흔들림 세기 배율. 1이면 _shakeMagnitude 전체를 쓴다. 0 이하면 아무 일도 하지 않는다.</param>
    public void PlayShake(float strength = 1f)
    {
        if (strength <= 0f) return;

        // 지속시간이나 폭이 0이면 아무 일도 일어나지 않는데, 그 상태가 "기능이 고장 났다"와 구분되지 않아 원인을 찾기 어렵다.
        // 특히 스크립트에 필드를 나중에 추가하면 기존 프리팹/씬 오브젝트에 0으로 들어가 있는 경우가 있어 명시적으로 알린다.
        if (_shakeDuration <= 0f || _shakeMagnitude <= 0f)
        {
            Debug.LogWarning($"[{gameObject.name}] CameraRig의 ShakeDuration({_shakeDuration}) 또는 ShakeMagnitude({_shakeMagnitude})가 " +
                             "0 이하라 흔들림이 실행되지 않습니다. 인스펙터 값을 확인하세요.", this);
            return;
        }

        if (_shakeTarget == null)
        {
            Debug.LogWarning($"[{gameObject.name}] CameraRig의 ShakeTarget이 없어 흔들림이 실행되지 않습니다. 자식 카메라를 지정하세요.", this);
            return;
        }

        float requestedMagnitude = _shakeMagnitude * strength;
        if (_shakeRemainingTime > 0f && requestedMagnitude < _currentShakeMagnitude) return;

        _currentShakeMagnitude = requestedMagnitude;
        _shakeTotalTime = _shakeDuration;
        _shakeRemainingTime = _shakeDuration;
    }


    /// <summary>
    /// 자식 카메라의 로컬 위치를 흔든다 (남은 시간에 비례해 잦아들고, 끝나면 원래 위치로 정확히 복귀한다).
    /// 리그가 아니라 자식만 흔드는 이유는, 리그를 흔들면 그 위치가 추종 보간과 락온 조준의 기준이 되어
    /// 흔들림이 카메라 각도와 추종 목표까지 오염시키기 때문이다.
    /// </summary>
    private void UpdateShake()
    {
        if (_shakeTarget == null || _shakeRemainingTime <= 0f) return;

        _shakeRemainingTime -= Time.deltaTime;

        if (_shakeRemainingTime <= 0f)
        {
            _currentShakeMagnitude = 0f;
            _shakeTarget.localPosition = _shakeBaseLocalPosition; // 미세한 잔여 오프셋이 남지 않게 원위치로 되돌린다.
            return;
        }

        float magnitude = _currentShakeMagnitude * (_shakeRemainingTime / _shakeTotalTime);

        // 카메라 로컬 기준이라 x = 좌우, y = 상하. z(전후)는 건드리지 않는다 - 거리감이 흔들리면 타격감보다 멀미가 된다.
        Vector3 shakeOffset = new Vector3(
            Random.Range(-1f, 1f) * magnitude,
            Random.Range(-1f, 1f) * magnitude,
            0f);

        _shakeTarget.localPosition = _shakeBaseLocalPosition + shakeOffset;
    }

#if UNITY_EDITOR

    /// <summary>인스펙터 테스트에서 최대 세기로 쓸 배율.</summary>
    private const float TestFullShakeStrength = 1f;

    /// <summary>인스펙터 테스트에서 약한 피해를 흉내 낼 배율.</summary>
    private const float TestHalfShakeStrength = 0.5f;

    /// <summary>
    /// 컴포넌트 우측 상단 메뉴(또는 컴포넌트 우클릭)에서 최대 세기로 흔들어 본다.
    /// 피해를 실제로 받지 않고 연출만 확인하기 위한 테스트 진입점이며, 에디터에서만 컴파일된다.
    /// </summary>
    [ContextMenu("흔들기 테스트 (최대 세기)")]
    private void TestShakeFullStrength()
    {
        TestShake(TestFullShakeStrength);
    }


    /// <summary>컴포넌트 메뉴에서 절반 세기로 흔들어 본다 (기준선을 갓 넘긴 피해의 체감 확인용).</summary>
    [ContextMenu("흔들기 테스트 (절반 세기)")]
    private void TestShakeHalfStrength()
    {
        TestShake(TestHalfShakeStrength);
    }


    private void TestShake(float strength)
    {
        // 흔들림은 LateUpdate에서 매 프레임 오프셋을 더해 만들어지므로, 정지 상태의 에디터에서는 눌러도 아무 일도 일어나지 않는다.
        // 아무 반응이 없으면 기능이 고장 난 것으로 오해하기 쉬워 이유를 명시적으로 알린다.
        if (!Application.isPlaying)
        {
            Debug.LogWarning($"[{gameObject.name}] 카메라 흔들림은 플레이 모드에서만 확인할 수 있습니다.", this);
            return;
        }

        PlayShake(strength);
    }

#endif

    #endregion


    // 수정자: 상후 [메서드 추가 / CameraSettingsPanel이 Camera Speed 옵션값을 배율로 넘겨주는 창구 / 필드를 직접 노출하지 않고 메서드로만 받음]
    /// <summary>수동 조작 회전 속도(_yawSpeed/_pitchSpeed)에 곱할 배율을 설정한다. 락온 자동 추적 속도는 영향받지 않는다.</summary>
    public void SetSpeedMultiplier(float multiplier)
    {
        _speedMultiplier = multiplier;
    }

    /// <summary>캐릭터 회전에 사용할, 카메라의 수평(Y축) 방향만 추출한 forward/right.</summary>
    public void GetPlanarDirections(out Vector3 forward, out Vector3 right)
    {
        forward = transform.forward;
        forward.y = 0f;
        forward.Normalize();

        right = transform.right;
        right.y = 0f;
        right.Normalize();
    }
}