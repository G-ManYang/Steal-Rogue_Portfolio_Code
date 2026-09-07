using UnityEngine;

/// <summary>
/// 작성자 : 김형진
/// 플레이어의 전투 이벤트에 이펙트를 연결한다. 인스펙터에서 프리팹만 어사인하면 되고 코드 수정은 필요 없다.
/// 적 쪽과 달리 가드 성공(GuardBlocked)·패리 성공(Parried)까지 다룬다.
/// </summary>
[RequireComponent(typeof(PlayerCombatVitals))]
public class PlayerCombatEffectBinder : CombatEffectBinder
{
    [Tooltip("구독할 전투 수치 컴포넌트. 비우면 같은 오브젝트에서 자동 탐색한다.")]
    [SerializeField] private PlayerCombatVitals _vitals;

    [Tooltip("공격 모션 이벤트를 구독할 Actor. 비우면 하위 계층에서 자동 탐색한다 (외형 프리팹 쪽에 있다).")]
    [SerializeField] private PlayerActor _actor;

    [Tooltip("적중 이벤트를 구독할 무기 히트박스. 비우면 하위 계층에서 자동 탐색한다.")]
    [SerializeField] private WeaponHitBox _weaponHitBox;

    [Tooltip("장착 무기 id를 조회할 대상. 비우면 같은 오브젝트에서 자동 탐색한다. " +
             "WeaponSkill 바인딩을 무기별로 다르게 걸었을 때(CombatEffectBinding.WeaponId) 어떤 무기가 장착돼 있는지 알아야 한다.")]
    [SerializeField] private Player _player;

    #region LifeCycle

    private void Awake()
    {
        if (_vitals == null) _vitals = GetComponent<PlayerCombatVitals>();
        // Actor는 Animator와 함께 외형(Visual) 쪽에 있으므로 자식에서 찾는다.
        if (_actor == null) _actor = GetComponentInChildren<PlayerActor>();

        // 플레이어는 무기가 하나뿐이라 PlayerController와 같은 방식으로 단일 참조만 잡는다.
        if (_weaponHitBox == null) _weaponHitBox = GetComponentInChildren<WeaponHitBox>(true);
        if (_player == null) _player = GetComponent<Player>();
    }


    private void OnEnable()
    {
        _vitals.OnDamaged += HandleDamaged;
        _vitals.OnStaggered += HandleStaggered;
        _vitals.OnCritical += HandleCritical;
        _vitals.OnDied += HandleDied;
        _vitals.OnGuardBlocked += HandleGuardBlocked;
        _vitals.OnParried += HandleParried;

        // 공격계는 Actor(모션 재생)와 히트박스(적중 판정)가 발행 주체라 별도로 구독한다.
        // 이펙트를 안 쓰는 테스트 프리팹은 이 컴포넌트들이 없을 수 있으므로 null을 허용한다.
        if (_actor != null)
        {
            _actor.OnAttackStarted += HandleAttackStarted;
            _actor.OnAttackHitBox += HandleAttackHitBox;
            _actor.OnWeaponSkillStarted += HandleWeaponSkillStarted;
            _actor.OnPlayerSkillStarted += HandlePlayerSkillStarted;
        }

        if (_weaponHitBox != null) _weaponHitBox.OnHitConfirmed += HandleHitConfirmed;
    }


    private void OnDisable()
    {
        _vitals.OnDamaged -= HandleDamaged;
        _vitals.OnStaggered -= HandleStaggered;
        _vitals.OnCritical -= HandleCritical;
        _vitals.OnDied -= HandleDied;
        _vitals.OnGuardBlocked -= HandleGuardBlocked;
        _vitals.OnParried -= HandleParried;

        if (_actor != null)
        {
            _actor.OnAttackStarted -= HandleAttackStarted;
            _actor.OnAttackHitBox -= HandleAttackHitBox;
            _actor.OnWeaponSkillStarted -= HandleWeaponSkillStarted;
            _actor.OnPlayerSkillStarted -= HandlePlayerSkillStarted;
        }

        if (_weaponHitBox != null) _weaponHitBox.OnHitConfirmed -= HandleHitConfirmed;
    }


