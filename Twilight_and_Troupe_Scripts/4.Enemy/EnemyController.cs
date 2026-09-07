using System.Collections;
using UnityEngine;
using UnityEngine.AI;

/// <summary>
/// 작성자 : 김형진
/// 적의 실행 도구이자 상태 보관소.
///
/// 이 클래스는 패턴이 내린 결정을 받아 NavMeshAgent 이동, 공격 실행, 상태 전환을 수행한다.
/// 다만 "모든 판단을 패턴이 한다"는 뜻은 아니다 - 적의 상태는 일반과 전투로 나뉘고,
/// 그 경계에서만 이 클래스가 판단한다. 규칙 자체는 EnemyStateAuthority가 코드로 들고 있다.
///
///   일반  Idle / Patrol / Investigate     이 클래스가 어그로 수치로 전환
///     |   aggro >= AggroChaseThreshold -> 전투 개시
///     v
///   전투  Chase / Attack                  IEnemyPattern이 전환을 주관
///     |   aggro <  AggroApproachThreshold -> 이 클래스가 회수
///     |   활동(Leash) 범위 이탈          -> 이 클래스가 복귀로 보낸다
///     v
///   복귀  Return                          이 클래스가 전담 (TickReturnToSpawn)
///     |   스폰 도착 -> 어그로 초기화 후 일반으로
///     v
///   일반
///
/// 즉 전투에 들어간 뒤로는 어그로가 식거나 활동 범위를 벗어날 때까지 컨트롤러가 상태에 손대지 않는다.
/// 복귀는 전투가 아니라 전투를 끝낸 뒤의 절차이므로 패턴이 아니라 이 클래스가 수행하며,
/// 복귀 중에는 패턴 Tick 자체가 돌지 않는다.
/// Stagger/Dead만 예외로, 데미지/포이즈 시스템이 어느 상태에서든 강제로 트리거한다.
///
/// "누구를 노릴지"(EnemyAggroSystem)와 "순찰 경로 어디로 갈지"(EnemyPatrolRoute)의 판단도
/// 전용 클래스로 분리해 두었다. 이 클래스는 그 판단 결과를 실제 명령으로 옮기는 일만 한다.
/// </summary>
[RequireComponent(typeof(NavMeshAgent))]
public class EnemyController : MonoBehaviour
{
    [Header("References")]
    [SerializeField] private NavMeshAgent _agent;
    [SerializeField] private EnemyActor _actor;
    [Tooltip("이 적이 사용하는 무기 히트박스들. 여러 개(양손/다부위)를 넣을 수 있고, 비워두면 자식에서 자동 탐색한다. 원거리 등 근접 판정이 없는 적은 비워둬도 된다.")]
    [SerializeField] private WeaponHitBox[] _weaponHitboxes;
    [Tooltip("무기 궤적 트레일. 판정 구간과 같은 구간에만 켜진다. 비우면 자식에서 자동 탐색하고, 없으면 트레일 없이 동작한다.")]
    [SerializeField] private XWeaponTrailController _weaponTrail;
    [SerializeField] private EnemyCombatVitals _combatVitals;
    // 2인 이상 협동 고려 - 인스펙터 고정 타겟(_playerTarget) 제거, 레이어 기반 런타임 다중 타겟 스캔으로 전환

    [Header("Ranged Attack (원거리 몬스터 전용)")]
    [Tooltip("투사체가 생성되는 발사 지점(자식 오브젝트). 원거리 몬스터만 지정하고, 근접 몬스터는 비워둔다.")]
    [SerializeField] private GameObject _firePoint;
    [Tooltip("마력탄 등 투사체 오브젝트 풀. 원거리 몬스터만 지정한다.")]
    [SerializeField] private WIP_MagicMissile_ObjectPool _missilePool;

    // 수정자: 상후 [특수기1 이펙트 프리팹 필드를 / 패턴이 SerializeField를 못 써서 컨트롤러가 대신 들고 있어야 해서 / _missilePool 옆에 추가]
    [Tooltip("특수기1(검 끌기)에 쓸 LightningTrailSpawner 프리팹. 이 공격이 없는 적은 비워둔다.")]
    [SerializeField] private GameObject _specialAttack1EffectPrefab;
    // 수정자: 상후 [특수기2 이펙트 프리팹 필드를 / 특수기2가 번개 구체 난사로 바뀌며 스포너 프리팹 참조가 필요해져서 / 특수기1 필드 옆에 추가]
    [Tooltip("특수기2(번개 구체 난사)에 쓸 LightningOrbVolley 프리팹. 이 공격이 없는 적은 비워둔다.")]
    [SerializeField] private GameObject _specialAttack2EffectPrefab;
    // 수정자: 상후 [특수기3 이펙트 프리팹 필드를 / 번개 구체 난사가 특수기3 슬롯으로 옮겨가면서 / 특수기2 필드 옆에 추가]
    [Tooltip("특수기3이 생성할 이펙트/투사체 프리팹. 이 공격이 없거나 이펙트를 안 쓰는 적은 비워둔다.")]
    [SerializeField] private GameObject _specialAttack3EffectPrefab;

    // 수정자: 상후 [특수기1 돌진 거리 필드를 / 목적지를 지정하려면 클립이 원래 몇 m 전진하는지 알아야 배율을 낼 수 있어서 / 특수기 프리팹 필드 옆에 추가]
    [Tooltip("특수기1 클립의 루트모션에 박힌 전진 거리(m). 씬에서 한 번 돌진시켜 시작/끝 위치 차이를 재서 넣는다. " +
             "0이면 거리 보정을 하지 않고 클립 원본 그대로 움직인다(기존 동작).")]
    [SerializeField] private float _specialAttack1DashDistance = 0f;

    // 판정 구간(_hitBoxWindowStart/End)은 EnemyActor가 들고 있다 - 구간 판단이 애니메이션 재생 위치에 달려 있어, Animator를 소유한 쪽에서 매 프레임 직접 보는 것이 정확하기 때문

    [Header("Stagger")]
    [Tooltip("포이즈가 깨져 스태거에 걸린 후, 다시 행동하기까지의 회복 시간(초).")]
    [SerializeField] private float _staggerRecoveryTime = 1.5f;

    // 수정자: 상후 [피격 시 공격 중단 옵션을 / 시전이 긴 특수기가 피격으로 모션만 끊기고 코루틴·발사 예약이 남아 패턴이 클립 길이만큼 멈추고 예약이 다음 공격에서 잘못 발동해서 / 적별로 켤 수 있는 스위치로 추가]
    [Tooltip("피격 시 진행 중인 공격을 완전히 중단할지. 시전이 긴 공격을 가진 적만 켠다. " + "끄면 기존처럼 판정만 닫고 내부 상태는 유지한다.")]
    [SerializeField] private bool _cancelAttackOnHit;

    // 수정자: 상후 [스태거 설정에 / 기상 스테이트가 없는 적(Crown·원거리 2종·곰)은 클립 길이를 읽어도 근거 없는 값이 나오므로 / 잠금 시간을 적별 인스펙터 값으로 분리]
    [Tooltip("스태거 해제 후 기상 모션이 재생되는 동안 이동을 막을 시간(초). 기상 모션이 없는 적은 0으로 둔다.")]
    [SerializeField] private float _staggerRecoveryLockTime = 0f;

    [Header("Death")]
    [Tooltip("사망(다운) 후 시체가 사라지기까지의 시간(초). 시간이 지나면 Destroy가 아니라 비활성화(풀 반납)된다.")]
    [SerializeField] private float _despawnDelay = 30f;

    [Header("Stats")]
    [SerializeField] private float _moveSpeed = 3.5f;
    [Tooltip("플레이어를 추격할 때의 이동 속도 (걷기 _moveSpeed보다 빠르게).")]
    [SerializeField] private float _runSpeed = 6f;

    [Header("Patrol (테스트용 - 추후 데이터로 교체)")]
    [Tooltip("순찰 방식. PingPong: 경로 끝에서 되돌아옴(길목/실내). Loop: 마지막에서 처음으로 순환(필드/숲).")]
    [SerializeField] private PatrolMode _patrolMode = PatrolMode.PingPong;
    [Tooltip("순찰 지점들. 비어있으면 스폰 위치에 고정(Idle)된다. 경로는 '스폰 -> 각 지점 순서대로'로 구성된다.")]
    [SerializeField] private Transform[] _patrolPoints;
    [Tooltip("순찰 지점 도착 후 다음 지점으로 가기 전 대기 시간(초).")]
    [SerializeField] private float _patrolWaitTime = 2f;
    [Tooltip("순찰 지점에 이 거리 이내로 들어오면 도착으로 판정한다.")]
    [SerializeField] private float _patrolArrivalThreshold = 0.4f;

    [Header("Detection / Attack / Leash (테스트용 - 추후 JSON 데이터로 교체)")]
    [Tooltip("플레이어를 감지할 수 있는 최대 거리.")]
    [SerializeField] private float _detectionRange = 8f;
    [Tooltip("감지 가능한 전방 시야각(도). 360이면 전방향 감지.")]
    [SerializeField] private float _detectionAngle = 360f;
    [Tooltip("공격을 시도할 수 있는 최대 거리.")]
    [SerializeField] private float _attackRange = 2f;
    [Tooltip("공격 가능한 전방 시야각(도). 등 뒤 공격을 막으려면 360보다 작게.")]
    [SerializeField] private float _attackAngle = 120f;
    [Tooltip("추격 중 타겟에게 이 거리까지만 접근하고 멈춘다(m). 0이면 몸이 닿을 때까지 붙는다. " +
             "반드시 AttackRange보다 작게 잡을 것 - 크거나 같으면 사거리 밖에서 멈춰 공격을 영영 시작하지 못한다. " +
             "이 거리는 Agent 위치 기준이라, RangeMeasureOffset을 크게 준 몬스터는 체감 간격이 오프셋만큼 달라진다.")]
    [SerializeField] private float _KeepDistance = 1.5f;
    [Tooltip("공격 모션의 루트모션이 타깃에게 이 거리보다 가까이 파고들지 않게 한다(m). 0이면 제한하지 않는다. " +
             "전진량이 큰 공격 클립은 타깃까지의 실제 거리와 무관하게 밀고 나가므로, 가까이 붙어 있으면 " +
             "타깃을 지나쳐 버려 판정 구간에 무기가 이미 등 뒤에 있게 된다. " +
             "추격 정지 거리(_KeepDistance)와는 별개다 - 보통 그보다 짧게 잡는다.")]
    [SerializeField] private float _attackStopDistance = 1.2f;
    [Tooltip("스폰 위치로부터 이 거리를 넘어서 추적하면 강제로 Return 상태로 전이한다.")]
    [SerializeField] private float _leashRange = 10f;
    [Tooltip("Return 중 스폰 위치에 이 거리 이내로 들어오면 도착으로 판정한다.")]
    [SerializeField] private float _returnArrivalThreshold = 0.3f;
    [Tooltip("AttackRange/DetectionRange를 잴 때 기준이 되는 '측정 시작 위치' 오프셋(로컬 기준). 예: 몸통 중심/전방으로 옮겨 큰 몬스터의 사거리 판정을 실제 몸 위치에 맞춘다. (0,0,0)이면 기존처럼 오브젝트 원점에서 측정.")]
    [SerializeField] private Vector3 _rangeMeasureOffset = Vector3.zero;

    // 공격/특수기 쿨타임은 컨트롤러가 아니라 각 패턴이 자체 float 타이머로 관리한다 (요청: 기본 쿨타임 삭제 -> 패턴 조절).
    // 컨트롤러는 "지금 공격을 실행하라"는 명령만 수행하고, "언제/얼마 간격으로"는 패턴이 Tick에서 판단한다.
    // 그랩(_grabCooldown)은 컨트롤러 내부에서 완결되는 독립 기믹이라 예외로 여기 남는다.

    [Header("Execution (처형)")]
    [Tooltip("체크하면 처형(백스탭/리포스트)에 죽지 않고 리액션(FrontCritical/BackCritical)만 재생한다. 보스 등에 사용.")]
    [SerializeField] private bool _isExecutionImmune;

    [Header("Grab (플레이어 스태거 여부와 무관한 독립 그랩 공격)")]
    [Tooltip("그랩이 닿는 최대 거리.")]
    [SerializeField] private float _grabRange = 2f;
    [Tooltip("그랩 모션 시작부터 실제 타격 판정까지 대기 시간(초). 이 사이 플레이어가 벗어나면 무산된다.")]
    [SerializeField] private float _grabWindup = 0.5f;
    [Tooltip("그랩 성공 시 적용할 데미지 (계수 미적용 고정값 - 데미지 계산기 완성 후 교체 예정).")]
    [SerializeField] private float _grabDamage = 30f;
    [Tooltip("그랩 재사용 대기시간(초).")]
    [SerializeField] private float _grabCooldown = 8f;
    [Tooltip("처형(FrontCritical/BackCritical) 리액션 재생 중 이동/패턴 판단을 멈추는 시간(초). back_up/front_up까지 포함한 전체 재생 시간에 맞춰라.")]
    [SerializeField] private float _criticalReactionRecoveryTime = 2f;

    [Header("Aggro (테스트용 - 추후 데이터로 교체)")]
    [Tooltip("어그로를 누적할 수 있는 원형 범위 반경. 시야 포착 범위와 별개로, 이 안에서 플레이어 행동/체류가 어그로를 쌓는다.")]
    [SerializeField] private float _aggroRange = 12f;
    [Tooltip("어그로 게이지 최대치.")]
    [SerializeField] private float _aggroMax = 100f;
    [Tooltip("이 수치 이상이면 추격(Chase)한다.")]
    [SerializeField] private float _aggroChaseThreshold = 70f;
    [Tooltip("이 수치 이상이면 플레이어를 보며 천천히 접근한다(미만이면 순찰/대기).")]
    [SerializeField] private float _aggroApproachThreshold = 30f;
    [Tooltip("어그로 범위 밖일 때 초당 감소량.")]
    [SerializeField] private float _aggroDecayOutside = 10f;
    [Tooltip("어그로 범위 안이지만 플레이어가 정적(걷기 이하)일 때 초당 감소량.")]
    [SerializeField] private float _aggroDecayInside = 5f;
    [Tooltip("조사(Investigate) 위치 도착 후 두리번거리며 머무는 시간(초). 이 동안 어그로가 감소해 30 밑이면 복귀한다.")]
    [SerializeField] private float _investigateLookAroundTime = 2f;
    [Tooltip("어그로 범위 안 + 플레이어가 달리는 중일 때 초당 누적량.")]
    [SerializeField] private float _aggroRunAccumulateRate = 10f;
    [Tooltip("플레이어 단발 행동별 어그로 가중치.")]
    [SerializeField] private float _aggroLightAttackWeight = 5f;
    [SerializeField] private float _aggroHeavyAttackWeight = 10f;
    [SerializeField] private float _aggroRollWeight = 20f;
    // [미사용] 피격 어그로는 피해량 비례 누적에서 "맞으면 무조건 최대치"로 바뀌어 이 배율을 쓰지 않는다.
    // 비례 방식으로 되돌릴 때를 대비해 필드와 프리팹에 저장된 값만 남겨둔다 (HandleDamaged 참고).
    [Tooltip("[현재 미사용] 실제로 입힌 피해량 1당 누적되는 어그로 배율.")]
    [SerializeField] private float _aggroDamageWeight = 1f;

    // 다중 플레이어 타겟팅 - 플레이어 후보 스캔/재타겟팅 설정 추가
    [Header("Multi-Target (다중 플레이어)")]
    [Tooltip("플레이어로 인식할 레이어. OverlapSphere로 후보를 찾을 때 사용한다.")]
    [SerializeField] private LayerMask _playerLayerMask;
    [Tooltip("후보 스캔 주기(초). 매 프레임 하지 않고 이 간격으로 물리 쿼리를 수행한다.")]
    [SerializeField] private float _targetScanInterval = 0.2f;
    [Tooltip("한 번에 감지 가능한 최대 후보 수 (버퍼 크기).")]
    [SerializeField] private int _maxCandidates = 8;
    [Tooltip("현재 타겟보다 이 수치 이상 어그로가 높아야 타겟을 교체한다 (깜빡임 방지 히스테리시스).")]
    [SerializeField] private float _retargetAggroMargin = 15f;

    // "누구를 얼마나 미워하는가"의 판단은 전부 이쪽이 맡는다. 컨트롤러는 튜닝값을 주입하고
    // 결과(타겟/어그로/마지막 위치)를 받아 실행에만 쓴다.
    private readonly EnemyAggroSystem _aggro = new EnemyAggroSystem();

