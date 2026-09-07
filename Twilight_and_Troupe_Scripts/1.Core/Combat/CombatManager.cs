using Mirror;
using System;
using UnityEngine;

/// <summary>
/// 작성자 : 김형진
/// 데미지/포이즈 데미지 계산을 전담하는 싱글톤.
/// 실제 HP/Poise 차감은 대상의 IDamageable 구현체에 위임한다 (CombatManager는 계산만, 차감은 대상이).
///
/// 데미지 계산은 기획서 5단계를 따른다 (각 단계는 독립 메서드라 단계별로 교체/밸런싱 가능):
///   1. 최종 공격력 = 무기 공격력 + 스탯 보정(근력/기량/신앙) + 탈리스만 공격력
///   2. base 데미지 = 최종 공격력 × (공격계수 / 100)
///   3. 방어력 적용 (구간별 감쇄) - 중간 구간 공식 미정
///   4. 경감률 적용 (부위/속성 내성)
///   5. 버프 적용 (탈리스만 패시브/소모품/영약)
/// 미정 단계는 패스스루(그대로 통과)로 두고, 기획 확정 시 해당 메서드만 채운다.
///
/// TODO: 멀티플레이(Mirror) 연동 시 호스트 권위 체크를 여기에 추가한다.
/// </summary>
public class CombatManager : MonoBehaviour
{
    public static CombatManager Instance { get; private set; }

    /// <summary>
    /// 화면 흔들림이 필요한 순간을 알린다 (인자는 흔들림 세기 배율 - 1이면 카메라에 설정된 최대 폭).
    /// 정적 이벤트라 연출을 요청하는 쪽(적 패턴 등)이 카메라를 직접 알 필요가 없다.
    /// 요청자는 "언제 흔들려야 하는가"만 알고, "어떻게 흔들리는가"는 CameraRig가 정한다.
    /// </summary>
    public static event Action<float> OnCameraShakeRequested;

    private void Awake()
    {
        if (Instance != null && Instance != this)
        {
            Destroy(gameObject);
            return;
        }
        Instance = this;
    }

    // ===== 데미지 계산 (5단계 파이프라인) =====

    /// <summary>기획서 1~5단계를 순서대로 적용해 최종 데미지를 산출한다. 단계별 검증을 위해 각 단계 결과를 로그로 남긴다.</summary>
    public float CalculateDamage(DamageContext ctx)
    {
        float finalAttack = CalcFinalAttack(ctx);       // 1
        Util.Log($"[전투계산] 1단계 최종 공격력(무기 {ctx.WeaponAttack} + 스탯 {ctx.Strength + ctx.Dexterity + ctx.Faith} + 탈리스만 {ctx.TalismanAttack}) = {finalAttack}");

        float baseDamage = CalcBaseDamage(finalAttack, ctx); // 2
        Util.Log($"[전투계산] 2단계 base 데미지(공격계수 {ctx.SkillCoefficient}) = {baseDamage}");

        float dmg = ApplyDefense(baseDamage, ctx);      // 3
        Util.Log($"[전투계산] 3단계 방어력({ctx.TargetDefense}) 적용 후 = {dmg}");

        dmg = ApplyMitigation(dmg, ctx);                // 4
        Util.Log($"[전투계산] 4단계 경감률({ctx.MitigationRate}) 적용 후 = {dmg}");

        dmg = ApplyBuff(dmg, ctx);                      // 5
        Util.Log($"[전투계산] 5단계 버프({ctx.BuffMultiplier}) 적용 후 = {dmg}");

        float result = Mathf.Max(0f, dmg);
        Util.Log($"[전투계산] 최종 데미지 = {result}");
        return result;
    }

    /// <summary>1단계. 최종 공격력 = 무기 공격력 + 스탯 보정 + 탈리스만 공격력.</summary>
    private float CalcFinalAttack(DamageContext ctx)
    {
        // TODO: 스탯 보정(근력/기량/신앙)의 실제 보정 공식 미정. 현재는 단순 합산으로 둔다.
        float statBonus = ctx.Strength + ctx.Dexterity + ctx.Faith;
        return ctx.WeaponAttack + statBonus + ctx.TalismanAttack;
    }

    /// <summary>2단계. base = 최종 공격력 × (공격계수 / 100).</summary>
    private float CalcBaseDamage(float finalAttack, DamageContext ctx)
    {
        return finalAttack * (ctx.SkillCoefficient / 100f);
    }

    /// <summary>
    /// 3단계. 방어력 적용 (구간별 감쇄). 기획서 기준 두 극단 구간만 확정.
    /// - 방어력 > 8×공격력: 강한 감쇄 (× 0.1, 최소 데미지)
    /// - 방어력 < 0.125×base: 감쇄 거의 없음 (× 0.9, 최대 데미지)
    /// 두 구간 사이(0.125×base ≤ 방어력 ≤ 8×공격력)는 미정 - 특히 "방어력 > 공격력"인
    /// 하위 구간에 2~3가지 세부 조건/공식이 추가될 예정(기획 확정 전). 미정 구간은 base를 그대로 통과시킨다.
    /// </summary>
    private float ApplyDefense(float baseDamage, DamageContext ctx)
    {
        float defense = ctx.TargetDefense;
        float attackRef = CalcFinalAttack(ctx); // 비교 기준이 되는 공격력

        if (defense > 8f * attackRef)
        {
            // 방어력이 공격력의 8배 초과 -> 강한 감쇄 (최소 데미지)
            return baseDamage * 0.1f;
        }
        else if (defense < 0.125f * baseDamage)
        {
            // 방어력이 매우 낮음 -> 거의 그대로 (최대 데미지)
            return baseDamage * 0.9f;
        }
        else
        {
            // TODO: 중간 구간 감쇄 공식 미정. 특히 방어력 > 공격력 하위 구간에 2~3가지 조건이 추가될 예정 (밸런싱 확정 전). 현재는 패스스루.
            return baseDamage;
        }
    }

