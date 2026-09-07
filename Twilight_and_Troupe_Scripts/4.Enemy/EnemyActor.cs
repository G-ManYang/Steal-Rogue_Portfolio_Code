using System;
using UnityEngine;
using UnityEngine.AI;

/// <summary>
/// 적이 재생한 공격 모션의 종류. "어떤 공격이었는지"에 따라 반응이 갈리는 쪽(이펙트 바인더 등)에서 쓴다.
/// 그랩(PlayGrabAttack)은 콤보 체계 밖의 독립 공격이라 여기에 포함하지 않는다.
/// </summary>
public enum EnemyAttackKind
{
    Light,
    Heavy,
    Special1,
    Special2,
    // 수정자: 상후 [EnemyAttackKind에 / 특수기 슬롯을 하나 늘리면서 / Special3을 맨 뒤에 추가 - 직렬화 값이 정수라 중간 삽입은 기존 바인딩을 밀어냄]
    Special3,
}


/// <summary>
/// 네트워크로 다른 클라이언트에 그대로 재현해야 하는 적 동작의 종류.
/// EnemyActor가 동작을 재생할 때마다 OnActionPlayed로 알리고, EnemyNetworkSync가 그것만 실어 나른다.
/// PlayerNetworkAction과 같은 패턴 - 서버(호스트)의 EnemyController만 진짜로 판단을 내리므로,
/// 게이트는 "서버에서 재생됐는가"다(플레이어 쪽 isLocalPlayer 자리를 여기선 isServer가 대신한다).
/// Locomotion(Speed)은 매 프레임 값이라 여기 포함하지 않고 별도 SyncVar로 다룬다.
/// Hit/Dead/ExecutionDeath*는 이미 HP SyncVar 경로(OnDamaged/OnDied 재발행)로 각 클라이언트에서
/// 알아서 재현되므로 역시 여기 포함하지 않는다 - 넣으면 두 번 재생된다.
/// 직렬화 값이 정수라 중간 삽입은 기존 바인딩을 밀어낸다 - 새 항목은 반드시 맨 뒤에 추가할 것.
/// </summary>
public enum EnemyNetworkAction
{
    Attack,
    GrabAttack,
    HeavyAttack,
    HeavyAttackIndexed,
    SpecialAttack1,
    SpecialAttack1Indexed,
    SpecialAttack2,
    SpecialAttack2Indexed,
    SpecialAttack3,
    SpecialAttack3Indexed,
    FrontCritical,
    BackCritical,
    Staggered,
    CancelAttack,
}


/// <summary>
/// 작성자 : 김형진
/// Animator 파라미터 갱신과 루트모션 처리를 전담한다.
/// EnemyController(또는 그 안에서 Pattern이 지시한 내용)가 이 클래스를 호출하면,
/// 그 값을 Animator 파라미터로 변환해 반영한다.
/// 모든 적이 이 클래스 하나를 공유하며, 적 종류별 차이는 Animator Controller 에셋(클립 구성)과
/// IEnemyPattern 구현체(어떤 인덱스를 언제 호출할지)에서만 발생한다.
///
/// 루트모션 정책:
/// - 평상시(이동)에는 루트모션을 끄고 NavMeshAgent가 위치를 제어한다.
/// - 공격/사망처럼 모션 자체의 이동이 의미 있는 순간에만 루트모션을 켠다.
/// - 루트모션이 켜진 동안에는 OnAnimatorMove에서 애니메이션이 만든 이동량을 받아
///   NavMeshAgent.Move로 반영한다 (NavMesh 경계를 존중하며, 전진/제자리 모션 모두 동일하게 처리).
/// </summary>
[RequireComponent(typeof(Animator))]
public class EnemyActor : MonoBehaviour
{
    private static readonly int SpeedHash = Animator.StringToHash("Speed");
    // 수정자: 상후 [DashHold 파라미터 해시를 / 돌진이 여러 사이클 도는 동안 공격 스테이트를 붙잡아 둬야 해서 / 스태거 해시 옆에 추가]
    private static readonly int DashHoldHash = Animator.StringToHash("DashHold");
    private static readonly int AttackHash = Animator.StringToHash("Attack");
    private static readonly int AttackIndexHash = Animator.StringToHash("AttackIndex");
    private static readonly int AttackCancelHash = Animator.StringToHash("AttackCancel");
    private static readonly int IsStaggeredHash = Animator.StringToHash("IsStaggered");
    private static readonly int DeadHash = Animator.StringToHash("Dead");
    private static readonly int HitHash = Animator.StringToHash("Hit");
    private static readonly int DamageValueHash = Animator.StringToHash("DamageValue");
    private static readonly int FrontCriticalHash = Animator.StringToHash("FrontCritical");
    private static readonly int BackCriticalHash = Animator.StringToHash("BackCritical");
    private static readonly int ExecutionDeathFrontHash = Animator.StringToHash("ExecutionDeathFront");
    private static readonly int ExecutionDeathBackHash = Animator.StringToHash("ExecutionDeathBack");
    private static readonly int GrabAttackHash = Animator.StringToHash("GrabAttack");
    private static readonly int HeavyAttackHash = Animator.StringToHash("HeavyAttack");
    private static readonly int SpecialAttack1Hash = Animator.StringToHash("SpecialAttack1");
    private static readonly int SpecialAttack2Hash = Animator.StringToHash("SpecialAttack2");