    // 현재 추적 중인 타겟. 런타임에 어그로 시스템이 결정한다 (인스펙터 고정 없음).
    public Transform CurrentTarget => _aggro.CurrentTarget;

    // 현재 타겟 기준 어그로/위치 (패턴 구현체 호환용 - 기존 프로퍼티명 유지).
    public float Aggro => _aggro.CurrentAggro;
    public Vector3 LastKnownPosition => _aggro.TryGetLastKnownPosition(_aggro.CurrentTarget, out Vector3 pos) ? pos : _spawnPosition;
    public bool HasLastKnownPosition => _aggro.TryGetLastKnownPosition(_aggro.CurrentTarget, out _);
    public float InvestigateLookAroundTime => _investigateLookAroundTime;

    // 패턴 구현체.
    private IEnemyPattern _pattern;
    private Coroutine _hitboxRoutine;
    private bool _isFrontExecutionDeath; // TryExecute가 지정한 사망 애니메이션 종류 (OnStateEntered(Dead)에서 참조).
    private bool _isBackExecutionDeath;
    private bool _isInCriticalReaction; // FrontCritical/BackCritical 리액션 재생 중. true인 동안 패턴 판단/이동을 멈춘다.
    private bool _isKnockedBack; // Hit 리액션의 넉백(루트모션) 재생 중 - true인 동안 패턴 판단/이동을 멈춘다 (_isInCriticalReaction과 동일한 이유).
    private Coroutine _hitReactionRoutine;
    // 수정자: 상후 [행동 잠금 필드에 / 스태거 기상 모션 구간만 잠금이 없어 회복 중 이동이 겹치므로 / 넉백과 같은 방식의 플래그를 추가]
    private bool _isRecoveringFromStagger; // 스태거 기상 모션 재생 중 - true인 동안 패턴 판단/이동을 멈춘다.
    private Coroutine _staggerRecoveryRoutine;

    private Vector3 _spawnPosition;
    // 배치 시점의 시선 방향. 복귀를 마친 뒤 이 각도로 되돌려 배치 의도(어느 쪽을 지키는가)를 보존한다.
    private Quaternion _spawnRotation;
    private float _grabCooldownTimer; // 그랩만 컨트롤러가 관리 (독립 기믹). 나머지 공격 쿨타임은 패턴이 자체 타이머로 관리한다.
    private float _staggerTimer;
    private float _investigateTimer;

    // 순찰 경로(스폰 위치 + 순찰 포인트)와 활동 범위 판정. "어디로 갈지"는 이쪽이 판단하고
    // 컨트롤러는 그 결과를 NavMeshAgent 명령으로 옮기기만 한다.
    private readonly EnemyPatrolRoute _patrol = new EnemyPatrolRoute();

    public EnemyState CurrentState { get; private set; } = EnemyState.Idle;

    #region Pattern 참조용 프로퍼티

    // Pattern이 판단에 필요한 정보를 읽기 위해 참조하는 것들
    public Transform Self => transform;
    public Vector3 SpawnPosition => _spawnPosition;

    /// <summary>AttackRange/DetectionRange를 재는 기준점. _rangeMeasureOffset을 로컬 기준으로 적용한 위치다. 패턴은 거리/각도 판정 시 Self.position 대신 이 값을 쓴다.</summary>
    public Vector3 MeasureOrigin => transform.position + transform.rotation * _rangeMeasureOffset;

    public bool IsGrabOnCooldown => _grabCooldownTimer > 0f;

    // [Deprecated] 공격 쿨타임은 컨트롤러가 더 이상 관리하지 않는다 - 항상 false. 각 패턴이 자체 타이머로 간격을 조절한다.
    // 기존 패턴 호환을 위해 프로퍼티만 남겨둔다 (BasicMelee/WIP_EleteRangedMonster는 자체 타이머로 이관됨).
    public bool IsAttackOnCooldown => false;
    public bool IsSpecialAttack1OnCooldown => false;

    /// <summary>현재 공격 모션(히트박스 활성 구간)이 진행 중인지. 패턴이 "이번 공격이 끝났는지"를 알아 다음 타/간격을 정하는 데 쓴다.</summary>
    public bool IsAttacking => _hitboxRoutine != null;

    // 수정자: 상후 [돌진 진행 여부 노출을 / 패턴이 매 프레임 거는 정면 유지 회전이 비껴 잡은 돌진 방향을 지워 그대로 밀고 들어가서 / 돌진 중에는 회전을 걸지 않도록 판단할 수단으로 추가]
    /// <summary>목적지를 지정한 돌진이 진행 중인지. 이 동안에는 패턴이 회전을 걸지 않아야 방향이 유지된다.</summary>
    public bool IsDashing => _isDashing;

    // 수정자: 상후 [돌진 사이클 거리 노출을 / 패턴이 같은 숫자를 상수로 베껴 들고 있어 한쪽만 고치면 사거리 계산이 조용히 어긋나서 / 프리팹 값을 그대로 읽도록 프로퍼티 추가]
    /// <summary>돌진 클립 한 사이클이 미는 거리(m). 패턴이 사거리를 계산할 때 이 값을 쓴다.</summary>
    public float SpecialAttack1DashDistance => _specialAttack1DashDistance;

    // 수정자: 상후 [특수기1 프리팹 노출 프로퍼티를 / EnemyPatternFactory가 생성자 주입에 쓰려고 / FirePoint·MissilePool 옆에 추가]
    public GameObject SpecialAttack1EffectPrefab => _specialAttack1EffectPrefab;

    // 수정자: 상후 [특수기2 프리팹 노출 프로퍼티를 / EnemyPatternFactory가 생성자 주입에 쓰려고 / 특수기1 프로퍼티 옆에 추가]
    public GameObject SpecialAttack2EffectPrefab => _specialAttack2EffectPrefab;

    // 수정자: 상후 [특수기3 프리팹 노출 프로퍼티를 / EnemyPatternFactory가 생성자 주입에 쓰려고 / 특수기2 프로퍼티 옆에 추가]
    public GameObject SpecialAttack3EffectPrefab => _specialAttack3EffectPrefab;

    // 원거리 몬스터가 투사체를 쏠 때 참조하는 발사 지점/오브젝트 풀. 근접 몬스터는 인스펙터에서 비워둔다.
    public GameObject FirePoint => _firePoint;
    public WIP_MagicMissile_ObjectPool MissilePool => _missilePool;

    // 패턴이 체력 기반 판단(페이즈 전환, 후퇴 등)을 하도록 현재 체력을 노출한다.
    public float CurrentHP => _combatVitals != null ? _combatVitals.CurrentHP : 0f;
    public float MaxHP => _combatVitals != null ? _combatVitals.MaxHP : 0f;
    /// <summary>현재 체력 비율(0~1). MaxHP가 0이면 0을 반환한다.</summary>
    public float HPRatio => (_combatVitals != null && _combatVitals.MaxHP > 0f) ? _combatVitals.CurrentHP / _combatVitals.MaxHP : 0f;

    // 테스트/데이터용 설정값 (추후 JSON에서 주입되면 이 프로퍼티들이 그 값을 반환하도록 교체)
    public float DetectionRange => _detectionRange;
    public float DetectionAngle => _detectionAngle;
    public float AttackRange => _attackRange;
    public float AttackAngle => _attackAngle;
    public float LeashRange => _leashRange;
    public float ReturnArrivalThreshold => _returnArrivalThreshold;

    // 순찰 관련
    /// <summary>순찰 지점이 하나라도 지정되어 있는지. 없으면 스폰 위치에 고정(Idle)한다.</summary>
    public bool HasPatrolPoints => _patrolPoints != null && _patrolPoints.Length > 0;
    public float PatrolArrivalThreshold => _patrolArrivalThreshold;

    /// <summary>이동 속도를 걷기로 되돌린다 (순찰/복귀 시).</summary>
    public void UseWalkSpeed() => _agent.speed = _moveSpeed;

    /// <summary>이동 속도를 추격용(빠름)으로 올린다 (플레이어 발견 시).</summary>
    public void UseRunSpeed() => _agent.speed = _runSpeed;

    #endregion


    #region LifeCycle

    // 컴포넌트 캐싱이 이미 수행됐는지. Awake와 ResetForSpawn 중 먼저 불리는 쪽이 캐싱을 수행한다.
    private bool _componentsCached;

    /// <summary>
    /// 참조 캐싱 + 조립 검증. 몇 번을 불러도 안전하다(멱등).
    /// Unity는 같은 GameObject에서도 컴포넌트별로 Awake→OnEnable을 번갈아 호출하므로,
    /// Enemy.OnEnable(→ResetAll→ResetForSpawn)이 이 컨트롤러의 Awake보다 먼저 실행될 수 있다.
    /// 그래서 Awake뿐 아니라 ResetForSpawn 진입부에서도 이 메서드를 호출해 실행 순서 의존을 제거한다.
    /// </summary>
    private void EnsureComponentsCached()
    {
        if (_componentsCached) return;

        if (_agent == null) _agent = GetComponent<NavMeshAgent>();
        if (_actor == null) _actor = GetComponent<EnemyActor>();
        // 히트박스는 여러 개일 수 있고 없어도 된다(원거리 등). 인스펙터에서 비워두면 자식 계층에서 전부 자동 탐색한다.
        if (_weaponHitboxes == null || _weaponHitboxes.Length == 0) _weaponHitboxes = GetComponentsInChildren<WeaponHitBox>(true);
        // 트레일 오브젝트는 비활성 상태로 조립될 수 있으므로 비활성 포함으로 탐색한다 (플레이어와 동일).
        if (_weaponTrail == null) _weaponTrail = GetComponentInChildren<XWeaponTrailController>(true);
        if (_combatVitals == null) _combatVitals = GetComponent<EnemyCombatVitals>();

        // 조립 검증: 자동 탐색까지 실패한 필수 컴포넌트는 여기서 즉시, 정확한 이름으로 알린다.
        // (침묵하면 한참 뒤 NRE로 터져 원인 추적이 어려워진다 - 프리팹 조립 실수 조기 검출용.)
        if (_actor == null)
            Debug.LogError($"[{gameObject.name}] EnemyActor를 찾지 못했습니다. EnemyController와 같은 GameObject에 붙어 있어야 합니다.", this);
        if (_combatVitals == null)
            Debug.LogError($"[{gameObject.name}] EnemyCombatVitals를 찾지 못했습니다. EnemyController와 같은 GameObject에 붙어 있어야 합니다.", this);
        // 히트박스는 없어도 되는 컴포넌트(원거리 몬스터 등)라 에러로 취급하지 않는다.

        _componentsCached = true;
    }

    private void Awake()
    {
        EnsureComponentsCached();
        UseWalkSpeed();

        // 접근 유지 거리가 사거리 이상이면 추격이 사거리 밖에서 멈춰 공격 조건이 영영 성립하지 않는다.
        // 증상이 "적이 다가오다 멈춰서 아무것도 안 함"으로만 보여 원인을 찾기 어려우므로 진입 시점에 알린다.
        if (_KeepDistance >= _attackRange)
        {
            Debug.LogWarning($"[{gameObject.name}] ChaseKeepDistance({_KeepDistance})가 AttackRange({_attackRange}) 이상입니다. " +
                             "추격이 사거리 밖에서 멈춰 공격을 시작하지 못합니다.", this);
        }

        if (_attackStopDistance >= _attackRange)
        {
            Debug.LogWarning($"[{gameObject.name}] AttackStopDistance({_attackStopDistance})가 AttackRange({_attackRange}) 이상입니다. " +
                             "공격 모션의 전진이 사거리 밖에서 잘려 무기가 타깃에 닿지 않습니다.", this);
        }

        ConfigureAggroSystem(); // 후보 스캔 버퍼 확보 + 튜닝값 주입

        _spawnPosition = transform.position;
        _spawnRotation = transform.rotation;
        BuildPatrolRoute();

        // 데미지/포이즈/사망 이벤트를 구독해 행동 상태에 반영한다.
        // (위에서 누락을 이미 알렸으므로, 여기서는 연쇄 NRE로 에러 로그를 묻어버리지 않게 방어만 한다.)
        if (_combatVitals != null)
        {
            _combatVitals.OnDamaged += HandleDamaged;
            _combatVitals.OnStaggered += HandleStaggered;
            _combatVitals.OnCritical += HandleCritical;
            _combatVitals.OnDied += HandleDied;
        }

        // 공격 클립의 정확한 발사/타격 프레임(Animation Event)을 구독한다 (투사체 생성용).
        // 판정 구간(히트박스/트레일)은 Actor가 재생 위치를 보고 알려주므로 그쪽도 함께 구독한다.
        if (_actor != null)
        {
            _actor.OnAttackReleasePoint += HandleAttackReleasePoint;
            _actor.OnHitBoxWindowOpened += HandleHitBoxWindowOpened;
            _actor.OnHitBoxWindowClosed += HandleHitBoxWindowClosed;
        }

        //_pattern = CreatePattern();  // 패턴 내부상태(콤보/후퇴)까지 깨끗이 새로 시작
    }


    /// <summary>
    /// 플레이어 행동 구독은 활성 수명에 맞춘다 (Awake/OnDestroy가 아니라 OnEnable/OnDisable).
    /// static 이벤트라 Awake에서 구독하면 풀에 반납돼 꺼져 있는 적까지 계속 통지를 받아,
    /// 보이지도 않는 적의 어그로가 쌓인 채로 다음 스폰을 맞게 된다.
    /// </summary>
    private void OnEnable()
    {
        EnsureComponentsCached(); // OnEnable이 Awake보다 먼저 돌 수 있어 여기서도 보장한다.
        PlayerController.OnPlayerAction += HandlePlayerAction;
    }


    private void OnDisable()
    {
        PlayerController.OnPlayerAction -= HandlePlayerAction;
    }


    /// <summary>
    /// 한 프레임의 처리 순서: 상시 타이머 -> 실행부 잠금 확인 -> 스태거 회복 -> 어그로 -> 패턴 판단 -> 이동 반영.
    /// "실행부(리액션/사망)의 잠금이 판단부(패턴)의 진입을 막는다"는 규칙이 이 한 메서드로 읽히도록,
    /// 잠금 조건은 IsBehaviorLocked 한 곳에 모아뒀다.
    /// </summary>
    private void Update()
    {
        TickAlwaysOnTimers();

#if UNITY_EDITOR
        RefreshAggroDebug(); // 잠금 중에도 인스펙터에서 어그로 상태를 들여다볼 수 있게 먼저 갱신한다.
#endif

        if (IsBehaviorLocked()) return;

        // Stagger 중에는 패턴 판단을 멈추고 회복 타이머만 굴린다.
        // (잠금 확인보다 뒤에 두는 이유: 리액션 재생 중에는 회복 타이머도 함께 멈춰야 한다.)
        if (CurrentState == EnemyState.Stagger)
        {
            TickStaggerRecovery();
            return;
        }

        if (!EnsurePatternInjected()) return;

        TickAggro();

        // 복귀 판단이 ApplyEngagementTransition보다 먼저 와야 한다.
        // 타겟이 활동 구역을 벗어나면 어그로가 즉시 0이 되는데, 회수가 먼저 돌면 Chase가 Patrol/Idle로
        // 풀려버려 아래 리쉬 검사(Chase 한정)에 걸리지 않는다. 그러면 적이 구역 밖에 선 채로 순찰을 시작한다.
        //
        // 복귀 처리를 마쳤으면 이번 프레임 패턴 판단은 건너뛴다 - 패턴이 자체 복귀 로직을 갖고 있어도
        // 같은 프레임에 두 번 목적지를 정하지 않게 하기 위함.
        if (TickReturnToSpawn())
        {
            _actor.UpdateLocomotion(_agent.velocity.magnitude);
            return;
        }

        ApplyEngagementTransition();
        _pattern.Tick(this);
        RestoreSpawnFacing();
        _actor.UpdateLocomotion(_agent.velocity.magnitude);
    }


    /// <summary>사망/스태거를 포함해 어떤 상태에서도 흘러야 하는 타이머들.</summary>
    private void TickAlwaysOnTimers()
    {
        if (_grabCooldownTimer > 0f)
            _grabCooldownTimer -= Time.deltaTime;
    }


