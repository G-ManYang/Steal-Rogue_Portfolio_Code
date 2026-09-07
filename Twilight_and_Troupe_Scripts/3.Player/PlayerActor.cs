using System;
using UnityEngine;

/// <summary>
/// 플레이어가 재생한 공격 모션의 종류. "어떤 공격이었는지"에 따라 반응이 갈리는 쪽(이펙트 바인더 등)에서 쓴다.
/// 처형(PlayFrontExecutionAttack·PlayBackExecutionAttack)은 콤보 체계 밖의 독립 연출이라 여기에 포함하지 않는다.
/// 적은 특수기까지 있어 종류가 더 많으므로 EnemyAttackKind를 따로 둔다.
/// </summary>
public enum PlayerAttackKind
{
    Light,
    Heavy,
}


/// <summary>
/// 네트워크로 다른 클라이언트에 그대로 재현해야 하는 동작의 종류.
/// PlayerActor가 동작을 재생할 때마다 OnActionPlayed로 알리고, PlayerNetworkSync가 그것만 실어 나른다.
/// 직렬화 값이 정수라 중간 삽입은 기존 바인딩을 밀어낸다 - 새 항목은 반드시 맨 뒤에 추가할 것.
/// </summary>
public enum PlayerNetworkAction
{
    LightAttack,
    HeavyAttack,
    Dodge,
    Jump,
    Parry,
    GuardHit,
    Hit,
    FrontCritical,
    Dead,
    Revive,
    CancelAttack,
    CancelHitReaction,
    LandType,
    Guarding,
    Staggered,
    LockOn,
    ItemDrink,
    ItemUse,
    ItemThrow,
    FrontExecutionAttack,
    BackExecutionAttack,
    WeaponSkill,
    PlayerSkill,
}


/// <summary>
/// 작성자 : 김형진
/// Animator 파라미터 갱신과 루트모션 이동량 수집을 전담한다.
/// PlayerController가 매 프레임 자신의 상태(이동속도, 접지여부, 수직속도 등)를 이곳에 넘겨주면,
/// 이 클래스가 그 값을 Animator 파라미터로 변환해 반영한다.
/// PlayerController -> PlayerActor 단방향 의존 (PlayerActor는 PlayerController를 모른다).
///
/// 루트모션 정책:
/// - 평상시 이동은 PlayerController(KCC)가 담당하므로 루트모션을 끈다.
/// - 공격처럼 모션 자체의 전진이 의미 있는 순간에만 루트모션을 켠다.
/// - 루트모션이 켜진 동안 OnAnimatorMove가 만든 이동량을 누적해 두고,
///   PlayerController가 ConsumeRootMotionDelta로 가져가 KCC를 통해 이동시킨다
///   (KCC를 직접 참조하지 않아 결합을 피하고, 이동 주체는 PlayerController로 유지).
/// </summary>
[RequireComponent(typeof(Animator))]
public class PlayerActor : MonoBehaviour
{
    private static readonly int SpeedHash = Animator.StringToHash("Speed");
    private static readonly int MoveXHash = Animator.StringToHash("MoveX");
    private static readonly int MoveYHash = Animator.StringToHash("MoveY");
    private static readonly int IsLockOnHash = Animator.StringToHash("IsLockOn");
    private static readonly int IsGroundedHash = Animator.StringToHash("IsGrounded");
    private static readonly int VerticalVelocityHash = Animator.StringToHash("VerticalVelocity");
    private static readonly int JumpHash = Animator.StringToHash("Jump");
    private static readonly int LandTypeHash = Animator.StringToHash("LandType");
    private static readonly int DodgeHash = Animator.StringToHash("Dodge");
    private static readonly int HitHash = Animator.StringToHash("Hit");
    private static readonly int DamageValueHash = Animator.StringToHash("DamageValue");
    private static readonly int LightAttackHash = Animator.StringToHash("LightAttack");
    private static readonly int HeavyAttackHash = Animator.StringToHash("HeavyAttack");
    private static readonly int IsStaggeredHash = Animator.StringToHash("IsStaggered");
    private static readonly int IsGuardingHash = Animator.StringToHash("IsGuarding");
    private static readonly int FrontCriticalHash = Animator.StringToHash("FrontCritical");
    private static readonly int FrontExecutionAttackHash = Animator.StringToHash("FrontExecutionAttack");
    private static readonly int BackExecutionAttackHash = Animator.StringToHash("BackExecutionAttack");
    private static readonly int AttackCancelHash = Animator.StringToHash("AttackCancel");
    private static readonly int ParryHash = Animator.StringToHash("Parry");
    private static readonly int DeadHash = Animator.StringToHash("Dead");
    private static readonly int ReviveHash = Animator.StringToHash("Revive");
    private static readonly int DrinkHash = Animator.StringToHash("ItemDrink");
    private static readonly int UseItemHash = Animator.StringToHash("ItemUse");
    private static readonly int ThrowItemHash = Animator.StringToHash("ItemThrow");
    private static readonly int WeaponSkillHash = Animator.StringToHash("WeaponSkill");
    private static readonly int PlayerSkillHash = Animator.StringToHash("PlayerSkill");

    /// <summary>가드로 막아 실데미지가 없을 때 DamageValue에 넣는 값.</summary>
    private const float NoDamageReactionValue = 0f;

    [SerializeField] private Animator _animator;

    /// <summary>조립 시점(프리팹)에 물려 있던 컨트롤러. 무기 오버라이드가 없거나 해제될 때 이 값으로 되돌린다.</summary>
    private RuntimeAnimatorController _baseAnimatorController;

    [Header("Blend Settings")]
    [SerializeField] private float _speedDampTime = 0.1f; // Blend Tree 진입/이탈을 부드럽게

    [Header("Guard Layer")]
    [Tooltip("Animator Controller에서 가드 상반신 전용으로 만든 레이어 이름 (Avatar Mask 적용된 그 레이어). 이름이 틀리면 조용히 안 먹히니 정확히 맞춰야 한다.")]
    [SerializeField] private string _guardLayerName = "Upper Layer";

    [Header("Foot IK (계단/경사에서 발이 지면에 자연스럽게 닿도록 보정)")]
    [Tooltip("발 IK 판정에 사용할 지면 레이어. 밟을 수 있는 지형(바닥/계단)만 포함해야 한다.")]
    [SerializeField] private LayerMask _groundLayerMask;
    [Tooltip("애니메이션이 잡은 발 위치보다 이만큼 위에서 아래로 레이캐스트를 쏜다(m). 계단 한 단 높이보다 커야 한다.")]
    [SerializeField] private float _footRayStartHeight = 0.3f;
    [Tooltip("레이캐스트 최대 거리(m, 시작 높이 아래로). 이 범위 밖에서는 지면으로 인정하지 않고 애니메이션 원본 발 위치를 쓴다.")]
    [SerializeField] private float _footRayDistance = 0.5f;
    [Tooltip("지면에서 발목(IK 목표 지점)까지의 높이(m). GetIKPosition이 돌려주는 것은 발바닥이 아니라 발목이라, " +
             "이 값이 실제 발 높이보다 작으면 발이 지면에 파묻히고 무릎이 과하게 굽는다. 모델의 발목 높이에 맞출 것.")]
    [SerializeField] private float _footAnkleHeight = 0.1f;
    [Tooltip("Foot IK 가중치가 0<->1로 전환되는 속도(초당). 낮을수록 계단 진입/이탈 시 더 부드럽게 붙는다.")]
    [SerializeField] private float _footIKWeightLerpSpeed = 10f;
    [Tooltip("지면 위로 이만큼(m) 안쪽에 떠 있는 발은 '원래 딛고 있어야 할 발'로 보고 지면까지 내려 붙인다. " +
             "모델의 본 스케일을 조정해 아바타 비율과 어긋나면 웅크리는 구간에서 발이 뜨는데, 그 오차를 런타임에 메우는 값이다. " +
             "걷기/달리기에서 실제로 들어올린 발보다는 작게 잡아야 한다 - 크게 잡으면 든 발까지 바닥으로 끌려가 걸음이 끄는 모양이 된다. " +
             "0으로 두면 내려 붙이지 않고 예전처럼 올리는 보정만 한다.")]
    [SerializeField] private float _footMaxGroundSnapHeight = 0.12f;