    // 수정자: 상후 [특수기3 트리거 해시를 / 슬롯 추가로 새 Animator 파라미터가 생겨서 / SpecialAttack2Hash 밑에 추가]
    private static readonly int SpecialAttack3Hash = Animator.StringToHash("SpecialAttack3");
    [SerializeField] private Animator _animator;
    [SerializeField] private NavMeshAgent _agent;

    [Header("Blend Settings")]
    [SerializeField] private float _speedDampTime = 0.1f;

    [Header("Attack HitBox Window (타격 판정 구간)")]
    [Tooltip("공격 스테이트로 인정할 Animator State Tag. Animator에서 공격 스테이트들의 Tag에 이 값을 넣어야 판정이 열린다. " +
             "처형 피격처럼 판정이 없어야 하는 스테이트에는 넣지 않는다.")]
    [SerializeField] private string _attackStateTag = "Attack";

    [Tooltip("공격 클립에서 판정이 열리는 지점. 클립 길이 대비 비율(0=클립 시작, 1=클립 끝)이라 " +
             "공격 종류별로 클립 길이가 달라도 같은 동작 지점에 맞는다. 이 앞은 무기를 들어올리는 예비 동작.")]
    [SerializeField, Range(0f, 1f)] private float _hitBoxWindowStart = 0.25f;

    [Tooltip("판정이 닫히는 지점. Start보다 커야 한다. 이 뒤는 무기를 되돌리는 회수 동작이라 판정이 없어야 한다.")]
    [SerializeField, Range(0f, 1f)] private float _hitBoxWindowEnd = 0.6f;

    // 작성자: 남혜림 // 원거리 조준점을 위해 추가
    [Tooltip("원거리 조준과 락온이 노릴 지점, 리그의 가슴 본을 어사인")]
    [SerializeField] private Transform _aimPoint;

    /// <summary> 캐릭터를 조준할 때 노릴 지점. 어사인이 없으면 null </summary>
    public Transform AimPoint => _aimPoint;  // 작성자: 남혜림  // 원거리 조준점을 위해 추가

    /// <summary>판정 구간의 최소 폭(클립 길이 대비 비율). 폭이 0이면 판정이 한 번도 안 열린다.</summary>
    private const float MinHitBoxWindowWidth = 0.05f;

    /// <summary>접근 방향으로 인정하는 최소 제곱 길이. 이보다 가까우면 방향이 사실상 정해지지 않아 제한을 걸지 않는다.</summary>
    private const float MinApproachDirectionSqrMagnitude = 0.0001f;

    // 현재 루트모션으로 이동을 제어하는 중인지. 평상시 false(=Agent가 제어).
    private bool _useRootMotion;

    // 수정자: 상후 [루트모션 배율 필드를 / 돌진기의 이동 거리가 클립에 통째로 박혀 있어 목적지를 코드로 정할 수 없어서 / 이동량에 곱할 배율로 추가]
    // 1이면 클립 원본 그대로라, 배율을 쓰지 않는 적은 기존 동작과 완전히 같아요.
    private float _rootMotionScale = 1f;

    private bool _isHitBoxWindowOpen;

    // 루트모션 접근 제한. 공격 중에만 세팅되며, 이 대상에게 _approachStopDistance보다 가까이 파고들지 않게 한다.
    // 대상이 null이면 제한 없이 모션 이동량을 그대로 쓴다(사망/스태거 모션 등).
    private Transform _approachLimitTarget;
    private float _approachStopDistance;

    #region LifeCycle

    private void Awake()
    {
        EnsureComponentsCached();

        _animator.applyRootMotion = false; // 시작은 루트모션 끔(평상시 이동은 Agent가 담당).

        // 작성자: 남혜림 // 원거리 조준점 확인을 위해 추가
        if (_aimPoint == null)
        {
            Debug.LogError($"[{gameObject.name}] 조준점이 어사인되지 않았습니다. 원거리 공격이 발밑을 겨냥하게 됩니다. 확인바랍니다.", this);
        }
    }


    private void Update()
    {
        UpdateHitBoxWindow();
    }


#if UNITY_EDITOR
    /// <summary>
    /// 판정 구간의 폭이 0 이하가 되면 판정이 한 번도 안 열려 공격이 통째로 헛스윙이 된다.
    /// 로그도 안 남고 조용히 안 맞기만 해서 원인을 찾기 어려우므로, 인스펙터에서 값을 바꾸는 즉시 최소 폭을 확보한다.
    /// </summary>
    private void OnValidate()
    {
        if (_hitBoxWindowEnd >= _hitBoxWindowStart + MinHitBoxWindowWidth) return;

        _hitBoxWindowStart = Mathf.Min(_hitBoxWindowStart, 1f - MinHitBoxWindowWidth);
        _hitBoxWindowEnd = _hitBoxWindowStart + MinHitBoxWindowWidth;
    }
#endif

    #endregion


    #region Attack HitBox Window

    /// <summary>판정 구간이 열린 순간 발행된다. 구독자(EnemyController)가 히트박스와 트레일을 켠다.</summary>
    public event Action OnHitBoxWindowOpened;

