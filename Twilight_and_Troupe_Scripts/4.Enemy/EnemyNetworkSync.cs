using Mirror;
using System;
using UnityEngine;
using UnityEngine.AI;

/// <summary>
/// 작성자 : 김형진
/// 적 한 마리의 HP·크리티컬(스태거) 상태를 다른 클라이언트에 실어 나르는 네트워크 어댑터.
/// PlayerNetworkSync와 같은 패턴. EnemyController는 네트워크를 모른 채로 두고, 이 클래스만
/// SyncVar를 소유한다.
///
/// 데미지 적용이 호스트 전용(CombatManager 게이트)이므로 호스트의 EnemyCombatVitals가 원본이고,
/// 여기서는 그 결과(HP·CanBeCriticallyHit)만 내려보낸다. HP가 0이 되면 EnemyCombatVitals.SetHP
/// 내부에서 OnDied가 발행되고, EnemyController.HandleDied -> EnterDead()가 그대로 이어받으므로
/// 사망 진입·연출·디스폰 코루틴까지 기존 로직을 그대로 재사용한다.
/// CanBeCriticallyHit(스태거 여부)도 함께 실어 나르는 이유: 게스트의 EnemyController는 AI가 꺼져
/// 있어(OnStartClient에서 enabled = false) 이 값을 스스로 세팅할 기회가 없다. 값이 안 오면
/// 게스트 화면에서는 적이 실제로 스태거 중이어도 앞처형(리포스트) 후보 판정이 항상 실패한다.
///
/// 이동/공격 애니메이션도 같은 이유로 안 보였다 - AI(Update)가 꺼지면 EnemyController가
/// EnemyActor.UpdateLocomotion을 부를 사람이 없다. 그래서 여기서도 Locomotion(Speed)과
/// 단발 동작(EnemyActor.OnActionPlayed)을 PlayerNetworkSync와 같은 구조로 실어 나른다 -
/// Locomotion은 매 프레임 값이라 SyncVar로, 단발 동작은 ClientRpc로.
/// Hit/Dead/ExecutionDeath*는 이미 HP SyncVar 경로에서 알아서 재현되므로 중복으로 넣지 않는다.
///
/// 위치는 여기서 다루지 않는다 - NetworkTransformReliable(Server To Client)이 담당한다.
/// </summary>
public class EnemyNetworkSync : NetworkBehaviour
{
    [SerializeField] private EnemyController _enemyController;
    [SerializeField] private EnemyCombatVitals _enemyCombatVitals;
    [SerializeField] private EnemyActor _enemyActor;
    [SerializeField] private NavMeshAgent _agent;

    [SyncVar(hook = nameof(OnSyncedHpChanged))]
    private float _syncedHp;

    /// <summary>
    /// EnemyController.Update()가 EnemyActor.UpdateLocomotion에 넘기는 것과 같은 값(_agent.velocity.magnitude).
    /// 게스트는 이 값을 매 프레임 재적용해야 한다 - Animator의 댐핑 보간이 매 프레임 호출을 전제하기 때문에
    /// (PlayerNetworkSync.ApplyRemoteLocomotion과 같은 이유).
    /// </summary>
    [SyncVar]
    private float _syncedSpeed;

    /// <summary>
    /// EnemyCombatVitals.CanBeCriticallyHit(스태거로 처형 가능한 상태인지)을 동기화한다.
    /// 게스트의 EnemyController는 AI가 꺼져 있어 이 값을 스스로 세팅할 기회(Update 상태머신)가 없다 -
    /// 그래서 앞처형(리포스트) 후보 판정(EnemyController.CanBeExecutedFromFront)이 게스트 화면에서는
    /// 항상 false로 남아 처형 자체가 시도되지 않았다. HP와 같은 패턴으로 값만 실어 나른다.
    /// </summary>
    [SyncVar(hook = nameof(OnSyncedCriticalWindowChanged))]
    private bool _syncedCanBeCriticallyHit;

