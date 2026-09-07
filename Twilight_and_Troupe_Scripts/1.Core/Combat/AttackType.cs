/// <summary>
/// 공격 판정 타입. 대상의 속성 저항(strikeResist 등)을 어떤 값으로 조회할지 결정한다.
/// 무기는 타격/베기/찌르기 중 하나를 기본 타입으로 가지며, 신앙 부여가 있으면 Faith 타입 데미지가 별도로 추가 계산된다
/// (두 타입을 합치지 않고 각각 독립된 DamageContext로 따로 계산해 합산하는 방식).
/// Author: 김형진
/// </summary>
public enum AttackType
{
    /// <summary>공격 타입 미지정. 저항 조회를 건너뛰고 DamageContext.MitigationRate를 그대로 쓴다 (무기 데이터 연동 전 기존 호출부 호환용).</summary>
    None,
    Strike,
    Slash,
    Pierce,
    Faith,
}
