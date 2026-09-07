using Mirror;
using System;
using UnityEngine;

/// <summary>
/// 작성자 : 김형진
/// 플레이어 한 명의 상태를 다른 클라이언트에 실어 나르는 네트워크 어댑터.
/// NetworkIdentity와 같은 오브젝트(Player_Net 루트)에 붙인다 - Mirror는 같은 오브젝트의
/// NetworkBehaviour만 인식하므로, 자식(Player)에 있는 로직 컴포넌트는 참조로 붙잡아 대신 읽고 쓴다.
///
/// 기존 클래스는 MonoBehaviour로 그대로 둔다. 이 클래스만 SyncVar와 Command/Rpc를 소유하고,
/// PlayerController · PlayerActor · PlayerCombatVitals는 네트워크를 모른 채로 남는다.
///
/// 나르는 것은 넷이다.
///   1. Locomotion 4파라미터  소유자 -> 나머지  (연속값이라 일정 간격으로 보낸다)
///   2. 단발 동작             소유자 -> 나머지  (Command -> ClientRpc, 소유자 제외)
///   3. HP / 포이즈           호스트 -> 전체    (SyncVar + 훅)
///   4. 피격 사실             호스트 -> 전체    (ClientRpc, 호스트 제외)
/// 4번이 3번과 별개인 이유: HP는 SyncVar가 값만 내려주고 SetHP는 OnDamaged를 발행하지 않는다.
/// 피격은 서버에서 일어나는 사건이라 2번(소유자 발행) 경로도 탈 수 없다 - ServerRelayDamaged 주석 참고.
///
/// 위치·회전은 여기서 다루지 않는다 - NetworkTransformReliable이 이미 담당한다.
/// </summary>
public class PlayerNetworkSync : NetworkBehaviour
{
    #region Fields

    [Header("References (비우면 자동 탐색)")]

    [Tooltip("외형을 런타임에 생성하는 주체. PlayerActor는 이 쪽을 통해서만 찾을 수 있다.")]
    [SerializeField] private Player _player;

    [Tooltip("이동/전투 로직. 원격에서는 FixedUpdate가 스스로 멈추므로 여기서 끄지 않는다.")]
    [SerializeField] private PlayerController _playerController;

    [Tooltip("HP·포이즈의 원본. 호스트 값을 SyncVar로 실어 나른다.")]
    [SerializeField] private PlayerCombatVitals _combatVitals;

    [Header("Locomotion")]

    [Tooltip("Locomotion 파라미터를 보내는 간격(초). 0이면 매 프레임 보낸다. 위치 동기화(NetworkTransform)보다 촘촘할 이유가 없다.")]
    [SerializeField] private float _locomotionSendInterval = 0.05f;

    [Tooltip("이 값보다 작게 변한 파라미터는 보내지 않는다. 정지 상태에서 미세 진동으로 계속 보내는 것을 막는다.")]
    [SerializeField] private float _locomotionSendThreshold = 0.01f;

    /// <summary>애니메이터로 다시 넣을 때 쓰는 원격 전용 Locomotion 값. 수신할 때마다 덮어쓴다.</summary>
    private float _remoteSpeed;
    private bool _remoteIsGrounded = true;
    private float _remoteVerticalVelocity;
    private float _remoteMoveX;
    private float _remoteMoveY;

    private float _lastSentTime;
    private float _sentSpeed;
    private float _sentVerticalVelocity;
    private float _sentMoveX;
    private float _sentMoveY;
    private bool _sentIsGrounded = true;

    private PlayerActor _playerActor;
    private bool _isActorSubscribed;

    #endregion


    #region Sync State

    /// <summary>
    /// 호스트가 정한 현재 HP. 데미지 적용이 호스트 권한(CombatManager 게이트)이므로 결과만 내려보낸다.
    /// 훅에서 PlayerCombatVitals.SetHP를 부르므로 기존 OnHPChanged 구독자(HUD 등)는 한 줄도 고칠 필요가 없다.
    /// </summary>
    [SyncVar(hook = nameof(OnSyncedHPChanged))]
    private float _syncedHP;

