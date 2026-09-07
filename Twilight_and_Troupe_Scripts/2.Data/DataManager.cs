using System;
using System.Collections.Generic;
using UnityEngine;
using Newtonsoft.Json;
using System.Globalization;
using System.IO;  // 작성자: 김형진  // InventoryInfo가 직접 하던 파일 저장/불러오기를 이 클래스로 옮기면서 추가

/// <summary>
/// 정적 데이터(JSON) 로드/조회 전담 매니저.
/// - Resources/Data/*.json 을 부트 시 1회 로드해 딕셔너리로 캐싱한다. 스폰마다 파일을 읽지 않는다.
/// - "정적 데이터 = 로컬 JSON, 세이브/파티 데이터 = Firestore" 경계를 지킨다. 몬스터 스탯을 Firestore에 넣지 말 것.
/// - 로드/파싱 실패는 조용히 넘기지 않고 에러로 크게 알린다 (런타임 이상동작보다 부트 실패가 낫다).
/// - 조회는 id(int)가 정식 키, 이름(string)은 편의 조회. 시스템 간 참조(세이브/드랍 등)는 id를 쓴다.
/// </summary>
public class DataManager : MonoBehaviour
{
    // 지연 탐색 싱글턴: Awake 실행 순서에 의존하지 않는다.
    // 다른 스크립트의 OnEnable(예: Enemy.ResetAll)이 이 매니저의 Awake보다 먼저 실행돼도,
    // Instance 접근 시점에 씬에서 찾아 초기화하므로 항상 응답한다.
    private static DataManager _instance;
    public static DataManager Instance
    {
        get
        {
            if (_instance == null)
            {
                _instance = FindFirstObjectByType<DataManager>();
                // 구버전 Unity(2021 초기 이하)에서 컴파일 에러가 나면 위 줄을 FindObjectOfType<DataManager>()로 교체.
            }

            // 수정자: 상후 [씬에서 못 찾았을 때 새로 만드는 분기 추가 / 옵션 접근(GetOptionInfo)이 Managers 프리팹이 없는 로비 씬에서도 필요해져서 / DontDestroyOnLoad로 이후 씬까지 유지]
            if (_instance == null)
            {
                GameObject go = new GameObject(nameof(DataManager));
                _instance = go.AddComponent<DataManager>();
            }

            return _instance;
        }
    }

    // Resources 기준 경로 (.json 확장자 제외). 컨버터 저장 시 파일명을 이와 맞춘다.
    private const string EnemyDataPath = "Data/EnemyData";
    // 작성자 : 박해령
    private const string WeaponDataPath = "Data/WeaponData";
    private const string ItemDataPath = "Data/ItemData";
    private const string TalismanDataPath = "Data/TalismanData";
    private const string PlayerDataPath = "Data/PlayerData";
    private const string LevelGrowthPath = "Data/LevelGrowth";  // 작성자: 남혜림  // LevelGrowth 파일 추가를 위해 추가 작성

    private Dictionary<int, EnemyData> _EnemysById;
    private Dictionary<string, EnemyData> _EnemysByName;

    private Dictionary<int, WeaponData> _WeaponsById;
    private Dictionary<string, WeaponData> _WeaponsByName;

    private Dictionary<int, ItemData> _ItemsById;
    private Dictionary<string, ItemData> _ItemsByName;

    private Dictionary<int, TalismanData> _TalismansById;
    private Dictionary<string, TalismanData> _TalismansByName;

    private Dictionary<int, PlayerData> _PlayersById;
    private Dictionary<string, PlayerData> _PlayersByName;

    private Dictionary<int, LevelGrowth> _LevelsById;  // 작성자: 남혜림

    // 작성자: 상후 [필드 추가 / 옵션 데이터도 다른 데이터처럼 DataManager를 통해 접근하도록 통합]
    private GameOptionsData _optionInfo;

    public bool IsLoaded { get; private set; }

    private void Awake()
    {
        if (_instance != null && _instance != this)
        {
            // 수정자: 상후 [Destroy(gameObject) → Destroy(this) / 로비에서 먼저 만들어진 DataManager가 살아있는 채로 인게임 씬의 Managers 프리팹(DataManager+CombatManager 동일 오브젝트)이 로드되면, 오브젝트 전체를 지워 CombatManager까지 같이 사라지는 문제 / 중복된 이 컴포넌트만 제거하도록]
            Destroy(this);
            return;
        }
        _instance = this;
        DontDestroyOnLoad(gameObject);

        EnsureLoaded(); // 아무도 먼저 조회하지 않았다면 여기서 로드된다.
    }

    /// <summary>
    /// 데이터가 아직 로드되지 않았으면 로드한다. 몇 번을 불러도 안전하다(멱등).
    /// Awake와 각 조회 메서드 양쪽에서 호출해, 누가 먼저 실행되든 데이터가 준비되게 한다.
    /// (Resources.Load는 Awake 이전 시점에도 동작하므로 지연 로드에 문제가 없다.)
    /// </summary>
    private void EnsureLoaded()
    {
        if (IsLoaded) return;

        LoadEnemys();
        // TODO: LoadWeapons(), LoadStatusEffects() 등 시트가 늘어나면 같은 방식으로 추가.
        LoadWeapons();
        LoadItems();
        LoadTalismans();
        LoadPlayers();
        LoadLevelGrowth();  // 작성자: 남혜림
        LoadOptionInfo();  // 작성자: 상후 [다른 데이터처럼 EnsureLoaded에서 같이 로드하도록 추가]

        IsLoaded = true;
    }