    /// <summary>
    /// 실행부가 패턴 판단과 이동을 막고 있는 상태인지 (부작용 없는 순수 판정).
    ///
    /// 세 조건 모두 "CurrentState는 그대로인데 몸은 움직이면 안 되는" 경우다 - 예를 들어 패트롤 중
    /// 백스탭을 당하거나 얻어맞아도 CurrentState는 여전히 Patrol이라, 이 잠금이 없으면 패턴이 계속
    /// MoveTo를 호출해 리액션용 루트모션과 NavMeshAgent 경로가 서로를 밀어낸다.
    /// </summary>
    private bool IsBehaviorLocked()
    {
        if (CurrentState == EnemyState.Dead) return true;      // 사망 후에는 아무것도 하지 않는다.
        if (_isInCriticalReaction) return true;                // 처형(FrontCritical/BackCritical) 리액션 재생 중.
        if (_isKnockedBack) return true;                       // Hit 리액션의 넉백(루트모션) 재생 중.
        if (_isRecoveringFromStagger) return true;             // 스태거 기상 모션 재생
        return false;
    }


    /// <summary>스태거 회복 타이머를 진행하고, 다 되면 포이즈를 회복시키며 Stagger를 푼다.</summary>
    private void TickStaggerRecovery()
    {
        _staggerTimer -= Time.deltaTime;
        if (_staggerTimer > 0f) return;

        _combatVitals.RecoverPoise();   // 포이즈 회복
        RecoverFromStagger();           // Stagger 해제 -> Idle 복귀
    }


    /// <summary>
    /// 패턴이 주입돼 있는지 확인한다. 패턴은 Enemy.ResetAll -> ResetForSpawn 경로로만 주입되므로,
    /// null이면 그 경로가 실행되지 않았거나(Enemy 컴포넌트 누락) 도중에 예외로 끊긴 것이다.
    /// 매 프레임 NRE로 콘솔을 도배해 진짜 원인 에러를 밀어내지 않도록, 1회만 알리고 스스로 꺼진다.
    /// </summary>
    private bool EnsurePatternInjected()
    {
        if (_pattern != null) return true;

        Debug.LogError($"[{gameObject.name}] 패턴이 주입되지 않았습니다. " +
                       "콘솔의 '첫 번째' 에러를 확인하세요 - Enemy.ResetAll이 도중에 예외로 끊겼을 가능성이 큽니다. " +
                       "(그 외 후보: Enemy 컴포넌트 누락, 씬에 DataManager 없음)", this);
        enabled = false;
        return false;
    }


    /// <summary>
    /// 활동(Leash) 구역 복귀 절차를 진행한다. 진입 감지 · 복귀 이동 · 종료를 모두 여기서 처리한다.
    ///
    /// 복귀를 컨트롤러가 전담하는 이유:
    /// 예전에는 패턴마다 IsBeyondLeash 검사를 각자 복제했고, 구현을 빠뜨린 적(위대한 곰, 원거리
    /// 마법사 등)은 활동 범위를 벗어나도 무한히 추격했다. 검사를 여기로 올리면 패턴 종류와 무관하게
    /// 같은 규칙이 적용된다.
    /// </summary>
    /// <returns>복귀 절차가 이번 프레임을 소비했으면 true. 호출부는 패턴 Tick을 건너뛴다.</returns>
    private bool TickReturnToSpawn()
    {
        // 추격 중 활동 범위를 벗어나면 어그로를 풀고 복귀로 보낸다 (어그로가 만땅이어도 이탈이 우선).
        // 검사를 Chase로 한정하는 이유: Attack 도중 상태를 바꾸면 히트박스가 켜진 채로 이동이
        // 시작될 수 있다. 대상을 놓치면 패턴이 알아서 Chase로 내려오므로 그 다음 프레임에 걸린다.
        if (CurrentState == EnemyState.Chase && IsBeyondLeash())
        {
            ResetAggro();
            ForceStateChange(EnemyState.Return);
            return true;
        }

        if (!EnemyStateAuthority.IsReturning(CurrentState)) return false;

        // 복귀 도중 다시 인지되면 추격으로 되돌린다 - 눈앞에 플레이어가 있는데 집으로 걸어가면 안 된다.
        // 단, 활동 범위 안으로 들어온 뒤에만 허용한다. 범위 밖에서 허용하면 경계에 서 있는 플레이어를
        // 계속 인지해 Chase와 Return이 매 프레임 뒤집히고, 이동 속도와 애니메이션이 깜빡인다.
        if (!IsBeyondLeash() && Aggro >= _aggroChaseThreshold)
        {
            ForceStateChange(EnemyState.Chase);
            return false; // 이번 프레임부터 패턴이 추격을 이어받는다.
        }

        MoveTo(_spawnPosition);

        float distanceToSpawn = EnemySensorUtility.HorizontalDistance(transform.position, _spawnPosition);
        if (distanceToSpawn > _returnArrivalThreshold) return true;

        // 도착. 잔여 어그로까지 털어야 ReleaseToAggroState가 Investigate로 새지 않는다.
        ResetAggro();
        ReleaseToAggroState();
        return true;
    }


    /// <summary>
    /// 스폰으로 복귀해 제자리를 지키는 중이면, 배치 시점에 바라보던 각도로 서서히 되돌린다.
    ///
    /// 복귀 이동은 목적지만 맞출 뿐 방향은 마지막으로 걸어온 각도 그대로 남는다. 배치할 때 정해둔
    /// 시선(통로를 바라보게 세운다거나 벽을 등지게 세운다거나)이 전투 한 번에 영영 틀어지므로,
    /// 도착한 뒤 원래 각도로 되돌려 배치 의도를 지킨다.
    ///
    /// 순찰 지점을 지정한 적은 대상이 아니다 - 그쪽은 경로를 도는 것이 제자리라, 특정 각도로
    /// 고정할 이유가 없고 고정하면 순찰 방향과 싸운다.
    /// Investigate도 제외한다 - 두리번거리는 연출이 스스로 회전을 쥐고 있다.
    /// </summary>
    private void RestoreSpawnFacing()
    {
        if (CurrentState != EnemyState.Idle && CurrentState != EnemyState.Patrol) return;
        if (HasPatrolPoints) return;
        if (IsAwayFromSpawn()) return;

        // 이동 중에는 NavMeshAgent가 진행 방향으로 회전을 쥐고 있다. 여기서 끼어들면 서로 밀어낸다.
        if (_agent.velocity.sqrMagnitude > StationarySpeedThreshold * StationarySpeedThreshold) return;

        transform.rotation = Quaternion.RotateTowards(
            transform.rotation, _spawnRotation, _agent.angularSpeed * Time.deltaTime);
    }


    /// <summary>
    /// 스폰 위치에서 복귀가 필요할 만큼 떨어져 있는지. 복귀 도착 판정과 같은 임계값을 쓴다.
    /// </summary>
    private bool IsAwayFromSpawn()
    {
        return EnemySensorUtility.HorizontalDistance(transform.position, _spawnPosition) > _returnArrivalThreshold;
    }


    private void OnDestroy()
    {
        if (_actor != null)
        {
            _actor.OnAttackReleasePoint -= HandleAttackReleasePoint;
            _actor.OnHitBoxWindowOpened -= HandleHitBoxWindowOpened;
            _actor.OnHitBoxWindowClosed -= HandleHitBoxWindowClosed;
        }

        if (_combatVitals == null) return;
        _combatVitals.OnDamaged -= HandleDamaged;
        _combatVitals.OnStaggered -= HandleStaggered;
        _combatVitals.OnCritical -= HandleCritical;
        _combatVitals.OnDied -= HandleDied;
    }


    #endregion


    /// <summary>
    /// 풀 재사용 시 게임플레이 상태를 초기화하고 스폰위치를 재주입한다.
    /// 타겟은 더 이상 외부 주입이 아니라 레이어 스캔으로 런타임에 결정되므로,
    /// playerTarget 파라미터는 받지 않고 다중 타겟 테이블만 비운다.
    /// 다중 타겟 지원 - 단일 playerTarget 주입 제거, 어그로 테이블/후보 캐시 초기화로 변경
    /// </summary>
    public void ResetForSpawn(Vector3 spawnPosition, EnemyData data, IEnemyPattern pattern)
    {
        EnsureComponentsCached(); // Enemy.OnEnable이 이 컨트롤러의 Awake보다 먼저 실행될 수 있으므로 여기서도 보장한다.
        ApplyStats(data);
        ConfigureAggroSystem();      // ApplyStats 이후 - 시트에서 바뀐 감지 사거리 등이 반영돼야 한다.

        _spawnPosition = spawnPosition;
        // 스포너가 위치와 함께 각도까지 잡아둔 상태이므로 지금의 회전을 그대로 배치 각도로 삼는다.
        _spawnRotation = transform.rotation;
        BuildPatrolRoute();          // 스폰 기준으로 순찰 경로/인덱스/방향 재구성

        ResetAggro();                // 어그로 테이블 + 마지막 위치 + 후보 캐시 + 현재 타겟 전부 초기화
        _grabCooldownTimer = 0f;
        _pendingProjectilePrefab = null;
        _pendingMuzzle = null;
        _pendingPooledFireCallback = null;

        // 풀 반납(SetActive(false))은 코루틴을 죽이지만 이 참조는 남는다. 비워주지 않으면
        // 재스폰된 적이 IsAttacking == true로 굳어, 넉백 리액션과 패턴 판단이 계속 어긋난다.
        _hitboxRoutine = null;

        // 후퇴도 같은 이유로 비운다. 코루틴이 끝까지 못 갔으면 자동 회전 복구도 실행되지 않았으므로,
        // 참조만 지우지 말고 SetAutoFacing(true)까지 직접 되돌려 놓는다.
        _retreatRoutine = null;
        SetAutoFacing(true);

        _staggerTimer = 0f;
        _investigateTimer = 0f;
        // 순찰 대기 타이머는 BuildPatrolRoute()가 경로를 다시 세우면서 함께 초기화한다.
        if (_combatVitals != null)
            _combatVitals.SetCriticalWindowOpen(false); // 풀 재사용 시 이전 스태거 상태의 잔여 플래그 방지. (null 방어: 누락은 Awake가 이미 알림)
        _isBackExecutionDeath = false;
        _isFrontExecutionDeath = false;
        _isInCriticalReaction = false;
        _isKnockedBack = false;

        // 수정자: 상후 [풀 재사용 초기화에 / 잠금이 켜진 채로 반납되면 재스폰된 적이 영영 안 움직이므로 / 회복 플래그와 코루틴 참조도 함께 초기화]
        _isRecoveringFromStagger = false;
        _staggerRecoveryRoutine = null;

        UseWalkSpeed();
        _pattern = pattern;    // 패턴 초기화

        // TransitionTo는 동일 상태 재진입을 무시하므로, 리셋에서는 값을 직접 되돌리고 진입 훅을 부른다
        // (풀에서 꺼낸 적이 이미 Idle이어도 정지/속도 초기화는 반드시 다시 걸려야 한다).
        CurrentState = EnemyState.Idle;
        OnStateEntered(EnemyState.Idle);
    }


    private void ApplyStats(EnemyData data)
    {
        if (data == null) return; // 씬 배치 + id 미지정 적은 인스펙터 값 그대로 (안전 폴백)

        _moveSpeed = data.moveSpeed;
        _detectionRange = data.detectRange;
        // data.attackCooldown은 이제 컨트롤러가 쓰지 않는다 - 공격 간격은 각 패턴이 자체 타이머로 관리한다.
        _staggerRecoveryTime = data.poiseRecoveryTime;
    }


    /// <summary>
    /// 순찰 튜닝값을 주입하고 스폰 위치 기준으로 경로를 재구성한다.
    /// (ApplyStats로 값이 바뀔 수 있으므로 스폰마다 Configure를 함께 부른다.)
    /// </summary>
    private void BuildPatrolRoute()
    {
        _patrol.Configure(new EnemyPatrolRoute.Config
        {
            Mode = _patrolMode,
            WaitTime = _patrolWaitTime,
            ArrivalThreshold = _patrolArrivalThreshold,
            LeashRange = _leashRange,
        });

        _patrol.Build(_spawnPosition, _patrolPoints);
    }


    /// <summary>
    /// 순찰 지점을 밖에서 지정하고 경로를 다시 세운다. 씬에 배치한 적이 아니라 런타임에 스폰되는 적을 위한 통로다
    /// (프리팹 인스펙터로는 씬 트랜스폼을 가리킬 수 없다). Enemy.ApplyPatrolPoints가 부른다.
    ///
    /// 재구성이 필요한 이유: Instantiate 시점에 이미 OnEnable -> ResetAll -> ResetForSpawn이 지나가면서
    /// 빈 지점으로 경로가 한 번 세워진다. 지점만 갈아끼우고 끝내면 그 빈 경로가 그대로 남는다.
    /// 스폰 위치와 순찰 방식은 건드리지 않으므로, 재구성 비용은 지점 목록을 다시 훑는 정도다.
    /// </summary>
    /// <param name="patrolPoints">순찰 지점들. null이거나 비어 있으면 스폰 위치를 지키는 순찰이 된다.</param>
    public void SetPatrolPoints(Transform[] patrolPoints)
    {
        _patrolPoints = patrolPoints;
        BuildPatrolRoute();
    }


    /// <summary>
    /// 적이 자신의 활동 범위(순찰 경로 주변)를 벗어났는지 판정한다.
    /// 경로상의 어느 지점(스폰 포함)으로부터든 LeashRange 이내이면 범위 안으로 본다.
    /// </summary>
    public bool IsBeyondLeash() => _patrol.IsBeyondLeash(transform.position);


    #region Pattern이 호출하는 실행 메서드

    /// <summary>
    /// 패턴의 판단에 따라 현재 상태를 변경한다. 동일 상태로의 재요청은 무시한다.
    /// 패턴 전용 창구다 - 컨트롤러의 어그로 규칙이나 외부 요인은 ForceStateChange를 쓴다.
    /// </summary>
    public void RequestStateChange(EnemyState newState)
    {
#if UNITY_EDITOR
        // 소유권 위반은 "한 프레임만 반영되고 사라지는" 형태로 나타나 재현/추적이 어렵다.
        // 동작을 막지는 않고(다른 사람의 패턴을 세우지 않는다) 에디터에서만 알린다.
        if (!EnemyStateAuthority.IsPatternRequestable(newState))
        {
            Debug.LogWarning($"[{gameObject.name}] 패턴이 일반 상태({newState})를 직접 요청했습니다. " +
                             "일반 상태는 어그로 수치가 정하므로 다음 프레임에 컨트롤러가 다시 계산해 덮어씁니다. " +
                             "패턴이 요청할 수 있는 상태는 전투 상태(Chase/Attack/Return)이며, " +
                             "전투를 끝내려면 ReleaseToAggroState()를 부르세요.", this);
        }
#endif

        TransitionTo(newState);
    }


    /// <summary>
    /// 패턴이 "전투를 끝낸다"고 선언하는 창구 (복귀 완료, 대상 상실 등).
    ///
    /// 갈 곳은 어그로 수치가 정하므로 패턴이 고르지 않는다. 어그로가 아직 높으면 그대로 Chase로
    /// 되돌아가는데, 그것도 정상이다 - 플레이어가 눈앞에 있는데 순찰로 돌아가면 안 되기 때문이다.
    /// 확실히 전투를 끝내려면 ResetAggro()를 먼저 부른다 (BasicMelee의 복귀 완료 처리 참고).
    ///
    /// 전투 상태에서는 컨트롤러가 어그로가 식기 전까지 상태에 손대지 않으므로, 스폰 지점 도착처럼
    /// 어그로와 무관하게 전투를 끝내야 하는 순간에는 이 호출이 반드시 필요하다.
    /// </summary>
    public void ReleaseToAggroState() => ForceStateChange(ResolveAggroState());


    /// <summary>
    /// 컨트롤러의 어그로 규칙이나 외부 요인(데미지 시스템)이 상태를 강제 전이할 때 쓴다.
    /// 소유권 검사를 거치지 않는다 - 이쪽이 그 소유자이기 때문이다.
    /// </summary>
    private void ForceStateChange(EnemyState newState) => TransitionTo(newState);


    /// <summary>
    /// 상태 전이의 단일 통로. CurrentState를 먼저 커밋한 뒤에 진입 훅을 부른다 -
    /// 진입 훅이 패턴에 제어를 넘기는 경우(OnStateEntered(Stagger) -> IEnemyPattern.OnStaggered)가
    /// 있어서, 순서가 반대면 패턴이 아직 이전 값인 CurrentState를 읽게 된다.
    /// </summary>
    private void TransitionTo(EnemyState newState)
    {
        if (CurrentState == newState) return;

        CurrentState = newState;
        OnStateEntered(newState);
    }