    /// <summary>호스트가 정한 현재 포이즈. 스태거 판정이 호스트에서 나므로 값도 그쪽이 원본이다.</summary>
    [SyncVar(hook = nameof(OnSyncedPoiseChanged))]
    private float _syncedPoise;


    [SyncVar(hook = nameof(OnSyncedReviveGaugeChanged))]
    private float _syncedReviveGauge;

    #endregion


    #region LifeCycle

    private void Awake()
    {
        CacheComponents();
    }


    /// <summary>
    /// OnDisable에서 끊은 구독을 다시 건다. 짝이 없으면 이 컴포넌트를 껐다 켠 순간 단발 동작 릴레이가
    /// 영구히 멎는다 - _isActorSubscribed는 false로 돌아가 있는데 다시 걸어줄 사람이 아무도 없기 때문이다.
    /// 외형이 아직 없으면 SubscribeActor가 조용히 빠지고, 그 경우는 RebindPlayerActor가 나중에 이어받는다.
    /// </summary>
    private void OnEnable()
    {
        SubscribeActor();
    }


    private void OnDisable()
    {
        UnsubscribeActor();
    }


    private void Update()
    {
        // 원격 인스턴스는 PlayerController의 FixedUpdate가 멈춰 있어 아무도 Animator를 갱신하지 않는다.
        // 수신한 값을 여기서 매 프레임 다시 넣어줘야 이동 블렌드가 이어진다.
        if (!isLocalPlayer)
        {
            ApplyRemoteLocomotion();
            return;
        }

        TrySendLocomotion();
    }

    #endregion


    #region Network

    /// <summary>
    /// 외형(Visual)은 Player가 런타임에 생성하므로 PlayerActor를 인스펙터로 어사인할 수 없다.
    ///
    /// 여기서 잡히지 않을 수 있다: 로비에서 고른 캐릭터로 스폰되는 경우 Player는 외형 생성을 미뤄두고
    /// PlayerCharacterSync가 SyncVar를 받은 뒤에야 만든다. 그 컴포넌트는 이 클래스와 같은 루트에 있어
    /// 어느 쪽 OnStartClient가 먼저 도는지 배치 순서에 달려 있으므로, 늦게 도는 경우를 대비해
    /// Player가 외형을 만든 뒤 RebindPlayerActor로 다시 알려준다. 여기서는 있으면 잡고 없으면 넘어간다.
    /// </summary>
    public override void OnStartClient()
    {
        base.OnStartClient();

        CacheComponents();
        SubscribeActor();
    }


    public override void OnStartServer()
    {
        base.OnStartServer();

        CacheComponents();

        // 스폰 직후의 값을 한 번 내려보낸다. 이걸 빼면 아무도 맞지 않는 동안 클라이언트의 HP가
        // 0으로 남아 원격 캐릭터가 죽은 것처럼 보인다.
        if (_combatVitals == null) return;

        _syncedHP = _combatVitals.CurrentHP;
        _syncedPoise = _combatVitals.CurrentPoise;

        _combatVitals.OnDamaged += ServerRelayDamaged;
    }


    public override void OnStopClient()
    {
        base.OnStopClient();

        UnsubscribeActor();
    }


    public override void OnStopServer()
    {
        base.OnStopServer();

        if (_combatVitals != null) _combatVitals.OnDamaged -= ServerRelayDamaged;
    }

    #endregion


    #region Locomotion

