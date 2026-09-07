using System;
using UnityEngine;

/// <summary>
/// 작성자 : 김형진
/// CharacterState&lt;PlayerStats&gt;의 구체화.
/// Unity는 제네릭 MonoBehaviour를 컴포넌트로 직접 GameObject에 붙일 수 없으므로,
/// 플레이어/적마다 이렇게 빈 구체 클래스를 하나씩 만들어 컴포넌트로 사용한다.
/// IGuardable 구현 - 가드 중 정면 공격을 막는다 (HP/포이즈 데미지 무효화, 실제 넉백은 OnGuardBlocked를 구독하는 PlayerController가 처리).
/// 스태미나·FP는 적에게 없는 플레이어 전용 개념이라 공용 CombatVitals가 아니라 이 클래스가 보유한다.
/// </summary>
public class PlayerCombatVitals : CombatVitals<PlayerStats>, IGuardable
{
    [Header("Guard")]
    [Tooltip("가드 판정에 쓰는 무기 강인도. 장착 무기의 WeaponData.guardPoise가 덮어쓰며, 미장착이거나 시트 값이 0일 때만 이 값이 쓰인다.")]
    [SerializeField] private float _weaponGuardPoise = 50f;
    [Tooltip("무기 강인도에 더해지는 가드 보정치(고정 가산).")]
    [SerializeField] private float _guardPoiseCorrection = 20f;
    [Tooltip("공격자가 정면에 있다고 인정할 내적(dot) 임계값. 0이면 좌우 90도까지 정면으로 인정, 높을수록 판정이 좁아진다.")]
    [SerializeField] private float _guardFrontDotThreshold = 0f;

    [Header("Parry")]
    [Tooltip("패리를 인정할 정면 범위(도). 45면 정면 기준 좌우 45도(도합 90도) 안에서 들어온 공격만 패리된다. 가드보다 좁게 잡으려고 별도 값으로 둔다.")]
    [SerializeField] private float _parryFrontHalfAngle = 45f;

    [Header("Stamina")]
    [Tooltip("전투 행동(공격·구르기·가드 성공)이 끝난 뒤 스태미나 자연 회복이 다시 시작되기까지의 지연(초).")]
    [SerializeField] private float _staminaRecoveryDelay = 1f;
    [Tooltip("탈진(스태미나 0)에서 풀려나는 회복 비율. 0.2면 최대치의 20%까지 차야 다시 질주·전투 행동을 할 수 있다. " +
             "0으로 두면 탈진 개념이 꺼지고 예전처럼 0보다 크기만 하면 행동할 수 있다.")]
    [SerializeField] private float _staminaExhaustRecoveryRatio = 0.2f;

    [Header("Flask")]
    [Tooltip("성배병(에스트) 기본 최대 충전 수. 추후 특정 이벤트·아이템 획득으로 증가시킬 예정(아직 미구현) - " +
             "그래서 const가 아니라 인스펙터에서 조정 가능한 값으로 둔다.")]
    [SerializeField] private int _maxFlaskCharges = 3;

    private bool _isGuarding;
    private bool _isParrying;
    private bool _isActing;

    // 무기 장착 전 인스펙터 값. 무기를 해제하면 이 값으로 되돌린다 (이전 무기 값이 남지 않도록).
    private float _baseGuardPoise;

    // 이 시각 이전에는 자연 회복을 하지 않는다. SuspendStaminaRecovery가 매 스텝 뒤로 밀어준다.
    private float _staminaRecoveryResumeTime;

    /// <summary>현재 스태미나. 최대치는 Stats.MaxStamina.</summary>
    public float CurrentStamina { get; private set; }

    /// <summary>
    /// 스태미나가 바닥나 질주·전투 행동이 막힌 상태인지. 0에 닿는 순간 켜지고,
    /// 최대치의 _staminaExhaustRecoveryRatio 만큼 다시 찰 때까지 유지된다.
    ///
    /// "CurrentStamina > 0" 하나로 판정하면 안 되는 이유: 자연 회복은 질주 중에도 계속 돌고(Update),
    /// 소모는 FixedUpdate에서 일어나 두 주기가 어긋난다. 그래서 0에 닿아도 다음 Update가 곧바로
    /// 소수점 값을 올려놓아, 0 언저리에서 진동하며 "바닥났는데 계속 질주·공격이 되는" 상태가 된다.
    /// 회복 임계값을 둬서 한 번 바닥나면 실제로 쉬어야 풀리게 한다.
    /// </summary>
    public bool IsStaminaExhausted { get; private set; }

