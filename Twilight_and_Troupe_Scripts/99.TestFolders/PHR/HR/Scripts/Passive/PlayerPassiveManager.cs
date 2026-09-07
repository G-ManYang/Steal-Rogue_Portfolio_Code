using System.Collections.Generic;
using UnityEngine;

public class PlayerPassiveManager : MonoBehaviour
{
    [Header("Player Stats")]
    [SerializeField] private PlayerStats playerStats;

    [Header("Player Combat Vitals")]
    [SerializeField] private PlayerCombatVitals combatVitals;

    // 수정자: 김형진 [Instance 대신 같은 오브젝트의 Player에서 가져오도록 변경 / 장비가 싱글턴이 아니게 되어 플레이어마다 따로 있고,
    //                 이 컴포넌트는 플레이어 오브젝트에 붙으므로 "자기 플레이어"의 장비를 봐야 한다]
    // PlayerEquipmentInfo는 순수 C# 클래스이므로
    // Inspector가 아니라 Player를 통해 가져온다.
    private PlayerEquipmentInfo equipmentInfo;

    // 작성자: 김형진  // 장비를 얻어올 자기 플레이어. Player는 실행 순서가 앞서(-100) Awake 시점에 이미 장비를 만들어 둔 상태다.
    [SerializeField] private Player player;

    // 현재 활성화된 패시브 효과
    private readonly List<PassiveEffectInstance> _effects =
        new List<PassiveEffectInstance>();

    // ============================================================
    // 기본 스탯
    // ============================================================

    // 패시브가 적용되기 전의 원본 스탯을 보관한다.
    // 패시브 계산 결과를 다시 기본값으로 사용하지 않기 위해 필요하다.
    private PlayerStats _baseStats;

    private bool _baseStatsInitialized;

    // ============================================================
    // Unity
    // ============================================================

    private void Awake()
    {
        // --------------------------------------------------------
        // PlayerCombatVitals
        // --------------------------------------------------------

        if (combatVitals == null)
        {
            combatVitals = GetComponent<PlayerCombatVitals>();
        }

        // --------------------------------------------------------
        // PlayerStats
        // --------------------------------------------------------

        if (playerStats == null && combatVitals != null)
        {
            playerStats = combatVitals.Stats;
        }

        // --------------------------------------------------------
        // PlayerEquipmentInfo
        // --------------------------------------------------------

        // 수정자: 김형진 [PlayerEquipmentInfo.Instance -> 같은 오브젝트의 Player가 가진 playerEquipmentInfo /
        //                 combatVitals와 같은 방식으로 인스펙터 연결이 비어 있으면 GetComponent로 채운다 - 인스펙터 작업 없이도 동작하게]
        if (player == null)
        {
            player = GetComponent<Player>();
        }

        equipmentInfo = player != null ? player.playerEquipmentInfo : null;

        // --------------------------------------------------------
        // 참조 검사
        // --------------------------------------------------------

        if (combatVitals == null)
        {
            Debug.LogError(
                "[PlayerPassiveManager] PlayerCombatVitals를 찾을 수 없습니다.",
                this
            );
        }

        if (playerStats == null)
        {
            Debug.LogError(
                "[PlayerPassiveManager] PlayerStats를 찾을 수 없습니다.",
                this
            );
        }

        if (equipmentInfo == null)
        {
            Debug.LogError(
                "[PlayerPassiveManager] PlayerEquipmentInfo를 가져올 수 없습니다."
            );
        }
    }

    private void OnEnable()
    {
        // 수정자: 김형진 [PlayerEquipmentInfo.Instance -> 자기 Player의 playerEquipmentInfo / 장비 탈싱글턴에 따른 교체.
        //                 Player는 실행 순서가 -100이라 이 시점에는 장비가 이미 만들어져 있다]
        if (player == null)
        {
            player = GetComponent<Player>();
        }

        equipmentInfo = player != null ? player.playerEquipmentInfo : null;

        if (equipmentInfo != null)
        {
            equipmentInfo.OnEquipmentChanged += OnEquipmentChanged;

            Debug.Log(
                "[PlayerPassiveManager] PlayerEquipmentInfo 이벤트 연결 성공"
            );
        }
    }

