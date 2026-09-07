using UnityEngine;

/// <summary>
/// 가드로 정면 공격을 막을 수 있는 대상의 계약.
/// TryGuard가 true를 반환하면 호출부(WeaponHitBox)는 HP/포이즈 데미지 적용을 모두 건너뛴다 (완전 무효화 + 넉백은 구현체 책임).
/// 가드 중이 아니거나, 공격이 정면이 아니거나, 가드 강인도(무기 강인도 + 가드 보정)가 깨지면 false를 반환해
/// 평소처럼 데미지가 그대로 진행되게 한다 (가드 브레이크 시 풀 데미지를 맞는 페널티).
/// Author: 김형진
/// </summary>
public interface IGuardable
{
    /// <summary>
    /// 공격을 가드로 막을 수 있는지 판정한다. attacker: 공격자(정면 판정용). incomingPoiseDamage: 이 공격의 포이즈 데미지.
    /// </summary>
    bool TryGuard(Transform attacker, float incomingPoiseDamage);
}