    /// <summary>현재 FP. 최대치는 Stats.MaxFP.</summary>
    public float CurrentFP { get; private set; }

    /// <summary>현재 남은 성배병 충전 수.</summary>
    public int CurrentFlaskCharges { get; private set; }

    /// <summary>성배병 최대 충전 수. 이벤트·아이템으로 늘어날 수 있어 상수가 아니라 인스펙터 값을 그대로 노출한다.</summary>
    public int MaxFlaskCharges => _maxFlaskCharges;

    /// <summary>
    /// 현재 장착 무기의 시트 데이터. 미장착이거나 조회에 실패하면 null.
    /// 무기 스탯(패리 가능 여부·가드 강인도 등)을 참조할 때의 단일 출처다.
    /// </summary>
    public WeaponData EquippedWeapon { get; private set; }

    /// <summary>스태미나 변동 시 발동한다. (current, max)</summary>
    public event Action<float, float> OnStaminaChanged;

    /// <summary>FP 변동 시 발동한다. (current, max)</summary>
    public event Action<float, float> OnFPChanged;

    /// <summary>성배병 충전 수 변동 시 발동한다. (current, max)</summary>
    public event Action<int, int> OnFlaskChargesChanged;

    /// <summary>가드가 성공적으로 막았을 때(HP 무효화) 발동한다. PlayerController가 구독해 넉백/리액션을 처리한다.</summary>
    public event Action<Transform> OnGuardBlocked;

    /// <summary>패리에 성공했을 때(HP 무효화) 발동한다. PlayerController가 구독해 공격자 포이즈 브레이크/연출을 처리한다.</summary>
    public event Action<Transform> OnParried;

    #region LifeCycle

    protected override void Awake()
    {
        base.Awake(); // Stats 인스턴스 보장 + HP/포이즈 초기화. 시트 주입은 Player가 Start에서 덮어쓴다.

        _baseGuardPoise = _weaponGuardPoise; // 무기 값이 덮기 전에 원본을 보관해둔다.
        RefillStaminaAndFP();
        RefillFlaskCharges();
        Util.Log("플레이어 컴뱃 바이탈 초기화");
    }


    private void Update()
    {
        RecoverStaminaOverTime();
    }

    #endregion


    #region Data Injection

    /// <summary>
    /// 시트(PlayerData)의 원본 값을 Stats에 주입하고, 바뀐 최대치에 맞춰 현재 수치를 모두 다시 채운다.
    /// 조회·에러 처리는 호출부(Player)의 책임이고, 이 메서드는 주입만 담당한다.
    /// 구독자(HUD)가 이미 붙어 있어도 갱신되도록 변경 이벤트를 반드시 발행한다.
    /// TODO: 세이브(PlayerInfo)가 생기면 이 주입 뒤에 레벨 성장분을 가산한다.
    /// </summary>
    /// <param name="data">주입할 시트 데이터. null이면 아무것도 하지 않는다.</param>
    public void ApplyPlayerData(PlayerData data)
    {
        if (data == null) return;

        Stats.ApplyFrom(data);

        ResetForSpawn();      // 최대치가 바뀌었으므로 HP/포이즈 재충전 + OnHPChanged 통지
        RefillStaminaAndFP();
    }


    /// <summary>
    /// 이미 계산이 끝난 스탯을 통째로 교체한다. 성장(레벨업)·장비 반영 결과를 밖에서 만들어 넣는 경로다.
    /// ApplyPlayerData가 "시트 원본을 그대로 주입"하는 것과 달리, 이쪽은 환산까지 끝난 최종값을 받는다.
    /// </summary>
    /// <param name="stats">적용할 최종 스탯. null이면 아무것도 하지 않는다.</param>
    public void ApplyStats(PlayerStats stats)
    {
        if (stats == null) return;

        ResetForSpawn(stats); // 스탯 교체 + HP/포이즈 재충전 + OnHPChanged 통지
        RefillStaminaAndFP();
    }


    /// <summary>
    /// 부활 시 생존 수치를 전부 최대치로 되돌린다.
    /// 공용 ResetForSpawn은 HP·포이즈·사망 플래그까지만 담당하므로, 플레이어 전용인 스태미나·FP는 여기서 함께 채운다.
    /// 스탯 자체는 건드리지 않는다 - 레벨업 결과를 부활로 잃으면 안 된다.
    /// </summary>
    public void ResetForRespawn()
    {
        ResetForSpawn();
        RefillStaminaAndFP();
        RefillFlaskCharges(); // 화톳불 리스폰이므로 성배병도 함께 만회한다.
    }