    /// <summary>4단계. 경감률(부위/속성 내성 등) 적용. MitigationRate가 1이면 경감 없음.</summary>
    private float ApplyMitigation(float damage, DamageContext ctx)
    {
        return damage * ctx.MitigationRate;
    }

    /// <summary>5단계. 버프 배율(탈리스만 패시브/소모품/영약) 적용. BuffMultiplier가 1이면 버프 없음.</summary>
    private float ApplyBuff(float damage, DamageContext ctx)
    {
        return damage * ctx.BuffMultiplier;
    }

    // ===== 적용 (계산 결과를 대상에 위임) =====

    /// <summary>주어진 DamageContext로 데미지를 계산해 대상에 적용한다. attacker는 데미지를 가한 주체(어그로/이벤트 라우팅용).</summary>
    public void ApplyDamageToTarget(IDamageable target, DamageContext ctx, Transform attacker)
    {
        if (target == null || target.IsDead) return;

        // 네트워크 세션 중에는 서버만 데미지를 적용한다. 트리거 판정이라 콜라이더는 클라이언트에서도
        // 겹치므로, 게이트가 없으면 호스트와 클라이언트가 각자 판정해 데미지가 두 번 들어간다.
        // 세션이 없는 단독 씬(싱글플레이, PlayerRnd 등)에서는 항상 통과시킨다.
        if ((NetworkServer.active || NetworkClient.active) && !NetworkServer.active) return;

        // 공격 타입이 지정돼 있고 대상이 저항치를 제공하면(현재는 EnemyData 기반 적), 그 저항으로 경감률을 계산해 덮어쓴다.
        // AttackType.None(무기 데이터 연동 전 임시 경로)이면 건드리지 않고 호출부가 넘긴 MitigationRate를 그대로 쓴다.
        if (ctx.AttackType != AttackType.None && target is IAttackTypeResistant resistant)
        {
            float resist = resistant.GetResist(ctx.AttackType);
            ctx.MitigationRate = 1f - resist;
            Util.Log($"[전투계산] 공격 타입 {ctx.AttackType} - 저항치 {resist} -> 경감률 {ctx.MitigationRate}");
        }

        float finalDamage = CalculateDamage(ctx);
        target.ApplyDamage(finalDamage, attacker);

        // 체력 개념이 있는 대상(IHealthReadable 구현체 - 플레이어/적)만 남은 체력을 로그로 남긴다.
        // 상자처럼 체력 개념이 없는 IDamageable은 "N/A"로 표시한다.
        string targetName = (target as UnityEngine.Object)?.name ?? target.GetType().Name;
        string remainingHp = target is IHealthReadable healthReadable
            ? $"{healthReadable.CurrentHP}/{healthReadable.MaxHP}"
            : "N/A";
        Util.Log($"[전투계산] {targetName}에게 최종 데미지 {finalDamage} 적용 - 남은 체력 {remainingHp}");
    }

    /// <summary>
    /// 간이 오버로드: 무기 공격력과 방어력만으로 데미지를 적용한다 (검증/임시용).
    /// 스탯·탈리스만·경감·버프가 없는 단순 계산을 쓴다.
    /// </summary>
    public void ApplyDamageToTarget(IDamageable target, float attack, float defense, Transform attacker)
    {
        ApplyDamageToTarget(target, DamageContext.CreateSimple(attack, defense), attacker);
    }

    /// <summary>무기의 고정 포이즈 데미지 값을 대상에 적용한다 (포이즈 개념이 있는 대상만).</summary>
    public void ApplyPoiseDamage(IPoiseBreakable target, float poiseDamage)
    {
        if (target == null) return;
        target.ApplyPoiseDamage(poiseDamage);
    }

    /// <summary>크리티컬(백어택 등) 처리를 대상에 적용한다 (포이즈 개념이 있는 대상만). attacker는 연출 방향(앞/뒤) 판단용.</summary>
    public void TriggerCritical(IPoiseBreakable target, Transform attacker)
    {
        if (target == null) return;
        target.TriggerCritical(attacker);
    }

    // ===== 연출 요청 (실제 연출은 구독자가 수행) =====

    /// <summary>
    /// 화면 흔들림을 요청한다 (적의 강타 착지, 보스 등장 등 "화면이 울려야 하는" 순간에 호출).
    /// 구독자가 없으면 아무 일도 일어나지 않으며, 호출부는 카메라의 존재를 알 필요가 없다.
    /// </summary>
    /// <param name="strength">흔들림 세기 배율. 1이면 카메라에 설정된 최대 폭으로 흔들린다. 0 이하면 무시된다.</param>
    public void RequestCameraShake(float strength = 1f)
    {
        if (strength <= 0f) return;

        OnCameraShakeRequested?.Invoke(strength);
    }
}