    /// <summary>
    /// 지정한 목적지로 NavMeshAgent를 이동시킨다 (Chase, Return 등에서 패턴이 호출).
    /// 진행 중인 후퇴가 있으면 취소된다 - 새 이동 지시가 들어온 이상 후퇴는 끝난 것으로 본다.
    /// </summary>
    public void MoveTo(Vector3 destination)
    {
        CancelRetreat();
        SetDestinationInternal(destination);
    }


    /// <summary>
    /// 이동을 멈춘다 (Attack, Idle 등에서 패턴이 호출).
    /// MoveTo와 같은 이유로 진행 중인 후퇴를 취소한다.
    /// </summary>
    public void StopMoving()
    {
        CancelRetreat();
        StopInternal();
    }


    /// <summary>후퇴 취소를 거치지 않는 실제 이동 지시. 후퇴 코루틴 자신이 쓴다.</summary>
    private void SetDestinationInternal(Vector3 destination)
    {
        if (_agent.isStopped) _agent.isStopped = false;
        _agent.SetDestination(destination);
    }


    /// <summary>후퇴 취소를 거치지 않는 실제 정지 지시.</summary>
    private void StopInternal()
    {
        // 수정자: 상후 [정지 지시 진입부에 / NavMesh 밖에서 isStopped·ResetPath를 만지면 에러 로그가 나므로 / isOnNavMesh 가드를 추가]
        if (!_agent.isOnNavMesh) return;

        if (!_agent.isStopped) _agent.isStopped = true;

        // 수정자: 상후 [정지 지시를 / isStopped만으로는 직전 속도가 acceleration으로 감속하며 그대로 미끄러지므로 / 경로와 잔여 속도까지 함께 비우도록]
        if (_agent.hasPath) _agent.ResetPath();
        _agent.velocity = Vector3.zero;
    }

    #endregion


    #region 후퇴 (패턴이 호출하는 이동 동작)

    private Coroutine _retreatRoutine;

    /// <summary>지금 후퇴 이동이 진행 중인지. 패턴이 "후퇴가 끝났는지"를 보고 다음 행동을 정하는 데 쓴다.</summary>
    public bool IsRetreating => _retreatRoutine != null;


    /// <summary>
    /// 타겟 반대 방향으로 지정 거리만큼 물러난다 (콤보 종료 후 간격 벌리기, 페이즈 전환 등).
    ///
    /// PerformAttack과 같은 성격의 "동작 실행"이다 - 상태를 바꾸지 않으므로, 후퇴가 끝난 뒤
    /// 무엇을 할지는 패턴이 IsRetreating을 보고 스스로 정한다. 후퇴하는 동안에도 패턴의 Tick은
    /// 계속 돌기 때문에, 그 사이 플레이어가 도망가면 패턴이 즉시 알아채고 추격으로 바꿀 수 있다.
    /// (예전에는 패턴이 후퇴를 자체 타이머로 굴려서, 후퇴가 끝날 때까지 시야/사거리 검사가 멈췄다.)
    ///
    /// 후퇴 중에는 이동 방향이 아니라 타겟을 계속 바라보도록 자동 회전을 끄고 직접 제어한다.
    /// 그 복구(SetAutoFacing(true))는 중단 경로를 포함해 전부 이 컨트롤러가 책임진다.
    /// </summary>
    /// <param name="distance">물러날 거리(m).</param>
    /// <param name="duration">후퇴 이동에 쓸 시간(초). 이 시간이 지나면 멈춘다.</param>
    /// <returns>후퇴를 시작했으면 true. 타겟이 없으면 false를 반환하니 패턴이 다른 행동을 고르면 된다.</returns>
    public bool PerformRetreat(float distance, float duration)
    {
        Transform target = CurrentTarget;
        if (target == null) return false;

        Vector3 awayFromTarget = transform.position - target.position;
        awayFromTarget.y = 0f;
        awayFromTarget = awayFromTarget.sqrMagnitude > 0.0001f
            ? awayFromTarget.normalized
            : -transform.forward; // 완전히 겹쳐 있으면 방향을 못 구하므로 등 뒤로.

        CancelRetreat();
        _retreatRoutine = StartCoroutine(Co_Retreat(transform.position + awayFromTarget * distance, duration, target));
        return true;
    }


    /// <summary>
    /// 진행 중인 후퇴를 즉시 끝낸다. 자동 회전을 반드시 되돌려 놓는다 -
    /// 이게 남아 있으면 이후 모든 이동에서 적이 진행 방향을 보지 않는다.
    /// 후퇴가 없을 때 불러도 안전하다(멱등).
    /// </summary>
    public void CancelRetreat()
    {
        if (_retreatRoutine == null) return;

        StopCoroutine(_retreatRoutine);
        _retreatRoutine = null;
        SetAutoFacing(true);
    }


    /// <summary>
    /// 후퇴 이동 본체. 목적지는 시작 시점에 한 번만 정하고 매 프레임 다시 찍지 않는다
    /// (고정 목적지에 SetDestination을 반복하면 NavMesh 경로를 매 프레임 다시 계산한다).
    /// 대신 매 프레임 하는 일은 타겟을 계속 바라보는 것뿐이다.
    /// </summary>
    private IEnumerator Co_Retreat(Vector3 destination, float duration, Transform target)
    {
        SetAutoFacing(false); // 이동 방향(뒤)이 아니라 타겟을 보도록 직접 제어한다.
        SetDestinationInternal(destination);

        float elapsed = 0f;
        while (elapsed < duration)
        {
            if (target != null) FaceTarget(target.position);
            elapsed += Time.deltaTime;
            yield return null;
        }

        StopInternal();
        SetAutoFacing(true);
        _retreatRoutine = null;
    }

    #endregion


    // 2인 이상 협동 고려 - 단일 _aggro(float)를 플레이어별 Dictionary로 전면 변경
    #region 어그로 (플레이어별 개별 게이지)

    public float AggroRange => _aggroRange;
    public float AggroMax => _aggroMax;
    public float AggroChaseThreshold => _aggroChaseThreshold;
    public float AggroApproachThreshold => _aggroApproachThreshold;
    public bool IsAggroFull => Aggro >= _aggroMax;

    /// <summary>
    /// 일반 상태와 전투 상태 사이를 오가는 판단. 전투 안에서의 전환(Chase/Attack)은 전부 패턴 몫이다.
    ///
    /// - 일반 중: 어그로 단계에 맞춰 Idle/Patrol/Investigate를 오가고, ChaseThreshold를 넘으면 전투 개시.
    /// - 전투 중: 아무것도 하지 않는다. 단 어그로가 ApproachThreshold 밑으로 식으면 회수한다.
    /// - 복귀 중: 아무것도 하지 않는다. Return은 IsCombat이 아니므로 아래 회수 검사에 걸리지 않는다.
    ///           복귀 절차는 TickReturnToSpawn이 전담한다.
    ///
    /// 경계가 풀렸을 때 제자리에 남지 않고 스폰으로 돌아가는 것은 순찰 경로가 담당한다.
    /// 경로는 스폰 위치를 첫 지점으로 갖고, 순찰 지점을 지정하지 않은 적은 그 한 점만 가진 경로가 된다.
    /// 즉 "지정된 순찰 지점이 없는 적"은 스폰을 지키는 순찰을 하는 것으로 다룬다 (ResolveAggroState 참고).
    ///
    /// 진입 임계치(70)와 이탈 임계치(30)가 다른 것이 전투 모드의 히스테리시스다 -
    /// 콤보 도중 어그로가 잠깐 흔들렸다고 패턴을 끌어내면 모션이 끊긴다.
    /// </summary>
    private void ApplyEngagementTransition()
    {
        if (EnemyStateAuthority.IsPassive(CurrentState))
        {
            EnemyState desired = ResolveAggroState();
            if (desired != CurrentState) ForceStateChange(desired);
            return;
        }

        if (!EnemyStateAuthority.IsCombat(CurrentState)) return; // Return은 TickReturnToSpawn, Stagger/Dead는 외부 소관.

        // 전투 이탈: 어그로가 충분히 식었으면 컨트롤러가 회수해 평상시로 되돌린다.
        if (Aggro < _aggroApproachThreshold) ReleaseToAggroState();
    }


    /// <summary>
    /// 외부(예: 플레이어의 백스탭 유효성 판정)가 특정 대상에 대한 이 적의 어그로 수치를 조회할 때 쓴다.
    /// 상자/항아리 등에는 이 개념이 없어 IPoiseBreakable에는 넣지 않고, EnemyController에만 둔다.
    /// </summary>
    public float GetAggroTowards(Transform observer) => _aggro.AggroOf(observer);


    /// <summary>특정 대상의 어그로를 즉시 최대치로 만든다 (직접 피격, 시야 포착 시).</summary>
    public void SetAggroMax(Transform target) => _aggro.SetAggroMax(target);


    /// <summary>특정 대상의 어그로를 일정량 더한다 (상한 AggroMax). 음수면 감소.</summary>
    public void AddAggro(Transform target, float amount) => _aggro.AddAggro(target, amount);


    /// <summary>모든 대상의 어그로/인지 정보를 초기화한다 (Leash 이탈로 Return 완료했을 때, 풀 재사용 시).</summary>
    public void ResetAggro() => _aggro.Reset();

    #endregion


    // 후보 스캔/어그로 갱신/타겟 선정의 실제 로직은 EnemyAggroSystem에 있다.
    // 컨트롤러는 매 프레임 튜닝값과 자기 위치만 넘기고 결과를 받아 쓴다.
    #region 다중 타겟

    /// <summary>
    /// 인스펙터/시트의 어그로 튜닝값을 어그로 시스템에 밀어넣는다.
    /// 스폰마다(ApplyStats 이후) 호출해 데이터가 바뀐 값이 반영되게 한다.
    /// </summary>
    private void ConfigureAggroSystem()
    {
        _aggro.Configure(new EnemyAggroSystem.Config
        {
            PlayerLayerMask = _playerLayerMask,
            ScanInterval = _targetScanInterval,
            MaxCandidates = _maxCandidates,
            RetargetMargin = _retargetAggroMargin,

            Range = _aggroRange,
            Max = _aggroMax,
            ChaseThreshold = _aggroChaseThreshold,
            ApproachThreshold = _aggroApproachThreshold,

            DecayOutside = _aggroDecayOutside,
            DecayInside = _aggroDecayInside,
            RunAccumulateRate = _aggroRunAccumulateRate,

            DetectionRange = _detectionRange,
            DetectionAngle = _detectionAngle,
        });

        // 어그로 대상을 활동 구역 안으로 제한한다. 구역을 벗어난 대상은 후보에서 빠지므로
        // 적이 애초에 구역 밖까지 쫓아가지 않는다 (TickReturnToSpawn은 이미 벗어난 뒤의 회수 장치다).
        _aggro.SetActivityZoneTest(_patrol.IsBeyondLeash);
    }


    /// <summary>이번 프레임의 자기 위치/방향을 어그로 시스템이 쓸 형태로 묶는다.</summary>
    private EnemyAggroSystem.SensorFrame BuildSensorFrame()
    {
        return new EnemyAggroSystem.SensorFrame
        {
            SelfPosition = transform.position,
            MeasureOrigin = MeasureOrigin,
            Forward = transform.forward,
            DeltaTime = Time.deltaTime,
        };
    }


    #endregion


    /// <summary>
    /// 플레이어의 행동을 통지받아 어그로 시스템에 넘긴다. 행동 종류별 가중치는 이 적의 설정값이므로
    /// 여기서 고르고, "범위 안인지 / 위치를 기억할지"의 판단은 어그로 시스템이 맡는다.
    /// 이미 죽은 적은 통지를 무시한다 - 시체가 어그로를 쌓아둘 이유가 없다.
    /// </summary>
    private void HandlePlayerAction(Transform actor, Vector3 position, PlayerActionType action)
    {
        if (CurrentState == EnemyState.Dead) return;

        float weight = ResolveActionAggroWeight(action);
        if (weight <= 0f) return;

        _aggro.NotifyAction(actor, position, weight, transform.position);
    }


    /// <summary>플레이어 단발 행동에 매길 어그로 가중치. 통지를 무시할 행동이면 0.</summary>
    private float ResolveActionAggroWeight(PlayerActionType action)
    {
        switch (action)
        {
            case PlayerActionType.LightAttack: return _aggroLightAttackWeight;
            case PlayerActionType.HeavyAttack: return _aggroHeavyAttackWeight;
            case PlayerActionType.Roll: return _aggroRollWeight;
            // Run(달리기 지속)은 어그로 시스템이 매 프레임 MoveState로 누적하므로 여기서 처리하지 않는다.
            default: return 0f;
        }
    }


    /// <summary>조사(Investigate) 상태 진입 시 두리번거림 타이머를 초기화한다.</summary>
    public void ResetInvestigate()
    {
        _investigateTimer = 0f;
    }


    /// <summary>
    /// 조사 위치 도착 후 두리번거림을 진행한다. 타이머를 누적하고, 지정 시간을 넘으면 true(조사 완료)를 반환한다.
    /// 패턴이 "도착했다"고 판단한 동안 매 틱 호출한다.
    /// </summary>
    public bool TickInvestigateLookAround()
    {
        _investigateTimer += Time.deltaTime;
        return _investigateTimer >= _investigateLookAroundTime;
    }


    /// <summary>특정 대상이 마지막으로 인지된 위치를 기록한다 (피격/행동 통지/시야 포착 시).</summary>
    public void SetLastKnownPosition(Transform target, Vector3 position) => _aggro.SetLastKnownPosition(target, position);


    /// <summary>
    /// 현재 어그로 수치에 따라 가야 할 상태를 결정해 반환한다 (모든 적 공통 규칙).
    /// "언제 상태가 바뀌나"는 이 공통 규칙이 정하고, "그 상태에서 무엇을 하나"는 패턴이 담당한다.
    ///
    /// 판단 기준으로 HasPatrolPoints(인스펙터에 지정된 지점)가 아니라 경로 보유 여부를 넘기는 이유:
    /// 순찰 경로는 스폰 위치를 첫 지점으로 갖는다. 지점을 하나도 지정하지 않은 적도 스폰 한 점짜리
    /// 경로를 갖게 되므로, 경계가 풀리면 Idle로 멈춰 서는 대신 Patrol로 스폰까지 걸어 돌아간다.
    /// (예전에는 지정된 지점이 없으면 Idle이 되어, 대상을 놓친 자리에 그대로 서 있었다.)
    /// </summary>
    public EnemyState ResolveAggroState() => _aggro.ResolveState(_patrol.HasRoute);


    /// <summary>
    /// 매 프레임 다중 타겟 어그로 파이프라인을 처리한다 (패턴 판단과 무관하게 컨트롤러가 직접 갱신).
    /// 전투 중(Attack)에는 타겟 교체를 잠근다 - 콤보/후퇴 도중에 대상이 바뀌면 모션이 엉킨다.
    /// </summary>
    private void TickAggro()
    {
        _aggro.Tick(BuildSensorFrame(), isRetargetLocked: CurrentState == EnemyState.Attack);
    }


    /// <summary>
    /// 순찰 한 스텝을 진행한다 (패턴이 Patrol 상태에서 매 틱 호출).
    /// "어디로 갈지"의 판단은 EnemyPatrolRoute가 하고, 여기서는 그 결과를 이동 명령으로 옮기기만 한다.
    /// </summary>
    public void TickPatrol()
    {
        EnemyPatrolRoute.PatrolStep step = _patrol.Tick(transform.position, Time.deltaTime, out Vector3 destination);

        switch (step)
        {
            case EnemyPatrolRoute.PatrolStep.MoveTo:
                MoveTo(destination);
                break;

            case EnemyPatrolRoute.PatrolStep.Stop:
                StopMoving();
                break;

                // Hold: 경로가 없거나 도착 후 대기 중 - 이동 명령을 새로 내리지 않는다.
        }
    }


    /// <summary>순찰 상태에 갓 진입했을 때 호출해 대기 타이머를 초기화한다 (진행 인덱스/방향은 유지).</summary>
    public void ResetPatrol() => _patrol.ResetWait();


    /// <summary>타깃 방향으로 회전시킨다 (공격 중 정면 유지 등에서 패턴이 호출).</summary>
    public void FaceTarget(Vector3 targetPosition)
    {
        Vector3 direction = targetPosition - transform.position;
        direction.y = 0f;
        if (direction.sqrMagnitude < 0.0001f) return;
        transform.rotation = Quaternion.LookRotation(direction);
    }


