using Mirror;
using System;
using System.Collections.Generic;
using UnityEngine;

/// <summary>
/// 시트 id와 그 id로 생성할 외형 프리팹의 짝. 기획이 정해두는 정적 대응표라 Data 성격이다.
/// </summary>
[Serializable]
public struct PlayerVisualData
{
    [Tooltip("PlayerData 시트의 id (Player.LightKnightId / Player.DarkKnightId).")]
    public int PlayerId;

    [Tooltip("이 id일 때 생성할 외형 프리팹. Animator와 PlayerActor를 가진 캐릭터 프리팹이어야 한다.")]
    public GameObject VisualPrefab;
}


/// <summary>
/// 작성자 : 김형진 
/// 플레이어를 구성하는 컴포넌트들을 묶어 총괄하는 진입점(Facade). 적 쪽의 Enemy와 같은 역할을 한다.
/// - PlayerId로 시트(PlayerData)를 조회해 전투 수치에 주입하는 책임을 이 클래스가 단독으로 가진다.
/// - 시트의 초기 장착 무기(baseWeaponId)를 조회해 히트박스·CombatVitals에 나눠 넣는 것도 여기서 관장한다
///   (적 쪽 Enemy.ResetAll이 EnemyData를 히트박스에 주입하는 것과 같은 구조).
/// - PlayerId에 맞는 외형(Visual) 프리팹을 Awake에서 자식으로 생성하는 것도 이 클래스의 책임이다.
///   외형에는 Animator·PlayerActor가 들어있어 캐릭터마다 갈리고, 그 외 로직은 이 오브젝트에 고정으로 남는다.
///   외형이 이미 붙어 있으면 생성하지 않고 그것을 쓰므로, 캐릭터를 고정한 Variant와 id로 고르는 방식이 공존한다.
///
/// 외형 생성을 Awake에서, 그것도 실행 순서를 앞당겨서 하는 이유:
/// PlayerController·PlayerCombatEffectBinder가 자신의 Awake에서 GetComponentInChildren로 PlayerActor를 찾는다.
/// 외형이 그보다 늦게 생성되면 그쪽 참조가 null인 채로 굳어 OnEnable의 이벤트 구독에서 터진다.
/// DefaultExecutionOrder로 이 클래스의 Awake를 먼저 돌려 그 순서를 보장한다.
///
/// 초기화를 Start에서 하는 이유:
/// Awake에서 하면 PlayerCombatVitals.Awake와 실행 순서가 보장되지 않아, 주입한 값이 인스펙터
/// 기본값으로 되돌려질 수 있다. Start는 씬의 모든 Awake 이후가 보장된다.
/// HUD는 OnEnable에서 이미 구독을 끝낸 상태이므로, 주입 시 발행되는 변경 이벤트로 정상 갱신된다.
/// </summary>
[RequireComponent(typeof(PlayerCombatVitals))]
[DefaultExecutionOrder(VisualSpawnExecutionOrder)]
public class Player : MonoBehaviour
{
    /// <summary>
    /// 이 클래스의 Awake 실행 순서. 외형을 자식으로 만들어 두고 나서 다른 컴포넌트가 그것을 찾아야 하므로,
    /// 기본값(0)보다 앞당겨 PlayerController·PlayerCombatEffectBinder보다 먼저 돌게 한다.
    /// </summary>
    private const int VisualSpawnExecutionOrder = -100;

    /// <summary>백조(빛) 캐릭터의 시트 id.</summary>
    public const int LightKnightId = 1000;

    /// <summary>야수(어둠) 캐릭터의 시트 id.</summary>
    public const int DarkKnightId = 1001;

    /// <summary>백조(빛) 캐릭터의 전투 테스트용 시트 id. 외형은 LightKnightId와 같은 것을 쓴다.</summary>
    public const int LightKnightTestId = 999;

    /// <summary>야수(어둠) 캐릭터의 전투 테스트용 시트 id. 외형은 DarkKnightId와 같은 것을 쓴다.</summary>
    public const int DarkKnightTestId = 998;

    /// <summary>미장착을 뜻하는 무기 id (장비 시스템의 빈 슬롯 규약과 동일).</summary>
    private const int UnequippedWeaponId = 0;