    /// <summary>
    /// 소유자가 자기 Locomotion 값을 원격에 보낸다.
    /// 간격과 변화량을 함께 보는 이유는, 서 있기만 해도 미세한 부동소수 변화로 매 프레임 패킷이 나가기 때문이다.
    /// </summary>
    private void TrySendLocomotion()
    {
        if (_playerActor == null) return;
        if (Time.time - _lastSentTime < _locomotionSendInterval) return;

        _playerActor.GetLocomotion(out float speed, out bool isGrounded, out float verticalVelocity,
                                   out float moveX, out float moveY);

        if (!HasMeaningfulChange(speed, isGrounded, verticalVelocity, moveX, moveY)) return;

        _lastSentTime = Time.time;
        _sentSpeed = speed;
        _sentIsGrounded = isGrounded;
        _sentVerticalVelocity = verticalVelocity;
        _sentMoveX = moveX;
        _sentMoveY = moveY;

        CmdSendLocomotion(speed, isGrounded, verticalVelocity, moveX, moveY);
    }


    /// <summary>마지막으로 보낸 값과 견줘 보낼 만한 변화가 있었는지.</summary>
    private bool HasMeaningfulChange(float speed, bool isGrounded, float verticalVelocity, float moveX, float moveY)
    {
        if (isGrounded != _sentIsGrounded) return true; // 접지 전환은 크기와 무관하게 즉시 반영해야 한다.

        return Mathf.Abs(speed - _sentSpeed) > _locomotionSendThreshold
            || Mathf.Abs(verticalVelocity - _sentVerticalVelocity) > _locomotionSendThreshold
            || Mathf.Abs(moveX - _sentMoveX) > _locomotionSendThreshold
            || Mathf.Abs(moveY - _sentMoveY) > _locomotionSendThreshold;
    }


    /// <summary>소유자 -> 서버. 서버는 검증 없이 그대로 중계한다 (2인 코옵이라 치팅 대상이 아니다).</summary>
    [Command]
    private void CmdSendLocomotion(float speed, bool isGrounded, float verticalVelocity, float moveX, float moveY)
    {
        RpcApplyLocomotion(speed, isGrounded, verticalVelocity, moveX, moveY);
    }


    /// <summary>
    /// 서버 -> 소유자를 제외한 클라이언트.
    /// includeOwner를 끄지 않으면 보낸 사람에게도 되돌아와, 이미 반영한 값을 한 번 더 덮어쓴다.
    /// </summary>
    [ClientRpc(includeOwner = false)]
    private void RpcApplyLocomotion(float speed, bool isGrounded, float verticalVelocity, float moveX, float moveY)
    {
        _remoteSpeed = speed;
        _remoteIsGrounded = isGrounded;
        _remoteVerticalVelocity = verticalVelocity;
        _remoteMoveX = moveX;
        _remoteMoveY = moveY;
    }


    /// <summary>수신한 Locomotion 값을 Animator에 반영한다. 원격 인스턴스에서만 돈다.</summary>
    private void ApplyRemoteLocomotion()
    {
        if (_playerActor == null) return;

        _playerActor.UpdateLocomotion(_remoteSpeed, _remoteIsGrounded, _remoteVerticalVelocity,
                                      _remoteMoveX, _remoteMoveY);
    }

    #endregion


    #region Action

    /// <summary>
    /// 소유자가 재생한 단발 동작을 원격에도 재현시킨다.
    /// 원격에서 재현할 때 PlayerActor가 같은 이벤트를 다시 발행하지만, 여기서 소유자만 통과시키므로
    /// 되돌려 보내는 일은 생기지 않는다.
    /// </summary>
    /// <param name="action">재생한 동작의 종류.</param>
    /// <param name="value">동작에 딸린 값. 값이 없는 동작은 0.</param>
    private void HandleActionPlayed(PlayerNetworkAction action, float value)
    {
        if (!isLocalPlayer) return;

        CmdPlayAction((int)action, value);
    }


    [Command]
    private void CmdPlayAction(int action, float value)
    {
        RpcPlayAction(action, value);
    }


    [ClientRpc(includeOwner = false)]
    private void RpcPlayAction(int action, float value)
    {
        PlayAction((PlayerNetworkAction)action, value);
    }