    private void OnDisable()
    {
        if (equipmentInfo != null)
        {
            equipmentInfo.OnEquipmentChanged -= OnEquipmentChanged;
        }
    }

    private void Start()
    {
        InitializeBaseStats();

        RefreshEquipmentEffects();
    }

    // ============================================================
    // 기본 스탯 초기화
    // ============================================================

    /// <summary>
    /// 패시브 적용 전의 PlayerStats를 기준 스탯으로 저장한다.
    /// </summary>
    private void InitializeBaseStats()
    {
        if (playerStats == null)
        {
            Debug.LogError(
                "[PlayerPassiveManager] PlayerStats가 없어 기본 스탯을 초기화할 수 없습니다."
            );

            return;
        }

        _baseStats = ClonePlayerStats(playerStats);

        _baseStatsInitialized = true;

        Debug.Log(
            "[PlayerPassiveManager] 기본 스탯 저장 완료 | " +
            $"MaxHP: {_baseStats.MaxHP} | " +
            $"MaxFP: {_baseStats.MaxFP} | " +
            $"MaxStamina: {_baseStats.MaxStamina} | " +
            $"AttackPower: {_baseStats.AttackPower} | " +
            $"Defense: {_baseStats.Defense} | " +
            $"Poise: {_baseStats.Poise} | " +
            $"DodgeIFrame: {_baseStats.DodgeIFrame}"
        );
    }

    /// <summary>
    /// 레벨업 등으로 PlayerStats의 기본 스탯이 변경된 뒤 호출한다.
    ///
    /// 주의:
    /// 현재 PlayerStats가 이미 패시브 적용 상태라면 그 값을 그대로
    /// 기본값으로 저장하면 안 된다.
    ///
    /// 따라서 호출 시점에는 반드시 패시브가 적용되기 전의
    /// PlayerStats가 들어와 있어야 한다.
    /// </summary>
    public void RefreshBaseStats()
    {
        if (playerStats == null)
        {
            return;
        }

        _baseStats = ClonePlayerStats(playerStats);
        _baseStatsInitialized = true;

        Debug.Log(
            "[PlayerPassiveManager] 기본 스탯 갱신 | " +
            $"MaxHP: {_baseStats.MaxHP} | " +
            $"MaxFP: {_baseStats.MaxFP} | " +
            $"MaxStamina: {_baseStats.MaxStamina}"
        );

        RecalculateStats();
    }

    // ============================================================
    // PlayerStats 복사
    // ============================================================

    /// <summary>
    /// PlayerStats를 복제한다.
    ///
    /// 패시브 계산 결과를 원본 기본 스탯에 누적시키지 않기 위해 사용한다.
    /// </summary>
    private PlayerStats ClonePlayerStats(PlayerStats source)
    {
        if (source == null)
        {
            return null;
        }

        // PlayerStats의 필드가 전부 직렬화 가능한 값이므로
        // JsonUtility를 이용해 안전하게 복제한다.
        string json =
            JsonUtility.ToJson(source);

        return JsonUtility.FromJson<PlayerStats>(json);
    }

    // ============================================================
    // 장비 변경
    // ============================================================

    private void OnEquipmentChanged(int slotIndex, int itemId)
    {
        Debug.Log(
            $"[PlayerPassiveManager] 장비 변경 감지 | " +
            $"Slot: {slotIndex} | ItemID: {itemId}"
        );

        RefreshEquipmentEffects();
    }

