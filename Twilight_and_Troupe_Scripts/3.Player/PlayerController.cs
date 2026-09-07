using System;
using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.InputSystem;
using Mirror;

/// <summary>
/// 작성자 : 김형진
/// PlayerInputHandler의 이벤트를 구독해 실제 캐릭터 행동(이동, 공격 등)으로 변환한다.
/// 의존 방향: PlayerController -> PlayerInputHandler (단방향).
/// PlayerInputHandler는 PlayerController의 존재를 전혀 모른다.
/// </summary>
[RequireComponent(typeof(PlayerInputHandler))]
public class PlayerController : MonoBehaviour
{
    /// <summary>
    /// 플레이어가 실제로 수행한 행동을 알린다 (입력이 아니라 행동 성립 시점).
    /// 어그로 시스템 등 여러 구독자가 이 이벤트로 플레이어 행동에 반응한다.
    /// 정적 이벤트라 각 적이 개별 플레이어 참조 없이 구독할 수 있다.
    /// 첫 인자(actor)는 행동을 한 플레이어의 Transform. 2인 이상 협동에서 "누가" 행동했는지 구분하기 위해 필요하다.
    /// </summary>
    public static event System.Action<Transform, Vector3, PlayerActionType> OnPlayerAction;

    /// <summary>
    /// 장착 무기가 바뀌었을 때 알린다. 첫 인자는 새로 장착된 장비 슬롯 번호, 둘째 인자는 그 무기 데이터.
    /// 무기 아이콘 등 UI가 나중에 붙을 때 이 이벤트만 구독하면 되도록 미리 열어둔다.
    /// </summary>
    public event Action<int, WeaponData> OnEquippedWeaponChanged;

    // 장비 슬롯 규약(PlayerEquipmentInfo와 공유하는 값): 0~2 무기 / 3~5 탈리스만 / 6~9 소모품.
    private const int FirstWeaponSlotIndex = 0;
    private const int LastWeaponSlotIndex = 2;

    // 빈 슬롯을 뜻하는 아이템 id. PlayerEquipmentInfo가 미장착 슬롯에 넣어두는 값과 같다.
    private const int EmptySlotItemId = 0;

    // 마지막으로 교체해 장착한 무기 슬롯. 아직 교체한 적이 없으면 무기 슬롯 범위 밖(-1)이다.
    // 같은 무기 id가 두 슬롯에 들어 있어도 순환 위치를 잃지 않도록 장착 무기가 아니라 슬롯을 기억한다.
    private int _currentWeaponSlotIndex = -1;

    [Header("References")]
    [SerializeField] private Player _player;
    [SerializeField] private PlayerNetworkAuthority _networkAuthority;
    [SerializeField] private PlayerNetworkSync _networkSync;
    [SerializeField] private PlayerInputHandler _inputHandler;

    /// <summary>메뉴 UI 등 외부에서 이 플레이어의 입력 이벤트(OnMenu 등)를 구독하기 위한 통로.</summary>
    public PlayerInputHandler InputHandler => _inputHandler;

    /// <summary>
    /// 이 컨트롤러가 조종하는 Player. 인벤토리/장비 UI가 PlayerNetworkAuthority.LocalPlayerController를 거쳐
    /// "내 플레이어"의 Info(Player.inventoryInfo 등)에 닿기 위한 통로다.
    /// InventoryInfo가 싱글턴이던 시절에는 UI가 InventoryInfo.Instance로 바로 갔지만, 그 방식은 플레이어가 둘일 때 성립하지 않는다.
    /// 작성자 : 김형진
    /// </summary>
    public Player Player => _player;

    [SerializeField] private KinematicCharacterController _kcc;
    [SerializeField] private CameraRig _cameraRig;
    [SerializeField] private PlayerActor _playerActor;
    [SerializeField] private PlayerCombatVitals _combatVitals;
    [SerializeField] private WeaponSkillDatabase _weaponSkillDatabase; // 작성자 : 박해령
    [Tooltip("성배병 회복량 등 패시브 보정을 계산한다. 아직 어떤 플레이어 프리팹에도 부착돼 있지 않을 수 있다 - " +
             "비어 있으면 보정 없이 기본값을 그대로 쓴다.")]
    [SerializeField] private PlayerPassiveManager _passiveManager;
    [SerializeField] private WeaponHitBox _weaponHitbox;
    [Tooltip("공격 구간에만 켜지는 무기 트레일. 비우면 자식 계층에서 자동 탐색한다. 없어도 동작한다.")]
    [SerializeField] private XWeaponTrailController _weaponTrail;
    [SerializeField] private LockOnSystem _lockOnSystem;
    [SerializeField] private WIP_Hope_Player _hopeDetector;  // 작성자: 남혜림

    // 판정 구간(_hitBoxWindowStart/End)은 PlayerActor가 들고 있다 - 구간 판단이 애니메이션 재생 위치에
    // 달려 있어, Animator를 소유한 쪽에서 매 프레임 직접 보는 것이 정확하기 때문이다.

    [Header("Move Settings")]
    [SerializeField] private float _walkSpeed = 3f;
    [SerializeField] private float _runSpeed = 6f;
    [SerializeField] private float _sprintSpeed = 9f;
    [SerializeField] private float _rotationSpeed = 12f; // 캐릭터 몸통 회전 속도(Slerp 보정값)
    [Tooltip("지상 감속도(m/s²). 질주->달리기처럼 이동 단계가 내려갈 때만 이 값으로 줄어든다. " +
             "속도가 오를 때와 입력을 뗐을 때는 램프 없이 즉시 반영되므로 여기에 걸리지 않는다.")]
    [SerializeField] private float _groundDeceleration = 60f;

    [Header("Revive Settings")]
    [Tooltip("화톳불 리스폰까지 걸리는 시간 겸 아군이 부활시키는게 가능한 시간")]
    [SerializeField] private float _reviveDelay = 3f;
    [Tooltip("아군에 의한 부활 시 체력 회복량(%). 0~1 사이로 설정.")]
    [SerializeField] private float _reviveHealthRatio = 0.5f;
    [Tooltip("부활 게이지의 최대치. 다운 횟수와 무관하게 항상 이 값이 게이지 UI의 분모가 된다. " +
             "아래 시작값 배열의 마지막 단계와 같은 값으로 두는 것을 전제로 한다.")]
    [SerializeField] private float _reviveGaugeMax = 300f;
    [Tooltip("다운 횟수별 부활 게이지 시작값. 앞에서부터 1회차/2회차/3회차이며, 그 이상 쓰러지면 마지막 값을 계속 쓴다. " +
             "최대치는 고정이고 이 시작값만 올라가므로, 여러 번 쓰러진 아군일수록 게이지가 더 찬 채로 시작해 " +
             "일으켜 세우는 데 오래 걸린다. 링이 얼마나 차 있는지가 곧 그 아군이 몇 번 쓰러졌는지가 된다.")]
    [SerializeField] private float[] _reviveGaugeByDownCount = { 100f, 200f, 300f };


    [Header("Item Settings")]
    [Tooltip("성배병(에스트) 1회 사용 시 회복되는 고정 HP량. 추후 아이템 데이터/패시브 연동 시 이 값을 대체할 예정.")]
    [SerializeField] private float _flaskHealAmount = 150f;


    [Header("Lock-On Attack Settings")]
    [Tooltip("락온 공격 중 타깃을 따라 도는 회전 속도(Slerp 보정값). 평상시 회전(_rotationSpeed)보다 낮게 둘 것 - " +
             "같게 두면 스윙이 적을 끝까지 따라붙어 옆으로 피하는 회피가 무의미해진다.")]
    [SerializeField] private float _lockOnAttackRotationSpeed = 6f;
    [Tooltip("락온 공격 중 타깃에게 이 거리보다 가까워지지 않도록 전진 루트모션을 잘라낸다(m). " +
             "내 캡슐 반지름 + 상대 반지름 정도로 잡을 것. 0이면 잘라내지 않는다(적을 통과할 수 있다).")]
    [SerializeField] private float _lockOnAttackStopDistance = 1.2f;

    [Header("Dodge Settings")]
    [Tooltip("걷기 상태로 굴렀을 때의 기준 이동거리(m). 이동 단계가 오를수록 아래 비율만큼 늘어난다.")]
    [SerializeField] private float _dodgeDistance = 4f;
    [Tooltip("구르기 이동에 쓸 폴백 시간(초). 평소에는 실제 구르기 클립 길이를 읽어 쓰고, 그 값이 " +
             "비정상일 때만 이 값으로 물러선다 - 캐릭터마다 클립 길이가 달라 고정값으로는 이동과 모션이 어긋난다.")]
    [SerializeField] private float _dodgeDuration = 0.7f;
    [Tooltip("이동 단계(걷기->달리기->질주)가 한 칸 오를 때마다 구르기 거리에 더해지는 비율. 0.2면 달리기 1.2배, 질주 1.4배.")]
    [SerializeField] private float _dodgeDistanceStepPerTier = 0.2f;
    [Tooltip("구르기 1회당 스태미나 소모량.")]
    [SerializeField] private float _dodgeStaminaCost = 15f;

    [Header("Stamina Drain")]
    [Tooltip("달리기 중 초당 스태미나 소모량. 행동 중 자연 회복(StaminaRecoveryAction)보다 커야 실제로 줄어든다.")]
    [SerializeField] private float _runStaminaDrainPerSecond = 15f;
    [Tooltip("질주 중 초당 스태미나 소모량. 행동 중 자연 회복(StaminaRecoveryAction)보다 커야 실제로 줄어든다.")]
    [SerializeField] private float _sprintStaminaDrainPerSecond = 25f;

    // [Header("Skill Settings")]
    // [Tooltip("무기 스킬 1회 사용 시 소모하는 FP. 추후 WeaponData에 스킬 FP 소모량 필드가 추가되면 이 값을 대체할 예정.")]
    // [SerializeField] private float _weaponSkillFPCost = 30f;
    [Tooltip("캐릭터 고유 스킬 1회 사용 시 소모하는 FP.")]
    [SerializeField] private float _playerSkillFPCost = 50f;

    [Header("Guard Settings")]
    [Tooltip("가드로 막았을 때 뒤로 밀려나는 거리(m).")]
    [SerializeField] private float _guardKnockbackDistance = 1.5f;
    [Tooltip("가드 넉백이 끝까지 진행되는 시간(초).")]
    [SerializeField] private float _guardKnockbackDuration = 0.25f;

    [Header("Jump / Gravity Settings")]
    [SerializeField] private float _jumpForce = 8f;
    [SerializeField] private float _gravity = -20f;
    [Tooltip("점프 선입력 유지 시간(초). 착지 직전에 미리 눌러도 접지 순간 자동으로 점프가 나간다 (콤보 선입력과 같은 개념).")]
    [SerializeField] private float _jumpBufferTime = 0.15f;
    [Tooltip("지면에서 떨어진 뒤에도 점프를 허용하는 유예 시간(초). 계단/경사를 내려가다 점프가 씹히는 것을 막는다.")]
    [SerializeField] private float _coyoteTime = 0.1f;
    [Tooltip("점프 트리거 후 이 시간 안에 이륙 이벤트(OnJumpLiftOff)가 안 오면 강제로 이륙시킨다 (피격 등으로 Jump 상태 전이 자체가 끊겼을 때의 안전장치 - 처형 코루틴의 clipLength 폴백과 같은 성격).")]
    [SerializeField] private float _liftOffFallbackTime = 0.4f;
    [Tooltip("이 낙하 속도보다 '약하게'(0에 가깝게) 착지하면 착지 반응/이동잠금을 아예 생략하고 바로 로코모션으로 둔다. 애니메이터의 공중 진입(Air_Loop 트랜지션의 VerticalVelocity) 조건값과 맞춰라. 계단 모서리의 미세 접지 블립으로 멈칫하는 것을 막는다.")]
    [SerializeField] private float _minLandThreshold = -1.5f;
    [Tooltip("이 낙하 속도보다 빠르게(더 음수로) 떨어진 채 착지하면 무거운 착지(LandType=1)로 분기한다.")]
    [SerializeField] private float _hardLandThreshold = -12f;
    [Tooltip("무거운 착지 잠금의 상한 시간(초) - 폴백. 평상시엔 착지 클립의 해제 지점(PlayerActor.OnLandRecovered)이 먼저 풀어주므로, " +
             "이 값이 그보다 짧으면 클립 타이밍이 무시되고 항상 이 시간이 이긴다. 착지 모션 길이보다 넉넉하게 잡을 것.")]
    [SerializeField] private float _hardLandLockTime = 0.8f;
    [Tooltip("무거운 착지 잠금 중 이 시간이 지나면 구르기로 캔슬할 수 있다 (경직 후반부 열어주기).")]
    [SerializeField] private float _hardLandRollCancelTime = 0.45f;
    [Tooltip("가벼운 착지(LandType=0) 잠금의 상한 시간(초) - 폴백. 무거운 착지와 마찬가지로 착지 클립의 해제 지점이 먼저 풀어주며, " +
             "이 값이 그보다 짧으면 클립 타이밍이 무시된다. 착지 모션 중 미끄러짐을 막는 것이 목적.")]
    [SerializeField] private float _softLandLockTime = 0.2f;
    [Tooltip("공중에서 입력 방향으로 수평 속도가 꺾이는 가속도(m/s²). 낮을수록 이륙 순간의 관성이 유지된다 (소울라이크는 낮게).")]
    [SerializeField] private float _airControlAccel = 4f;

    [Header("Stagger Settings")]
    [Tooltip("포이즈가 깨져 스태거 상태가 됐을 때 회복까지 걸리는 시간(초).")]
    [SerializeField] private float _staggerRecoveryTime = 1.5f;

    [Header("Camera Shake Settings")]
    [Tooltip("최대 체력 대비 이 비율 이상의 피해를 입으면 카메라가 흔들린다. 0.15면 최대 체력의 15%. " +
             "절대 수치가 아니라 비율로 둔 것은 스탯이 오르내려도 '아팠다'의 기준이 같이 따라가야 하기 때문이다.")]
    [SerializeField] private float _cameraShakeDamageRatio = 0.15f;
    [Tooltip("최대 체력 대비 이 비율의 피해에서 흔들림이 최대 세기가 된다. 위 값보다 크게 잡을 것.")]
    [SerializeField] private float _cameraShakeFullDamageRatio = 0.3f;

    [Header("Parry Settings")]
    [Tooltip("패리 모션 길이를 읽지 못했을 때 사용할 모션 전체 길이(초).")]
    [SerializeField] private float _parryFallbackDuration = 0.5f;
    [Tooltip("패리 입력 후 유효 구간이 열리기까지의 시간(초). 이 구간은 아직 막히지 않는다. " +
             "적 히트박스가 클립 전체 길이로 열려 있는 동안은 0을 유지할 것 - " +
             "적 히트박스가 켜지는 순간 판정이 확정되므로, 딜레이를 주면 그만큼 패리가 통째로 실패한다.")]
    [SerializeField] private float _parryStartupTime;
    [Tooltip("패리가 성립하는 유효 구간의 길이(초). 모션 길이와 무관하게 이 시간만 판정된다. " +
             "적 히트박스를 Animation Event 방식으로 옮긴 뒤 0.25 근처까지 좁히는 것이 목표다.")]
    [SerializeField] private float _parryWindowDuration = 0.6f;
    [Tooltip("무기 데이터와 무관하게 패리를 허용한다. 무기 데이터 파이프라인이 붙기 전까지 쓰는 임시 스위치로, " +
             "장착 무기의 WeaponData.CanParry가 true면 이 값과 관계없이 패리한다.")]
    [SerializeField] private bool _canParry;

    [Header("Hit Reaction Cancel (피격 유예)")]
    [Tooltip("피격 후 이 시간 안에 구르기/패리를 입력하면 피격 모션을 취소하고 그 행동으로 넘어간다(초). " +
             "점프의 코요테 타임과 같은 성격의 유예. 데미지 자체는 이미 들어간 것을 유지한다(무효화하지 않는다). " +
             "0이면 유예 없음.")]
    [SerializeField] private float _hitReactionCancelGrace = 0.2f;

    [Header("Execution (처형) Settings")]
    [Tooltip("처형 가능한 대상을 찾을 때 사용할 레이어(적).")]
    [SerializeField] private LayerMask _enemyLayerMask;
    [Tooltip("처형을 시도할 수 있는 최대 거리.")]
    [SerializeField] private float _executionRange = 2f;
    [Tooltip("한 번에 스캔 가능한 최대 후보 수 (버퍼 크기).")]
    [SerializeField] private int _maxExecutionCandidates = 4;
    [Tooltip("백스탭(뒤에서 처형) 성공 조건 - 대상의 나에 대한 어그로가 이 값 미만이어야 한다 (아직 눈치채지 못한 상대만 기습 가능).")]
    [SerializeField] private float _backstabAggroThreshold = 30f;
    [Tooltip("처형 애니메이션 재생을 위해 대상과의 거리/각도를 이 값으로 순간 보정한다 (앞/뒤 축 기준 고정 거리).")]
    [SerializeField] private float _executionSnapDistance = 1f;
    [Tooltip("처형 데미지를 넣을 시점 (처형 클립 길이 대비 비율). 앞 처형(리포스트)과 뒤 처형(백스탭)이 같은 " +
             "처형 스테이트를 쓰므로, 이 값 하나가 두 경우의 데미지 타이밍을 함께 결정한다. " +
             "1이면 스윙이 끝나는 순간, 낮출수록 스윙 도중에 들어간다 - 칼이 실제로 닿는 프레임에 맞춰 조절한다.")]
    [SerializeField, Range(0f, 1f)] private float _executionDamagePoint = 1f;

    public PlayerNetworkSync NetworkSync => _networkSync;


    private Collider[] _executionCandidateBuffer;


    private Vector2 _moveInput;
    private bool _isRunning;
    private bool _isSprinting;
    private bool _isGuarding;
    private bool _isGuardKnockback; // 가드로 막은 뒤 넉백이 재생되는 동안 - 이동 입력을 잠근다 (_isHardLanding/_isLanding과 같은 방식).
    private Vector3 _verticalVelocity;

    private bool _isDodging;
    private Vector2 _dodgeStrafeMove; // 구르기 방향을 캐릭터 로컬 기준(X/Z)으로 환산한 값 - 락온 중 DodgeStrafe 블렌드트리(MoveX/MoveY) 방향 선택용.

    // ── 점프/착지 상태 ──
    private float _jumpBufferTimer;      // 점프 선입력 잔여 시간
    private float _coyoteTimer;          // 지면 이탈 후 점프 허용 잔여 시간
    private bool _isJumpCharging;        // 점프 트리거 발동 ~ 이륙 이벤트 사이 (웅크림 구간 - 이 동안 재점프/구르기/공격 잠금)
    private float _jumpChargeTimer;      // 이륙 이벤트 유실 폴백용 경과 시간
    private bool _isHardLanding;         // 무거운 착지 경직 중 (이동/공격/점프 잠금, 후반부 구르기 캔슬 허용)
    private float _hardLandingStartTime; // 구르기 캔슬 허용 시점 계산용
    private bool _isLanding;             // 가벼운 착지 모션 재생 중 (이동/구르기 잠금 - 착지 모션이 미끄러지지 않게, 점프가 완전히 끝나기 전엔 구르기도 불가)
    private Vector3 _groundHorizontalVelocity; // 지상 수평 속도. 오를 땐 즉시, 내려갈 땐 감속 램프, 입력이 없으면 즉시 0.
    private bool _wasGrounded = true;    // 착지 "프레임"(false->true 전환) 감지용
    private float _maxFallSpeed;         // 공중에 있는 동안의 최고 낙하 속도 (착지 분기 + 추후 낙하 데미지에 재사용)
    private Vector3 _airHorizontalVelocity; // 이륙(낙하 시작) 순간의 수평 관성
    private bool _isNextLightAttack; // 공격 재생 중 들어온 약공 선입력 - 현재 타 끝나면 이어서 실행
    private bool _isNextHeavyAttack; // 공격 재생 중 들어온 강공 선입력

    /// <summary>강공의 스태미나 소모 배율. 약공 소모량에 이 값을 곱한다.</summary>
    private const float HeavyAttackStaminaMultiplier = 1.5f;

    // 구르기 거리 가산에 쓰는 이동 단계. 걷기를 0단계로 두고 한 칸씩 올라간다.
    private const int WalkSpeedTier = 0;
    private const int RunSpeedTier = 1;
    private const int SprintSpeedTier = 2;

    /// <summary>스테이트 전환이 끝나기를 기다리는 최대 시간(초). 전환이 끝나지 않는 이상 상황에서 무한 대기하지 않도록 둔 상한.</summary>
    private const float MaxTransitionWaitTime = 0.5f;

    /// <summary>클립 길이로 인정하는 최소값(초). 이보다 짧으면 전환이 덜 끝나 잘못 읽은 값으로 본다.</summary>
    private const float MinValidClipLength = 0.05f;

    /// <summary>클립 길이로 인정하는 최대값(초). 이보다 길면 공격 클립이 아닌 것을 읽은 것으로 본다.</summary>
    private const float MaxValidClipLength = 5f;

    /// <summary>클립 길이를 신뢰할 수 없을 때 대신 쓰는 공격 모션 길이(초).</summary>
    private const float FallbackClipLength = 0.6f;

    /// <summary>
    /// 구르기 클립의 루트모션 거리를 유효하다고 볼 최소값(m). 이보다 작으면 클립에 루트모션이 없는 것으로 본다
    /// (Root Transform Position이 Bake Into Pose로 잡혀 있는 경우) - 0에 가까운 값을 분모로 쓰면 배율이 폭주한다.
    /// </summary>
    private const float MinValidNativeDodgeDistance = 0.01f;

    /// <summary>
    /// 루트모션 거리 정규화 배율의 상한. 클립의 원래 이동이 비정상적으로 작게 측정되면
    /// (Bake Into Pose로 XZ가 잠겨 미세한 드리프트만 잡히는 경우 등) 배율이 수십~수백 배로 폭주해
    /// 구르기가 날아간다. 그 경우는 측정값을 믿지 않고 수동 이동으로 물러선다.
    /// </summary>
    private const float MaxRootMotionScale = 10f;

    /// <summary>
    /// 구르기 한 프레임의 이동량 상한을, 평균 속도의 몇 배까지 허용할지. 스테이트 전환 등으로 루트모션
    /// 델타가 한 번 크게 튀면 순간이동처럼 보이므로 그 위를 잘라낸다.
    /// 경과 시간에 비례해 계산하므로 프레임이 길게 끊기는(저 FPS) 상황에서 정상 이동까지 잘리지는 않는다.
    /// </summary>
    private const float MaxDodgeStepFactor = 4f;