    /// <summary>수신한 동작을 이 인스턴스의 PlayerActor에 그대로 재생시킨다.</summary>
    /// <param name="action">재생할 동작의 종류.</param>
    /// <param name="value">동작에 딸린 값.</param>
    private void PlayAction(PlayerNetworkAction action, float value)
    {
        if (_playerActor == null) return;

        switch (action)
        {
            case PlayerNetworkAction.LightAttack: _playerActor.PlayLightAttack(); break;
            case PlayerNetworkAction.HeavyAttack: _playerActor.PlayHeavyAttack(); break;
            case PlayerNetworkAction.Dodge: _playerActor.PlayDodge(); break;
            case PlayerNetworkAction.Jump: _playerActor.PlayJump(); break;
            case PlayerNetworkAction.Parry: _playerActor.PlayParry(); break;
            case PlayerNetworkAction.GuardHit: _playerActor.PlayGuardHit(); break;
            case PlayerNetworkAction.Hit: _playerActor.PlayHit(value); break;
            case PlayerNetworkAction.FrontCritical: _playerActor.PlayFrontCritical(); break;
            case PlayerNetworkAction.Dead: _playerActor.PlayDead(value); break;
            case PlayerNetworkAction.Revive: _playerActor.PlayRevive(); break;
            case PlayerNetworkAction.CancelAttack: _playerActor.CancelAttack(); break;
            case PlayerNetworkAction.CancelHitReaction: _playerActor.CancelHitReaction(); break;
            case PlayerNetworkAction.LandType: _playerActor.SetLandType(Mathf.RoundToInt(value)); break;
            case PlayerNetworkAction.Guarding: _playerActor.SetGuarding(value > 0.5f); break;
            case PlayerNetworkAction.Staggered: _playerActor.SetStaggered(value > 0.5f); break;
            case PlayerNetworkAction.LockOn: _playerActor.SetLockOn(value > 0.5f); break;
            case PlayerNetworkAction.ItemDrink: _playerActor.PlayDrinkItem(); break;
            case PlayerNetworkAction.ItemUse: _playerActor.PlayUseItem(); break;
            case PlayerNetworkAction.ItemThrow: _playerActor.PlayThrowItem(); break;
            case PlayerNetworkAction.FrontExecutionAttack: _playerActor.PlayFrontExecutionAttack(); break;
            case PlayerNetworkAction.BackExecutionAttack: _playerActor.PlayBackExecutionAttack(); break;
            case PlayerNetworkAction.WeaponSkill: _playerActor.PlayWeaponSkill(); break;
            case PlayerNetworkAction.PlayerSkill: _playerActor.PlayPlayerSkill(); break;
        }
    }

    #endregion

    #region Combat Relay

    /// <summary>
    /// 게스트가 판정한 타격을 서버에 중계한다. 실제 적용은 서버(CombatManager 게이트)가 한다.
    ///
    /// 방어력을 인자로 함께 보내는 이유: 서버가 이 값을 0으로 고정하면, 같은 무기로 같은 적을 때려도
    /// 호스트가 때릴 때(WeaponHitBox가 GetTargetDefense를 넘김)와 게스트가 때릴 때의 데미지가 갈린다.
    /// 지금은 GetTargetDefense가 늘 0을 돌려주므로 증상이 없지만, 그것이 실제 값을 반환하게 되는 순간
    /// 이쪽만 조용히 어긋난다. 판정한 쪽이 쓴 값을 그대로 실어 보내 두 경로를 하나로 맞춰둔다.
    /// (2인 코옵이라 클라이언트 값을 검증 없이 믿는 것은 이 파일의 다른 중계와 같은 전제다.)
    /// </summary>
    /// <param name="targetIdentity">맞은 대상.</param>
    /// <param name="finalAttack">적용할 공격력.</param>
    /// <param name="targetDefense">판정 시점에 쓴 대상의 방어력.</param>
    /// <param name="poiseDamage">적용할 포이즈 데미지.</param>
    public void TryRelayHit(NetworkIdentity targetIdentity, float finalAttack, float targetDefense, float poiseDamage)
    {
        if (!isLocalPlayer) return;
        if (isServer) return;

        CmdRelayHit(targetIdentity, finalAttack, targetDefense, poiseDamage);
    }