    /// <summary>
    /// EnemyActor의 동작 통지를 이미 구독했는지. 구독 진입점이 OnStartServer와 OnStartClient 둘이라
    /// (호스트는 양쪽을 모두 지난다) 표시가 없으면 같은 핸들러가 두 번 걸려 Rpc가 두 번 나간다.
    /// PlayerNetworkSync가 _isActorSubscribed를 두는 것과 같은 이유다.
    /// </summary>
    private bool _isActorSubscribed;

    #region Life Cycle
    private void Awake()
    {
        CacheComponents();
    }


    public override void OnStartServer()
    {
        base.OnStartServer();
        CacheComponents();

        // OnStartClient만으로는 모자란다 - 데디케이티드 서버에는 클라이언트 콜백이 오지 않아,
        // 서버 AI가 재생한 동작을 Rpc로 실어 보낼 사람이 아무도 없다(적의 공격 모션이 통째로 안 보인다).
        // 호스트에서는 양쪽이 모두 지나가지만 중복 구독은 SubscribeActor가 플래그로 막는다.
        SubscribeActor();

        if (_enemyCombatVitals == null) return;
        _syncedHp = _enemyCombatVitals.CurrentHP;

        _enemyCombatVitals.OnDamaged += ServerRelayDamaged;
    }



    public override void OnStartClient()
    {
        base.OnStartClient();
        CacheComponents();
        SubscribeActor();

        // 게스트에서는 해당 인스턴스의 AI를 끈다. 서버가 원본이므로여기서 계산을 한다면 이중으로 계산되기 때문에.
        if (!isServer && _enemyController != null) _enemyController.enabled = false;
    }


    public override void OnStopServer()
    {
        base.OnStopServer();
        UnsubscribeActor();

        if (_enemyCombatVitals != null)
            _enemyCombatVitals.OnDamaged -= ServerRelayDamaged;
    }


    public override void OnStopClient()
    {
        base.OnStopClient();
        UnsubscribeActor();
    }

    [ServerCallback]
    private void LateUpdate()
    {
        if (_enemyCombatVitals == null) return;
        _syncedHp = _enemyCombatVitals.CurrentHP;
        _syncedCanBeCriticallyHit = _enemyCombatVitals.CanBeCriticallyHit;

        if (_agent != null) _syncedSpeed = _agent.velocity.magnitude;
    }

    /// <summary>
    /// 게스트(서버 아님)에서는 AI(EnemyController.Update)가 꺼져 있어 아무도 Animator를 갱신하지 않는다.
    /// 수신한 속도를 여기서 매 프레임 다시 넣어줘야 이동 블렌드가 이어진다. 호스트는 EnemyController.
    /// Update가 이미 직접 부르고 있으므로 건너뛴다(같은 프레임에 두 번 호출되는 것을 막는다).
    /// </summary>
    private void Update()
    {
        if (isServer) return;
        if (_enemyActor == null) return;

        _enemyActor.UpdateLocomotion(_syncedSpeed);
    }

    #endregion
    private void CacheComponents()
    {
        if (_enemyController == null) _enemyController = GetComponent<EnemyController>();
        if (_enemyCombatVitals == null) _enemyCombatVitals = GetComponent<EnemyCombatVitals>();
        if (_enemyActor == null) _enemyActor = GetComponent<EnemyActor>();
        if (_agent == null) _agent = GetComponent<NavMeshAgent>();
    }


    private void OnSyncedHpChanged(float oldValue, float newValue)
    {
        if (isServer) return;
        if (_enemyCombatVitals == null) return;

        _enemyCombatVitals.SetHP(newValue);
    }

    private void OnSyncedCriticalWindowChanged(bool oldValue, bool newValue)
    {
        if (isServer) return;
        if (_enemyCombatVitals == null) return;

        _enemyCombatVitals.SetCriticalWindowOpen(newValue);
    }

    [Server]
    private void ServerRelayDamaged(float amount, Transform transform)
    {
        RpcNotifyDamaged(amount);
    }