    #region EnemyData
    private void LoadEnemys()
    {
        _EnemysById = new Dictionary<int, EnemyData>();
        _EnemysByName = new Dictionary<string, EnemyData>(StringComparer.OrdinalIgnoreCase);

        TextAsset json = Resources.Load<TextAsset>(EnemyDataPath);
        if (json == null)
        {
            Debug.LogError($"[DataManager] 몬스터 데이터 파일이 없습니다: Resources/{EnemyDataPath}.json " +
                           "(컨버터로 변환한 JSON을 이 경로에 두세요.)");
            return;
        }

        List<EnemyData> list;
        try
        {
            list = JsonConvert.DeserializeObject<List<EnemyData>>(json.text);
        }
        catch (Exception e)
        {
            Debug.LogError($"[DataManager] 몬스터 데이터 파싱 실패: {e.Message}");
            return;
        }

        if (list == null || list.Count == 0)
        {
            Debug.LogError("[DataManager] 몬스터 데이터가 비어 있습니다. 시트 중간에 빈 행이 있어 잘렸는지 확인하세요.");
            return;
        }

        foreach (EnemyData data in list)
        {
            if (_EnemysById.ContainsKey(data.id))
            {
                Debug.LogError($"[DataManager] 몬스터 id 중복: {data.id} ('{data.displayName}') - 뒤의 행을 무시합니다.");
                continue;
            }
            _EnemysById.Add(data.id, data);

            if (!string.IsNullOrEmpty(data.name))
            {
                if (_EnemysByName.ContainsKey(data.name))
                    Debug.LogError($"[DataManager] 몬스터 name 중복: '{data.name}' (id {data.id}) - 이름 조회에서 제외합니다.");
                else
                    _EnemysByName.Add(data.name, data);
            }

            // 부트 검증: 시트의 patternId 오타를 스폰 시점이 아니라 지금 잡는다.
            if (!EnemyPatternFactory.IsRegistered(data.patternId))
            {
                Debug.LogError($"[DataManager] 등록되지 않은 patternId: '{data.patternId}' " +
                               $"(몬스터 id {data.id} '{data.displayName}'). 시트 오타 또는 팩토리 등록 누락.");
            }
            Util.Log($"{data.id} ('{data.displayName}' '{data.name}'");
        }

        Debug.Log($"[DataManager] 몬스터 데이터 {_EnemysById.Count}건 로드 완료.");
    }

    /// <summary>id로 몬스터 데이터를 조회한다. 없으면 에러 로그 후 null.</summary>
    public EnemyData GetEnemyById(int id)
    {
        EnsureLoaded(); // Awake보다 먼저 조회돼도 안전.
        if (_EnemysById != null && _EnemysById.TryGetValue(id, out EnemyData data)) return data;
        Debug.LogError($"[DataManager] 몬스터 id {id} 를 찾을 수 없습니다.");
        return null;
    }

    /// <summary>영문 내부명(name 컬럼)으로 조회한다. 대소문자 무시. 없으면 에러 로그 후 null.</summary>
    public EnemyData GetEnemyByName(string name)
    {
        if (string.IsNullOrEmpty(name)) return null;
        EnsureLoaded(); // Awake보다 먼저 조회돼도 안전.
        if (_EnemysByName != null && _EnemysByName.TryGetValue(name, out EnemyData data)) return data;
        Debug.LogError($"[DataManager] 몬스터 name '{name}' 을 찾을 수 없습니다. (Enemy의 _enemyId와 시트 name 컬럼 대조)");
        return null;
    }

    #endregion

    #region WeaponData
    private void LoadWeapons()
    { 
        _WeaponsById = new Dictionary<int, WeaponData> ();
        _WeaponsByName = new Dictionary<string, WeaponData> (StringComparer.OrdinalIgnoreCase);

        TextAsset json = Resources.Load<TextAsset>(WeaponDataPath);
        if (json == null)
        {
            Debug.LogError($"[DataManager] 무기 데이터 파일이 없음 : Resources/{WeaponDataPath}.json");
            return;
        }

        List<WeaponData> list;
        try
        {
            list = JsonConvert.DeserializeObject<List<WeaponData>>(json.text);
        }
        catch (Exception e)
        {
            Debug.LogError($"[DataManager] 무기 데이터 파싱 실패 : {e.Message}");
            return;
        }

        if (list == null || list.Count == 0)
        {
            Debug.LogError("[DataManager] 무기 데이터가 비어 있습니다.");
            return;
        }

        foreach (WeaponData data in list)
        {
            if (data.id <= 0) continue; // 비어있는 행 스킵

            if (_WeaponsById.ContainsKey(data.id))
            {
                Debug.LogError($"[DataManager] 무기 id 중복 : {data.id} ('{data.displayName}')");
                continue;
            }
            _WeaponsById.Add(data.id, data);

            if (!string.IsNullOrEmpty(data.name))
            {
                if (_WeaponsByName.ContainsKey(data.name))
                    Debug.LogError($"[DataManager] 무기 name 중복 : '{data.name}' (id {data.id})");
                else
                    _WeaponsByName.Add(data.name, data);
            }
        }
        Debug.Log($"[DataManager] 무기 데이터 {_WeaponsById.Count}건 로드 완료.");
    }