    [Header("Composed Components (비우면 자동 탐색)")]
    [SerializeField] private NetworkIdentity _netIdentity;
    [SerializeField] private PlayerCombatVitals _vitals;
    [Tooltip("외형의 몸 치수를 반영할 캐릭터 컨트롤러. 비우면 같은 오브젝트에서 자동 탐색한다.")]
    [SerializeField] private KinematicCharacterController _kcc;
    [Tooltip("장착 무기의 공격 수치를 주입할 히트박스. 비우면 자식 계층에서 자동 탐색한다.")]
    [SerializeField] private WeaponHitBox _weaponHitbox;
    [SerializeField] private WIP_GrowthFormulaData _growthFormulaData;  // 작성자: 남혜림 // 능력치 -> 상세스탯 계수를 받기 위해 추가 작성

    [Tooltip("무기 id별 애니메이터 오버라이드 컨트롤러 목록. WeaponData 시트에는 클립 참조를 담을 수 없어(자동 생성 파일) " +
             "여기 별도로 등록한다. 매핑이 없는 무기 id는 베이스 컨트롤러를 그대로 쓴다.")]
    [SerializeField] private WeaponAnimationSet[] _weaponAnimationSets;

    private Dictionary<int, WeaponAnimationSet> _animationSetsById;
    private PlayerActor _playerActor;

    private static readonly List<Player> _activePlayers = new List<Player>();  // 작성자: 남혜림  // 씬에 존재하는 모든 플레이어들의 저장 시점에 상태를 모으기 위해 추가 작성

    public PlayerStatsInfo playerStatsInfo { get; private set; }  // 작성자: 남혜림  // 싱글턴 패턴을 사용하지 않고 참조하기 위해 추가 작성

    // 작성자: 김형진  // InventoryInfo가 싱글턴이라 프로세스당 인벤토리가 하나뿐이었고, 그래서 플레이어별 인벤토리가 필요한 멀티플레이에서 성립하지 않았다.
    //                  playerStatsInfo와 같은 방식으로 Player가 인스턴스를 소유하도록 옮겼다.
    public InventoryInfo inventoryInfo { get; private set; }

    // 작성자: 김형진  // 장비도 인벤토리와 같은 이유로 싱글턴에서 Player 소유로 옮겼다.
    public PlayerEquipmentInfo playerEquipmentInfo { get; private set; }

    // 작성자: 김형진  // 퀘스트 보상 데이터(WIP_QuestDatabase)는 여기 두지 않는다 - 코옵에서 퀘스트는 파티 공통이라
    //                  플레이어마다 갈라지면 안 된다. 옵션과 같은 "전역 1개" 성격이라 DataManager가 들고 있는다
    //                  (DataManager.Instance.GetQuestDatabase()).

    // 작성자: 남혜림  // 멀티플레이를 진행할 때 각 플레이어별로 따로 저장하기 위한 배열 주소를 구분하기 위해 추가 작성
    [Header("Save 파티 슬롯")]
    [Tooltip("GameSaveInfo.players 배열에서 해당 플레이어가 차지하는 자리 [ 0 = 1P, 1 = 2P ]")]
    [SerializeField] private int _partySlotIndex = 0;

    [Header("Identity")]
    [Tooltip("불러올 플레이어 시트의 id. 조회에 실패하면 각 컴포넌트의 인스펙터 기본값으로 진행한다. " +
             "외형 프리팹도 이 값으로 고른다.")]
    [SerializeField] private int _playerId = LightKnightId;

    [Header("Visual (캐릭터 외형)")]
    [Tooltip("id별로 생성할 외형 프리팹 대응표. 같은 id를 여러 번 넣으면 먼저 있는 것이 쓰인다.")]
    [SerializeField] private PlayerVisualData[] _visualTable;

    /// <summary>현재 적용된 플레이어 시트 id.</summary>
    public int PlayerId => _playerId;

    public static IReadOnlyList<Player> ActivePlayers => _activePlayers;  // 작성자: 남혜림

    public int PartySlotIndex => _partySlotIndex;  // 작성자: 남혜림

