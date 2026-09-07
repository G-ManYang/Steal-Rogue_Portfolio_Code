using System.Collections;
using UnityEngine;
using UnityEngine.AI;

/// <summary>
/// 작성자 : 김형진
/// 한 적 유닛을 구성하는 모든 컴포넌트(Controller/Actor/Vitals/Hitbox/Agent)를 묶어 총괄하는 진입점(Facade).
/// - 오브젝트 풀에서 꺼내 재사용할 때, 활성화 시점에 전체 상태를 초기 상태로 되돌린다.
/// - 스폰 위치/적 ID 주입을 한 곳에서 처리한다.
/// - 사망 후 일정 시간이 지나면 풀로 반납(SetActive(false))한다. (이 despawn 책임을 EnemyController에서 이 클래스로 이관)
///
/// 라이프사이클 계약:
/// - 풀 매니저는 Spawn(position, id)을 호출한다.
/// - Spawn()은 값을 세팅한 뒤 SetActive(true)하며, 실제 초기화는 OnEnable()의 ResetAll()이 수행한다.
/// - 씬에 미리 배치된 적은 Spawn 없이도 OnEnable이 인스펙터/현재값을 기준으로 안전하게 초기화한다.
/// - 1회성 작업(이벤트 구독 등)은 Awake에서, 반복되는 상태 리셋은 OnEnable에서 한다.
///
/// 2인 이상 협동 고려 - 타겟을 외부(풀 매니저)가 주입하던 방식을 제거했다.
/// EnemyController가 레이어 기반 스캔으로 런타임에 직접 타겟을 찾으므로, 이 클래스는 더 이상
/// playerTarget을 들고 있거나 전달할 필요가 없다. Spawn()에서 playerTarget 파라미터를 제거함.
/// </summary>
[RequireComponent(typeof(EnemyController))]
public class Enemy : MonoBehaviour
{
    [Header("Composed Components (비우면 자동 탐색)")]
    [SerializeField] private EnemyController _controller;
    [SerializeField] private EnemyActor _actor;
    [SerializeField] private EnemyCombatVitals _vitals;
    [Tooltip("무기 히트박스들. 여러 개 가능하고 없어도 된다(원거리 등). 비우면 자식에서 자동 탐색.")]
    [SerializeField] private WeaponHitBox[] _weaponHitboxes;
    [SerializeField] private NavMeshAgent _agent;

    [Header("Despawn")]
    [Tooltip("사망 후 풀로 반납되기까지의 시간(초).")]
    [SerializeField] private float _despawnDelay = 30f;

    [Header("Identity")]
    [Tooltip("스탯 데이터 로드용 식별자. 비우면 인스펙터/기본 스탯을 사용.")]
    [SerializeField] private string _enemyName;

    [Header("Debug (테스트 전용)")]
    [Tooltip("켜면 아래 비율로 체력을 강제 설정한다. 체력 구간별 패턴 변화를 확인하는 용도이며, " +
             "꺼져 있으면 아무 영향도 주지 않는다.")]
    [SerializeField] private bool _useTestHPRatio;

    [Tooltip("강제 설정할 체력 비율 (1 = 최대 체력). 플레이 중 이 슬라이더를 움직이면 즉시 반영되고, " +
             "스폰/리셋 직후에도 이 값으로 맞춰진다. 0으로 내리면 사망 처리된다.")]
    [Range(0f, 1f)]
    [SerializeField] private float _testHPRatio = 1f;

    // 스폰 시 주입되는 값. 씬 미리배치 적은 인스펙터/현재 위치를 그대로 사용한다.
    private bool _hasSpawnOverride;
    private Vector3 _spawnPositionOverride;

    private Coroutine _despawnRoutine;
    private bool _componentsCached;

    public string EnemyName => _enemyName;

    private void Awake()
    {
        CacheComponents();
        // 사망 -> 풀 반납 라이프사이클은 Enemy가 관장한다. Destroy하지 않으므로 1회만 구독.
        _vitals.OnDied += HandleDied;
    }

    private void OnDestroy()
    {
        if (_vitals != null) _vitals.OnDied -= HandleDied;
    }