    /// <summary>판정 구간이 닫힌 순간 발행된다.</summary>
    public event Action OnHitBoxWindowClosed;

    /// <summary>지금 판정 구간 안인지.</summary>
    public bool IsHitBoxWindowOpen => _isHitBoxWindowOpen;

    /// <summary>
    /// 매 프레임 지금 재생 중인 클립을 직접 보고 판정 구간 여부를 갱신한다.
    ///
    /// 공격을 지시한 시점부터 타이머를 돌리는 방식으로는 맞출 수 없다 - 전환 조건 때문에 모션이 늦게 시작하면
    /// 타이머만 먼저 흘러, 정작 무기가 나가는 구간에는 판정이 이미 닫혀 있다.
    /// 재생 위치를 매 프레임 다시 읽으면 모션이 언제 시작하든 항상 그 모션에 맞춰진다.
    /// 또한 "그 프레임을 지나갈 때 한 번" 오는 Animation Event와 달리 상태를 보는 방식이라,
    /// 프레임이 튀어도 다음 프레임에 구간 안으로 잡히므로 판정을 통째로 잃지 않는다.
    /// </summary>
    private void UpdateHitBoxWindow()
    {
        bool shouldBeOpen = IsInsideHitBoxWindow();

        if (shouldBeOpen == _isHitBoxWindowOpen) return;

        _isHitBoxWindowOpen = shouldBeOpen;

        if (shouldBeOpen) OnHitBoxWindowOpened?.Invoke();
        else OnHitBoxWindowClosed?.Invoke();
    }


    /// <summary>
    /// 현재 재생 위치가 판정 구간 안인지 판단한다.
    /// 전환 중에는 GetCurrentAnimatorStateInfo가 아직 넘어오기 전 스테이트를 가리키므로 들어오는 쪽도 함께 본다 -
    /// 전환이 길면 그 사이에 이미 새 클립의 판정 구간이 시작될 수 있다.
    /// </summary>
    private bool IsInsideHitBoxWindow()
    {
        if (IsInsideHitBoxWindow(_animator.GetCurrentAnimatorStateInfo(0))) return true;

        return _animator.IsInTransition(0)
               && IsInsideHitBoxWindow(_animator.GetNextAnimatorStateInfo(0));
    }


    /// <summary>지정한 스테이트가 공격 스테이트이고, 그 재생 위치가 판정 구간 안인지.</summary>
    /// <param name="stateInfo">검사할 스테이트 정보.</param>
    /// <returns>판정이 열려 있어야 하면 true.</returns>
    private bool IsInsideHitBoxWindow(AnimatorStateInfo stateInfo)
    {
        if (!stateInfo.IsTag(_attackStateTag)) return false;

        // 재생이 끝난 스테이트는 normalizedTime이 1을 넘어 계속 커지므로 End 비교에서 자연히 걸러진다.
        float progress = stateInfo.normalizedTime;

        return progress >= _hitBoxWindowStart && progress < _hitBoxWindowEnd;
    }

    #endregion

    // 컴포넌트 캐싱이 이미 수행됐는지. Awake와 ResetForSpawn 중 먼저 불리는 쪽이 캐싱을 수행한다.
    private bool _componentsCached;
    // 이 적의 애니메이터에 IsStaggered 파라미터가 있는지 (컨트롤러마다 달라 CacheStaggerSupport가 조사해 채운다).
    private bool _hasStaggerParameter;
    // 수정자: 상후 [DashHold 보유 여부 캐시를 / 이 파라미터는 락사시아 컨트롤러에만 있어서 없는 적에게 SetBool을 부르면 경고가 쌓여서 / 스태거 캐시 옆에 추가]
    // 이 적의 애니메이터에 DashHold 파라미터가 있는지 (없으면 SetDashHold가 아무 일도 하지 않는다).
    private bool _hasDashHoldParameter;

    /// <summary>
    /// 참조 캐싱. 몇 번을 불러도 안전하다(멱등).
    /// Unity는 같은 GameObject에서도 컴포넌트별로 Awake→OnEnable을 번갈아 호출하므로,
    /// Enemy.OnEnable(→ResetAll→ResetForSpawn)이 이 Actor의 Awake보다 먼저 실행될 수 있다.
    /// </summary>
    private void EnsureComponentsCached()
    {
        if (_componentsCached) return;

        if (_animator == null) _animator = GetComponent<Animator>();
        if (_agent == null) _agent = GetComponentInParent<NavMeshAgent>();

        CacheStaggerSupport();

        _componentsCached = true;
    }