    public WeaponData GetWeaponById(int id)
    {
        EnsureLoaded();
        if (_WeaponsById != null && _WeaponsById.TryGetValue(id, out WeaponData data)) return data;
        Debug.LogError($"[DataManager] 무기 id {id}를 찾을 수 없습니다.");
        return null;
    }

    public WeaponData GetWeaponDataByName(string name)
    {
        if (string.IsNullOrEmpty(name)) return null;
        EnsureLoaded();
        if (_WeaponsByName != null && _WeaponsByName.TryGetValue(name, out WeaponData data)) return data;
        Debug.LogError($"[DataManager] 무기 name {name}을 찾을 수 없습니다.");
        return null;
    }
    #endregion

    #region ItemData
    private void LoadItems()
    {
        _ItemsById = new Dictionary<int, ItemData>();
        _ItemsByName = new Dictionary<string, ItemData>(StringComparer.OrdinalIgnoreCase);

        TextAsset json = Resources.Load<TextAsset>(ItemDataPath);
        if (json == null)
        {
            Debug.LogError($"[DataManager]  아이템 데이터 파일이 없습니다 : Resources/{ItemDataPath}.json");
            return;
        }

        List<ItemData> list;
        try
        {
            list = JsonConvert.DeserializeObject<List<ItemData>>(json.text);
        }
        catch (Exception e)
        {
            Debug.LogError($"[DataManager] 아이템 데이터 파싱 실패 : {e.Message}");
            return;
        }

        if (list == null || list.Count == 0)
        {
            Debug.LogError("[DataManager] 아이템 데이터가 비어 있습니다");
            return;
        }

        foreach (ItemData data in list)
        {
            if (data.id <= 0) continue;

            if (_ItemsById.ContainsKey(data.id))
            {
                Debug.LogError($"[DataManager] 아이템 id 중복 : {data.id} ('{data.displayName}')");
                continue;
            }
            _ItemsById.Add(data.id, data);

            if (!string.IsNullOrEmpty(data.name))
            {
                if (_ItemsByName.ContainsKey(data.name))
                    Debug.LogError($"[DataManager] 아이템 name 중복 : '{data.name}' (id {data.id})");
                else
                    _ItemsByName.Add(data.name, data);
            }
        }
        Debug.Log($"[DataManager] 아이템 데이터 {_ItemsById.Count}건 로드 완료");
    }

    public ItemData GetItemById(int id)
    {
        EnsureLoaded();
        if (_ItemsById != null && _ItemsById.TryGetValue(id, out ItemData data)) return data;
        Debug.LogError($"[DataManager] 아이템 id '{id}'를 찾을 수 없습니다");
        return null;
    }

    public ItemData GetItemByName(string name)
    {
        if (string.IsNullOrEmpty(name)) return null;
        EnsureLoaded();
        if (_ItemsByName != null && _ItemsByName.TryGetValue(name, out ItemData data)) return data;
        Debug.LogError($"[DataManager] 아이템 name '{name}'을 찾을 수 없습니다");
        return null;
    }
    #endregion

    #region TalismanData
    private void LoadTalismans()
    {
        _TalismansById = new Dictionary<int, TalismanData>();
        _TalismansByName = new Dictionary<string, TalismanData>(StringComparer.OrdinalIgnoreCase);

        TextAsset json = Resources.Load<TextAsset>(TalismanDataPath);
        if (json == null)
        {
            Debug.LogError($"[DataManager] 탈리스만 데이터 파일이 없습니다 : Resources/{TalismanDataPath}.json");
            return;
        }

        List<TalismanData> list;
        try
        {
            list = JsonConvert.DeserializeObject<List<TalismanData>>(json.text);
        }
        catch (Exception e)
        {
            Debug.LogError($"[DataManager] 탈리스만 데이터 파싱 실패 : {e.Message}");
            return;
        }

        if (list == null || list.Count == 0)
        {
            Debug.LogError("[DataManager] 탈리스만 데이터가 비어 있습니다");
            return;
        }

        foreach (TalismanData data in list)
        {
            if (data.id <= 0) continue;

            if (_TalismansById.ContainsKey(data.id))
            {
                Debug.LogError($"[DataManager] 탈리스만 id 중복 : ('{data.displayName}')");
                continue;
            }
            _TalismansById.Add(data.id, data);

            if (!string.IsNullOrEmpty(data.name)) 
            {
                if (_TalismansByName.ContainsKey(data.name))
                    Debug.LogError($"[DataManager] 탈리스만 name 중복 : '{data.name}' (id {data.id})");
                else
                    _TalismansByName.Add(data.name, data);
            }
        }
        Debug.Log($"[DataManager] 탈리스만 데이터 {_TalismansById.Count}건 로드 완료");
    }