    /// <summary>
    /// ApplyCharacter로 캐릭터가 확정될 때 발행한다 (인자는 확정된 시트 id).
    ///
    /// 필요한 이유: 서버가 정해준 id는 PlayerCharacterSync.OnStartClient에서 들어오는데,
    /// Mirror는 OnStartClient를 컴포넌트 배치 순서대로 호출한다. Player_Net 프리팹에서는
    /// PlayerNetworkAuthority가 PlayerCharacterSync보다 앞에 있어, 아군 통지를 받은 HUD가
    /// PlayerId를 읽는 시점에는 아직 프리팹 기본값이 들어 있다.
    /// 구독자는 붙는 시점에 PlayerId를 한 번 직접 읽고, 그 뒤 이 이벤트로 갱신하면 순서와 무관해진다.
    /// </summary>
    public event Action<int> OnCharacterApplied;

    /// <summary>현재 장착 무기의 시트 데이터. 미장착(맨손)이면 null.</summary>
    public WeaponData EquippedWeapon => _weaponData;

    // 현재 장착 무기. 장착 슬롯의 원본이며, 각 전투 컴포넌트에는 이 값에서 뽑은 수치를 밀어 넣는다.
    // 외부 노출은 읽기 전용 프로퍼티(EquippedWeapon)로만 한다.
    private WeaponData _weaponData;

    private bool _componentsCached;

    // 현재 생성해 둔 외형 인스턴스. 같은 외형을 두 번 만들지 않기 위한 판단에도 쓴다.
    private GameObject _visualInstance;

    // 외형 생성을 미루는 중인지. 네트워크 스폰에서 PlayerCharacterSync가 이 클래스의 Awake보다 먼저 켜 둔다.
    private bool _isVisualSuspended;

    // Start이 이미 지나갔는지. 캐릭터가 Start 뒤에 도착한 경우에도 수치 주입을 빠뜨리지 않기 위한 표시.
    private bool _hasStarted;

    #region LifeCycle

    private void Awake()
    {
        // Modifier: [playerStatsInfo 생성을 외형 생성보다 앞으로 옮김 / 외형 보류(_isVisualSuspended) 시 아래에서
        //            일찍 반환하는데, Start의 세이브 적용은 보류와 무관하게 돌아야 해서 playerStatsInfo가 그때도 있어야 한다 /
        //            외형과 의존 관계가 없는 초기화라 순서를 앞당겨도 기존 동작은 그대로다]
        playerStatsInfo = new PlayerStatsInfo(this);  // 작성자: 남혜림  // PlayerStatsInfo에게 Player를 주입해 주기 위해 작성

        // 작성자: 김형진  // 원래 InventoryInfo가 자기 Awake에서 스스로 세이브를 읽었다. MonoBehaviour를 떼면서 그 시점을 여기로 옮긴 것이라 로드 타이밍은 이전과 같다.
        //                  Start가 아니라 Awake인 이유: Start의 세이브 적용 블록은 WIP_GameSaveManager가 없으면 일찍 반환하는데,
        //                  인벤토리는 그 매니저와 무관하고 세이브 매니저가 없는 씬(인벤토리/장비 테스트 씬)에서도 로드돼야 한다.
        //                  아래 _isVisualSuspended 조기 반환보다 앞에 두는 것도 playerStatsInfo와 같은 이유다.
        inventoryInfo = new InventoryInfo(this);
        inventoryInfo.ApplyFromSaveData(DataManager.Instance.LoadInventoryInfo());  // 세이브가 없으면(null) 기본 슬롯으로 시작한다

        // 작성자: 김형진  // 장비는 반드시 인벤토리 다음에 만든다 - ApplyFromSaveData가 CheckAndUnequipMissingItems를 부르고,
        //                  그 안에서 이 플레이어의 inventoryInfo로 소모품 수량을 확인하기 때문이다.
        playerEquipmentInfo = new PlayerEquipmentInfo(this);
        playerEquipmentInfo.ApplyFromSaveData(DataManager.Instance.LoadPlayerEquipmentInfo());

        // 캐릭터를 서버가 정하는 경우 이 시점에는 아직 무엇을 만들지 모른다 - ApplyCharacter가 대신 만든다.
        // (SuspendVisualSpawn 주석에 왜 Awake에서 알 수 없는지 적어뒀다.)
        if (_isVisualSuspended) return;

        // 순서가 중요하다 - 외형을 먼저 만들어야 CacheComponents의 자식 탐색(히트박스)이 그것을 찾는다.
        SpawnVisual(_playerId);
        CacheComponents();
        ApplyVisualBody(); // 외형이 정해진 뒤, 그 몸 크기에 맞춰 캡슐을 맞춘다.
    }