    /// <summary>
    /// 이 적의 애니메이터가 스태거 전환을 갖고 있는지 한 번만 조사해 캐싱한다.
    ///
    /// 적마다 컨트롤러가 달라 IsStaggered 파라미터가 없는 것들이 있다(위대한 곰, 원거리 마법사 2종).
    /// 그런 컨트롤러에서는 SetStaggered가 아무 전환도 일으키지 못하고, Hit/AttackCancel이 유일한
    /// 리액션 경로다. 그 상태에서 트리거를 지우면 아무 반응도 남지 않으므로 지우면 안 된다
    /// (CancelPendingReactions 참고).
    ///
    /// 이름은 스태거지만 DashHold 파라미터 보유 여부도 같은 순회에서 함께 조사한다 - 파라미터 조사는
    /// 스폰당 1회로 끝내야 해서 순회를 나누지 않았다. 돌진을 쓰는 적을 추가할 때는 컨트롤러의 DashHold
    /// 파라미터와 프리팹의 SpecialAttack1DashDistance를 반드시 세트로 넣을 것 - 파라미터만 빠지면
    /// SetDashHold가 조용히 무시돼 시간만 기다리고 거리는 한 사이클만 나간다.
    /// </summary>
    private void CacheStaggerSupport()
    {
        _hasStaggerParameter = false;
        // 수정자: 상후 [DashHold 조사도 / 이 파라미터가 없는 적에게 SetBool을 부르면 경고가 쌓여서 / 같은 순회에서 함께 캐싱]
        _hasDashHoldParameter = false;
        if (_animator == null || _animator.runtimeAnimatorController == null) return;

        foreach (AnimatorControllerParameter parameter in _animator.parameters)
        {
            if (parameter.nameHash == IsStaggeredHash) _hasStaggerParameter = true;
            else if (parameter.nameHash == DashHoldHash) _hasDashHoldParameter = true;

            if (_hasStaggerParameter && _hasDashHoldParameter) return;
        }
    }

    /// <summary>
    /// 풀 재사용 시 루트모션을 끄고 Animator를 기본 상태로 되돌린다.
    /// </summary>
    public void ResetForSpawn()
    {
        EnsureComponentsCached(); // Awake보다 먼저 불릴 수 있으므로 여기서도 보장한다.

        _useRootMotion = false;

        // 수정자: 상후 [풀 재사용 초기화에 / 이 경로는 SetRootMotion을 거치지 않아 돌진 배율이 그대로 남고, 재스폰된 적의 모든 모션 이동이 왜곡돼서 / 배율 초기화를 추가]
        _rootMotionScale = 1f;
        ClearApproachLimit(); // 풀에서 꺼낸 개체가 이전 생의 타깃을 들고 있으면 첫 공격이 엉뚱한 지점에서 멈춘다.

        if (_animator != null)
        {
            _animator.applyRootMotion = false;
            _animator.Rebind();   // 모든 파라미터/트리거/스테이트를 기본값으로
            _animator.Update(0f); // 같은 프레임에 즉시 반영
        }
    }


    /// <summary>
    /// 루트모션 사용 여부를 토글해요.
    /// true: 공격/사망 등 모션 이동을 적용하고 Agent 자동 이동을 멈춰요.
    /// false: 루트모션만 끄고 잔여 경로를 정리해요. 정지 해제는 하지 않으므로,
    /// 다시 움직이려면 EnemyController.MoveTo로 이동을 지시해야 해요.
    /// </summary>
    /// <param name="use">루트모션으로 이동을 제어할지 여부.</param>
    public void SetRootMotion(bool use)
    {
        _useRootMotion = use;
        _animator.applyRootMotion = use;

        // 수정자: 상후 [루트모션 해제 시 배율 초기화를 / 돌진에 쓴 배율이 남으면 다음 공격이나 사망 모션의 이동까지 같이 늘어나거나 줄어들어서 / 끄는 경로에만 추가]
        // 켤 때는 초기화하지 않아요 - SetRootMotionScale로 배율을 정한 뒤 공격을 시작하는 순서라, 여기서 되돌리면 그 값이 지워져요.
        if (!use)
        {
            _rootMotionScale = 1f;
            ClearApproachLimit(); // 접근 제한은 루트모션이 켜져 있는 동안에만 유효하다 - 여기서 함께 정리해 다음 모션에 새어나가지 않게 한다.
            SetDashHold(false); // 수정자: 상후 [홀드 해제를 / 공격이 중단되면 코루틴이 죽어 홀드를 못 풀고 적이 계속 달려서 / 루트모션 종료 경로에 함께 추가]
        }

        if (_agent != null && _agent.enabled)
        {
            // 수정자: 상후 [루트모션 해제 시 Agent 정지를 푸는 부분을 / 스태거 진입의 StopMoving() 직후 CancelAttack()이 이 경로를 타면서 정지를 되돌려 버리므로 / 정지는 걸기만 하고 해제는 이동 지시(MoveTo)에만 맡기도록]
            if (use) _agent.isStopped = true;
            else _agent.ResetPath(); // 루트모션 구간에서 남은 경로만 정리하고, 정지 해제는 하지 않는다.
        }
    }



    // 수정자: 상후 [루트모션 배율 지정 메서드를 / 돌진기가 클립에 박힌 거리 대신 목표 지점까지 가야 해서 / SetRootMotion 옆에 추가]
    /// <summary>
    /// 루트모션 이동량에 곱할 배율을 정해요. 돌진기처럼 클립에 박힌 이동 거리를
    /// 상황에 맞게 늘리거나 줄여야 할 때 써요. 1이면 클립 원본 그대로예요.
    ///
    /// 반드시 SetRootMotion(true)보다 "먼저" 부르세요 - 루트모션을 끄는 순간 배율이 1로 초기화돼요.
    /// 배율이 1에서 크게 벗어나면 발이 미끄러져 보이므로, 호출부에서 범위를 제한해야 해요.
    /// </summary>
    /// <param name="scale">이동량에 곱할 배율. 1이 클립 원본이에요.</param>
    public void SetRootMotionScale(float scale)
    {
        _rootMotionScale = scale;
    }