    /// <summary>
    /// NavMeshAgent의 자동 회전(이동 방향을 보는 것)을 켜고 끈다.
    /// 후퇴처럼 "이동 방향과 무관하게 특정 방향을 봐야 하는" 구간에서 false로 두고 FaceTarget()으로 직접 제어한다.
    /// </summary>
    public void SetAutoFacing(bool enabled)
    {
        _agent.updateRotation = enabled;
    }


    /// <summary>
    /// 지정한 인덱스의 공격을 즉시 실행한다 (항상 true).
    /// 공격 간격(쿨타임)은 컨트롤러가 아니라 각 패턴이 자체 타이머로 관리한다 - 여기서는 게이팅하지 않는다.
    /// 반환값은 기존 호출부 호환을 위해 남겨둔 것이다.
    /// </summary>
    public bool PerformAttack(int attackIndex)
    {
        Util.Log(_pattern);

        // 공격 간격(쿨타임)은 패턴이 자체 타이머로 관리한다 - 컨트롤러는 명령받은 즉시 실행만 한다.
        _actor.SetRootMotion(true); // 공격 모션 동안 루트모션으로 이동 제어 (전진/제자리 모두 대응).
        _actor.PlayAttack(attackIndex);
        if (_hitboxRoutine != null) StopCoroutine(_hitboxRoutine);
        _hitboxRoutine = StartCoroutine(Co_ActivateHitboxForCurrentClip());
        Util.Log($"적 공격 {attackIndex}");
        return true;
    }


    /// <summary>
    /// 지정한 인덱스의 공격을 즉시 실행하되, 등록된 히트박스 중 hitboxIndex 하나만 활성화한다.
    /// 부위별로 히트박스가 나뉜 적(예: 좌/우/물기)이 콤보마다 특정 부위만 판정에 참여시켜야 할 때 사용한다.
    /// </summary>
    /// <param name="attackIndex">재생할 공격 애니메이션 인덱스.</param>
    /// <param name="hitboxIndex">_weaponHitboxes 배열에서 활성화할 히트박스 인덱스.</param>
    /// <returns>반환값은 기존 호출부 호환을 위해 남겨둔 것이다.</returns>
    public bool PerformAttack(int attackIndex, int hitboxIndex)
    {
        Util.Log(_pattern);

        _actor.SetRootMotion(true);
        _actor.PlayAttack(attackIndex);
        if (_hitboxRoutine != null) StopCoroutine(_hitboxRoutine);
        _hitboxRoutine = StartCoroutine(Co_ActivateHitboxForCurrentClip(hitboxIndex));
        Util.Log($"적 공격 {attackIndex} (히트박스 {hitboxIndex})");
        return true;
    }


    /// <summary>
    /// 강공격을 즉시 실행한다 (쿨타임 게이팅 없음 - 간격은 패턴이 관리).
    /// 지금은 약공과 동일하게 클립 길이 기반으로 히트박스를 켠다 - 강공 특유의 예열/후딜을 다르게 주고 싶으면
    /// 이 메서드 안의 타이밍만 손보면 된다 (데미지 계산기 완성 전까지는 별도 데이터 구조 없이 이 정도로 유지).
    /// </summary>
    public bool PerformHeavyAttack()
    {
        Util.Log(_pattern);

        // 쿨타임은 패턴이 자체 관리 - 컨트롤러는 즉시 실행만.
        _actor.SetRootMotion(true);
        _actor.PlayHeavyAttack();
        if (_hitboxRoutine != null) StopCoroutine(_hitboxRoutine);
        _hitboxRoutine = StartCoroutine(Co_ActivateHitboxForCurrentClip(isHeavyAttack: true));
        Util.Log("적 강공격");
        return true;
    }


    /// <summary>지정한 인덱스의 강공격 변형을 즉시 실행한다 (전체 히트박스 활성화).</summary>
    /// <param name="attackIndex">재생할 강공격 변형 애니메이션 인덱스.</param>
    /// <returns>반환값은 기존 호출부 호환을 위해 남겨둔 것이다.</returns>
    public bool PerformHeavyAttack(int attackIndex)
    {
        Util.Log(_pattern);

        _actor.SetRootMotion(true);
        _actor.PlayHeavyAttack(attackIndex);
        if (_hitboxRoutine != null) StopCoroutine(_hitboxRoutine);
        _hitboxRoutine = StartCoroutine(Co_ActivateHitboxForCurrentClip(isHeavyAttack: true));
        Util.Log($"적 강공격 {attackIndex}");
        return true;
    }


    /// <summary>지정한 인덱스의 강공격 변형을 즉시 실행하되, 등록된 히트박스 중 hitboxIndex 하나만 활성화한다.</summary>
    /// <param name="attackIndex">재생할 강공격 변형 애니메이션 인덱스.</param>
    /// <param name="hitboxIndex">_weaponHitboxes 배열에서 활성화할 히트박스 인덱스.</param>
    /// <returns>반환값은 기존 호출부 호환을 위해 남겨둔 것이다.</returns>
    public bool PerformHeavyAttack(int attackIndex, int hitboxIndex)
    {
        Util.Log(_pattern);

        _actor.SetRootMotion(true);
        _actor.PlayHeavyAttack(attackIndex);
        if (_hitboxRoutine != null) StopCoroutine(_hitboxRoutine);
        _hitboxRoutine = StartCoroutine(Co_ActivateHitboxForCurrentClip(hitboxIndex, isHeavyAttack: true));
        Util.Log($"적 강공격 {attackIndex} (히트박스 {hitboxIndex})");
        return true;
    }


    /// <summary>
    /// 특수기 1을 실행한다. 어떤 동작인지(투사체/버프/돌진 등)는 적 종류별로 정해질 자리라,
    /// 지금은 약공/강공과 같은 근접 히트박스 방식으로 최소 동작만 잡아뒀다. 투사체 등으로 바꾸려면
    /// 이 메서드 내부(히트박스 활성화 부분)만 교체하면 된다.
    /// </summary>
    public bool PerformSpecialAttack1()
    {
        // 쿨타임은 패턴이 자체 관리 - 컨트롤러는 즉시 실행만.
        _actor.SetRootMotion(true);
        _actor.PlaySpecialAttack1();
        if (_hitboxRoutine != null) StopCoroutine(_hitboxRoutine);
        _hitboxRoutine = StartCoroutine(Co_ActivateHitboxForCurrentClip());
        Util.Log("적 특수기1");
        return true;
    }


    // 수정자: 상후 [목적지를 받는 특수기1 오버로드를 / 전뢰돌진이 플레이어를 지나쳐 뒤에 멈춰야 하는데 돌진 거리가 클립 루트모션에 박혀 있어 코드로 정할 수 없어서 / 루트모션 배율로 거리만 맞추는 버전으로 추가]
    /// <summary>
    /// 지정한 지점에 멈추도록 이동 거리를 맞춰 특수기 1을 실행한다.
    ///
    /// 조절하는 것은 거리뿐이고 방향은 클립의 전진 방향(지금 바라보는 쪽) 그대로다.
    /// 그래서 호출 전에 FaceTarget 등으로 목표 쪽을 보게 만들어 두어야 한다.
    /// _specialAttack1DashDistance가 0이면 배율을 건드리지 않고 기본 특수기1과 똑같이 동작한다.
    /// </summary>
    /// <param name="destination">돌진이 끝났을 때 서 있어야 할 지점.</param>
    /// <param name="minScale">허용할 최소 배율. 너무 낮으면 제자리에서 밀리듯 보인다.</param>
    /// <param name="maxScale">허용할 최대 배율. 너무 높으면 미끄러지듯 보인다.</param>
    /// <returns>실행했으면 true.</returns>
    public bool PerformSpecialAttack1(Vector3 destination, float minScale, float maxScale)
    {
        if (_specialAttack1DashDistance > 0f)
        {
            float desiredDistance = EnemySensorUtility.HorizontalDistance(transform.position, destination);
            float rawCycles = desiredDistance / _specialAttack1DashDistance;

            // 수정자: 상후 [거리를 배율로만 맞추던 것을 / 클립 한 사이클(2.2m)로는 돌진 사거리(6~9m)를 덮지 못하는데 배율만 키우면 발이 미끄러져서 / 사이클을 늘려 거리를 채우고 우수리만 배율로 맞추도록 변경]
            // 배율 상한 안에서 가능한 한 적은 사이클을 쓴다 - 사이클이 늘수록 돌진이 길어지기 때문.
            // 수정자: 상후 [사이클 수에 상한을 / 사거리 설정이 잘못되면 사이클이 무한정 늘어 몇 초짜리 돌진이 나올 수 있어서 / 상한 상수로 묶음]
            _specialAttack1DashCycles = Mathf.Clamp(Mathf.CeilToInt(rawCycles / maxScale), 1, MaxDashCycles);
            float scale = Mathf.Clamp(rawCycles / _specialAttack1DashCycles, minScale, maxScale);

            // 배율은 반드시 PerformSpecialAttack1()보다 먼저 정해야 한다 - 그 안의 SetRootMotion(true)가 켜지기 전에 값이 서 있어야 한다.
            _actor.SetRootMotionScale(scale);
            _actor.SetDashHold(_specialAttack1DashCycles > 1); // 한 사이클이면 홀드 없이 기존과 동일하게 흘려보낸다.
        }

        // 수정자: 상후 [접근 제한 예외 지정을 / 목적지가 타깃 뒤라 접근 제한이 걸리면 타깃 앞에서 잘려 지나칠 수가 없어서 / 이번 공격 한 번만 제한을 건너뛰도록 플래그를 세움]
        // 배율을 안 쓰는 경우(_specialAttack1DashDistance가 0)에도 목적지를 받은 이상 거리는 호출부 몫이라 똑같이 제외한다.
        _skipApproachLimitOnce = true;
        _isDashing = true; // 해제는 루트모션을 끄는 두 경로(코루틴 종료 / CancelAttack)가 책임진다.

        return PerformSpecialAttack1();
    }


    /// <summary>지정한 인덱스의 특수기 1 변형을 즉시 실행한다 (전체 히트박스 활성화).</summary>
    /// <param name="attackIndex">재생할 특수기 1 변형 애니메이션 인덱스.</param>
    /// <returns>반환값은 기존 호출부 호환을 위해 남겨둔 것이다.</returns>
    public bool PerformSpecialAttack1(int attackIndex)
    {
        _actor.SetRootMotion(true);
        _actor.PlaySpecialAttack1(attackIndex);
        if (_hitboxRoutine != null) StopCoroutine(_hitboxRoutine);
        _hitboxRoutine = StartCoroutine(Co_ActivateHitboxForCurrentClip());
        Util.Log($"적 특수기1 {attackIndex}");
        return true;
    }


    /// <summary>지정한 인덱스의 특수기 1 변형을 즉시 실행하되, 등록된 히트박스 중 hitboxIndex 하나만 활성화한다.</summary>
    /// <param name="attackIndex">재생할 특수기 1 변형 애니메이션 인덱스.</param>
    /// <param name="hitboxIndex">_weaponHitboxes 배열에서 활성화할 히트박스 인덱스.</param>
    /// <returns>반환값은 기존 호출부 호환을 위해 남겨둔 것이다.</returns>
    public bool PerformSpecialAttack1(int attackIndex, int hitboxIndex)
    {
        _actor.SetRootMotion(true);
        _actor.PlaySpecialAttack1(attackIndex);
        if (_hitboxRoutine != null) StopCoroutine(_hitboxRoutine);
        _hitboxRoutine = StartCoroutine(Co_ActivateHitboxForCurrentClip(hitboxIndex));
        Util.Log($"적 특수기1 {attackIndex} (히트박스 {hitboxIndex})");
        return true;
    }


    /// <summary>특수기 2를 실행한다. PerformSpecialAttack1과 동일한 이유로 최소 동작만 잡아뒀다.</summary>
    public bool PerformSpecialAttack2()
    {
        // 쿨타임은 패턴이 자체 관리 - 컨트롤러는 즉시 실행만.
        _actor.SetRootMotion(true);
        _actor.PlaySpecialAttack2();
        if (_hitboxRoutine != null) StopCoroutine(_hitboxRoutine);
        _hitboxRoutine = StartCoroutine(Co_ActivateHitboxForCurrentClip());
        Util.Log("적 특수기2");
        return true;
    }


    /// <summary>지정한 인덱스의 특수기 2 변형을 즉시 실행한다 (전체 히트박스 활성화).</summary>
    /// <param name="attackIndex">재생할 특수기 2 변형 애니메이션 인덱스.</param>
    /// <returns>반환값은 기존 호출부 호환을 위해 남겨둔 것이다.</returns>
    public bool PerformSpecialAttack2(int attackIndex)
    {
        _actor.SetRootMotion(true);
        _actor.PlaySpecialAttack2(attackIndex);
        if (_hitboxRoutine != null) StopCoroutine(_hitboxRoutine);
        _hitboxRoutine = StartCoroutine(Co_ActivateHitboxForCurrentClip());
        Util.Log($"적 특수기2 {attackIndex}");
        return true;
    }


    /// <summary>지정한 인덱스의 특수기 2 변형을 즉시 실행하되, 등록된 히트박스 중 hitboxIndex 하나만 활성화한다.</summary>
    /// <param name="attackIndex">재생할 특수기 2 변형 애니메이션 인덱스.</param>
    /// <param name="hitboxIndex">_weaponHitboxes 배열에서 활성화할 히트박스 인덱스.</param>
    /// <returns>반환값은 기존 호출부 호환을 위해 남겨둔 것이다.</returns>
    public bool PerformSpecialAttack2(int attackIndex, int hitboxIndex)
    {
        _actor.SetRootMotion(true);
        _actor.PlaySpecialAttack2(attackIndex);
        if (_hitboxRoutine != null) StopCoroutine(_hitboxRoutine);
        _hitboxRoutine = StartCoroutine(Co_ActivateHitboxForCurrentClip(hitboxIndex));
        Util.Log($"적 특수기2 {attackIndex} (히트박스 {hitboxIndex})");
        return true;
    }

    // 수정자: 상후 [특수기3 실행 메서드를 / 특수기 슬롯을 하나 늘리면서 / PerformSpecialAttack2와 동일한 형태로 추가]
    /// <summary>특수기 3을 실행한다. PerformSpecialAttack2와 동일한 구조다.</summary>
    public bool PerformSpecialAttack3()
    {
        _actor.SetRootMotion(true);
        _actor.PlaySpecialAttack3();
        if (_hitboxRoutine != null) StopCoroutine(_hitboxRoutine);
        _hitboxRoutine = StartCoroutine(Co_ActivateHitboxForCurrentClip());
        Util.Log("적 특수기3");
        return true;
    }


    // 원거리(투척/투사체) 공격 생성 대기 정보. ArmProjectile로 예약해두면 다음 OnAttackReleasePoint에서 소비된다.
    private GameObject _pendingProjectilePrefab;
    private Transform _pendingMuzzle;

    // 오브젝트 풀 기반 투사체 전용 예약. 컨트롤러는 "언제 쏘는지"만 알고,
    // 실제 풀 Get()/방향 세팅은 패턴이 콜백 안에 캡슐화해 넘긴다.
    // ArmProjectile(프리팹 Instantiate 방식)과 동시에 쓰지 않는 게 기본 전제 - 같은 발사 프레임에 하나만 소비된다.
    private System.Action _pendingPooledFireCallback;

    /// <summary>
    /// 다음 발사 시점(Animation Event)에 실행할 콜백을 예약한다.
    /// 풀에서 꺼내는 로직과 발사 방향 계산은 패턴이 콜백 내부에서 직접 처리 - 컨트롤러는 "시점"만 보장한다.
    /// 예: controller.ArmPooledProjectile(() => FireMissile(controller)); controller.PerformSpecialAttack1();
    /// </summary>
    public void ArmPooledProjectile(System.Action fireCallback)
    {
        _pendingPooledFireCallback = fireCallback;
    }

    /// <summary>
    /// 원거리 공격 직전에 호출해 "다음 발사 시점(Animation Event)에 이 프리팹을 생성하라"고 예약한다.
    /// 패턴 사용 예: controller.ArmProjectile(_fireballPrefab); controller.PerformSpecialAttack1();
    /// 실제 이동/충돌/데미지 로직은 프리팹에 붙은 별도 스크립트 책임이다 - 컨트롤러는 생성 위치/회전만 넘긴다.
    /// muzzle을 비우면 이 오브젝트(transform) 위치에서 생성된다.
    /// </summary>
    public void ArmProjectile(GameObject projectilePrefab, Transform muzzle = null)
    {
        _pendingProjectilePrefab = projectilePrefab;
        _pendingMuzzle = muzzle;
    }


