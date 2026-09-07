//작성자: 김형진

public class BattleInfo
{
    // ─── 플레이어 ────────────────────────────────────────────
    public float playerCurrentHP;
    public float playerMaxHP;
    public float playerAttack;
    public float playerShield;

    // ─── 몬스터 ─────────────────────────────────────────────
    public float enemyCurrentHP;
    public float enemyMaxHP;
    public float enemyAttack;
    public string enemyElementStr;

    public ElementType enemyElement => EnumParser.ToElement(enemyElementStr);

    // ─── 전투 진행 상태 ──────────────────────────────────────
    public int currentFloor;
    public int totalCombo;
    public bool isFeverTime;
    public float feverGauge;

    // ─── 런타임 참조 (스킬 실행 시 필요) ──────────────────────
    public BattleSystem battleSystem;
    public EnemyController enemyController;
    public RunInfo runInfo;

    // ─── 데이터만으로 생성 (테스트/시뮬레이션용) ───────────────
    public BattleInfo(
        float playerCurrentHP, float playerMaxHP, float playerAttack, float playerShield,
        float enemyCurrentHP, float enemyMaxHP, float enemyAttack, ElementType enemyElement,
        int currentFloor, int totalCombo, bool isFeverTime, float feverGauge)
    {
        this.playerCurrentHP = playerCurrentHP;
        this.playerMaxHP = playerMaxHP;
        this.playerAttack = playerAttack;
        this.playerShield = playerShield;

        this.enemyCurrentHP = enemyCurrentHP;
        this.enemyMaxHP = enemyMaxHP;
        this.enemyAttack = enemyAttack;
        this.enemyElementStr = enemyElement.ToString();

        this.currentFloor = currentFloor;
        this.totalCombo = totalCombo;
        this.isFeverTime = isFeverTime;
        this.feverGauge = feverGauge;
    }

    // ─── 실제 전투용 생성 ────────────────────────────────────
    public BattleInfo(RunInfo runInfo, EnemyInfo enemyInfo)
    {
        playerCurrentHP = runInfo.currentHP;
        playerMaxHP = runInfo.maxHP;
        playerAttack = runInfo.attack;
        playerShield = runInfo.shieldCount;

        enemyCurrentHP = enemyInfo.currentHp;
        enemyMaxHP = enemyInfo.maxHp;
        enemyAttack = enemyInfo.enemyAttack;
        enemyElementStr = enemyInfo.enemyElementStr;

        currentFloor = runInfo.currentFloor;
        totalCombo = runInfo.comboCount;
        feverGauge = runInfo.feverGauge;
        // isFeverTime은 FeverSystem에서 직접 받아오거나 별도 세팅
        isFeverTime = false;

        this.runInfo = runInfo;
    }

    public void FeverTimeStart()
    {
        isFeverTime = true;
    }

    // ─── 런타임 참조 세팅 (BattleSystem이 호출) ───────────────
    public void BindRuntime(BattleSystem battleSystem, EnemyController enemyController)
    {
        Util.Log("배틀 인포에 배틀 시스템 초기화");
        this.battleSystem = battleSystem;
        this.enemyController = enemyController;


    }
}