    // 수정자: 상후 [돌진 홀드 토글을 / 여러 사이클을 도는 동안 공격 스테이트가 빠져나가지 않게 붙잡아야 해서 / 배율 설정 옆에 추가]
    /// <summary>
    /// 돌진이 목표 거리를 채울 때까지 공격 스테이트를 붙잡아 둬요.
    /// 파라미터가 없는 적(대부분)에서는 아무 일도 하지 않아요.
    /// </summary>
    /// <param name="hold">true면 사이클을 계속 반복해요. false로 풀면 그 사이클이 끝날 때 다음 스테이트로 넘어가요.</param>
    public void SetDashHold(bool hold)
    {
        if (!_hasDashHoldParameter) return;

        _animator.SetBool(DashHoldHash, hold);
    }


    /// <summary>
    /// 루트모션이 켜진 동안, 애니메이션이 만든 이동량을 NavMeshAgent를 통해 적용한다.
    /// applyRootMotion이 true인 프레임에만 Unity가 이 콜백을 호출한다.
    /// </summary>
    /// <summary>
    /// 공격 모션의 루트모션이 대상에게 파고드는 한계를 지정한다. 공격 시작 시점에 컨트롤러가 호출하며,
    /// SetRootMotion(false)로 루트모션이 꺼질 때 함께 해제된다.
    /// </summary>
    /// <param name="target">파고들지 않아야 할 대상. null이면 제한 없음.</param>
    /// <param name="stopDistance">대상과 유지할 최소 거리(m).</param>
    public void SetApproachLimit(Transform target, float stopDistance)
    {
        _approachLimitTarget = target;
        _approachStopDistance = stopDistance;
    }


    /// <summary>접근 제한을 해제한다. 이후 루트모션 이동량은 그대로 적용된다.</summary>
    public void ClearApproachLimit()
    {
        _approachLimitTarget = null;
        _approachStopDistance = 0f;
    }


    /// <summary>
    /// 루트모션 이동량에서 대상에게 파고드는 성분만 잘라낸다. 공격하며 대상을 지나쳐 버려
    /// 판정 구간이 열렸을 때 무기가 이미 대상 뒤에 있는 상황을 막는다.
    /// 옆으로 도는 성분과 멀어지는 성분은 건드리지 않는다 - 뒤로 빠지는 모션까지 막으면 안 되기 때문.
    /// (플레이어의 PlayerController.ClampApproachToLockOnTarget과 같은 방식이다.)
    /// </summary>
    /// <param name="rootMotionDelta">이번 프레임에 루트모션이 만든 이동량.</param>
    /// <returns>대상과 _approachStopDistance 이내로 붙지 않도록 접근 성분을 줄인 이동량.</returns>
    private Vector3 ClampApproachToTarget(Vector3 rootMotionDelta)
    {
        if (_approachLimitTarget == null) return rootMotionDelta;

        Vector3 toTarget = _approachLimitTarget.position - transform.position;
        toTarget.y = 0f;

        if (toTarget.sqrMagnitude < MinApproachDirectionSqrMagnitude) return rootMotionDelta; // 대상과 사실상 같은 위치 - 접근 방향을 정할 수 없다.

        float distanceToTarget = toTarget.magnitude;
        Vector3 approachDirection = toTarget / distanceToTarget;

        float approachAmount = Vector3.Dot(rootMotionDelta, approachDirection); // 대상 쪽으로 파고드는 성분(음수면 멀어지는 중)
        if (approachAmount <= 0f) return rootMotionDelta;

        float allowedApproach = Mathf.Max(0f, distanceToTarget - _approachStopDistance);
        if (approachAmount <= allowedApproach) return rootMotionDelta;

        return rootMotionDelta - approachDirection * (approachAmount - allowedApproach);
    }


    private void OnAnimatorMove()
    {
        if (!_useRootMotion) return;

        // 수정자: 상후 [이동량 계산을 / 돌진기가 지정한 지점에 멈추려면 클립에 박힌 이동 거리를 조절해야 해서 / 배율을 곱한 값을 쓰도록 변경. 배율 기본값이 1이라 쓰지 않는 적은 기존과 동일해요]
        // 배율을 먼저 곱한 뒤 접근 성분을 잘라낸다 - 순서가 반대면 이미 잘라낸 값에 배율이 다시 곱해져 대상을 지나쳐 버린다.
        Vector3 rootMotionDelta = ClampApproachToTarget(_animator.deltaPosition * _rootMotionScale);

        if (_agent != null && _agent.enabled)
        {
            // 루트모션 이동량을 NavMesh 위에서 적용한다 (벽/경계 뚫림 방지).
            _agent.Move(rootMotionDelta);
            // 회전도 모션을 따르게 하려면 아래 주석을 해제한다. 보통 공격 중 회전은 별도 제어하므로 기본은 두지 않음.
            // transform.rotation *= _animator.deltaRotation;
        }
        else
        {
            // Agent가 비활성(예: 사망 후)일 때는 Transform에 직접 적용한다.
            transform.position += rootMotionDelta;
        }
    }

