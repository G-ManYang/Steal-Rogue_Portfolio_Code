using System;
using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using Mirror;

/// <summary>
/// 작성자 : 김형진
/// 무기에 부착하는 히트박스. 공격 모션 전체가 아니라 일부 구간(타격이 실제로 일어나는 구간)만
/// 켜져 있어야 하므로, 코드 타이머로 활성화 구간을 직접 제어한다 (Animation Event 대신, 빠른 진행을 위한 선택).
/// 같은 공격 1회당 대상에 중복 타격이 들어가지 않도록 활성 구간 동안 맞은 대상을 기록한다.
/// 한 클립에 스윙이 두 번 들어 있는 콤보 모션은 AllowRehitOnReenter를 켜서, 무기가 대상에서
/// 벗어났다 다시 닿을 때 한 번 더 판정하게 한다 (구간을 쪼개지 않고 2타를 살리는 방식).
/// 타격 대상은 LayerMask로 필터링한다 (인스펙터에서 여러 레이어를 동시에 선택 가능).
/// </summary>
[RequireComponent(typeof(Collider))]
public class WeaponHitBox : MonoBehaviour
{
    [SerializeField] private Collider _collider;
    [Tooltip("타격 대상으로 인정할 레이어들. 플레이어 무기는 Enemy/Breakable 등, 적 무기는 Player/Breakable 등을 선택.")]
    [SerializeField] private LayerMask _targetLayers;
    [Tooltip("이 무기를 휘두르는 주체(공격자). 비워두면 transform.root로 자동 설정된다. 어그로 시스템이 '누가 때렸는지' 판단하는 데 쓰인다.")]
    [SerializeField] private Transform _owner;

    [Header("Damage Source")]
    [SerializeField] private float _attack = 10f;
    [SerializeField] private float _poiseDamage = 20f;

    [Header("Multi-Hit")]
    [Tooltip("한 활성 구간 안에서 무기가 대상에게서 벗어났다가 다시 닿으면 재판정한다. " +
             "한 클립에 스윙이 두 번 들어 있는 콤보 모션에서 2타를 살리기 위한 옵션. " +
             "끄면 활성 구간당 대상별 1회만 적중한다(기존 동작).")]
    [SerializeField] private bool _allowRehitOnReenter;
    [Tooltip("재적중까지의 최소 간격(초). 콜라이더 경계에서 미세하게 들락거릴 때 연타로 들어가는 것을 막는다. " +
             "한 클립의 두 스윙 간격보다 작게 잡을 것 - 크면 2타가 통째로 씹힌다.")]
    [SerializeField] private float _rehitInterval = 0.2f;

    [Header("Hit Effect")]
    [Tooltip("타격이 실제로 들어갔을 때 접점에 재생할 출혈 이펙트. 비우면 재생하지 않는다.")]
    [SerializeField] private GameObject _hitEffectPrefab;
    [Tooltip("타격 이펙트에 더할 Y축 회전 보정(도). 프리팹의 정면이 분출 방향과 다를 때 맞춘다 " +
             "(KriptoFX 블러드는 270).")]
    [SerializeField] private float _hitEffectYawOffset;

    /// <summary>강공격으로 활성화됐을 때 _attack에 곱하는 배율.</summary>
    private const float HeavyAttackDamageMultiplier = 1.2f;

    /// <summary>타격 방향을 회전으로 쓸 수 있는 최소 길이(제곱). 이보다 짧으면 방향이 불안정해 회전을 포기한다.</summary>
    private const float MinHitDirectionSqrMagnitude = 0.0001f;

    /// <summary>외부(예: 플레이어의 처형 데미지 계산)가 이 무기의 기본 공격력을 조회할 때 쓴다.</summary>
    public float Attack => _attack;

    /// <summary>
    /// 이 무기의 타격이 대상에 실제로 적중한 순간 발행된다 (빗나가거나 가드로 막힌 경우는 제외).
    /// 인자는 타격당한 대상의 Transform이다.
    /// 공격자 쪽 연출(적중 이펙트 등)은 "휘둘렀는지"가 아니라 "맞았는지"를 알아야 하는데,
    /// 그 판정을 아는 건 히트박스뿐이라 여기서 통지한다.
    /// </summary>
    public event Action<Transform> OnHitConfirmed;