    private void CacheComponents()
    {
        if (_componentsCached) return;

        if (_controller == null) _controller = GetComponent<EnemyController>();
        if (_actor == null) _actor = GetComponent<EnemyActor>();
        if (_vitals == null) _vitals = GetComponent<EnemyCombatVitals>();
        if (_weaponHitboxes == null || _weaponHitboxes.Length == 0) _weaponHitboxes = GetComponentsInChildren<WeaponHitBox>(true);
        if (_agent == null) _agent = GetComponent<NavMeshAgent>();

        _componentsCached = true;
    }

    /// <summary>
    /// 풀 매니저가 적을 꺼낼 때 호출하는 정식 진입점.
    /// 위치/ID를 세팅하고 활성화한다. 실제 상태 초기화는 OnEnable의 ResetAll이 수행한다.
    /// playerTarget 파라미터 제거 - 타겟은 EnemyController가 런타임에 직접 스캔한다
    /// </summary>
    public void Spawn(Vector3 position, string enemyId = null)
    {
        CacheComponents();

        _spawnPositionOverride = position;
        _hasSpawnOverride = true;
        if (!string.IsNullOrEmpty(enemyId)) _enemyName = enemyId;

        transform.position = position;

        if (!gameObject.activeSelf)
            gameObject.SetActive(true); // -> OnEnable -> ResetAll
        else
            ResetAll();                 // 이미 켜져 있으면 OnEnable이 안 불리므로 직접 초기화.
    }

    /// <summary>
    /// 스폰한 쪽이 순찰 지점을 넘겨준다. 스폰 직후(Instantiate 반환 후)에 부르면 된다.
    ///
    /// 인스펙터로 못 넣는 이유: 순찰 지점은 씬에 놓인 트랜스폼인데 스폰되는 적은 프리팹이라
    /// 씬 오브젝트를 가리킬 수 없다. 그래서 지점을 아는 쪽(씬/스포너)이 만든 뒤에 넣어준다.
    /// </summary>
    /// <param name="patrolPoints">순찰 지점들. null이거나 비어 있으면 스폰 자리를 지킨다.</param>
    public void ApplyPatrolPoints(Transform[] patrolPoints)
    {
        CacheComponents();
        _controller.SetPatrolPoints(patrolPoints);
    }

    private void OnEnable()
    {
        CacheComponents();
        ResetAll();
    }

    private void OnDisable()
    {
        // 비활성화되면 진행 중이던 반납 타이머는 의미가 없으므로 정리한다.
        if (_despawnRoutine != null)
        {
            StopCoroutine(_despawnRoutine);
            _despawnRoutine = null;
        }
    }