    private void RefreshEquipmentEffects()
    {
        _effects.Clear();

        Debug.Log(
            "[PlayerPassiveManager] ===== 장비 패시브 갱신 시작 ====="
        );

        // --------------------------------------------------------
        // EquipmentInfo
        // --------------------------------------------------------

        // 수정자: 김형진 [PlayerEquipmentInfo.Instance -> 자기 Player의 playerEquipmentInfo / 장비 탈싱글턴에 따른 교체]
        if (equipmentInfo == null)
        {
            if (player == null)
            {
                player = GetComponent<Player>();
            }

            equipmentInfo = player != null ? player.playerEquipmentInfo : null;
        }

        if (equipmentInfo == null)
        {
            Debug.LogError(
                "[PlayerPassiveManager] PlayerEquipmentInfo를 가져올 수 없습니다."
            );

            return;
        }

        // --------------------------------------------------------
        // DataManager
        // --------------------------------------------------------

        if (DataManager.Instance == null)
        {
            Debug.LogError(
                "[PlayerPassiveManager] DataManager가 없습니다."
            );

            return;
        }

        // --------------------------------------------------------
        // Equipment Slots
        // --------------------------------------------------------

        PlayerEquipmentSlotData[] equipmentSlots =
            equipmentInfo.GetEquipmentItems();

        if (equipmentSlots == null)
        {
            Debug.LogWarning(
                "[PlayerPassiveManager] 장비 슬롯 데이터를 가져오지 못했습니다."
            );

            return;
        }

        // --------------------------------------------------------
        // 탈리스만 슬롯 3 ~ 5
        // --------------------------------------------------------

        for (int slotIndex = 3; slotIndex <= 5; slotIndex++)
        {
            if (slotIndex >= equipmentSlots.Length)
            {
                continue;
            }

            int itemId =
                equipmentSlots[slotIndex].equippedItemId;

            if (itemId <= 0)
            {
                continue;
            }

            TalismanData talisman =
                DataManager.Instance.GetTalismanById(itemId);

            if (talisman == null)
            {
                Debug.LogWarning(
                    $"[PlayerPassiveManager] 탈리스만 데이터를 찾을 수 없습니다. " +
                    $"Slot: {slotIndex} | ItemID: {itemId}"
                );

                continue;
            }

            Debug.Log(
                $"[PlayerPassiveManager] 탈리스만 확인 | " +
                $"Slot: {slotIndex} | " +
                $"ItemID: {itemId} | " +
                $"EffectID: {talisman.effectId} | " +
                $"Base: {talisman.Base} | " +
                $"Rate: {talisman.Rate}"
            );

            IPassiveEffect effect =
                PassiveEffectFactory.Create(
                    talisman.effectId,
                    talisman.Base,
                    talisman.Rate
                );

            if (effect == null)
            {
                Debug.LogWarning(
                    $"[PlayerPassiveManager] 패시브 효과 생성 실패 | " +
                    $"EffectID: {talisman.effectId}"
                );

                continue;
            }

            AddEffectInternal(effect, -1f);
        }

        Debug.Log(
            $"[PlayerPassiveManager] 장비 패시브 갱신 완료 | " +
            $"등록 효과: {_effects.Count}개"
        );

        RecalculateStats();
    }

    // ============================================================
    // Effect 관리
    // ============================================================

    private void AddEffectInternal(
        IPassiveEffect effect,
        float duration)
    {
        if (effect == null)
        {
            return;
        }

        _effects.Add(
            new PassiveEffectInstance(effect, duration)
        );
    }

    public void AddEffect(
        IPassiveEffect effect,
        float duration)
    {
        if (effect == null)
        {
            return;
        }

        _effects.Add(
            new PassiveEffectInstance(effect, duration)
        );

        RecalculateStats();
    }

    public void RemoveEffect(IPassiveEffect effect)
    {
        if (effect == null)
        {
            return;
        }

        for (int i = _effects.Count - 1; i >= 0; i--)
        {
            if (_effects[i].Effect == effect)
            {
                _effects.RemoveAt(i);
            }
        }

        RecalculateStats();
    }

    public void RegisterTalisman(TalismanData talisman)
    {
        if (talisman == null)
        {
            return;
        }

        IPassiveEffect effect =
            PassiveEffectFactory.Create(
                talisman.effectId,
                talisman.Base,
                talisman.Rate
            );

        AddEffect(effect, -1f);
    }

    public void ClearAllEquipmentEffects()
    {
        _effects.Clear();

        RecalculateStats();
    }

    // ============================================================
    // Passive Calculation
    // ============================================================