    [Header("Attack HitBox Window (타격 판정 구간)")]
    [Tooltip("공격 스테이트로 인정할 Animator State Tag. Animator에서 공격 스테이트들의 Tag에 이 값을 넣어야 판정이 열린다. " +
             "처형처럼 판정이 따로 있는 스테이트에는 넣지 않는다.")]
    [SerializeField] private string _attackStateTag = "Attack";

    [Tooltip("콤보의 마지막 히트로 인정할 Animator State Tag. 이 태그가 붙은 스테이트도 판정 구간 계산에서는 " +
             "_attackStateTag와 동일하게 취급되어 히트박스가 열리고, 추가로 이 스테이트일 때만 " +
             "OnFinalAttackHitBoxOpened가 발행된다. 각 콤보 체인(약공/강공)의 마지막 타 스테이트에는 " +
             "_attackStateTag 대신 이 값을 넣을 것.")]
    [SerializeField] private string _finalAttackStateTag = "AttackFinal";

    [Tooltip("처형 스테이트로 인정할 Animator State Tag. 처형 모션 스테이트(FatalAttack 등)의 Tag에 이 값을 넣어야 " +
             "재생 중 내내 이동/입력이 잠긴다. 비우면 처형 잠금이 동작하지 않는다.")]
    [SerializeField] private string _executionStateTag = "Execution";

    [Tooltip("부활 스테이트로 인정할 Animator State Tag. 일어나는 모션 스테이트(Resurrect 등)의 Tag에 이 값을 넣어야 " +
             "재생 중 내내 이동/공격/점프가 잠긴다. 비우면 부활 잠금이 동작하지 않는다.")]
    [SerializeField] private string _reviveStateTag = "Revive";

    [Tooltip("아이템 행동 스테이트로 인정할 Animator State Tag. 마시기(Drink)·아이템 사용(UseItem)·투척(Throw) " +
             "세 스테이트 모두에 이 값을 넣어야 재생 중 내내 이동/공격/점프가 잠긴다. 비우면 아이템 행동 잠금이 동작하지 않는다.")]
    [SerializeField] private string _itemActionStateTag = "ItemAction";

    [Tooltip("공격 클립에서 판정이 열리는 지점. 클립 길이 대비 비율(0=클립 시작, 1=클립 끝)이라 " +
             "콤보 타수별로 클립 길이가 달라도 같은 동작 지점에 맞는다. 이 앞은 무기를 들어올리는 예비 동작.")]
    [SerializeField, Range(0f, 1f)] private float _hitBoxWindowStart = 0.25f;

    [Tooltip("판정이 닫히는 지점. Start보다 커야 한다. 이 뒤는 무기를 되돌리는 복귀 동작이라 판정이 없어야 한다.")]
    [SerializeField, Range(0f, 1f)] private float _hitBoxWindowEnd = 0.6f;

    /// <summary>판정 구간의 최소 폭(클립 길이 대비 비율). 폭이 0이면 판정이 한 번도 안 열린다.</summary>
    private const float MinHitBoxWindowWidth = 0.05f;

    /// <summary>Foot IK로 발을 들어올릴 최소 높이차(m). 이보다 작은 차이는 보정하지 않는다 - 평지에서 가중치가 0<->1로 깜빡이는 것을 막는다.</summary>
    private const float MinFootLiftHeight = 0.01f;

    [Header("Jump Lift-Off (점프 이륙)")]
    [Tooltip("실제로 뛰어오르는 도약 스테이트로 인정할 Animator State Tag. 이 스테이트에 진입하는 순간이 곧 이륙 시점이다. " +
             "웅크림(누르는) 스테이트가 아니라 그 다음 도약 스테이트에만 넣어야 한다 - " +
             "웅크림 쪽에 넣으면 웅크리기 시작하자마자 떠버린다. 착지 스테이트에도 넣지 않는다.")]
    [SerializeField] private string _jumpStateTag = "Jump";

    [Header("Dodge Invincible Window (구르기 무적 종료 지점)")]
    [Tooltip("구르기 상태로 인정할 Animator State Tag. Animator에서 구르기 스테이트(DodgeStrafe 포함)의 Tag에 이 값을 넣어야 한다.")]
    [SerializeField] private string _dodgeStateTag = "Dodge";

    [Tooltip("구르기 클립에서 무적이 풀리고 다시 맞기 시작하는 지점 (클립 길이 대비 비율).")]
    [SerializeField, Range(0f, 1f)] private float _dodgeInvincibleEndPoint = 0.6f;

    [Header("Land Recovery (착지 경직 해제 지점)")]
    [Tooltip("착지 모션 스테이트로 인정할 Animator State Tag. 가벼운 착지와 무거운 착지 스테이트 양쪽에 넣는다. " +
             "비율 기준이라 두 클립 길이가 달라도 각자 자기 길이에 맞춰 풀린다.")]
    [SerializeField] private string _landStateTag = "Land";

    [Tooltip("착지 클립에서 이동 입력이 다시 먹기 시작하는 지점 (클립 길이 대비 비율). " +
             "1이면 착지 모션이 끝나야 움직일 수 있고, 낮출수록 착지 후반 동작을 이동으로 캔슬하게 된다.")]
    [SerializeField, Range(0f, 1f)] private float _landRecoveryPoint = 0.7f;

    // 작성자: 남혜림 // 원거리 조준점을 위해 추가
    [Tooltip("원거리 조준과 락온이 노릴 지점, 리그의 가슴 본을 어사인")]
    [SerializeField] private Transform _aimPoint;

    /// <summary> 캐릭터를 조준할 때 노릴 지점. 어사인이 없으면 null </summary>
    public Transform AimPoint => _aimPoint;  // 작성자: 남혜림  // 원거리 조준점을 위해 추가

    private bool _useRootMotion;
    private Vector3 _pendingRootMotion; // 아직 PlayerController가 소비하지 않은 루트모션 이동량 누적
    private int _guardLayerIndex = -1;
    private float _leftFootIKWeight;
    private float _rightFootIKWeight;
    private bool _isHitBoxWindowOpen;
    private bool _isFinalAttackHitBoxOpen;
    private bool _isComboWindowPointPassed;
    private bool _isInJumpState;
    private bool _isDodgeInvincibleEndPointPassed;
    private bool _isLandRecoveryPointPassed;

    // 마지막으로 반영한 Locomotion 값. 소유 클라이언트의 PlayerNetworkSync가 이 값을 읽어 원격에 보낸다.
    // Animator에서 되읽지 않는 이유는 SetFloat에 댐핑이 걸려 있어 넣은 값과 읽히는 값이 다르기 때문이다.
    private float _lastSpeed;
    private bool _lastIsGrounded;
    private float _lastVerticalVelocity;
    private float _lastMoveX;
    private float _lastMoveY;

    #region LifeCycle

    private void Awake()
    {
        if (_animator == null) _animator = GetComponent<Animator>();
        _animator.applyRootMotion = false; // 시작은 루트모션 끔(평상시 이동은 KCC가 담당).

        // 무기별 오버라이드 컨트롤러를 적용했다가 되돌릴 기준값 - 조립 시점(프리팹)에 물려 있던 컨트롤러.
        _baseAnimatorController = _animator.runtimeAnimatorController;

        _guardLayerIndex = _animator.GetLayerIndex(_guardLayerName);
        if (_guardLayerIndex < 0)
        {
            Debug.LogWarning($"[{gameObject.name}] Animator Controller에서 '{_guardLayerName}' 레이어를 못 찾았습니다. 이름이 정확한지 확인하세요.", this);
        }
        else
        {
            _animator.SetLayerWeight(_guardLayerIndex, 0f); // 평소엔 0 - 상반신은 Base Layer(로코모션/공격)가 그대로 보이게.
        }

        // 작성자: 남혜림 // 원거리 조준점 확인을 위해 추가
        if (_aimPoint == null)
        {
            Debug.LogError($"[{gameObject.name}] 조준점이 어사인되지 않았습니다. 원거리 공격이 발밑을 겨냥하게 됩니다. 확인바랍니다.", this);
        }
    }