    /// <summary>
    /// 아군 부활 시 호출한다. 사망 플래그를 푼 뒤 HP를 최대치의 일부만 채운다 - 리스폰과 달리 만회가 아니라 응급처치다.
    /// SetHP를 바로 부르지 않는 이유: IsDead인 동안은 SetHP가 아무것도 하지 않는다(죽은 대상의 수치를 되살리지 않기 위한 방어).
    /// 그래서 ResetForSpawn으로 플래그를 먼저 풀고, 최대치가 된 HP를 그다음에 낮춘다.
    /// </summary>
    /// <param name="healthRatio">회복시킬 HP 비율(0~1). 범위를 벗어나면 잘린다.</param>
    public void ReviveWithHealthRatio(float healthRatio)
    {
        ResetForSpawn();
        RefillStaminaAndFP();

        SetHP(MaxHP * Mathf.Clamp01(healthRatio));
    }


    /// <summary>스태미나·FP를 최대치로 채우고 구독자에게 통지한다.</summary>
    private void RefillStaminaAndFP()
    {
        CurrentStamina = Stats.MaxStamina;
        CurrentFP = Stats.MaxFP;
        IsStaminaExhausted = false; // 가득 채웠으므로 탈진도 함께 푼다 (스폰·리스폰·부활 공통 경로).

        OnStaminaChanged?.Invoke(CurrentStamina, Stats.MaxStamina);
        OnFPChanged?.Invoke(CurrentFP, Stats.MaxFP);
    }

    #endregion


    #region Equipment

    /// <summary>
    /// 장착 무기를 교체하고 방어자측 수치(가드 강인도)를 갱신한다.
    /// 공격자측 수치(공격력·포이즈 데미지)는 WeaponHitBox가 Player에게서 따로 주입받으므로 여기서 다루지 않는다.
    /// </summary>
    /// <param name="weapon">장착할 무기 데이터. null이면 해제로 취급해 가드 강인도를 기본값으로 되돌린다.</param>
    public void EquipWeapon(WeaponData weapon)
    {
        if (weapon == null)
        {
            EquippedWeapon = null;
            _weaponGuardPoise = _baseGuardPoise;
            return;
        }

        EquippedWeapon = weapon;

        // 시트의 guardPoise가 아직 비어 있는 무기가 있어(레이피어 계열이 0), 값이 있을 때만 덮는다.
        // 0을 그대로 넣으면 가드 강인도가 보정치만 남아 사실상 상시 가드 브레이크가 된다.
        if (weapon.guardPoise > 0f)
        {
            _weaponGuardPoise = weapon.guardPoise;
        }
        else
        {
            // 교체 직전 무기 값이 남지 않도록 기본값으로 되돌린다.
            _weaponGuardPoise = _baseGuardPoise;
            Debug.LogWarning($"[PlayerCombatVitals] 무기 '{weapon.displayName}'(id {weapon.id})의 guardPoise가 0이라 " +
                             $"기본값({_baseGuardPoise})을 사용합니다. 무기 시트의 guardPoise를 채워주세요.", this);
        }
    }

    #endregion


    #region Stamina

    /// <summary>
    /// 스태미나를 깎는다. 보유량보다 많아도 0에서 멈추며, 행동 성립 여부는 따지지 않는다.
    /// 행동 가능 판정은 호출부가 CurrentStamina로 먼저 하고, 이 메서드는 소모만 담당한다
    /// (애니메이션을 먼저 재생한 뒤 소모해야 게이지가 모션보다 앞서 줄지 않기 때문에 둘을 분리했다).
    /// </summary>
    /// <param name="amount">깎을 양. 0 이하면 무시한다.</param>
    public void DrainStamina(float amount)
    {
        if (amount <= 0f) return;

        SetStamina(CurrentStamina - amount);
    }


    /// <summary>스태미나를 회복시킨다 (협공 보너스, 소모품 등 외부 회복원용).</summary>
    /// <param name="amount">회복량. 0 이하면 무시한다.</param>
    public void RestoreStamina(float amount)
    {
        if (amount <= 0f) return;

        SetStamina(CurrentStamina + amount);
    }


