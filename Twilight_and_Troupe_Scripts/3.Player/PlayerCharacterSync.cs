using Mirror;
using UnityEngine;

/// <summary>
/// 작성자 : 김형진
/// 로비에서 고른 캐릭터를 인게임 플레이어에게 나르는 어댑터.
/// Player는 네트워크를 모르는 채로 두고(PlayerNetworkSync·PlayerNetworkAuthority와 같은 방식)
/// 이 컴포넌트만 Mirror를 안다.
///
/// 실행 순서를 Player(-100)보다 앞당긴 이유: Player.Awake가 외형을 만들기 전에
/// "만들지 말고 기다려라"고 붙잡아 둬야 한다. 서버가 정해준 id는 언제나 Awake보다 늦게 도착하는데
/// (NetworkClient.ApplySpawnPayload에서 오브젝트 활성화가 SyncVar 페이로드 적용보다 앞선다),
/// 붙잡지 않으면 그 사이에 프리팹 기본값으로 잘못된 캐릭터가 먼저 태어난다.
///
/// SyncVar에 훅을 달지 않은 이유: 값은 스폰 페이로드에 실려 오므로 OnStartClient 시점에는 이미 들어와 있다.
/// 훅과 OnStartClient가 둘 다 외형을 만들려 들면 순서를 따져야 하므로 진입점을 하나로 묶었다.
/// 로비에서 정해진 뒤로는 인게임 도중에 바뀌지 않는 값이라 훅이 필요한 상황 자체가 없다.
///
/// 붙는 자리: Player_Net 프리팹의 루트다 (PlayerNetworkAuthority·PlayerNetworkSync와 같은 자리).
/// Player 컴포넌트는 자식 오브젝트에 있으므로 자식 계층에서 찾는다 - 이 프로젝트에서 네트워크 어댑터는
/// NetworkIdentity와 같은 루트에 모으고, 게임플레이 컴포넌트는 자식에 두는 것이 이미 자리 잡은 배치다.
/// </summary>
[DefaultExecutionOrder(VisualSuspendExecutionOrder)]
public class PlayerCharacterSync : NetworkBehaviour
{
    /// <summary>
    /// 이 클래스의 Awake 실행 순서. Player의 Awake(-100)보다 먼저 돌아야 외형 생성을 붙잡을 수 있다.
    /// </summary>
    private const int VisualSuspendExecutionOrder = -200;

    #region Fields

    [Tooltip("외형을 맡길 Player. 비우면 자식 계층에서 자동 탐색한다 (Player는 자식 오브젝트에 있다).")]
    [SerializeField] private Player _player;

    /// <summary>
    /// 서버가 정해준 캐릭터의 시트 id. 서버는 AddPlayerForConnection 전에 이 값을 넣어야 하고,
    /// 그래야 스폰 메시지에 함께 실려 클라이언트가 OnStartClient에서 곧바로 읽을 수 있다.
    /// </summary>
    [SyncVar] private int _playerId = Player.LightKnightId;

    #endregion


    #region LifeCycle

    private void Awake()
    {
        // 비활성 포함으로 뒤진다 - 조립 상태에 따라 자식이 꺼져 있어도 찾아야 한다.
        if (_player == null) _player = GetComponentInChildren<Player>(true);
        if (_player == null) return;

        // 네트워크 세션이 없으면 붙잡지 않는다. 붙잡는 것을 푸는 것은 OnStartServer / OnStartClient뿐인데,
        // 세션 밖(단독 테스트 씬에 이 프리팹을 직접 배치한 경우)에서는 그 둘이 영영 오지 않는다.
        // 그대로 두면 외형이 만들어지지 않아 PlayerActor도 없고, 이동·공격이 통째로 죽는다.
        // (PlayerNetworkAuthority.Awake가 같은 이유로 로컬 전용 컴포넌트를 끄지 않는 것과 같은 판단 기준이다.)
        if (!PlayerNetworkAuthority.IsNetworkSessionActive) return;

        // Player.Awake보다 먼저 돈다 - 여기서 붙잡아 두지 않으면 프리팹 기본값으로 외형이 만들어진다.
        _player.SuspendVisualSpawn();
    }


    public override void OnStartServer()
    {
        base.OnStartServer();

        ApplyToPlayer();
    }


    public override void OnStartClient()
    {
        base.OnStartClient();

        // 호스트에서는 OnStartServer가 먼저 지나가지만, ApplyCharacter가 두 번째 호출을 스스로 무시한다.
        ApplyToPlayer();
    }

    #endregion


    #region Apply

    /// <summary>서버가 정해준 id로 외형을 만들게 한다.</summary>
    private void ApplyToPlayer()
    {
        if (_player == null) return;

        _player.ApplyCharacter(_playerId);
    }

    #endregion


    #region Server

    /// <summary>
    /// 서버가 스폰 직전에 캐릭터를 정한다. NetworkServer.AddPlayerForConnection보다 먼저 불러야
    /// 이 값이 스폰 페이로드에 실린다 - 뒤에 부르면 별도 갱신 패킷으로 늦게 도착해,
    /// 그 사이 클라이언트는 외형 없는 플레이어를 보게 된다.
    /// </summary>
    /// <param name="playerId">생성할 캐릭터의 시트 id (Player.LightKnightId / Player.DarkKnightId).</param>
    [Server]
    public void ServerSetPlayerId(int playerId)
    {
        _playerId = playerId;
    }

    #endregion
}
