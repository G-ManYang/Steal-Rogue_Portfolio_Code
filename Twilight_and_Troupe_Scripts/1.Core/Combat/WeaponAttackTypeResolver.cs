/// <summary>
/// 무기의 weaponType 문자열로 기본 공격 타입(AttackType)을 결정한다.
/// 레이피어(rapier)는 찌르기(Pierce), 대검(great sword)은 베기(Slash).
/// WeaponData.cs는 컨버터가 매번 덮어쓰는 자동 생성 파일이라(비-partial), 여기 독립된 헬퍼로 분리해둔다.
/// 시트에 새 무기 종류(weaponType)가 추가되면 이 매핑도 같이 늘려야 한다.
/// Author: 김형진
/// </summary>
public static class WeaponAttackTypeResolver
{
    /// <summary>weaponType 문자열에 해당하는 기본(물리) 공격 타입을 반환한다. 알 수 없는 타입이면 None을 반환하고 경고를 남긴다.</summary>
    public static AttackType Resolve(string weaponType)
    {
        switch (weaponType)
        {
            case "rapier": return AttackType.Pierce;
            case "great sword": return AttackType.Slash;
            default:
                Util.LogWarning($"[WeaponAttackTypeResolver] 알 수 없는 weaponType '{weaponType}' - 기본 공격 타입을 결정할 수 없음.");
                return AttackType.None;
        }
    }
}