    /// <summary>매 프레임 NavMeshAgent 속도 등을 받아 Locomotion Blend Tree에 반영한다.</summary>
    public void UpdateLocomotion(float speed)
    {
        _animator.SetFloat(SpeedHash, speed, _speedDampTime, Time.deltaTime);
    }

    /// <summary>지정한 인덱스의 공격 모션을 재생한다. 어떤 인덱스를 쓸지는 Pattern이 결정해 넘긴다.</summary>
    public void PlayAttack(int attackIndex)
    {
        _animator.SetInteger(AttackIndexHash, attackIndex);
        _animator.SetTrigger(AttackHash);
        RaiseAttackStarted(EnemyAttackKind.Light);
        RaiseAction(EnemyNetworkAction.Attack, attackIndex);
    }

    /// <summary>
    /// 그랩(잡기) 공격 모션을 재생한다. 일반 콤보(Attack/AttackIndex)와 별개 트리거다 -
    /// 플레이어 스태거 여부와 무관하게 독립적으로 발동하는 공격이라 콤보 시스템에 얹지 않는다.
    /// </summary>
    public void PlayGrabAttack()
    {
        _animator.SetTrigger(GrabAttackHash);
        RaiseAction(EnemyNetworkAction.GrabAttack);
    }

    /// <summary>강공격 모션을 재생한다. 약공 콤보(Attack/AttackIndex)와 별개 트리거.</summary>
    public void PlayHeavyAttack()
    {
        _animator.SetTrigger(HeavyAttackHash);
        RaiseAttackStarted(EnemyAttackKind.Heavy);
        RaiseAction(EnemyNetworkAction.HeavyAttack);
    }

    // Modifier: 강공격도 약공 콤보(PlayAttack)처럼 변형별 재생이 필요해져, 기존 AttackIndex 파라미터를 재사용하는 오버로드를 추가함.
    /// <summary>지정한 인덱스의 강공격 변형 모션을 재생한다. 어떤 인덱스를 쓸지는 Pattern이 결정해 넘긴다.</summary>
    public void PlayHeavyAttack(int attackIndex)
    {
        _animator.SetInteger(AttackIndexHash, attackIndex);
        _animator.SetTrigger(HeavyAttackHash);
        RaiseAttackStarted(EnemyAttackKind.Heavy);
        RaiseAction(EnemyNetworkAction.HeavyAttackIndexed, attackIndex);
    }

    /// <summary>특수기 1 모션을 재생한다. 어떤 동작인지(투사체/버프 등)는 적 종류별로 클립/후속 로직에서 결정한다.</summary>
    public void PlaySpecialAttack1()
    {
        _animator.SetTrigger(SpecialAttack1Hash);
        RaiseAttackStarted(EnemyAttackKind.Special1);
        RaiseAction(EnemyNetworkAction.SpecialAttack1);
    }

    // Modifier: 특수기 1도 변형별 재생이 필요해져, 기존 AttackIndex 파라미터를 재사용하는 오버로드를 추가함.
    /// <summary>지정한 인덱스의 특수기 1 변형 모션을 재생한다.</summary>
    public void PlaySpecialAttack1(int attackIndex)
    {
        _animator.SetInteger(AttackIndexHash, attackIndex);
        _animator.SetTrigger(SpecialAttack1Hash);
        RaiseAttackStarted(EnemyAttackKind.Special1);
        RaiseAction(EnemyNetworkAction.SpecialAttack1Indexed, attackIndex);
    }

    /// <summary>특수기 2 모션을 재생한다.</summary>
    public void PlaySpecialAttack2()
    {
        _animator.SetTrigger(SpecialAttack2Hash);
        RaiseAttackStarted(EnemyAttackKind.Special2);
        RaiseAction(EnemyNetworkAction.SpecialAttack2);
    }

    // Modifier: 특수기 2도 변형별 재생이 필요해져, 기존 AttackIndex 파라미터를 재사용하는 오버로드를 추가함.
    /// <summary>지정한 인덱스의 특수기 2 변형 모션을 재생한다.</summary>
    public void PlaySpecialAttack2(int attackIndex)
    {
        _animator.SetInteger(AttackIndexHash, attackIndex);
        _animator.SetTrigger(SpecialAttack2Hash);
        RaiseAttackStarted(EnemyAttackKind.Special2);
        RaiseAction(EnemyNetworkAction.SpecialAttack2Indexed, attackIndex);
    }
    // 수정자: 상후 [특수기3 재생 메서드를 / 특수기 슬롯을 하나 늘리면서 / PlaySpecialAttack2와 동일한 형태로 추가]
    /// <summary>특수기 3 모션을 재생한다.</summary>
    public void PlaySpecialAttack3()
    {
        _animator.SetTrigger(SpecialAttack3Hash);
        RaiseAttackStarted(EnemyAttackKind.Special3);
        RaiseAction(EnemyNetworkAction.SpecialAttack3);
    }