    public float ModifyMaxHP(float baseValue)
    {
        float result = baseValue;

        foreach (PassiveEffectInstance instance in _effects)
        {
            if (instance.Effect == null)
            {
                continue;
            }

            result =
                instance.Effect.ModifyMaxHP(result);
        }

        return result;
    }

    public float ModifyMaxFP(float baseValue)
    {
        float result = baseValue;

        foreach (PassiveEffectInstance instance in _effects)
        {
            if (instance.Effect == null)
            {
                continue;
            }

            result =
                instance.Effect.ModifyMaxFP(result);
        }

        return result;
    }

    public float ModifyMaxStamina(float baseValue)
    {
        float result = baseValue;

        foreach (PassiveEffectInstance instance in _effects)
        {
            if (instance.Effect == null)
            {
                continue;
            }

            result =
                instance.Effect.ModifyMaxStamina(result);
        }

        return result;
    }

    public float ModifyStaminaRecovery(float baseValue)
    {
        float result = baseValue;

        foreach (PassiveEffectInstance instance in _effects)
        {
            if (instance.Effect == null)
            {
                continue;
            }

            result =
                instance.Effect.ModifyStaminaRecovery(result);
        }

        return result;
    }

    public float ModifyAttackPower(float baseValue)
    {
        float result = baseValue;

        foreach (PassiveEffectInstance instance in _effects)
        {
            if (instance.Effect == null)
            {
                continue;
            }

            result =
                instance.Effect.ModifyAttackPower(result);
        }

        return result;
    }

    public float ModifyPoise(float baseValue)
    {
        float result = baseValue;

        foreach (PassiveEffectInstance instance in _effects)
        {
            if (instance.Effect == null)
            {
                continue;
            }

            result =
                instance.Effect.ModifyPoise(result);
        }

        return result;
    }

    public float ModifyDodge(float baseValue)
    {
        float result = baseValue;

        foreach (PassiveEffectInstance instance in _effects)
        {
            if (instance.Effect == null)
            {
                continue;
            }

            result =
                instance.Effect.ModifyDodge(result);
        }

        return result;
    }

    public float ModifyPhysicalDamageReduction(float baseValue)
    {
        float result = baseValue;

        foreach (PassiveEffectInstance instance in _effects)
        {
            if (instance.Effect == null)
            {
                continue;
            }

            result =
                instance.Effect.ModifyPhysicalDamageReduction(result);
        }

        return result;
    }

    public float ModifyStatusResistance(float baseValue)
    {
        float result = baseValue;

        foreach (PassiveEffectInstance instance in _effects)
        {
            if (instance.Effect == null)
            {
                continue;
            }

            result =
                instance.Effect.ModifyStatusResistance(result);
        }

        return result;
    }

    public float ModifyGuardStrength(float baseValue)
    {
        float result = baseValue;

        foreach (PassiveEffectInstance instance in _effects)
        {
            if (instance.Effect == null)
            {
                continue;
            }

            result =
                instance.Effect.ModifyGuardStrength(result);
        }

        return result;
    }

    public float ModifyCriticalDamage(float baseValue)
    {
        float result = baseValue;

        foreach (PassiveEffectInstance instance in _effects)
        {
            if (instance.Effect == null)
            {
                continue;
            }

            result =
                instance.Effect.ModifyCriticalDamage(result);
        }

        return result;
    }

    public float ModifyPoiseDamage(float baseValue)
    {
        float result = baseValue;

        foreach (PassiveEffectInstance instance in _effects)
        {
            if (instance.Effect == null)
            {
                continue;
            }

            result =
                instance.Effect.ModifyPoiseDamage(result);
        }

        return result;
    }

    public float ModifySkillDamage(float baseValue)
    {
        float result = baseValue;

        foreach (PassiveEffectInstance instance in _effects)
        {
            if (instance.Effect == null)
            {
                continue;
            }

            result =
                instance.Effect.ModifySkillDamage(result);
        }

        return result;
    }

    public float ModifyDexterity(float baseValue)
    {
        float result = baseValue;

        foreach (PassiveEffectInstance instance in _effects)
        {
            if (instance.Effect == null)
            {
                continue;
            }

            result =
                instance.Effect.ModifyDexterity(result);
        }

        return result;
    }

