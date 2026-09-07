/// <summary>
/// 작성자 : 김형진
/// 무기/공격에 맞을 수 있는 모든 대상의 최소 공통 계약.
/// 캐릭터(플레이어/적)뿐 아니라 상자/항아리, 다운된 아군 등 "맞으면 반응하는 모든 것"이 구현한다.
/// CombatManager/WeaponHitbox는 대상의 구체 타입을 모른 채 이 인터페이스로만 데미지를 전달한다.
/// 포이즈·크리티컬처럼 일부 대상에만 있는 개념은 별도 인터페이스(IPoiseBreakable 등)로 분리한다.
/// </summary>
public interface IDamageable
{
    /// <summary>
    /// HP(또는 그에 준하는 내구도) 데미지를 적용한다. 상자처럼 한 방에 부서지는 대상도 이걸로 처리한다.
    /// attacker: 데미지를 가한 주체. 어그로 시스템(누구를 쫓을지)이 여기서 나온다. 주체가 불명확하면(함정 등) null.
    /// </summary>
    void ApplyDamage(float amount, UnityEngine.Transform attacker);

    /// <summary>이미 파괴/사망해 더 이상 데미지를 받을 필요가 없는 상태인지.</summary>
    bool IsDead { get; }
}