    private void Start()
    {
        _hasStarted = true;

        // Modifier: [Initialize 호출을 조건부로 바꿈 / 외형이 아직 없으면 무기 히트박스가 없어 수치가 반만 들어가므로,
        //            그 경우는 ApplyCharacter가 외형을 만든 뒤 이어서 부른다 / 아래 세이브 적용 블록은 외형과
        //            무관하므로 조건 밖에 그대로 두어 기존 동작을 유지한다]
        if (!_isVisualSuspended || _visualInstance != null) Initialize(_playerId);

        // 작성자: 남혜림
        // Modifier: [WIP_GameSaveManager.Instance 경유 -> DataManager.Instance.CurrentSaveInfo 직접 조회 /
        //            현재 슬롯을 들고 있는 주체가 DataManager로 바뀌었다 /
        //            "매니저가 씬에 없다"는 분기가 함께 사라진다 - DataManager는 지연 생성이라 항상 응답하고,
        //            슬롯을 아직 안 읽었다면 아래 CurrentSaveInfo == null 분기가 같은 폴백을 해준다]
        if (DataManager.Instance.CurrentSaveInfo == null)
        {
            Debug.LogError($"[{gameObject.name}] CurrentSaveInfo가 null입니다. LoadSlot()이 먼저 호출됐는지 확인하세요.");
            playerStatsInfo.InitDefaultStats();
            return;
        }

        PlayerInfoSaveData playerInfoData = DataManager.Instance.CurrentSaveInfo.players[_partySlotIndex];  // DataManager가 들고 있는 현재 슬롯에서 자신의 자리를 찾아 반영하도록 작성

        if (playerInfoData != null)
        {
            playerStatsInfo.ApplyFromSaveData(playerInfoData);
        } else
        {
            playerStatsInfo.InitDefaultStats();  // 해당 파티 슬롯 자리가 비어있음 = 신규 캐릭터
        }
    }

    #endregion


    #region SaveOnAble
    // 작성자: 남혜림
    private void OnEnable()
    {
        _activePlayers.Add(this);
    }


    // 작성자: 남혜림
    private void OnDisable()
    {
        _activePlayers.Remove(this);
    }
    #endregion


    #region Initialize

    /// <summary>
    /// 지정한 id의 시트 데이터로 플레이어를 초기화한다.
    /// 조회에 실패해도 진행을 막지 않는다 - 데이터가 없다고 플레이어가 못 움직이면 원인 파악이 더 어려워지기 때문에,
    /// 에러 로그만 남기고 인스펙터 기본값으로 동작시킨다.
    /// </summary>
    /// <param name="playerId">PlayerData 시트의 id (LightKnightId / DarkKnightId).</param>
    public void Initialize(int playerId)
    {
        CacheComponents();
        _playerId = playerId;

        PlayerData data = LoadPlayerData(playerId);
        if (data == null) return;

        // 작성자: 남혜림 // 플레이어의 상태 값을 받아오기 위해 추가 작성함
        if (playerStatsInfo != null)
        {
            playerStatsInfo.OnStatsChanged += HandleLevelStateChanged;
            ApplyGrowthStats(data);
        }

        // _vitals.ApplyPlayerData(data);
        EquipWeapon(data.baseWeaponId);
    }


    /// <summary>시트에서 플레이어 데이터를 조회한다. 실패 원인별로 에러를 남기고 null을 반환한다.</summary>
    private PlayerData LoadPlayerData(int playerId)
    {
        if (DataManager.Instance == null)
        {
            Debug.LogError($"[{gameObject.name}] DataManager가 없습니다. 씬에 DataManager 오브젝트를 배치했는지 확인하세요.", this);
            return null;
        }

        return DataManager.Instance.GetPlayerById(playerId); // 실패 시 내부에서 에러 로그 후 null 반환.
    }