    public float ModifySkillFPCost(float baseValue)
    {
        float result = baseValue;

        foreach (PassiveEffectInstance instance in _effects)
        {
            if (instance.Effect == null)
            {
                continue;
            }

            result =
                instance.Effect.ModifySkillFPCost(result);
        }

        return result;
    }

    public float ModifyRuneReward(float baseValue)
    {
        float result = baseValue;

        foreach (PassiveEffectInstance instance in _effects)
        {
            if (instance.Effect == null)
            {
                continue;
            }

            result =
                instance.Effect.ModifyRuneReward(result);
        }

        return result;
    }

    public float ModifyFlaskHeal(float baseValue)
    {
        float result = baseValue;

        foreach (PassiveEffectInstance instance in _effects)
        {
            if (instance.Effect == null)
            {
                continue;
            }

            result =
                instance.Effect.ModifyFlaskHeal(result);
        }

        return result;
    }



    // Notify로 시작되는 메서드는 이벤트 감지 후 실행 = 호출하여 연결해야함
    public void NotifyAttackHit()
    {
        foreach (PassiveEffectInstance instance in _effects)
        {
            if (instance.Effect == null)
            {
                continue;
            }

            instance.Effect.OnAttackHit();

            if (instance.Effect is ConsecutiveAttackHealPassiveEffect healEffect)
            {
                if (!healEffect.IsTriggered)
                {
                    continue;
                }

                if (combatVitals == null)
                {
                    Debug.LogError(
                        "[PlayerPassiveManager] PlayerCombatVitals가 없습니다."
                    );

                    continue;
                }

                float healAmount =
                    healEffect.GetHealAmount();

                float beforeHP =
                    combatVitals.CurrentHP;

                combatVitals.Heal(healAmount);

                Debug.Log(
                    $"[PlayerPassiveManager] 연속 공격 회복 발동 | " +
                    $"회복량: {healAmount} | " +
                    $"HP: {beforeHP} → {combatVitals.CurrentHP} | " +
                    $"MaxHP: {combatVitals.MaxHP}"
                );
            }
        }
    }

    public void NotifyEnemyKilled()
    {
        foreach (PassiveEffectInstance instance in _effects)
        {
            if (instance.Effect == null)
            {
                continue;
            }

            instance.Effect.OnEnemyKilled();

            if (instance.Effect is EnemyKillHealPassiveEffect healEffect)
            {
                if (combatVitals == null)
                {
                    Debug.LogError(
                        "[PlayerPassiveManager] PlayerCombatVitals가 없습니다."
                    );

                    continue;
                }

                float healAmount =
                    healEffect.GetHealAmount();

                float beforeHP =
                    combatVitals.CurrentHP;

                combatVitals.Heal(healAmount);

                Debug.Log(
                    $"[PlayerPassiveManager] 적 처치 HP 회복 발동 | " +
                    $"회복량: {healAmount} | " +
                    $"HP: {beforeHP} → {combatVitals.CurrentHP}"
                );
            }
        }
    }

    public void NotifyCriticalHit()
    {
        if (combatVitals == null)
        {
            Debug.LogError(
                "[PlayerPassiveManager] PlayerCombatVitals가 없습니다."
            );

            return;
        }

        foreach (PassiveEffectInstance instance in _effects)
        {
            if (instance.Effect == null)
            {
                continue;
            }

            // 모든 치명타 관련 패시브에 치명타 발생을 전달
            instance.Effect.OnCriticalHit();

            // ========================================================
            // 치명적인 일격으로 HP 회복
            // ========================================================

            if (instance.Effect is CriticalHitHealHPPassiveEffect hpEffect)
            {
                float healAmount =
                    hpEffect.GetHealAmount();

                float beforeHP =
                    combatVitals.CurrentHP;

                combatVitals.Heal(healAmount);

                Debug.Log(
                    $"[PlayerPassiveManager] 치명적인 일격 HP 회복 | " +
                    $"회복량: {healAmount} | " +
                    $"HP: {beforeHP} → {combatVitals.CurrentHP}"
                );
            }

            // ========================================================
            // 치명적인 일격으로 FP 회복
            // ========================================================

            if (instance.Effect is CriticalHitRestoreFPPassiveEffect fpEffect)
            {
                float restoreAmount =
                    fpEffect.GetRestoreAmount();

                float beforeFP =
                    combatVitals.CurrentFP;

                combatVitals.RestoreFP(restoreAmount);

                Debug.Log(
                    $"[PlayerPassiveManager] 치명적인 일격 FP 회복 | " +
                    $"회복량: {restoreAmount} | " +
                    $"FP: {beforeFP} → {combatVitals.CurrentFP}"
                );
            }
        }
    }

