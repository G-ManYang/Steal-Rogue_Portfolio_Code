using System;
using System.Collections.Generic;
using UnityEngine;
// 작성자 : 김형진

public class RuneSlotSystem
{
    public const int MAX_SLOTS = 4;

    public readonly IRuneSkill[] slots = new IRuneSkill[MAX_SLOTS];

    // 슬롯 변경
    public event Action<int, IRuneSkill> OnSlotEquipped;
    public event Action<int> OnSlotUnequipped;

    // 게이지 변경
    public event Action<int, float, float> OnGaugeChanged;  // index, current, max
    public event Action<int> OnSkillReady;

    // 스킬 실행
    public event Action<int, IRuneSkill> OnActiveSkillFired;
    public event Action<int, IRuneSkill> OnPassiveTriggered;

    public IRuneSkill GetSlot(int index)
        => IsValidIndex(index) ? slots[index] : null;

    // Equip 메서드
    public bool Equip(int slotIndex, IRuneSkill skill)
    {
        if (!IsValidIndex(slotIndex) || skill == null) return false;
        slots[slotIndex] = skill;

        // 로그 추가
        string runeName = skill.RuneData != null ? skill.RuneData.k_name : "Unknown";
        Util.Log($"[Slot {slotIndex}] 장착: {runeName} | Type={skill.SkillType} | Element={skill.Element} | MaxGauge={skill.MaxGauge}");

        OnSlotEquipped?.Invoke(slotIndex, skill);
        return true;
    }

    // 해제
    public bool Unequip(int slotIndex)
    {
        if (!IsValidIndex(slotIndex)) return false;
        if (slots[slotIndex] == null) return false;
        slots[slotIndex] = null;
        GameManager.Instance.dataManager.runInfo.UnEquipRune(slots[slotIndex].RuneInfo.id);
        OnSlotUnequipped?.Invoke(slotIndex);
        return true;
    }

    // AddGauge 메서드
    public void AddGauge(int slotIndex, float amount)
    {
        if (!IsValidIndex(slotIndex) || amount <= 0f) return;
        var skill = slots[slotIndex];
        if (skill == null || skill.RuneInfo == null) return;
        if (skill.SkillType != SkillType.Active) return;

        float prev = skill.RuneInfo.currentGauge;
        float max = skill.MaxGauge;
        skill.RuneInfo.currentGauge = Mathf.Clamp(prev + amount, 0f, max);

        Util.Log($"[Slot {slotIndex}] 게이지 +{amount} | {prev:F1} → {skill.RuneInfo.currentGauge:F1} / {max}");

        OnGaugeChanged?.Invoke(slotIndex, skill.RuneInfo.currentGauge, max);

        if (prev < max && skill.RuneInfo.currentGauge >= max)
        {
            Util.Log($"[Slot {slotIndex}] 발동 준비 완료!");
            OnSkillReady?.Invoke(slotIndex);
        }
    }

    // TryActivate 메서드
    public bool TryActivate(int slotIndex, BattleInfo battleInfo)
    {
        if (!IsValidIndex(slotIndex)) { Util.LogWarning($"[Slot {slotIndex}] 잘못된 인덱스"); return false; }

        var skill = slots[slotIndex];
        if (skill == null) { Util.LogWarning($"[Slot {slotIndex}] 비어있음"); return false; }
        if (skill.SkillType != SkillType.Active) { Util.LogWarning($"[Slot {slotIndex}] 패시브 룬은 클릭 발동 불가"); return false; }
        if (skill.RuneInfo.currentGauge < skill.MaxGauge)
        {
            Util.LogWarning($"[Slot {slotIndex}] 게이지 부족 ({skill.RuneInfo.currentGauge}/{skill.MaxGauge})");
            return false;
        }

        string runeName = skill.RuneData != null ? skill.RuneData.k_name : "Unknown";
        Util.Log($"[Slot {slotIndex}] 액티브 발동: {runeName}");

        skill.OnActivate(battleInfo);
        skill.RuneInfo.currentGauge = 0f;

        OnActiveSkillFired?.Invoke(slotIndex, skill);
        OnGaugeChanged?.Invoke(slotIndex, 0f, skill.MaxGauge);
        return true;
    }

    // TriggerAllPassives 메서드
    public void TriggerAllPassives(BattleInfo battleInfo, ChainResult chainResult)
    {
        if (chainResult == null) return;

        Util.Log($"[패시브 트리거] {chainResult.chainElement} {chainResult.chainCount}체인");

        int passiveCount = 0;
        for (int i = 0; i < MAX_SLOTS; i++)
        {
            var skill = slots[i];
            if (skill == null || skill.SkillType != SkillType.Passive) continue;

            string runeName = skill.RuneData != null ? skill.RuneData.k_name : "Unknown";
            Util.Log($"[Slot {i}] 패시브 발동: {runeName}");

            skill.OnPassiveTrigger(battleInfo, chainResult);
            OnPassiveTriggered?.Invoke(i, skill);
            passiveCount++;
        }
    }


    private bool IsValidIndex(int index)
        => index >= 0 && index < MAX_SLOTS;

    // 슬롯 전체 상태 조회 (디버그용)
    public IRuneSkill[] GetAllSlots() => slots;
}