    /// <summary>방향으로 인정하는 최소 제곱 길이. 이보다 짧은 벡터는 방향이 사실상 정해지지 않아 회전/보정 기준으로 쓰지 않는다.</summary>
    private const float MinDirectionSqrMagnitude = 0.0001f;

    /// <summary>흔들림 세기의 하한 배율. 기준선을 갓 넘긴 피해도 눈에 보이게 흔들리도록 최소치를 둔다.</summary>
    private const float MinCameraShakeStrength = 0.3f;

    /// <summary>부활 모션 잠금을 유지하는 최대 시간(초). 전이가 꼬여 스테이트를 빠져나오지 못해도 조작 불능으로 남지 않게 하는 상한.</summary>
    private const float ReviveLockMaxDuration = 5f;

    /// <summary>처형 데미지 배율. 무기 공격력에 이 값을 곱해서 적용한다 (EnemyController.TryExecute는 계수 미적용 값을 받는다는 전제).</summary>
    private const float ExecutionDamageMultiplier = 2.5f;

    /// <summary>처형 스윙 모션이 끝나기를 기다리는 최대 시간(초). Co_ReviveLock과 같은 이유의 상한 - Tag 미설정 등으로 스테이트를 못 빠져나와도 데미지가 영영 안 들어가는 상태로 남지 않게 한다.</summary>
    private const float ExecutionMotionMaxDuration = 3f;

    /// <summary>
    /// 처형 스테이트에 진입하기를 기다리는 최대 시간(초). 일반 전이 상한(MaxTransitionWaitTime)보다 길게 잡는다 -
    /// 콤보 도중에 처형이 성립하면 공격 스테이트에서 처형 스테이트로 가는 전이가 없어, 재생 중이던 공격 클립이
    /// 끝나고 Locomotion으로 나온 뒤에야 진입한다. 0.5초로 끊으면 그 경우 스윙이 시작되기도 전에 데미지가
    /// 들어가, 서서 거는 백스탭과 타이밍이 어긋난다.
    /// </summary>
    private const float ExecutionEntryMaxWaitTime = 2f;

    private bool _isCurrentAttackHeavy; // 지금 재생 중인 공격이 강공인지 - Co_AttackMotionRoutine이 히트박스 활성화 시 배율 적용 여부를 넘기는 데 쓴다.
    private bool _isHitBoxWindowInterrupted; // 이번 타의 판정이 도중에 끊겼는지(피격 등). 켜지면 남은 구간 동안 다시 열지 않는다.
    private bool _isComboWindowOpen; // OnComboWindowOpen 지점을 지난 뒤 - true인 동안은 입력이 들어오는 즉시 복귀 자세를 끊고 이어붙인다.
    private bool _isPerformingExecution; // 처형(앞/뒤) 공격 애니메이션 재생 중 - _isDodging과 동일한 방식으로 이동/입력을 잠근다.
    private bool _isUsingItem; // 아이템 행동(마시기/사용/투척) 애니메이션 재생 중 - _isPerformingExecution과 동일한 방식으로 이동/입력을 잠근다.
    // 외형(PlayerActor) 구독을 이미 걸어뒀는지. 외형이 늦게 생기는 네트워크 스폰에서는 구독 시점이
    // OnEnable이 아니라 RebindPlayerActor가 되므로, 중복 구독을 막을 표시가 필요하다.
    // (PlayerNetworkSync가 같은 이유로 _isActorSubscribed를 두고 있다.)
    private bool _isActorSubscribed;
    public bool IsInvincible { get; private set; }

    /// <summary>
    /// 다운 상태인지. HP가 0이 된 직후 _reviveDelay 동안이며, 이 구간에서만 아군 부활을 받을 수 있다.
    /// 행동 차단·어그로 제외는 사망과 똑같이 적용된다 - 둘의 차이는 "아직 일으켜 세울 수 있는가" 하나뿐이다.
    /// </summary>
    public bool IsDowned { get; private set; }

    /// <summary>
    /// 사망 상태인지. 다운 시간이 끝나 아군 부활이 막힌 뒤부터 리스폰까지다.
    /// CombatVitals.IsDead("HP가 0인가")와는 다른 개념이다 - 이쪽은 "부활 경로가 화톳불뿐인가"를 뜻한다.
    /// </summary>
    public bool IsDead { get; private set; }

    /// <summary>
    /// 다운이든 사망이든 행동 불능인지. 입력 차단과 어그로 제외(EnemyAggroSystem)는 둘을 구분하지 않으므로
    /// 그 판단들은 개별 플래그가 아니라 이 프로퍼티 하나만 본다 - 상태가 늘어도 확인 지점이 흩어지지 않는다.
    /// </summary>
    public bool IsIncapacitated => IsDowned || IsDead;

    /// <summary>
    /// 이 인스턴스를 내가 조종하는지. 다음 세 경우를 모두 "로컬"로 본다.
    ///   - PlayerNetworkAuthority가 없는 프리팹 (Player_Base 등)
    ///   - 네트워크 세션 밖 (단독 테스트 씬, 싱글 플레이)
    ///   - 세션 안이고 실제로 내 플레이어인 경우
    /// 앞의 두 경우까지 로컬로 두는 이유는, 그러지 않으면 오프라인 씬에서 조작과 연출이 통째로 멈추기 때문이다.
    /// _networkAuthority가 null일 수 있으므로 직접 isLocalPlayer를 읽지 말고 항상 이 프로퍼티를 거칠 것.
    /// </summary>
    private bool IsNetworkLocal => _networkAuthority == null
                                   || !PlayerNetworkAuthority.IsNetworkSessionActive
                                   || _networkAuthority.isLocalPlayer;

    /// <summary>
    /// 부활(일어나기) 모션이 재생 중인지. IsDowned는 부활이 성립하는 순간 곧바로 풀리므로,
    /// 이 값이 없으면 일어나는 동작 내내 이동·공격·점프가 그대로 통과한다.
    /// </summary>
    public bool IsReviving { get; private set; }

    /// <summary>
    /// 행동 입력을 받아서는 안 되는 상태인지 (다운·사망·부활 모션 재생 중).
    /// IsIncapacitated와 나눠 둔 이유는 그쪽이 어그로 대상 제외 판정에도 쓰이기 때문이다 -
    /// 부활 모션 구간까지 어그로에서 빠지면 일어나자마자 적이 등을 돌린다.
    /// </summary>
    private bool IsActionInputLocked => IsIncapacitated || IsReviving;

    /// <summary>
    /// 부활 게이지의 최대치이자 게이지 UI의 분모. 다운 횟수와 무관하게 고정이다.
    /// 다운 횟수에 따라 커지는 것은 이 값이 아니라 시작값(ReviveGauge) 쪽이다 -
    /// 분모까지 같이 움직이면 몇 번째 다운이든 링이 항상 가득 찬 채로 시작해 차이가 보이지 않는다.
    /// </summary>
    public float ReviveGaugeMax { get; private set; }

    /// <summary>남은 부활 게이지. 아군의 타격으로 줄어들며 0이 되는 순간 일어난다.</summary>
    public float ReviveGauge { get; private set; }

    /// <summary>이번 다운이 유지되는 전체 시간(초). 게이지 UI가 남은 비율을 계산하는 분모다.</summary>
    public float DownedTotalTime { get; private set; }

    /// <summary>부활 가능한 시간이 얼마나 남았는지(초). 0이 되면 사망으로 확정된다.</summary>
    public float DownedRemainingTime { get; private set; }

    // 이 캐릭터가 지금까지 쓰러진 횟수. 부활 게이지 총량을 정하는 데 쓰며, 화톳불 리스폰에서 초기화된다.
    private int _downCount;

    // 살아 있는(활성화된) 모든 플레이어. 동시 다운 판정처럼 "다른 플레이어의 상태"를 봐야 할 때만 쓴다.
    // Find류를 쓰지 않으려고 각자 OnEnable/OnDisable에서 스스로 등록/해제한다.
    // TODO: 미러 적용 시 이 목록의 소유권을 재검토할 것 - 권위 판정은 호스트에서만 돌아야 한다 (작성자 미정)
    private static readonly List<PlayerController> _activePlayers = new List<PlayerController>();

    // 수정자: 상후 - 서버 쪽 다중 플레이어 판정(ZoneStreamManager 등)이 전체 플레이어 위치를 봐야 해서,
    // 리스트 자체는 그대로 보호한 채 읽기 전용으로만 열어준다.
    public static IReadOnlyList<PlayerController> ActivePlayers => _activePlayers;

    private bool _isStaggered;
    private bool _dodgeInvincibleEnded; // 이번 구르기에서 무적 종료 이벤트를 이미 처리했는지 - 블렌드트리 중복 발화 무시용.
    private float _lastDamagedTime = float.NegativeInfinity; // 피격 유예(구르기/패리로 히트 모션 취소) 판정 기준 시각.
    private Coroutine _staggerRoutine;
    private Coroutine _attackRoutine;
    private Coroutine _parryRoutine;
    private Coroutine _drinkRoutine;
    private Coroutine _dodgeRoutine; // 무적 종료 후에도 남아 있는 구르기 태일을 CancelDodgeRecovery가 끊을 수 있도록 핸들을 들고 있는다.

    /// <summary>
    /// 구르기 클립이 자체적으로 가진 루트모션 총 이동거리. 클립(캐릭터·방향)마다 다르고 재생 전에는 알 수 없어,
    /// 그 클립으로 처음 구를 때 측정해 두고 다음번부터 목표 거리(_dodgeDistance)에 맞춰 정규화하는 데 쓴다.
    /// 그래서 각 클립의 첫 구르기 한 번만 클립 원래 거리로 나가고, 그 뒤로는 목표 거리에 맞는다.
    ///
    /// static인 이유: 같은 캐릭터 프리팹이면 클립도 같아서 측정을 인스턴스마다 되풀이할 이유가 없다.
    /// 키에 컨트롤러 id가 섞여 있어(PlayerActor.GetCurrentStateKey) 캐릭터가 서로의 값을 가져다 쓰지 않는다.
    /// </summary>
    private static readonly Dictionary<long, float> _dodgeClipNativeDistances = new Dictionary<long, float>();
    // 처형 트리거를 쏜 뒤 애니메이터가 처형 스테이트에 실제로 들어가기 전까지의 공백을 메우는 플래그.
    // 이 공백 동안은 애니메이터 상태로 잠금을 판단할 수 없어, 요청 사실만으로 잠근다.
    private bool _isExecutionRequested;
    private float _executionRequestTime;

    // 아이템 행동 트리거를 쏜 뒤 애니메이터가 아이템 행동 스테이트에 실제로 들어가기 전까지의 공백을 메우는 플래그.
    // _isExecutionRequested와 동일한 이유.
    private bool _isItemActionRequested;
    private float _itemActionRequestTime;

    // 부활 지점. 화톳불에 닿을 때마다 갱신하며, 한 번도 닿지 않았다면 배치 시점의 위치를 그대로 쓴다.
    private Vector3 _respawnPosition;
    private Quaternion _respawnRotation;
    // 사망 후 리스폰까지 대기하는 코루틴. 재진입을 막기 위해 핸들을 보관한다.
    private Coroutine _respawnRoutine;

    #region Trigger's bool & GameObject & Action
    private bool _onHopeTriggerEnter;
    public Action OnHopeInteractAction;
    public Action DisHopeInteractAction;
    #endregion

    /// <summary>
    /// 스태미나가 남아 있어 달리기·질주가 가능한지. 바닥나면 걷기로 강등된다.
    /// 탈진(PlayerCombatVitals.IsStaminaExhausted)으로 판정하는 이유는 그쪽 주석 참고 -
    /// "0보다 큰가"로 보면 회복이 0 언저리에 올려놓는 소수점 때문에 질주가 계속 살아난다.
    /// </summary>
    private bool CanUseMoveStamina => !_combatVitals.IsStaminaExhausted;


    /// <summary>현재 플레이어의 지속 이동 상태 (질주 > 달리기 > 기본 순으로 우선).</summary>
    public PlayerStateType MoveState
    {
        get
        {
            if (!CanUseMoveStamina) return PlayerStateType.Locomotion; // 스태미나 고갈 - 애니메이션도 걷기로 맞춘다.
            if (_isSprinting) return PlayerStateType.Sprint;
            if (_isRunning) return PlayerStateType.Run;
            return PlayerStateType.Locomotion;
        }
    }


    /// <summary>현재 이동 상태에 해당하는 수평 이동 속도 (질주 > 달리기 > 걷기 순으로 우선).</summary>
    private float CurrentMoveSpeed
    {
        get
        {
            if (!CanUseMoveStamina) return _walkSpeed; // 스태미나 고갈 - 입력을 유지해도 걷기 속도로 떨어진다.
            if (_isSprinting) return _sprintSpeed;
            if (_isRunning) return _runSpeed;
            return _walkSpeed;
        }
    }


    /// <summary>
    /// 스태미나 자연 회복 속도를 낮출 이동 상태인지 (달리기·질주).
    /// 공격·구르기 등 전투 행동은 회복 속도를 낮추는 게 아니라 아예 정지시키므로 IsPerformingStaminaAction이 담당한다.
    /// </summary>
    private bool IsActing => _isRunning || _isSprinting;


    /// <summary>
    /// 스태미나 자연 회복을 정지시켜야 하는 전투 행동 중인지 (공격·구르기·가드 성공).
    /// 가드는 누르고만 있는 동안이 아니라 실제로 막아낸 뒤 넉백이 재생되는 구간(_isGuardKnockback)만 행동으로 친다.
    /// 상태 전이 지점마다 켜고 끄면 해제 경로를 하나만 빠뜨려도 값이 고착되므로, 매 스텝 여기서 계산해 통지한다.
    /// 패리는 모션 전체(_parryRoutine)를 행동으로 친다 - 유효 구간이 닫힌 뒤의 복귀 동작도 무방비 시간이라 회복이 돌면 안 된다.
    /// </summary>
    private bool IsPerformingStaminaAction => _isDodging || _isGuardKnockback || _attackRoutine != null || _parryRoutine != null;


    // 락온 타깃/상태의 소유자는 LockOnSystem이다 - 여기서는 읽기만 한다.
    private bool IsLockedOn => _lockOnSystem != null && _lockOnSystem.CurrentTarget != null;

    #region LifeCycle

    private void Awake()
    {
        if (_inputHandler == null) _inputHandler = GetComponent<PlayerInputHandler>();
        if (_networkAuthority == null) _networkAuthority = GetComponentInParent<PlayerNetworkAuthority>();
        // 이 참조가 걸린 경로(리스폰·화톳불 회복·처형 중계)는 전부 null이면 단독 씬 경로로 빠지므로,
        // 인스펙터 누락이 에러 한 줄 없이 "게스트만 안 되는" 증상으로만 드러난다. 자동 탐색으로 먼저 막는다.
        if (_networkSync == null) _networkSync = GetComponentInParent<PlayerNetworkSync>();
        if (_kcc == null) _kcc = GetComponent<KinematicCharacterController>();
        // Actor는 Animator와 한 몸이라 외형(Visual) 쪽에 있다 - 캐릭터별로 갈리는 계층이므로 자식에서 찾는다.
        // 비활성까지 뒤지지 않는 이유: 외형을 여러 벌 넣고 껐다 켜는 조립에서 꺼진 쪽을 잡으면 안 되기 때문.
        if (_playerActor == null) _playerActor = GetComponentInChildren<PlayerActor>();
        if (_combatVitals == null) _combatVitals = GetComponent<PlayerCombatVitals>();
        if (_passiveManager == null) _passiveManager = GetComponent<PlayerPassiveManager>(); // 없는 프리팹이면 null로 남고, 사용부가 그 경우를 따로 처리한다.
        if (_weaponHitbox == null) _weaponHitbox = GetComponentInChildren<WeaponHitBox>();
        // 트레일 오브젝트는 비활성 상태로 조립되므로 비활성 포함으로 탐색한다.
        if (_weaponTrail == null) _weaponTrail = GetComponentInChildren<XWeaponTrailController>(true);
        if (_player == null) _player = GetComponent<Player>(); // 장착 무기(EquippedWeapon) 조회용.
        if (_lockOnSystem == null) _lockOnSystem = GetComponent<LockOnSystem>();

        // 네트워크 어댑터가 한쪽만 붙어 있으면 조립 실수다. 단독 프리팹(Player_Base)은 둘 다 없으므로 걸리지 않는다.
        if (_networkAuthority != null && _networkSync == null)
        {
            Debug.LogWarning($"[{gameObject.name}] PlayerNetworkSync를 찾지 못했습니다. " +
                             "게스트의 리스폰·화톳불 회복·처형 중계가 조용히 단독 씬 경로로 빠집니다. " +
                             "NetworkIdentity와 같은 루트에 PlayerNetworkSync가 붙어 있는지 확인하세요.", this);
        }

        _executionCandidateBuffer = new Collider[_maxExecutionCandidates];

        // 화톳불을 한 번도 만나지 않은 상태로 죽을 수 있으므로, 배치 위치를 기본 부활 지점으로 잡아둔다.
        _respawnPosition = transform.position;
        _respawnRotation = transform.rotation;
    }


    private void OnEnable()
    {
        _activePlayers.Add(this);

        _inputHandler.OnMove += HandleMove;
        _inputHandler.OnRun += HandleRun;
        _inputHandler.OnSprint += HandleSprint;
        _inputHandler.OnGuard += HandleGuard;

        _inputHandler.OnJump += HandleJump;
        _inputHandler.OnDodge += HandleDodge;
        _inputHandler.OnLightAttack += HandleLightAttack;
        _inputHandler.OnHeavyAttack += HandleHeavyAttack;
        _inputHandler.OnWeaponSkill += HandleWeaponSkill;
        _inputHandler.OnPlayerSkill += HandlePlayerSkill;
        _inputHandler.OnUseConsumable += HandleUseConsumable;
        _inputHandler.OnInteract += HandleInteract;
        _inputHandler.OnLockOn += HandleLockOn;
        _inputHandler.OnSwitchWeapon += HandleSwitchWeapon;
        _inputHandler.OnUseItem += HandleUseItem;
        _inputHandler.OnNextItem += HandleNextItem;
        _inputHandler.OnPreviousItem += HandlePreviousItem;

        _combatVitals.OnDamaged += HandleDamaged;
        _combatVitals.OnStaggered += HandleStaggered;
        _combatVitals.OnCritical += HandleCritical;
        _combatVitals.OnGuardBlocked += HandleGuardBlocked;
        _combatVitals.OnParried += HandleParried;
        _combatVitals.OnDied += HandleDied;

        SubscribeActor();
    }


    private void OnDisable()
    {
        _activePlayers.Remove(this);

        _inputHandler.OnMove -= HandleMove;
        _inputHandler.OnRun -= HandleRun;
        _inputHandler.OnSprint -= HandleSprint;
        _inputHandler.OnGuard -= HandleGuard;

        _inputHandler.OnJump -= HandleJump;
        _inputHandler.OnDodge -= HandleDodge;
        _inputHandler.OnLightAttack -= HandleLightAttack;
        _inputHandler.OnHeavyAttack -= HandleHeavyAttack;
        _inputHandler.OnWeaponSkill -= HandleWeaponSkill;
        _inputHandler.OnPlayerSkill -= HandlePlayerSkill;
        _inputHandler.OnUseConsumable -= HandleUseConsumable;
        _inputHandler.OnInteract -= HandleInteract;
        _inputHandler.OnLockOn -= HandleLockOn;
        _inputHandler.OnSwitchWeapon -= HandleSwitchWeapon;
        _inputHandler.OnUseItem -= HandleUseItem;
        _inputHandler.OnNextItem -= HandleNextItem;
        _inputHandler.OnPreviousItem -= HandlePreviousItem;

        _combatVitals.OnDamaged -= HandleDamaged;
        _combatVitals.OnStaggered -= HandleStaggered;
        _combatVitals.OnCritical -= HandleCritical;
        _combatVitals.OnGuardBlocked -= HandleGuardBlocked;
        _combatVitals.OnParried -= HandleParried;
        _combatVitals.OnDied -= HandleDied;

        UnsubscribeActor();
    }


    /// <summary>
    /// PlayerActor의 모션 통지를 구독한다. 외형이 아직 없으면(네트워크 스폰 대기 중) 아무것도 하지 않는다 -
    /// 그때는 외형이 생기는 시점에 RebindPlayerActor가 대신 걸어준다.
    /// </summary>
    private void SubscribeActor()
    {
        if (_isActorSubscribed) return;
        if (_playerActor == null) return;

        _playerActor.OnHitBoxWindowOpened += HandleHitBoxWindowOpened;
        _playerActor.OnHitBoxWindowClosed += HandleHitBoxWindowClosed;
        _playerActor.OnComboWindowOpen += HandleComboWindowOpen;
        _playerActor.OnJumpLiftOff += HandleJumpLiftOff;
        _playerActor.OnDodgeInvincibleEnd += HandleDodgeInvincibleEnd;
        _playerActor.OnLandRecovered += HandleLandRecovered;

        _isActorSubscribed = true;
    }


    /// <summary>구독을 해제한다. 구독한 적이 없으면 아무것도 하지 않는다.</summary>
    private void UnsubscribeActor()
    {
        if (!_isActorSubscribed) return;

        _isActorSubscribed = false;

        if (_playerActor == null) return; // 외형이 먼저 파괴된 경우. 표시만 내리고 끝낸다.

        _playerActor.OnHitBoxWindowOpened -= HandleHitBoxWindowOpened;
        _playerActor.OnHitBoxWindowClosed -= HandleHitBoxWindowClosed;
        _playerActor.OnComboWindowOpen -= HandleComboWindowOpen;
        _playerActor.OnJumpLiftOff -= HandleJumpLiftOff;
        _playerActor.OnDodgeInvincibleEnd -= HandleDodgeInvincibleEnd;
        _playerActor.OnLandRecovered -= HandleLandRecovered;
    }


