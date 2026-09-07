
using System.Collections.Generic;
using UnityEngine;


//작성자: 김형진
/// <summary>
/// 런 진행 중 변하는 모든 상태값.
/// 런 시작 시 RunDefaultData 기본값으로 초기화.
/// 게임 오버, 또는 초기화 시 리셋
/// </summary>
public class RunInfo
{
    // 플레이어 현재 스탯
    public int point;
    public float maxHP;
    public float currentHP;
    public float attack;
    public int currentFloor;
    public bool isStoryMode;

    // 전투 중 상태
    public float puzzleTimeLimit;
    public float feverTimeLimit;
    public int minChainForCombo;

    public int comboCount;
    public float feverGauge;
    public float shieldCount;

    // 속성별 배율 배율
    public float[] elementWeakMultipliers;      // 속성별 약점 배율 [Fire, Water, Grass, Electric]
    public float[] elementBaseMultiplier;    // 속성별 일반 배율
    public float[] elementResistMultipliers;    // 속성별 강점(저항) 배율

    public float comboMultiplier;
    public float feverMultiplier;

    public float feverGainPerCombo;
    public float elementGainPerChain;

    // 보유목록
    public List<RuneInfo> runes = new List<RuneInfo>();
    public Dictionary<int, BuffInfo> buffInfos = new Dictionary<int, BuffInfo>();
    public Dictionary<int, DeBuffInfo> debuffInfos = new Dictionary<int, DeBuffInfo>();

    // 장착 룬
    public Dictionary<int, RuneInfo> equipRunes = new Dictionary<int, RuneInfo>();

    // 프로퍼티
    public bool IsAlive => currentHP > 0;

    // 초기화
    // 런 시작 시 RunDefaultData 기본값으로 초기화.
    public void Initialize(RunDefaultData defaultData)
    {
        point = 0;
        maxHP = defaultData.maxHP;
        currentHP = maxHP;
        attack = defaultData.attack;
        currentFloor = 1;
        isStoryMode = true;

        comboCount = 0;
        feverGauge = 0;

        int elementCount = System.Enum.GetValues(typeof(ElementType)).Length;

        // 속성별 배율 — 기본값으로 전부 동일하게 초기화
        elementWeakMultipliers = new float[elementCount];
        elementResistMultipliers = new float[elementCount];
        elementBaseMultiplier = new float[elementCount];

        for (int i = 0; i < elementCount; i++)
        {
            elementWeakMultipliers[i] = defaultData.weakMultiplier;
            elementResistMultipliers[i] = defaultData.resistMultiplier;
            elementBaseMultiplier[i] = 1.0f;
        }

        // 보유 목록 초기화
        runes.Clear();
        buffInfos.Clear();
        debuffInfos.Clear();
    }

    public void SetEquipRune(int slotIndex, RuneInfo rune)
    {
        rune.equipSlotIndex = slotIndex;

        // 보유 룬 목록 동기화
        RuneInfo ownedRune = runes.Find(x => x.id == rune.id);

        if (ownedRune != null)
            ownedRune.equipSlotIndex = slotIndex;
        else
            runes.Add(rune);

        if (equipRunes.ContainsKey(rune.id))
            equipRunes[rune.id] = rune;
        else
            equipRunes.Add(rune.id, rune);
    }

    public void UnEquipRune(int runeId)
    {
        if (!equipRunes.ContainsKey(runeId))
            return;

        equipRunes[runeId].equipSlotIndex = -1;

        RuneInfo ownedRune = runes.Find(x => x.id == runeId);

        if (ownedRune != null)
            ownedRune.equipSlotIndex = -1;

        equipRunes.Remove(runeId);
    }

    // ── 편의 메서드 ───────────────────────────────

    public void ChangeFloorUp()
    {
        Util.Log("층 상승");
        currentFloor++;

    }

    public float ReturnRuneGauge(RuneData rune, int chain, ElementType element)
        => (rune.Element == element ? chain * BalanceFormula.SkillElementBonusGauge : BalanceFormula.SkillChainGauge);

    //public void AddElementGauge(ElementType element, float amount)
    //    => runeGauges[(int)element] = Mathf.Clamp01(runeGauges[(int)element] + amount);

    //public void ResetElementGauge(ElementType element)
    //    => runeGauges[(int)element] = 0f;

    public float GetWeakMultiplier(ElementType element)
        => elementWeakMultipliers[(int)element];

    public float GetBaseMultiplier(ElementType element)
    {
        Util.Log("GetBaseMultiplier " + element + elementBaseMultiplier[(int)element]);
        return elementBaseMultiplier[(int)element];
    }

    public float GetResistMultiplier(ElementType element)
        => elementResistMultipliers[(int)element];

    /// <summary>특정 속성 약점 배율 변경 (룬/버프 효과 적용 시).</summary>
    public void SetWeakMultiplier(ElementType element, float value)
        => elementWeakMultipliers[(int)element] = value;

    /// <summary>특정 속성 일반 공격 배율 변경 </summary>
    public float SetBaseMultiplier(ElementType element, float value)
        => elementBaseMultiplier[(int)element] = value;

    /// <summary>특정 속성 약점 배율 추가 증가.</summary>
    public void AddWeakMultiplier(ElementType element, float amount)
        => elementWeakMultipliers[(int)element] += amount;

    public void AddBuff(BuffInfo buffInfo)
    => buffInfos.Add(buffInfo.id, buffInfo);
    public void AddDeBuff(DeBuffInfo deBuffInfo)
        => debuffInfos.Add(deBuffInfo.id, deBuffInfo);

    public void Damaged(float amount)
    {
        if (shieldCount > 0)
        {
            float shieldAbsorb = Mathf.Min(shieldCount, amount);
            shieldCount -= shieldAbsorb;
            amount -= shieldAbsorb;
        }
        currentHP = Mathf.Max(currentHP - amount, 0);
    }

    public void Heal(float amount)
        => currentHP = Mathf.Min(currentHP + amount, maxHP);

    public void AddShield(float amount)
        => shieldCount += amount;

    // 체력 흡수 + 흡수 초과분 보호막 적용
    public void DrainRune(float amount)
    {
        if (currentHP + amount > maxHP)
        {
            float overflowAmount = (currentHP + amount) - maxHP;
            amount = maxHP - (currentHP + amount);
            if (overflowAmount > 0)
                AddShield(overflowAmount);
        }
        Heal(amount);
    }
}