    public TalismanData GetTalismanById(int id)
    {
        EnsureLoaded();
        if (_TalismansById != null && _TalismansById.TryGetValue(id, out TalismanData data)) return data;
        Debug.LogError($"[DataManager] 탈리스만 id {id}를 찾을 수 없습니다");
        return null;
    }

    public TalismanData GetTalismanByName(string name)
    {
        if (string.IsNullOrEmpty(name)) return null;
        EnsureLoaded();
        if (_TalismansByName != null && _TalismansByName.TryGetValue(name, out TalismanData data)) return data;
        Debug.LogError($"[DataManager] 탈리스만 name {name}을 찾을 수 없습니다");
        return null;
    }

    #endregion

    #region PlayerData
    /// <summary>
    /// 플레이어 캐릭터(빛/어둠)의 기준 스탯을 로드한다.
    /// 여기 담기는 값은 레벨 성장 이전의 "원본"이며, 런타임 유효 스탯은 PlayerStats가 ApplyFrom으로 복사해 쓴다.
    /// </summary>
    private void LoadPlayers()
    {
        _PlayersById = new Dictionary<int, PlayerData>();
        _PlayersByName = new Dictionary<string, PlayerData>(StringComparer.OrdinalIgnoreCase);

        TextAsset json = Resources.Load<TextAsset>(PlayerDataPath);
        if (json == null)
        {
            Debug.LogError($"[DataManager] 플레이어 데이터 파일이 없습니다: Resources/{PlayerDataPath}.json " +
                           "(컨버터로 변환한 JSON을 이 경로에 두세요.)");
            return;
        }

        List<PlayerData> list;
        try
        {
            list = JsonConvert.DeserializeObject<List<PlayerData>>(json.text);
        }
        catch (Exception e)
        {
            Debug.LogError($"[DataManager] 플레이어 데이터 파싱 실패: {e.Message}");
            return;
        }

        if (list == null || list.Count == 0)
        {
            Debug.LogError("[DataManager] 플레이어 데이터가 비어 있습니다. 시트 중간에 빈 행이 있어 잘렸는지 확인하세요.");
            return;
        }

        foreach (PlayerData data in list)
        {
            if (data.id <= 0) continue; // 비어있는 행 스킵

            if (_PlayersById.ContainsKey(data.id))
            {
                Debug.LogError($"[DataManager] 플레이어 id 중복: {data.id} ('{data.displayName}') - 뒤의 행을 무시합니다.");
                continue;
            }
            _PlayersById.Add(data.id, data);

            if (!string.IsNullOrEmpty(data.name))
            {
                if (_PlayersByName.ContainsKey(data.name))
                    Debug.LogError($"[DataManager] 플레이어 name 중복: '{data.name}' (id {data.id}) - 이름 조회에서 제외합니다.");
                else
                    _PlayersByName.Add(data.name, data);
            }
        }

        Debug.Log($"[DataManager] 플레이어 데이터 {_PlayersById.Count}건 로드 완료.");
    }

    /// <summary>id로 플레이어 데이터를 조회한다. 없으면 에러 로그 후 null.</summary>
    public PlayerData GetPlayerById(int id)
    {
        EnsureLoaded(); // Awake보다 먼저 조회돼도 안전.
        if (_PlayersById != null && _PlayersById.TryGetValue(id, out PlayerData data)) return data;
        Debug.LogError($"[DataManager] 플레이어 id {id} 를 찾을 수 없습니다.");
        return null;
    }

    /// <summary>영문 내부명(name 컬럼)으로 조회한다. 대소문자 무시. 없으면 에러 로그 후 null.</summary>
    public PlayerData GetPlayerByName(string name)
    {
        if (string.IsNullOrEmpty(name)) return null;
        EnsureLoaded(); // Awake보다 먼저 조회돼도 안전.
        if (_PlayersByName != null && _PlayersByName.TryGetValue(name, out PlayerData data)) return data;
        Debug.LogError($"[DataManager] 플레이어 name '{name}' 을 찾을 수 없습니다. (시트 name 컬럼과 대조)");
        return null;
    }

    #endregion

    #region LevelGrowth
    // 작성자: 남혜림
    private void LoadLevelGrowth()
    {
        _LevelsById = new Dictionary<int, LevelGrowth>();

        TextAsset json = Resources.Load<TextAsset>(LevelGrowthPath);

        if (json == null)
        {
            Debug.LogError($"[DataManager] LevelGrowth 데이터 파일이 없습니다. 확인바랍니다. Resources/{LevelGrowthPath}.json");
            return;
        }

        List<LevelGrowth> levelList;

        try
        {
            levelList = JsonConvert.DeserializeObject<List<LevelGrowth>>(json.text);
        } catch (Exception e)
        {
            Debug.LogError($"[DataManager] LevelGrowth 데이터 파일 파싱에 실패했습니다. {e.Message}");
            return;
        }

        if (levelList == null || levelList.Count == 0)
        {
            Debug.LogError($"[Datamanager] LevelGrowth 데이터 파일이 비어있습니다.");
            return;
        }

        foreach (LevelGrowth data in levelList)
        {
            if (_LevelsById.ContainsKey(data.level))
            {
                Debug.LogError($"[DataManager] LevelGrowth 데이터 Level 중복입니다. {data.level} 뒤의 행을 무시합니다.");
                continue;
            }

            _LevelsById.Add(data.level, data);
        }

        Util.Log($"[DataManager] LevelGrowth 데이터 {_LevelsById.Count}건 로드 완료 했습니다.");
    }

