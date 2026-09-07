using System.Collections.Generic;
using UnityEngine;

// 작성자 : 김형진
public class RuneSlotController : MonoBehaviour
{
    [Header("UI Setting")]
    [SerializeField] private RuneSlotUI[] _slotUIs;

    [Header("Event")]
    [SerializeField] private StateMachineController _stateController;
    [SerializeField] private BattleController _battleController;
    [SerializeField] private RuneSlotSelectController runeSlotSelect;

    [Header("Debug - 테스트용 룬 장착")]
    [SerializeField] private bool _useTestRunes = false;
    [SerializeField] public int[] _testRuneIds = new int[RuneSlotSystem.MAX_SLOTS];
    [SerializeField] public string _testRuneRarity = "Common";

    private RuneSlotSystem _slotSystem;

    public RuneSlotSystem System => _slotSystem;

    void Awake()
    {
        Util.Log("[RuneSlot] Awake");
        _slotSystem = new RuneSlotSystem();
    }

    void Start()
    {
        Util.Log("[RuneSlot] Start 시작");
        Util.Log($"[RuneSlot] _useTestRunes: {_useTestRunes}");
        Util.Log($"[RuneSlot] _stateController: {(_stateController != null ? "OK" : "NULL")}");
        Util.Log($"[RuneSlot] _battleController: {(_battleController != null ? "OK" : "NULL")}");
        Util.Log($"[RuneSlot] _slotUIs 크기: {(_slotUIs != null ? _slotUIs.Length.ToString() : "NULL")}");

        BindEvents();

        if (_useTestRunes)
        {
            Util.Log("[RuneSlot] → LoadTestRunes 진입");
            LoadTestRunes();
        }
        else
        {
            Util.Log("[RuneSlot] → LoadEquippedRunes 진입");
            LoadEquippedRunes();
        }
    }

    void OnDisable() => UnbindEvents();

    // Update 메서드 - 디버그 키 입력 확장
    void Update()
    {
        // Q: 0번 슬롯 게이지 풀
        if (Input.GetKeyDown(KeyCode.Q))
        {
            Util.Log("[Debug] Q 키 - 슬롯 0 게이지 풀충전 시도");
            _slotSystem.AddGauge(0, 9999f);
        }

        // P: 슬롯 상태 출력
        if (Input.GetKeyDown(KeyCode.P))
        {
            PrintSlotStatus();
        }

        // 1~4: 각 슬롯 게이지 풀충전
        if (Input.GetKeyDown(KeyCode.Alpha1)) _slotSystem.AddGauge(0, 9999f);
        if (Input.GetKeyDown(KeyCode.Alpha2)) _slotSystem.AddGauge(1, 9999f);
        if (Input.GetKeyDown(KeyCode.Alpha3)) _slotSystem.AddGauge(2, 9999f);
        if (Input.GetKeyDown(KeyCode.Alpha4)) _slotSystem.AddGauge(3, 9999f);
    }

    // 슬롯 상태 전체 출력
    public void PrintSlotStatus()
    {
        Util.Log("========== 슬롯 상태 ==========");
        var slots = _slotSystem.GetAllSlots();
        for (int i = 0; i < slots.Length; i++)
        {
            var skill = slots[i];
            if (skill == null)
            {
                Util.Log($"[Slot {i}] 비어있음");
                continue;
            }

            string runeName = skill.RuneData != null ? skill.RuneData.k_name : "Unknown";
            float currentGauge = skill.RuneInfo != null ? skill.RuneInfo.currentGauge : 0;
            bool isReady = currentGauge >= skill.MaxGauge;

            Util.Log($"[Slot {i}] {runeName} | {skill.SkillType} | {skill.Element} | " +
                     $"게이지: {currentGauge:F1}/{skill.MaxGauge} {(isReady ? "[READY]" : "")}");
        }
        Util.Log("================================");
    }


    #region Event Init

    void BindEvents()
    {
        _slotSystem.OnGaugeChanged += HandleGaugeChanged;
        _slotSystem.OnSkillReady += HandleSkillReady;
        _slotSystem.OnActiveSkillFired += HandleActiveFired;

        _battleController.OnTransRuneData += OnChainResolved;

        runeSlotSelect.OnSetNewRune += SearchAndEquipRune;
    }

    void UnbindEvents()
    {
        _slotSystem.OnGaugeChanged -= HandleGaugeChanged;
        _slotSystem.OnSkillReady -= HandleSkillReady;
        _slotSystem.OnActiveSkillFired -= HandleActiveFired;

        _battleController.OnTransRuneData -= OnChainResolved;
        runeSlotSelect.OnSetNewRune -= SearchAndEquipRune;
    }

    #endregion

    // ID와 룬 데이터로 룬 장착
    void SearchAndEquipRune(int slotIndex, RuneInfo runeInfo)
    {
        Util.Log($"룬 장착 슬롯 : {slotIndex}");
        Util.Log($" 결과물 : {runeInfo.id} {runeInfo.name} {runeInfo.gradeItem.rarityType}");
        var skill = RuneSkillFactory.Create(runeInfo);
        _slotUIs[slotIndex].isActive = skill.RuneData.Skill == SkillType.Active;
        _slotSystem.Equip(slotIndex, skill);

        _slotUIs[slotIndex].SetRuneImageColor(runeInfo.id, runeInfo.gradeItem.rarityType); // 우병헌 추가

        Util.Log($"[테스트] 슬롯 {slotIndex}에 {runeInfo.name}({runeInfo.gradeItem.rarityType}) 장착");

        GameManager.Instance.dataManager.runInfo.SetEquipRune(slotIndex, runeInfo);

    }


