using System.Collections.Generic;
using System.Linq;
using UnityEngine;

/// <summary>
/// 보상 3장 생성 + 선택된 보상 적용을 담당합니다.
///
/// 구성 규칙
///   [0] Status  : RewardData 중 rewardTypeStr == "Status" 에서 랜덤
///   [1] Heal    : RewardData 중 rewardTypeStr == "Heal"   에서 랜덤
///   [2] Buff    : BuffData   중 buffTypeStr   == "Reward" 에서 랜덤
///
/// 등급 가중치: Common 50 / Rare 30 / Epic 15 / Legendary 5
/// 작성자: 김형진
/// </summary>
/// 
public class RewardSystem
{
    // ─── 등급 가중치 ────────────────────────────────────────────────
    private static readonly Dictionary<string, int> GradeWeight = new Dictionary<string, int>
    {
        { "Common",    50 },
        { "Rare",      30 },
        { "Epic",      15 },
        { "Legendary",  5 },
    };

    // ─── 보상 생성 ──────────────────────────────────────────────────

    // 카드 3장(Status 1 / Heal 1 / Buff 1)을 뽑아 반환합니다.
    public RewardInfo[] GenerateRewards()
    {
        var dm = GameManager.Instance.dataManager;

        return new RewardInfo[]
        {
            GenerateStatusReward(dm),
            GenerateHealReward(dm),
            GenerateBuffReward(dm),
        };
    }

    private RewardInfo GenerateStatusReward(DataManager dm)
    {
        var pool = dm.dicRewardDatas.Values
            .Where(r => r.rewardType == RewardType.Status)
            .ToList();

        var data = pool[Random.Range(0, pool.Count)];
        var grade = PickGrade(data.RewardGrade.Select(g => g.grade).ToList());
        var item = data.RewardGrade.First(g => g.grade == grade);

        return new RewardInfo
        {
            category = RewardCategory.Status,
            dataId = data.id,
            name = data.name,
            grade = grade,
            desc = string.Format(data.desc, item.value),
            value = item.value,
        };
    }

    private RewardInfo GenerateHealReward(DataManager dm)
    {
        var pool = dm.dicRewardDatas.Values
            .Where(r => r.rewardType == RewardType.Heal)
            .ToList();

        var data = pool[Random.Range(0, pool.Count)];
        var grade = PickGrade(data.RewardGrade.Select(g => g.grade).ToList());
        var item = data.RewardGrade.First(g => g.grade == grade);

        return new RewardInfo
        {
            category = RewardCategory.Heal,
            dataId = data.id,
            name = data.name,
            grade = grade,
            desc = string.Format(data.desc, item.value),
            value = item.value,
        };
    }

    private RewardInfo GenerateBuffReward(DataManager dm)
    {
        // buffTypeStr == "Reward" 인 것만 풀에 넣음
        var pool = dm.dicBuffDatas.Values
            .Where(b => b.buffTypeStr == "Reward")
            .ToList();

        var data = pool[Random.Range(0, pool.Count)];
        var grade = PickGrade(data.BuffGrade.Select(g => g.rewardTypeStr).ToList());
        var item = data.BuffGrade.First(g => g.rewardTypeStr == grade);

        return new RewardInfo
        {
            category = RewardCategory.Buff,
            dataId = data.id,
            name = data.k_name,
            grade = grade,
            desc = string.Format(item.desc, item.value1, item.turnValue),
            value1 = item.value1,
            turnValue = item.turnValue,
        };
    }

    // ─── 등급 추첨 ──────────────────────────────────────────────────

    /// <summary>
    /// 해당 데이터가 실제로 보유한 등급 목록 안에서 가중치 추첨합니다.
    /// </summary>
    private string PickGrade(List<string> available)
    {
        var filtered = GradeWeight
            .Where(kv => available.Contains(kv.Key))
            .ToDictionary(kv => kv.Key, kv => kv.Value);

        int total = filtered.Values.Sum();
        int roll = Random.Range(0, total);
        int cumulative = 0;

        foreach (var kv in filtered)
        {
            cumulative += kv.Value;
            if (roll < cumulative)
                return kv.Key;
        }

        return filtered.Keys.First();
    }

    // ─── 보상 적용 ──────────────────────────────────────────────────

    /// <summary>
    /// 선택된 보상을 RunInfo에 반영합니다.
    /// </summary>
    public void ApplyReward(RewardInfo reward)
    {
        if (reward == null) return;

        var dm = GameManager.Instance.dataManager;

        switch (reward.category)
        {
            case RewardCategory.Status: ApplyStatus(reward, dm); break;
            case RewardCategory.Heal: ApplyHeal(reward, dm); break;
            case RewardCategory.Buff: ApplyBuff(reward, dm); break;
        }
    }

    private void ApplyStatus(RewardInfo reward, DataManager dm)
    {
        var data = dm.dicRewardDatas[reward.dataId];

        // id 기준으로 어떤 스탯인지 분기
        // 4000 : Attack Up  /  4001 : HP UP
        switch (data.id)
        {
            case 4000: // Attack Up
                dm.runInfo.attack += reward.value;
                break;
            case 4001: // HP UP
                dm.runInfo.maxHP += reward.value;
                dm.runInfo.currentHP = Mathf.Min(dm.runInfo.currentHP + reward.value,
                                                 dm.runInfo.maxHP);
                break;
            default:
                Util.LogWarning($"[RewardSystem] 처리되지 않은 Status 보상 id: {data.id}");
                break;
        }

        dm.SaveRunInfo();
    }

    private void ApplyHeal(RewardInfo reward, DataManager dm)
    {
        dm.runInfo.currentHP = Mathf.Min(
            dm.runInfo.currentHP + reward.value,
            dm.runInfo.maxHP
        );
        dm.SaveRunInfo();
    }

    private void ApplyBuff(RewardInfo reward, DataManager dm)
    {
        var buffData = dm.dicBuffDatas[reward.dataId];
        var gradeItem = buffData.BuffGrade.First(g => g.rewardTypeStr == reward.grade);
        var buffInfo = new BuffInfo(buffData, gradeItem);
        dm.SetPlayerAddBuff(buffInfo);
    }
}