    public LevelGrowth GetLevelGrowth(int level)
    {
        EnsureLoaded();

        if (_LevelsById != null && _LevelsById.TryGetValue(level, out LevelGrowth levelGrowth))
        {
            return levelGrowth;
        }

        Util.Log($"[DataManager] LevelGrowth 데이터 Level {level}을 찾을 수 없습니다. 확인바랍니다.");
        return null;
    }
    #endregion

    // 작성자: 상후 [영역 추가 / 옵션(볼륨/자동 락온 등) 접근을 다른 데이터 조회와 같은 방식(EnsureLoaded + DataManager.Instance.Get...)으로 통일하기 위해]
    #region OptionInfo
    /// <summary>
    /// 위 데이터들과 달리 Resources가 아니라 PlayerPrefs에서 로드한다 - 런타임에 값이 바뀌고 저장돼야 하기 때문.
    /// </summary>
    private void LoadOptionInfo()
    {
        _optionInfo = GameOptionsRepository.Load();
    }

    /// <summary>현재 옵션 값을 가져온다. 같은 세션 안에서는 항상 같은 인스턴스를 돌려준다.</summary>
    public GameOptionsData GetOptionInfo()
    {
        EnsureLoaded(); // Awake보다 먼저 조회돼도 안전.
        return _optionInfo;
    }

    /// <summary>GetOptionInfo()로 가져온 인스턴스를 그대로 수정한 뒤 이 메서드로 PlayerPrefs에 반영한다.</summary>
    public void SaveOptionInfo()
    {
        EnsureLoaded();
        GameOptionsRepository.Save(_optionInfo);
    }
    #endregion

    // 작성자: 김형진 [영역 추가 / InventoryInfo가 직접 하던 디스크 I/O를 이곳으로 모으기 위해]
    #region InventoryInfo
    /// <summary>
    /// 인벤토리 세이브 파일 경로. InventoryInfo가 들고 있던 것을 그대로 옮겼다 - 경로가 바뀌면 기존 세이브를 못 읽으므로 파일명을 유지한다.
    /// </summary>
    private string InventorySaveFilePath => Path.Combine(Application.persistentDataPath, "InventorySave.json");

    /// <summary>
    /// 인벤토리 세이브를 읽어 스키마 그대로 돌려준다. 파일이 없거나 손상됐으면 null.
    /// 위 데이터들과 달리 EnsureLoaded에 넣지 않는다 - 정적 데이터가 아니라 Player가 생길 때 필요한 값이고,
    /// 소유자가 Player(플레이어마다 별개)라서 부트 시점에 미리 하나 만들어 둘 대상이 아니다.
    /// 받은 쪽에서 InventoryInfo.ApplyFromSaveData로 넣는다 (null이면 기본 슬롯으로 폴백).
    /// </summary>
    public InventorySaveData LoadInventoryInfo()
    {
        if (File.Exists(InventorySaveFilePath))
        {
            try
            {
                string json = File.ReadAllText(InventorySaveFilePath);
                InventorySaveData saveData = JsonConvert.DeserializeObject<InventorySaveData>(json);

                if (saveData != null && saveData.slots != null && saveData.slots.Count > 0)
                {
                    Debug.Log($"[Inventory] 로컬 인벤토리 로드 성공 : {InventorySaveFilePath}");
                    return saveData;
                }
            }
            catch (Exception e)
            {
                Debug.LogError($"[Inventory] 로컬 인벤토리 파싱 실패 : {e.Message}");
            }
        }

        return null;
    }

    /// <summary>
    /// InventoryInfo.ToSaveData()로 뽑은 스키마를 디스크에 쓴다.
    /// InventoryInfo 클래스 자체를 받지 않는 것은, 세이브 스키마만 알면 되는 관계로 두기 위해서다
    /// (WIP_GameSaveManager가 PlayerInfoSaveData만 주고받는 것과 같은 결합도).
    /// </summary>
    public void SaveInventoryInfo(InventorySaveData saveData)
    {
        if (saveData == null)
        {
            Debug.LogError("[Inventory] 저장할 인벤토리 데이터가 null입니다.");
            return;
        }

        string json = JsonConvert.SerializeObject(saveData, Formatting.Indented);
        File.WriteAllText(InventorySaveFilePath, json);
    }
    #endregion