    /// <summary>
    /// 외형이 런타임에 생긴 뒤 Actor와 히트박스를 다시 잡고 구독을 건다. Player.ApplyCharacter가 부른다.
    ///
    /// 로비에서 고른 캐릭터로 스폰되는 경우 Awake 시점에는 외형이 없어 두 참조가 모두 null이고,
    /// OnEnable도 이미 지나간 뒤라 여기서 직접 걸어주지 않으면 공격계 이펙트만 조용히 빠진다.
    /// </summary>
    public void RebindPlayerActor()
    {
        // 옛 참조가 남아 있으면 먼저 뗀다 - 같은 대상에 두 번 걸리는 것을 막는다.
        if (_actor != null)
        {
            _actor.OnAttackStarted -= HandleAttackStarted;
            _actor.OnAttackHitBox -= HandleAttackHitBox;
            _actor.OnWeaponSkillStarted -= HandleWeaponSkillStarted;
            _actor.OnPlayerSkillStarted -= HandlePlayerSkillStarted;
        }

        if (_weaponHitBox != null) _weaponHitBox.OnHitConfirmed -= HandleHitConfirmed;

        _actor = GetComponentInChildren<PlayerActor>();
        _weaponHitBox = GetComponentInChildren<WeaponHitBox>(true);

        // 꺼져 있는 동안 걸면 OnDisable이 이미 지나가 해제 짝이 맞지 않는다 - 켜져 있을 때만 건다.
        if (!isActiveAndEnabled) return;

        if (_actor != null)
        {
            _actor.OnAttackStarted += HandleAttackStarted;
            _actor.OnAttackHitBox += HandleAttackHitBox;
            _actor.OnWeaponSkillStarted += HandleWeaponSkillStarted;
            _actor.OnPlayerSkillStarted += HandlePlayerSkillStarted;
        }

        if (_weaponHitBox != null) _weaponHitBox.OnHitConfirmed += HandleHitConfirmed;
    }

    #endregion


    #region Event Handlers

    private void HandleDamaged(float amount, Transform attacker)
    {
        PlayBindings(CombatEffectTrigger.Damaged, attacker);
    }


    private void HandleStaggered()
    {
        PlayBindings(CombatEffectTrigger.Staggered, null);
    }


    private void HandleCritical(Transform attacker)
    {
        PlayBindings(CombatEffectTrigger.Critical, attacker);
    }


    private void HandleDied(float damage)
    {
        PlayBindings(CombatEffectTrigger.Died, null);
    }


    private void HandleGuardBlocked(Transform attacker)
    {
        PlayBindings(CombatEffectTrigger.GuardBlocked, attacker);
    }


    private void HandleParried(Transform attacker)
    {
        PlayBindings(CombatEffectTrigger.Parried, attacker);
    }


    /// <summary>공격 모션이 시작된 시점. 바라볼 상대가 정해지지 않는 시점이라 attacker는 넘기지 않는다.</summary>
    private void HandleAttackStarted(PlayerAttackKind attackKind)
    {
        PlayBindings(ToTrigger(attackKind), null, CombatEffectTiming.OnStart);
    }


    /// <summary>타격 판정이 열린 시점. 아직 맞았는지는 알 수 없고 "휘둘렀다"까지만 확정된 상태다.</summary>
    private void HandleAttackHitBox(PlayerAttackKind attackKind)
    {
        PlayBindings(ToTrigger(attackKind), null, CombatEffectTiming.OnHitBox);
    }


    /// <summary>
    /// 공격이 실제로 적중한 시점. 맞은 대상을 넘겨, FaceAttacker를 켠 바인딩이 대상 쪽을 향하게 한다.
    /// 어떤 공격이었는지는 히트박스가 모르므로 Actor가 기록해 둔 CurrentAttackKind로 되짚는다.
    /// </summary>
    private void HandleHitConfirmed(Transform target)
    {
        if (_actor == null) return;

        PlayBindings(ToTrigger(_actor.CurrentAttackKind), target, CombatEffectTiming.OnHit);
    }


    /// <summary>
    /// 무기 스킬 시전 시점. 약공/강공과 달리 콤보 체계 밖의 단발 동작이라 시점(Timing) 구분 없이 재생한다.
    /// 장착 무기 id를 함께 넘겨서, 같은 WeaponSkill 트리거라도 무기별로 다른 이펙트를 걸어둔 경우
    /// (CombatEffectBinding.WeaponId) 지금 장착한 무기의 것만 재생되게 한다.
    /// </summary>
    private void HandleWeaponSkillStarted()
    {
        int weaponId = _player != null && _player.EquippedWeapon != null ? _player.EquippedWeapon.id : 0;
        PlayBindings(CombatEffectTrigger.WeaponSkill, null, weaponId);
    }


    /// <summary>캐릭터 고유 스킬 시전 시점. HandleWeaponSkillStarted와 동일한 이유로 시점 구분 없이 재생한다.</summary>
    private void HandlePlayerSkillStarted()
    {
        PlayBindings(CombatEffectTrigger.PlayerSkill, null);
    }


    /// <summary>공격 종류를 이펙트 트리거로 변환한다.</summary>
    private static CombatEffectTrigger ToTrigger(PlayerAttackKind attackKind)
    {
        return attackKind == PlayerAttackKind.Heavy
            ? CombatEffectTrigger.HeavyAttack
            : CombatEffectTrigger.LightAttack;
    }

    #endregion
}