    // 저장된 장착 룬 로드
    void LoadEquippedRunes()
    {
        var runInfo = GameManager.Instance.dataManager.runInfo;

        for (int i = 0; i < RuneSlotSystem.MAX_SLOTS; i++) // 우병헌 추가
            _slotUIs[i].SetRuneImageColor(0, "");

        if (runInfo?.equipRunes == null || runInfo.equipRunes.Count == 0)
            return;

        foreach (var pair in runInfo.equipRunes)
        {
            RuneInfo info = pair.Value;

            if (info == null)
                continue;

            int slotIndex = info.equipSlotIndex;

            // 슬롯 범위 체크
            if (slotIndex < 0 || slotIndex >= RuneSlotSystem.MAX_SLOTS)
            {
                Util.Log($"잘못된 슬롯 인덱스: {slotIndex}");
                continue;
            }

            var skill = RuneSkillFactory.Create(info);

            _slotUIs[slotIndex].isActive =
                skill.RuneData.Skill == SkillType.Active;

            _slotSystem.Equip(slotIndex, skill);
            _slotUIs[slotIndex].SetRuneImageColor(info.id, info.gradeItem.rarityType); // 우병헌 추가

            GameManager.Instance.dataManager.SetRuneCollectionID(info.id);
        }

        Util.Log("[저장된 룬 로드 완료]");
        PrintSlotStatus();
    }

    // 테스트용 룬 로드 (인스펙터 ID 기반)
    void LoadTestRunes()
    {
        var dicRune = GameManager.Instance.dataManager.dicRuneDatas;

        for (int i = 0; i < _testRuneIds.Length && i < RuneSlotSystem.MAX_SLOTS; i++)
        {
            int runeId = _testRuneIds[i];
            if (runeId <= 0)
            {
                _slotUIs[i].SetRuneImageColor(0, ""); // 우병헌 추가
                continue;
            }
            if (!dicRune.ContainsKey(runeId))
            {
                Util.LogWarning($"슬롯 {i}: 룬 ID {runeId} 없음");
                continue;
            }

            var runeData = dicRune[runeId];

            GradeItem grade = null;
            foreach (var g in runeData.Grade)
            {
                if (g.rarityType == _testRuneRarity)
                {
                    grade = g;
                    break;
                }
            }
            if (grade == null && runeData.Grade.Count > 0)
                grade = runeData.Grade[0];

            if (grade == null)
            {
                Util.LogWarning($"슬롯 {i}: 룬 {runeData.name} 등급 데이터 없음");
                continue;
            }

            var runeInfo = new RuneInfo(runeId, runeData.name, 0, grade);
            var skill = RuneSkillFactory.Create(runeInfo);

            _slotUIs[i].isActive = skill.RuneData.Skill == SkillType.Active;
            _slotSystem.Equip(i, skill);

            _slotUIs[i].SetRuneImageColor(runeId, grade.rarityType); // 우병헌 추가

            Util.Log($"[테스트] 슬롯 {i}에 {runeData.k_name}({_testRuneRarity}) 장착");

            GameManager.Instance.dataManager.runInfo.SetEquipRune(i, runeInfo);
        }

        // 마지막에 추가
        Util.Log("[테스트 룬 로드 완료]");
        PrintSlotStatus();
    }

    // UI 버튼 클릭
    public void OnSlotButtonClicked(int slotIndex)
    {
        Util.Log($"[RuneSlot] 슬롯 {slotIndex} 버튼 클릭됨");
        var battleInfo = GameManager.Instance.dataManager.battleInfo;
        Util.Log($"[RuneSlot] BattleInfo: {(battleInfo != null ? "OK" : "NULL")}");
        bool result = _slotSystem.TryActivate(slotIndex, battleInfo);
        Util.Log($"[RuneSlot] TryActivate 결과: {result}");
    }

    // 체인 종료 시 호출 (게이지 충전 + 패시브 트리거)
    public void OnChainResolved(ChainResult chainResult)
    {
        if (chainResult == null) return;
        int comboCount = _battleController.GetCurrentCombo();
        Util.Log($"[체인 해결] {chainResult.chainElement} {chainResult.chainCount}체인 / 콤보 {comboCount}");

        foreach (var rune in GameManager.Instance.dataManager.runInfo.equipRunes.Values)
        {
            if (rune == null || GameManager.Instance.dataManager.dicRuneDatas[rune.id].Skill == SkillType.Passive) continue;
            Util.Log($"[체인] 장착 룬: {GameManager.Instance.dataManager.dicRuneDatas[rune.id].k_name}" +
                $"(슬롯 {rune.equipSlotIndex})");
            _slotSystem.AddGauge(rune.equipSlotIndex,
                GameManager.Instance.dataManager.runInfo.
                ReturnRuneGauge(GameManager.Instance.dataManager.dicRuneDatas[rune.id],
                chainResult.chainCount, chainResult.chainElement));
        }
        GameManager.Instance.dataManager.SaveRunInfo();


        // 2. 패시브 트리거 (모든 패시브 슬롯)
        var battleInfo = GameManager.Instance.dataManager.battleInfo;
        _slotSystem.TriggerAllPassives(battleInfo, chainResult);
    }

    public void OnTurnChange()
    {
        foreach (var rune in _slotSystem.slots)
        {
            if (rune == null || rune.RuneInfo == null) continue;
            if (rune.SkillType != SkillType.Passive) continue;

            rune.OnPassiveTurnEnd();
        }
    }

    #region UI Handlers

    void HandleGaugeChanged(int index, float current, float max)
    {
        _slotUIs[index].SetGauge(current, max);
    }

    void HandleSkillReady(int index)
    {
        _slotUIs[index].SetReady(true);
    }

    void HandleActiveFired(int index, IRuneSkill skill)
    {
        _slotUIs[index].SetReady(false);
        _slotUIs[index].PlayFireEffect();
    }

    #endregion

}