    /// <summary>
    /// 외형이 런타임에 생긴 뒤 PlayerActor를 다시 잡는다. Player.ApplyCharacter가 부른다.
    ///
    /// 로비에서 고른 캐릭터로 스폰되는 경우 Awake 시점에는 외형이 없어 이 참조가 null인 채로 굳는다.
    /// 외형에 딸려 있는 히트박스·트레일도 같은 이유로 이때 함께 다시 찾는다.
    /// </summary>
    public void RebindPlayerActor()
    {
        UnsubscribeActor();

        _playerActor = GetComponentInChildren<PlayerActor>();
        if (_weaponHitbox == null) _weaponHitbox = GetComponentInChildren<WeaponHitBox>();
        if (_weaponTrail == null) _weaponTrail = GetComponentInChildren<XWeaponTrailController>(true);

        // 꺼져 있는 동안 구독을 걸면 OnDisable이 이미 지나가 해제 짝이 맞지 않는다 - 켜져 있을 때만 건다.
        if (isActiveAndEnabled) SubscribeActor();
    }


    private void Update()
    {
        // 외형이 아직 도착하지 않았다(네트워크 스폰 대기). 아래 잠금 갱신은 전부 PlayerActor를 읽으므로 건너뛴다.
        if (_playerActor == null) return;

        UpdateExecutionLock();
        UpdateItemActionLock();
    }


    /// <summary>
    /// 처형 잠금을 매 프레임 애니메이터 상태로 갱신한다.
    /// 코루틴으로 클립 길이만큼 기다리는 방식은 길이를 한 번 잘못 읽으면 모션 중간에 풀리므로,
    /// "지금 처형 스테이트인가"를 직접 본다 - 판정 구간을 재생 위치로 감시하는 것과 같은 방식이다.
    /// 모션이 피격 등으로 끊기면 스테이트가 바뀌는 즉시 잠금도 풀려, 잠금이 남아 굳는 경로가 없다.
    /// </summary>
    private void UpdateExecutionLock()
    {
        bool isInExecutionState = _playerActor.IsInExecutionState;

        // 트리거 직후 몇 프레임은 아직 스테이트에 들어가지 않았다. 그 공백은 요청 플래그로 메운다.
        if (_isExecutionRequested)
        {
            // 진입을 확인했으면 이후는 스테이트가 잠금을 유지한다.
            if (isInExecutionState) _isExecutionRequested = false;
            // 트리거를 받는 전이가 없으면 영영 잠기므로 상한을 둔다 (설정 누락 시 캐릭터가 굳는 것 방지).
            else if (Time.time - _executionRequestTime > MaxTransitionWaitTime) _isExecutionRequested = false;
        }

        bool shouldLock = _isExecutionRequested || isInExecutionState;
        if (shouldLock == _isPerformingExecution) return;

        _isPerformingExecution = shouldLock;
        _playerActor.SetRootMotion(shouldLock); // 처형 구간에만 모션 이동을 KCC로 넘긴다.
    }


    /// <summary>
    /// 아이템 행동(마시기·사용·투척) 잠금을 매 프레임 애니메이터 상태로 갱신한다. UpdateExecutionLock과 동일한 방식.
    /// 처형과 달리 모션 자체의 이동이 없으므로 루트모션은 켜지 않는다 - 제자리 재생이라 FixedUpdate의
    /// _isUsingItem 분기가 이동/중력만 멈춰준다.
    /// </summary>
    private void UpdateItemActionLock()
    {
        bool isInItemActionState = _playerActor.IsInItemActionState;

        // 트리거 직후 몇 프레임은 아직 스테이트에 들어가지 않았다. 그 공백은 요청 플래그로 메운다.
        if (_isItemActionRequested)
        {
            // 진입을 확인했으면 이후는 스테이트가 잠금을 유지한다.
            if (isInItemActionState) _isItemActionRequested = false;
            // 트리거를 받는 전이가 없으면 영영 잠기므로 상한을 둔다 (설정 누락 시 캐릭터가 굳는 것 방지).
            else if (Time.time - _itemActionRequestTime > MaxTransitionWaitTime) _isItemActionRequested = false;
        }

        _isUsingItem = _isItemActionRequested || isInItemActionState;
    }


    private void FixedUpdate()
    {
        // 외형이 아직 도착하지 않았다(네트워크 스폰 대기). 이동 갱신이 PlayerActor를 읽으므로 건너뛴다.
        if (_playerActor == null) return;

        // 원격 플레이어는 위치를 NetworkTransform이, 애니메이션을 PlayerNetworkSync가 넣어준다.
        // 여기서 중력과 KCC 이동을 계속 돌리면 수신 위치와 다퉈 캐릭터가 떨리거나 바닥으로 가라앉는다.
        // 컴포넌트를 끄지 않고 이 루프만 멈추는 이유는, OnEnable에서 건 피격·판정 구독이 원격에도 살아 있어야 하기 때문이다.
        if (!IsNetworkLocal) return;

        // 접지 판정을 물리 스텝의 시작 시점에 갱신한다 - 이 아래의 모든 로직(중력, 착지 감지, 애니메이터 갱신)이
        // 같은 스텝의 접지값을 읽게 하기 위함. (기존에는 KCC.Update에서 갱신해 한 스텝 어긋난 값을 읽었다.)
        // 수직 속도를 넘겨, 느린 하강(걸어서 턱 내려가기)일 때만 접지 판정을 넓혀 스냅되게 한다 (점프/빠른 낙하는 좁게).
        _kcc.GroundCheck(_verticalVelocity.y);

        // 점프/착지는 스태거·구르기 등의 조기 return보다 먼저 처리한다 - 어떤 상태에서든
        // 착지 프레임 감지와 타이머 갱신은 매 스텝 빠짐없이 돌아야 하기 때문.
        UpdateJumpAndLanding();

        if (_moveInput == Vector2.zero) _isSprinting = false;

        // 스태미나 회복 관련 통지. 아래로 스태거/구르기/처형 등 조기 return 경로가 여럿이라,
        // 어느 분기로 빠지든 매 스텝 처리되도록 그보다 먼저 둔다 (특히 구르기는 반드시 조기 return에 걸린다).
        _combatVitals.SetActing(IsActing);
        if (IsPerformingStaminaAction) _combatVitals.SuspendStaminaRecovery();

        // 스태미나가 바닥나면 질주를 강제 해제한다 - 속도만 걷기로 떨어뜨리고 상태를 남겨두면,
        // 회복되는 즉시 누르지도 않은 질주가 되살아난다.
        if (!CanUseMoveStamina) _isSprinting = false;

        if (_isStaggered)
        {
            _playerActor.UpdateLocomotion(0f, _kcc.isGrounded, _verticalVelocity.y); // 애니메이션 갱신은 유지
            return; // 일반 이동/회전/중력 처리는 건너뜀 (스태거 중에는 제자리)
        }

        if (_isDodging)
        {
            // moveX/moveY로 _dodgeStrafeMove를 넘긴다 - 락온 중이면 DodgeStrafe 블렌드트리가 이 값으로 방향별 구르기 클립을 고른다.
            _playerActor.UpdateLocomotion(0f, _kcc.isGrounded, _verticalVelocity.y, _dodgeStrafeMove.x, _dodgeStrafeMove.y); // 애니메이션 갱신은 유지
            return; // 일반 이동/회전/중력 처리는 건너뜀 (코루틴이 별도로 이동 중)
        }

        if (_isPerformingExecution)
        {
            _playerActor.UpdateLocomotion(0f, _kcc.isGrounded, _verticalVelocity.y); // 애니메이션 갱신은 유지
            return; // 일반 이동/회전/중력 처리는 건너뜀 (처형 애니메이션 재생 중에는 제자리)
        }

        if (_isUsingItem)
        {
            _playerActor.UpdateLocomotion(0f, _kcc.isGrounded, _verticalVelocity.y); // 애니메이션 갱신은 유지
            return; // 일반 이동/회전/중력 처리는 건너뜀 (아이템 행동 재생 중에는 제자리)
        }

        // 공격 등 루트모션이 켜진 동안: 입력 이동을 무시하고, 모션이 만든 이동(+중력)만 KCC로 적용한다.
        if (_playerActor.IsRootMotionActive)
        {
            // 콤보 윈도우가 열린 뒤(복귀 자세 구간)에 이동 입력이 들어오면, 복귀 자세를 스킵하고 바로 이동으로 넘어간다.
            // 다음 공격이 이미 예약돼 있으면(콤보로 이어가려는 의도) 이동보다 콤보 이어붙이기를 우선한다.
            // 윈도우가 아직 안 열렸으면(타격 예열/활성 구간) 이 분기 자체가 안 걸려서 스윙 자체는 안 끊긴다.
            if (_isComboWindowOpen && _moveInput.sqrMagnitude > 0.0001f && !_isNextLightAttack && !_isNextHeavyAttack)
            {
                CancelAttackRecovery();
                // return 없이 아래로 흘러서 이번 프레임부터 바로 일반 이동 처리로 들어간다.
            }
            else
            {
                // 락온 중이면 판정이 열리기 전까지 타깃을 따라 돈다. 이 분기는 아래 HandleRotation까지 가지 않고 return하므로,
                // 여기서 돌려주지 않으면 공격 시작 시점의 방향으로 굳어 적이 옆으로 움직이는 순간 그대로 빗나간다.
                // 판정이 열린 뒤에는 잠근다 - 스윙 중에도 계속 따라붙으면 옆으로 피하는 회피가 성립하지 않는다.
                if (IsLockedOn && !_playerActor.IsHitBoxWindowOpen)
                {
                    RotateTowardsLockOnTarget(_lockOnAttackRotationSpeed);
                }

                HandleGravity();
                Vector3 rootDelta = _playerActor.ConsumeRootMotionDelta(); // 이번 프레임 루트모션 이동량
                if (IsLockedOn) rootDelta = ClampApproachToLockOnTarget(rootDelta);
                Vector3 motion = rootDelta + _verticalVelocity * Time.fixedDeltaTime;
                _kcc.Move(motion);
                _playerActor.UpdateLocomotion(0f, _kcc.isGrounded, _verticalVelocity.y);
                return;
            }
        }

        Vector3 moveDirection = CalculateMoveDirection();
        HandleRotation(moveDirection);
        HandleGravity();

        float currentSpeed = CurrentMoveSpeed;

        // 이동 소모는 실제로 지상에서 움직이는 동안에만 적용한다 (제자리에서 달리기 키만 눌러도 닳지 않게).
        ConsumeMoveStamina();

        Vector3 horizontalVelocity;
        if (_isGuardKnockback)
        {
            // 가드 넉백이 진행되는 동안에는 입력 이동을 잠근다 - Co_GuardKnockback이 직접 _kcc.Move로 밀어내는 중이라
            // 여기서 또 입력 방향으로 움직이면 넉백과 충돌해 미끄러지듯 보인다.
            horizontalVelocity = Vector3.zero;
        }
        else if ((_isHardLanding || _isLanding) && _kcc.isGrounded)
        {
            // 착지 모션(무거운/가벼운)이 재생되는 동안에는 수평 이동을 잠근다 (중력/애니메이터 갱신은 유지) - 착지 모션이 미끄러지지 않게.
            // 접지 중일 때만 잠근다 - 착지 잠금 도중 곧바로 점프해 공중에 뜬 경우엔 아래 공중 분기로 흘러 정상적으로 공중 관성이 유지된다.
            horizontalVelocity = Vector3.zero;
            _airHorizontalVelocity = Vector3.zero;
            _groundHorizontalVelocity = Vector3.zero;
        }
        else if (_kcc.isGrounded)
        {
            // 속도 변화 규칙: 오를 땐 즉시, 내려갈 땐 감속 램프, 입력이 없으면 즉시 0.
            // 가속까지 램프하면 애니메이터 Speed가 중간 구간을 훑고 지나가 블렌드트리가 걷기~달리기 사이를 어정쩡하게 훑는다.
            // 반대로 단계가 내려갈 때(질주->달리기 등)는 램프를 남겨야 뚝 끊기지 않는다.
            // 애니메이션 쪽 부드러움은 PlayerActor의 Speed 담핑(_speedDampTime)이 담당하므로 여기서 또 완만하게 만들 필요가 없다.
            Vector3 targetVelocity = moveDirection * currentSpeed;

            if (moveDirection.sqrMagnitude < MinDirectionSqrMagnitude)
            {
                _groundHorizontalVelocity = Vector3.zero; // 이동 입력 없음 - 잔여 속도 없이 즉시 정지.
            }
            else if (targetVelocity.sqrMagnitude >= _groundHorizontalVelocity.sqrMagnitude)
            {
                _groundHorizontalVelocity = targetVelocity; // 속도가 오르거나 같은 속도로 방향만 바뀌는 경우 - 즉시 반영.
            }
            else
            {
                _groundHorizontalVelocity = Vector3.MoveTowards(
                    _groundHorizontalVelocity, targetVelocity, _groundDeceleration * Time.fixedDeltaTime);
            }

            horizontalVelocity = _groundHorizontalVelocity;
            _airHorizontalVelocity = horizontalVelocity; // 이륙(또는 낙하 시작) 순간의 관성으로 쓰기 위해 지상에서 항상 갱신해 둔다.
        }
        else
        {
            // 공중: 이륙 순간의 수평 속도를 관성으로 유지하고, 입력 방향으로는 제한된 가속도로만 서서히 꺾인다.
            // 공중에서도 지상과 똑같이 즉시 방향 전환이 되면 점프가 플랫포머처럼 가벼워진다 (소울라이크는 관성 유지가 표준).
            _airHorizontalVelocity = Vector3.MoveTowards(
                _airHorizontalVelocity, moveDirection * currentSpeed, _airControlAccel * Time.fixedDeltaTime);
            horizontalVelocity = _airHorizontalVelocity;
            _groundHorizontalVelocity = _airHorizontalVelocity; // 착지 시 지상 램프가 공중 관성에서 자연스럽게 이어지도록 동기화.
        }

        Vector3 finalVelocity = horizontalVelocity + _verticalVelocity;

        _kcc.Move(finalVelocity * Time.fixedDeltaTime);

        // 상승 중 천장에 막혔으면 수직 속도를 즉시 꺾는다 - 안 꺾으면 속도가 양수로 유지된 채 천장에 붙어 미끄러진다.
        if (_kcc.HitCeiling && _verticalVelocity.y > 0f) _verticalVelocity.y = 0f;

        // 락온 중에는 스트레이프 2D 블렌드트리용으로 캐릭터 로컬 기준 이동 방향(MoveX/MoveY)도 같이 넘긴다.
        // (락온 중엔 몸이 타깃을 보므로 이동 방향과 몸 방향이 달라진다 - 이 값이 없으면 옆걸음이 앞걸음 모션으로 미끄러진다.)
        _playerActor.SetLockOn(IsLockedOn);
        Vector3 localMove = transform.InverseTransformDirection(horizontalVelocity) / Mathf.Max(currentSpeed, 0.01f);
        _playerActor.UpdateLocomotion(horizontalVelocity.magnitude, _kcc.isGrounded, _verticalVelocity.y, localMove.x, localMove.z);
    }

    /// <summary>
    /// 점프·착지 상태를 매 물리 스텝 갱신한다. FixedUpdate 최상단(조기 return들보다 앞)에서 호출 -
    /// 스태거/구르기 중이라도 착지 프레임 감지와 타이머는 빠짐없이 돌아야 하기 때문.
    /// 흐름: 선입력 버퍼 -> (접지/코요테 충족 시) 점프 트리거 -> 웅크림이 끝나 도약 스테이트로 넘어가는 지점(OnJumpLiftOff)이
    /// HandleJumpLiftOff를 불러 그때 수직 속도 적용 -> 공중 -> 착지 프레임에 LandType 분기.
    /// </summary>
    private void UpdateJumpAndLanding()
    {
        // 점프가 진행 중인 동안에는 접지 상태여도 코요테를 재충전하지 않는다.
        // 재충전하면 소비 시점에 0으로 만든 값이 다음 스텝에 되살아나, 이륙 직후 아직 땅에 있는
        // 한두 프레임 사이로 두 번째 점프가 그대로 통과한다 (연타 시 2단 점프의 직접 원인).
        _coyoteTimer = (_kcc.isGrounded && !IsJumpInProgress) ? _coyoteTime : _coyoteTimer - Time.fixedDeltaTime;
        _jumpBufferTimer -= Time.fixedDeltaTime;

        // 공중에 있는 동안 최고 낙하 속도를 기록한다 (착지 분기용 - 추후 낙하 데미지에도 이 값을 재사용).
        if (!_kcc.isGrounded && _verticalVelocity.y < _maxFallSpeed)
            _maxFallSpeed = _verticalVelocity.y;

        // 착지 "프레임" 감지 (이전 스텝 공중 -> 이번 스텝 접지).
        if (_kcc.isGrounded && !_wasGrounded)
        {
            // 낙하 충격이 애니메이터의 공중 진입 기준(_minLandThreshold, Air_Loop 트랜지션의 VerticalVelocity 값과 맞춤)만큼
            // 강할 때만 착지 반응/이동잠금을 건다. 계단 모서리에서 isGrounded가 1프레임 깜빡이는 정도의 약한 블립은
            // 그 세기론 애니메이터가 AirLoop에 안 들어가 착지 모션도 없으므로, 코드도 잠그지 않아 멈칫(스터터)이 생기지 않게 한다.
            if (_maxFallSpeed <= _minLandThreshold)
            {
                bool isHardLanding = _maxFallSpeed < _hardLandThreshold;

                // 반드시 UpdateLocomotion(IsGrounded 갱신)보다 먼저 세팅해야
                // AirLoop -> Land 전이 조건이 같은 프레임에 올바른 LandType을 읽는다.
                _playerActor.SetLandType(isHardLanding ? 1 : 0);

                if (isHardLanding)
                {
                    _isHardLanding = true;
                    _hardLandingStartTime = Time.time;
                    StartCoroutine(Co_HardLandingLock());
                }
                else
                {
                    // 가벼운 착지도 Land 모션이 재생되는 동안에는 이동을 잠근다 - 안 잠그면 입력 방향으로 KCC가 이동해 착지 모션이 미끄러진다.
                    _isLanding = true;
                    StartCoroutine(Co_SoftLandingLock());
                }
            }

            _maxFallSpeed = 0f;
        }
        _wasGrounded = _kcc.isGrounded;

        // 버퍼링된 점프 소비. 입력 시점(HandleJump)이 아니라 물리 스텝에서 실행해,
        // 접지/코요테 판정과 같은 타이밍에 묶는다.
        if (_jumpBufferTimer > 0f && _coyoteTimer > 0f && !_isJumpCharging && !_isHardLanding
            && !_isDodging && !_isStaggered && !_isPerformingExecution && !_isUsingItem && _attackRoutine == null)
        {
            _jumpBufferTimer = 0f;
            _coyoteTimer = 0f; // 소모. 이 값이 되살아나지 않는 것은 위 재충전 가드(IsJumpInProgress)가 보장한다.
            _isJumpCharging = true;
            _jumpChargeTimer = 0f;
            _playerActor.PlayJump(); // 수직 속도는 아직 안 준다 - 웅크림이 끝나 도약 스테이트로 넘어가는 시점(OnJumpLiftOff)이 이륙 시점.
        }

        // 이륙 이벤트 유실 대비 폴백: 트리거 후 일정 시간이 지나도 이벤트가 안 오면 강제 이륙.
        // (점프 트리거 직후 피격 등으로 Jump 상태 전이 자체가 끊기면 OnJumpLiftOff가 영영 안 와서 _isJumpCharging이 잠긴다.)
        if (_isJumpCharging)
        {
            _jumpChargeTimer += Time.fixedDeltaTime;
            if (_jumpChargeTimer >= _liftOffFallbackTime) HandleJumpLiftOff();
        }
    }

    /// <summary>
    /// 실제 이륙 - 수직 속도를 적용한다. 도약 스테이트의 재생 위치를 감시하는
    /// PlayerActor.OnJumpLiftOff가 호출하는 것이 정상 경로이고,
    /// 도약 스테이트로의 전이 자체가 끊겨 이벤트가 안 왔을 때 UpdateJumpAndLanding의 폴백 타이머가 대신 호출한다.
    /// </summary>
    private void HandleJumpLiftOff()
    {
        if (!_isJumpCharging) return; // 예약된 점프가 없는데 이벤트만 온 경우(전이 꼬임, 클립 재생 반복 등) 무시.
        _isJumpCharging = false;
        _verticalVelocity.y = _jumpForce;
    }

    /// <summary>
    /// 착지 클립의 경직 해제 지점(PlayerActor.OnLandRecovered, 재생 위치 감시)을 받아 이동 잠금을 푼다.
    /// 가벼운 착지/무거운 착지 중 지금 걸려 있는 쪽만 풀리며, 둘 다 아니면 아무 일도 하지 않는다.
    /// 잠금 코루틴과 이 통지 중 먼저 오는 쪽이 이긴다 - 코루틴은 착지 스테이트 진입이 실패했을 때의 폴백이다.
    /// </summary>
    private void HandleLandRecovered()
    {
        _isLanding = false;
        _isHardLanding = false;
    }


    /// <summary>
    /// 무거운 착지 경직의 상한 시간. 정상 경로는 OnLandRecovered(착지 클립 재생 위치)가 먼저 풀어주고,
    /// 착지 스테이트로 못 들어갔을 때 이 시간이 잠금을 끊는다.
    /// 경직 후반부(_hardLandRollCancelTime 이후)는 HandleDodge가 구르기로 캔슬할 수 있다.
    /// </summary>
    private IEnumerator Co_HardLandingLock()
    {
        yield return new WaitForSeconds(_hardLandLockTime);
        _isHardLanding = false; // 구르기 캔슬이나 OnLandRecovered로 이미 false여도 무해.
    }

    /// <summary>
    /// 가벼운 착지 잠금의 상한 시간. 무거운 착지와 달리 공격/점프는 막지 않는다 - 미끄러짐 방지가 목적.
    /// 정상 경로는 OnLandRecovered가 먼저 풀어주며, 이 코루틴은 폴백이다.
    /// </summary>
    private IEnumerator Co_SoftLandingLock()
    {
        yield return new WaitForSeconds(_softLandLockTime);
        _isLanding = false;
    }


    #endregion


    #region Handle 메서드 (Update 보조 + 입력 이벤트 + CombatVitals 이벤트 핸들러 - 전부 한곳에)

    /// <summary>Move 입력을 월드 고정축 기준 방향으로 변환한다 (카메라 무관).</summary>
    private Vector3 CalculateMoveDirection()
    {
        if (_moveInput.sqrMagnitude < 0.0001f) return Vector3.zero;

        _cameraRig.GetPlanarDirections(out Vector3 camForward, out Vector3 camRight);
        Vector3 direction = camForward * _moveInput.y + camRight * _moveInput.x;

        return direction.sqrMagnitude > 1f ? direction.normalized : direction;
    }

