using UnityEngine;

/// <summary>
/// 작성자 : 김형진
/// 적의 전투 이벤트에 이펙트를 연결한다. 인스펙터에서 프리팹만 어사인하면 되고 코드 수정은 필요 없다.
/// 가드/패리는 적에 없으므로 그 항목을 지정해도 발동하지 않는다.
/// </summary>
[RequireComponent(typeof(EnemyCombatVitals))]
public class EnemyCombatEffectBinder : CombatEffectBinder
{
    [Tooltip("구독할 전투 수치 컴포넌트. 비우면 같은 오브젝트에서 자동 탐색한다.")]
    [SerializeField] private EnemyCombatVitals _vitals;

    [Tooltip("공격 모션 이벤트를 구독할 Actor. 비우면 같은 오브젝트에서 자동 탐색한다.")]
    [SerializeField] private EnemyActor _actor;

    [Tooltip("적중 이벤트를 구독할 무기 히트박스들. 비우면 하위 계층에서 자동 탐색한다.")]
    [SerializeField] private WeaponHitBox[] _weaponHitBoxes;

    #region LifeCycle

    private void Awake()
    {
        if (_vitals == null) _vitals = GetComponent<EnemyCombatVitals>();
        if (_actor == null) _actor = GetComponent<EnemyActor>();

        // 무기가 여러 개인 적이 있어 EnemyController와 같은 방식으로 전부 모은다 (비활성 상태도 포함).
        if (_weaponHitBoxes == null || _weaponHitBoxes.Length == 0)
        {
            _weaponHitBoxes = GetComponentsInChildren<WeaponHitBox>(true);
        }
    }


    private void OnEnable()
    {
        _vitals.OnDamaged += HandleDamaged;
        _vitals.OnStaggered += HandleStaggered;
        _vitals.OnCritical += HandleCritical;
        _vitals.OnDied += HandleDied;

        // 공격계는 Actor(모션 재생)와 히트박스(적중 판정)가 발행 주체라 별도로 구독한다.
        // 이펙트를 안 쓰는 적은 이 컴포넌트들이 없을 수 있으므로 null을 허용한다.
        if (_actor != null)
        {
            _actor.OnAttackStarted += HandleAttackStarted;
            _actor.OnAttackHitBox += HandleAttackHitBox;
        }

        if (_weaponHitBoxes == null) return;

        for (int i = 0; i < _weaponHitBoxes.Length; i++)
        {
            if (_weaponHitBoxes[i] == null) continue;

            _weaponHitBoxes[i].OnHitConfirmed += HandleHitConfirmed;
        }
    }


    private void OnDisable()
    {
        _vitals.OnDamaged -= HandleDamaged;
        _vitals.OnStaggered -= HandleStaggered;
        _vitals.OnCritical -= HandleCritical;
        _vitals.OnDied -= HandleDied;

        if (_actor != null)
        {
            _actor.OnAttackStarted -= HandleAttackStarted;
            _actor.OnAttackHitBox -= HandleAttackHitBox;
        }

        if (_weaponHitBoxes == null) return;

        for (int i = 0; i < _weaponHitBoxes.Length; i++)
        {
            if (_weaponHitBoxes[i] == null) continue;

            _weaponHitBoxes[i].OnHitConfirmed -= HandleHitConfirmed;
        }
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


    /// <summary>공격 모션이 시작된 시점. 바라볼 상대가 정해지지 않는 시점이라 attacker는 넘기지 않는다.</summary>
    private void HandleAttackStarted(EnemyAttackKind attackKind)
    {
        PlayBindings(ToTrigger(attackKind), null, CombatEffectTiming.OnStart);
    }


    /// <summary>타격 판정이 열린 시점. 아직 맞았는지는 알 수 없고 "휘둘렀다"까지만 확정된 상태다.</summary>
    private void HandleAttackHitBox(EnemyAttackKind attackKind)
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


    /// <summary>공격 종류를 이펙트 트리거로 변환한다.</summary>
    private static CombatEffectTrigger ToTrigger(EnemyAttackKind attackKind)
    {
        return attackKind switch
        {
            EnemyAttackKind.Heavy => CombatEffectTrigger.HeavyAttack,
            EnemyAttackKind.Special1 => CombatEffectTrigger.SpecialAttack1,
            EnemyAttackKind.Special2 => CombatEffectTrigger.SpecialAttack2,
            // 수정자: 상후 [ToTrigger 매핑에 / Special3이 추가됐는데 기본값(LightAttack)으로 떨어져 약공 이펙트가 재생돼서 / Special3 매핑 추가]
            EnemyAttackKind.Special3 => CombatEffectTrigger.SpecialAttack3,
            _ => CombatEffectTrigger.LightAttack,
        };
    }

    #endregion
}