    /// <summary>
    /// 처형 시작을 서버에 중계한다 - 리액션 애니메이션을 서버(호스트)의 권위 있는 사본에서 즉시 재생시켜야
    /// 나중에 FinishExecution이 데미지를 넣을 때 사망 애니메이션 분기 플래그(_isBackExecutionDeath 등)가
    /// 올바르게 세팅돼 있다. TryRelayExecution(데미지)과 달리 지연 없이 곧바로 호출한다.
    /// </summary>
    public void TryRelayExecutionBegin(NetworkIdentity targetIdentity, bool isBackAttack)
    {
        if (!isLocalPlayer) return;
        if (isServer) return;

        CmdRelayExecutionBegin(targetIdentity, isBackAttack);
    }

    public void TryRelayExecution(NetworkIdentity targetIdentity, bool isBackAttack, float damage)
    {
        if (!isLocalPlayer) return;
        if (isServer) return;

        CmdRelayExecution(targetIdentity, isBackAttack, damage);
    }


    [Command]
    private void CmdRelayExecutionBegin(NetworkIdentity targetIdentity, bool isBackAttack)
    {
        if (targetIdentity == null) return;

        EnemyController enemyController = targetIdentity.GetComponent<EnemyController>();
        enemyController?.TryBeginExecution(isBackAttack, transform);
    }

    [Command]
    private void CmdRelayHit(NetworkIdentity targetIdentity, float finalAttack, float targetDefense, float poiseDamage)
    {
        if (targetIdentity == null || CombatManager.Instance == null) return;

        IDamageable damageable = targetIdentity.GetComponent<IDamageable>();
        if (damageable == null) return;

        CombatManager.Instance.ApplyDamageToTarget(damageable, finalAttack, targetDefense, transform);

        if (damageable is IPoiseBreakable poiseTarget)
            CombatManager.Instance.ApplyPoiseDamage(poiseTarget, poiseDamage);
    }


    [Command]
    private void CmdRelayExecution(NetworkIdentity targetIdentity, bool isBackAttack, float damage)
    {
        if (targetIdentity == null) return;

        EnemyController enemyController = targetIdentity.GetComponent<EnemyController>();
        enemyController?.FinishExecution(isBackAttack, damage, transform);
    }

    public void TryRelayReviveHit(NetworkIdentity downedIdentity, float amount) 
    {
        if(!isLocalPlayer) return;

        if (isServer) ServerApplyReviveDamage(downedIdentity, amount);
        else CmdRelayReviveHit(downedIdentity, amount);
    }

    [Command]
    private void CmdRelayReviveHit(NetworkIdentity downedIdentity, float amount)
    {
        ServerApplyReviveDamage(downedIdentity, amount);
    }


    [Server]
    private void ServerApplyReviveDamage(NetworkIdentity downedIdentity, float amount)
    {
        if (downedIdentity == null) return;

        PlayerNetworkSync downedSync = downedIdentity.GetComponent<PlayerNetworkSync>();
        if (downedSync == null) return;

        downedSync.ServerReceiveReviveDamage(amount);
    }


    /// <summary>
    /// 이 오브젝트(쓰러진 쪽)가 서버에서 게이지 데미지를 받는다.
    /// 서버 사본의 부활은 ApplyReviveDamage 안에서 이미 끝나고, 나머지 클라이언트에는 Rpc로 따로 알린다.
    /// </summary>
    /// <param name="amount">깎을 게이지 양.</param>
    [Server]
    private void ServerReceiveReviveDamage(float amount)
    {
        if(_playerController == null) return;

        bool revived = _playerController.ApplyReviveDamage(amount);
        if(!revived)   return;

        RpcConfirmRevive();
    }