    /// <summary>
    /// 이동 중(달리기·질주) 여부를 통지한다 (SetGuarding과 같은 패턴).
    /// 이동 중에는 회복 속도가 StaminaRecoveryIdle 대신 StaminaRecoveryAction으로 낮아진다.
    /// 공격·구르기 같은 전투 행동은 회복을 아예 멈춰야 하므로 SuspendStaminaRecovery를 쓴다.
    /// </summary>
    public void SetActing(bool isActing)
    {
        _isActing = isActing;
    }


    /// <summary>
    /// 전투 행동 중임을 알려 자연 회복을 정지시킨다. 행동이 지속되는 동안 매 스텝 호출하면 되고,
    /// 호출이 끊긴 시점부터 _staminaRecoveryDelay 만큼 더 지난 뒤에 회복이 재개된다.
    /// (행동 "종료" 시점을 따로 감지하지 않아도 되도록, 마지막 호출 기준으로 지연을 계산한다.)
    /// </summary>
    public void SuspendStaminaRecovery()
    {
        _staminaRecoveryResumeTime = Time.time + _staminaRecoveryDelay;
    }


    /// <summary>매 프레임 스태미나를 자연 회복시킨다. 회복 속도는 이동 상태에 따라 시트 값에서 고른다.</summary>
    private void RecoverStaminaOverTime()
    {
        if (IsDead) return;
        if (Time.time < _staminaRecoveryResumeTime) return; // 전투 행동 중 + 종료 후 지연 구간
        if (CurrentStamina >= Stats.MaxStamina) return;

        float recoveryPerSecond = _isActing ? Stats.StaminaRecoveryAction : Stats.StaminaRecoveryIdle;
        SetStamina(CurrentStamina + recoveryPerSecond * Time.deltaTime);
    }


    /// <summary>스태미나를 0~최대치로 잘라 반영하고, 실제로 값이 바뀐 경우에만 이벤트를 발동한다.</summary>
    private void SetStamina(float value)
    {
        float clamped = Mathf.Clamp(value, 0f, Stats.MaxStamina);
        if (Mathf.Approximately(clamped, CurrentStamina)) return;

        CurrentStamina = clamped;
        UpdateStaminaExhausted();
        OnStaminaChanged?.Invoke(CurrentStamina, Stats.MaxStamina);
    }


    /// <summary>
    /// 탈진 상태를 갱신한다. 0에 닿으면 켜지고, 임계값 이상으로 회복되면 풀린다.
    /// 켜는 조건과 푸는 조건을 다르게 둔 것(히스테리시스)이 핵심이다 - 같은 값으로 두면
    /// 0 근처에서 켜졌다 풀렸다 하며 원래 증상이 그대로 남는다.
    /// </summary>
    private void UpdateStaminaExhausted()
    {
        if (_staminaExhaustRecoveryRatio <= 0f)
        {
            IsStaminaExhausted = false; // 탈진 개념을 끈 설정 - 판정 자체를 하지 않는다.
            return;
        }

        if (!IsStaminaExhausted)
        {
            if (CurrentStamina <= 0f) IsStaminaExhausted = true;
            return;
        }

        if (CurrentStamina >= Stats.MaxStamina * _staminaExhaustRecoveryRatio) IsStaminaExhausted = false;
    }

    #endregion


    #region FP

    /// <summary>FP가 충분하면 소모하고 true, 부족하면 아무것도 하지 않고 false를 반환한다.</summary>
    /// <param name="amount">소모량. 0 이하면 소모 없이 true.</param>
    /// <returns>소모에 성공했으면 true.</returns>
    public bool TryConsumeFP(float amount)
    {
        if (amount <= 0f) return true;
        if (CurrentFP < amount) return false;

        SetFP(CurrentFP - amount);
        return true;
    }


    /// <summary>FP를 회복시킨다. FP는 자연 회복이 없어 소모품·협공 등 외부 회복원으로만 오른다.</summary>
    /// <param name="amount">회복량. 0 이하면 무시한다.</param>
    public void RestoreFP(float amount)
    {
        if (amount <= 0f) return;

        SetFP(CurrentFP + amount);
    }


    /// <summary>FP를 0~최대치로 잘라 반영하고, 실제로 값이 바뀐 경우에만 이벤트를 발동한다.</summary>
    private void SetFP(float value)
    {
        float clamped = Mathf.Clamp(value, 0f, Stats.MaxFP);
        if (Mathf.Approximately(clamped, CurrentFP)) return;

        CurrentFP = clamped;
        OnFPChanged?.Invoke(CurrentFP, Stats.MaxFP);
    }

    #endregion


    #region Flask