    private void CacheComponents()
    {
        if (_componentsCached) return;

        if(_netIdentity == null) _netIdentity = GetComponentInParent<NetworkIdentity>();
        if (_vitals == null) _vitals = GetComponent<PlayerCombatVitals>();
        if (_kcc == null) _kcc = GetComponent<KinematicCharacterController>();
        // 히트박스는 외형(Visual) 안의 무기 본에 붙어 있고, 조립 상태에 따라 꺼져 있을 수 있으므로 비활성 포함으로 탐색한다.
        if (_weaponHitbox == null) _weaponHitbox = GetComponentInChildren<WeaponHitBox>(true);
        // 이 시점(SpawnVisual 이후)에는 외형이 이미 있으므로 항상 찾아진다 - EquipWeapon이 이 메서드를
        // 먼저 호출하고 나서 무기 애니메이터 오버라이드를 적용하는 순서에 의존한다.
        if (_playerActor == null) _playerActor = GetComponentInChildren<PlayerActor>();

        _componentsCached = true;

        
    }


    // 작성자: 남혜림 // Player Level State 값을 변경해 적용하기 위해 작성
    private void HandleLevelStateChanged()
    {
        PlayerData playerData = LoadPlayerData(_playerId);
        
        if (playerData == null)
        {
            return;
        }

        ApplyGrowthStats(playerData);
    }

    
    private void ApplyGrowthStats(PlayerData playerData)
    {
        PlayerStats playerStats = new PlayerStats();
        playerStats.ApplyFrom(playerData);  // 시트 원본 복사
        playerStats.ApplyLevelGrowth(playerStatsInfo, _growthFormulaData);  // 레벨 성장 값 환산
        _vitals.ApplyStats(playerStats);  // 전투 쪽 전달
    }

    #endregion


    #region Visual

    /// <summary>현재 생성된 외형 인스턴스. 아직 만들어지지 않았으면 null.</summary>
    public GameObject VisualInstance => _visualInstance;

    /// <summary>
    /// 지정한 id에 해당하는 외형 프리팹을 이 오브젝트의 자식으로 생성한다.
    /// 이미 외형이 붙어 있으면 생성하지 않고 그것을 그대로 쓴다 - 캐릭터를 고정해 둔 Variant나
    /// 외형을 직접 배치한 테스트 씬에서 같은 캐릭터가 두 벌 생기는 것을 막는다.
    /// 위치·회전은 부모에 그대로 맞춘다 - 외형이 어긋나 있으면 콜라이더(부모)와 보이는 몸이 따로 놀기 때문에,
    /// 프리팹에 남아있을 수 있는 저작 시점의 오프셋을 여기서 지운다.
    /// </summary>
    /// <param name="playerId">외형을 고를 기준이 되는 시트 id.</param>
    private void SpawnVisual(int playerId)
    {
        if (_visualInstance != null) return; // 이 클래스가 이미 만들어 둔 경우.

        // 미리 배치해 둔 외형이 있는지 확인한다. 판별 기준을 PlayerActor로 삼는 이유는
        // 외형을 외형이게 하는 것이 Animator와 PlayerActor이기 때문이고,
        // PlayerController도 같은 방식으로 Actor를 찾으므로 양쪽이 같은 대상을 가리키게 된다.
        // 비활성을 포함하지 않는 것도 PlayerController와 맞춘 것 - 여기서만 꺼진 외형을 인정하면
        // 이쪽은 생성을 건너뛰는데 저쪽은 찾지 못해 참조가 비는 어긋남이 생긴다.
        PlayerActor placedActor = GetComponentInChildren<PlayerActor>();
        if (placedActor != null)
        {
            _visualInstance = placedActor.gameObject;
            Util.Log($"[{gameObject.name}] 외형({_visualInstance.name})이 이미 있어 생성을 건너뜁니다. " +
                     $"id {playerId}에 등록된 외형과 다를 수 있으니 의도한 조립인지 확인하세요.");
            return;
        }

        GameObject prefab = FindVisualPrefab(playerId);
        if (prefab == null)
        {
            Debug.LogError($"[{gameObject.name}] id {playerId}에 해당하는 외형 프리팹이 없습니다. " +
                           "Visual Table에 id와 프리팹을 등록하세요 - 외형이 없으면 Animator와 PlayerActor도 없어 " +
                           "이동/공격이 동작하지 않습니다.", this);
            return;
        }

        _visualInstance = Instantiate(prefab, transform, false);
        _visualInstance.transform.localPosition = Vector3.zero;
        _visualInstance.transform.localRotation = Quaternion.identity;
    }