    /// <summary>
    /// EnemyActor.OnAttackReleasePoint(Animation Event)가 발동했을 때 호출된다.
    /// ArmProjectile로 예약된 프리팹이 있으면 그 시점에 정확히 생성하고 예약을 비운다.
    /// 예약이 없으면(근접 공격 클립이 이 이벤트를 안 쓰는 경우 등) 아무 일도 하지 않는다.
    /// </summary>
    private void HandleAttackReleasePoint()
    {
        // 풀링 콜백을 프리팹 Instantiate보다 우선 소비한다.
        if (_pendingPooledFireCallback != null)
        {
            System.Action callback = _pendingPooledFireCallback;
            _pendingPooledFireCallback = null; // 먼저 비우고 실행 (콜백 내부에서 재예약해도 꼬이지 않게).
            callback.Invoke();
            _actor.RaiseAttackHitBox();
            return;
        }

        if (_pendingProjectilePrefab == null) return;

        Transform muzzle = _pendingMuzzle != null ? _pendingMuzzle : transform;
        Instantiate(_pendingProjectilePrefab, muzzle.position, muzzle.rotation);

        _pendingProjectilePrefab = null;
        _pendingMuzzle = null;

        // 원거리는 근접 히트박스가 없어 Co_RunHitBoxWindow가 판정을 열지 않는다.
        // 투사체가 나가는 이 순간이 곧 판정이 나가는 시점이므로 여기서 통지한다.
        _actor.RaiseAttackHitBox();
    }


    /// <summary>등록된 히트박스를 전부 사용한다는 뜻으로 hitboxIndex 자리에 넘기는 값.</summary>
    private const int AllHitboxes = -1;

    /// <summary>목적지에 정확히 도착해야 하는 상태(순찰/조사/복귀)에서 쓰는 정지 거리(m). 간격을 두는 것은 추격뿐이다.</summary>
    private const float ExactArrivalDistance = 0f;

    /// <summary>이 속도 미만이면 사실상 정지로 본다 (m/s). 정지 중에만 스폰 각도 복원에 개입한다.</summary>
    private const float StationarySpeedThreshold = 0.05f;

    /// <summary>스테이트 전환이 끝나기를 기다리는 최대 시간(초). 전환이 끝나지 않는 이상 상황에서 무한 대기하지 않도록 둔 상한.</summary>
    private const float MaxTransitionWaitTime = 0.5f;

    /// <summary>클립 길이로 인정하는 최소값(초). 이보다 짧으면 전환이 덜 끝나 잘못 읽은 값으로 본다.</summary>
    private const float MinValidClipLength = 0.05f;

    /// <summary>클립 길이로 인정하는 최대값(초). 이보다 길면 공격 클립이 아닌 것을 읽은 것으로 본다.</summary>
    private const float MaxValidClipLength = 5f;

    /// <summary>클립 길이를 신뢰할 수 없을 때 대신 쓰는 공격 모션 길이(초).</summary>
    private const float FallbackClipLength = 0.6f;

    // 이번 공격의 판정이 도중에 끊겼는지(피격 등). 켜지면 남은 구간 동안 히트박스를 다시 열지 않는다.
    private bool _isHitBoxWindowInterrupted;

    // 이번 공격이 쓸 히트박스와 강공격 여부. 공격을 지시하는 시점에만 알 수 있어, 판정이 열릴 때 쓰려고 보관한다.
    private int _currentHitboxIndex = AllHitboxes;
    private bool _isCurrentAttackHeavy;

    // 수정자: 상후 [목적지 지정 공격의 접근 제한 예외 플래그를 / 이번 공격이 "어디까지 갈지"를 호출부가 이미 정했는지는 컨트롤러만 알 수 있어서 / 다음 한 번의 공격에만 적용되는 플래그로 추가]
    private bool _skipApproachLimitOnce;

    // 수정자: 상후 [돌진 사이클 수를 / 클립 한 바퀴로는 돌진 사거리를 못 덮어서 / 이번 공격에만 적용되는 값으로 추가]
    private int _specialAttack1DashCycles = 1;
    private bool _isDashing;
    private const float DashHoldReleaseLead = 0.15f; // 마지막 사이클의 남은 비율 - 이 시점에 홀드를 푼다.
    private const int MaxDashCycles = 6;             // 사이클 폭주 방지 상한. 패턴이 사거리로 이보다 적게 잡는 것이 정상이다.

    /// <summary>
    /// 공격 클립이 재생되는 동안 판정 구간에만 히트박스를 켠다 (등록된 히트박스 전부 사용).
    /// 공격 모션이 끝나면 루트모션을 꺼서 평상시(Agent 이동)로 되돌린다.
    /// </summary>
    private IEnumerator Co_ActivateHitboxForCurrentClip(bool isHeavyAttack = false)
    {
        return Co_RunHitBoxWindow(AllHitboxes, isHeavyAttack);
    }


    /// <summary>
    /// PerformAttack(attackIndex, hitboxIndex) 전용. 지정한 hitboxIndex 히트박스 하나만 판정 구간에 켠다.
    /// 나머지는 Co_ActivateHitboxForCurrentClip()과 동일.
    /// </summary>
    private IEnumerator Co_ActivateHitboxForCurrentClip(int hitboxIndex, bool isHeavyAttack = false)
    {
        return Co_RunHitBoxWindow(hitboxIndex, isHeavyAttack);
    }


    /// <summary>
    /// 이번 공격이 쓸 히트박스 정보를 기록하고, 공격 모션이 끝날 때까지 루트모션을 유지한다.
    /// 판정을 실제로 여닫는 것은 EnemyActor의 통지를 받는 HandleHitBoxWindowOpened/Closed다 -
    /// 구간 판단은 애니메이션 재생 위치에 달려 있어 Animator를 소유한 쪽이 봐야 정확하기 때문이다.
    /// </summary>
    /// <param name="hitboxIndex">사용할 히트박스 인덱스. AllHitboxes면 등록된 전부를 쓴다.</param>
    /// <param name="isHeavyAttack">강공격이면 true - 히트박스가 강공격 배율을 적용한다.</param>
    private IEnumerator Co_RunHitBoxWindow(int hitboxIndex, bool isHeavyAttack)
    {
        // 직전 공격의 코루틴이 판정을 연 채로 StopCoroutine된 경우, 그쪽 뒷정리 코드가 실행되지 않아
        // 히트박스가 켜진 채로 남는다. 그 상태면 이번 공격의 예비 동작 내내 판정이 살아있으므로 먼저 끈다.
        CloseHitBoxes();
        _isHitBoxWindowInterrupted = false; // 이전 공격에서 끊긴 이력은 이번 공격과 무관하다.

        // 판정 구간이 열릴 때 어느 히트박스를 어떤 배율로 켤지는 공격을 지시한 이 시점에만 알 수 있다.
        // 실제로 켜는 건 EnemyActor의 통지를 받는 HandleHitBoxWindowOpened이므로 여기 보관해 둔다.
        _currentHitboxIndex = hitboxIndex;
        _isCurrentAttackHeavy = isHeavyAttack;

        // 수정자: 상후 [일회성 플래그 소비를 / 뒤쪽에서 읽으면 그 전에 CancelAttack으로 코루틴이 끊길 때 값이 남아 다음 공격에 새어나가서 / 첫 yield 이전에 로컬로 옮겨 담도록 앞당김]
        bool skipApproachLimit = _skipApproachLimitOnce;
        int dashCycles = _specialAttack1DashCycles;
        _skipApproachLimitOnce = false;
        _specialAttack1DashCycles = 1;

        // 공격 클립의 전진량이 타깃까지의 실제 거리보다 크면 그대로 지나쳐 버린다. 접근 성분만 잘라내도록
        // 이번 공격의 대상과 최소 간격을 액터에 넘긴다. 해제는 SetRootMotion(false)가 함께 처리한다.
        // 수정자: 상후 [제한을 거는 부분을 / 목적지를 지정한 돌진까지 타깃 앞에서 잘려서 / 예외 플래그가 서 있으면 제한 대신 해제를 부르도록 분기 추가]
        if (skipApproachLimit)
        {
            _actor.ClearApproachLimit(); // 직전 공격의 제한이 남아 있을 수 있어 명시적으로 지운다.
        }
        else
        {
            _actor.SetApproachLimit(CurrentTarget, _attackStopDistance);
        }

        yield return null; // SetTrigger 직후 한 프레임은 전환이 시작조차 안 된 상태라 최소 한 프레임은 넘긴다.

        // 전환이 끝날 때까지 기다린다 - 전환 중에는 아직 직전 클립을 가리켜서 클립 길이를 잘못 읽는다.
        float transitionWaitTime = 0f;
        while (_actor.IsInTransition() && transitionWaitTime < MaxTransitionWaitTime)
        {
            transitionWaitTime += Time.deltaTime;
            yield return null;
        }

        float clipLength = _actor.GetCurrentStateLength();
        if (clipLength <= MinValidClipLength || clipLength > MaxValidClipLength) clipLength = FallbackClipLength;

        // 히트박스와 트레일은 여기서 다루지 않는다. 판정 구간은 EnemyActor가 매 프레임 재생 위치를 보고
        // 판단해 OnHitBoxWindowOpened/Closed로 알려주며, 이 컨트롤러는 그 통지를 받아 켜고 끄기만 한다.
        // 이 코루틴은 공격 모션의 길이(다음 행동 타이밍)와 루트모션 수명만 책임진다.
        // 수정자: 상후 [대기 시간을 / 돌진이 여러 사이클을 돌아야 거리가 차서 / 사이클 수만큼 기다리고 마지막 사이클이 끝나기 직전에 홀드를 풀도록 변경]
        if (dashCycles > 1)
        {
            // 홀드는 마지막 사이클이 끝나기 "직전"에 풀어야 한다. 늦게 풀면 전환 조건(AttackBlendPhase > 0.9)을
            // 놓쳐서 한 사이클을 통째로 더 돌고 나간다.
            // 수정자: 상후 [홀드 해제 시점 판단을 / 초로 세면 스테이트 전환을 기다린 시간만큼 사이클 위상이 밀려 마지막 사이클의 어디에서 풀릴지가 매번 달라지고, 전환 조건(AttackBlendPhase > 0.9)을 놓치면 한 바퀴를 더 돌아서 / 재생 위치를 직접 보고 판단하도록 변경]
            float releaseAt = dashCycles - DashHoldReleaseLead;
            float dashTimeout = clipLength * (dashCycles + 1f); // 안전장치 - 스테이트가 바뀌어 재생 위치가 안 오르면 여기서 끊는다.
            float dashElapsed = 0f;

            while (_actor.GetCurrentStateNormalizedTime() < releaseAt && dashElapsed < dashTimeout)
            {
                dashElapsed += Time.deltaTime;
                yield return null;
            }

            _actor.SetDashHold(false);
            yield return new WaitForSeconds(clipLength * DashHoldReleaseLead);
        }
        else
        {
            yield return new WaitForSeconds(clipLength);
        }

        // 공격 모션이 끝났으니 루트모션을 끄고 평상시 이동(Agent)으로 복귀.
        // (도중에 CancelAttack으로 끊기면 그쪽에서 이미 꺼지고 이 코루틴도 중단된다.)
        _actor.SetRootMotion(false);
        _isDashing = false;
        _hitboxRoutine = null;
    }


    /// <summary>
    /// EnemyActor가 판정 구간 진입을 알렸을 때. 피격으로 이번 공격의 판정이 끊겼으면 무시한다.
    /// </summary>
    private void HandleHitBoxWindowOpened()
    {
        if (_isHitBoxWindowInterrupted) return;

        OpenHitboxes(_currentHitboxIndex, _isCurrentAttackHeavy); // 히트박스가 없으면(원거리 등) 아무 것도 안 켜고 넘어간다.
        if (_weaponTrail != null) _weaponTrail.Play();
        _actor.RaiseAttackHitBox();                               // 판정이 실제로 열린 순간 = 이펙트 바인더의 OnHitBox 시점.
    }


    /// <summary>
    /// EnemyActor가 판정 구간 종료를 알렸을 때. 구간이 끝났으니 다음 공격을 위해 중단 표시도 함께 푼다.
    /// </summary>
    private void HandleHitBoxWindowClosed()
    {
        // 수정자: 상후 [잠금 해제를 / 한 구간만 지나면 풀려서 리액션 클립의 다음 구간이 다시 판정을 열어서 / 여기서 풀지 않고 다음 공격 시작(Co_RunHitBoxWindow)에서만 풀도록 제거]
        CloseHitBoxes();
    }


    /// <summary>진행 중인 공격을 즉시 중단한다 (Pattern이 회피/스태거 등으로 판단했을 때 호출).</summary>
    public void CancelAttack()
    {
        if (_hitboxRoutine != null)
        {
            StopCoroutine(_hitboxRoutine);
            _hitboxRoutine = null;
        }
        _actor.CancelAttack();
        _actor.SetRootMotion(false); // 공격 중단 -> 루트모션 끄고 평상시 이동으로.

        // 수정자: 상후 [판정 잠금을 / 취소 뒤 이어지는 스태거·사망 클립도 재생 위치만 보면 판정 구간에 걸려 쓰러진 채로 플레이어를 때려서 / 취소 시에도 잠그도록 추가]
        _isHitBoxWindowInterrupted = true;
        _isDashing = false;          // 돌진이 끊겼으니 패턴의 정면 유지 회전을 다시 허용한다.

        // 취소는 스태거/회피처럼 연출이 뚝 끊겨야 하는 상황이라, 페이드아웃 없이 트레일을 즉시 지운다.
        if (_weaponTrail != null) _weaponTrail.StopImmediate();
        CloseHitBoxes();

        // 취소된 공격에 걸려있던 발사 예약을 함께 비운다 - 안 비우면 다음 공격의 Animation Event 때 잘못 발동한다.
        _pendingProjectilePrefab = null;
        _pendingMuzzle = null;
        _pendingPooledFireCallback = null;
    }


    /// <summary>
    /// 무기 히트박스를 즉시 켠다. 끄는 것은 판정 구간을 감시하는 Co_RunHitBoxWindow가 책임진다
    /// (지속시간을 넘겨 자동으로 꺼지게 하던 ActivateAfterDelay 방식에서 전환).
    /// 히트박스가 없으면(원거리 등) 아무 것도 하지 않는다.
    /// </summary>
    /// <param name="hitboxIndex">켤 히트박스 인덱스. AllHitboxes면 등록된 전부를 켠다. 범위를 벗어나면 아무 것도 하지 않는다.</param>
    /// <param name="isHeavyAttack">강공격이면 true - 이번 활성화 동안의 타격에 강공격 배율이 적용된다.</param>
    private void OpenHitboxes(int hitboxIndex, bool isHeavyAttack)
    {
        if (_weaponHitboxes == null) return;

        if (hitboxIndex != AllHitboxes)
        {
            if (hitboxIndex < 0 || hitboxIndex >= _weaponHitboxes.Length) return;
            if (_weaponHitboxes[hitboxIndex] != null) _weaponHitboxes[hitboxIndex].Activate(isHeavyAttack);
            return;
        }

        for (int i = 0; i < _weaponHitboxes.Length; i++)
        {
            if (_weaponHitboxes[i] != null) _weaponHitboxes[i].Activate(isHeavyAttack);
        }
    }


    /// <summary>
    /// 진행 중인 공격의 판정을 즉시 닫고, 다음 공격이 시작될 때까지 다시 열리지 않게 잠근다.
    /// 공격 도중 피격(맞으면서도 칼이 나가 서로 주고받는 그림) 방지와,
    /// 피격/스태거 리액션 클립이 판정을 여는 것을 함께 막는 역할을 한다.
    /// </summary>
    private void InterruptHitBoxWindow()
    {
        // 수정자: 상후 [판정 구간 밖이면 그냥 나가던 것을 / 그 경우 잠금이 안 걸려서, 이어 재생되는 Hit 클립이 재생 25~60% 지점에서 판정을 열어 리액션 중에 플레이어를 때려서 / 구간 여부와 무관하게 잠그도록 조기 반환 제거]
        // 판정 구간 감지는 스테이트를 가리지 않고 재생 위치만 보므로, 공격이 아닌 클립도 그대로 구간에 걸린다.
        _isHitBoxWindowInterrupted = true;
        CloseHitBoxes();
    }