    // 작성자: 김형진 [영역 추가 / PlayerEquipmentInfo가 직접 하던 디스크 I/O를 이곳으로 모으기 위해. InventoryInfo와 같은 구조]
    #region PlayerEquipmentInfo
    /// <summary>
    /// 장비 세이브 파일 경로. PlayerEquipmentInfo가 들고 있던 것을 그대로 옮겼다 - 파일명을 바꾸면 기존 세이브를 못 읽는다.
    /// </summary>
    private string PlayerEquipmentSaveFilePath => Path.Combine(Application.persistentDataPath, "PlayerEquipmentSave.json");

    /// <summary>
    /// 장비 세이브를 읽어 스키마 그대로 돌려준다. 파일이 없거나 손상됐으면 null.
    /// 인벤토리와 같은 이유로 EnsureLoaded에 넣지 않는다 - 정적 데이터가 아니라 Player가 소유하는 값이다.
    /// </summary>
    public PlayerEquipmentSaveData LoadPlayerEquipmentInfo()
    {
        if (File.Exists(PlayerEquipmentSaveFilePath))
        {
            try
            {
                string json = File.ReadAllText(PlayerEquipmentSaveFilePath);
                PlayerEquipmentSaveData saveData = JsonConvert.DeserializeObject<PlayerEquipmentSaveData>(json);

                if (saveData != null && saveData.equipmentSlots != null && saveData.equipmentSlots.Count > 0)
                {
                    return saveData;
                }
            }
            catch (Exception e)
            {
                Debug.LogError($"[PlayerEquipment] 로컬 장비 데이터 파싱 실패 : {e.Message}");
            }
        }

        return null;
    }

    /// <summary>
    /// PlayerEquipmentInfo.ToSaveData()로 뽑은 스키마를 디스크에 쓴다.
    /// </summary>
    public void SavePlayerEquipmentInfo(PlayerEquipmentSaveData saveData)
    {
        if (saveData == null)
        {
            Debug.LogError("[PlayerEquipment] 저장할 장비 데이터가 null입니다.");
            return;
        }

        string json = JsonConvert.SerializeObject(saveData, Formatting.Indented);
        File.WriteAllText(PlayerEquipmentSaveFilePath, json);
    }
    #endregion

    // 작성자: 김형진 [영역 추가 / WIP_QuestDatabase의 static 상태를 걷어내면서 그 인스턴스를 둘 자리가 필요해서]
    #region QuestDatabase
    private WIP_QuestDatabase _questDatabase;

    /// <summary>
    /// 퀘스트 보상 데이터를 가져온다. 같은 세션 안에서는 항상 같은 인스턴스를 돌려준다.
    ///
    /// 인벤토리/장비와 달리 Player가 아니라 여기에 두는 이유: 코옵에서 퀘스트 진행과 보상은 파티 공통이라
    /// 플레이어마다 갈라지면 안 된다. 전역 1개라는 점에서 옵션(GetOptionInfo)과 같은 성격이다.
    ///
    /// 주의: 이것은 "프로세스당 1개"일 뿐이라 호스트와 게스트가 각자 자기 사본을 갖는다.
    /// 두 클라이언트가 같은 퀘스트 상태를 보려면 별도의 네트워크 동기화(호스트 권위)가 필요하다 - 아직 없다.
    ///
    /// 저장/불러오기도 아직 없다. 원래도 메모리 전용이었고 이번 작업에서 만들지 않았다.
    /// 세이브가 붙으면 다른 Info들처럼 이 영역에 Load/Save 메서드가 들어오고, 아래 생성 지점에서 적용하면 된다.
    /// </summary>
    public WIP_QuestDatabase GetQuestDatabase()
    {
        EnsureLoaded(); // 다른 조회 메서드와 같은 규칙을 지킨다.

        if (_questDatabase == null)
        {
            _questDatabase = new WIP_QuestDatabase();
        }

        return _questDatabase;
    }
    #endregion

    // 작성자: 김형진 [영역 추가 / WIP_GameSaveManager가 직접 하던 슬롯 파일 입출력과 현재 슬롯 보관을 이곳으로 모으기 위해.
    //                 네트워크 권한 판정(CanWriteToDisk)과 종료 시 자동 저장, 플레이어 상태 수집은 옮기지 않았다 -
    //                 그것들은 데이터가 아니라 정책·생명주기라서 WIP_GameSaveManager에 남는다.
    //                 덕분에 이 클래스는 계속 Mirror를 몰라도 된다 (기존 클래스는 네트워크를 모르게 두는 이 저장소의 원칙)]
    #region GameSaveInfo
    private const int GameSaveSlotCount = 4;
    private const string GameSaveFolderName = "SaveDatas";
    private const string GameSaveIndexFilename = "slots.index.json";

    private string GameSaveRoot => Path.Combine(Application.persistentDataPath, GameSaveFolderName);

    private string GameSaveSlotFolder(int slotIndex) => Path.Combine(GameSaveRoot, $"slot_{slotIndex}");

    private string GameSaveSlotPath(int slotIndex) => Path.Combine(GameSaveSlotFolder(slotIndex), "save.json");