    /// <summary>
    /// 서버 -> 전체 클라이언트. 각 사본을 같은 절차로 되살린다.
    ///
    /// TargetRpc(소유자 한 명)가 아니라 ClientRpc여야 하는 이유:
    /// IsDowned와 Co_DownedThenDead는 각 클라이언트가 자기 사본에서 독립적으로 돌리는 상태라,
    /// 구경하는 쪽 사본도 직접 풀어주지 않으면 쓰러진 자세 그대로 남는다. 게다가 그 사본은
    /// CombatVitals.IsDead가 true인 채라 SetHP 가드에 막혀 HP SyncVar까지 영영 무시된다
    /// (아군 HUD가 0에 멈추고, 캐릭터가 사망 포즈로 미끄러져 다니는 증상).
    ///
    /// ReviveByAlly 맨 앞에 IsDowned 가드가 있어 중복 호출돼도 안전하다.
    /// </summary>
    [ClientRpc]
    private void RpcConfirmRevive()
    {
        if (isServer) return; // 서버 사본은 ApplyReviveDamage 안에서 이미 되살아났다.
        if (_playerController == null) return;

        _playerController.ReviveByAlly();
    }
    
    #endregion

    #region Vitals

    /// <summary>
    /// 호스트에서만 호출한다. PlayerCombatVitals의 현재 값을 SyncVar에 옮겨 클라이언트로 내려보낸다.
    /// 데미지 적용 자체는 CombatManager가 호스트에서만 수행하므로, 여기서는 결과만 따라간다.
    /// </summary>
    [ServerCallback]
    private void LateUpdate()
    {
        if (_combatVitals == null) return;

        _syncedHP = _combatVitals.CurrentHP;
        _syncedPoise = _combatVitals.CurrentPoise;
        if (_playerController != null) _syncedReviveGauge = _playerController.ReviveGauge;
    }


    /// <summary>
    /// 호스트가 내려준 HP를 이 클라이언트의 전투 상태에 반영한다.
    /// SetHP가 OnHPChanged와 사망 판정을 함께 처리하므로, HUD와 사망 연출이 저절로 따라온다.
    /// </summary>
    /// <param name="oldValue">이전 값 (Mirror가 넘겨준다 - 쓰지 않는다).</param>
    /// <param name="newValue">호스트가 정한 현재 HP.</param>
    private void OnSyncedHPChanged(float oldValue, float newValue)
    {
        if (isServer) return; // 호스트는 자기가 원본이라 되받을 필요가 없다.
        if (_combatVitals == null) return;

        _combatVitals.SetHP(newValue);
    }


    /// <summary>호스트가 내려준 포이즈를 반영한다. 스태거 연출은 구독자가 알아서 따라온다.</summary>
    /// <param name="oldValue">이전 값 (쓰지 않는다).</param>
    /// <param name="newValue">호스트가 정한 현재 포이즈.</param>
    private void OnSyncedPoiseChanged(float oldValue, float newValue)
    {
        if (isServer) return;

        // 포이즈는 전용 setter가 없어 지금은 값만 보관한다.
        // 스태거 자체는 Staggered 액션으로 따로 전달되므로 연출은 어긋나지 않는다.
    }


    /// <summary>
    /// 호스트가 내려준 부활 게이지를 반영한다. PlayerController.ReviveGauge는 전용 setter가 없어 값만 보관한다.
    /// </summary>
    /// <param name="oldValue"></param>
    /// <param name="newValue"></param>
    private void OnSyncedReviveGaugeChanged(float oldValue, float newValue)
    {
        if (isServer) return;
        if (_playerController == null) return;
        _playerController.ApplyNetworkReviveGauge(newValue);
    }