    [ClientRpc]
    private void RpcNotifyDamaged(float amount)
    {
        if (isServer) return;   // 호스트는 이미 원본이므로 여기서 처리하지 않는다.

        _enemyCombatVitals?.NotifyDamageCosmetic(amount, null);
    }


    #region Action

    /// <summary>
    /// EnemyActor의 단발 동작 통지를 구독한다. 진입점이 OnStartServer와 OnStartClient 둘이므로
    /// (호스트는 양쪽을 지난다) 중복 구독을 플래그로 막는다.
    /// </summary>
    private void SubscribeActor()
    {
        if (_isActorSubscribed) return;
        if (_enemyActor == null) return;

        _enemyActor.OnActionPlayed += HandleActorActionPlayed;
        _isActorSubscribed = true;
    }


    /// <summary>구독을 해제한다. 구독한 적이 없으면 아무것도 하지 않는다.</summary>
    private void UnsubscribeActor()
    {
        if (!_isActorSubscribed) return;
        if (_enemyActor != null) _enemyActor.OnActionPlayed -= HandleActorActionPlayed;

        _isActorSubscribed = false;
    }


    /// <summary>
    /// EnemyActor가 재생한 동작을 다른 클라이언트에도 재현시킨다. 서버(호스트의 진짜 AI)가 재생한 것만
    /// 통과시킨다 - 아래 RpcPlayAction이 받은 쪽에서 재현할 때도 같은 이벤트가 다시 발행되는데,
    /// 그건 서버가 아니므로 여기서 걸러져 되돌아가지 않는다 (PlayerNetworkSync의 isLocalPlayer 게이트와 같은 역할).
    /// </summary>
    private void HandleActorActionPlayed(EnemyNetworkAction action, float value)
    {
        if (!isServer) return;

        RpcPlayAction((int)action, value);
    }


    [ClientRpc]
    private void RpcPlayAction(int action, float value)
    {
        if (isServer) return; // 호스트 자신은 이미 로컬로 재생했다.

        PlayAction((EnemyNetworkAction)action, value);
    }


    /// <summary>수신한 동작을 이 인스턴스의 EnemyActor에 그대로 재생시킨다.</summary>
    private void PlayAction(EnemyNetworkAction action, float value)
    {
        if (_enemyActor == null) return;

        switch (action)
        {
            case EnemyNetworkAction.Attack: _enemyActor.PlayAttack((int)value); break;
            case EnemyNetworkAction.GrabAttack: _enemyActor.PlayGrabAttack(); break;
            case EnemyNetworkAction.HeavyAttack: _enemyActor.PlayHeavyAttack(); break;
            case EnemyNetworkAction.HeavyAttackIndexed: _enemyActor.PlayHeavyAttack((int)value); break;
            case EnemyNetworkAction.SpecialAttack1: _enemyActor.PlaySpecialAttack1(); break;
            case EnemyNetworkAction.SpecialAttack1Indexed: _enemyActor.PlaySpecialAttack1((int)value); break;
            case EnemyNetworkAction.SpecialAttack2: _enemyActor.PlaySpecialAttack2(); break;
            case EnemyNetworkAction.SpecialAttack2Indexed: _enemyActor.PlaySpecialAttack2((int)value); break;
            case EnemyNetworkAction.SpecialAttack3: _enemyActor.PlaySpecialAttack3(); break;
            case EnemyNetworkAction.SpecialAttack3Indexed: _enemyActor.PlaySpecialAttack3((int)value); break;
            case EnemyNetworkAction.FrontCritical: _enemyActor.PlayFrontCritical(); break;
            case EnemyNetworkAction.BackCritical: _enemyActor.PlayBackCritical(); break;
            case EnemyNetworkAction.Staggered: _enemyActor.SetStaggered(value > 0.5f); break;
            case EnemyNetworkAction.CancelAttack: _enemyActor.CancelAttack(); break;
        }
    }

    #endregion
}