    // 주의: 원본(WIP_GameSaveManager.SlotBackupPath)을 그대로 옮겼다. 폴더가 아니라 save.json 파일 아래를 가리키고 있어
    //       slot_N/save.json/save.bak가 된다. 이 상태로는 File.Replace가 실패해 "이미 저장 파일이 있는 슬롯"에 덮어쓰기가 되지 않는다.
    //       리팩토링과 버그 수정을 섞지 않기로 해서 고치지 않고 그대로 두었다. (별도 작업 필요)
    private string GameSaveSlotBackupPath(int slotIndex) => Path.Combine(GameSaveSlotPath(slotIndex), "save.bak");

    private string GameSaveIndexPath => Path.Combine(GameSaveRoot, GameSaveIndexFilename);

    /// <summary>
    /// 지금 플레이 중인 슬롯의 메모리 상태. 저장 시점에 이것을 디스크로 내보낸다.
    /// 값을 채워 넣는 것은 WIP_GameSaveManager이며(플레이어들에게서 수집), 여기서는 보관과 파일 입출력만 맡는다.
    /// </summary>
    public WIP_GameSaveInfo CurrentSaveInfo { get; private set; }

    /// <summary>세이브 루트 폴더를 보장한다. 원래 WIP_GameSaveManager.Awake가 하던 일을 실제 입출력 직전으로 옮겼다.</summary>
    private void EnsureGameSaveRoot()
    {
        Directory.CreateDirectory(GameSaveRoot);
    }

    /// <summary>
    /// 빈 세이브를 만든다. 저장하거나 CurrentSaveInfo에 넣지 않고 값만 돌려준다
    /// (게스트 클라이언트에 폴백으로 넘겨줄 때처럼, 보관하면 안 되는 경우가 있다).
    /// </summary>
    public WIP_GameSaveInfo CreateEmptyGameSave(int slotIndex)
    {
        string nowUtc = DateTime.UtcNow.ToString("O");

        return new WIP_GameSaveInfo
        {
            slotIndex = slotIndex,
            createdAtUtc = nowUtc,
            lastSavedAtUtc = nowUtc,
            playTimeSeconds = 0f,
        };
    }

    /// <summary>
    /// 슬롯 파일을 읽어 CurrentSaveInfo에 담고 돌려준다. 파일이 없으면 새 세이브, 손상됐으면 백업본으로 재시도한다.
    /// 권한 판정(게스트인지)은 호출하는 쪽(WIP_GameSaveManager)이 먼저 한다.
    /// </summary>
    public WIP_GameSaveInfo LoadGameSaveSlot(int slotIndex)
    {
        EnsureGameSaveRoot();

        string path = GameSaveSlotPath(slotIndex);

        if (!File.Exists(path))
        {
            Util.Log($"[GameSaveManager] slot_{slotIndex}에 저장 파일이 없습니다. 새로 저장합니다.");
            CurrentSaveInfo = CreateEmptyGameSave(slotIndex);  // 새로 파일을 만들기 위해 작성
            return CurrentSaveInfo;
        }

        try
        {
            WIP_GameSaveInfo save = JsonConvert.DeserializeObject<WIP_GameSaveInfo>(File.ReadAllText(path));

            if (save != null)
            {
                CurrentSaveInfo = save;
                return CurrentSaveInfo;
            }
        }
        catch (Exception e)
        {
            Util.LogWarning($"[GameSaveManager] slot_{slotIndex} 로드 실패, 백업 파일로 재시도합니다. : {e.Message}");
        }

        return LoadGameSaveSlotFromBackup(slotIndex);
    }

    /// <summary>백업본(.bak)으로 복구를 시도한다. 그것도 실패하면 빈 세이브로 시작한다.</summary>
    public WIP_GameSaveInfo LoadGameSaveSlotFromBackup(int slotIndex)
    {
        string bakPath = GameSaveSlotBackupPath(slotIndex);

        if (File.Exists(bakPath))
        {
            try
            {
                WIP_GameSaveInfo save = JsonConvert.DeserializeObject<WIP_GameSaveInfo>(File.ReadAllText(bakPath));

                if (save != null)
                {
                    Util.Log($"[GameSaveManager] slot_{slotIndex} 백업 파일을 복구했습니다.");
                    CurrentSaveInfo = save;
                    return CurrentSaveInfo;
                }
            }
            catch (Exception e)
            {
                Util.LogWarning($"[GameSaveManager] slot_{slotIndex} 백업 파일도 손상되었습니다. : {e.Message}");
            }
        }

        Util.LogWarning($"[GameSaveManager] slot_{slotIndex} 본 파일, 백업 파일 모두 실패했습니다. 신규 파일로 저장합니다.");
        CurrentSaveInfo = CreateEmptyGameSave(slotIndex);
        return CurrentSaveInfo;
    }

    /// <summary>
    /// 슬롯을 디스크에 쓰고 인덱스의 해당 항목을 갱신한다.
    /// 저장할 값(플레이어 상태·플레이 시간)은 호출하는 쪽이 미리 채워 둔다.
    /// </summary>
    public void SaveGameSaveSlot(WIP_GameSaveInfo saveInfo)
    {
        if (saveInfo == null)
        {
            Debug.LogError("[GameSaveManager] 저장할 세이브 데이터가 null입니다.");
            return;
        }

        WriteGameSaveSlotAtomic(saveInfo);
        UpdateGameSaveIndexEntry(saveInfo);
    }

