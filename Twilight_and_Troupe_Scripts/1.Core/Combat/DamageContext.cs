/// <summary>
/// 작성자 : 김형진
/// 데미지 계산(기획서 1~5단계)에 필요한 입력값들을 한데 모은 구조체.
/// CombatManager.CalculateDamage가 이 값들을 받아 단계별로 최종 데미지를 산출한다.
/// 미정 단계(3단계 중간 구간, 경감률/버프 밸런싱 등)는 기본값(영향 없음)으로 두고 추후 채운다.
/// </summary>
public struct DamageContext
{
    // ===== 1단계: 최종 공격력 = 무기 공격력 + 스탯 보정(근력/기량/신앙) + 탈리스만 공격력 =====
    public float WeaponAttack; // 플레이어가 장착한 무기 기본 베이스 공격력

    // 현재 스탯 = 현재 레벨 스탯 + 탈리스만 스탯 추가치. 이 값을 채우는 쪽(플레이어/적 스탯 시스템)이
    // 탈리스만의 스탯 보너스(근력/기량/신앙 +수치)를 미리 합산해서 넘겨야 한다 - CombatManager는 합산된 값만 받는다.
    public float Strength;
    public float Dexterity;
    public float Faith;
    public float TalismanAttack; // 탈리스만 자체의 공격력 수치 (스탯 보정과 별개)

    // ===== 2단계: base = 최종 공격력 × (공격계수 / 100) =====
    public float SkillCoefficient; // 스킬/모션별 공격계수 (100이면 1배)

    // ===== 3단계: 방어력 적용 (구간별 감쇄) =====
    public float TargetDefense;

    // ===== 4단계: 경감률 (부위/속성 내성 등). 1.0이면 경감 없음 =====
    // AttackType이 None이 아니고 대상이 IAttackTypeResistant를 구현하면, CombatManager가 대상의 저항치로
    // MitigationRate를 계산해 덮어쓴다 (호출부가 직접 계산할 필요 없음). None이면 아래 값을 그대로 쓴다.
    public AttackType AttackType; // 이 데미지 인스턴스의 공격 타입(타격/베기/찌르기/신앙). 근력/기량/신앙 "스탯"의 Faith와는 별개 개념.
    public float MitigationRate;

    // ===== 5단계: 버프 배율 (탈리스만 패시브/소모품/영약). 1.0이면 버프 없음 =====
    public float BuffMultiplier;

    /// <summary>
    /// 검증/임시용 기본 컨텍스트를 만든다.
    /// 스탯 보정·탈리스만·경감·버프가 없는 "무기 공격력 그대로" 상태이며,
    /// 공격계수 100(=1배), 경감률 1.0, 버프 1.0으로 둔다.
    /// </summary>
    public static DamageContext CreateSimple(float weaponAttack, float targetDefense)
    {
        return new DamageContext
        {
            WeaponAttack = weaponAttack,
            Strength = 0f,
            Dexterity = 0f,
            Faith = 0f,
            TalismanAttack = 0f,
            SkillCoefficient = 100f,
            TargetDefense = targetDefense,
            AttackType = AttackType.None, // 공격 타입 미지정 - 저항 자동 조회를 건너뛴다 (무기 데이터 연동 전 임시 경로).
            MitigationRate = 1f,
            BuffMultiplier = 1f,
        };
    }
}