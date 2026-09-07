using System;
using UnityEngine;
//작성자: 김형진

public static class EnumParser
{
    public static ElementType ToElement(string value)
        => Parse<ElementType>(value, ElementType.None);

    public static RarityType ToRuneRarity(string value)
        => Parse<RarityType>(value, RarityType.Common);

    public static SkillType ToSkillType(string value)
        => Parse<SkillType>(value, SkillType.Active);

    public static RewardType ToRewardType(string value)
        => Parse<RewardType>(value, RewardType.Status);

    public static EnemyGradeType ToEnemyGradeType(string value)
        => Parse<EnemyGradeType>(value, EnemyGradeType.Normal);

    //public static DebuffType ToDebuffType(string value)
    //    => Parse<DebuffType>(value, BuffType.Burn);

    // ─── 공통 파서 ──────────────────────────────────────────
    private static T Parse<T>(string value, T defaultValue) where T : struct, Enum
    {
        if (Enum.TryParse<T>(value, ignoreCase: true, out T result))
            return result;

        Util.LogWarning($"[EnumParser] '{value}'을 {typeof(T).Name}로 변환 실패. 기본값({defaultValue}) 사용.");
        return defaultValue;
    }
}