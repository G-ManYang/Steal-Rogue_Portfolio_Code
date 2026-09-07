/// <summary>
/// 작성자 : 김형진
/// CombatVitals&lt;EnemyStats&gt;의 구체화. PlayerCombatVitals와 동일한 이유로 구체 클래스가 필요하다.
/// IAttackTypeResistant 구현 - EnemyData의 4개 저항치(strike/slash/pierce/faith)를 공격 타입별로 조회해준다.
/// </summary>
public class EnemyCombatVitals : CombatVitals<EnemyData>, IAttackTypeResistant
{
    public float GetResist(AttackType attackType)
    {
        return attackType switch
        {
            AttackType.Strike => Stats.strikeResist,
            AttackType.Slash => Stats.slashResist,
            AttackType.Pierce => Stats.pierceResist,
            AttackType.Faith => Stats.faithResist,
            _ => 0f,
        };
    }
}