    private void Update()
    {
        UpdateHitBoxWindow();
        UpdateComboWindowPoint();
        UpdateJumpLiftOff();
        UpdateDodgeInvincibleEndPoint();
        UpdateLandRecoveryPoint();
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

    /// <summary>판정 구간이 열린 순간 발행된다. 구독자(PlayerController)가 히트박스와 트레일을 켠다.</summary>
    public event Action OnHitBoxWindowOpened;

    /// <summary>판정 구간이 닫힌 순간 발행된다.</summary>
    public event Action OnHitBoxWindowClosed;

    /// <summary>지금 판정 구간 안인지.</summary>
    public bool IsHitBoxWindowOpen => _isHitBoxWindowOpen;

    /// <summary>지금 열려 있는 판정 구간이 콤보의 마지막 타(_finalAttackStateTag)인지.</summary>
    public bool IsFinalAttackHitBoxOpen => _isFinalAttackHitBoxOpen;

    /// <summary>콤보의 마지막 타 판정 구간이 열린 순간 발행된다. 일반 OnHitBoxWindowOpened와 함께 발행된다.</summary>
    public event Action OnFinalAttackHitBoxOpened;

    /// <summary>콤보의 마지막 타 판정 구간이 닫힌 순간 발행된다.</summary>
    public event Action OnFinalAttackHitBoxClosed;

    /// <summary>
    /// 지금 처형 스테이트를 재생 중인지. 판정 구간(IsInsideHitBoxWindow)과 같은 방식으로,
    /// 전환 중에는 GetCurrentAnimatorStateInfo가 아직 이전 스테이트를 가리키므로 들어오는 쪽도 함께 본다.
    /// PlayerController가 이 값을 매 프레임 읽어 이동/입력 잠금을 유지한다.
    /// </summary>
    public bool IsInExecutionState
    {
        get
        {
            if (string.IsNullOrEmpty(_executionStateTag)) return false;

            if (_animator.GetCurrentAnimatorStateInfo(0).IsTag(_executionStateTag)) return true;

            return _animator.IsInTransition(0)
                   && _animator.GetNextAnimatorStateInfo(0).IsTag(_executionStateTag);
        }
    }


    /// <summary>
    /// 처형 스테이트의 재생 위치가 지정한 지점(클립 길이 대비 비율)을 지났는지 판단한다
    /// (전환 중인 다음 스테이트도 함께 보는 것은 IsInExecutionState와 같은 이유다).
    ///
    /// PlayerController가 처형 데미지를 넣을 시점을 잡는 데 쓴다. "스테이트를 빠져나갈 때"가 아니라
    /// 진행률로 잡는 이유는, 앞 처형(리포스트)과 뒤 처형(백스탭)이 같은 처형 스테이트를 쓰기 때문이다 -
    /// 같은 비율을 보면 두 경우의 데미지 시점이 스윙 대비 항상 같은 자리에 놓인다.
    /// </summary>
    /// <param name="normalizedPoint">데미지를 넣을 재생 위치 (0~1, 클립 길이 대비 비율).</param>
    /// <returns>그 지점을 지났으면 true. 처형 스테이트가 아니면 false.</returns>
    public bool IsPastExecutionPoint(float normalizedPoint)
    {
        if (string.IsNullOrEmpty(_executionStateTag)) return false;

        if (IsPastExecutionPoint(_animator.GetCurrentAnimatorStateInfo(0), normalizedPoint)) return true;

        return _animator.IsInTransition(0)
               && IsPastExecutionPoint(_animator.GetNextAnimatorStateInfo(0), normalizedPoint);
    }

    /// <summary>지정한 스테이트가 처형 스테이트이고, 그 재생 위치가 지정 지점을 지났는지.</summary>
    /// <param name="stateInfo">검사할 스테이트 정보.</param>
    /// <param name="normalizedPoint">데미지를 넣을 재생 위치 (0~1).</param>
    private bool IsPastExecutionPoint(AnimatorStateInfo stateInfo, float normalizedPoint)
    {
        if (!stateInfo.IsTag(_executionStateTag)) return false;

        return stateInfo.normalizedTime >= normalizedPoint;
    }


    /// <summary>
    /// 지금 부활(일어나기) 스테이트를 재생 중인지. 판별 방식은 IsInExecutionState와 같다.
    /// PlayerController가 이 값을 읽어 부활 모션이 끝날 때까지 이동/공격/점프 잠금을 유지한다.
    /// </summary>
    public bool IsInReviveState
    {
        get
        {
            if (string.IsNullOrEmpty(_reviveStateTag)) return false;

            if (_animator.GetCurrentAnimatorStateInfo(0).IsTag(_reviveStateTag)) return true;

            return _animator.IsInTransition(0)
                   && _animator.GetNextAnimatorStateInfo(0).IsTag(_reviveStateTag);
        }
    }


    /// <summary>
    /// 지금 구르기 스테이트를 재생 중인지. 판별 방식은 IsInReviveState와 같다.
    /// PlayerController가 이 값을 읽어, 구르기 스테이트를 벗어난 뒤에는 루트모션 이동을 그만둔다 -
    /// 다른 스테이트로 넘어간 뒤의 이동량은 구르기의 것이 아니고, 정규화 배율까지 곱하면 순간이동처럼 튄다.
    /// </summary>
    public bool IsInDodgeState
    {
        get
        {
            if (string.IsNullOrEmpty(_dodgeStateTag)) return false;

            if (_animator.GetCurrentAnimatorStateInfo(0).IsTag(_dodgeStateTag)) return true;

            return _animator.IsInTransition(0)
                   && _animator.GetNextAnimatorStateInfo(0).IsTag(_dodgeStateTag);
        }
    }


    /// <summary>
    /// 지금 아이템 행동(마시기·사용·투척) 스테이트를 재생 중인지. 판별 방식은 IsInReviveState와 같다.
    /// PlayerController가 이 값을 읽어 모션이 끝날 때까지 이동/공격/점프 잠금을 유지한다.
    /// </summary>
    public bool IsInItemActionState
    {
        get
        {
            if (string.IsNullOrEmpty(_itemActionStateTag)) return false;

            if (_animator.GetCurrentAnimatorStateInfo(0).IsTag(_itemActionStateTag)) return true;

            return _animator.IsInTransition(0)
                   && _animator.GetNextAnimatorStateInfo(0).IsTag(_itemActionStateTag);
        }
    }


    /// <summary>
    /// 매 프레임 지금 재생 중인 클립을 직접 보고 판정 구간 여부를 갱신한다.
    ///
    /// 공격을 지시한 시점부터 타이머를 돌리는 방식으로는 맞출 수 없다 - 입력 타이밍이나 전환 조건 때문에
    /// 모션이 늦게 시작하면 타이머만 먼저 흘러, 정작 칼이 나가는 구간에는 판정이 이미 닫혀 있다.
    /// 재생 위치를 매 프레임 다시 읽으면 모션이 언제 시작하든 항상 그 모션에 맞춰진다.
    /// 또한 "그 프레임을 지나갈 때 한 번" 오는 Animation Event와 달리 상태를 보는 방식이라,
    /// 프레임이 튀어도 다음 프레임에 구간 안으로 잡히므로 판정을 통째로 잃지 않는다.
    /// </summary>
    private void UpdateHitBoxWindow()
    {
        bool shouldBeOpen = IsInsideHitBoxWindow();
        bool shouldFinalBeOpen = shouldBeOpen && IsInsideFinalAttackHitBoxWindow();

        if (shouldBeOpen != _isHitBoxWindowOpen)
        {
            _isHitBoxWindowOpen = shouldBeOpen;

            if (shouldBeOpen) OnHitBoxWindowOpened?.Invoke();
            else OnHitBoxWindowClosed?.Invoke();
        }

        if (shouldFinalBeOpen == _isFinalAttackHitBoxOpen) return;

        _isFinalAttackHitBoxOpen = shouldFinalBeOpen;

        if (shouldFinalBeOpen) OnFinalAttackHitBoxOpened?.Invoke();
        else OnFinalAttackHitBoxClosed?.Invoke();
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


    /// <summary>지정한 스테이트가 공격(또는 콤보 마지막 타) 스테이트이고, 그 재생 위치가 판정 구간 안인지.</summary>
    /// <param name="stateInfo">검사할 스테이트 정보.</param>
    /// <returns>판정이 열려 있어야 하면 true.</returns>
    private bool IsInsideHitBoxWindow(AnimatorStateInfo stateInfo)
    {
        if (!IsAttackTag(stateInfo)) return false;

        // 재생이 끝난 스테이트는 normalizedTime이 1을 넘어 계속 커지므로 End 비교에서 자연히 걸러진다.
        float progress = stateInfo.normalizedTime;

        return progress >= _hitBoxWindowStart && progress < _hitBoxWindowEnd;
    }


    /// <summary>
    /// 지금 열려 있는 판정 구간이 콤보의 마지막 타(_finalAttackStateTag)인지 판단한다.
    /// IsInsideHitBoxWindow와 별개로 검사하는 이유는, 판정 구간 자체는 열려 있어야 하고(공통 조건은 위에서 이미 확인)
    /// 그중 "이 스테이트가 마지막 타인가"만 추가로 가려내면 되기 때문이다.
    /// </summary>
    private bool IsInsideFinalAttackHitBoxWindow()
    {
        if (IsFinalAttackTag(_animator.GetCurrentAnimatorStateInfo(0))) return true;

        return _animator.IsInTransition(0)
               && IsFinalAttackTag(_animator.GetNextAnimatorStateInfo(0));
    }


    /// <summary>지정한 스테이트가 일반 공격 태그(_attackStateTag) 또는 마지막 타 태그(_finalAttackStateTag) 중 하나인지.</summary>
    private bool IsAttackTag(AnimatorStateInfo stateInfo)
    {
        return stateInfo.IsTag(_attackStateTag) || IsFinalAttackTag(stateInfo);
    }


    /// <summary>지정한 스테이트가 콤보의 마지막 타 태그(_finalAttackStateTag)인지. 태그를 비워두면 항상 false.</summary>
    private bool IsFinalAttackTag(AnimatorStateInfo stateInfo)
    {
        return !string.IsNullOrEmpty(_finalAttackStateTag) && stateInfo.IsTag(_finalAttackStateTag);
    }

    #endregion


    #region Combo Window Point

    /// <summary>
    /// 공격 클립 안에서 "타격 판정이 끝나고 복귀 자세로 들어가는" 지점을 알려주는 이벤트.
    /// 대부분의 공격 클립은 끝에 기본 자세로 돌아오는 동작이 포함돼 있어서, 클립 전체 길이를 기다렸다가
    /// 다음 콤보를 이어붙이면 "복귀했다가 다시 휘두르는" 끊기는 느낌이 난다. 이 지점을 지나면
    /// 다음 타 입력이 버퍼링돼 있을 때 복귀 동작을 건너뛰고 바로 이어붙일 수 있다.
    ///
    /// 기준점은 _hitBoxWindowEnd를 그대로 쓴다 - 판정이 닫히는 순간이 곧 복귀 동작의 시작이라
    /// 두 값을 따로 두면 같은 지점을 두 번 관리하게 되고 어긋날 여지만 생긴다.
    /// </summary>
    public event Action OnComboWindowOpen;

    /// <summary>
    /// 매 프레임 지금 재생 중인 클립을 보고 콤보 윈도우 지점을 지났는지 갱신한다.
    /// 새 공격 상태로 전환되면 normalizedTime이 다시 0 근처로 리셋되므로, 별도 처리 없이 다음 타에도 재무장된다.
    /// </summary>
    private void UpdateComboWindowPoint()
    {
        bool isPast = IsPastComboWindowPoint();

        if (isPast == _isComboWindowPointPassed) return;

        _isComboWindowPointPassed = isPast;

        if (isPast) OnComboWindowOpen?.Invoke();
    }

    /// <summary>
    /// 현재 재생 위치가 콤보 윈도우 지점을 지났는지 판단한다.
    /// 전환 중에는 GetCurrentAnimatorStateInfo가 아직 넘어오기 전 스테이트를 가리키므로 들어오는 쪽도 함께 본다.
    /// </summary>
    private bool IsPastComboWindowPoint()
    {
        if (IsPastComboWindowPoint(_animator.GetCurrentAnimatorStateInfo(0))) return true;

        return _animator.IsInTransition(0)
               && IsPastComboWindowPoint(_animator.GetNextAnimatorStateInfo(0));
    }

    /// <summary>지정한 스테이트가 공격(또는 콤보 마지막 타) 스테이트이고, 그 재생 위치가 판정 종료 지점을 지났는지.</summary>
    /// <param name="stateInfo">검사할 스테이트 정보.</param>
    /// <returns>콤보 윈도우가 열려 있어야 하면 true.</returns>
    private bool IsPastComboWindowPoint(AnimatorStateInfo stateInfo)
    {
        if (!IsAttackTag(stateInfo)) return false;

        return stateInfo.normalizedTime >= _hitBoxWindowEnd;
    }

    #endregion


    #region Jump Lift-Off

    /// <summary>
    /// 웅크림이 끝나고 실제로 몸이 떠오르기 시작하는 순간을 알려주는 이벤트.
    /// 입력 즉시 수직 속도를 주면 아직 웅크리는 모션인데 몸이 떠 있게 되므로, 이 시점에 맞춰
    /// PlayerController가 수직 속도를 적용한다.
    ///
    /// 도약 모션이 웅크림/도약 두 스테이트로 나뉘어 있고 그 사이 전이가 Exit Time으로만 걸려 있어,
    /// "웅크림이 언제 끝나는가"는 클립 길이(와 재생 속도)만 아는 정보다. 그래서 코드가 타이머로 흉내내지 않고
    /// 도약 스테이트 진입 자체를 감시한다 - 클립을 갈아끼우거나 속도를 바꿔도 자동으로 따라간다.
    /// 진입 여부만 보면 되므로 HitBox Window와 달리 재생 위치 비율은 쓰지 않는다.
    /// </summary>
    public event Action OnJumpLiftOff;

    /// <summary>매 프레임 도약 스테이트 진입 여부를 갱신한다. 들어간 순간 한 번만 이륙을 통지한다.</summary>
    private void UpdateJumpLiftOff()
    {
        bool isInJumpState = IsInJumpState();

        if (isInJumpState == _isInJumpState) return;

        _isInJumpState = isInJumpState;

        if (isInJumpState) OnJumpLiftOff?.Invoke();
    }

    /// <summary>지금 도약 스테이트 안인지 판단한다 (전환 중인 다음 스테이트도 함께 확인).</summary>
    private bool IsInJumpState()
    {
        if (_animator.GetCurrentAnimatorStateInfo(0).IsTag(_jumpStateTag)) return true;

        return _animator.IsInTransition(0)
               && _animator.GetNextAnimatorStateInfo(0).IsTag(_jumpStateTag);
    }

    #endregion


    #region Dodge Invincible Window

    /// <summary>
    /// 구르기 무적 구간이 끝나는 시점 통지.
    /// PlayerController가 구독해 무적을 조기 종료한다 (코루틴의 DodgeIFrame 경과 타이머는 폴백으로 남는다).
    /// 상태 단위로 재생 위치를 직접 감시하므로, DodgeStrafe(블렌드트리)에서도 상태당 한 번만 발행된다
    /// (기존 Animation Event 방식은 블렌드된 클립 수만큼 중복 발화했었다).
    /// </summary>
    public event Action OnDodgeInvincibleEnd;

    /// <summary>매 프레임 재생 위치를 보고 무적 종료 지점을 지났는지 갱신한다.</summary>
    private void UpdateDodgeInvincibleEndPoint()
    {
        bool isPast = IsPastDodgeInvincibleEndPoint();

        if (isPast == _isDodgeInvincibleEndPointPassed) return;

        _isDodgeInvincibleEndPointPassed = isPast;

        if (isPast) OnDodgeInvincibleEnd?.Invoke();
    }

    /// <summary>현재 재생 위치가 구르기 무적 종료 지점을 지났는지 판단한다 (전환 중인 다음 스테이트도 함께 확인).</summary>
    private bool IsPastDodgeInvincibleEndPoint()
    {
        if (IsPastDodgeInvincibleEndPoint(_animator.GetCurrentAnimatorStateInfo(0))) return true;

        return _animator.IsInTransition(0)
               && IsPastDodgeInvincibleEndPoint(_animator.GetNextAnimatorStateInfo(0));
    }

    /// <summary>지정한 스테이트가 구르기 스테이트이고, 그 재생 위치가 무적 종료 지점을 지났는지.</summary>
    /// <param name="stateInfo">검사할 스테이트 정보.</param>
    /// <returns>무적을 종료해야 하면 true.</returns>
    private bool IsPastDodgeInvincibleEndPoint(AnimatorStateInfo stateInfo)
    {
        if (!stateInfo.IsTag(_dodgeStateTag)) return false;

        return stateInfo.normalizedTime >= _dodgeInvincibleEndPoint;
    }

    #endregion


    #region Land Recovery

    /// <summary>
    /// 착지 경직이 풀려 이동 입력을 다시 받아도 되는 시점 통지.
    /// 착지 모션이 재생되는 동안 이동을 잠그지 않으면 착지 자세인 채로 미끄러지므로 잠갔다가, 이 시점에 푼다.
    ///
    /// 가벼운 착지와 무거운 착지는 클립 길이가 서로 다른데, 비율 기준이라 각자 자기 길이에 맞춰 풀린다 -
    /// 잠금 시간을 클립별로 따로 재서 맞추던 것을 클립이 직접 알려주는 구조로 바꾼 것.
    /// PlayerController의 잠금 코루틴은 착지 스테이트 진입 자체가 실패했을 때를 대비한 폴백으로 남는다.
    /// </summary>
    public event Action OnLandRecovered;

    /// <summary>매 프레임 재생 위치를 보고 착지 경직 해제 지점을 지났는지 갱신한다.</summary>
    private void UpdateLandRecoveryPoint()
    {
        bool isPast = IsPastLandRecoveryPoint();

        if (isPast == _isLandRecoveryPointPassed) return;

        _isLandRecoveryPointPassed = isPast;

        if (isPast) OnLandRecovered?.Invoke();
    }

    /// <summary>현재 재생 위치가 착지 경직 해제 지점을 지났는지 판단한다 (전환 중인 다음 스테이트도 함께 확인).</summary>
    private bool IsPastLandRecoveryPoint()
    {
        if (IsPastLandRecoveryPoint(_animator.GetCurrentAnimatorStateInfo(0))) return true;

        return _animator.IsInTransition(0)
               && IsPastLandRecoveryPoint(_animator.GetNextAnimatorStateInfo(0));
    }

    /// <summary>지정한 스테이트가 착지 스테이트이고, 그 재생 위치가 경직 해제 지점을 지났는지.</summary>
    /// <param name="stateInfo">검사할 스테이트 정보.</param>
    /// <returns>이동 잠금을 풀어야 하면 true.</returns>
    private bool IsPastLandRecoveryPoint(AnimatorStateInfo stateInfo)
    {
        if (!stateInfo.IsTag(_landStateTag)) return false;

        return stateInfo.normalizedTime >= _landRecoveryPoint;
    }

    #endregion


    #region Weapon Animator Override

    /// <summary>
    /// 무기별 오버라이드 컨트롤러를 적용한다. Player.EquipWeapon/Unequip이 무기가 바뀔 때마다 호출한다.
    /// 이 클래스는 어떤 무기가 이 컨트롤러를 요구하는지 모른 채로 남는다 - 무기 id ↔ 오버라이드 매핑은
    /// Player가 들고 있고, 여기서는 "받은 컨트롤러를 적용한다(또는 없으면 기본으로 되돌린다)"만 담당한다.
    ///
    /// 주의: runtimeAnimatorController를 갈아끼우는 순간 Animator 재생 상태가 리셋된다 -
    /// 공격·스킬 등 모션 재생 중에는 호출하지 말 것 (대기 상태에서만 호출).
    /// </summary>
    /// <param name="overrideController">적용할 오버라이드 컨트롤러. null이면 베이스 컨트롤러로 되돌아간다(맨손 등 매핑이 없는 경우).</param>
    public void ApplyAnimatorOverride(AnimatorOverrideController overrideController)
    {
        _animator.runtimeAnimatorController = overrideController != null
            ? (RuntimeAnimatorController)overrideController
            : _baseAnimatorController;
    }

    #endregion


    #region Root Motion

    /// <summary>
    /// 루트모션 사용 여부를 토글한다.
    /// true: 공격 등 모션 이동을 적용 (PlayerController가 ConsumeRootMotionDelta로 가져가 KCC로 이동).
    /// false: 평상시. KCC가 위치를 제어.
    /// </summary>
    public void SetRootMotion(bool use)
    {
        _useRootMotion = use;
        _animator.applyRootMotion = use;
        if (!use) _pendingRootMotion = Vector3.zero; // 끌 때 잔여 이동량 폐기.
    }

    /// <summary>
    /// 루트모션이 켜진 동안 애니메이션이 만든 이동량을 누적한다.
    /// applyRootMotion이 true인 프레임에만 Unity가 이 콜백을 호출한다.
    /// 여기서 직접 위치를 옮기지 않고 누적만 해, PlayerController가 KCC를 통해 충돌 처리와 함께 이동하게 한다.
    /// </summary>
    private void OnAnimatorMove()
    {
        if (!_useRootMotion) return;
        _pendingRootMotion += _animator.deltaPosition;
    }

    /// <summary>누적된 루트모션 이동량을 반환하고 초기화한다. PlayerController가 매 프레임 호출해 KCC로 이동시킨다.</summary>
    public Vector3 ConsumeRootMotionDelta()
    {
        Vector3 delta = _pendingRootMotion;
        _pendingRootMotion = Vector3.zero;
        return delta;
    }

    /// <summary>현재 루트모션으로 이동 중인지.</summary>
    public bool IsRootMotionActive => _useRootMotion;

    #endregion


    /// <summary>
    /// 매 프레임(또는 FixedUpdate) PlayerController가 호출해서 Locomotion 값을 갱신한다.
    /// moveX/moveY: 캐릭터 로컬 기준 이동 방향 (-1~1) - 락온 중 스트레이프 2D 블렌드트리용.
    /// 기본값 0이라 기존 3인자 호출부(스태거/구르기/처형/루트모션 분기)는 수정 없이 그대로 동작한다.
    /// </summary>
    public void UpdateLocomotion(float speed, bool isGrounded, float verticalVelocity, float moveX = 0f, float moveY = 0f)
    {
        _animator.SetFloat(SpeedHash, speed, _speedDampTime, Time.deltaTime);
        _animator.SetBool(IsGroundedHash, isGrounded);
        _animator.SetFloat(VerticalVelocityHash, verticalVelocity);
        _animator.SetFloat(MoveXHash, moveX, _speedDampTime, Time.deltaTime);
        _animator.SetFloat(MoveYHash, moveY, _speedDampTime, Time.deltaTime);

        _lastSpeed = speed;
        _lastIsGrounded = isGrounded;
        _lastVerticalVelocity = verticalVelocity;
        _lastMoveX = moveX;
        _lastMoveY = moveY;
    }


    #region Network Bridge

    /// <summary>
    /// 재생한 동작을 알린다. 원격에 그대로 재현해야 하는 것만 발행하며, 구독자는 PlayerNetworkSync뿐이다.
    /// 이 이벤트는 단방향 통지일 뿐이라 PlayerActor는 네트워크를 모른 채로 남는다.
    /// </summary>
    public event Action<PlayerNetworkAction, float> OnActionPlayed;


    /// <summary>
    /// 마지막으로 반영한 Locomotion 값을 그대로 돌려준다.
    /// 소유 클라이언트가 이 값을 읽어 원격에 보내고, 원격은 받은 값으로 UpdateLocomotion을 다시 호출한다.
    /// </summary>
    /// <param name="speed">수평 이동 속도.</param>
    /// <param name="isGrounded">접지 여부.</param>
    /// <param name="verticalVelocity">수직 속도.</param>
    /// <param name="moveX">캐릭터 로컬 기준 좌우 이동 성분.</param>
    /// <param name="moveY">캐릭터 로컬 기준 전후 이동 성분.</param>
    public void GetLocomotion(out float speed, out bool isGrounded, out float verticalVelocity, out float moveX, out float moveY)
    {
        speed = _lastSpeed;
        isGrounded = _lastIsGrounded;
        verticalVelocity = _lastVerticalVelocity;
        moveX = _lastMoveX;
        moveY = _lastMoveY;
    }


    /// <summary>동작 통지를 발행한다. 구독자가 없으면 아무 일도 일어나지 않는다.</summary>
    /// <param name="action">재생한 동작의 종류.</param>
    /// <param name="value">동작에 딸린 값(데미지량·착지 종류·on/off 등). 값이 없는 동작은 0.</param>
    private void RaiseAction(PlayerNetworkAction action, float value = 0f)
    {
        OnActionPlayed?.Invoke(action, value);
    }

    #endregion

    /// <summary>
    /// 락온 상태를 Animator에 반영한다 - 일반 로코모션(Speed 1D)과 스트레이프 로코모션(MoveX/MoveY 2D)
    /// 블렌드트리 전환 조건으로 쓴다. 락온 중 옆걸음/뒷걸음이 앞걸음 모션으로 미끄러지지 않게 하는 용도.
    /// </summary>
    public void SetLockOn(bool isLockedOn)
    {
        _animator.SetBool(IsLockOnHash, isLockedOn);
        RaiseAction(PlayerNetworkAction.LockOn, isLockedOn ? 1f : 0f);
    }

    /// <summary>점프 시작 시 1회 호출. 주의: 이 트리거는 도약 모션(웅크림 포함)을 시작할 뿐이고,
    /// 실제 이륙(수직 속도 적용)은 OnJumpLiftOff(재생 위치 감시)가 알려주는 시점에 PlayerController가 처리한다.</summary>
    public void PlayJump()
    {
        _animator.SetTrigger(JumpHash);
        RaiseAction(PlayerNetworkAction.Jump);
    }

    /// <summary>
    /// 착지 종류를 세팅한다 (0 = 가벼운 착지, 1 = 무거운 착지). PlayerController가 착지 "프레임"에
    /// 최고 낙하 속도를 보고 결정해서 호출한다. 반드시 UpdateLocomotion(IsGrounded 갱신)보다 먼저 호출해야
    /// AirLoop -> Land 전이 조건이 같은 프레임에 올바른 값을 읽는다.
    /// </summary>
    public void SetLandType(int landType)
    {
        _animator.SetInteger(LandTypeHash, landType);
        RaiseAction(PlayerNetworkAction.LandType, landType);
    }

    /// <summary>구르기 시작 시 1회 호출.</summary>
    public void PlayDodge()
    {
        // 직전 구르기의 복귀 구간을 끊고 이어 구르는 경우(PlayerController.CancelDodgeRecovery), 그쪽이 세운
        // 취소 트리거가 아직 소비되지 않은 채로 남아 있다. 지우지 않으면 방금 건 Dodge를 그 트리거가 곧바로
        // Locomotion으로 끌어내, 연속 구르기가 통째로 씹히고 제자리에 멈춘 것처럼 보인다
        // (루트모션으로 이동하므로 Dodge 스테이트 밖에서는 이동량 자체가 0이다).
        // PlayLightAttack / PlayHeavyAttack이 같은 이유로 하는 처리와 동일하다.
        _animator.ResetTrigger(AttackCancelHash);
        _animator.SetTrigger(DodgeHash);
        RaiseAction(PlayerNetworkAction.Dodge);
    }

    /// <summary>피격 시 1회 호출 (히트 리액션 재생). damage: 맞은 데미지량 - Animator가 이 값을 보고 리액션 모션(약한 휘청/크게 넘어짐 등)을 분기한다.</summary>
    public void PlayHit(float damage)
    {
        _animator.SetFloat(DamageValueHash, damage); // Trigger보다 먼저 세팅해야 같은 프레임 전환 조건에서 값을 읽을 수 있다.
        _animator.SetTrigger(HitHash);
        RaiseAction(PlayerNetworkAction.Hit, damage);
    }


    /// <summary>
    /// 아직 소비되지 않은 피격 트리거를 취소한다 (피격 직후 구르기/패리로 빠져나갈 때).
    /// 트리거는 소비될 때까지 큐에 남아 있어, 그냥 두면 구르기 모션이 끝난 뒤 뒤늦게 히트 모션이 재생된다.
    /// 이미 Hit 스테이트로 전이가 끝난 뒤라면 이 호출만으로는 끊기지 않는다 -
    /// Animator에서 Hit -> Dodge/Parry 전이의 Has Exit Time을 꺼야 즉시 넘어간다.
    /// </summary>
    public void CancelHitReaction()
    {
        _animator.ResetTrigger(HitHash);
        RaiseAction(PlayerNetworkAction.CancelHitReaction);
    }

    /// <summary>패리 시도 시 1회 호출. 공격과 같은 트리거 방식이며, 이 모션이 재생되는 동안이 패리 유효 구간이 된다.</summary>
    public void PlayParry()
    {
        _animator.SetTrigger(ParryHash);
        RaiseAction(PlayerNetworkAction.Parry);
    }

    /// <summary>
    /// 가드로 공격을 막았을 때 1회 호출. 피격과 같은 Hit 트리거를 쓰되,
    /// 가드 레이어(IsGuarding으로 가중치가 켜진 상태)의 가드 피격 모션이 상반신을 덮는다.
    /// 실제 데미지는 무효화됐으므로 DamageValue는 0을 넣어 가장 약한 리액션으로 분기시킨다.
    /// </summary>
    public void PlayGuardHit()
    {
        _animator.SetFloat(DamageValueHash, NoDamageReactionValue);
        _animator.SetTrigger(HitHash);
        RaiseAction(PlayerNetworkAction.GuardHit);
    }

    /// <summary>스태거(포이즈 파괴) 상태 유지 여부. EnemyActor.SetStaggered와 동일한 패턴 - 지속 상태라 트리거가 아닌 bool.</summary>
    public void SetStaggered(bool isStaggered)
    {
        _animator.SetBool(IsStaggeredHash, isStaggered);
        RaiseAction(PlayerNetworkAction.Staggered, isStaggered ? 1f : 0f);
    }

    /// <summary>
    /// 가드 자세 유지 여부. 상반신 레이어(Avatar Mask로 다리 제외)의 IsGuarding 파라미터를 세팅한다.
    /// 하반신(이동)은 계속 Base Layer의 Locomotion을 따르고, 이 값은 그 위에 덧씌워지는 상반신 레이어만 바꾼다 -
    /// 그래서 가드를 든 채로 걸어도 다리는 정상 걷기, 상반신만 가드 자세가 된다.
    /// (Animator Controller에 상반신 전용 레이어 + Avatar Mask 설정이 되어 있어야 실제로 반영된다.)
    /// </summary>
    public void SetGuarding(bool isGuarding)
    {
        _animator.SetBool(IsGuardingHash, isGuarding);

        RaiseAction(PlayerNetworkAction.Guarding, isGuarding ? 1f : 0f);

        if (_guardLayerIndex < 0) return; // Awake에서 레이어를 못 찾았으면 무시 (경고는 이미 떴다).
        _animator.SetLayerWeight(_guardLayerIndex, isGuarding ? 1f : 0f);
    }

    /// <summary>스태거 중 크리티컬(처형)을 당했을 때 1회 재생. 플레이어는 뒤잡 연출이 없어 방향 구분 없이 이 하나만 쓴다.</summary>
    public void PlayFrontCritical()
    {
        _animator.SetTrigger(FrontCriticalHash);
        RaiseAction(PlayerNetworkAction.FrontCritical);
    }

    /// <summary>내가 대상을 앞에서 처형(리포스트)할 때 1회 재생. PlayFrontCritical(당하는 쪽)과 헷갈리지 말 것.</summary>
    public void PlayFrontExecutionAttack()
    {
        _animator.SetTrigger(FrontExecutionAttackHash);
        RaiseAction(PlayerNetworkAction.FrontExecutionAttack);
    }

    /// <summary>내가 대상을 뒤에서 처형(백스탭)할 때 1회 재생. 대상(적)이 당하는 애니메이션과는 별개다.</summary>
    public void PlayBackExecutionAttack()
    {
        _animator.SetTrigger(BackExecutionAttackHash);
        RaiseAction(PlayerNetworkAction.BackExecutionAttack);
    }

    /// <summary>약공 입력을 Animator에 트리거로 전달한다. 콤보 연결(몇 타로 이어질지)은 Animator Transition이 관리한다.</summary>
    public void PlayLightAttack()
    {
        _animator.ResetTrigger(AttackCancelHash); // 공격 종료 시 세팅된 취소 트리거가 아직 소비 안 됐을 때, 새 공격이 즉시 취소되지 않도록 먼저 지운다.
        _animator.SetTrigger(LightAttackHash);
        RaiseAttackStarted(PlayerAttackKind.Light);
        RaiseAction(PlayerNetworkAction.LightAttack);
    }

    /// <summary>강공 입력을 Animator에 트리거로 전달한다. 콤보 연결(몇 타로 이어질지)은 Animator Transition이 관리한다.</summary>
    public void PlayHeavyAttack()
    {
        _animator.ResetTrigger(AttackCancelHash); // 공격 종료 시 세팅된 취소 트리거가 아직 소비 안 됐을 때, 새 공격이 즉시 취소되지 않도록 먼저 지운다.
        _animator.SetTrigger(HeavyAttackHash);
        RaiseAttackStarted(PlayerAttackKind.Heavy);
        RaiseAction(PlayerNetworkAction.HeavyAttack);
    }

    /// <summary>
    /// 무기 스킬을 사용했을 때 1회 발행된다. 약공/강공의 OnAttackStarted와 별개 이벤트로 둔 이유는,
    /// 무기 스킬은 콤보 체계(PlayerAttackKind) 밖의 독립 동작이기 때문이다 - 처형이 별도 Play 메서드를
    /// 쓰는 것과 같은 이유. 이펙트 바인더 등이 구독해 시전 이펙트를 재생한다.
    /// </summary>
    public event Action OnWeaponSkillStarted;

    /// <summary>캐릭터 고유 스킬을 사용했을 때 1회 발행된다. OnWeaponSkillStarted와 같은 이유로 별도 이벤트다.</summary>
    public event Action OnPlayerSkillStarted;

    /// <summary>
    /// 무기 스킬 입력 시 1회 호출. 이 메서드는 트리거 재생 + 네트워크 중계 + 이펙트 통지까지만 담당한다 -
    /// 실제 스킬 효과(투사체 스폰, 버프 적용, 추가 히트박스 등)는 이 트리거 이후 애니메이션 이벤트나
    /// OnWeaponSkillStarted 구독 지점에 이어붙일 것.
    /// </summary>
    public void PlayWeaponSkill()
    {
        _animator.ResetTrigger(AttackCancelHash); // 공격과 동일한 이유 - 소비 안 된 취소 트리거가 스킬 모션을 즉시 끊는 것 방지.
        _animator.SetTrigger(WeaponSkillHash);
        RaiseAction(PlayerNetworkAction.WeaponSkill);
        OnWeaponSkillStarted?.Invoke();
    }

    /// <summary>캐릭터 고유 스킬 입력 시 1회 호출. PlayWeaponSkill과 동일한 구조.</summary>
    public void PlayPlayerSkill()
    {
        _animator.ResetTrigger(AttackCancelHash);
        _animator.SetTrigger(PlayerSkillHash);
        RaiseAction(PlayerNetworkAction.PlayerSkill);
        OnPlayerSkillStarted?.Invoke();
    }

    /// <summary>
    /// 사망 시 1회 호출. damage 크기에 따라 Animator가 Die / Die_BigDamage로 분기한다.
    /// 트리거를 켜기 전에 Hit과 Revive를 먼저 지운다 - 둘 다 소비될 때까지 큐에 남아 있어,
    /// 그냥 두면 사망 상태로 들어간 다음 프레임에 뒤늦게 소비되며 사망 모션 밖으로 끌어낸다.
    /// (죽는 히트에서도 OnDamaged가 OnDied보다 먼저 오므로 Hit은 거의 항상 켜져 있다)
    /// </summary>
    /// <param name="damage">사망을 유발한 데미지량. Animator의 DamageValue로 전달돼 리액션을 가른다.</param>
    public void PlayDead(float damage)
    {
        CancelHitReaction();
        _animator.ResetTrigger(ReviveHash);

        _animator.SetFloat(DamageValueHash, damage); // 트리거보다 먼저 세팅해야 같은 프레임 전환 조건에서 값을 읽을 수 있다.
        _animator.SetTrigger(DeadHash);
        RaiseAction(PlayerNetworkAction.Dead, damage);
    }


    /// <summary>
    /// 부활 시 1회 호출. Die / Die_BigDamage에서 Locomotion으로 되돌린다.
    /// 소비되지 않은 Dead가 남으면 부활 직후 다시 사망 상태로 끌려가므로 함께 지운다.
    /// </summary>
    public void PlayRevive()
    {
        _animator.ResetTrigger(DeadHash);
        _animator.SetTrigger(ReviveHash);
        RaiseAction(PlayerNetworkAction.Revive);
    }

    #region Item Action

    /// <summary>성배병 등 소비 아이템을 마시는 모션 1회 재생.</summary>
    public void PlayDrinkItem()
    {
        _animator.SetTrigger(DrinkHash);
        RaiseAction(PlayerNetworkAction.ItemDrink);
    }

    /// <summary>일반 아이템 사용 모션 1회 재생.</summary>
    public void PlayUseItem()
    {
        _animator.SetTrigger(UseItemHash);
        RaiseAction(PlayerNetworkAction.ItemUse);
    }

    /// <summary>투척 아이템 사용 모션 1회 재생.</summary>
    public void PlayThrowItem()
    {
        _animator.SetTrigger(ThrowItemHash);
        RaiseAction(PlayerNetworkAction.ItemThrow);
    }

    #endregion

    /// <summary>
    /// 진행 중인 공격을 즉시 중단하고 Locomotion으로 강제 전이시킨다 (Any State -> Locomotion, 조건: AttackCancel).
    /// 기존의 Has Exit Time 전이(클립 끝까지 재생됐을 때 자연 복귀)와는 별개의 전이다 -
    /// 이건 "지금 당장, 클립 진행률과 무관하게" 끊어야 할 때(구르기 캔슬, 이동으로 복귀 자세 스킵 등) 쓴다.
    /// </summary>
    public void CancelAttack()
    {
        _animator.SetTrigger(AttackCancelHash);
        RaiseAction(PlayerNetworkAction.CancelAttack);
    }

    /// <summary>
    /// 소비되지 않고 남은 AttackCancel 트리거를 지운다.
    /// Any State -> Locomotion(AttackCancel) 전이가 자기 자신으로는 안 걸리도록 설정된 경우,
    /// 공격 자연 종료 시 세팅한 취소 트리거가 이미 Locomotion이라 소비되지 않고 남아 다음 행동을 취소해버리는 것을 막는다.
    /// </summary>
    public void ResetAttackCancelTrigger()
    {
        _animator.ResetTrigger(AttackCancelHash);
    }

    /// <summary>
    /// 현재 Base Layer에서 재생 중인 State(클립)의 길이를 반환한다.
    /// SetTrigger 직후 같은 프레임에는 전환이 끝나지 않아 부정확할 수 있어, 호출 측에서 한 프레임 대기 후 호출한다.
    /// </summary>
    public float GetCurrentStateLength()
    {
        return _animator.GetCurrentAnimatorStateInfo(0).length;
    }


    /// <summary>
    /// 지금 재생 중인 State를 컨트롤러까지 포함해 구분하는 키. 클립별로 값을 캐싱해 둘 때 쓴다
    /// (PlayerController가 구르기 클립의 루트모션 이동량을 클립마다 기억하는 용도).
    ///
    /// 컨트롤러 인스턴스 id를 함께 섞는 이유: Black과 White가 서로 다른 컨트롤러를 쓰는데 스테이트 이름이
    /// 같으면 해시가 겹친다. 그대로 쓰면 한 캐릭터가 측정한 값을 다른 캐릭터가 가져다 쓰게 된다.
    /// </summary>
    public long GetCurrentStateKey()
    {
        int controllerId = _animator.runtimeAnimatorController != null
            ? _animator.runtimeAnimatorController.GetInstanceID()
            : 0;

        return ((long)controllerId << 32) | (uint)_animator.GetCurrentAnimatorStateInfo(0).fullPathHash;
    }

    /// <summary>
    /// 공격 모션 재생이 시작된 순간 발행된다(예비 동작 포함). 어떤 종류의 공격인지 함께 넘긴다.
    /// 모션을 실제로 트리거하는 이 클래스가 발행 주체다 - PlayerController가 공격 실행 경로마다
    /// 따로 통지하면 같은 코드가 여러 벌로 갈라진다.
    /// </summary>
    public event Action<PlayerAttackKind> OnAttackStarted;

    /// <summary>
    /// 타격 판정이 열리는 순간(HitBox Window가 열리는 순간과 같은 시점) 발행된다.
    /// 공격 종류를 함께 넘기므로, 공격별로 다른 연출이 필요한 쪽(이펙트 바인더 등)이 이쪽을 구독한다.
    /// </summary>
    public event Action<PlayerAttackKind> OnAttackHitBox;

    /// <summary>
    /// 마지막으로 재생을 시작한 공격의 종류.
    /// 판정 시점(RaiseAttackHitBox)에는 종류 정보가 따로 들어오지 않으므로, 이 값으로 어떤 공격이었는지 되짚는다.
    /// </summary>
    public PlayerAttackKind CurrentAttackKind { get; private set; }


    /// <summary>
    /// 타격 판정이 열린 것을 통지한다. PlayerController가 히트박스를 실제로 켜는 순간 호출한다.
    /// 이 클래스가 스스로 부르지 않는 이유는, 판정 구간을 아는 쪽이 Controller이기 때문이다 -
    /// 여기서 임의 시점에 쏘면 실제 히트박스 상태와 연출이 어긋난다.
    /// </summary>
    public void RaiseAttackHitBox()
    {
        OnAttackHitBox?.Invoke(CurrentAttackKind);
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


    /// <summary>공격 모션 재생 시작을 기록하고 통지한다. PlayLightAttack/PlayHeavyAttack이 트리거를 쏜 직후 호출한다.</summary>
    private void RaiseAttackStarted(PlayerAttackKind attackKind)
    {
        CurrentAttackKind = attackKind;
        OnAttackStarted?.Invoke(attackKind);
    }

    #region Foot IK

    /// <summary>
    /// 매 IK 프레임 좌/우 발을 실제 지면(계단 포함)에 맞춰 보정한다.
    /// Animator Controller의 해당 레이어에서 "IK Pass"가 켜져 있어야 이 콜백이 호출된다 (레이어별 m_IKOnFeet 체크박스와는 별개 - 그건 휴머노이드 자체 보정용).
    /// 공중에서는 보정하지 않는다 - 도약 중에 없는 지면을 찾아 발을 맞추면 더 부자연스러워진다.
    ///
    /// 루트모션 여부는 더 이상 보지 않는다. 구르기가 루트모션으로 바뀌면서 그 조건을 그대로 두면
    /// 구르기 내내 IK가 꺼지는데, 정작 발이 뜨는 곳이 구르기 끝의 웅크림 구간이라 보정이 필요한 자리다.
    /// 접지 판정이 이미 공중 동작을 걸러주므로 지면에 서 있는 동안에는 켜 둔다.
    /// </summary>
    private void OnAnimatorIK(int layerIndex)
    {
        if (layerIndex != 0) return; // Base Layer에서만 처리 - 다른 레이어의 IK Pass와 중복 적용 방지.

        bool applyFootIK = _animator.GetBool(IsGroundedHash);

        ApplyFootIK(AvatarIKGoal.LeftFoot, applyFootIK, ref _leftFootIKWeight);
        ApplyFootIK(AvatarIKGoal.RightFoot, applyFootIK, ref _rightFootIKWeight);
    }

    /// <summary>
    /// 지정한 발 하나를 보정한다. 애니메이션이 잡은 발 위치 위쪽에서 아래로 레이캐스트해 지면을 찾고,
    /// 지면이 그 발보다 높으면 발을 그 높이로 올린다 (계단/경사).
    ///
    /// 반대로 발이 지면 위에 떠 있는 경우는 _footMaxGroundSnapHeight 안쪽일 때만 내려 붙인다.
    /// 무조건 내리지 않는 이유는 걷기 사이클에서 들어올린 발 밑에도 항상 바닥이 있어서다 - 전부 붙이면
    /// 발을 못 드는 끄는 걸음이 된다. 그래서 "조금 떠 있다 = 원래 딛고 있어야 할 발"로만 해석한다.
    /// (모델의 본 스케일이 아바타 비율과 달라 웅크리는 구간에서 발이 뜨는 것을 메우기 위한 보정이다.
    ///  포즈에 따라 오차가 달라져 임포트 설정의 Offset 하나로는 잡히지 않는다.)
    ///
    /// 보정이 필요 없으면 가중치를 0으로 되돌려 애니메이션 원본 발 위치로 자연스럽게 복귀시킨다.
    /// </summary>
    private void ApplyFootIK(AvatarIKGoal foot, bool shouldApply, ref float currentWeight)
    {
        Vector3 animatedFootPosition = _animator.GetIKPosition(foot);
        Vector3 rayOrigin = animatedFootPosition + Vector3.up * _footRayStartHeight;

        // shouldApply가 false면 Raycast 자체가 호출되지 않아 hit가 대입되지 않으므로, 기본값으로 미리 초기화해둔다
        // (아래에서 hit를 읽는 코드는 hasGround가 true일 때만 실행되지만, 컴파일러는 그 관계를 추적하지 못한다).
        RaycastHit hit = default;
        bool hasGround = shouldApply && Physics.Raycast(
            rayOrigin, Vector3.down, out hit, _footRayStartHeight + _footRayDistance, _groundLayerMask);

        // 발목(IK 목표 지점)이 놓여야 할 높이. 지면에 발목을 직접 붙이면 발이 땅에 파묻히므로 발목 높이를 더한다.
        float targetFootY = hit.point.y + _footAnkleHeight;
        float heightDifference = targetFootY - animatedFootPosition.y; // 양수면 발이 지면보다 낮고(올려야 함), 음수면 떠 있다.

        bool needsLift = hasGround && heightDifference > MinFootLiftHeight;

        // 떠 있는 발을 내려 붙일지. 너무 높이 뜬 발(걷기에서 든 발)은 건드리지 않는다.
        bool needsDrop = hasGround
                         && _footMaxGroundSnapHeight > 0f
                         && heightDifference < -MinFootLiftHeight
                         && heightDifference > -_footMaxGroundSnapHeight;

        float targetWeight = needsLift || needsDrop ? 1f : 0f;
        currentWeight = Mathf.MoveTowards(currentWeight, targetWeight, _footIKWeightLerpSpeed * Time.deltaTime);

        _animator.SetIKPositionWeight(foot, currentWeight);
        _animator.SetIKRotationWeight(foot, currentWeight);

        if ((!needsLift && !needsDrop) || currentWeight <= 0f) return; // 보정할 게 없거나 완전히 꺼졌으면 목표값을 갱신할 필요 없다 (가중치가 0으로 향하며 애니메이션 원본으로 자연히 복귀).

        // 높이만 맞춘다(올리거나 내리거나). 좌우/앞뒤는 애니메이션이 잡은 그대로 둬야 보폭이 흐트러지지 않는다.
        Vector3 targetPosition = animatedFootPosition;
        targetPosition.y = targetFootY;
        _animator.SetIKPosition(foot, targetPosition);

        Quaternion animatedRotation = _animator.GetIKRotation(foot);
        _animator.SetIKRotation(foot, Quaternion.FromToRotation(Vector3.up, hit.normal) * animatedRotation);
    }

    #endregion
}