    /// <summary>
    /// 락온 중이면 타깃을 바라보고(이동방향 무관, 스트레이프),
    /// 락온이 아니면 이동 방향을 바라본다.
    /// </summary>
    private void HandleRotation(Vector3 moveDirection)
    {
        // 쓰러졌거나 일어나는 중에는 회전 자체를 하지 않는다. 이동 입력은 IsActionInputLocked가 0으로 만들지만
        // 락온 회전은 입력과 무관하게 타깃을 따라 돌아서, 다운된 몸이 적을 향해 계속 도는 그림이 됐다.
        // (락온 해제는 LockOnSystem이 따로 하지만, 해제되기까지의 한 프레임과 단독 씬 경로까지 여기서 막는다.)
        if (IsActionInputLocked) return;

        if (IsLockedOn)
        {
            RotateTowardsLockOnTarget(_rotationSpeed);
            return;
        }

        RotateTowards(moveDirection, _rotationSpeed);
    }


    /// <summary>
    /// 락온 타깃 쪽으로 몸통을 돌린다. 회전 속도를 인자로 받는 이유는 평상시(_rotationSpeed)와
    /// 공격 중(_lockOnAttackRotationSpeed)의 추적 속도를 다르게 가져가야 하기 때문이다.
    /// 호출 전에 IsLockedOn을 확인할 것 - 타깃이 없으면 참조할 대상 자체가 없다.
    /// </summary>
    private void RotateTowardsLockOnTarget(float rotationSpeed)
    {
        Vector3 facingDirection = _lockOnSystem.CurrentTarget.position - transform.position;
        facingDirection.y = 0f;

        RotateTowards(facingDirection, rotationSpeed);
    }


    /// <summary>주어진 방향으로 몸통을 Slerp 회전시킨다. 방향이 사실상 0이면 아무것도 하지 않는다.</summary>
    private void RotateTowards(Vector3 facingDirection, float rotationSpeed)
    {
        if (facingDirection.sqrMagnitude < MinDirectionSqrMagnitude) return;

        Quaternion targetRotation = Quaternion.LookRotation(facingDirection);
        transform.rotation = Quaternion.Slerp(transform.rotation, targetRotation, rotationSpeed * Time.fixedDeltaTime);
    }


    /// <summary>
    /// 루트모션 이동량에서 락온 타깃에게 파고드는 성분만 잘라내, 공격하며 적을 지나치지 않게 한다.
    /// 공격 클립에 담긴 전진 거리는 타깃까지의 실제 거리와 무관하므로, 적이 가까우면 그대로 통과해 버린다.
    /// 옆으로 도는 성분과 멀어지는 성분은 건드리지 않는다 - 뒤로 빠지는 모션까지 막으면 안 되기 때문.
    /// </summary>
    /// <param name="rootMotionDelta">이번 물리 스텝에 루트모션이 만든 이동량.</param>
    /// <returns>타깃과 _lockOnAttackStopDistance 이내로 붙지 않도록 접근 성분을 줄인 이동량.</returns>
    private Vector3 ClampApproachToLockOnTarget(Vector3 rootMotionDelta)
    {
        Vector3 toTarget = _lockOnSystem.CurrentTarget.position - transform.position;
        toTarget.y = 0f;

        if (toTarget.sqrMagnitude < MinDirectionSqrMagnitude) return rootMotionDelta; // 타깃과 사실상 같은 위치 - 접근 방향을 정할 수 없다.

        float distanceToTarget = toTarget.magnitude;
        Vector3 approachDirection = toTarget / distanceToTarget;

        float approachAmount = Vector3.Dot(rootMotionDelta, approachDirection); // 타깃 쪽으로 파고드는 성분(음수면 멀어지는 중)
        if (approachAmount <= 0f) return rootMotionDelta;

        float allowedApproach = Mathf.Max(0f, distanceToTarget - _lockOnAttackStopDistance);
        if (approachAmount <= allowedApproach) return rootMotionDelta;

        return rootMotionDelta - approachDirection * (approachAmount - allowedApproach);
    }

    /// <summary>
    /// 접지 중이고 상승/정지 상태(velocity.y <= 0)일 때만 중력을 리셋한다.
    /// 점프로 velocity.y가 양수가 된 직후 프레임에는 리셋되지 않도록 조건을 분리했다.
    /// </summary>
    private void HandleGravity()
    {
        if (_kcc.isGrounded && _verticalVelocity.y <= 0f)
        {
            _verticalVelocity.y = 0f;
        }
        else
        {
            _verticalVelocity.y += _gravity * Time.fixedDeltaTime;
        }
    }


    // 매 프레임 KCC에 넘길 값이라 변수에 저장만 해두고, 실제 이동 처리는 Update에서 수행한다.
    // 사망 중 입력을 그대로 받으면 시체가 걸어다닌다 - 이동은 IsGroundActionBlocked를 거치지 않는 별도 경로다.
    private void HandleMove(Vector2 input) => _moveInput = IsActionInputLocked ? Vector2.zero : input;

    private void HandleRun(bool isRunning) => _isRunning = isRunning;

    private void HandleSprint(bool isSprinting)
    {
        if (isSprinting)    // 키 입력시 바로 실행
        {
            _isSprinting = _isSprinting ? false : true; // 재 입력시 스프린트 종료
        }
    }
    /// <summary>
    /// 가드/패리 공용 입력. 같은 버튼이지만 무기에 따라 둘 중 하나로만 동작한다 - 패리 무기는 가드하지 않고, 가드 무기는 패리하지 않는다.
    /// 그래서 패리 무기로 누른 경우에는 가드 상태·모션을 켜지 않고 패리 시도만 하고 빠진다.
    /// 떼는 순간(false)은 무기 종류와 무관하게 항상 가드 해제 경로로 흘려보낸다 -
    /// 가드를 누른 채 무기를 교체해도 가드 상태가 켜진 채 남지 않도록 하기 위함.
    /// </summary>
    private void HandleGuard(bool isGuarding)
    {
        // 처형 중에는 가드를 새로 켜지 않는다 (점프/구르기/공격과 동일한 잠금).
        // 떼는 입력은 막지 않는다 - 처형 직전에 누르고 있던 가드가 해제되지 못한 채 굳는 것을 방지한다.
        if (isGuarding && (_isPerformingExecution || _isUsingItem)) return;

        if (isGuarding && CanCurrentWeaponParry())
        {
            Util.Log("패링 가능한 무기로 가드 입력이 들어와 패리 시도를 처리합니다.");
            HandleParryAttempt();
            return;
        }

        _isGuarding = isGuarding;
        _playerActor.SetGuarding(isGuarding);
        _combatVitals.SetGuarding(isGuarding); // CombatVitals가 IGuardable로서 정면 공격 판정을 하려면 가드 상태를 알아야 한다.
    }


    /// <summary>
    /// 지금 패리를 시도할 수 있는지. 원래는 시트의 WeaponData.CanParry만 따르지만,
    /// 무기 데이터가 아직 안 붙어 있어도 검증할 수 있도록 _canParry 스위치를 함께 본다.
    /// 무기 데이터가 붙으면 스위치를 끄고 시트 값만 쓰면 된다.
    /// </summary>
    private bool CanCurrentWeaponParry()
    {
        if (_canParry) return true;

        WeaponData weapon = _player != null ? _player.EquippedWeapon : null;

        return weapon != null && weapon.CanParry;
    }


    /// <summary>
    /// 패리 가능 무기로 가드 입력이 들어왔을 때 처리. 진입 조건과 흐름은 약공(ExecuteLightAttack)과 같다 -
    /// 행동 불가 상태를 거르고, 스태미나를 확인·소모한 뒤 트리거를 쏘고, 모션 길이만큼 유효 구간을 여는 코루틴을 돌린다.
    /// </summary>
    private void HandleParryAttempt()
    {
        Util.Log("패리 모션 실행 츄라이");
        // 유효 구간이 아니라 모션 전체 동안 재입력을 막는다 (공격의 _attackRoutine 체크와 같은 역할).
        // _isParrying으로 막으면 유효 구간이 닫힌 직후부터 다시 입력이 먹혀 복귀 동작의 무방비 시간이 사라진다.
        if (_parryRoutine != null) return;
        if (_attackRoutine != null) return;
        if (IsGroundActionBlocked() || _isHardLanding) return; // 공격과 동일.

        if (!CanPerformStaminaAction()) return;

        _isSprinting = false; // 전투 행동 시 질주 종료 (공격과 동일).

        TryCancelHitReaction(); // 피격 직후 유예 안이면 히트 모션을 취소하고 바로 패리로 넘어간다.

        _playerActor.PlayParry();
        ConsumeAttackStamina(isHeavy: false);

        _parryRoutine = StartCoroutine(Co_ParryRoutine());
    }


    /// <summary>
    /// 패리 모션을 재생하면서, 그중 일부 구간에만 패리 유효 판정을 연다.
    /// 유효 구간을 모션 길이로 잡으면 칼을 되돌리는 복귀 동작 내내 패리가 성립해 판정이 지나치게 관대해진다.
    /// 그래서 히트박스가 공격 모션의 일부 구간만 열리는 것과 같은 방식으로, 시작 딜레이 뒤 정해진 시간만 연다.
    /// 유효 구간이 닫힌 뒤에도 모션이 끝날 때까지는 다음 행동으로 넘어가지 못한다 - 이 무방비 시간이 패리 실패의 대가다.
    /// </summary>
    private IEnumerator Co_ParryRoutine()
    {
        Util.Log("[패리] 패리 모션 재생 시작.");
        yield return null; // SetTrigger 직후 한 프레임은 아직 전환 중이라 길이가 부정확할 수 있어 대기 (공격과 동일).

        float clipLength = _playerActor.GetCurrentStateLength();
        if (clipLength <= 0.05f || clipLength > 5f) clipLength = _parryFallbackDuration; // 안전장치: 비정상 값이면 폴백.

        if (_parryStartupTime > 0f) yield return new WaitForSeconds(_parryStartupTime);

        SetParrying(true);
        yield return new WaitForSeconds(_parryWindowDuration);
        SetParrying(false);

        // 남은 모션 시간만큼은 판정 없이 붙잡아 둔다. 클립이 유효 구간보다 짧으면 대기 없이 바로 끝난다.
        float remainingMotionTime = clipLength - _parryStartupTime - _parryWindowDuration;
        if (remainingMotionTime > 0f) yield return new WaitForSeconds(remainingMotionTime);

        _parryRoutine = null;
    }


    /// <summary>
    /// 패리 유효 구간을 켜고 끈다. 실제 판정은 CombatVitals가 하므로 그쪽에만 상태를 넘긴다.
    /// "패리 모션 중인지"는 이 값이 아니라 _parryRoutine으로 판단한다 - 유효 구간보다 모션이 길기 때문이다.
    /// </summary>
    private void SetParrying(bool isParrying)
    {
        _combatVitals.SetParrying(isParrying);
    }


    /// <summary>
    /// PlayerCombatVitals.OnParried(패리로 정면 공격을 받아넘겼을 때) 발동 시 호출된다.
    /// 공격자의 포이즈를 깨 스태거로 몰아넣는다 - 스태거된 적은 기존 처형(TryPerformExecution) 조건에 들어오므로 리포스트로 이어진다.
    /// </summary>
    private void HandleParried(Transform attacker)
    {
        IPoiseBreakable poiseTarget = attacker.GetComponentInParent<IPoiseBreakable>();
        if (poiseTarget == null)
        {
            Util.LogWarning($"[패리] {attacker.name}에게 포이즈 개념이 없어 스태거로 이어지지 않습니다 (IPoiseBreakable 미구현).");
            return;
        }

        if (CombatManager.Instance == null)
        {
            Debug.LogWarning("[패리] CombatManager.Instance가 null이라 포이즈 데미지를 적용하지 못했습니다.", this);
            return;
        }

        float parryPoiseDamage = _combatVitals.Stats.ParryPoiseDamage; // 시트(PlayerData) 값 - 캐릭터별로 다르게 줄 수 있다.

        Util.Log($"[패리] {attacker.name}의 포이즈를 {parryPoiseDamage} 만큼 깎아 스태거를 노린다.");
        CombatManager.Instance.ApplyPoiseDamage(poiseTarget, parryPoiseDamage);
    }


    /// <summary>PlayerCombatVitals.OnGuardBlocked(가드로 정면 공격을 막았을 때) 발동 시 호출된다. 실제 넉백을 코루틴으로 처리한다.</summary>
    private void HandleGuardBlocked(Transform attacker)
    {
        Util.Log($"[가드] {attacker.name}의 공격을 막고 넉백 시작.");

        _playerActor.PlayGuardHit(); // 가드 레이어의 피격 리액션. 데미지는 이미 무효화됐으므로 HandleDamaged는 타지 않는다.
        StartCoroutine(Co_GuardKnockback(attacker));
    }


    /// <summary>공격자 반대 방향으로 짧게 밀려난다. 진행 중에는 FixedUpdate가 입력 이동을 잠근다(_isGuardKnockback).</summary>
    private IEnumerator Co_GuardKnockback(Transform attacker)
    {
        _isGuardKnockback = true;

        Vector3 pushDirection = transform.position - attacker.position;
        pushDirection.y = 0f;
        pushDirection = pushDirection.sqrMagnitude > 0.0001f ? pushDirection.normalized : -transform.forward;

        float knockbackSpeed = _guardKnockbackDistance / _guardKnockbackDuration;
        float elapsed = 0f;

        while (elapsed < _guardKnockbackDuration)
        {
            _kcc.Move(pushDirection * knockbackSpeed * Time.fixedDeltaTime);
            elapsed += Time.fixedDeltaTime;
            yield return null;
        }

        _isGuardKnockback = false;
        Util.Log("[가드] 넉백 종료.");
    }


    private void HandleJump()
    {
        // 실행 판정(UpdateJumpAndLanding)이 막고 있어도, 버퍼가 채워지면 잠금이 풀리는 순간
        // 누르지도 않은 점프가 튀어나온다. 그래서 실행이 아니라 버퍼 단계에서 거른다.
        // 특히 웅크림 구간을 막지 않으면, 그 사이 한 번 더 누른 입력이 버퍼에 남았다가
        // 이륙 직후 곧바로 소비되어 더블 점프가 된다.
        if (IsJumpInputBlocked()) return;

        Util.Log("점프");
        // 여기서는 선입력 버퍼만 채운다 - 실행 조건 판정(접지/코요테/각종 잠금)은
        // UpdateJumpAndLanding(FixedUpdate)이 물리 스텝 타이밍에 맞춰 처리한다.
        // 이렇게 하면 착지 직전에 미리 눌러도 접지 순간 자동으로 점프가 나간다 (콤보 선입력과 같은 개념).
        _jumpBufferTimer = _jumpBufferTime;
    }

    /// <summary>
    /// 이동 상태(달리기/질주)에 따른 스태미나 지속 소모. 걷기는 소모하지 않는다.
    /// 지상에서 이동 입력이 실제로 들어와 있을 때만 적용한다.
    /// </summary>
    private void ConsumeMoveStamina()
    {
        if (!_kcc.isGrounded || _moveInput == Vector2.zero) return;

        float drainPerSecond = 0f;
        if (_isSprinting) drainPerSecond = _sprintStaminaDrainPerSecond;
        else if (_isRunning) drainPerSecond = _runStaminaDrainPerSecond;

        _combatVitals.DrainStamina(drainPerSecond * Time.fixedDeltaTime);
    }


    private void HandleDodge()
    {
        /* TODO: 무적 0.4s 구르기, Dodge 상태 전이 */
        Util.Log("구르기");
        // 무거운 착지만 예외다 - 아래에서 후반부 캔슬을 따로 판정한다.
        if (IsGroundActionBlocked()) return;

        // 무거운 착지 경직은 후반부부터 구르기로 캔슬할 수 있다 (경직을 끝까지 강제하면 답답하고,
        // 처음부터 열어주면 무거운 착지의 페널티가 사라진다 - 소울라이크 표준 감각).
        if (_isHardLanding)
        {
            if (Time.time - _hardLandingStartTime < _hardLandRollCancelTime) return;
            _isHardLanding = false; // 구르기 캔슬 - 잠금 즉시 해제 (Co_HardLandingLock이 나중에 다시 false로 덮어써도 무해).
        }

        // 공격 중이면 콤보 윈도우(복귀 자세 시작 = 릴리즈 이벤트 발생 이후)가 열린 뒤에만 캔슬해서 구를 수 있다.
        // 아직 타격 활성 구간(윈도우 열리기 전)이면 구르기 입력 자체를 막는다 - 판정이 나가기도 전에
        // 무적으로 빠져나가는 것을 방지한다.
        if (_attackRoutine != null && !_isComboWindowOpen) return;

        // 소모는 모션 재생 뒤(Co_DodgeRoutine)에서 하고, 여기서는 "가능한지"만 본다.
        if (!CanPerformStaminaAction()) return;

        TryCancelHitReaction(); // 피격 직후 유예 안이면 히트 모션을 취소하고 바로 구르기로 넘어간다.

        OnPlayerAction?.Invoke(transform, transform.position, PlayerActionType.Roll); // 실제 구르기 성립 -> 어그로 통지
        _dodgeRoutine = StartCoroutine(Co_DodgeRoutine());
    }


    /// <summary>
    /// 피격 직후 _hitReactionCancelGrace 안에 다른 행동(구르기/패리)이 성립했으면 히트 모션을 취소한다.
    /// 점프의 코요테 타임과 같은 성격의 유예다 - "거의 동시에 눌렀다"를 플레이어 쪽에 유리하게 해석한다.
    /// 데미지는 이미 적용된 것을 그대로 둔다. 되돌리려면 무적 판정이 데미지 적용 단계에 있어야 하는데,
    /// 지금은 HandleDamaged에서 히트 모션만 거르는 구조라 소급 무효화가 성립하지 않는다.
    /// </summary>
    private void TryCancelHitReaction()
    {
        if (Time.time - _lastDamagedTime > _hitReactionCancelGrace) return;

        _playerActor.CancelHitReaction();
    }

    /// <summary>
    /// 구르기 클립의 무적 종료 지점(PlayerActor.OnDodgeInvincibleEnd, 재생 위치 감시)을 받아 무적을 조기 종료한다.
    /// 구르기 이동/모션 자체는 계속 진행되고 무적만 풀린다 - "구르기 후반부는 맞는다"는 소울라이크 감각.
    ///
    /// Dodge 상태 전이 자체가 끊겨도(피격 등) Co_DodgeRoutine이 끝에서 반드시 해제하므로
    /// 무적이 켜진 채 남지 않는다. 즉 재생 위치 감시와 코루틴 폴백 중 먼저 오는 쪽이 이긴다.
    /// </summary>
    private void HandleDodgeInvincibleEnd()
    {
        // 구르기가 아닐 때 들어온 통지(전이 도중 이전 클립에서 뒤늦게 잡힌 잔여분)는 무시한다.
        // 이걸 막지 않으면 방금 시작한 다음 행동의 무적을 엉뚱하게 꺼버린다.
        if (!_isDodging) return;

        EndDodgeInvincible("재생 위치 감시");
    }


    /// <summary>
    /// 구르기 무적을 종료한다. 재생 위치 감시와 시트 시간(DodgeIFrame) 중 먼저 도달한 쪽이 호출하며,
    /// 이번 구르기에서 한 번만 실제로 처리된다.
    /// </summary>
    /// <param name="reason">무적을 끝낸 주체 - 어느 쪽이 먼저 왔는지 로그로 구분하기 위한 값.</param>
    private void EndDodgeInvincible(string reason)
    {
        if (_dodgeInvincibleEnded) return;
        _dodgeInvincibleEnded = true;

        IsInvincible = false;
        Util.Log($"[구르기] 무적 종료 - {reason}.");
    }