    /// <summary>지정한 인덱스의 특수기 3 변형 모션을 재생한다.</summary>
    public void PlaySpecialAttack3(int attackIndex)
    {
        _animator.SetInteger(AttackIndexHash, attackIndex);
        _animator.SetTrigger(SpecialAttack3Hash);
        RaiseAttackStarted(EnemyAttackKind.Special3);
        RaiseAction(EnemyNetworkAction.SpecialAttack3Indexed, attackIndex);
    }

    /// <summary>
    /// 공격 클립 중 "실제로 무언가가 나가는 정확한 프레임"을 알려주는 이벤트. 투사체 생성에 쓴다.
    /// 근접 히트박스는 이 이벤트를 쓰지 않는다 - EnemyController가 클립 진행률을 직접 보고 판정 구간을 여닫는다
    /// (Animation Event는 프레임이 튀면 유실될 수 있어 판정에는 쓰지 않는다).
    /// </summary>
    public event Action OnAttackReleasePoint;

    /// <summary>
    /// 공격 모션 재생이 시작된 순간 발행된다(예비 동작 포함). 어떤 종류의 공격인지 함께 넘긴다.
    /// 모션을 실제로 트리거하는 이 클래스가 발행 주체다 - EnemyController의 호출부가 패턴별로 여러 군데라
    /// 그쪽에서 발행하면 같은 코드를 호출부마다 반복하게 된다.
    /// </summary>
    public event Action<EnemyAttackKind> OnAttackStarted;

    /// <summary>
    /// 타격 판정(히트박스)이 실제로 열린 순간 발행된다. 공격 종류를 함께 넘기므로
    /// 공격별로 다른 연출이 필요한 쪽(이펙트 바인더 등)이 이쪽을 구독한다.
    /// 판정 구간을 정하는 건 EnemyController이므로 발행도 그쪽이 RaiseAttackHitBox로 호출한다.
    /// </summary>
    public event Action<EnemyAttackKind> OnAttackHitBox;

    /// <summary>
    /// 재생한 동작을 알린다. 원격에 그대로 재현해야 하는 것만 발행하며, 구독자는 EnemyNetworkSync뿐이다.
    /// PlayerActor.OnActionPlayed와 같은 패턴 - 이 이벤트 덕분에 EnemyActor는 네트워크를 모른 채로 남는다.
    /// </summary>
    public event Action<EnemyNetworkAction, float> OnActionPlayed;

    /// <summary>동작 통지를 발행한다. 구독자가 없으면 아무 일도 일어나지 않는다.</summary>
    /// <param name="action">재생한 동작의 종류.</param>
    /// <param name="value">동작에 딸린 값(공격 인덱스·스태거 on/off 등). 값이 없는 동작은 0.</param>
    private void RaiseAction(EnemyNetworkAction action, float value = 0f)
    {
        OnActionPlayed?.Invoke(action, value);
    }

    /// <summary>
    /// 마지막으로 재생을 시작한 공격의 종류.
    /// 판정 시점에는 종류 정보가 따로 들어오지 않으므로, 이 값으로 어떤 공격이었는지 되짚는다.
    /// </summary>
    public EnemyAttackKind CurrentAttackKind { get; private set; }

    /// <summary>
    /// Animation Event로만 호출한다 (인스펙터에서 해당 클립의 발사/타격 프레임에 이 메서드를 이벤트로 등록).
    /// 코드에서 직접 호출하지 않는다 - 그러면 클립 타이밍과 무관해져서 이 메서드를 쓰는 의미가 없어진다.
    /// </summary>
    public void RaiseAttackReleasePoint()
    {
        OnAttackReleasePoint?.Invoke();
    }


    /// <summary>
    /// 타격 판정이 열린 것을 통지한다. EnemyController가 히트박스를 실제로 켜는 순간 호출한다.
    /// 이 클래스가 스스로 부르지 않는 이유는, 판정 구간을 아는 쪽이 Controller이기 때문이다 -
    /// 여기서 임의 시점에 쏘면 실제 히트박스 상태와 연출이 어긋난다.
    /// </summary>
    public void RaiseAttackHitBox()
    {
        OnAttackHitBox?.Invoke(CurrentAttackKind);
    }


    /// <summary>공격 모션 재생 시작을 기록하고 통지한다. 각 Play*Attack이 트리거를 쏜 직후 호출한다.</summary>
    private void RaiseAttackStarted(EnemyAttackKind attackKind)
    {
        CurrentAttackKind = attackKind;
        OnAttackStarted?.Invoke(attackKind);
    }

    /// <summary>
    /// 현재 Base Layer에서 재생 중인 State(클립)의 길이를 반환한다.
    /// SetTrigger 직후 같은 프레임에는 아직 전환이 끝나지 않아 정확하지 않을 수 있으므로,
    /// 호출 측에서 최소 1프레임(또는 WaitForEndOfFrame) 대기 후 호출하는 것을 권장한다.
    /// </summary>
    public float GetCurrentStateLength()
    {
        return _animator.GetCurrentAnimatorStateInfo(0).length;
    }


    // 수정자: 상후 [재생 위치 게터를 / 루프 스테이트를 몇 바퀴 돌았는지 초로 세면 전환 대기 시간만큼 위상이 밀려 매번 다른 지점에서 풀려서 / 클립 길이 게터 옆에 추가]
    /// <summary>
    /// 현재 Base Layer 스테이트의 재생 위치를 반환해요. 1이 한 바퀴예요.
    /// 루프 스테이트는 감기지 않고 계속 커져서(1.0 -> 2.0 -> 3.0) 몇 바퀴째인지 그대로 읽을 수 있어요.
    /// </summary>
    public float GetCurrentStateNormalizedTime()
    {
        return _animator.GetCurrentAnimatorStateInfo(0).normalizedTime;
    }