    /// <summary>
    /// 외형이 선언한 몸 치수를 캐릭터 컨트롤러에 반영한다.
    /// 체형이 다른 캐릭터를 같은 캡슐로 굴리면 발이 뜨거나 몸이 벽을 파고들기 때문에, 외형이 바뀔 때마다 맞춘다.
    /// 선언이 없으면 기존 캡슐 값을 그대로 두고 경고만 남긴다 - 임의로 추정해 넣으면 틀린 값이 조용히 굳는다.
    /// </summary>
    private void ApplyVisualBody()
    {
        if (_visualInstance == null) return; // 외형 생성 실패는 SpawnVisual이 이미 알렸다.

        PlayerVisualBody body = _visualInstance.GetComponent<PlayerVisualBody>();
        if (body == null)
        {
            Debug.LogWarning($"[{gameObject.name}] 외형({_visualInstance.name})에 PlayerVisualBody가 없어 " +
                             "캡슐 크기를 기존 값 그대로 사용합니다. 체형이 다른 캐릭터면 발이 뜨거나 벽에 끼일 수 있습니다.", this);
            return;
        }

        if (_kcc == null)
        {
            Debug.LogError($"[{gameObject.name}] KinematicCharacterController를 찾지 못해 캡슐 크기를 반영하지 못했습니다.", this);
            return;
        }

        _kcc.ApplyCapsuleSize(body.Radius, body.Height, body.Center);
    }


    /// <summary>대응표에서 id에 맞는 외형 프리팹을 찾는다.</summary>
    /// <param name="playerId">찾을 시트 id.</param>
    /// <returns>등록된 프리팹. 없으면 null.</returns>
    private GameObject FindVisualPrefab(int playerId)
    {
        if (_visualTable == null) return null;

        for (int i = 0; i < _visualTable.Length; i++)
        {
            if (_visualTable[i].PlayerId != playerId) continue;

            return _visualTable[i].VisualPrefab;
        }

        return null;
    }

    #endregion


    #region HUD Icon

    /// <summary>
    /// PlayerId에 해당하는 HUD 아이콘을 Resources/Sprite에서 찾아온다.
    /// 로비 캐릭터 선택 화면에 이미 있는 WhiteIcon/BlackIcon을 그대로 재사용한다 - HUD를 만들 때마다
    /// 스프라이트를 인스펙터에 따로 끌어다 둘 필요가 없도록 파일명을 시트 id에 고정해 두는 것이다.
    /// 표 밖의 id(전투 테스트용 999/998 등)면 null.
    /// </summary>
    /// <param name="playerId">찾을 시트 id.</param>
    /// <returns>Resources에서 찾은 스프라이트. 표 밖이거나 리소스가 없으면 null.</returns>
    public static Sprite GetIcon(int playerId)
    {
        string resourceName = playerId switch
        {
            LightKnightId => "WhiteIcon",
            DarkKnightId => "BlackIcon",
            _ => null,
        };

        return resourceName != null ? Resources.Load<Sprite>($"Sprite/{resourceName}") : null;
    }

    #endregion


    #region Network Handoff