    /// <summary>
    /// 적을 구성하는 모든 컴포넌트를 초기 상태로 되돌린다 (풀 재사용 대응).
    /// 순서 주의: NavMesh 위치 -> 전투수치 -> 히트박스 -> Actor -> Controller(게임플레이 상태).
    /// </summary>
    private void ResetAll()
    {
        if (_despawnRoutine != null)
        {
            StopCoroutine(_despawnRoutine);
            _despawnRoutine = null;
        }

        Vector3 spawnPos = _hasSpawnOverride ? _spawnPositionOverride : transform.position;

        // 0) 데이터 조회 (spawnPos 계산 직후)
        // 조회 실패는 조용히 null로 흘리지 않고 그 자리에서 알린다 - 스탯 0 적이 소리 없이 생기는 것을 방지.
        EnemyData data = null;
        if (string.IsNullOrEmpty(_enemyName))
        {
            Debug.LogError($"[{gameObject.name}] _enemyName이 비어 있습니다. 데이터 파이프라인 전환 후에는 " +
                           "인스펙터 스탯 폴백이 없으므로 시트 name을 반드시 지정해야 합니다.", this);
        }
        else if (DataManager.Instance == null)
        {
            Debug.LogError($"[{gameObject.name}] DataManager가 없습니다. 씬에 DataManager 오브젝트를 배치했는지, " +
                           "Script Execution Order에서 DataManager가 이 스크립트보다 먼저 실행되는지 확인하세요.", this);
        }
        else
        {
            data = DataManager.Instance.GetEnemyByName(_enemyName); // 실패 시 내부에서 에러 로그 후 null 반환.
        }

        // 1) NavMeshAgent: Dead에서 꺼졌을 수 있으므로 켜고, NavMesh 위 위치/회전/경로를 정리한다.
        if (_agent != null)
        {
            if (!_agent.enabled) _agent.enabled = true;
            _agent.updateRotation = true;

            if (_agent.isOnNavMesh)
            {
                _agent.Warp(spawnPos);   // NavMesh 위로 스냅 이동 (transform 직접 세팅보다 안전).
                _agent.ResetPath();      // 잔여 경로 제거(원치 않는 미끄러짐 방지).
                _agent.isStopped = false;
            }
        }

        // 2) 전투 수치
        _vitals.ResetForSpawn(data);   // 정적 스탯 교체 + HP/포이즈/사망 플래그 초기화 (data가 null이면 기존 스탯 유지)

        // 3) 히트박스: 기존 Deactivate() 유지 + 데미지 소스 주입 (여러 개면 전부에 적용, 없으면 건너뜀)
        if (_weaponHitboxes != null)
        {
            for (int i = 0; i < _weaponHitboxes.Length; i++)
            {
                if (_weaponHitboxes[i] == null) continue;
                _weaponHitboxes[i].Deactivate();
                if (data != null) _weaponHitboxes[i].SetDamageSource(data.attackPower, data.poiseDamage);
            }
        }

        // 4) Actor: 루트모션 OFF + Animator 파라미터/스테이트 기본값 복귀.
        _actor.ResetForSpawn();

        // 5) Controller
        // 패턴 생성 시 컨트롤러를 넘긴다 - 원거리 패턴이 컨트롤러의 FirePoint/MissilePool을 꺼내 생성자에 주입받기 위함.
        IEnemyPattern pattern = EnemyPatternFactory.Create(data != null ? data.patternId : null, _controller);
        _controller.ResetForSpawn(spawnPos, data, pattern);

        // 6) 테스트용 체력 강제 설정. 위 ResetForSpawn이 HP를 최대치로 되돌린 뒤라 여기서 덮어써야 한다.
        //    토글이 꺼져 있으면 아무 일도 하지 않으므로 실제 빌드 동작에는 영향이 없다.
        if (_useTestHPRatio) ApplyTestHPRatio();
    }

    #region Debug

#if UNITY_EDITOR
    /// <summary>
    /// 인스펙터에서 값을 바꾼 순간 호출된다(에디터 전용).
    /// 플레이 중이고 토글이 켜져 있을 때만 반영한다 - OnValidate는 스크립트 컴파일이나 프리팹 로드 시에도
    /// 불리므로, 조건 없이 적용하면 의도치 않게 체력이 덮인다.
    /// </summary>
    private void OnValidate()
    {
        if (!Application.isPlaying) return;
        if (!_useTestHPRatio) return;

        ApplyTestHPRatio();
    }
#endif


    /// <summary>
    /// 테스트용 체력 비율을 실제 체력에 반영한다.
    /// 슬라이더를 건드리지 않고 다시 적용하고 싶을 때를 위해 컨텍스트 메뉴로도 노출한다
    /// (인스펙터의 컴포넌트 우클릭 -> "테스트: 체력 비율 적용").
    /// </summary>
    [ContextMenu("테스트: 체력 비율 적용")]
    private void ApplyTestHPRatio()
    {
        // 재생 중이 아니면 스탯이 아직 주입되지 않아 MaxHP가 0일 수 있으므로 건드리지 않는다.
        if (!Application.isPlaying) return;
        if (_vitals == null) return;

        _vitals.SetHP(_vitals.MaxHP * _testHPRatio);
    }

    #endregion


    /// <summary>사망 통지를 받으면 일정 시간 뒤 풀로 반납한다 (모션/연출은 EnemyController가 담당).</summary>
    private void HandleDied(float damage)
    {
        if (_despawnRoutine != null) StopCoroutine(_despawnRoutine);
        _despawnRoutine = StartCoroutine(DespawnAfterDelay());
    }

    private IEnumerator DespawnAfterDelay()
    {
        yield return new WaitForSeconds(_despawnDelay);
        _despawnRoutine = null;
        ReturnToPool();
    }

    /// <summary>풀로 반납. 풀 매니저 연동 전까지는 단순 비활성화.</summary>
    private void ReturnToPool()
    {
        // TODO: 풀 매니저 연동 시 EnemyPool.Instance.Release(this) 등으로 교체.
        gameObject.SetActive(false);
    }
}