    private IEnumerator Co_DodgeRoutine()
    {
        _isDodging = true;
        IsInvincible = true;
        _dodgeInvincibleEnded = false; // 이번 구르기의 무적 종료 통지를 다시 받을 수 있게 초기화.

        // 공격 중 구르기가 들어온 경우: 진행 중이던 공격 코루틴 자체를 멈춰야 한다 (CancelAttackRecovery 참고).
        CancelAttackRecovery();
        _isNextLightAttack = false;
        _isNextHeavyAttack = false;

        _playerActor.PlayDodge();
        // 구르기 이동은 클립이 만든다. 여기서 켜 두면 전이 구간의 이동량까지 빠짐없이 쌓인다
        // (PlayerActor.OnAnimatorMove가 트랜스폼을 직접 옮기지 않고 누적만 하므로, 실제 적용은 아래 루프의 몫이다).
        _playerActor.SetRootMotion(true);
        _combatVitals.DrainStamina(_dodgeStaminaCost); // 게이지가 모션보다 앞서 줄지 않도록 재생 직후에 소모한다.

        // 락온 중에는 forward가 항상 타깃을 향하므로, 여기서 forward 고정을 쓰면 어느 방향키를 눌러도
        // 타깃 쪽으로만 구르는 버그가 된다 - 락온 중에는 입력 방향으로, 입력이 없으면 뒤로(백스텝) 구른다.
        Vector3 dodgeDirection;
        if (IsLockedOn)
        {
            Vector3 inputDirection = CalculateMoveDirection();
            dodgeDirection = inputDirection.sqrMagnitude > 0.0001f ? inputDirection.normalized : -transform.forward;
        }
        else
        {
            dodgeDirection = transform.forward; // 비락온: 캐릭터가 보고 있는 방향으로 고정
        }

        // 구르기 방향을 캐릭터 로컬 기준으로 환산해 둔다 - 락온 중엔 DodgeStrafe 블렌드트리가 이 값(MoveX/MoveY)으로
        // 전/후/좌/우 등 방향별 구르기 클립을 고른다. 비락온일 땐 dodgeDirection이 항상 forward라 (0, 1)로 고정된다.
        Vector3 localDodgeDirection = transform.InverseTransformDirection(dodgeDirection);
        _dodgeStrafeMove = new Vector2(localDodgeDirection.x, localDodgeDirection.z);

        // 구르기 스테이트에 실제로 들어가기를 먼저 기다린다.
        // PlayDodge()는 트리거만 세울 뿐이고 애니메이터는 그 다음 평가 때 전이를 시작하므로, 이 시점의
        // IsInTransition()은 "이미 끝나서"가 아니라 "아직 시작조차 안 해서" false다. 그래서 전이 종료만
        // 기다리면 대기가 통째로 통과되고, 아래에서 Locomotion의 길이/해시를 구르기 것으로 잘못 읽는다.
        // 그 상태로 이동 루프에 들어가면 IsInDodgeState가 false라 첫 바퀴에서 break되어, 모션만 재생되고
        // 이동·무적·이동잠금이 전부 한 프레임 만에 풀린다 (단발 구르기가 제자리에서 구르던 원인).
        // 연속 구르기는 CancelDodgeRecovery를 거쳐 이미 Dodge 스테이트 안에서 새 코루틴이 시작되므로
        // 이 대기가 없어도 우연히 동작했다 - 그래서 "두 번 연속 눌러야 나간다"로 보였다.
        //
        // 반드시 _dodgeStrafeMove를 정한 뒤에 기다려야 한다 - 락온 중에는 그 값으로 DodgeStrafe 블렌드트리가
        // 방향별 클립을 고르므로, 값을 넘기기 전에 길이를 읽으면 엉뚱한 클립의 길이를 잡는다.
        float transitionWaitTime = 0f;
        while (!_playerActor.IsInDodgeState && transitionWaitTime < MaxTransitionWaitTime)
        {
            transitionWaitTime += Time.deltaTime;
            yield return null;
        }

        // 진입한 뒤에는 전이가 끝나기를 마저 기다린다. 전이 중에 읽으면 이전 스테이트와 섞인 길이·해시가
        // 잡히기 때문이다. 위 대기와 상한을 공유해, 둘을 합쳐 MaxTransitionWaitTime을 넘기지 않는다.
        while (_playerActor.IsInTransition() && transitionWaitTime < MaxTransitionWaitTime)
        {
            transitionWaitTime += Time.deltaTime;
            yield return null;
        }

        // 실제 구르기 클립의 길이. 고정값(_dodgeDuration)으로 두면 이동이 먼저 끝나고 모션만 남아
        // 제자리에서 계속 구르는 것처럼 보인다 - 캐릭터마다 컨트롤러가 갈라져 있어 더 벌어진다.
        float clipLength = _playerActor.GetCurrentStateLength();
        if (clipLength <= MinValidClipLength || clipLength > MaxValidClipLength) clipLength = _dodgeDuration; // 안전장치: 비정상 값이면 폴백.

        // 무적 지속 시간의 상한. 재생 위치 감시(OnDodgeInvincibleEnd)가 먼저 오면 그쪽이 이기고, Dodge 상태 전이가 끊겨 그게 안 오면 이 시간이 무적을 끊는다.
        // 시트 값이 0(미입력)이면 상한을 두지 않고 구르기 전체를 무적으로 둔다 - 기존 동작 유지.
        float invincibleDuration = _combatVitals.Stats.DodgeIFrame;

        // 구르기 거리를 이동 단계에 따라 한 단계당 일정 비율씩 늘린다 (걷기 1배 / 달리기 1.2배 / 질주 1.4배).
        // 속도에 정비례시키면 질주 구르기가 지나치게 멀어져서, 단계별 가산 방식을 쓴다.
        // 굴러가는 도중 입력이 바뀌어도 거리가 변하지 않도록, 루프 진입 전에 한 번만 확정한다.
        int speedTier = _isSprinting ? SprintSpeedTier : (_isRunning ? RunSpeedTier : WalkSpeedTier);
        float dodgeDistance = _dodgeDistance * (1f + _dodgeDistanceStepPerTier * speedTier);

        // 이 클립의 원래 루트모션 거리를 알고 있으면 목표 거리에 맞게 배율을 잡는다.
        // 아직 모르면(그 클립의 첫 구르기) 이번 한 번은 예전처럼 직접 밀어 거리를 맞추면서, 클립이 만든
        // 이동량을 재 두기만 한다 - 측정용 한 번만 거리가 어긋나는 것을 피하려는 것이다.
        long clipKey = _playerActor.GetCurrentStateKey();
        bool hasNativeDistance = _dodgeClipNativeDistances.TryGetValue(clipKey, out float nativeDistance)
                                 && nativeDistance > MinValidNativeDodgeDistance;
        float rootMotionScale = hasNativeDistance ? dodgeDistance / nativeDistance : 1f;

        // 배율이 상한을 넘으면 측정이 잘못된 것으로 보고 루트모션을 포기한다. 그대로 곱하면 구르기가 날아간다.
        if (hasNativeDistance && rootMotionScale > MaxRootMotionScale)
        {
            Debug.LogWarning($"[{name}] 구르기 클립의 루트모션 이동량({nativeDistance:F3}m)이 목표 거리({dodgeDistance:F2}m)에 비해 너무 작습니다. " +
                             "클립의 Root Transform Position(XZ)이 Bake Into Pose로 잠겨 있는지 확인하세요. 이번에는 수동 이동으로 진행합니다.", this);
            hasNativeDistance = false;
            _dodgeClipNativeDistances.Remove(clipKey); // 잘못 잰 값을 남겨두면 다음번에도 같은 판정을 되풀이한다.
        }

        float dodgeSpeed = dodgeDistance / clipLength; // 측정 중일 때만 쓰는 수동 이동 속도(거리/시간 평균).

        float measuredNativeDistance = 0f;
        float elapsed = 0f;

        // 전이를 기다리는 동안 쌓인 이동량은 버린다. 이전 스테이트와 섞여 만들어진 값이라 구르기 클립의
        // 이동량이 아니고, 루프 첫 프레임에 한꺼번에 소비되면서 배율까지 곱해져 시작 지점이 툭 튄다.
        _playerActor.ConsumeRootMotionDelta();

        while (elapsed < clipLength)
        {
            if (invincibleDuration > 0f && elapsed >= invincibleDuration)
            {
                EndDodgeInvincible($"시트 DodgeIFrame {invincibleDuration}초 경과");
            }

            // 애니메이터가 구르기 스테이트를 벗어났으면 이동을 그만둔다. 그 뒤의 deltaPosition은 다른 클립이
            // 만든 것이라 구르기 이동이 아니고, 스테이트가 바뀌는 순간 루트모션 기준점(Based Upon)이 새로
            // 잡히면서 큰 델타가 한 번 튀는데, 거기에 정규화 배율까지 곱해지면 순간이동처럼 보인다.
            // 무적 종료 지점(0.6)과 Dodge -> Locomotion 전이 지점이 붙어 있어 그 타이밍에 증상이 나온다.
            if (!_playerActor.IsInDodgeState) break;

            // 루트모션이 만든 이번 프레임 이동량. 소비는 매 프레임 해야 다음 프레임 값과 섞이지 않는다.
            Vector3 rootDelta = _playerActor.ConsumeRootMotionDelta();

            // 거리 정규화는 수평 성분만 대상으로 한다. 높이까지 같은 배율로 늘리면 목표 거리가 클립 원래
            // 거리보다 클수록 몸이 그만큼 더 높이 솟아, 구르기가 점프처럼 보인다.
            Vector3 horizontalDelta = new Vector3(rootDelta.x, 0f, rootDelta.z);
            measuredNativeDistance += horizontalDelta.magnitude;

            if (hasNativeDistance)
            {
                // 방향까지 클립이 정하므로 dodgeDirection을 곱하지 않는다 - 락온 중 좌우/뒤 구르기는
                // DodgeStrafe 블렌드트리가 고른 클립이 그 방향으로 움직여 준다.
                Vector3 scaledDelta = horizontalDelta * rootMotionScale;

                // 한 프레임에 튀어나온 과도한 이동은 잘라낸다 (순간이동 방지).
                float maxStep = dodgeSpeed * Time.deltaTime * MaxDodgeStepFactor;
                if (scaledDelta.sqrMagnitude > maxStep * maxStep) scaledDelta = scaledDelta.normalized * maxStep;

                // 높이(y)는 배율 없이 클립 값을 그대로 넘겨, 뜨는 높이는 애니메이션이 만든 그대로 유지한다.
                scaledDelta.y = rootDelta.y;

                _kcc.Move(scaledDelta);
            }
            else
            {
                float t = elapsed / clipLength;
                // 시작은 그대로, 끝부분(약 70% 지점부터)에서 자연스럽게 감속해 뚝 끊기는 느낌을 줄인다.
                float speedMultiplier = t < 0.7f ? 1f : 1f - Mathf.SmoothStep(0f, 1f, (t - 0.7f) / 0.3f);

                // 수평은 직접 밀되 높이는 클립 값을 그대로 쓴다 - 측정용 첫 구르기만 몸이 안 뜨면 그것대로 어색하다.
                Vector3 manualDelta = dodgeDirection * dodgeSpeed * speedMultiplier * Time.deltaTime;
                manualDelta.y = rootDelta.y;

                _kcc.Move(manualDelta);
            }

            // 이 루프는 yield return null로 "프레임"마다 도므로 경과도 프레임 시간으로 재야 한다.
            // fixedDeltaTime을 더하면 프레임레이트에 따라 루프가 일찍/늦게 끝난다 - 60fps 밖에서는
            // 클립이 끝나기도 전에 루프가 빠져나가 구르기 이동이 잘리고, 그 잘린 양을 클립 원래 거리로
            // 잘못 기억해 다음 구르기의 정규화 배율까지 어긋난다.
            // (루트모션 델타는 실제 경과 시간 기준으로 쌓이므로 이 축을 맞춰야 한다.)
            elapsed += Time.deltaTime;
            yield return null;
        }

        // 측정이 끝났으면 다음 구르기부터 쓰도록 남긴다. 클립이 루트모션을 아예 안 가진 경우(Bake Into Pose)
        // 측정값이 0에 가까운데, 그때 캐싱해두면 다음번에 0으로 나누게 되므로 유효한 값만 담는다.
        if (!hasNativeDistance && measuredNativeDistance > MinValidNativeDodgeDistance)
        {
            _dodgeClipNativeDistances[clipKey] = measuredNativeDistance;
        }

        _playerActor.SetRootMotion(false);
        IsInvincible = false;
        _isDodging = false;
        _dodgeRoutine = null;
    }


    private void HandleLightAttack()
    {
        Util.Log("약공");
        _isSprinting = false;   // 전투 행동 시 질주 종료

        // 무거운 착지는 공통 판정에 없으므로 여기서 함께 본다 (구르기만 후반부 캔슬을 허용해 성격이 다르다).
        if (IsGroundActionBlocked() || _isHardLanding) return;

        if (_attackRoutine != null)
        {
            _isNextLightAttack = true;
            _isNextHeavyAttack = false;

            // 콤보 윈도우가 이미 열려있으면(OnComboWindowOpen 지점을 이미 지난 뒤) 복귀 자세를 더 기다릴 이유가
            // 없다 - 지금 바로 끊고 이어붙인다. 아직 안 열렸으면 예약만 해두고, 윈도우가 열릴 때 자동으로 이어진다.
            if (_isComboWindowOpen) ConsumeBufferedAttack();
            return;
        }

        ExecuteLightAttack();
    }

    /// <summary>
    /// 약공을 실제로 실행한다 (트리거 재생 + 코루틴 시작). HandleLightAttack의 첫 진입과, 버퍼링된 다음 타 실행
    /// (콤보 윈도우 / 코루틴 자연 종료 양쪽 경로) 모두 이 메서드를 거치므로 처형 체크가 매 타 일관되게 적용된다.
    /// </summary>
    /// <returns>공격(또는 대체 처형)이 실제로 시작됐으면 true. 스태미나 부족으로 불발이면 false - 호출부가 뒤처리해야 한다.</returns>
    private bool ExecuteLightAttack()
    {
        // 조건(앞: 스태거, 뒤: 낮은 어그로)이 맞는 대상이 근처에 있으면 약공 대신 처형이 나간다.
        // 처형은 일반 공격이 아니므로 어그로 통지(LightAttack)나 평소 콤보 흐름을 타지 않는다.
        // (버퍼링된 다음 타 실행 시에도 이 체크를 다시 거치므로, 콤보 중간에 처형 기회가 열리면 그쪽으로 갈아탄다.)
        if (TryPerformExecution()) return true; // 처형으로 대체됨 - 전용 잠금 코루틴이 뒤처리를 맡는다.

        // 소모는 모션 재생 뒤에 하고, 여기서는 "가능한지"만 본다 - 소모를 먼저 하면 게이지가 애니메이션보다 앞서 줄어든다.
        if (!CanPerformStaminaAction()) return false;

        OnPlayerAction?.Invoke(transform, transform.position, PlayerActionType.LightAttack); // 약공 성립 -> 어그로 통지

        _isCurrentAttackHeavy = false; // 약공 - 히트박스 활성화 시 강공격 배율을 적용하지 않는다.

        // 콤보 연결(1타->2타->3타...)과 종료는 Animator의 Transition이 직접 관리한다.
        // 코드는 "약공 입력이 들어왔다"는 트리거만 쏘면 되고, 지금이 몇 타인지/이어갈지 말지는 신경 쓰지 않는다.
        _playerActor.PlayLightAttack();
        ConsumeAttackStamina(isHeavy: false);

        // 새 타가 시작됐으니 이전 타의 콤보 윈도우 상태는 초기화한다 (이번 타 자신의 이벤트가 다시 열어줄 것).
        _isComboWindowOpen = false;

        // 공격 모션 동안 루트모션을 켜서, 클립에 담긴 전진을 KCC를 통해 이동시킨다.
        _attackRoutine = StartCoroutine(Co_AttackMotionRoutine());
        return true;
    }


    /// <summary>
    /// 지상 행동(공격·패리·구르기) 입력을 지금 받을 수 없는 상태인지.
    ///
    /// 같은 조건이 약공·강공·패리·구르기 네 곳에 흩어져 있어 한 곳만 빠뜨리는 사고가 반복됐다
    /// (착지 잠금 _isLanding이 이동과 구르기에는 걸려 있는데 공격과 패리에는 빠져 있어,
    ///  착지 모션 중에 루트모션 공격이 나가며 미끄러지던 것이 그 예다).
    /// 새로운 차단 조건이 생기면 이 메서드 한 곳에만 추가한다.
    ///
    /// 여기 넣지 않는 것 둘:
    /// - 무거운 착지(_isHardLanding): 구르기만 후반부 캔슬을 허용해 호출부마다 처리가 다르다.
    /// - 점프 선입력: 공중에서 미리 눌러두는 것이 버퍼의 목적이라 접지 검사가 맞지 않는다
    ///   (IsJumpInputBlocked를 따로 둔 이유).
    /// </summary>
    /// <returns>차단 상태면 true. 호출부는 곧바로 return한다.</returns>
    private bool IsGroundActionBlocked()
    {
        if (_isStaggered
            || _isPerformingExecution
            || _isUsingItem
            || _isJumpCharging
            || _isLanding
            || !_kcc.isGrounded
            || IsActionInputLocked)
        {
            return true;
        }

        // 구르기는 무적 구간에서만 막는다. 무적이 끝난 뒤(후반부 태일)에는 다른 행동을 받아들이되,
        // 아직 재생 중인 구르기 코루틴이 남아 있으면 강제로 끊어야 새 행동과 이동/애니메이션이 겹치지 않는다.
        if (_isDodging)
        {
            if (IsInvincible) return true;
            CancelDodgeRecovery();
        }

        return false;
    }


    /// <summary>
    /// 점프가 진행 중인지 - 웅크림 시작부터 실제로 땅을 떠나 상승이 끝날 때까지.
    ///
    /// _isJumpCharging만으로는 부족하다. 이륙(HandleJumpLiftOff)은 수직 속도를 넣기만 할 뿐이라
    /// 그 시점의 캐릭터는 아직 접지 상태이고, KCC가 실제로 몸을 띄우는 것은 그 다음 스텝이다.
    /// 그래서 _isJumpCharging이 꺼지는 순간부터 땅을 뜨기까지 한두 프레임의 무방비 구간이 생기고,
    /// 그 사이에 재점프가 통과해 2단 점프가 됐다.
    ///
    /// 상승 속도가 남아 있는 동안까지 묶어야 이 창이 닫힌다.
    /// 접지 중 평상시 수직 속도는 ApplyGravity가 0으로 고정하므로, 양수라면 점프 직후가 확실하다.
    /// </summary>
    private bool IsJumpInProgress => _isJumpCharging || _verticalVelocity.y > 0f;


    /// <summary>
    /// 점프 선입력을 버퍼에 넣을 수 없는 상태인지.
    ///
    /// 접지 여부를 보지 않는 것이 핵심이다 - 착지 직전에 미리 눌러두면 접지 순간 자동으로 나가는 것이
    /// 이 버퍼의 목적이기 때문이다. 대신 "잠금이 풀리는 순간 누르지도 않은 점프가 튀어나오는" 구간을 막는다.
    /// </summary>
    /// <returns>차단 상태면 true. 호출부는 버퍼를 채우지 않고 return한다.</returns>
    private bool IsJumpInputBlocked()
    {
        return _isPerformingExecution
            || _isUsingItem
            || IsJumpInProgress
            || _isLanding
            || _isHardLanding
            || IsActionInputLocked; // 다운·사망·부활 모션 중에는 버퍼에 넣는 것부터 막는다 - 넣어두면 잠금이 풀리는 순간 튀어나온다.
    }


    /// <summary>
    /// 스태미나를 쓰는 행동(공격·구르기)을 지금 시작할 수 있는지. 소모는 하지 않고 판정만 한다.
    /// 소모량이 보유량보다 커도 진행시키고("마지막 한 방은 나간다"), 완전히 바닥난 경우에만 막는다.
    /// 바닥남의 판정은 탈진 상태로 본다 - 0에 닿은 직후 회복이 올려놓는 소수점으로 다음 행동이
    /// 곧바로 나가버리는 것을 막기 위함이다(PlayerCombatVitals.IsStaminaExhausted 주석 참고).
    /// </summary>
    private bool CanPerformStaminaAction()
    {
        if (!_combatVitals.IsStaminaExhausted) return true;

        Util.Log("[스태미나] 바닥나서 행동 취소.");
        return false;
    }


    /// <summary>
    /// 이번 공격의 스태미나를 소모한다. 소모량은 무기의 staminaCost가 원칙이고,
    /// 장착 무기 데이터가 아직 연결되지 않아 지금은 PlayerStats.BaseStaminaCost를 쓴다.
    /// 진행 가능 여부는 CanPerformStaminaAction이 이미 판정했으므로 여기서는 깎기만 한다.
    /// TODO: 장비 시스템 연결 후 장착 무기의 WeaponData.staminaCost를 참조하도록 교체.
    /// </summary>
    /// <param name="isHeavy">강공이면 true - 소모량에 HeavyAttackStaminaMultiplier를 곱한다.</param>
    private void ConsumeAttackStamina(bool isHeavy)
    {
        float cost = _combatVitals.Stats.BaseStaminaCost;
        if (isHeavy) cost *= HeavyAttackStaminaMultiplier;

        _combatVitals.DrainStamina(cost);
    }


    private void HandleHeavyAttack()
    {
        /* TODO: 강공 애니메이션 + WeaponHitbox 활성 */
        Util.Log("강공");
        _isSprinting = false;   // 전투 행동 시 질주 종료

        if (IsGroundActionBlocked() || _isHardLanding) return; // 약공과 동일.

        // 약공과 동일하게, 이미 공격 모션 재생 중이면 지금 끊지 않고 다음 입력으로 예약한다.
        if (_attackRoutine != null)
        {
            _isNextHeavyAttack = true;
            _isNextLightAttack = false;

            if (_isComboWindowOpen) ConsumeBufferedAttack();
            return;
        }

        ExecuteHeavyAttack();
    }

    /// <summary>
    /// 약공을 실제로 실행한다 (트리거 재생 + 코루틴 시작). HandleLightAttack의 첫 진입과, 버퍼링된 다음 타 실행
    /// (콤보 윈도우 / 코루틴 자연 종료 양쪽 경로) 모두 이 메서드를 거치므로 처형 체크가 매 타 일관되게 적용된다.
    /// </summary>
    /// <returns>공격(또는 대체 처형)이 실제로 시작됐으면 true. 스태미나 부족으로 불발이면 false - 호출부가 뒤처리해야 한다.</returns>
    private bool ExecuteHeavyAttack()
    {
        // 조건(앞: 스태거, 뒤: 낮은 어그로)이 맞는 대상이 근처에 있으면 약공 대신 처형이 나간다.
        // 처형은 일반 공격이 아니므로 어그로 통지(LightAttack)나 평소 콤보 흐름을 타지 않는다.
        // (버퍼링된 다음 타 실행 시에도 이 체크를 다시 거치므로, 콤보 중간에 처형 기회가 열리면 그쪽으로 갈아탄다.)
        if (TryPerformExecution()) return true; // 처형으로 대체됨 - 전용 잠금 코루틴이 뒤처리를 맡는다.

        // 소모는 모션 재생 뒤에 하고, 여기서는 "가능한지"만 본다 - 소모를 먼저 하면 게이지가 애니메이션보다 앞서 줄어든다.
        if (!CanPerformStaminaAction()) return false;

        OnPlayerAction?.Invoke(transform, transform.position, PlayerActionType.HeavyAttack); // 강공 성립 -> 어그로 통지

        _isCurrentAttackHeavy = true; // 강공 - 히트박스 활성화 시 강공격 배율을 적용한다.

        // 콤보 연결(1타->2타->3타...)과 종료는 Animator의 Transition이 직접 관리한다.
        // 코드는 "약공 입력이 들어왔다"는 트리거만 쏘면 되고, 지금이 몇 타인지/이어갈지 말지는 신경 쓰지 않는다.
        _playerActor.PlayHeavyAttack();
        ConsumeAttackStamina(isHeavy: true);

        // 새 타가 시작됐으니 이전 타의 콤보 윈도우 상태는 초기화한다 (이번 타 자신의 이벤트가 다시 열어줄 것).
        _isComboWindowOpen = false;

        // 공격 모션 동안 루트모션을 켜서, 클립에 담긴 전진을 KCC를 통해 이동시킨다.
        _attackRoutine = StartCoroutine(Co_AttackMotionRoutine());
        return true;
    }