    /// <summary>
    /// 등록된 모든 무기 히트박스를 즉시 끄고 트레일도 함께 끊는다.
    /// 판정과 궤적은 항상 같은 구간이어야 하므로 두 연출을 한 메서드로 묶어 짝이 어긋나지 않게 한다.
    /// 히트박스가 없으면 트레일만 처리한다.
    /// </summary>
    private void CloseHitBoxes()
    {
        if (_weaponTrail != null) _weaponTrail.Stop();

        if (_weaponHitboxes == null) return;
        for (int i = 0; i < _weaponHitboxes.Length; i++)
        {
            if (_weaponHitboxes[i] != null) _weaponHitboxes[i].Deactivate();
        }
    }


    /// <summary>
    /// 사망 후 일정 시간이 지나면 게임오브젝트를 비활성화한다 (Destroy가 아니라 풀 반납을 위한 SetActive(false)).
    /// 풀에서 다시 꺼내 재사용할 때를 대비해, 재활성화 시 상태 초기화가 필요하면 추후 OnEnable/Reset에서 처리한다.
    /// </summary>
    private IEnumerator Co_DespawnAfterDelay()
    {
        yield return new WaitForSeconds(_despawnDelay);
        gameObject.SetActive(false);
    }


    #region 상태 전환 및 처형/그랩 실행 (실행 도구 측면만 - 판단은 패턴/외부 시스템이 이미 끝낸 뒤 호출됨)

    /// <summary>
    /// 상태에 갓 진입했을 때의 1회성 처리(이동 속도/정지 거리/애니메이션 트리거 등).
    /// TransitionTo가 CurrentState를 커밋한 뒤에만 호출되므로, 이 안에서 CurrentState를 읽으면
    /// 이미 새 상태다. 패턴에 제어를 넘기는 통지(OnStaggered)도 이 전제 위에서 안전하다.
    /// </summary>
    private void OnStateEntered(EnemyState state)
    {
        switch (state)
        {
            case EnemyState.Idle:
                StopMoving();
                UseWalkSpeed();
                break;

            case EnemyState.Patrol:
                UseWalkSpeed();
                _agent.stoppingDistance = ExactArrivalDistance; // 순찰 지점에는 정확히 도착해야 한다.
                ResetPatrol();
                break;

            case EnemyState.Investigate:
                UseWalkSpeed();      // 조사 접근은 걷기 속도로 천천히.
                _agent.stoppingDistance = ExactArrivalDistance; // 소리가 난 지점까지 그대로 간다.
                ResetInvestigate();  // 두리번거림 타이머 초기화
                break;

            case EnemyState.Chase:
                UseRunSpeed(); // 플레이어를 발견해 추격 시작 -> 이동 속도 상승
                _agent.stoppingDistance = _KeepDistance; // 추격에서만 간격을 둔다 - 몸이 닿을 때까지 붙으면 카메라/조작이 답답해진다.
                break;

            case EnemyState.Return:
                UseWalkSpeed(); // 대상을 잃고 복귀 -> 걷기 속도로
                _agent.stoppingDistance = ExactArrivalDistance; // 스폰 지점으로는 정확히 복귀.
                break;

            case EnemyState.Stagger:
                // 수정자: 상후 [스태거 재진입부에 / 회복 잠금이 남아 있으면 Update가 TickStaggerRecovery보다 먼저 return해 회복 타이머가 멈추므로 / 진입 시 잠금을 먼저 걷어내도록]
                if (_staggerRecoveryRoutine != null)
                {
                    StopCoroutine(_staggerRecoveryRoutine);
                    _staggerRecoveryRoutine = null;
                }
                _isRecoveringFromStagger = false;

                StopMoving();
                CancelAttack(); // 공격 중이었다면 히트박스/모션 정리
                _actor.SetStaggered(true);

                // 같은 프레임에 함께 켜진 Hit/AttackCancel 트리거를 지운다.
                // 포이즈가 깨지는 히트에서는 OnDamaged(-> Hit)가 OnStaggered(-> IsStaggered)보다 먼저 오므로
                // HandleDamaged의 "이미 Stagger" 가드를 통과해 Hit이 켜진 채로 여기까지 온다.
                // 남겨두면 다음 프레임에 AnyState가 그 Hit을 다시 평가해 스태거 밖으로 끌어낸다.
                // 반드시 SetStaggered(true) 뒤에 둘 것 - CancelAttack이 AttackCancel을 켜기 때문이다.
                _actor.CancelPendingReactions();
                _combatVitals.SetCriticalWindowOpen(true); // 스태거 중에만 크리티컬(앞/뒤 처형)이 유효하다.
                _staggerTimer = _staggerRecoveryTime; // 회복 타이머 시작

                // 패턴 주입 전에도 데미지는 들어올 수 있다 (Enemy.ResetAll이 도중에 끊긴 경우 등).
                // Update는 이미 _pattern null을 가드하지만 이 경로는 그 바깥이라 여기서 막는다.
                if (_pattern != null) _pattern.OnStaggered(this);
                break;

            case EnemyState.Dead:
                StopMoving();
                CancelAttack();              // 공격 중이었다면 히트박스/모션 정리 (여기서 루트모션이 잠깐 꺼짐)
                _actor.SetRootMotion(true);  // 쓰러짐 모션의 이동을 적용하기 위해 루트모션 켬

                // TryExecute가 세팅한 플래그로 사망 애니메이션 종류를 가른다.
                // Any State + 공용 Dead 트리거로 처형 사망까지 걸면 일반 사망과 조건이 겹쳐서(과거에 겪은 문제),
                // 트리거 자체를 종류별로 분리했다. 셋 다 같은 EnemyState.Dead로 들어오는 건 동일.
                if (_isBackExecutionDeath) _actor.PlayExecutionDeathBack();
                else if (_isFrontExecutionDeath) _actor.PlayExecutionDeathFront();
                else _actor.PlayDead();

                // 수정자: 상후 [남은 Hit/AttackCancel 트리거 정리를 / 즉사 타격은 OnDamaged(-> Hit)가 OnDied(-> Dead)보다 먼저 와서 Hit이 소비되지 않은 채 남고, 다음 프레임에 AnyState가 그 Hit을 다시 평가해 Dead 밖(Locomotion)으로 끌어내서 / Stagger 케이스와 동일하게 사망 트리거를 세운 뒤 호출]
                _actor.CancelPendingReactions();

                _agent.enabled = false;      // Agent 비활성 -> 이후 루트모션 이동은 Transform에 직접 적용됨
                StartCoroutine(Co_DespawnAfterDelay()); // 일정 시간 후 비활성화(풀 반납)
                break;

                // Attack은 패턴이 MoveTo/StopMoving을 직접 호출해 제어하므로 여기서 별도 처리가 필요 없다.
        }
    }


    /// <summary>외부(데미지 시스템)가 포이즈 데미지로 스태거를 강제 진입시킬 때 호출한다.</summary>
    public void EnterStagger()
    {
        ForceStateChange(EnemyState.Stagger);
    }


    /// <summary>외부(데미지 시스템)가 HP 0 이하로 사망을 강제 진입시킬 때 호출한다.</summary>
    public void EnterDead()
    {
        ForceStateChange(EnemyState.Dead);
    }


    /// <summary>
    /// 플레이어가 처형(앞 리포스트/뒤 백스탭)을 시작했을 때 즉시 호출한다. 리액션 애니메이션을 바로 재생하고,
    /// 실제 데미지는 아직 넣지 않는다 - 그건 플레이어의 처형 스윙 모션이 끝난 뒤 FinishExecution이 담당한다.
    /// (TryExecute를 이 메서드와 FinishExecution 둘로 쪼갠 이유: 데미지 적용 시점만 늦추려고 전체를 통째로
    /// 늦추면, 적이 맞는 순간 나와야 할 리액션 애니메이션까지 같이 늦춰져 플레이어 스윙과 어긋나 보인다.)
    /// </summary>
    /// <returns>데미지 적용이 필요하면 true. 면역이거나 이미 죽었으면 false - 호출부는 이 경우 FinishExecution을 부르지 않아도 된다(불러도 FinishExecution 자체가 무시한다).</returns>
    public bool TryBeginExecution(bool isBackAttack, Transform attacker)
    {
        if (CurrentState == EnemyState.Dead) return false;

        // 처형당했다는 것 자체가 "확실히 인지한" 사건이므로 어그로를 즉시 최대로 올린다.
        //
        // 데미지 경로(HandleDamaged)의 피해량 비례 누적에만 맡기면 두 가지 구멍이 생긴다.
        // 1) 면역 대상(_isExecutionImmune)은 데미지 자체를 적용하지 않아 어그로가 한 톨도 안 오른다.
        //    백스탭은 애초에 어그로가 낮을 때만 성립하므로, 등 뒤에서 찔러도 적이 계속 모르는 상태로 남았다.
        // 2) 무기 공격력이 낮으면 누적된 어그로가 전투 이탈 임계치에도 못 미쳐 그대로 전투가 풀렸다.
        if (attacker != null)
        {
            SetAggroMax(attacker);
            SetLastKnownPosition(attacker, attacker.position);
        }

        if (_isExecutionImmune)
        {
            if (isBackAttack) _actor.PlayBackCritical();
            else _actor.PlayFrontCritical();
            StartCoroutine(Co_ImmuneReactionLock(attacker));
            return false;
        }

        // 죽을 경우 OnStateEntered(Dead)가 어떤 사망 애니메이션을 고를지 미리 표시해둔다.
        if (isBackAttack) _isBackExecutionDeath = true;
        else _isFrontExecutionDeath = true;

        _isInCriticalReaction = true;
        StopMoving(); // 패트롤/추격 등 진행 중이던 이동을 즉시 멈춘다 (Update()도 이 플래그를 보고 패턴 판단을 건너뛴다).

        if (isBackAttack) _actor.PlayBackCritical();
        else _actor.PlayFrontCritical();

        return true;
    }


    /// <summary>
    /// TryBeginExecution이 true를 반환했을 때, 플레이어의 처형 스윙 모션이 끝난 시점에 호출한다.
    /// 총 데미지량으로 생사를 정한다 - 강제 즉사가 아니라 실제 데미지를 적용해 HP가 0 이하가 되면 죽는다.
    /// (지금 back 상태가 back_up/Die 둘로 갈리는 것도 원래 "맞고 살 수도 죽을 수도 있는" 같은 클립이 나뉜 것뿐이라,
    /// 이 판단을 다른 일반 피격과 같은 HP 기준으로 통일한다.)
    /// damage는 계수 미적용 상태의 기본값이다 - 계수는 호출부(PlayerController)에서 곱해서 넘긴다.
    /// 면역이거나 이미 죽은 대상이면 조용히 무시한다 - TryBeginExecution에서 이미 리액션만 재생하고
    /// 끝난 경우이므로, 호출부가 그 결과를 몰라도(예: 게스트가 Command로 물어본 경우) 안전하게 넘어간다.
    /// </summary>
    public void FinishExecution(bool isBackAttack, float damage, Transform attacker)
    {
        if (_isExecutionImmune) return;
        if (CurrentState == EnemyState.Dead) return;

        StartCoroutine(Co_FinishExecution(isBackAttack, damage, attacker));
    }


    /// <summary>
    /// 처형 면역 대상(보스 등)이 리액션 애니메이션만 재생할 때도, 그 재생 시간 동안은
    /// 패트롤/추격 등 진행 중이던 이동을 멈춰야 한다 (TryBeginExecution의 StopMoving과 동일한 이유).
    /// </summary>
    private IEnumerator Co_ImmuneReactionLock(Transform attacker)
    {
        _isInCriticalReaction = true;
        StopMoving();

        yield return new WaitForSeconds(_criticalReactionRecoveryTime);

        TurnToAttacker(attacker);
        _isInCriticalReaction = false;
    }


    /// <summary>
    /// 리액션이 끝나는 순간 공격자 쪽으로 몸을 돌린다. 등에 칼을 맞고 돌아보는 자연스러운 반응이면서,
    /// 시야각이 좁은 적(예: EnemyBase는 120도)이 등 뒤의 공격자를 영영 못 보는 고리를 끊는 장치다.
    ///
    /// 그 고리는 이렇게 닫혀 있었다 - 등 뒤라 감지 시야각 밖 -> 어그로가 오르지 않고 감소 -> 추격 목적지가
    /// 이미 정지 거리 안이라 NavMeshAgent가 움직이지 않음 -> 움직이지 않으니 자동 회전이 몸을 돌리지 못함
    /// -> 다시 시야각 밖. 회전을 만드는 유일한 수단이 이동이었기 때문에, 한 번 등을 보이면 빠져나올 길이 없었다.
    ///
    /// 리액션 도중이 아니라 끝나는 시점에 도는 이유는, 재생 중에 돌리면 쓰러지는 모션이 미끄러져 보이기 때문이다.
    /// </summary>
    private void TurnToAttacker(Transform attacker)
    {
        if (attacker == null) return; // 리액션 도중 공격자가 사라졌으면(씬 전환 등) 그냥 넘어간다.
        FaceTarget(attacker.position);
    }


    /// <summary>
    /// 실제 데미지를 적용하고 사망/복귀를 이어간다. 리액션 트리거는 이미 TryBeginExecution이 훨씬 전에
    /// 쐈고(플레이어 스윙 모션 전체 길이만큼 시간이 지난 뒤 이 코루틴이 시작되므로), 애니메이터가 그
    /// 상태에 못 들어갔을 걱정은 더 이상 없다 - 예전 Co_ExecuteReaction의 "한 프레임 대기"가 여기선 불필요.
    /// </summary>
    private IEnumerator Co_FinishExecution(bool isBackAttack, float damage, Transform attacker)
    {
        if (CombatManager.Instance != null && _combatVitals != null)
        {
            CombatManager.Instance.ApplyDamageToTarget(_combatVitals, damage, 0f, attacker);
            Util.Log($"[처형 데미지] {gameObject.name} - {(isBackAttack ? "백스탭" : "리포스트")} 적용됨 (요청 데미지 {damage}) - 남은 체력 {_combatVitals.CurrentHP}/{_combatVitals.MaxHP}");
        }

        // 죽었으면 위에서 세팅한 플래그를 OnStateEntered(Dead)가 이미 소비했고, Update()도 Dead 체크에서 걸린다.
        if (CurrentState == EnemyState.Dead) yield break;

        // 안 죽었으면 back_up/front_up까지 재생될 시간을 기다린 뒤에야 패턴 판단/이동을 재개한다.
        yield return new WaitForSeconds(_criticalReactionRecoveryTime);

        TurnToAttacker(attacker); // 일어나면서 공격자를 향해 돌아본다 (등 뒤 처형 후 시야각 밖에 갇히는 것 방지).
        _isBackExecutionDeath = false;
        _isFrontExecutionDeath = false;
        _isInCriticalReaction = false;
    }


    /// <summary>공격 측(플레이어의 앞 처형 판정)이 조회하는 창구. 스태거 중일 때만 앞 처형이 유효하다.</summary>
    public bool CanBeExecutedFromFront => _combatVitals != null && _combatVitals.CanBeCriticallyHit;


    /// <summary>
    /// 그랩(잡기) 공격을 시도한다. 플레이어의 스태거 여부와 무관한 독립적인 공격이다 - 이게 맞았다는 사실
    /// 자체가 유효성 검증이라, CombatVitals.CanBeCriticallyHit 게이트를 거치지 않는다.
    /// 쿨다운 중이거나 타겟이 사거리 밖이면 false를 반환해 패턴이 대신 다른 행동을 하게 한다.
    /// </summary>
    public bool TryGrabPlayer()
    {
        Transform target = CurrentTarget;
        if (IsGrabOnCooldown || target == null) return false;
        if (EnemySensorUtility.HorizontalDistance(transform.position, target.position) > _grabRange) return false;

        _grabCooldownTimer = _grabCooldown;
        StopMoving();
        FaceTarget(target.position);
        StartCoroutine(Co_GrabPlayer(target));
        return true;
    }