    public void NotifyAttackInterrupted()
    {
        foreach (PassiveEffectInstance instance in _effects)
        {
            if (instance.Effect is ConsecutiveAttackPowerPassiveEffect effect)
            {
                effect.ResetConsecutiveAttack();
            }
        }
    }

    public bool NotifyPlayerDeath()
    {
        foreach (PassiveEffectInstance instance in _effects)
        {
            if (instance.Effect == null)
                continue;

            if (instance.Effect.OnPlayerDeath())
            {
                Debug.Log(
                    $"[PlayerPassiveManager] 룬 손실 방지 발동 | " +
                    $"EffectID: {instance.Effect.EffectId}"
                );

                return true;
            }
        }

        return false;
    }

    // ============================================================
    // 최종 스탯 계산
    // ============================================================

    private void RecalculateStats()
    {
        if (!_baseStatsInitialized)
        {
            InitializeBaseStats();
        }

        if (_baseStats == null)
        {
            Debug.LogError(
                "[PlayerPassiveManager] 기본 스탯이 없습니다."
            );

            return;
        }

        if (combatVitals == null)
        {
            Debug.LogError(
                "[PlayerPassiveManager] PlayerCombatVitals가 없습니다."
            );

            return;
        }

        // ========================================================
        // 패시브 계산용 최종 Stats 생성
        // ========================================================

        PlayerStats finalStats =
            ClonePlayerStats(_baseStats);

        if (finalStats == null)
        {
            Debug.LogError(
                "[PlayerPassiveManager] 최종 PlayerStats 생성 실패"
            );

            return;
        }

        // ========================================================
        // 기본값
        // ========================================================

        float baseMaxHP =
            finalStats.MaxHP;

        float baseMaxFP =
            finalStats.MaxFP;

        float baseMaxStamina =
            finalStats.MaxStamina;

        float baseStaminaRecoveryIdle =
            finalStats.StaminaRecoveryIdle;

        float baseStaminaRecoveryAction =
            finalStats.StaminaRecoveryAction;

        float baseAttackPower =
            finalStats.AttackPower;

        float basePoise =
            finalStats.Poise;

        float baseDodgeIFrame =
            finalStats.DodgeIFrame;

        // ========================================================
        // 패시브 계산
        // ========================================================

        float finalMaxHP =
            ModifyMaxHP(baseMaxHP);

        float finalMaxFP =
            ModifyMaxFP(baseMaxFP);

        float finalMaxStamina =
            ModifyMaxStamina(baseMaxStamina);

        float finalStaminaRecoveryIdle =
            ModifyStaminaRecovery(baseStaminaRecoveryIdle);

        float finalStaminaRecoveryAction =
            ModifyStaminaRecovery(baseStaminaRecoveryAction);

        float finalAttackPower =
            ModifyAttackPower(baseAttackPower);

        float finalPoise =
            ModifyPoise(basePoise);

        float finalDodgeIFrame =
            ModifyDodge(baseDodgeIFrame);

        // ========================================================
        // 최종값을 새로운 PlayerStats에 적용
        // ========================================================

        finalStats.MaxHP =
            finalMaxHP;

        finalStats.MaxFP =
            finalMaxFP;

        finalStats.MaxStamina =
            finalMaxStamina;

        finalStats.StaminaRecoveryIdle =
            finalStaminaRecoveryIdle;

        finalStats.StaminaRecoveryAction =
            finalStaminaRecoveryAction;

        finalStats.AttackPower =
            finalAttackPower;

        finalStats.Poise =
            finalPoise;

        finalStats.DodgeIFrame =
            finalDodgeIFrame;

        // ========================================================
        // CombatVitals의 Stats를 최종값으로 덮어쓰기
        // ========================================================

        combatVitals.ApplyStats(finalStats);

        // playerStats 참조도 현재 최종 Stats로 맞춘다.
        playerStats =
            combatVitals.Stats;

        // ========================================================
        // 로그
        // ========================================================

        Debug.Log(
            "[PlayerPassiveManager] ===== 최종 스탯 계산 =====\n" +

            $"MaxHP : {baseMaxHP} → {finalMaxHP} " +
            $"(증가 {finalMaxHP - baseMaxHP})\n" +

            $"MaxFP : {baseMaxFP} → {finalMaxFP} " +
            $"(증가 {finalMaxFP - baseMaxFP})\n" +

            $"MaxStamina : {baseMaxStamina} → {finalMaxStamina} " +
            $"(증가 {finalMaxStamina - baseMaxStamina})\n" +

            $"StaminaRecoveryIdle : {baseStaminaRecoveryIdle} → {finalStaminaRecoveryIdle} " +
            $"(증가 {finalStaminaRecoveryIdle - baseStaminaRecoveryIdle})\n" +

            $"StaminaRecoveryAction : {baseStaminaRecoveryAction} → {finalStaminaRecoveryAction} " +
            $"(증가 {finalStaminaRecoveryAction - baseStaminaRecoveryAction})\n" +

            $"AttackPower : {baseAttackPower} → {finalAttackPower} " +
            $"(증가 {finalAttackPower - baseAttackPower})\n" +

            $"Poise : {basePoise} → {finalPoise} " +
            $"(증가 {finalPoise - basePoise})\n" +

            $"DodgeIFrame : {baseDodgeIFrame} → {finalDodgeIFrame} " +
            $"(증가 {finalDodgeIFrame - baseDodgeIFrame})\n" +

            $"CurrentHP : {combatVitals.CurrentHP}\n" +

            $"CurrentFP : {combatVitals.CurrentFP}\n" +

            $"CurrentStamina : {combatVitals.CurrentStamina}"
        );
    }