    #region Attack Motion Routine
    /// <summary>
    /// 공격 모션 한 타 동안 히트박스를 켜고 루트모션을 활성화한다.
    /// 클립 길이만큼(복귀 자세까지 포함한 전체 길이) 유지한 뒤 루트모션을 끄고, 선입력 버퍼를 확인해
    /// 예약된 다음 타가 있으면 이어서 실행한다.
    /// 이건 "클립에 콤보 윈도우 이벤트가 없거나, 윈도우가 열렸는데도 끝까지 입력이 안 들어온 경우"를 위한
    /// 자연 종료 경로다 - 보통은 HandleComboWindowOpen이나 그 이후의 즉시 이어붙임이 이 지점보다 먼저 처리한다.
    /// </summary>
    private IEnumerator Co_AttackMotionRoutine()
    {
        _playerActor.SetRootMotion(true);

        // 직전 타가 판정을 연 채로 StopCoroutine된 경우 히트박스가 켜진 채 남는다.
        // 그 상태면 이번 타의 예비 동작 내내 판정이 살아있으므로 먼저 닫고 시작한다.
        CloseHitBox();
        _isHitBoxWindowInterrupted = false; // 이전 타에서 끊긴 이력은 이번 타와 무관하다.

        yield return null; // SetTrigger 직후 한 프레임은 전환이 시작조차 안 된 상태라 최소 한 프레임은 넘긴다.

        // 전환이 끝날 때까지 기다린다 - 전환 중에는 아직 직전 클립을 가리켜서 클립 길이를 잘못 읽는다.
        // 다만 이 대기가 항상 성공한다고 가정하지는 않는다 (아래 판정 구간 주석 참고).
        float transitionWaitTime = 0f;
        while (_playerActor.IsInTransition() && transitionWaitTime < MaxTransitionWaitTime)
        {
            transitionWaitTime += Time.deltaTime;
            yield return null;
        }

        float clipLength = _playerActor.GetCurrentStateLength();
        if (clipLength <= MinValidClipLength || clipLength > MaxValidClipLength) clipLength = FallbackClipLength; // 안전장치: 비정상 값이면 폴백.

        // 히트박스와 트레일은 여기서 다루지 않는다. 판정 구간은 PlayerActor가 매 프레임 재생 위치를 보고
        // 판단해 OnHitBoxWindowOpened/Closed로 알려주며, 이 컨트롤러는 그 통지를 받아 켜고 끄기만 한다.
        // 이 코루틴은 공격 모션의 길이(콤보 연결 타이밍)와 루트모션 수명만 책임진다.
        yield return new WaitForSeconds(clipLength);

        _playerActor.SetRootMotion(false);
        _isComboWindowOpen = false;
        _attackRoutine = null; // 아래 Execute*Attack 재호출이 "공격 중"으로 오인해 다시 버퍼링하지 않도록, 확인 전에 반드시 비운다.

        bool nextAttackStarted = false;

        if (_isNextLightAttack)
        {
            _isNextLightAttack = false;
            nextAttackStarted = ExecuteLightAttack();
        }
        else if (_isNextHeavyAttack)
        {
            _isNextHeavyAttack = false;
            nextAttackStarted = ExecuteHeavyAttack();
        }

        if (!nextAttackStarted)
        {
            // 위 판정 루프가 이미 닫았지만, 어떤 경로로든 열린 채 남지 않도록 한 번 더 닫는다.
            CloseHitBox();

            // 이어갈 콤보가 없거나, 예약된 다음 타가 스태미나 부족으로 불발된 경우 - 공격 자세에 머물지 않도록
            // 명시적으로 Locomotion으로 전이시킨다.
            // 이게 없으면 코드는 이미 KCC 이동을 재개했는데(RootMotion off) 애니메이터만 공격 상태에 남아 미끄러진다 -
            // Any State -> Locomotion(AttackCancel) 전이를 태워 이동 즉시 로코모션이 되게 한다.
            _playerActor.CancelAttack();
            yield return null; // 한 프레임 뒤 전이가 트리거를 소비했는지 확인.
            _playerActor.ResetAttackCancelTrigger(); // 이미 Locomotion이라 소비되지 않았다면 남은 취소 트리거를 정리 (다음 행동을 즉시 취소하지 않게).
        }
    }

    /// <summary>
    /// 공격 클립의 "복귀 자세 시작 직전" 지점(PlayerActor.OnComboWindowOpen, 재생 위치 감시)을 지났을 때 호출된다.
    /// 이 시점부터는 _isComboWindowOpen을 true로 유지해, 그 이후 언제 입력이 들어오든(지금 당장이든 복귀 자세
    /// 재생 도중이든) HandleLightAttack/HandleHeavyAttack이 즉시 이어붙이게 한다 - 윈도우가 "그 순간 한 번"이
    /// 아니라 "그 뒤로 계속 열려있는 상태"가 되는 것이 핵심이다.
    /// 이미 버퍼링된 입력이 있으면(윈도우가 열리기 전에 미리 눌러둔 경우) 지금 바로 소비한다.
    /// </summary>
    private void HandleComboWindowOpen()
    {
        if (_isStaggered || _isPerformingExecution || _isUsingItem) return; // 콤보 도중 스태거/처형/아이템 행동이 끼어들었으면 이어붙이지 않는다.

        // 공격 클립을 재사용하는 다른 상태(패리 등)에서 이 이벤트가 오면
        // 콤보 윈도우가 열려 버퍼된 공격이 그 자리에서 튀어나온다. 클립이 아니라
        // "지금 공격 코루틴이 도는 중인가"를 기준으로 걸러야 한다.
        if (_attackRoutine == null) return;

        // 히트박스는 여기서 닫지 않는다 - 판정 구간은 Co_AttackMotionRoutine이 클립 진행률로 직접 관리한다.
        // 이 이벤트는 이제 "입력 버퍼를 열어 콤보를 이어붙이는" 역할만 한다.
        _isComboWindowOpen = true;

        if (_isNextLightAttack || _isNextHeavyAttack) ConsumeBufferedAttack();
    }


    /// <summary>
    /// PlayerActor가 판정 구간 진입을 알렸을 때. 피격으로 이번 타의 판정이 끊겼으면 무시한다.
    /// </summary>
    private void HandleHitBoxWindowOpened()
    {
        if (_isHitBoxWindowInterrupted) return;

        OpenHitBox();
    }


    /// <summary>
    /// PlayerActor가 판정 구간 종료를 알렸을 때. 구간이 끝났으니 다음 타를 위해 중단 표시도 함께 푼다.
    /// </summary>
    private void HandleHitBoxWindowClosed()
    {
        CloseHitBox();
        _isHitBoxWindowInterrupted = false;
    }


    /// <summary>
    /// 히트박스와 트레일을 함께 켠다. 판정과 궤적은 항상 같은 구간이어야 하므로 한 메서드로 묶어
    /// 짝이 어긋나지 않게 한다.
    /// </summary>
    private void OpenHitBox()
    {
        _weaponHitbox.Activate(_isCurrentAttackHeavy);
        if (_weaponTrail != null) _weaponTrail.Play();
        _playerActor.RaiseAttackHitBox(); // 판정이 실제로 열린 순간 = 이펙트 바인더의 OnHitBox 시점.
    }


    /// <summary>히트박스와 트레일을 함께 끈다. 공격이 중간에 끊기는 모든 경로에서도 이걸 호출해야 한다.</summary>
    private void CloseHitBox()
    {
        _weaponHitbox.Deactivate();
        if (_weaponTrail != null) _weaponTrail.Stop();
    }


    /// <summary>
    /// 진행 중인 공격의 판정을 즉시 닫는다. 공격 모션 자체는 그대로 두고 판정만 끊고 싶을 때 쓴다
    /// (공격 도중 피격 - 맞으면서도 칼이 나가 서로 주고받는 그림이 되는 것을 막는다).
    /// 남은 구간 동안 다시 열리지 않으므로, 이번 타는 끝까지 판정 없이 모션만 재생된다.
    /// </summary>
    private void InterruptHitBoxWindow()
    {
        if (!_playerActor.IsHitBoxWindowOpen) return; // 판정 구간이 아니면 끊을 것도 없다.

        _isHitBoxWindowInterrupted = true;
        CloseHitBox();
    }

    /// <summary>
    /// 버퍼링된 다음 타를 즉시 실행한다 - 진행 중이던 코루틴(복귀 자세 포함)을 끊고 바로 넘어간다.
    /// HandleComboWindowOpen(방금 윈도우가 열린 시점)과 HandleLightAttack/HandleHeavyAttack
    /// (윈도우가 이미 열려있는 상태에서 새로 입력이 들어온 시점) 양쪽에서 공유해서 쓴다.
    /// </summary>
    private void ConsumeBufferedAttack()
    {
        if (_attackRoutine != null)
        {
            StopCoroutine(_attackRoutine); // 복귀 자세는 재생 안 시키고 여기서 끊는다.
            _attackRoutine = null;
        }

        _isComboWindowOpen = false;

        bool nextAttackStarted = false;

        if (_isNextLightAttack)
        {
            _isNextLightAttack = false;
            nextAttackStarted = ExecuteLightAttack();
        }
        else if (_isNextHeavyAttack)
        {
            _isNextHeavyAttack = false;
            nextAttackStarted = ExecuteHeavyAttack();
        }

        if (!nextAttackStarted)
        {
            // 위에서 코루틴을 강제로 끊어 Co_AttackMotionRoutine의 뒷정리(SetRootMotion(false))가 실행되지 않았다.
            // 다음 타가 시작되지 못했다면 여기서 직접 꺼야 한다 - 루트모션이 켜진 채 남으면 FixedUpdate가
            // 입력 이동을 계속 무시해서 걷기조차 되지 않는다. 히트박스와 트레일도 같은 이유로 여기서 닫아야 한다
            // (스윙 도중 끊겼다면 히트박스가 열린 채 남아 계속 타격이 들어간다).
            CloseHitBox();
            _playerActor.SetRootMotion(false);
            _playerActor.CancelAttack();
        }
    }

    /// <summary>
    /// 진행 중이던 공격의 복귀 자세를 스킵하고 즉시 종료한다 (콤보로 이어가는 게 아니라 그냥 끊고 다른 행동으로 전환할 때).
    /// 이동 입력으로 복귀 자세를 스킵할 때(Update), 구르기로 공격을 캔슬할 때(Co_DodgeRoutine) 공통으로 쓴다.
    /// </summary>
    private void CancelAttackRecovery()
    {
        Util.Log("CancleAttackRecovery 모션 캔슬 ");
        if (_attackRoutine != null)
        {
            StopCoroutine(_attackRoutine);
            _attackRoutine = null;
        }
        else return;

        CloseHitBox();
        _playerActor.SetRootMotion(false);
        _isComboWindowOpen = false;

        if (_isDodging) return; // 구르기 중은 캔슬어택 실행 x
        _playerActor.CancelAttack(); // Animator를 Any State -> Locomotion으로 강제 전이 (Has Exit Time 안 기다림).
    }


    /// <summary>
    /// 무적이 끝난 뒤에도 아직 재생 중인 구르기 후반부(태일)를 스킵하고 즉시 종료한다.
    /// 새 행동(공격 등)이 그 자리를 대신할 때 IsGroundActionBlocked가 부른다.
    /// CancelAttackRecovery와 대칭이다 - 그쪽은 공격 중 구르기가 끼어들 때, 이쪽은 구르기 후반부에
    /// 다른 행동이 끼어들 때다. 무적 구간(IsInvincible)에는 IsGroundActionBlocked가 이 메서드를
    /// 호출하지 않으므로, 여기 도달했다는 것 자체가 이미 무적이 끝났다는 뜻이다.
    /// </summary>
    private void CancelDodgeRecovery()
    {
        if (_dodgeRoutine == null) return;

        StopCoroutine(_dodgeRoutine);
        _dodgeRoutine = null;
        _isDodging = false;

        // 코루틴을 끊었으므로 그 끝에서 하던 뒷정리를 여기서 대신한다. 호출 조건상 이미 무적이 끝난 뒤지만,
        // 끊긴 코루틴은 두 번 다시 돌지 않으므로 여기서 확실히 내려야 무적이 켜진 채로 남는 경로가 생기지 않는다.
        // 루트모션도 같은 이유로 반드시 꺼야 한다 - 켜진 채 남으면 다음 행동의 이동이 통째로 모션에 끌려간다
        // (CancelAttackRecovery가 SetRootMotion(false)를 부르는 것과 같은 이유).
        IsInvincible = false;
        _playerActor.SetRootMotion(false);

        // Animator를 Any State -> Locomotion으로 강제 전이 (Has Exit Time 안 기다림).
        // 이름은 CancelAttack이지만 특정 상태 전용이 아닌 범용 강제 전이 트리거라 구르기 태일을 끊는 데도 그대로 쓴다.
        _playerActor.CancelAttack();
    }

    #endregion

    private void HandleWeaponSkill()
    {
        if (IsGroundActionBlocked() || _isHardLanding) return; // 약공/강공과 동일한 게이팅.

        // 작성자 : 박해령
        if (_player == null || _player.EquippedWeapon == null) 
        {
            Util.LogWarning("[WeaponSkill] 장착 무기가 없습니다.");
            return;
        }

        if (_weaponSkillDatabase == null)
        {
            Util.LogWarning("[WeaponSkill] WeaponSkillDatabase가 연결되지 않았습니다.");
            return;
        }

        WeaponSkillData skill = _weaponSkillDatabase.GetSkill(_player.EquippedWeapon.id);

        Util.Log(
        $"[WeaponSkill] " +
    $"무기 ID: {_player.EquippedWeapon.id} / " +
    $"스킬: {(skill != null ? skill.skillName : "NULL")} / " +
    $"데미지: {(skill != null ? skill.damage : 0)} / " +
    $"경직 데미지: {(skill != null ? skill.poiseDamage : 0)} / " +
    $"FP: {(skill != null ? skill.fpCost : 0)}"
        );

        if (skill == null)
        {
            Util.LogWarning($"[WeaponSkill] 스킬을 찾지 못했습니다. Weapon ID = {_player.EquippedWeapon.id}");
            return; 
        } 

        if (!_combatVitals.TryConsumeFP(skill.fpCost)) return; // FP 부족 - 모션조차 안 나감 (HandleUseConsumable과 동일 패턴).

        _isSprinting = false;   // 전투 행동 시 질주 종료
        _playerActor.PlayWeaponSkill();
        // TODO(무기스킬 담당자): 실제 스킬 효과(투사체/버프/추가 히트박스 등)는 여기 또는
        // PlayWeaponSkill() 재생 이후의 애니메이션 이벤트 지점에 이어붙일 것.
    }
    private void HandlePlayerSkill()
    {
        if (IsGroundActionBlocked() || _isHardLanding) return;
        if (!_combatVitals.TryConsumeFP(_playerSkillFPCost)) return;

        _isSprinting = false;   // 전투 행동 시 질주 종료
        _playerActor.PlayPlayerSkill();
        // TODO(캐릭터 고유 스킬 담당자): 위와 동일.
    }


    private void HandleUseConsumable()
    {
        if (IsGroundActionBlocked()) return;
        if (!_combatVitals.TryConsumeFlaskCharge()) return; // 충전이 없으면 모션조차 나가지 않는다.

        RequestItemAction();
        _playerActor.PlayDrinkItem();
        _drinkRoutine = StartCoroutine(Co_DrinkHeal());
    }


    /// <summary>
    /// 마시는 애니메이션 재생 시간에 걸쳐 회복량을 나눠 적용한다.
    /// 시작하자마자 한 번에 채우거나 끝나고 나서 몰아 채우는 것보다, 재생되는 동안 서서히 차오르는 편이
    /// 자연스럽다는 판단 - Co_AttackMotionRoutine과 같은 방식으로 실제 클립 길이를 읽어 거기에 맞춘다.
    /// </summary>
    private IEnumerator Co_DrinkHeal()
    {
        // 마시기 시작 시점의 패시브 상태로 총 회복량을 한 번만 정한다 - 재생 도중 버프가 풀리거나 새로 붙어도
        // 이미 마시기 시작한 회복량이 프레임마다 흔들리면 안 되기 때문이다.
        // _passiveManager가 없는 프리팹(아직 미부착)이면 보정 없이 기본값을 그대로 쓴다.
        float totalHeal = _passiveManager != null ? _passiveManager.ModifyFlaskHeal(_flaskHealAmount) : _flaskHealAmount;
        Util.Log($"[플라스크] 총 회복량 {totalHeal}");

        yield return null; // 트리거 직후 한 프레임은 전환이 시작조차 안 된 상태.

        float transitionWaitTime = 0f;
        while (_playerActor.IsInTransition() && transitionWaitTime < MaxTransitionWaitTime)
        {
            transitionWaitTime += Time.deltaTime;
            yield return null;
        }

        float clipLength = _playerActor.GetCurrentStateLength();
        if (clipLength <= MinValidClipLength || clipLength > MaxValidClipLength) clipLength = FallbackClipLength; // 안전장치: 비정상 값이면 폴백.

        float healedSoFar = 0f;
        float elapsed = 0f;

        while (elapsed < clipLength)
        {
            elapsed += Time.deltaTime;

            // 절대 목표치와의 차이만 매 프레임 더한다 - 매 프레임 고정량을 더하면 프레임레이트에 따라
            // 총 회복량이 달라지므로, 항상 "경과 비율 * 전체 회복량"이라는 절대 기준으로 계산한다.
            float targetHealed = Mathf.Min(totalHeal, totalHeal * (elapsed / clipLength));
            float delta = targetHealed - healedSoFar;
            if (delta > 0f)
            {
                _combatVitals.Heal(delta);
                healedSoFar += delta;
            }

            yield return null;
        }

        // 부동소수 오차로 못 채운 잔량을 마지막에 한 번에 채워, 정확히 totalHeal만큼 회복되도록 맞춘다.
        float remainder = totalHeal - healedSoFar;
        if (remainder > 0f) _combatVitals.Heal(remainder);

        _drinkRoutine = null;
    }


    private void HandleInteract()
    {
        /* TODO: 상호작용/조사 */
        if (IsIncapacitated) return; // IsGroundActionBlocked가 막지 않는 경로다 - 행동 불능 중 화톳불 사용을 여기서 따로 차단한다.

        Util.Log("상호작용");
        if (_onHopeTriggerEnter)
        {
            if (_hopeDetector != null && _hopeDetector.IsNearByEnemy())
            {
                Util.Log("근처에 적이 감지되어 화톳불을 사용할 수 없습니다.");
                return;
            }

            Util.Log("호프 트리거 실행");
            OnHopeInteractAction?.Invoke();
        }
    }


    private void HandleLockOn()
    {
        // 실제 토글/타깃 탐색은 LockOnSystem이 같은 이벤트(OnLockOn)를 직접 구독해 처리한다.
        // 여기서는 로깅만 - 락온 성립 시점에 컨트롤러가 해야 할 일이 생기면(예: 어그로 통지) 이 자리에 추가.
        Util.Log("락온");
    }


    /// <summary>
    /// 장비 슬롯의 무기를 순환하며 다음 무기로 교체한다.
    /// 실제 장착(공격력·포이즈 주입, 애니메이터 오버라이드 교체)은 Player.EquipWeapon이 전부 처리한다.
    /// </summary>
    private void HandleSwitchWeapon()
    {
        // 공격·구르기 등으로 지상 행동이 잠긴 동안에는 교체하지 않는다.
        // 교체가 애니메이터 오버라이드를 갈아끼우므로 모션 도중에 바꾸면 재생 중인 클립이 끊긴다.
        // 하드랜딩도 같은 이유로 막는다 - HandleWeaponSkill과 동일한 게이팅이다.
        if (IsGroundActionBlocked() || _isHardLanding) return;

        if (_player == null) return;

        // Modifier: [PlayerEquipmentInfo.Instance -> _player.playerEquipmentInfo / 싱글턴이 사라지고 장비를 Player가 소유하게 됨 /
        //            이 컨트롤러가 조종하는 플레이어의 장비를 본다. Player.Awake에서 만들어지므로 여기서는 항상 준비돼 있다]
        PlayerEquipmentSlotData[] equipmentSlots = _player.playerEquipmentInfo.GetEquipmentItems();

        int nextSlotIndex = GetNextEquippedWeaponSlot(equipmentSlots);
        if (nextSlotIndex < 0) return; // 낀 무기가 없거나 바꿀 대상이 없으면 조용히 무시한다.

        int nextWeaponId = GetEquippedItemId(equipmentSlots, nextSlotIndex);

        // 실패하면 이전 장착이 그대로 유지된다 - 이때 슬롯 기억까지 옮기면 실제 장착과 어긋난다.
        if (!_player.EquipWeapon(nextWeaponId))
        {
            Util.LogWarning($"[무기 교체] 무기 id {nextWeaponId} 장착에 실패해 이전 무기를 유지합니다.");
            return;
        }

        _currentWeaponSlotIndex = nextSlotIndex;

        WeaponData equippedWeapon = _player.EquippedWeapon;
        Util.Log($"[무기 교체] 슬롯 {nextSlotIndex} -> 무기 id {nextWeaponId} " +
                 $"({(equippedWeapon != null ? equippedWeapon.displayName : "알 수 없음")})");

        OnEquippedWeaponChanged?.Invoke(nextSlotIndex, equippedWeapon);
    }


    /// <summary>
    /// 현재 무기 슬롯 다음 자리부터 순환하며 무기가 들어 있는 슬롯을 찾는다. 빈 슬롯은 건너뛴다.
    /// </summary>
    /// <param name="equipmentSlots">장비 슬롯 전체 목록.</param>
    /// <returns>교체할 장비 슬롯 번호. 낀 무기가 없거나 지금 낀 무기 하나뿐이면 -1.</returns>
    private int GetNextEquippedWeaponSlot(PlayerEquipmentSlotData[] equipmentSlots)
    {
        int weaponSlotCount = LastWeaponSlotIndex - FirstWeaponSlotIndex + 1;

        // 아직 교체한 적이 없으면 첫 무기 슬롯부터 보도록 시작 위치를 한 칸 앞에 둔다.
        int startOffset = IsWeaponSlot(_currentWeaponSlotIndex)
            ? _currentWeaponSlotIndex - FirstWeaponSlotIndex
            : -1;

        for (int step = 1; step <= weaponSlotCount; ++step)
        {
            int candidateSlotIndex = FirstWeaponSlotIndex + (startOffset + step) % weaponSlotCount;

            if (candidateSlotIndex == _currentWeaponSlotIndex) continue; // 한 자루뿐이면 제자리 교체가 된다.
            if (GetEquippedItemId(equipmentSlots, candidateSlotIndex) == EmptySlotItemId) continue;

            return candidateSlotIndex;
        }

        return -1;
    }