    /// <summary>
    /// 외형 생성을 ApplyCharacter까지 미루게 한다. PlayerCharacterSync가 이 클래스의 Awake보다
    /// 먼저(실행 순서 -200) 부른다.
    ///
    /// 이런 장치가 필요한 이유: Mirror는 스폰된 오브젝트를 활성화한 뒤에야 SyncVar 페이로드를 적용한다
    /// (NetworkClient.ApplySpawnPayload - 활성화가 페이로드 적용보다 앞선다). 즉 어떤 방법을 쓰든
    /// 서버가 정해준 캐릭터 id는 이 클래스의 Awake보다 늦게 도착한다.
    /// 그렇다고 Awake에서 기본값으로 아무거나 만들어 두면, 나중에 그것을 부수고 다시 만들어야 하고
    /// 그 사이에 잘못된 캐릭터가 한 프레임 보인다. 그래서 "아무것도 만들지 않고 기다린다"를 택했다.
    ///
    /// 이 메서드를 부르지 않는 기존 프리팹(싱글플레이·테스트 씬)은 예전 그대로 Awake에서 외형을 만든다.
    /// </summary>
    public void SuspendVisualSpawn()
    {
        if (_visualInstance != null) return; // 이미 만든 뒤라면 미룰 것이 없다.

        _isVisualSuspended = true;
    }


    /// <summary>
    /// 서버가 정해준 캐릭터로 외형을 만들고 초기화까지 마친다. 미뤄둔 Awake의 몫을 여기서 대신 치른다.
    /// 두 번 이상 불려도 처음 한 번만 만든다 - 호스트에서는 OnStartServer와 OnStartClient가 모두 지나간다.
    /// </summary>
    /// <param name="playerId">생성할 캐릭터의 시트 id (LightKnightId / DarkKnightId).</param>
    public void ApplyCharacter(int playerId)
    {
        if (_visualInstance != null) return;

        _playerId = playerId;

        // Awake가 하던 순서를 그대로 따른다 - 외형이 먼저 있어야 히트박스 탐색과 캡슐 보정이 의미를 갖는다.
        SpawnVisual(playerId);
        CacheComponents();
        ApplyVisualBody();

        // 외형에 딸린 참조(PlayerActor·히트박스)는 다른 컴포넌트들이 자기 Awake에서 이미 한 번 찾아봤고,
        // 그때는 없었다. 여기서 다시 찾게 하지 않으면 그 참조가 null인 채로 굳는다.
        RebindVisualDependents();

        // Start을 이미 지나쳤다면 수치 주입을 건너뛴 상태다 - 여기서 이어 붙인다.
        if (_hasStarted) Initialize(playerId);

        // 외형·수치가 다 붙은 뒤에 알린다 - 구독자(HUD 아이콘 등)가 확정된 상태를 보게 하기 위함.
        OnCharacterApplied?.Invoke(playerId);
    }


    /// <summary>
    /// 외형이 늦게 생겼다는 것을 외형 의존 컴포넌트들에게 알린다.
    ///
    /// 셋 다 자기 Awake(또는 OnStartClient)에서 PlayerActor를 한 번 찾아보고 끝내므로, 그때 외형이
    /// 없었다면 그 참조는 null인 채로 굳는다. 특히 PlayerNetworkSync를 빠뜨리면 원격 캐릭터의
    /// 이동 블렌드와 단발 동작이 통째로 멎는다.
    ///
    /// 찾는 범위가 다른 이유: PlayerController·PlayerCombatEffectBinder는 이 컴포넌트와 같은
    /// 오브젝트(Player_Net/Player)에 있고, PlayerNetworkSync는 NetworkIdentity와 함께 루트에 있다.
    /// </summary>
    private void RebindVisualDependents()
    {
        PlayerController controller = GetComponent<PlayerController>();
        if (controller != null) controller.RebindPlayerActor();

        PlayerCombatEffectBinder binder = GetComponent<PlayerCombatEffectBinder>();
        if (binder != null) binder.RebindPlayerActor();

        PlayerNetworkSync networkSync = GetComponentInParent<PlayerNetworkSync>();
        if (networkSync != null) networkSync.RebindPlayerActor();
    }

    #endregion


    #region Equipment

