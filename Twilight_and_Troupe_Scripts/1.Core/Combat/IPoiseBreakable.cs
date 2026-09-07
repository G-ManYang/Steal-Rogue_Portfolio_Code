using UnityEngine;

/// <summary>
/// 작성자 : 김형진
/// 포이즈(강인도)와 크리티컬 개념을 가진 대상의 계약. 전투 캐릭터(플레이어/적)만 구현한다.
/// 상자·항아리처럼 포이즈가 없는 대상은 IDamageable만 구현하고 이 인터페이스는 구현하지 않는다.
/// WeaponHitbox는 "대상이 IPoiseBreakable인 경우에만" 포이즈 데미지/크리티컬을 적용한다.
/// </summary>
public interface IPoiseBreakable
{
    /// <summary>포이즈 데미지를 적용한다 (Poise가 0 이하가 되면 Stagger 진입은 구현체가 처리).</summary>
    void ApplyPoiseDamage(float amount);

    /// <summary>지금 이 대상에게 크리티컬이 유효한지 (예: 스태거 중인지). 공격 측이 처형 모션을 틀지 미리 판단하는 데 쓴다.</summary>
    bool CanBeCriticallyHit { get; }

    /// <summary>
    /// 크리티컬 처리를 적용한다 (예: 백어택, 처형 등 보정).
    /// attacker: 크리티컬을 가한 주체. 앞/뒤 판정 등 연출 방향을 결정하는 데 쓰인다.
    /// 유효한 크리티컬 타이밍(예: 스태거 중)이 아니면 구현체가 자체적으로 무시할 수 있다.
    /// </summary>
    void TriggerCritical(Transform attacker);
}