    /// <summary>지정한 장비 슬롯에 들어 있는 아이템 id를 돌려준다. 비어 있거나 없는 슬롯이면 빈 슬롯 값.</summary>
    /// <param name="equipmentSlots">장비 슬롯 전체 목록.</param>
    /// <param name="slotIndex">찾을 장비 슬롯 번호.</param>
    /// <returns>슬롯에 장착된 아이템 id. 비어 있으면 EmptySlotItemId.</returns>
    private static int GetEquippedItemId(PlayerEquipmentSlotData[] equipmentSlots, int slotIndex)
    {
        if (equipmentSlots == null) return EmptySlotItemId;

        foreach (PlayerEquipmentSlotData slot in equipmentSlots)
        {
            if (slot != null && slot.slotIndex == slotIndex) return slot.equippedItemId;
        }

        return EmptySlotItemId;
    }


    /// <summary>해당 번호가 무기 슬롯 범위(0~2)에 드는지 판단한다.</summary>
    /// <param name="slotIndex">확인할 장비 슬롯 번호.</param>
    /// <returns>무기 슬롯이면 true.</returns>
    private static bool IsWeaponSlot(int slotIndex)
    {
        return slotIndex >= FirstWeaponSlotIndex && slotIndex <= LastWeaponSlotIndex;
    }


    private void HandleUseItem()
    {
        /* TODO: 사용할 소모품을 선택하는 경로가 아직 없다 - 지금은 사용 모션 재생까지만.
                 선택이 붙으면 아이템 타입에 따라 여기서 TryThrowItem으로 분기한다. (형진)

                 [해소됨] 위 작업을 막고 있던 "InventoryInfo/PlayerEquipmentInfo가 싱글톤이라 네트워크에서 문제가 된다"는
                 제약은 없어졌다. 둘 다 Player가 소유하는 순수 class가 되어 플레이어마다 따로 존재한다
                 (_player.inventoryInfo / _player.playerEquipmentInfo). 소모품 슬롯 전환을 이어서 붙일 수 있다. */
        if (IsGroundActionBlocked()) return;

        RequestItemAction();
        _playerActor.PlayUseItem();
    }


    /// <summary>
    /// 투척 아이템을 사용한다. 전용 입력 액션은 두지 않기로 확정됐다 -
    /// HandleUseItem이 아이템 타입을 보고 이 메서드로 분기하는 형태를 쓴다.
    /// TODO: 위 분기 연결 - ItemData.effect에 투척류 값이 없어(buff/heal/cure만 존재) 아직 분기 기준을
    ///       만들 수 없다. 데이터에 투척 타입이 생기고 소모품 선택이 붙으면 그때 연결한다. (형진)
    /// </summary>
    /// <returns>실행됐으면 true. 행동 불능 등으로 막혔으면 false.</returns>
    public bool TryThrowItem()
    {
        if (IsGroundActionBlocked()) return false;

        RequestItemAction();
        _playerActor.PlayThrowItem();
        return true;
    }


    /// <summary>
    /// 아이템 행동 트리거를 넣기 직전에 호출해 잠금을 먼저 건다. 처형(_isExecutionRequested)과 동일한 이유 -
    /// 트리거 이후 어느 줄에서 예외가 나더라도 "모션은 재생됐는데 이동은 안 잠긴" 상태가 되지 않게 하기 위함.
    /// </summary>
    private void RequestItemAction()
    {
        _isItemActionRequested = true;
        _itemActionRequestTime = Time.time;
    }
    private void HandleNextItem()
    {
        /* TODO: 다음 아이템으로 전환 */
        //Util.Log("다음 아이템");
    }
    private void HandlePreviousItem()
    {
        /* TODO: 이전 아이템으로 전환 */
        //Util.Log("이전 아이템");
    }


    private void HandleDamaged(float amount, Transform attacker)
    {
        // 구르기 무적 중에 들어온 데미지는 시각적으로 무시한다.
        // (실제로는 WeaponHitbox/CombatManager 단계에서 무적 체크를 먼저 거르는 것이 더 정확하지만,
        //  지금 단계는 "맞음 -> 히트 애니메이션" 검증이 목적이라 우선 여기서만 막아둔다.)
        if (IsInvincible) return;

        _lastDamagedTime = Time.time; // 직후 구르기/패리 입력이 히트 모션을 취소할 수 있는 유예의 기준.

        Util.Log($"피격 {amount}");
        _playerActor.PlayHit(amount);
        TryShakeCameraOnBigDamage(amount);

        // 공격 도중 맞았으면 판정을 즉시 닫는다. 모션은 그대로 두되, 맞으면서도 칼이 그대로 나가
        // 서로 주고받는 그림이 되는 것을 막는다 (적 쪽 HandleDamaged와 동일한 처리).
        InterruptHitBoxWindow();
    }


    /// <summary>
    /// 큰 피해를 입었을 때만 카메라를 흔든다. 모든 피격에 흔들면 잔챙이 공격에도 화면이 계속 튀어
    /// 연출이 아니라 노이즈가 되므로, 최대 체력 대비 비율로 기준선을 두고 그 위에서만 발동시킨다.
    /// 세기는 기준선~최대치 사이에서 피해량에 비례해 올라간다.
    /// </summary>
    /// <param name="amount">이번에 받은 피해량.</param>
    private void TryShakeCameraOnBigDamage(float amount)
    {
        if (_cameraRig == null) return;

        float maxHP = _combatVitals.MaxHP;
        if (maxHP <= 0f) return; // 스탯 미주입 등으로 기준을 세울 수 없는 상태.

        float damageRatio = amount / maxHP;
        if (damageRatio < _cameraShakeDamageRatio) return;

        float strength = Mathf.Lerp(MinCameraShakeStrength, 1f,
            Mathf.InverseLerp(_cameraShakeDamageRatio, _cameraShakeFullDamageRatio, damageRatio));

        _cameraRig.PlayShake(strength);
    }

    /// <summary>포이즈가 깨졌을 때: 스태거 상태로 전이한다 (적의 EnterState(Stagger)와 동일한 역할, 플레이어는 상태 enum 대신 플래그+코루틴으로 처리).</summary>
    private void HandleStaggered()
    {
        if (_isStaggered) return; // 이미 스태거 중이면 재진입하지 않는다.

        if (_staggerRoutine != null) StopCoroutine(_staggerRoutine);
        _staggerRoutine = StartCoroutine(Co_StaggerRoutine());
    }

    /// <summary>
    /// 스태거 진입 -> 크리티컬 유효 구간 오픈 -> 회복 시간 대기 -> 포이즈 회복 + 스태거 해제 -> 크리티컬 구간 닫기.
    /// 진행 중이던 공격은 즉시 취소한다 (EnemyController.EnterState(Stagger)의 CancelAttack()과 동일한 이유).
    /// </summary>
    private IEnumerator Co_StaggerRoutine()
    {
        if (_attackRoutine != null)
        {
            StopCoroutine(_attackRoutine);
            _attackRoutine = null;
            _playerActor.SetRootMotion(false);

            // 코루틴을 직접 끊었으므로 히트박스·트레일 정리도 여기서 해야 한다.
            // 스태거는 모션이 즉시 날아가는 상황이라 트레일은 페이드 없이 바로 끈다.
            _weaponHitbox.Deactivate();
            if (_weaponTrail != null) _weaponTrail.StopImmediate();
        }
        // 진행 중이던 패리도 같이 끊는다 - 안 끊으면 스태거로 모션이 이미 날아간 뒤에도 유효 구간이 남아
        // 아무 자세도 아닌 상태에서 패리가 성립한다.
        if (_parryRoutine != null)
        {
            StopCoroutine(_parryRoutine);
            _parryRoutine = null;
            SetParrying(false);
        }

        // 강제 중단된 공격에 대한 선입력 버퍼도 같이 비운다 - 안 비우면 스태거 회복 후 전혀 다른 시점에
        // 우연히 다른 공격 코루틴이 끝날 때 이 낡은 플래그를 보고 엉뚱하게 이어붙을 수 있다.
        _isNextLightAttack = false;
        _isNextHeavyAttack = false;
        _isComboWindowOpen = false;

        _isStaggered = true;
        _combatVitals.SetCriticalWindowOpen(true); // 스태거 중에만 크리티컬(앞/뒤 처형)이 유효하다.
        _playerActor.SetStaggered(true);

        yield return new WaitForSeconds(_staggerRecoveryTime);

        _combatVitals.RecoverPoise();
        _playerActor.SetStaggered(false);
        _combatVitals.SetCriticalWindowOpen(false); // 회복 완료 -> 다시 크리티컬 무효.
        _isStaggered = false;
        _staggerRoutine = null;
    }

    /// <summary>
    /// 유효한 크리티컬(스태거 중)이 실제로 발동했을 때 처형 리액션을 재생한다.
    /// 유효성 검증(스태거 중인지 등)은 호출자(적의 그랩 공격 등)가 미리 끝낸 뒤 CombatVitals.TriggerCritical을
    /// 부른 것이므로 여기서는 재생만 한다. 플레이어는 뒤에서 크리티컬을 당하는 연출(뒤잡)을 두지 않기로 했으므로,
    /// 공격자 위치와 무관하게 항상 하나의 리액션만 쓴다.
    /// </summary>
    private void HandleCritical(Transform attacker)
    {
        _playerActor.PlayFrontCritical();
    }


    /// <summary>
    /// 데미지로 인해 HP가 0 이하가 되어 죽었을 때 호출된다. HandleCritical과 달리,
    /// 여기서 죽음 여부를 판단하지는 않는다 - CombatVitals가 이미 HP를 갱신하고 죽음을 판정한 뒤 호출한다.
    /// </summary>
    private void HandleDied(float damage)
    {
        IsDowned = true; // 사망이 아니라 다운으로 시작한다 - 아직 아군이 일으켜 세울 수 있는 구간이다.
        BeginDownedGauge();
        ResolveSimultaneousDown();
        ResolveSoloDown();

        ResetActionState();
        _playerActor.PlayDead(damage);

        // 반드시 ResetActionState 뒤에 시작한다 - 그 안의 StopAllCoroutines가 방금 만든 대기를 즉시 죽인다.
        _respawnRoutine = StartCoroutine(Co_DownedThenDead());
    }

    #endregion


    #region 사망 / 부활

    /// <summary>
    /// 부활 지점을 갱신한다. 화톳불에 닿을 때마다 호출되며, 휴식 UI가 생기면 호출 지점만 이쪽으로 옮기면 된다.
    /// 화톳불 자체의 좌표가 아니라 접촉 당시 플레이어의 위치를 넘겨야 한다 -
    /// 화톳불 콜라이더 반경 안에서 부활하면 KCC가 캐릭터를 어느 방향으로든 밀어내기 때문이다.
    /// </summary>
    /// <param name="position">부활시킬 위치.</param>
    /// <param name="rotation">부활 시점의 시선 방향.</param>
    public void SetRespawnPoint(Vector3 position, Quaternion rotation)
    {
        _respawnPosition = position;
        _respawnRotation = rotation;
    }


    /// <summary>
    /// 다운 -> 사망 -> 리스폰으로 이어지는 흐름을 시간순으로 진행한다.
    /// _reviveDelay 동안은 다운이라 아군 부활을 받을 수 있고(ReviveByAlly), 그 시간이 지나면 사망으로 확정된다.
    /// 사망 화면 뒤에 곧바로 되살리지 않고 입력을 한 번 받는 이유는, 죽은 원인을 확인할 틈도 없이
    /// 화면이 되돌아가면 무슨 일이 일어났는지 읽을 수 없기 때문이다.
    /// </summary>
    private IEnumerator Co_DownedThenDead()
    {
        // 이미 시간이 0이면(동시 다운 또는 일으켜 줄 아군이 아예 없는 솔로 상황) 다운 연출을 건너뛴다 -
        // 한 프레임 켰다 끄면 화면이 번쩍인다. 아래 while도 통째로 건너뛰므로 다운 게이지가 뜰 틈 자체가 없다.
        // 이 경우의 비네트는 사망 연출 쪽(Co_PlayDeathPresentation)이 대신 깔아준다.
        float downedDuration = DownedRemainingTime;

        if (downedDuration > 0f && UIManager.Instance != null && IsNetworkLocal)
        {
            // 비네트가 조여오는 속도를 다운 시간에 맞춘다 - 남은 시간이 그대로 화면에 보이는 셈이다.
            UIManager.Instance.ShowDownedEffect(downedDuration);
        }

        // WaitForSeconds가 아니라 직접 세는 이유: 남은 시간을 매 프레임 공개해야 게이지 UI의 바깥 링이 그걸 그린다.
        // 경과 시간을 따로 세는 이유: 남은 시간은 뒤이어 쓰러진 아군의 ResolveSimultaneousDown이 밖에서
        // 0으로 잘라버릴 수 있어, 그 값만으로는 "끝까지 셌다"와 "중간에 잘렸다"를 구분할 수 없다.
        float downedElapsed = 0f;
        while (DownedRemainingTime > 0f)
        {
            DownedRemainingTime -= Time.deltaTime;
            downedElapsed += Time.deltaTime;
            yield return null;
        }

        DownedRemainingTime = 0f;

        // 비네트가 실제로 끝까지 조여들었는지. 다운을 아예 건너뛴 경우(솔로)와 중간에 잘린 경우(아군이 뒤이어 사망)
        // 모두 아직 시야가 열려 있으므로, 사망 연출 쪽에서 다시 깔아줘야 한다.
        bool isVignetteClosed = downedDuration > 0f && downedElapsed >= downedDuration;

        // 아무도 일으켜 세우지 않았다 - 여기서부터는 아군 부활이 막히고 화톳불 리스폰만 남는다.
        IsDowned = false;
        IsDead = true;

        // 사망이 확정되면 시점도 고정한다. 다운 중에는 아군을 찾아 둘러볼 수 있어야 하므로 여기서야 잠근다.
        if (_cameraRig != null) _cameraRig.SetLookEnabled(false);

        // 원격 인스턴스는 여기까지, 부활은 로컬 플레이어만 처리한다. 원격 인스턴스는 사망 화면이 뜨지 않고, 리스폰 시점에 위치만 갱신된다.
        if (!IsNetworkLocal)
        {
            _respawnRoutine = null;
            yield break;
        }

        yield return Co_PlayDeathPresentation(isVignetteClosed);

        yield return new WaitUntil(IsRespawnInputPressed);

        if (UIManager.Instance != null && IsNetworkLocal)
        {
            UIManager.Instance.HideYouDiedLayer();
            UIManager.Instance.HideDownedEffect(); // 사망 구간 내내 유지했던 비네트를 리스폰 시점에 함께 걷는다.
        }

        _respawnRoutine = null;
        RequestRespawn(); // Respawn 내부의 StopAllCoroutines가 이 코루틴도 끊으므로 반드시 마지막 문장이어야 한다.
    }


    /// <summary>
    /// 사망이 확정된 시점의 화면 연출을 재생하고, 그것이 끝날 때까지 기다린다.
    /// 로컬 플레이어에서만 호출된다 (호출부가 원격을 이미 걸러낸다).
    ///
    /// 연출이 끝나기를 기다리는 이유: 예전에는 연출 시작과 동시에 리스폰 입력 대기로 넘어가서,
    /// 아무 키나 누르고 있으면 "죽었다"는 것을 읽을 틈도 없이 화면이 넘어갔다.
    ///
    /// UIManager가 없는 씬(HUD를 넣지 않은 테스트 씬)에서는 연출만 건너뛰고 그대로 진행한다 -
    /// 화면이 안 뜰 뿐, 리스폰 자체가 막히지는 않아야 한다.
    /// </summary>
    /// <param name="isVignetteClosed">다운 비네트가 이미 끝까지 조여든 상태인지. 아니면 여기서 사망 연출에 맞춰 다시 깔아준다.</param>
    private IEnumerator Co_PlayDeathPresentation(bool isVignetteClosed)
    {
        if (UIManager.Instance == null)
        {
            Util.Log("[사망] UIManager가 없어 사망 화면을 건너뛴다. 아무 키나 누르면 리스폰한다.");
            yield break;
        }

        float deathDuration = UIManager.Instance.DeathAnimationDuration;

        // 비네트가 아직 열려 있는 경우는 둘이다 - 다운을 통째로 건너뛴 솔로 사망, 그리고 아군이 뒤이어
        // 쓰러져 다운 시간이 중간에 잘린 경우. 어느 쪽이든 사망 연출과 같은 시간에 걸쳐 조여들게 해 호흡을 맞춘다.
        // 이미 끝까지 조여들었다면 다시 부르지 않는다 - 다시 부르면 시야가 도로 열렸다 닫힌다.
        if (!isVignetteClosed) UIManager.Instance.ShowDownedEffect(deathDuration);

        UIManager.Instance.ShowYouDiedAnimation();

        yield return new WaitForSeconds(deathDuration);
    }


    /// <summary>리스폰을 개시한다. 세션 중이면 서버를 거쳐 전원이 같은 지점에서 되살아나게 하고, 단독 씬이면 즉시 수행한다.</summary>
    private void RequestRespawn()
    {
        if(_networkSync != null && PlayerNetworkAuthority.IsNetworkSessionActive)
        {
            _networkSync.RequestRespawn(_respawnPosition, _respawnRotation);
        }
        else
        {
            Respawn();
        }
    }

    /// <summary>서버가 확정한 리스폰 지점으로 되살아난다. PlayerNetworkSync의 RpcRespawn이 전 인스턴스에서 부른다.</summary>
    public void ApplyNetworkRespawn(Vector3 position, Quaternion rotation)
    {
        _respawnPosition = position;
        _respawnRotation = rotation;
        Respawn();
    }

    /// <summary>
    /// 아군이 일으켜 세운다. 다운 구간에서만 성립하며, 시간이 지나 사망으로 넘어간 뒤에는 거부한다.
    /// 화톳불 리스폰과 달리 자리를 옮기지 않고 쓰러진 그 자리에서 일어나고, 체력도 일부만 돌아온다 -
    /// 그 차이가 아군 부활의 값어치이자 다운 시간 안에 도달해야 할 이유다.
    /// TODO: 2인 플레이가 붙기 전까지는 호출부가 없다 (아군 상호작용에서 호출할 것)
    /// </summary>
    /// <summary>
    /// 이번 다운의 부활 게이지와 남은 시간을 세팅한다. 쓰러질 때마다 호출된다.
    /// 최대치는 고정이고 시작값만 다운 횟수에 따라 올라가, 반복해서 쓰러지는 아군을 일으키는 값이 점점 비싸진다.
    /// </summary>
    private void BeginDownedGauge()
    {
        _downCount++;

        ReviveGaugeMax = _reviveGaugeMax;
        ReviveGauge = GetReviveGaugeStart(_downCount);

        DownedTotalTime = _reviveDelay;
        DownedRemainingTime = _reviveDelay;
    }


    /// <summary>
    /// 이미 다른 플레이어도 쓰러져 있다면, 쓰러진 전원의 남은 시간을 즉시 소진시켜 사망으로 넘긴다.
    /// 서로를 일으켜 줄 사람이 아무도 없는 상황이라 다운 시간을 끝까지 기다리는 것이 의미가 없기 때문이다.
    ///
    /// 상태를 직접 사망으로 바꾸지 않고 남은 시간만 0으로 만드는 이유:
    /// 사망 전환에 딸린 처리(카메라 잠금·연출·입력 대기)가 전부 Co_DownedThenDead 안에 있어서,
    /// 그 흐름을 그대로 태워야 경로가 하나로 유지된다. 다음 프레임에 루프가 스스로 빠져나온다.
    /// </summary>
    private void ResolveSimultaneousDown()
    {
        bool hasOtherDownedPlayer = false;

        for (int i = 0; i < _activePlayers.Count; i++)
        {
            PlayerController other = _activePlayers[i];
            if (other == null || other == this) continue;
            if (!other.IsDowned) continue;

            other.DownedRemainingTime = 0f;
            hasOtherDownedPlayer = true;
        }

        if (hasOtherDownedPlayer) DownedRemainingTime = 0f;
    }


    /// <summary>
    /// 나를 일으켜 줄 수 있는 아군이 아무도 없으면 다운 시간을 즉시 소진시켜 사망으로 넘긴다.
    /// 솔로 플레이(단독 씬)나 서버에 혼자 접속해 있는 경우가 여기에 해당한다 - 기다려도 아무도 오지 않으므로
    /// 다운 구간을 두는 것 자체가 의미가 없고, 게이지만 잠깐 떴다 사라져 오히려 혼란스럽다.
    ///
    /// 남은 시간만 0으로 만드는 이유는 ResolveSimultaneousDown과 같다 - 사망 전환에 딸린 처리가 전부
    /// Co_DownedThenDead 안에 있어 그 흐름을 그대로 태워야 경로가 하나로 유지된다.
    /// 그 코루틴은 남은 시간이 0이면 다운 연출도 건너뛰므로, 게이지가 한 프레임 번쩍이는 일도 없다.
    ///
    /// ResolveSimultaneousDown과 겹치는 경우(둘 다 쓰러짐)에는 양쪽이 같은 값을 넣으므로 문제되지 않는다.
    /// </summary>
    private void ResolveSoloDown()
    {
        if (HasReviverCandidate()) return;

        DownedRemainingTime = 0f;
    }


    /// <summary>
    /// 나를 일으켜 줄 수 있는 다른 플레이어가 하나라도 있는지.
    /// 쓰러졌거나 이미 죽은 아군은 세지 않는다 - 그쪽도 누가 일으켜 주기를 기다리는 처지라 나를 구하러 올 수 없다.
    /// </summary>
    /// <returns>일으켜 줄 수 있는 아군이 하나라도 있으면 true.</returns>
    private bool HasReviverCandidate()
    {
        for (int i = 0; i < _activePlayers.Count; i++)
        {
            PlayerController other = _activePlayers[i];
            if (other == null || other == this) continue;
            if (other.IsIncapacitated) continue;

            return true;
        }

        return false;
    }


    /// <summary>
    /// 다운 횟수에 해당하는 부활 게이지 시작값. 배열 길이를 넘어서면 마지막 단계로 고정된다.
    /// 배열이 비어 있으면(설정 누락) 최대치를 그대로 준다 - 0을 주면 첫 타격 한 번에 일어나 버려,
    /// 설정을 빠뜨린 쪽이 오히려 유리해지기 때문이다.
    /// 최대치를 넘는 값이 들어와도 최대치에서 자른다. 그 위는 게이지 UI가 표현할 수 없는 구간이다.
    /// </summary>
    private float GetReviveGaugeStart(int downCount)
    {
        if (_reviveGaugeByDownCount == null || _reviveGaugeByDownCount.Length == 0) return _reviveGaugeMax;

        int index = Mathf.Clamp(downCount - 1, 0, _reviveGaugeByDownCount.Length - 1);
        return Mathf.Min(_reviveGaugeByDownCount[index], _reviveGaugeMax);
    }