    private readonly HashSet<Collider> _hitTargetsThisActivation = new HashSet<Collider>();

    // 재적중이 허용된 대상의 "이 시각 전에는 다시 맞지 않는다" 기준. 대상이 무기에서 벗어나면
    // _hitTargetsThisActivation에서는 풀리지만, 경계에서 들락거리는 경우까지 통과시키면 연타가 되므로 함께 본다.
    private readonly Dictionary<Collider, float> _rehitBlockedUntil = new Dictionary<Collider, float>();

    // 부딪힌 상대의 컴포넌트 조회 결과를 활성 구간 동안 재사용한다. OnTriggerStay는 매 물리 스텝마다 오는데,
    // 대상이 매번 달라지므로 Awake에 캐싱할 수 없다. 못 찾은 결과(null)도 함께 담아야 한다 -
    // 안 그러면 레이어만 통과하는 환경 콜라이더가 매 스텝 계층 전체를 다시 뒤진다.
    private readonly Dictionary<Collider, IDamageable> _damageableByCollider = new Dictionary<Collider, IDamageable>();
    private readonly Dictionary<Collider, PlayerController> _playerByCollider = new Dictionary<Collider, PlayerController>();

    private Coroutine _activeRoutine;
    private bool _isHeavyAttackActivation; // 이번 활성화가 강공격에 의한 것인지 - TryHit에서 배율 적용 여부를 결정한다.
    private bool _isActivated;             // 판정이 열려 있는지. Awake가 이미 열린 판정을 되돌리지 않게 하는 기준이다.
    private PlayerController _ownerPlayer;  // 주인이 플레이어면 그 참조, 적이면 null. 아군 부활 분기를 탈지 가르는 기준.
    private bool _isOwnerPlayerResolved;    // 위 조회를 한 번만 하기 위한 플래그 - 적이면 항상 null이 나오므로 결과가 null이어도 다시 찾지 않는다.

    private void Awake()
    {
        if (_collider == null) _collider = GetComponent<Collider>();
        if (_owner == null) _owner = transform.root; // 무기가 캐릭터 계층 하위에 있다는 전제. 구조가 다르면 인스펙터에서 직접 지정.
        _collider.isTrigger = true;

        // Activate()는 Awake보다 먼저 도달할 수 있다(스폰 직후 Enemy.OnEnable 등). 그 경우까지 무조건 끄면
        // 방금 열린 판정이 여기서 닫혀, 그 공격은 판정 없이 모션만 재생된다.
        if (!_isActivated) _collider.enabled = false;
    }

    /// <summary>
    /// 지정한 지연 후 켜고, 지속시간 후 자동으로 끈다. 공격 시작 시점에 호출한다.
    /// isHeavyAttack이 true면 이번 활성화 동안의 타격에 강공격 배율(HeavyAttackDamageMultiplier)이 적용된다.
    /// </summary>
    public void ActivateAfterDelay(float delay, float duration, bool isHeavyAttack = false)
    {
        if (_activeRoutine != null) StopCoroutine(_activeRoutine);
        _activeRoutine = StartCoroutine(ActivateRoutine(delay, duration, isHeavyAttack));
    }

    private IEnumerator ActivateRoutine(float delay, float duration, bool isHeavyAttack)
    {
        if (delay > 0f) yield return new WaitForSeconds(delay);

        ClearActivationState();
        _isHeavyAttackActivation = isHeavyAttack;
        _isActivated = true;
        _collider.enabled = true;

        yield return new WaitForSeconds(duration);

        _isActivated = false;
        _collider.enabled = false;
    }


    /// <summary>이번 활성 구간에만 유효한 누적 상태(적중 기록·재적중 잠금·컴포넌트 조회 결과)를 모두 비운다.</summary>
    private void ClearActivationState()
    {
        _hitTargetsThisActivation.Clear();
        _rehitBlockedUntil.Clear();
        _damageableByCollider.Clear();
        _playerByCollider.Clear();
    }