    /// <summary>
    /// 무기를 장착하거나 교체한다. 초기 장착(baseWeaponId)과 런타임 교체(장비 UI·세이브 로드)가 이 경로를 공유한다.
    /// 공격자측 수치(공격력·포이즈 데미지)는 히트박스로, 방어자측 수치(가드 강인도)는 CombatVitals로 나뉘어 들어간다.
    /// </summary>
    /// <param name="weaponId">WeaponData 시트의 id. 0이면 미장착(맨손)으로 되돌린다.</param>
    /// <returns>요청한 상태를 반영했으면 true, 시트 조회에 실패해 이전 장착이 그대로 유지되면 false.</returns>
    public bool EquipWeapon(int weaponId)
    {
        CacheComponents();

        if (weaponId == UnequippedWeaponId)
        {
            Unequip();
            return true;
        }

        // 외부(장비 UI·세이브 로드)에서도 호출되는 진입점이라 DataManager 존재를 여기서 다시 확인한다.
        if (DataManager.Instance == null)
        {
            Debug.LogError($"[{gameObject.name}] DataManager가 없어 무기(id {weaponId})를 장착하지 못했습니다.", this);
            return false;
        }

        WeaponData weapon = DataManager.Instance.GetWeaponById(weaponId); // 실패 시 내부에서 에러 로그 후 null 반환.
        if (weapon == null) return false;

        _weaponData = weapon;
        _vitals.EquipWeapon(weapon);
        ApplyDamageSource(weapon.attackPower, weapon.poiseDamage);
        ApplyWeaponAnimationSet(weaponId);

        return true;
    }


    /// <summary>
    /// 무기를 해제하고 맨손 수치로 되돌린다.
    /// 해제 후에도 히트박스에 이전 무기의 공격력이 남으면 안 되므로, 시트의 플레이어 기본 수치를 다시 주입한다.
    /// </summary>
    public void Unequip()
    {
        CacheComponents();

        _weaponData = null;
        _vitals.EquipWeapon(null); // 장착 참조 해제 + 가드 강인도를 인스펙터 기본값으로 복구.

        PlayerStats stats = _vitals.Stats;
        ApplyDamageSource(stats.AttackPower, stats.PoiseDamage);
        ApplyWeaponAnimationSet(UnequippedWeaponId);
    }


    /// <summary>공격자측 수치를 히트박스에 밀어 넣는다. 히트박스가 없는 조립이면 경고만 남기고 진행한다.</summary>
    private void ApplyDamageSource(float attack, float poiseDamage)
    {
        if (_weaponHitbox == null)
        {
            Debug.LogWarning($"[{gameObject.name}] WeaponHitBox를 찾지 못해 공격 수치를 주입하지 못했습니다. " +
                             "히트박스가 자식 계층에 있는지 확인하세요.", this);
            return;
        }

        _weaponHitbox.SetDamageSource(attack, poiseDamage);
    }


    /// <summary>
    /// 무기 id에 매핑된 오버라이드 컨트롤러를 PlayerActor에 적용한다. 매핑이 없으면(맨손·등록 누락)
    /// PlayerActor가 알아서 베이스 컨트롤러로 되돌린다 - 여기서는 무엇을 찾았는지만 넘긴다.
    ///
    /// 주의: 이 메서드는 대기 상태에서 호출된다는 전제다 (초기 장착·장비 UI 교체). 전투 행동 중
    /// 무기를 바꾸는 경로가 생기면, 그 경로가 먼저 IsGroundActionBlocked류로 안전한 시점인지
    /// 확인한 뒤 이 메서드를 불러야 한다 - 안 그러면 재생 중이던 모션이 끊긴다.
    /// </summary>
    private void ApplyWeaponAnimationSet(int weaponId)
    {
        if (_playerActor == null) return;

        BuildAnimationSetLookupIfNeeded();

        AnimatorOverrideController overrideController = null;
        if (_animationSetsById.TryGetValue(weaponId, out WeaponAnimationSet set)) overrideController = set.OverrideController;

        _playerActor.ApplyAnimatorOverride(overrideController);
    }


    /// <summary>무기 id → WeaponAnimationSet 조회 테이블을 처음 필요할 때 한 번만 만든다.</summary>
    private void BuildAnimationSetLookupIfNeeded()
    {
        if (_animationSetsById != null) return;

        _animationSetsById = new Dictionary<int, WeaponAnimationSet>();
        if (_weaponAnimationSets == null) return;

        foreach (WeaponAnimationSet set in _weaponAnimationSets)
        {
            if (set == null) continue;
            _animationSetsById[set.WeaponId] = set;
        }
    }

    #endregion
}