    /// <summary>충전이 남아 있으면 하나 소모하고 true, 없으면 아무것도 하지 않고 false를 반환한다.</summary>
    /// <returns>소모에 성공했으면 true.</returns>
    public bool TryConsumeFlaskCharge()
    {
        if (CurrentFlaskCharges <= 0) return false;

        CurrentFlaskCharges--;
        OnFlaskChargesChanged?.Invoke(CurrentFlaskCharges, _maxFlaskCharges);
        return true;
    }


    /// <summary>충전을 최대치로 채운다. 화톳불 등 리필 지점에서 호출한다.</summary>
    public void RefillFlaskCharges()
    {
        CurrentFlaskCharges = _maxFlaskCharges;
        OnFlaskChargesChanged?.Invoke(CurrentFlaskCharges, _maxFlaskCharges);
    }

    #endregion


    #region Guard

    /// <summary>PlayerController가 가드 입력 상태를 통지할 때 호출한다 (SetCriticalWindowOpen과 같은 패턴).</summary>
    public void SetGuarding(bool isGuarding)
    {
        _isGuarding = isGuarding;
    }


    /// <summary>PlayerController가 패리 유효 구간의 시작/종료를 통지할 때 호출한다 (SetGuarding과 같은 패턴).</summary>
    public void SetParrying(bool isParrying)
    {
        _isParrying = isParrying;
    }


    /// <summary>
    /// 공격자가 정면 판정 범위 안에 있는지. 가드와 패리가 각자 다른 임계값을 쓰므로 기준을 인자로 받는다.
    /// </summary>
    /// <param name="attacker">공격자 트랜스폼.</param>
    /// <param name="dotThreshold">정면으로 인정할 내적 임계값. 클수록 판정이 좁다.</param>
    private bool IsFrontAttack(Transform attacker, float dotThreshold)
    {
        Vector3 toAttacker = attacker.position - transform.position;

        return Vector3.Dot(transform.forward, toAttacker.normalized) >= dotThreshold;
    }


    /// <summary>패리 정면 범위(각도)를 내적 임계값으로 환산한다. 인스펙터는 다루기 쉬운 각도로, 판정은 내적으로 한다.</summary>
    private float ParryFrontDotThreshold => Mathf.Cos(_parryFrontHalfAngle * Mathf.Deg2Rad);


    /// <summary>
    /// 피격 직전에 WeaponHitBox가 호출하는 방어 판정. 패리 유효 구간이면 패리로, 가드 중이면 가드로 처리한다.
    /// 둘 중 하나로 막았으면 true(HP/포이즈 데미지 전부 무효화)를, 그 외(무방비/측후면 공격/가드 브레이크)에는 false를 반환한다.
    /// 패리 무기는 가드를 켜지 않으므로 두 상태가 동시에 서는 경우는 없지만, 순서상 패리를 먼저 본다.
    /// </summary>
    public bool TryGuard(Transform attacker, float incomingPoiseDamage)
    {
        if (attacker == null) return false;
        if (!_isParrying && !_isGuarding) return false;

        if (_isParrying)
        {
            if (!IsFrontAttack(attacker, ParryFrontDotThreshold))
            {
                Util.Log($"[패리] 정면 {_parryFrontHalfAngle}도 범위를 벗어난 공격이라 패리 무효 - 그대로 피격 처리.");
                return false;
            }

            Util.Log($"[패리] 성공! {attacker.name}의 공격을 받아넘김 - 데미지 무효.");
            OnParried?.Invoke(attacker);
            return true;
        }

        if (!IsFrontAttack(attacker, _guardFrontDotThreshold))
        {
            Util.Log("[가드] 정면 공격이 아니라서 가드 무효 - 그대로 피격 처리.");
            return false;
        }

        float effectiveGuardPoise = _weaponGuardPoise + _guardPoiseCorrection;
        if (incomingPoiseDamage > effectiveGuardPoise)
        {
            Util.Log($"[가드] 가드 브레이크! 공격 포이즈데미지 {incomingPoiseDamage} > 가드 강인도 {effectiveGuardPoise}(무기 {_weaponGuardPoise} + 보정 {_guardPoiseCorrection}) - 그대로 피격 처리.");
            return false;
        }

        Util.Log($"[가드] 정면 공격 막음! 포이즈데미지 {incomingPoiseDamage} <= 가드 강인도 {effectiveGuardPoise}(무기 {_weaponGuardPoise} + 보정 {_guardPoiseCorrection}) - 데미지 무효, 넉백 발동.");
        OnGuardBlocked?.Invoke(attacker);
        return true;
    }

    #endregion
}