    /// <summary>
    /// 임시 파일 -> 교체 순으로 씁니다. 쓰기 도중 충돌이 나더라도 직전 성공본(.bak)는 남습니다.
    /// </summary>
    private void WriteGameSaveSlotAtomic(WIP_GameSaveInfo saveInfo)
    {
        string folder = GameSaveSlotFolder(saveInfo.slotIndex);
        Directory.CreateDirectory(folder);

        string tmpPath = Path.Combine(folder, "save.tmp");
        string jsonPath = GameSaveSlotPath(saveInfo.slotIndex);
        string bakPath = GameSaveSlotBackupPath(saveInfo.slotIndex);

        try
        {
            File.WriteAllText(tmpPath, JsonConvert.SerializeObject(saveInfo, Formatting.Indented));

            if (File.Exists(jsonPath))
            {
                File.Replace(tmpPath, jsonPath, bakPath);  // File.Replace: tmp를 json 자리로 옮기면서 기존 json은 bak로 > 한 번의 원자적 연산을 함
            }
            else
            {
                File.Move(tmpPath, jsonPath);
            }
        }
        catch (Exception e)
        {
            Debug.LogError($"[GameSaveManager] slot_{saveInfo.slotIndex} 저장 실패하였습니다. : {e.Message}");
        }
    }

    /// <summary>저장 직후 slots.index.json 중 이번 슬롯 항목만 갱신한다.</summary>
    private void UpdateGameSaveIndexEntry(WIP_GameSaveInfo saveInfo)
    {
        SaveSlotInfo[] index = ReadOrRebuildGameSaveIndex();

        index[saveInfo.slotIndex] = new SaveSlotInfo
        {
            slotIndex = saveInfo.slotIndex,
            isEmpty = false,
            lastSavedAtUtc = saveInfo.lastSavedAtUtc,
            playTimeSeconds = saveInfo.playTimeSeconds,
            locationName = "",                          // 씬, 구역 표시명이 확정되면 채워야 함
            playerLevels = ExtractGameSaveLevels(saveInfo),
        };

        try
        {
            File.WriteAllText(GameSaveIndexPath, JsonConvert.SerializeObject(index, Formatting.Indented));
        }
        catch (Exception e)
        {
            Util.LogWarning($"[GameSaveManager] 인덱스 저장 실패하였습니다. {e.Message}");
        }
    }

    private int[] ExtractGameSaveLevels(WIP_GameSaveInfo saveInfo)
    {
        int[] levels = new int[saveInfo.players.Length];

        for (int i = 0; i < saveInfo.players.Length; i++)
        {
            levels[i] = saveInfo.players[i]?.level ?? 0;
        }

        return levels;
    }

    /// <summary>
    /// 인덱스 파일을 읽는다. 파일이 없거나 손상됐다면 각 slot_N/save.json을 직접 열어 재생성한다.
    /// </summary>
    private SaveSlotInfo[] ReadOrRebuildGameSaveIndex()
    {
        EnsureGameSaveRoot();

        if (File.Exists(GameSaveIndexPath))
        {
            try
            {
                SaveSlotInfo[] index = JsonConvert.DeserializeObject<SaveSlotInfo[]>(File.ReadAllText(GameSaveIndexPath));

                if (index != null && index.Length == GameSaveSlotCount)
                {
                    return index;
                }
            }
            catch (Exception e)
            {
                Util.LogWarning($"[GameSaveManager] 인덱스가 손상되었습니다. Slot 폴더에서 재생성합니다. : {e.Message}");
            }
        }

        return RebuildGameSaveIndexFromSlots();
    }

    private SaveSlotInfo[] RebuildGameSaveIndexFromSlots()
    {
        SaveSlotInfo[] index = new SaveSlotInfo[GameSaveSlotCount];

        for (int i = 0; i < GameSaveSlotCount; i++)
        {
            string path = GameSaveSlotPath(i);

            if (!File.Exists(path))
            {
                index[i] = new SaveSlotInfo
                {
                    slotIndex = i,
                    isEmpty = true,
                };

                continue;
            }

            try
            {
                WIP_GameSaveInfo save = JsonConvert.DeserializeObject<WIP_GameSaveInfo>(File.ReadAllText(path));

                index[i] = new SaveSlotInfo
                {
                    slotIndex = i,
                    isEmpty = save == null,
                    lastSavedAtUtc = save.lastSavedAtUtc,
                    playTimeSeconds = save?.playTimeSeconds ?? 0f,
                    playerLevels = save != null ? ExtractGameSaveLevels(save) : new int[2],
                };
            }
            catch (Exception e)
            {
                index[i] = new SaveSlotInfo
                {
                    slotIndex = i,
                    isEmpty = true,
                };
            }
        }

        return index;
    }

    /// <summary>
    /// 타이틀 화면 슬롯 선택 UI가 쓰는 요약 목록. save.json 4개를 전부 열지 않는다.
    /// </summary>
    public SaveSlotInfo[] GetGameSaveSlotSummaries()
    {
        return ReadOrRebuildGameSaveIndex();
    }
    #endregion
}