    /// <summary>
    /// Base Layer가 스테이트 전환 중인지 반환한다.
    /// 전환 중에는 GetCurrentAnimatorStateInfo가 아직 "넘어오기 전" 스테이트를 가리키므로,
    /// 새 클립의 진행률을 읽어야 하는 쪽은 이 값이 false가 될 때까지 기다려야 한다.
    /// </summary>
    public bool IsInTransition()
    {
        return _animator.IsInTransition(0);
    }

    /// <summary>진행 중인 공격(또는 다른 Any State 모션)을 즉시 중단하고 Locomotion으로 복귀시킨다.</summary>
    public void CancelAttack()
    {
        _animator.SetTrigger(AttackCancelHash);
        RaiseAction(EnemyNetworkAction.CancelAttack);
    }

    /// <summary>스태거 진입/해제 시 호출.</summary>
    public void SetStaggered(bool isStaggered)
    {
        _animator.SetBool(IsStaggeredHash, isStaggered);
        RaiseAction(EnemyNetworkAction.Staggered, isStaggered ? 1f : 0f);
    }


    /// <summary>
    /// 아직 소비되지 않은 리액션 트리거(Hit / AttackCancel)를 취소한다. 스태거 진입 시 호출한다.
    ///
    /// 왜 필요한가:
    /// 포이즈가 깨지는 그 히트에서는 세 신호가 같은 프레임에 함께 켜진다.
    ///   OnDamaged  -> PlayHit          -> Hit 트리거
    ///   OnStaggered -> CancelAttack     -> AttackCancel 트리거
    ///               -> SetStaggered(true) -> IsStaggered bool
    /// (WeaponHitBox가 데미지를 먼저, 포이즈를 나중에 적용하므로 이 순서는 항상 고정이다.)
    /// AnyState 전환은 조건이 맞는 첫 하나만 실행되고, 실행되지 않은 트리거는 소비되지 않은 채 남는다.
    /// 그래서 스태거로 들어간 다음 프레임에 남아 있던 Hit이 다시 평가돼 Stagger 밖으로 끌어내고,
    /// 두 상태를 0.25~0.36초 블렌드로 오가며 포즈가 섞인다 - 스태거 모션이 유지되지 않고
    /// 피격 모션과 구분이 안 되던 원인이다.
    ///
    /// 스태거가 피격 리액션을 이긴다는 것이 전제다. 더 큰 경직이 우선한다.
    /// 플레이어 쪽에서는 같은 문제를 PlayerActor.CancelHitReaction으로 이미 해결해 두었다.
    ///
    /// 스태거 전환이 없는 컨트롤러에서는 아무것도 하지 않는다 - 그쪽은 이 트리거들이
    /// 유일한 리액션 경로라, 지우면 맞아도 아무 반응이 없는 상태가 된다.
    /// </summary>
    public void CancelPendingReactions()
    {
        if (!_hasStaggerParameter) return;

        _animator.ResetTrigger(HitHash);
        _animator.ResetTrigger(AttackCancelHash);
    }

    /// <summary>피격 시 짧게 움찔하는 리액션 1회 재생 (포이즈가 버틸 때의 가벼운 반응). damage: 맞은 데미지량 - Animator가 이 값으로 리액션 강도를 분기한다.</summary>
    public void PlayHit(float damage)
    {
        _animator.SetFloat(DamageValueHash, damage); // Trigger보다 먼저 세팅해야 같은 프레임 전환 조건에서 값을 읽을 수 있다.
        _animator.SetTrigger(HitHash);
    }

    /// <summary>스태거 중 앞에서 크리티컬(처형)을 당했을 때 1회 재생.</summary>
    public void PlayFrontCritical()
    {
        _animator.SetTrigger(FrontCriticalHash);
        RaiseAction(EnemyNetworkAction.FrontCritical);
    }

    /// <summary>스태거 중 뒤에서 크리티컬(백어택/처형)을 당했을 때 1회 재생.</summary>
    public void PlayBackCritical()
    {
        _animator.SetTrigger(BackCriticalHash);
        RaiseAction(EnemyNetworkAction.BackCritical);
    }

    /// <summary>사망 시 1회 호출.</summary>
    public void PlayDead()
    {
        _animator.SetTrigger(DeadHash);
    }

    /// <summary>앞 처형(리포스트)으로 즉사할 때 1회 호출. Dead와 별개 트리거라 일반 사망과 조건이 겹치지 않는다.</summary>
    public void PlayExecutionDeathFront()
    {
        _animator.SetTrigger(ExecutionDeathFrontHash);
    }

    /// <summary>뒤 처형(백스탭)으로 즉사할 때 1회 호출. Dead와 별개 트리거라 일반 사망과 조건이 겹치지 않는다.</summary>
    public void PlayExecutionDeathBack()
    {
        _animator.SetTrigger(ExecutionDeathBackHash);
    }

}