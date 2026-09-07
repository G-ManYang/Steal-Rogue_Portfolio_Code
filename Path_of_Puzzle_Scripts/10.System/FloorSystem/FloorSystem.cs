using UnityEngine;

// 작성자: 김형진
// 이벤트 연결 : 이우진

public class FloorSystem : MonoBehaviour
{
    public static FloorSystem instance;
    [Header("Game Setting")]
    [SerializeField] public EnemySpawnerPool enemySpawnerPool;
    [SerializeField] private StateMachineController _stateMachineController;

    [Header("Event")]
    [SerializeField] private RewardController _reward;
    [SerializeField] private SpecialRewardController _specialReward;
    [SerializeField] private RuneSlotSelectController _runeSlotSelect;
    private GameOverState _gameOverState;
    private GameClearState _gameClearState;

    public FloorData floorData;

    private bool canUpFloor = true;    // 한번 층 이동했으면 false

    private int currentFloor => GameManager.Instance.dataManager.runInfo != null ? GameManager.Instance.dataManager.runInfo.currentFloor : 0;
    public void Awake()
    {
        // 수정: 타입 선언 제거, 정적 필드에 할당
        if (instance != null && instance != this)
        {
            Destroy(gameObject);
            return;
        }
        instance = this;
    }

    private void Start()
    {
        Util.Log($"[FloorSystem.Start] currentFloor: {currentFloor}");
        Util.Log($"[FloorSystem.Start] runInfo: {GameManager.Instance.dataManager.runInfo.attack}");

        StartFloor();
    }

    #region Event Init
    private void OnEnable()
    {
        _gameOverState = _stateMachineController.gameOverState;
        _gameClearState = _stateMachineController.gameClearState;

        _reward.OnMoveNextFloor += OrderFloor;
        _specialReward.OnMoveNextFloor += OrderFloor;
        _runeSlotSelect.OnMoveNextFloor += OrderFloor;
        _gameOverState.OnRequestStartGameOver += GameOverFloor;
        _gameClearState.OnRequestStartGameClear += GameClearFloor;
    }
    private void OnDisable()
    {
        _reward.OnMoveNextFloor -= OrderFloor;
        _specialReward.OnMoveNextFloor -= OrderFloor;
        _runeSlotSelect.OnMoveNextFloor -= OrderFloor;
        _gameOverState.OnRequestStartGameOver -= GameOverFloor;
        _gameClearState.OnRequestStartGameClear += GameClearFloor;
    }
    #endregion

    // 보상 수령 이후 발생한 이벤트 수신
    void OrderFloor()
    {
        UpFloor();
    }

    // 층 시작
    public void StartFloor()
    {
        var DM = GameManager.Instance.dataManager;
        floorData = DM.GetFloorData(currentFloor);
        var enemyData = GameManager.Instance.dataManager.GetRandomFloorEnemyData(currentFloor);
        FloorEnemySetting(enemyData);
        // 해당 층의 몬스터 ID로 적 생성
        enemySpawnerPool.GenerateEnemy(enemyData.id);
    }

    // TODO : 데이터 재작업 필요
    // 1. 층 증가 후 랜덤 적 데이터 생성 및 저장
    // 2. 이후 RunScene 재로드 후 데이터 로드
    public void UpFloor()
    {
        if (!canUpFloor) return;
        var DM = GameManager.Instance.dataManager;
        if (DM.runInfo == null) return;

        // 층 증가
        DM.runInfo.ChangeFloorUp();

        Util.Log($"[FloorSystem.Start] currentFloor: {currentFloor} 씬전환");

        canUpFloor = false;
        // 층 실행

        DM.RunGameSave();
        GameManager.Instance.StartRun();

        //StartFloor();
    }

    public void FloorEnemySetting(EnemyData enemyData)
    {
        if (GameManager.Instance.dataManager.enemyInfo != null) return;

        var enemyInfo = new EnemyInfo();

        enemyInfo.id = enemyData.id;
        enemyInfo.maxHp = BalanceFormula.CalculateEnemyHp(enemyData, currentFloor);
        enemyInfo.currentHp = enemyInfo.maxHp;
        enemyInfo.enemyAttack = BalanceFormula.CalculateEnemyAtk(enemyData, currentFloor);
        enemyInfo.enemyElementStr = enemyData.elementType;

        gameObject.SetActive(true);

        GameManager.Instance.dataManager.SetEnemyInfo(enemyInfo);
        GameManager.Instance.dataManager.SaveEnemyInfo();
    }

    // 기존 코드
    //public void UpFloor()
    //{
    //    if(GameManager.Instance.dataManager.runInfo == null)
    //    {
    //        Util.Log("currentFloor?" + currentFloor);
    //        Util.Log("runInfo 는 null이라 UpFloor X");
    //    }
    //    else
    //    {
    //        Util.Log("runInfo 는 존재해서 UpFloor 가능");
    //    }

    //    GameManager.Instance.dataManager.runInfo.ChangeFloorUp();
    //    Util.Log($"[FloorSystem.Start] currentFloor: {currentFloor}");
    //    enemySpawnerPool.GenerateEnemy(GameManager.Instance.dataManager.GetRandomFloorEnemyData(currentFloor).id);
    //}

    public void GameOverFloor()
    {
        Util.Log("게임 오버 실행");

        if (GameManager.Instance.dataManager.gameProgressInfo.maxFloor < GameManager.Instance.dataManager.runInfo.currentFloor - 1)
            GameManager.Instance.dataManager.gameProgressInfo.maxFloor = GameManager.Instance.dataManager.runInfo.currentFloor - 1;

        GameManager.Instance.dataManager.gameProgressInfo.point += GameManager.Instance.dataManager.runInfo.point;
        GameManager.Instance.dataManager.SaveGameProgressInfo();
        GameManager.Instance.LoadGameOver();
    }

    public void GameClearFloor()
    {
        if (GameManager.Instance.dataManager.gameProgressInfo.maxFloor < GameManager.Instance.dataManager.runInfo.currentFloor)
            GameManager.Instance.dataManager.gameProgressInfo.maxFloor = GameManager.Instance.dataManager.runInfo.currentFloor;

        GameManager.Instance.dataManager.gameProgressInfo.point += GameManager.Instance.dataManager.runInfo.point;
        GameManager.Instance.dataManager.SaveGameProgressInfo();
        GameManager.Instance.LoadGameClear();
    }
}