    /// <summary>
    /// 히트박스를 즉시 켠다. 끄는 시점은 호출한 쪽이 Deactivate()로 직접 정한다.
    /// 활성 구간을 Animation Event로 제어할 때 쓰며, 타이머 방식인 ActivateAfterDelay와 택일한다.
    /// 끄는 책임이 호출부로 넘어가므로, 공격이 취소되는 모든 경로에서 Deactivate()를 불러야 한다.
    /// </summary>
    /// <param name="isHeavyAttack">강공격이면 true - 이번 활성화 동안의 타격에 강공격 배율이 적용된다.</param>
    public void Activate(bool isHeavyAttack = false)
    {
        if (_collider == null) _collider = GetComponent<Collider>(); // Awake 전에 호출될 수 있음.

        if (_activeRoutine != null)
        {
            StopCoroutine(_activeRoutine); // 타이머 방식이 돌고 있었다면 끊는다 (두 방식이 겹치지 않게).
            _activeRoutine = null;
        }

        ClearActivationState();
        _isHeavyAttackActivation = isHeavyAttack;
        _isActivated = true;
        _collider.enabled = true;
    }


    /// <summary>진행 중인 활성화를 즉시 중단한다 (공격이 CancelAttack 등으로 끊겼을 때 호출).</summary>
    public void Deactivate()
    {
        if (_collider == null) _collider = GetComponent<Collider>(); // Awake 전에 호출될 수 있음 (Enemy.OnEnable 타이밍)

        if (_activeRoutine != null)
        {
            StopCoroutine(_activeRoutine);
            _activeRoutine = null;
        }

        _isActivated = false;
        if (_collider != null) _collider.enabled = false;
    }

    private void OnTriggerEnter(Collider other)
    {
        TryHit(other);
    }

    // 히트박스가 켜진 순간 이미 범위 안에 들어와 있던 대상은 Enter가 발생하지 않으므로 Stay로도 검사한다.
    // 같은 활성화 구간 내 중복 타격은 _hitTargetsThisActivation으로 막히므로 한 번만 적용된다.
    private void OnTriggerStay(Collider other)
    {
        TryHit(other);
    }

    // 무기가 대상에서 벗어나면 다시 맞을 수 있게 풀어준다 (한 클립에 스윙이 두 번 있는 콤보 모션의 2타용).
    // 옵션이 꺼져 있으면 기존대로 활성 구간당 1회만 적중한다.
    private void OnTriggerExit(Collider other)
    {
        if (!_allowRehitOnReenter) return;

        _hitTargetsThisActivation.Remove(other);
    }

