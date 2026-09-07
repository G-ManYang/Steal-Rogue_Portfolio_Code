using System;
using Unity.VisualScripting;
using UnityEngine;

/// <summary>
/// 작성자 : 김형진
/// 플레이어의 정적 스탯(최대치 개념). 현재 HP·포이즈 같은 런타임 변동값은 CombatVitals가 따로 보유한다.
/// 엑셀 원본인 PlayerData를 ApplyFrom으로 주입받아 채워지며, 레벨 성장분이 반영된 "현재 유효 최대치"를 나타낸다.
/// (PlayerData = 불변 원본 / PlayerStats = 런타임 유효 최대치 / 세이브 대상 진행도는 별도 Info 클래스가 담당)
/// </summary>
[Serializable]
public class PlayerStats : ICombatStats
{
    #region Identity

    [Header("Identity")]
    public int Id;
    public string DisplayName;
    public string Name;
    public string Role;
    public int BaseWeaponId;

    #endregion


    #region Vitals

    [Header("HP / FP / Stamina")]
    public float MaxHP = 300f;
    public float MaxFP = 50f;
    public float MaxStamina = 100f;
    public float StaminaRecoveryIdle;
    public float StaminaRecoveryAction;

    [Tooltip("무기 미장착 시 적용할 기본 공격 스태미나 소모량. TODO: 장착 무기의 WeaponData.staminaCost로 교체.")]
    public float BaseStaminaCost = 10f;

    #endregion


    #region PrimaryStats

    [Header("기본 능력치 (룬 레벨업 대상)")]
    public int Mentality;
    public int Endurance;
    public int Strength;
    public int Dexterity;
    public int Faith;

    // 작성자 : 남혜림
    private float _baseMaxHP;
    private float _baseMaxFP;
    private float _baseMaxStamina;
    private float _baseAttackPower;
    private float _basePoise;
    private float _baseSleepResist;
    private float _baseInsanityResist;
    private float _baseBleedResist;
    private float _baseFrostResist;
    private float _basePoisionResist;

    // Level 1 기준 5대 능력치도 기준 값으로 저장해두기 위해 작성 ( Level 1 시트 값 기준 )
    private int _baseMentality;
    private int _baseEndurance;
    private int _baseStrength;
    private int _baseDexterity;
    private int _baseFaith;

    [Header("신앙 : 버프 / 디버프 보정")]
    public float BuffDebuffPotency;

    #endregion


    #region Combat

    [Header("Combat")]
    public float AttackPower = 10f;
    public float Defense = 10f;
    public float ElementDamage;
    public float PoiseDamage;

    /// <summary>패리 성공 시 공격자에게 주는 포이즈 데미지. 일반 공격의 PoiseDamage와 별개로, 스태거를 노리는 값이라 훨씬 크다.</summary>
    public float ParryPoiseDamage;

    /// <summary>시트 원본의 공격 타입 문자열. AttackType 열거형과 이름이 겹치지 않도록 Name 접미사를 붙였다.</summary>
    public string AttackTypeName;

    #endregion


    #region Poise

    [Header("Poise")]
    public float Poise = 20f;
    public float PoiseRecoveryTime;

    public float PoisionResist;  // 작성자: 남혜림

    #endregion


    #region Resistance

    [Header("물리·신앙 저항")]
    public float StrikeResist;
    public float SlashResist;
    public float PierceResist;
    public float FaithResist;

    [Header("상태이상 내성")]
    public float BleedResist;
    public float FrostResist;
    public float InsanityResist;
    public float SleepResist;
    public float PoisonResist;

    #endregion


    #region Movement

    [Header("Movement / Action")]
    public float MoveSpeed = 3.5f;
    public float DodgeIFrame;

    #endregion


    #region ICombatStats

    // CombatVitals<T>가 제네릭 제약으로 요구하는 부분만 노출한다.
    float ICombatStats.MaxHP => MaxHP;
    float ICombatStats.Poise => Poise;

    #endregion


    #region DataInjection