    /// <summary>
    /// 그랩 모션 재생 -> 윈드업 대기 -> (그 사이 플레이어가 벗어나지 않았으면) 데미지 적용 + 크리티컬 리액션 통지.
    /// 플레이어 처형(TryExecute)과 동일하게 데미지를 실제로 적용해 HP로 생사를 가른다 - 강제 즉사가 아니다.
    /// </summary>
    private IEnumerator Co_GrabPlayer(Transform target)
    {
        _actor.PlayGrabAttack();
        _actor.SetRootMotion(true);

        yield return new WaitForSeconds(_grabWindup);

        _actor.SetRootMotion(false);

        // 윈드업 동안 플레이어가 사거리를 벗어났으면(회피 성공) 무산된다.
        if (target == null || EnemySensorUtility.HorizontalDistance(transform.position, target.position) > _grabRange)
        {
            yield break;
        }

        PlayerCombatVitals playerVitals = target.GetComponentInParent<PlayerCombatVitals>();
        if (playerVitals == null) yield break;

        if (CombatManager.Instance != null)
        {
            CombatManager.Instance.ApplyDamageToTarget(playerVitals, _grabDamage, 0f, transform);
        }

        // "그랩이 맞았다"는 사실 자체가 유효성 검증이므로, 플레이어의 CanBeCriticallyHit 게이트 없이 바로 통지한다.
        playerVitals.TriggerCritical(transform);
    }

    #endregion


    #region CombatVitals 이벤트 핸들러
    /// <summary>
    /// HP 데미지를 입었을 때: 가한 대상(attacker)의 어그로를 최대로 올리고 그 위치를 인지한다.
    /// 아직 죽지 않았고 스태거도 아니면 짧게 움찔(슈퍼아머 중 가벼운 반응).
    /// </summary>
    private void HandleDamaged(float amount, Transform attacker)
    {
        Util.Log($"[{gameObject.name}] {amount} 피해. 남은 체력: {_combatVitals.CurrentHP}/{_combatVitals.MaxHP}");

        if (attacker != null)
        {
            // 맞으면 무조건 최대 어그로. 예전처럼 피해량에 비례해 쌓으면 추격 임계치(70)에 닿기까지 여러 대가
            // 필요한데, 시야각 밖(등 뒤)에서 때리는 동안에는 감지로 인한 보충이 없어 초당 감쇠에 밀린다.
            // 그래서 계속 때리는데도 적이 영영 반응하지 않는 구간이 생겼다.
            SetAggroMax(attacker);
            SetLastKnownPosition(attacker, attacker.position);
        }

        if (CurrentState == EnemyState.Dead || CurrentState == EnemyState.Stagger) return;
        _actor.PlayHit(amount);

        // 공격 도중 맞았으면 판정을 즉시 닫는다. 모션은 그대로 두되, 맞으면서도 칼이 그대로 나가
        // 서로 주고받는 그림이 되는 것을 막는다.
        InterruptHitBoxWindow();

        // 넉백: Hit 클립에 담긴 밀려나는 움직임을 루트모션으로 반영한다 (EnemyActor.OnAnimatorMove가
        // NavMeshAgent.Move로 즉시 적용해준다). 이미 공격 중이거나(_hitboxRoutine) 다른 리액션 재생 중이면
        // 서로 다른 루트모션 소스가 충돌하니 생략하고 리액션 모션만 재생한다.
        if (_hitboxRoutine == null && !_isInCriticalReaction)
        {
            if (_hitReactionRoutine != null) StopCoroutine(_hitReactionRoutine);
            _hitReactionRoutine = StartCoroutine(Co_HitKnockbackRoutine());
        }

        // 수정자: 상후 [피격 시 공격 중단 처리를 / 모션은 Hit으로 넘어가는데 코루틴과 발사 예약이 남아 있어서 / 옵션이 켜진 적만 완전히 정리하도록 추가]
        // 수정자: 상후 [이 블록을 넉백 판단 뒤로 이동 / 앞에 있으면 CancelAttack이 _hitboxRoutine을 비워 "공격 중엔 넉백 생략" 조건이 뒤집히고, 켜진 넉백이 IsBehaviorLocked로 패턴 Tick을 막아 중단 처리가 실행되지 못해서 / 순서만 교체]
        if (_cancelAttackOnHit && _hitboxRoutine != null)
        {
            CancelAttack();
        }
    }


    /// <summary>
    /// Hit 리액션 클립 길이만큼 루트모션을 켠다 - 클립에 담긴 넉백(밀려남)이 그대로 반영된다.
    /// 재생 중에는 _isKnockedBack으로 패턴 판단/이동을 멈춰 NavMeshAgent 경로 갱신과 충돌하지 않게 한다.
    /// </summary>
    private IEnumerator Co_HitKnockbackRoutine()
    {
        _isKnockedBack = true;
        StopMoving();
        _actor.SetRootMotion(true);

        yield return null; // 애니메이터 전환 직후 한 프레임은 길이가 부정확할 수 있어 대기.

        float clipLength = _actor.GetCurrentStateLength();
        if (clipLength <= 0.05f || clipLength > 5f) clipLength = 0.4f; // 안전장치: 비정상 값이면 폴백.

        yield return new WaitForSeconds(clipLength);

        _actor.SetRootMotion(false);
        _isKnockedBack = false;
        _hitReactionRoutine = null;
    }


    /// <summary>포이즈가 깨졌을 때: 스태거 상태로 강제 진입.</summary>
    private void HandleStaggered()
    {
        EnterStagger();
    }


    /// <summary>
    /// 유효한 크리티컬(스태거 중 등)이 실제로 발동했을 때: 공격자 위치로 앞/뒤를 판정해 처형 애니메이션을 재생한다.
    /// 유효성 검증(스태거 중인지, 그랩이 맞았는지 등)은 호출자(TryExecute/Co_GrabPlayer 등)가 미리 끝낸 뒤
    /// CombatVitals.TriggerCritical을 부른 것이므로, 여기서는 방향 판정만 한다.
    /// </summary>
    private void HandleCritical(Transform attacker)
    {
        if (attacker == null)
        {
            _actor.PlayFrontCritical(); // 방향을 알 수 없으면 기본값으로 앞 처형.
            return;
        }

        Vector3 toAttacker = attacker.position - transform.position;
        toAttacker.y = 0f;

        bool isBackAttack = Vector3.Dot(transform.forward, toAttacker.normalized) < 0f; // 공격자가 등 뒤쪽에 있으면 뒤에서 맞은 것.
        if (isBackAttack) _actor.PlayBackCritical();
        else _actor.PlayFrontCritical();
    }


    #region Debug (인스펙터 표시 - 에디터 전용)

#if UNITY_EDITOR
    /// <summary>어그로 테이블 한 줄. 인스펙터에 보이도록 Serializable 구조체로 만든다.</summary>
    [System.Serializable]
    private struct AggroDebugEntry
    {
        [Tooltip("어그로가 쌓인 대상 Transform.")]
        public Transform Target;

        [Tooltip("이 대상에 대한 현재 어그로 수치.")]
        public float Aggro;

        [Tooltip("이 대상의 GameObject 레이어 이름.")]
        public string Layer;

        [Tooltip("이 대상의 레이어가 PlayerLayerMask에 포함되는지. false면 후보 스캔에 영원히 안 잡혀 " +
                 "'어그로 범위 밖'으로 취급되고 초당 AggroDecayOutside만큼 계속 깎인다.")]
        public bool IsScannable;

        [Tooltip("직전 스캔에서 어그로 범위 안으로 잡혔는지.")]
        public bool InAggroRange;

        [Tooltip("지금 감지 사거리/시야각 안에 있는지. true면 매 프레임 어그로가 최대로 채워진다.")]
        public bool DirectlySighted;
    }

    [Header("Debug (읽기 전용 - 값을 고쳐도 반영되지 않음)")]
    [Tooltip("현재 추적 중인 타겟. 어그로 시스템이 런타임에 정한다.")]
    [SerializeField] private Transform _debugCurrentTarget;

    [Tooltip("현재 타겟에 대한 어그로 수치.")]
    [SerializeField] private float _debugCurrentAggro;

    [Tooltip("지금 일반(Passive) 상태인지 전투(Combat) 상태인지.")]
    [SerializeField] private string _debugEngagement;

    [Tooltip("어그로가 쌓인 모든 대상. 같은 플레이어가 두 줄로 보이거나 IsScannable이 false인 줄이 있으면, " +
             "공격자로 통지된 Transform이 후보 스캔이 찾는 Transform과 다른 것이다 " +
             "(WeaponHitBox의 Owner가 플레이어 레이어 오브젝트를 가리키는지 확인할 것).")]
    [SerializeField] private System.Collections.Generic.List<AggroDebugEntry> _debugAggroTable
        = new System.Collections.Generic.List<AggroDebugEntry>();

    /// <summary>
    /// 인스펙터 표시용 값을 매 프레임 갱신한다. 에디터에서만 컴파일되므로 빌드에는 남지 않는다.
    /// 잠금(사망/스태거/리액션) 중에도 갱신해, 그 순간의 어그로 상태를 그대로 들여다볼 수 있게 한다.
    /// </summary>
    private void RefreshAggroDebug()
    {
        _debugCurrentTarget = _aggro.CurrentTarget;
        _debugCurrentAggro = _aggro.CurrentAggro;
        _debugEngagement = EnemyStateAuthority.IsCombat(CurrentState) ? $"전투 ({CurrentState})"
                         : EnemyStateAuthority.IsPassive(CurrentState) ? $"일반 ({CurrentState})"
                         : EnemyStateAuthority.IsReturning(CurrentState) ? $"복귀 ({CurrentState})"
                         : $"외부 강제 ({CurrentState})";

        _debugAggroTable.Clear();
        foreach (var entry in _aggro.DebugAggroTable)
        {
            Transform target = entry.Key;
            bool alive = target != null;
            int layer = alive ? target.gameObject.layer : 0;

            _debugAggroTable.Add(new AggroDebugEntry
            {
                Target = target,
                Aggro = entry.Value,
                Layer = alive ? LayerMask.LayerToName(layer) : "(파괴됨)",
                IsScannable = alive && (_playerLayerMask.value & (1 << layer)) != 0,
                InAggroRange = _aggro.DebugIsInAggroRange(target),
                DirectlySighted = alive && EnemySensorUtility.IsWithinRangeAndAngle(
                    MeasureOrigin, transform.forward, target.position, _detectionRange, _detectionAngle),
            });
        }
    }
#endif

    #endregion


    /// <summary>HP가 0이 됐을 때: 사망 상태로 강제 진입.</summary>
    private void HandleDied(float damage)
    {
        Util.Log($"[{gameObject.name}] 사망 (다운). {_despawnDelay}초 후 소멸.");
        EnterDead();
    }

    #endregion


    /// <summary>PoiseRecoveryTime 경과 후 외부(또는 패턴)가 Stagger를 해제할 때 호출한다.</summary>
    public void RecoverFromStagger()
    {
        if (CurrentState != EnemyState.Stagger) return;
        _actor.SetStaggered(false);
        _combatVitals.SetCriticalWindowOpen(false); // 스태거가 끝나면 다시 일반 상태 -> 크리티컬 무효.

        // Idle로 내려놓기만 하면 된다 - 실제로 갈 곳(Patrol/Investigate/Chase)은 다음 프레임의
        // 어그로 자동 전환이 정한다. 컨트롤러가 소유한 상태라 ForceStateChange를 쓴다.
        ForceStateChange(EnemyState.Idle);

        // 수정자: 상후 [스태거 해제 뒤를 / 어그로가 만땅이라 다음 프레임에 바로 Chase로 올라가 기상 모션 위에 이동이 겹치므로 / 클립 길이만큼 행동을 잠그는 코루틴을 추가]
        if (_staggerRecoveryLockTime <= 0f) return; // 기상 모션이 없는 적은 잠글 구간 자체가 없다.

        if (_staggerRecoveryRoutine != null) StopCoroutine(_staggerRecoveryRoutine);
        _staggerRecoveryRoutine = StartCoroutine(Co_StaggerRecoveryLock());
    }


    /// <summary>
    /// 스태거 기상 모션이 재생되는 동안 패턴 판단과 이동을 막는다.
    /// Co_HitKnockbackRoutine과 같은 이유 - 잠금이 없으면 해제 다음 프레임에 어그로 전환이
    /// 곧바로 Chase를 올려서, 제자리 기상 모션 위로 NavMeshAgent 이동이 겹쳐 미끄러진다.
    /// 클립 길이를 읽지 않고 인스펙터 값을 쓴다 - 기상 스테이트가 없는 적에서는
    /// 재생 중인 스테이트가 Locomotion이라 클립 길이가 잠금 시간의 근거가 되지 못한다.
    /// </summary>
    private IEnumerator Co_StaggerRecoveryLock()
    {
        _isRecoveringFromStagger = true;
        StopMoving();

        yield return new WaitForSeconds(_staggerRecoveryLockTime);

        _isRecoveringFromStagger = false;
        _staggerRecoveryRoutine = null;
    }


#if UNITY_EDITOR
    private void OnDrawGizmosSelected()
    {
        Vector3 origin = transform.position;
        Vector3 forward = transform.forward;
        // 감지/공격 사거리는 측정 원점 오프셋을 반영해 그린다 (실제 판정과 일치). 어그로 범위는 오브젝트 원점 기준.
        Vector3 measureOrigin = Application.isPlaying ? MeasureOrigin : origin + transform.rotation * _rangeMeasureOffset;

        Gizmos.color = Color.yellow;
        DrawRangeGizmo(measureOrigin, forward, _detectionRange, _detectionAngle);

        Gizmos.color = Color.red;
        DrawRangeGizmo(measureOrigin, forward, _attackRange, _attackAngle);

        // 어그로 범위 (주황 원). 이 안에서 플레이어 행동/체류가 어그로를 쌓는다.
        Gizmos.color = new Color(1f, 0.5f, 0f);
        Gizmos.DrawWireSphere(origin, _aggroRange);

        // 순찰 경로(스폰 + 포인트들)와 각 점의 활동(leash) 범위, 경로 연결선을 표시한다.
        DrawPatrolGizmo();
    }

    /// <summary>순찰 경로의 각 점에 leash 원과 점 표시, 그리고 경로를 잇는 선을 그린다.</summary>
    private void DrawPatrolGizmo()
    {
        // 경로 점들을 모은다 (플레이 중이면 구성된 경로를, 에디터에서는 현재 위치+포인트들을 즉석 계산).
        var points = new System.Collections.Generic.List<Vector3>();
        if (Application.isPlaying && _patrol.Route.Count > 0)
        {
            points.AddRange(_patrol.Route);
        }
        else
        {
            points.Add(transform.position); // 스폰 예정 위치
            if (_patrolPoints != null)
                foreach (Transform p in _patrolPoints)
                    if (p != null) points.Add(p.position);
        }

        // 각 점의 leash 범위(청록) + 점 표시.
        Gizmos.color = Color.cyan;
        foreach (Vector3 point in points)
        {
            Gizmos.DrawWireSphere(point, _leashRange);
        }

        // 경로 연결선(흰색): 스폰 -> P1 -> P2 ... (Loop면 마지막 -> 처음도 연결).
        Gizmos.color = Color.white;
        for (int i = 0; i < points.Count - 1; i++)
        {
            Gizmos.DrawLine(points[i], points[i + 1]);
        }
        if (_patrolMode == PatrolMode.Loop && points.Count > 2)
        {
            Gizmos.DrawLine(points[points.Count - 1], points[0]);
        }
    }

    /// <summary>각도가 360 미만이면 부채꼴(시야각) 형태로, 360 이상이면 원형으로 범위를 그린다.</summary>
    private void DrawRangeGizmo(Vector3 origin, Vector3 forward, float range, float angle)
    {
        if (angle >= 360f)
        {
            Gizmos.DrawWireSphere(origin, range);
            return;
        }

        Quaternion leftRotation = Quaternion.AngleAxis(-angle * 0.5f, Vector3.up);
        Quaternion rightRotation = Quaternion.AngleAxis(angle * 0.5f, Vector3.up);
        Vector3 leftBoundary = leftRotation * forward * range;
        Vector3 rightBoundary = rightRotation * forward * range;

        Gizmos.DrawLine(origin, origin + leftBoundary);
        Gizmos.DrawLine(origin, origin + rightBoundary);

        // 부채꼴 호 그리기
        const int segments = 16;
        Vector3 previousPoint = origin + leftBoundary;
        for (int i = 1; i <= segments; i++)
        {
            float t = (float)i / segments;
            Quaternion rotation = Quaternion.AngleAxis(-angle * 0.5f + angle * t, Vector3.up);
            Vector3 nextPoint = origin + rotation * forward * range;
            Gizmos.DrawLine(previousPoint, nextPoint);
            previousPoint = nextPoint;
        }
    }
#endif
}