    /// <summary>
    /// 서버에서 실제 피격이 일어난 것을 전 클라이언트에 알린다. EnemyNetworkSync.ServerRelayDamaged와 같은 구조.
    ///
    /// 왜 단발 동작(Action) 릴레이로는 안 되는가:
    /// 그쪽은 "소유자 -> 나머지"(Command -> ClientRpc) 방향이라 소유자가 발행 주체여야 한다.
    /// 그런데 피격은 서버에서 일어나는 사건이라, 호스트에서 게스트 캐릭터가 맞으면 그 인스턴스는
    /// isLocalPlayer가 아니어서 HandleActionPlayed 게이트에 걸려 릴레이가 나가지 않는다.
    /// 게스트 본인 쪽도 HP를 SetHP로만 받는데 SetHP는 설계상 OnDamaged를 발행하지 않으므로,
    /// 결국 어느 경로로도 게스트에게 피격 사실이 전달되지 않았다.
    /// </summary>
    /// <param name="amount">이번에 받은 피해량.</param>
    /// <param name="attacker">가해자. 네트워크로 실어 보낼 수 없어 여기서는 쓰지 않는다.</param>
    [Server]
    private void ServerRelayDamaged(float amount, Transform attacker)
    {
        RpcNotifyDamaged(amount);
    }


    /// <summary>
    /// 서버가 알려준 피격을 이 클라이언트에서 재현한다. HP는 이미 SyncVar가 내려주므로 수치는 건드리지 않고,
    /// OnDamaged만 다시 발행해 구독자들(히트 모션·카메라 흔들림·출혈 이펙트)이 따라오게 한다.
    /// attacker는 Transform이라 실어 보낼 수 없어 null로 넘긴다 - 적 쪽 릴레이도 같은 방식이다.
    /// </summary>
    /// <param name="amount">서버에서 실제로 적용된 피해량.</param>
    [ClientRpc]
    private void RpcNotifyDamaged(float amount)
    {
        if (isServer) return; // 호스트는 이미 진짜 OnDamaged를 받았다 - 두 번 재생되는 것을 막는다.
        if (_combatVitals == null) return;

        _combatVitals.NotifyDamageCosmetic(amount, null);
    }

    #endregion


    #region Cache

    /// <summary>
    /// 인스펙터가 비어 있는 참조를 자식 계층에서 채운다.
    /// PlayerActor만 예외다 - 외형이 런타임에 생성되므로 Awake 시점에는 없을 수 있어, 매번 다시 시도한다.
    /// </summary>
    private void CacheComponents()
    {
        if (_player == null) _player = GetComponentInChildren<Player>(true);
        if (_playerController == null) _playerController = GetComponentInChildren<PlayerController>(true);
        if (_combatVitals == null) _combatVitals = GetComponentInChildren<PlayerCombatVitals>(true);

        if (_playerActor == null) _playerActor = GetComponentInChildren<PlayerActor>(true);
    }


    /// <summary>PlayerActor의 동작 통지를 구독한다. 외형이 늦게 생성될 수 있어 중복 구독을 플래그로 막는다.</summary>
    private void SubscribeActor()
    {
        if (_isActorSubscribed) return;
        if (_playerActor == null) return;

        _playerActor.OnActionPlayed += HandleActionPlayed;
        _isActorSubscribed = true;
    }


    /// <summary>구독을 해제한다. 구독한 적이 없으면 아무것도 하지 않는다.</summary>
    private void UnsubscribeActor()
    {
        if (!_isActorSubscribed) return;
        if (_playerActor != null) _playerActor.OnActionPlayed -= HandleActionPlayed;

        _isActorSubscribed = false;
    }


    /// <summary>
    /// 외형이 런타임에 생긴 뒤 PlayerActor를 다시 잡고 구독을 건다. Player.ApplyCharacter가 부른다.
    ///
    /// OnStartClient에서 이미 잡았다면 같은 대상을 다시 잡는 것이라 아무 일도 일어나지 않는다.
    /// 못 잡았던 경우(외형이 그때 아직 없었던 경우)에만 실질적으로 동작한다 - 이걸 빼면 원격 캐릭터의
    /// 이동 블렌드와 단발 동작이 통째로 멎는다(_playerActor가 null이라 전부 조기 return된다).
    /// </summary>
    public void RebindPlayerActor()
    {
        UnsubscribeActor();

        _playerActor = GetComponentInChildren<PlayerActor>(true);

        SubscribeActor();
    }