    /// <summary>
    /// PlayerData(엑셀 원본)의 값을 복사해 스탯을 채운다.
    /// 레벨 성장분은 원본을 오염시키지 않기 위해 이 호출 이후 별도로 가산한다.
    /// </summary>
    /// <param name="data">복사할 원본 데이터. null이면 스탯을 건드리지 않고 에러 로그만 남긴다.</param>
    public void ApplyFrom(PlayerData data)
    {
        if (data == null)
        {
            Debug.LogError("[PlayerStats] PlayerData가 null이라 스탯을 주입하지 못했습니다. (id 조회 실패 또는 시트 누락 확인)");
            return;
        }

        Id = data.id;
        DisplayName = data.displayName;
        Name = data.name;
        Role = data.role;
        BaseWeaponId = data.baseWeaponId;

        MaxHP = data.maxHP;
        MaxFP = data.maxFP;
        MaxStamina = data.maxStamina;
        StaminaRecoveryIdle = data.staminaRecoveryIdle;
        StaminaRecoveryAction = data.staminaRecoveryAction;
        BaseStaminaCost = data.baseStaminaCost;

        Mentality = data.mentality;
        Endurance = data.endurance;
        Strength = data.strength;
        Dexterity = data.dexterity;
        Faith = data.faith;

        AttackPower = data.attackPower;
        Defense = data.defense;
        ElementDamage = data.elementDamage;
        PoiseDamage = data.poiseDamage;
        ParryPoiseDamage = data.parryPoiseDamage;
        AttackTypeName = data.attackType;

        Poise = data.poise;
        PoiseRecoveryTime = data.poiseRecoveryTime;

        StrikeResist = data.strikeResist;
        SlashResist = data.slashResist;
        PierceResist = data.pierceResist;
        FaithResist = data.faithResist;

        BleedResist = data.bleedResist;
        FrostResist = data.frostResist;
        InsanityResist = data.insanityResist;
        SleepResist = data.sleepResist;
        PoisonResist = data.poisonResist;

        MoveSpeed = data.moveSpeed;
        DodgeIFrame = data.dodgeIFrame;

        // 작성자: 남혜림  // 스탯 성장 계산의 기준값을 넣기 위해 추가 작성
        _baseMentality = data.mentality;
        _baseEndurance = data.endurance;
        _baseStrength = data.strength;
        _baseDexterity = data.dexterity;
        _baseFaith = data.faith;

        _baseMaxHP = MaxHP;
        _baseMaxFP = MaxFP;
        _baseMaxStamina = MaxStamina;
        _baseAttackPower = AttackPower;
        _basePoise = Poise;
        _baseSleepResist = SleepResist;
        _baseInsanityResist = InsanityResist;
        _baseBleedResist = BleedResist;
        _baseFrostResist = FrostResist;
        _basePoisionResist = PoisonResist;

        // 5대 능력치 기준 값도 함께 저장하기 위해 작성
        _baseMentality = Mentality;
        _baseEndurance = Endurance;
        _baseStrength = Strength;
        _baseDexterity = Dexterity;
        _baseFaith = Faith;
    }

    #endregion


    #region LevelStats
    private static float EvaluateHpGrowthRatio(int level, int maxLevel, float exponent)
    {
        if (maxLevel <= 1)
        {
            return 0f;
        }

        float t = Mathf.Clamp01((level - 1) / (float)(maxLevel - 1));  // Level 1 = 0, maxLevel = 1
        return Mathf.Pow(t, exponent);  // exponent > 1 -> 초반 완만, 후반 급격히 변화
    }

    /// <summary>
    /// Player Level Stats 조정을 위해 추가로 작성하였습니다.
    /// ApplyFrom 이후에 호출해야 합니다. (시트 원본 위에 성장분을 얹는 구조)
    /// 작성자: 남혜림
    /// </summary>
    /// <param name="playerStatsInfo">Player의 상태 값 정보들</param>
    /// <param name="growthFormulaData">Player의 5대 능력치 값들</param>
    public void ApplyLevelGrowth(PlayerStatsInfo playerStatsInfo, WIP_GrowthFormulaData growthFormulaData)
    {
        if (playerStatsInfo == null || growthFormulaData == null)
        {
            return;
        }

        ApplyLevelGrowthFromRaw(playerStatsInfo.Level, playerStatsInfo.MaxLevel, playerStatsInfo.Mentality, playerStatsInfo.Endurance, playerStatsInfo.Strength, playerStatsInfo.Dexterity, playerStatsInfo.Faith, growthFormulaData);
    }


    /// <summary>
    /// 5대 능력치 값을 직접 받아서 상세 스탯 값을 계산해주는 메서드입니다.
    /// 작성자: 남혜림
    /// </summary>
    /// <param name="mentality"></param>
    /// <param name="endurance"></param>
    /// <param name="strength"></param>
    /// <param name="dexterity"></param>
    /// <param name="faith"></param>
    /// <param name="formula"></param>
    public void ApplyLevelGrowthFromRaw(int level, int maxLevel, int mentality, int endurance, int strength, int dexterity, int faith, WIP_GrowthFormulaData formula)
    {
        Mentality = mentality;
        Endurance = endurance;
        Strength = strength;
        Dexterity = dexterity;
        Faith = faith;

        // HP : 시트 기본 값의 배율
        float hpRatio = EvaluateHpGrowthRatio(level, maxLevel, formula.hpGrowthCurveExponent);

        int mentalityGrowth = Mentality - _baseMentality;  // 레벨 1이면 0이 되게끔
        int enduranceGrowth = Endurance - _baseEndurance;
        int strengthGrowth = Strength - _baseStrength;
        int dexterityGrowth = Dexterity - _baseDexterity;
        int faithGrowth = Faith - _baseFaith;
        
        MaxHP = _baseMaxHP * (1.0f + formula.hpmaxMultiplierAtMaxLevel * hpRatio);

        MaxFP = _baseMaxFP + mentalityGrowth * formula.fpPerMentality;
        MaxStamina = _baseMaxStamina + enduranceGrowth * formula.staminaPerEndurance;

        AttackPower = _baseAttackPower + strengthGrowth * formula.attackPerStrength + dexterityGrowth * formula.attackPerDexterity;
        Poise = _basePoise + strengthGrowth * formula.poisePerStrength;

        // 내성 5종
        SleepResist = _baseSleepResist + mentalityGrowth * formula.sleepResistPerMentality;
        InsanityResist = _baseInsanityResist + mentalityGrowth * formula.insanityResistPerMentality;
        BleedResist = _baseBleedResist + enduranceGrowth * formula.bleedResistPerEndurance;
        FrostResist = _baseFrostResist + enduranceGrowth * formula.frostResistPerEndurance;
        PoisionResist = _basePoisionResist + faithGrowth * formula.poisonResistPerFaith;

        // 신앙 : 버프 / 디버프 수치 보정
        BuffDebuffPotency = faithGrowth * formula.buffDebuffPotencyParFaith;
    }
    #endregion
}
