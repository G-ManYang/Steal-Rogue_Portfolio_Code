/// <summary>
/// 작성자 : 김형진
/// CharacterState&lt;T&gt;가 제네릭 제약으로 요구하는 최소 공통 스탯.
/// PlayerStats, EnemyStats 등 구체적인 스탯 클래스가 이 인터페이스를 구현하면
/// CharacterState&lt;T&gt;가 타입에 관계없이 동일한 HP/Poise 로직을 재사용할 수 있다.
/// </summary>
public interface ICombatStats
{
    float MaxHP { get; }
    float Poise { get; }
}