    /// <summary>
    /// 서버를 거쳐 전 인스턴스에 Respawn을 요청한다. 죽은 본인(소유자)만 호출한다 -
    /// PlayerController.Co_DownedThenDead가 IsNetworkLocal일 때만 여기까지 내려오기 때문이다.
    ///
    /// Command를 한 단계 거치는 이유: 아래 RpcRespawn은 [ClientRpc]라 반드시 서버에서 호출해야 한다.
    /// 클라이언트(게스트)가 ClientRpc를 직접 부르면 Mirror가 본문을 실행하지 않고 에러 로그만 남긴다 -
    /// 호스트는 서버를 겸해 우연히 동작하고 게스트만 조용히 실패하는, 눈에 잘 안 띄는 형태의 버그가 된다.
    /// </summary>
    /// <param name="respawnPosition">되살아날 위치.</param>
    /// <param name="respawnRotation">되살아날 시점의 시선 방향.</param>
    public void RequestRespawn(Vector3 respawnPosition, Quaternion respawnRotation)
    {
        CmdRequestRespawn(respawnPosition, respawnRotation);
    }


    /// <summary>소유자 -> 서버. 서버는 검증 없이 그대로 중계한다 (2인 코옵이라 치팅 대상이 아니다).</summary>
    /// <param name="respawnPosition">되살아날 위치.</param>
    /// <param name="respawnRotation">되살아날 시점의 시선 방향.</param>
    [Command]
    private void CmdRequestRespawn(Vector3 respawnPosition, Quaternion respawnRotation)
    {
        RpcRespawn(respawnPosition, respawnRotation);
    }


    /// <summary>
    /// 서버 -> 전체 클라이언트. 각 인스턴스가 같은 지점에서 되살아난다.
    ///
    /// 이 파일의 다른 ClientRpc들과 달리 includeOwner를 끄면 안 된다 - 죽은 본인도 같은 절차로
    /// 되살아나야 하는 상태 전환이라, 빼면 정작 죽은 사람만 안 일어난다.
    /// </summary>
    /// <param name="respawnPosition">서버가 확정한 되살아날 위치.</param>
    /// <param name="respawnRotation">서버가 확정한 시선 방향.</param>
    [ClientRpc]
    private void RpcRespawn(Vector3 respawnPosition, Quaternion respawnRotation)
    {
        if (_playerController == null) return;

        _playerController.ApplyNetworkRespawn(respawnPosition, respawnRotation);
    }


    /// <summary>
    /// 화톳불 회복을 서버에 요청한다. 게스트 본인(소유자)만 호출한다 -
    /// PlayerController.RestoreHPAtHope가 호스트/단독 실행일 때는 여기까지 내려오지 않는다.
    ///
    /// Rpc가 따로 없는 이유: HP는 이미 _syncedHP SyncVar가 매 LateUpdate에 전 클라이언트로
    /// 내려보내므로, 서버 사본의 HP만 올려두면 결과는 저절로 따라온다.
    /// </summary>
    public void RequestHopeRestore()
    {
        CmdRequestHopeRestore();
    }


    /// <summary>
    /// 소유자 -> 서버. 서버 사본의 HP를 최대치로 되돌린다. 검증은 하지 않는다
    /// (2인 코옵이라 치팅 대상이 아니고, 화톳불 근처 판정은 이미 요청한 쪽에서 끝냈다).
    /// </summary>
    [Command]
    private void CmdRequestHopeRestore()
    {
        if (_combatVitals == null) return;

        _combatVitals.FullyRestoreHP();
    }

    #endregion
}