    /// <summary>
    /// 아군의 타격으로 부활 게이지를 깎는다. 게이지가 0이 되는 순간 그 자리에서 일으켜 세운다.
    /// 데미지가 아니라 게이지로 받는 이유: 쓰러진 아군은 이미 HP가 0이라 데미지 경로가 통째로 막혀 있다.
    /// </summary>
    /// <param name="amount">깎을 양. 보통 때린 무기의 공격력을 그대로 넘긴다.</param>
    /// <returns>이번 타격으로 부활까지 성립했으면 true.</returns>
    public bool ApplyReviveDamage(float amount)
    {
        if (!IsDowned || amount <= 0f) return false;

        ReviveGauge = Mathf.Max(0f, ReviveGauge - amount);
        if (ReviveGauge > 0f) return false;

        return ReviveByAlly();
    }

    /// <summary>
    /// 서버가 확정한 부활 게이지를 적용한다. PlayerNetworkSync의 RpcApplyReviveGauge가 전 인스턴스에서 부른다.
    /// </summary>
    /// <param name="value"></param>
    public void ApplyNetworkReviveGauge(float value)
    {
        ReviveGauge = value;
    }


    /// <returns>부활이 성립했으면 true. 다운 상태가 아니면(이미 사망) false.</returns>
    public bool ReviveByAlly()
    {
        if (!IsDowned) return false;

        // 비네트와 사망 화면을 함께 걷는다. 사망 화면(YouDied)은 원래 다운이 끝난 뒤에야 뜨므로 이 시점에
        // 떠 있을 일이 없어 보이지만, 네트워크에서는 각 클라이언트가 다운 타이머를 따로 세기 때문에
        // 서버는 아직 다운으로 보고 부활을 승인했는데 이쪽 화면만 먼저 사망으로 넘어가 있을 수 있다.
        // 그 경우 사망 화면이 걷히지 않은 채로 되살아나므로, 여기서 함께 내려준다.
        if (UIManager.Instance != null && IsNetworkLocal)
        {
            UIManager.Instance.HideDownedEffect();
            UIManager.Instance.HideYouDiedLayer();
        }

        IsDowned = false;
        ResetActionState(); // 내부의 StopAllCoroutines가 진행 중인 Co_DownedThenDead도 함께 끊는다.

        _combatVitals.ReviveWithHealthRatio(_reviveHealthRatio);
        _playerActor.PlayRevive();

        // 반드시 ResetActionState 뒤에 시작한다 - 그 안의 StopAllCoroutines가 방금 만든 잠금을 즉시 죽인다.
        StartCoroutine(Co_ReviveLock());

        return true;
    }


    /// <summary>
    /// 부활 모션이 재생되는 동안 행동 입력을 잠근다.
    ///
    /// 트리거를 넣은 직후에는 애니메이터가 아직 이전 스테이트를 가리키므로, 먼저 부활 스테이트로
    /// 들어오기를 기다린 뒤 그 스테이트를 빠져나갈 때까지 잠금을 유지한다.
    /// 두 단계 모두 상한을 둔 이유는, Animator에 Tag가 설정되지 않았거나 전이가 꼬였을 때
    /// 플레이어가 영영 조작 불능이 되는 쪽이 훨씬 나쁘기 때문이다.
    /// </summary>
    private IEnumerator Co_ReviveLock()
    {
        IsReviving = true;

        float waited = 0f;
        while (!_playerActor.IsInReviveState && waited < MaxTransitionWaitTime)
        {
            waited += Time.deltaTime;
            yield return null;
        }

        // 끝내 들어오지 못했으면 잠금을 유지할 근거가 없다 (부활 스테이트 Tag 미설정 등).
        if (!_playerActor.IsInReviveState)
        {
            IsReviving = false;
            yield break;
        }

        waited = 0f;
        while (_playerActor.IsInReviveState && waited < ReviveLockMaxDuration)
        {
            waited += Time.deltaTime;
            yield return null;
        }

        IsReviving = false;
    }


    /// <summary>
    /// 리스폰을 진행시키는 입력이 이번 프레임에 들어왔는지 (아무 키/버튼).
    /// PlayerInputHandler를 거치지 않는 이유는 사망 중에는 게임플레이 입력 맵이 의미를 잃기 때문이다 -
    /// 여기서 필요한 것은 "행동"이 아니라 "사용자가 화면을 봤다는 신호" 하나뿐이다.
    /// 연결되지 않은 장치는 건너뛴다 (패드 없이 키보드만 쓰는 환경이 기본).
    /// </summary>
    private bool IsRespawnInputPressed()
    {
        if (Keyboard.current != null && Keyboard.current.anyKey.wasPressedThisFrame) return true;
        if (Mouse.current != null && Mouse.current.leftButton.wasPressedThisFrame) return true;
        if (Gamepad.current != null && Gamepad.current.buttonSouth.wasPressedThisFrame) return true;

        return false;
    }


    /// <summary>
    /// 마지막으로 기록된 부활 지점에서 되살아난다.
    /// 위치를 먼저 옮기고 상태를 되돌리는 순서다 - 반대로 하면 이동 전 좌표로 접지 판정이 한 번 돌아
    /// 엉뚱한 자리에서 착지 모션이 나온다.
    /// </summary>
    private void Respawn()
    {
        transform.position = _respawnPosition;
        transform.rotation = _respawnRotation;

        ResetActionState();

        IsDead = false;
        IsDowned = false; // 다운을 건너뛰고 사망으로 온 경로는 없지만, 상태 두 개를 한 곳에서 함께 정리해 어긋남을 막는다.
        _downCount = 0;   // 화톳불까지 되돌아온 것은 판을 새로 시작하는 것과 같다 - 누적된 부활 난이도도 함께 푼다.
        if (_cameraRig != null) _cameraRig.SetLookEnabled(true);

        _combatVitals.ResetForRespawn();
        _playerActor.PlayRevive();

        // 아군 부활(ReviveByAlly)과 같은 이유로 여기서도 일어나는 동작이 끝날 때까지 입력을 잠근다.
        StartCoroutine(Co_ReviveLock());
    }


    /// <summary>
    /// 진행 중이던 모든 행동을 취소하고 잠금·누적값을 기본 상태로 되돌린다.
    /// 사망과 리스폰 양쪽에서 같은 초기화를 쓰므로 한 곳에 모아둔다.
    /// IsDowned/IsDead는 여기서 다루지 않는다 - 상태마다 넣을 값이 반대라 호출부의 몫이다.
    /// </summary>
    private void ResetActionState()
    {
        StopAllCoroutines();
        _isDodging = false;
        _isStaggered = false;
        _isGuardKnockback = false;
        _isPerformingExecution = false;
        _isExecutionRequested = false;
        _isUsingItem = false;
        _isItemActionRequested = false;
        _isLanding = false;
        _isHardLanding = false;
        _isJumpCharging = false;
        IsReviving = false; // StopAllCoroutines가 Co_ReviveLock을 끊으므로, 잠금 플래그도 여기서 함께 되돌린다.
        IsInvincible = false;
        _dodgeInvincibleEnded = false;
        _attackRoutine = null;
        _dodgeRoutine = null; // StopAllCoroutines가 Co_DodgeRoutine도 끊으므로 핸들을 함께 비운다.
        _parryRoutine = null;
        _staggerRoutine = null;
        _drinkRoutine = null; // StopAllCoroutines가 Co_DrinkHeal도 끊으므로 핸들만 비운다 - 남은 회복분은 적용되지 않는다.
        _respawnRoutine = null; // StopAllCoroutines가 이미 끊었으므로 핸들도 함께 비운다.

        _isNextHeavyAttack = false;
        _isNextLightAttack = false;
        _isComboWindowOpen = false;
        _isCurrentAttackHeavy = false;
        _isHitBoxWindowInterrupted = false;

        _moveInput = Vector2.zero;
        _dodgeStrafeMove = Vector2.zero;
        _isRunning = false;
        _isSprinting = false;
        _isGuarding = false;

        _verticalVelocity = Vector3.zero;
        _groundHorizontalVelocity = Vector3.zero;
        _airHorizontalVelocity = Vector3.zero;
        _maxFallSpeed = 0;
        _wasGrounded = true;
        _jumpBufferTimer = 0f;
        _coyoteTimer = 0f;
        _jumpChargeTimer = 0f;
        _hardLandingStartTime = 0f;

        _lastDamagedTime = float.NegativeInfinity;
        _executionRequestTime = 0f;
        _itemActionRequestTime = 0f;

        _weaponHitbox.Deactivate();
        if (_weaponTrail != null) _weaponTrail.StopImmediate(); // 트레일은 조립에 따라 없을 수 있다 (다른 호출부와 동일하게 방어).
        _playerActor.SetRootMotion(false); // 공격 중 죽으면 루트모션이 켜진 채 남아, 부활 후 이동이 모션에 끌려간다.
    }

    #endregion


    #region 처형 (Execution)

    /// <summary>
    /// 근처(사거리 안)에 처형 가능한 대상이 있으면 처형을 실행하고 true를 반환한다 (실행 안 하면 false, 호출자가 평소 공격으로 대체한다).
    /// HandleLightAttack이 약공 입력을 받을 때마다 먼저 이걸 시도한다 - 별도 처형 입력은 없다.
    /// 조건은 방향에 따라 다르다.
    /// - 앞: 대상이 스태거 중(CanBeExecutedFromFront)일 때만 (기절한 상대를 마무리).
    /// - 뒤: 대상의 나에 대한 어그로가 _backstabAggroThreshold 미만일 때만 (아직 눈치채지 못한 상대를 기습).
    /// 처형 성공 조건을 통과하면 무기 공격력 × ExecutionDamageMultiplier(2.5배)를 데미지로 적용한다 -
    /// 히트박스를 거치지 않고 무기 공격력 수치만 가져다 쓴다. HP가 0 이하가 되면 죽고,
    /// 남으면 리액션(back_up/front_up)만 재생된다 (EnemyController.TryExecute 참고, 면역 대상은 항상 리액션만).
    /// 데미지는 트리거를 쏜 즉시가 아니라 Co_ApplyExecutionDamage가 처형 스윙 모션이 실제로 끝나는 시점까지
    /// 기다린 뒤 적용한다 - 타격감을 모션에 맞추기 위함.
    /// 그래서 여기서 CombatManager/IPoiseBreakable을 거치지 않고 EnemyController를 직접 찾아 호출한다 -
    /// "처형"은 상자/항아리 등 다른 IPoiseBreakable 구현체엔 없는, EnemyController 전용 개념이기 때문이다.
    /// </summary>
    public bool TryPerformExecution()
    {
        int count = Physics.OverlapSphereNonAlloc(transform.position, _executionRange, _executionCandidateBuffer, _enemyLayerMask);

        for (int i = 0; i < count; i++)
        {
            Transform candidateTransform = _executionCandidateBuffer[i].transform;
            EnemyController enemyController = candidateTransform.GetComponentInParent<EnemyController>();

            if (enemyController == null)
            {
                continue;
            }

            Vector3 toPlayer = transform.position - candidateTransform.position;
            toPlayer.y = 0f;
            bool isBackAttack = Vector3.Dot(candidateTransform.forward, toPlayer.normalized) < 0f; // 대상의 정면이 나를 향하지 않으면 내가 등 뒤에 있는 것.

            float aggroTowardsMe = enemyController.GetAggroTowards(transform);
            bool canFront = enemyController.CanBeExecutedFromFront;

            bool isValid = isBackAttack
                ? aggroTowardsMe < _backstabAggroThreshold // 백스탭: 스태거와 무관, 어그로로 판정.
                : canFront;                                // 앞: 스태거 중일 때만.

            if (!isValid) continue;

            SnapToExecutionPosition(candidateTransform, isBackAttack);

            // 잠금을 트리거보다 먼저 건다. 아래 어느 줄에서 예외가 나더라도 "모션은 재생됐는데 이동은 안 잠긴" 상태가
            // 되지 않게 하기 위해서다. 실제 유지는 UpdateExecutionLock이 애니메이터 상태를 보고 매 프레임 갱신한다.
            _isExecutionRequested = true;
            _executionRequestTime = Time.time;

            if (isBackAttack) _playerActor.PlayBackExecutionAttack();
            else _playerActor.PlayFrontExecutionAttack();

            // 리액션 애니메이션은 즉시 재생시킨다 - 플레이어 스윙과 같은 타이밍에 나와야 한다.
            BeginEnemyExecution(enemyController, isBackAttack);

            // 처형은 히트박스를 쓰지 않는다 - 무기 공격력만 가져와 처형 배율을 곱한 값을 그대로 데미지로 쓴다.
            // 데미지는 즉시 넣지 않는다 - 처형 스윙 모션이 실제로 끝나는 시점까지 기다렸다가 적용한다.
            float executionDamage = _weaponHitbox.Attack * ExecutionDamageMultiplier;
            StartCoroutine(Co_ApplyExecutionDamage(enemyController, isBackAttack, executionDamage));

            Util.Log($"[처형 디버그] '{enemyController.name}'에게 처형 실행함.");
            return true; // 한 번에 하나만 처형한다.
        }

        return false;
    }


    /// <summary>
    /// 처형 스윙 모션의 지정 지점에 도달하면 데미지를 적용한다. Co_ReviveLock과 같은 2단계 대기 -
    /// 먼저 처형 스테이트에 실제로 들어오길 기다리고(트리거 직후엔 아직 이전 스테이트다), 그 다음
    /// 재생 위치가 _executionDamagePoint를 지날 때까지 기다린다. 어느 쪽이든 상한을 넘기면 그 자리에서
    /// 즉시 적용해 Animator Tag 미설정 등으로 데미지가 영영 안 들어가는 상태가 되지 않게 한다.
    ///
    /// "스테이트를 빠져나갈 때"가 아니라 재생 위치로 잡는 이유:
    /// 앞 처형(리포스트)과 뒤 처형(백스탭)은 같은 처형 스테이트를 쓰는데도 데미지 시점이 어긋나 있었다.
    /// 앞 처형은 내 콤보로 적 포이즈를 깨서 스태거시킨 직후에 성립하므로 대개 공격 스테이트에서 걸리는데,
    /// 공격 스테이트에는 처형 스테이트로 가는 전이가 없어 진입이 늦다. 예전에는 진입 대기가 0.5초에 끊기고
    /// 그대로 데미지가 나가서, 서서 거는 백스탭(진입 즉시 -> 스윙 끝)보다 훨씬 이르게 들어갔다.
    /// 진입을 넉넉히 기다린 뒤 같은 비율에서 넣으면 두 경우가 스윙 대비 같은 자리에 놓인다.
    /// </summary>
    private IEnumerator Co_ApplyExecutionDamage(EnemyController enemyController, bool isBackAttack, float damage)
    {
        float waited = 0f;
        while (!_playerActor.IsInExecutionState && waited < ExecutionEntryMaxWaitTime)
        {
            waited += Time.deltaTime;
            yield return null;
        }

        if (_playerActor.IsInExecutionState)
        {
            // 스테이트를 벗어나는 조건도 함께 본다 - 전이가 지정 지점보다 먼저 끊고 나가는 클립에서도
            // 데미지가 누락되지 않게 하기 위한 것이며, 예전 동작(모션 종료 시 적용)과 같은 안전망이다.
            waited = 0f;
            while (_playerActor.IsInExecutionState
                   && !_playerActor.IsPastExecutionPoint(_executionDamagePoint)
                   && waited < ExecutionMotionMaxDuration)
            {
                waited += Time.deltaTime;
                yield return null;
            }
        }

        FinishEnemyExecution(enemyController, isBackAttack, damage);
    }


    /// <summary>
    /// 처형 리액션 애니메이션을 즉시 시작시킨다. 서버가 아니면(게스트) 서버로 중계하고, 서버(호스트)거나
    /// 단독 씬이면 그 자리에서 바로 EnemyController.TryBeginExecution을 부른다 - 데미지 릴레이와 같은 판단 기준.
    /// </summary>
    private void BeginEnemyExecution(EnemyController enemyController, bool isBackAttack)
    {
        if (enemyController == null) return;

        if (_networkSync != null && PlayerNetworkAuthority.IsNetworkSessionActive && !NetworkServer.active)
        {
            NetworkIdentity targetIdentity = enemyController.GetComponent<NetworkIdentity>();
            _networkSync.TryRelayExecutionBegin(targetIdentity, isBackAttack);
        }
        else
        {
            enemyController.TryBeginExecution(isBackAttack, transform);
        }
    }


    /// <summary>
    /// 처형 데미지를 실제로 적용한다. 서버가 아니면(게스트) 서버로 중계하고, 서버(호스트)거나 단독 씬이면
    /// 그 자리에서 바로 EnemyController.FinishExecution을 부른다 - 데미지 릴레이(1번)와 같은 판단 기준이다.
    /// </summary>
    private void FinishEnemyExecution(EnemyController enemyController, bool isBackAttack, float damage)
    {
        if (enemyController == null) return;

        if (_networkSync != null && PlayerNetworkAuthority.IsNetworkSessionActive && !NetworkServer.active)
        {
            NetworkIdentity targetIdentity = enemyController.GetComponent<NetworkIdentity>();
            _networkSync.TryRelayExecution(targetIdentity, isBackAttack, damage);
        }
        else
        {
            enemyController.FinishExecution(isBackAttack, damage, transform);
        }
    }


    /// <summary>
    /// 처형 애니메이션이 항상 같은 상대 위치/각도에서 재생되도록 대상 앞/뒤 축에 순간 보정한다.
    /// 플레이어가 실행 범위(_executionRange) 안 아무 각도에서나 처형을 걸 수 있으니, 이 보정이 없으면
    /// 애니메이션은 재생되는데 캐릭터끼리 위치가 어긋나 보인다.
    /// 회전은 transform.rotation 직접 대입이 KCC와 충돌하지 않지만, 위치(transform.position) 직접 대입은
    /// KCC가 내부적으로 자기 위치를 따로 캐싱하고 있으면 다음 프레임에 되돌아갈 수 있다 -
    /// 만약 위치 보정이 안 먹히면 KCC에 Warp/Teleport류 메서드가 있는지 확인해서 그걸로 교체해야 한다.
    /// </summary>
    private void SnapToExecutionPosition(Transform target, bool isBackAttack)
    {
        Vector3 targetForward = target.forward;
        targetForward.y = 0f;
        if (targetForward.sqrMagnitude < 0.0001f) targetForward = Vector3.forward; // 대상이 완전히 위/아래를 보는 예외 상황 방지.
        targetForward.Normalize();

        if (isBackAttack)
        {
            // 대상의 등 뒤에 서서 대상과 같은 방향을 본다 (백스탭).
            transform.position = target.position - targetForward * _executionSnapDistance;
            transform.rotation = Quaternion.LookRotation(targetForward);
        }
        else
        {
            // 대상과 마주 선다 (리포스트).
            transform.position = target.position + targetForward * _executionSnapDistance;
            transform.rotation = Quaternion.LookRotation(-targetForward);
        }
    }

    #endregion


    #region OnTriggerEnter/Exit (Trigger Collider 기반 상호작용)

    private void OnTriggerEnter(Collider other)
    {
        if (other.tag == "Interactable")
        {
            Util.Log($"상호작용 가능: {other.name}");

        }
        else if (other.tag == "Hope")
        {
            Util.Log($"상호작용 가능: {other.name}");
            _onHopeTriggerEnter = true;

            if (_hopeDetector != null && !_hopeDetector.IsNearByEnemy())
            {
                _combatVitals.RefillFlaskCharges(); // 호프에서 체력 회복 했을 때만 리필.
                RestoreHPAtHope();
                Util.Log("주변에 적이 없어서 HP가 증가합니다.");
            }

            // 화톳불 좌표가 아니라 지금 서 있는 자리를 기록한다 - 이미 지형과의 충돌이 해소된 위치라 부활 시 안전하다.
            SetRespawnPoint(transform.position, transform.rotation);
        }
    }

    private void OnTriggerExit(Collider other)
    {
        if (other.tag == "Interactable")
        {
            Util.Log($"상호작용 불가: {other.name}");

        }
        else if (other.tag == "Hope")
        {
            _onHopeTriggerEnter = false;
            DisHopeInteractAction?.Invoke();
        }
    }


    /// <summary>
    /// 화톳불에서 HP를 최대치로 되돌린다.
    ///
    /// 본선(Project_TT)은 이 자리에서 _combatVitals.FullyRestoreHP()를 그냥 부르지만, 이 포크에서는
    /// 그러면 안 된다 - HP의 원본은 호스트이고 PlayerNetworkSync가 매 LateUpdate에 _syncedHP로
    /// 내려보내므로, 게스트가 로컬로 채운 값은 다음 프레임에 호스트 값으로 그대로 덮인다
    /// (회복이 한 프레임 깜빡였다가 원래 HP로 되돌아간다). 그래서 게스트는 서버에 요청만 보내고
    /// 결과를 SyncVar로 돌려받는다.
    ///
    /// 성배병 충전은 동기화 대상이 아니라 각자 로컬 값이므로 호출부에서 그대로 둔다.
    ///
    /// Modifier: [본선 da5704f의 화톳불 HP 회복을 이전 / 게스트 회복이 호스트 HP SyncVar에 덮여
    ///            사라짐 / 서버 경유 요청으로 바꾸고 원격 사본은 건너뛰게 함]
    /// </summary>
    private void RestoreHPAtHope()
    {
        // 원격 사본에서도 트리거 콜백은 그대로 발동한다(FixedUpdate와 달리 물리 콜백까지 막지는 않았다).
        // 남의 캐릭터를 대신 회복시키면 안 되고, 소유하지 않은 오브젝트로 Command를 보내면 Mirror가 거부한다.
        if (!IsNetworkLocal) return;

        // 단독 씬이거나 내가 호스트면 내가 원본이므로 그 자리에서 채운다 - LateUpdate가 알아서 내려보낸다.
        if (_networkSync == null || !PlayerNetworkAuthority.IsNetworkSessionActive || NetworkServer.active)
        {
            _combatVitals.FullyRestoreHP();
            return;
        }

        _networkSync.RequestHopeRestore();
    }

    #endregion
}