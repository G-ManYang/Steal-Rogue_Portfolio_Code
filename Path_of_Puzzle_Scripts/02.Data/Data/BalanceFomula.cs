using UnityEngine;

// 작성자: 김형진

// 김형진
public static class BalanceFormula
{
    // ──────── 상수 ────────
    public const int StoryMaxFloor = 15;
    public const float FloorScaleRate = 1.2f;
    public const float AscensionRate = 1.08f;

    public const int BasePlayerHP = 100;
    public const int BasePlayerAtk = 1;
    public const int HPUpgradeAmount = 20;
    public const int AtkUpgradeAmount = 1;
    public const int HealAmount = 30;

    public const float ComboRate = 0.2f;
    public const float WeaknessMul = 1.5f;
    public const float ResistMul = 0.5f;
    public const float FeverMul = 2.0f;
    public const int FeverGaugeMax = 100;
    public const int SkillGaugeMax = 100;

    public const float SkillElementBonusGauge = 15f;
    public const float SkillChainGauge = 7.5f;

    // ──────── 몬스터 스탯 ────────
    public static int CalculateEnemyHp(EnemyData enemy, int floor)
    {
        float floorMul = 1f + floor * FloorScaleRate;
        float ascMul = GetAscensionMultiplier(floor);
        return Mathf.RoundToInt(enemy.baseHp * floorMul * ascMul);
    }

    public static int CalculateEnemyAtk(EnemyData enemy, int floor)
    {
        float floorMul = 1f + floor * FloorScaleRate;
        float ascMul = GetAscensionMultiplier(floor);
        return Mathf.RoundToInt(enemy.baseAttack * floorMul * ascMul * 0.5f);
    }

    private static float GetAscensionMultiplier(int floor)
    {
        if (floor <= StoryMaxFloor) return 1f;
        return Mathf.Pow(AscensionRate, floor - StoryMaxFloor);
    }

    // ──────── 데미지 계산 ────────
    public static int CalculateDamage(
        int playerAtk,
        int linkedBlockCount,
        ElementType element,
        ElementType monsterWeakness,
        int totalCombo,
        bool isFever,
        float skillMultiplier = 1f)
    {
        float elementMul = GetElementMultiplier(element, monsterWeakness);
        float comboMul = 1f + Mathf.Max(0, totalCombo - 1) * ComboRate;
        float feverMul = isFever ? FeverMul : 1f;

        return Mathf.RoundToInt(
            playerAtk * linkedBlockCount * elementMul
            * comboMul * feverMul * skillMultiplier
        );
    }

    private static float GetElementMultiplier(
        ElementType atk, ElementType weakness)
    {
        if (atk == weakness) return WeaknessMul;
        if (IsResistantTo(atk, weakness)) return ResistMul;
        return 1f;
    }

    private static bool IsResistantTo(
        ElementType atk, ElementType weakness)
    {
        return (atk, weakness) switch
        {
            (ElementType.Fire, ElementType.Water) => true,
            (ElementType.Water, ElementType.Electric) => true,
            (ElementType.Electric, ElementType.Grass) => true,
            (ElementType.Grass, ElementType.Fire) => true,
            _ => false
        };
    }

    // ──────── 받는 데미지 ────────
    public static (int hpDamage, int newShield) CalculateIncomingDamage(
        int monsterAtk, int currentShield)
    {
        int hpDamage = Mathf.Max(0, monsterAtk - currentShield);
        int newShield = Mathf.Max(0, currentShield - monsterAtk);
        return (hpDamage, newShield);
    }
}