    private void TryHit(Collider other)
    {
        // 대상의 레이어가 _targetLayers 마스크에 포함되지 않으면 무시한다.
        if ((_targetLayers.value & (1 << other.gameObject.layer)) == 0) return;
        if (_hitTargetsThisActivation.Contains(other)) return; // 같은 활성화 구간 내 중복 타격 방지

        // 벗어났다 다시 닿아 위 검사를 통과했더라도, 직전 타격에서 최소 간격이 지나지 않았으면 무시한다.
        if (_rehitBlockedUntil.TryGetValue(other, out float blockedUntil) && Time.time < blockedUntil) return;

        // 플레이어가 플레이어를 때린 경우만 아군 판정으로 가른다. 쓰러진 아군이면 부활 게이지를 깎고, 그 외에는 무시한다.
        // 주인이 적일 때는 이 분기를 타지 않아야 한다 - 이 컴포넌트를 적도 그대로 쓰므로,
        // 구분하지 않으면 적이 플레이어를 때릴 때마다 여기서 걸러져 데미지가 통째로 사라진다.
        PlayerController ownerPlayer = ResolveOwnerPlayer();
        if (ownerPlayer != null)
        {
            PlayerController targetPlayer = ResolvePlayer(other);
            if (targetPlayer != null)
            {
                if (targetPlayer == ownerPlayer) return;  // 자기 자신을 때린 경우
                if (!targetPlayer.IsDowned) return;       // 멀쩡한 아군이거나 이미 사망 확정된 아군

                _hitTargetsThisActivation.Add(other);
                _rehitBlockedUntil[other] = Time.time + _rehitInterval;

                // 네트워크 세션 중에는 게이지 차감을 서버에 맡긴다 - 각자 로컬로 깎으면 서로의 게이지가 따로 논다.
                PlayerNetworkSync ownerSync = ownerPlayer.NetworkSync;
                PlayerNetworkSync targetSync = targetPlayer.NetworkSync;

                if (PlayerNetworkAuthority.IsNetworkSessionActive && ownerSync != null && targetSync != null)
                {
                    ownerSync.TryRelayReviveHit(targetSync.netIdentity, _attack);
                }
                else
                {
                    targetPlayer.ApplyReviveDamage(_attack); // 단독 씬 - 기존 경로 그대로
                }


                OnHitConfirmed?.Invoke(other.transform);
                return;
            }
        }

        IDamageable damageable = ResolveDamageable(other);
        if (damageable == null) return;
        if (damageable.IsDead) return; // 이미 죽은 대상은 히트박스 대상에서 제외 - 데미지는 CombatManager가 막아주지만, 포이즈·타격 이펙트·OnHitConfirmed는 그쪽을 안 거쳐 여기서 따로 막아야 한다.

        if (CombatManager.Instance == null)
        {
            Debug.LogWarning("CombatManager.Instance가 null입니다. 씬에 CombatManager를 배치했는지 확인하세요.", this);
            return;
        }

        _hitTargetsThisActivation.Add(other);
        _rehitBlockedUntil[other] = Time.time + _rehitInterval;

        // 가드로 막혔으면 HP/포이즈 데미지를 모두 적용하지 않고 끝낸다 (넉백 등 리액션은 구현체가 자체 처리).
        if (damageable is IGuardable guardable && guardable.TryGuard(_owner, _poiseDamage))
        {
            return;
        }

        // 강공격 활성화 중이면 배율을 적용한 공격력을 쓴다.
        float attack = _isHeavyAttackActivation ? _attack * HeavyAttackDamageMultiplier : _attack;

        if(ownerPlayer != null && !NetworkServer.active && NetworkClient.active)
        {
            NetworkIdentity targetIdentity= other.GetComponentInParent<NetworkIdentity>();
            if(targetIdentity != null)
            {
                // 방어력도 함께 넘긴다 - 서버가 자체 값으로 다시 정하면 호스트가 때릴 때와 결과가 갈린다.
                ownerPlayer.NetworkSync?.TryRelayHit(targetIdentity, attack, GetTargetDefense(damageable), _poiseDamage);
            }
        }

        // HP 데미지는 모든 IDamageable에 적용. attacker(_owner)를 함께 넘겨 어그로 시스템이 가해자를 식별하게 한다.
        CombatManager.Instance.ApplyDamageToTarget(damageable, attack, GetTargetDefense(damageable), _owner);

        // 데미지가 실제로 들어간 뒤에 통지한다 - 가드로 막힌 경로는 위에서 이미 return했으므로 여기 도달하지 않는다.
        OnHitConfirmed?.Invoke(other.transform);

        // 포이즈 데미지는 포이즈 개념이 있는 대상(IPoiseBreakable)에만 적용한다.
        // 상자/항아리처럼 포이즈가 없는 대상은 이 단계를 건너뛴다.
        if (damageable is IPoiseBreakable poiseTarget)
        {
            CombatManager.Instance.ApplyPoiseDamage(poiseTarget, _poiseDamage);

            // 출혈은 살아있는 대상에만 어울리므로 포이즈 판정과 같은 조건으로 묶는다 (상자/항아리 제외).
            PlayHitEffect(other);
        }
    }


    /// <summary>
    /// 콜라이더가 속한 대상의 IDamageable을 돌려준다. 조회 결과는 이번 활성 구간 동안 재사용한다.
    /// 구현체가 없는 대상도 캐시에 담는다 - 담지 않으면 매 물리 스텝마다 계층 전체를 다시 뒤진다.
    /// </summary>
    /// <param name="other">판정에 걸린 상대 콜라이더.</param>
    /// <returns>찾은 IDamageable. 없으면 null.</returns>
    private IDamageable ResolveDamageable(Collider other)
    {
        if (_damageableByCollider.TryGetValue(other, out IDamageable cached)) return cached;

        IDamageable found = other.GetComponentInParent<IDamageable>();
        _damageableByCollider[other] = found;

        return found;
    }


