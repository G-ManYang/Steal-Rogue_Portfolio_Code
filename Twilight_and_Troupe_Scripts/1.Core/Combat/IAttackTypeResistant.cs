/// <summary>
/// 공격 타입별 저항치를 제공하는 대상의 계약 (현재는 EnemyData 기반 적만 구현).
/// 저항치는 양수면 감소(저항), 음수면 증가(약점)이며, CombatManager가 dmg * (1 - resist)로 적용한다.
/// Author: 김형진
/// </summary>
public interface IAttackTypeResistant
{
    /// <summary>지정한 공격 타입에 대한 저항치를 반환한다. 0이면 영향 없음.</summary>
    float GetResist(AttackType attackType);
}