    // ============================================================
    // Runtime Effect
    // ============================================================

    private void Update()
    {
        UpdateEffects(Time.deltaTime);
    }

    private void UpdateEffects(float deltaTime)
    {
        bool effectRemoved = false;

        for (int i = _effects.Count - 1; i >= 0; i--)
        {
            PassiveEffectInstance instance =
                _effects[i];

            instance.Update(deltaTime);

            if (instance.IsExpired)
            {
                _effects.RemoveAt(i);

                effectRemoved = true;
            }
        }

        if (effectRemoved)
        {
            RecalculateStats();
        }
    }

    // ============================================================
    // 외부 스탯 조회
    // ============================================================

    public float GetMaxHP()
    {
        return combatVitals != null
            ? combatVitals.MaxHP
            : 0f;
    }

    public float GetMaxFP()
    {
        return combatVitals != null
            ? combatVitals.Stats.MaxFP
            : 0f;
    }

    public float GetMaxStamina()
    {
        return combatVitals != null
            ? combatVitals.Stats.MaxStamina
            : 0f;
    }

    public float GetStaminaRecoveryIdle()
    {
        return combatVitals != null
            ? combatVitals.Stats.StaminaRecoveryIdle
            : 0f;
    }

    public float GetStaminaRecoveryAction()
    {
        return combatVitals != null
            ? combatVitals.Stats.StaminaRecoveryAction
            : 0f;
    }

    public float GetAttackPower()
    {
        return combatVitals != null
            ? combatVitals.Stats.AttackPower
            : 0f;
    }

    public float GetDefense()
    {
        return combatVitals != null
            ? combatVitals.Stats.Defense
            : 0f;
    }

    public float GetPoise()
    {
        return combatVitals != null
            ? combatVitals.Stats.Poise
            : 0f;
    }

    public float GetDodgeIFrame()
    {
        return combatVitals != null
            ? combatVitals.Stats.DodgeIFrame
            : 0f;
    }
}