    /// <summary>
    /// 이 무기의 주인이 플레이어면 그 PlayerController를, 적이면 null을 돌려준다.
    /// 아군 부활 분기와 게스트 데미지 중계는 플레이어가 휘두른 무기에만 적용해야 하므로 이 값으로 가른다
    /// (이 컴포넌트는 적도 그대로 쓴다).
    ///
    /// Awake에서 캐싱하지 않는 이유: 플레이어 외형(무기 포함)은 런타임에 생성돼 나중에 플레이어 아래로
    /// 들어오므로, Awake 시점에는 계층이 아직 완성되지 않아 못 찾는다.
    /// 계층을 위로 훑는 이유: PlayerController는 외형(Black/White)이 아니라 그 부모(Player_Net 쪽)에 있다 -
    /// 아래로 훑으면(GetComponentInChildren) 외형 안에는 없으므로 영영 null이 된다.
    ///
    /// 결과가 null이어도 다시 찾지 않는다 - 적 무기는 항상 null이라, 안 그러면 매 물리 스텝마다 계층을 다시 뒤진다.
    /// </summary>
    /// <returns>주인의 PlayerController. 주인이 플레이어가 아니면 null.</returns>
    private PlayerController ResolveOwnerPlayer()
    {
        if (_isOwnerPlayerResolved) return _ownerPlayer;

        _isOwnerPlayerResolved = true;
        _ownerPlayer = GetComponentInParent<PlayerController>();

        return _ownerPlayer;
    }


    /// <summary>
    /// 콜라이더가 속한 대상의 PlayerController를 돌려준다. 캐시 규칙은 ResolveDamageable과 같다.
    /// </summary>
    /// <param name="other">판정에 걸린 상대 콜라이더.</param>
    /// <returns>찾은 PlayerController. 없으면 null.</returns>
    private PlayerController ResolvePlayer(Collider other)
    {
        if (_playerByCollider.TryGetValue(other, out PlayerController cached)) return cached;

        PlayerController found = other.GetComponentInParent<PlayerController>();
        _playerByCollider[other] = found;

        return found;
    }


    /// <summary>
    /// 접점에 타격 이펙트를 재생한다. 접점은 히트박스 중심에서 대상 콜라이더로 가장 가까운 점으로 잡는다.
    /// 데미지 이벤트(OnDamaged)는 좌표를 넘기지 않으므로, 접점을 아는 이쪽에서 재생해야 위치가 정확하다.
    /// </summary>
    private void PlayHitEffect(Collider target)
    {
        if (_hitEffectPrefab == null) return;

        // 테스트 씬처럼 스포너가 없는 경우도 있으므로 조용히 건너뛴다 (전투 자체는 계속되어야 한다).
        if (EffectSpawner.Instance == null) return;

        Vector3 hitBoxCenter = _collider.bounds.center;
        Vector3 hitPoint = target.ClosestPoint(hitBoxCenter);

        // 무기에서 대상 쪽을 향하는 방향을 이펙트의 정면으로 삼되, 수평 성분만 쓴다.
        // 혈흔 이펙트는 중력이 아래로 흐르도록 애니메이션이 베이크돼 있어, 기울이면 피가 옆으로 흐른다.
        Vector3 hitDirection = hitPoint - hitBoxCenter;
        hitDirection.y = 0f;

        Quaternion hitRotation = hitDirection.sqrMagnitude > MinHitDirectionSqrMagnitude
            ? Quaternion.LookRotation(hitDirection) * Quaternion.Euler(0f, _hitEffectYawOffset, 0f)
            : Quaternion.Euler(0f, _hitEffectYawOffset, 0f);

        EffectSpawner.Instance.Play(_hitEffectPrefab, hitPoint, hitRotation);
    }

    /// <summary>대상의 Defense 값을 가져온다. CharacterState에 Defense 노출이 필요하면 추후 확장.</summary>
    private float GetTargetDefense(IDamageable damageable)
    {
        // TODO: CharacterState에 Defense를 노출하는 프로퍼티를 추가해 실제 값을 가져온다.
        return 0f;
    }

    /// <summary>스폰 시 데이터에서 공격력/포이즈 데미지를 주입받는다 (시트 값이 인스펙터 값을 덮는다).</summary>
    public void SetDamageSource(float attack, float poiseDamage)
    {
        _attack = attack;
        _poiseDamage = poiseDamage;
    }
}