using Mirror;
using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.SceneManagement;

/// <summary>
/// 작성자 : 김형진
/// </summary>
public class TTNetworkManager : NetworkManager
{
    [Header("Enemy Spawn(검증용 - 임시)")]
    [Tooltip("배치 칸에 프리팹을 지정하지 않았을 때 대신 쓰는 기본 적 프리팹.")]
    [SerializeField] private GameObject _enemyPrefab;
    [Tooltip("인게임 씬에서 직접 호스트를 켜는 검증 방식을 위한 폴백. 씬에 EnemySpawnPoints가 있으면 그쪽이 우선한다.")]
    [SerializeField] private EnemySpawnEntry[] _enemySpawnEntries;

    [Header("Lobby")]
    [Tooltip("로비에서 각 참가자를 대신할 오브젝트. LobbyPlayer가 붙어 있어야 하고 Registered Spawnable Prefabs에도 등록해야 한다.")]
    [SerializeField] private GameObject _lobbyPlayerPrefab;

    [Header("Character")]
    [Tooltip("로비의 캐릭터 선택 번호 순서대로 놓는 PlayerData 시트 id. " +
             "0번 = 캐릭터 선택 버튼 0번 = LobbyPlayer의 Character Icons 0번. " +
             "기본값은 0 = White(LightKnight), 1 = Black(DarkKnight).")]
    [SerializeField] private int[] _characterPlayerIds = { Player.LightKnightId, Player.DarkKnightId };

    /// <summary>
    /// 연결별로 로비에서 고른 캐릭터 번호. 로비 오브젝트(LobbyPlayer)는 씬 전환 때 파괴되므로,
    /// 인게임에서 어느 외형을 만들지 알려면 씬을 넘어 살아남는 이 매니저가 대신 들고 있어야 한다.
    ///
    /// 연결 객체가 아니라 connectionId를 키로 쓰는 이유: 사전이 연결 참조를 쥐고 있으면
    /// 끊긴 연결이 회수되지 않는다.
    /// </summary>
    private readonly Dictionary<int, int> _characterByConnectionId = new Dictionary<int, int>();

    /// <summary>이 게임이 받는 최대 인원. 자리 번호(0 = 1P, 1 = 2P)의 상한이기도 하다.</summary>
    private const int MaxSlotCount = 2;


    public override void OnStartServer()
    {
        base.OnStartServer();

        // 로비에서 호스트를 켤 때도 여기를 지나므로, 그때는 스폰 포인트가 없어 아무 일도 일어나지 않는다.
        // 로비를 거치지 않고 인게임 씬에서 바로 호스트를 켜는 기존 검증 방식을 살려두기 위해 남겨둔다.
        SpawnTestEnemy();
    }


    /// <summary>
    /// 서버가 씬을 바꾼 뒤 호출된다. 적 스폰을 여기서 하는 이유는, 로비에서 호스트를 켠 경우
    /// OnStartServer 시점에는 아직 인게임 씬이 아니라 스폰 포인트가 존재하지 않기 때문이다.
    /// </summary>
    /// <param name="sceneName">새로 올라온 씬 이름.</param>
    public override void OnServerSceneChanged(string sceneName)
    {
        base.OnServerSceneChanged(sceneName);

        if (sceneName != SceneController.InGame) return;

        SpawnTestEnemy();
    }


    /// <summary>
    /// 정원이 다 찬 뒤에 붙으려는 연결을 거절한다.
    ///
    /// 이 게이트가 없으면 3번째 접속자도 그대로 통과해, 자리 배정(NextFreeSlotIndex)이 범위 밖 번호인
    /// MaxSlotCount를 받는다. 그 셀은 "3P"라는 없는 자리 이름을 달고, 캐릭터 아이콘·자리 장식 배열이
    /// 전부 인덱스 밖이라 아무것도 켜지지 않은 유령 행으로 로비에 남는다.
    ///
    /// 자리(LobbyPlayer)가 아니라 연결 수로 세는 이유: 자리는 로비에서만 존재하므로 그것으로 세면
    /// 인게임 씬에서는 모든 자리가 비어 보여 난입이 그대로 허용된다. 연결 수로 세면 씬과 무관하게
    /// MaxSlotCount 하나가 정원의 유일한 기준이 된다. 호스트 자신도 연결에 포함되므로 초과 판정은 '>'다.
    /// </summary>
    /// <param name="conn">새로 붙은 연결.</param>
    public override void OnServerConnect(NetworkConnectionToClient conn)
    {
        if (NetworkServer.connections.Count > MaxSlotCount)
        {
            Util.LogWarning($"[네트워크] 정원({MaxSlotCount}명)이 차서 접속을 거절합니다. connId={conn.connectionId}");
            conn.Disconnect();
            return;
        }

        base.OnServerConnect(conn);
    }


    /// <summary>
    /// 접속한 클라이언트에게 플레이어 오브젝트를 붙인다.
    ///
    /// 인게임 씬이 아니면 아무것도 만들지 않는다. 로비는 접속만 하는 자리인데, 여기서 playerPrefab이
    /// 그대로 스폰되면 인게임 캐릭터가 로비 화면에 생겨버린다 (2인 패널을 여는 순간 호스트가 켜지므로
    /// 곧바로 나타난다).
    ///
    /// 막아둬도 인게임에서 다시 살아나는 이유: 씬 전환이 끝나면 Mirror가 OnClientSceneChanged에서
    /// autoCreatePlayer 조건으로 AddPlayer를 다시 보낸다(NetworkManager.cs:1413). 그때 이 메서드로
    /// 되돌아오는데, 그 시점에는 활성 씬이 인게임이라 정상적으로 스폰된다.
    /// </summary>
    /// <param name="conn">플레이어를 붙일 대상 연결.</param>
    public override void OnServerAddPlayer(NetworkConnectionToClient conn)
    {
        if (!IsInGameScene())
        {
            SpawnLobbyPlayer(conn);
            return;
        }

        SpawnGamePlayer(conn);
    }


    /// <summary>
    /// 로비에서 이 연결을 대신할 오브젝트를 붙인다. 인게임 캐릭터가 아니라 자리·캐릭터 선택·Ready만 나르는 껍데기다.
    /// AddPlayerForConnection으로 붙이므로 각 클라이언트에서 isLocalPlayer가 서고, 그것이 "내 슬롯"을 가리는 기준이 된다.
    /// </summary>
    /// <param name="conn">로비 플레이어를 붙일 연결.</param>
    [Server]
    private void SpawnLobbyPlayer(NetworkConnectionToClient conn)
    {
        if (_lobbyPlayerPrefab == null)
        {
            Util.LogWarning("[로비] LobbyPlayerPrefab이 비어 있어 참가자 슬롯을 만들지 못했습니다. " +
                            "TTNetworkManager 인스펙터에 프리팹을 연결하세요.");
            return;
        }

        // 자리 번호를 먼저 계산한다 - AddPlayerForConnection 뒤에 하면 방금 붙인 자신까지 세어버린다.
        int slotIndex = NextFreeSlotIndex();

        GameObject lobbyPlayerObject = Instantiate(_lobbyPlayerPrefab);
        NetworkServer.AddPlayerForConnection(conn, lobbyPlayerObject);

        LobbyPlayer lobbyPlayer = lobbyPlayerObject.GetComponent<LobbyPlayer>();
        if (lobbyPlayer != null) lobbyPlayer.ServerSetSlotIndex(slotIndex);
    }


    /// <summary>
    /// 인게임 캐릭터를 붙인다. 프리팹은 하나뿐이고, 어느 외형을 만들지는 시트 id로 갈린다.
    ///
    /// 스폰한 뒤가 아니라 AddPlayerForConnection 전에 id를 넣는 이유: 그래야 이 값이 스폰 메시지의
    /// 페이로드에 함께 실려, 클라이언트가 OnStartClient 시점에 곧바로 읽을 수 있다.
    /// 뒤에 넣으면 별도 갱신 패킷으로 늦게 도착해, 그 사이 외형 없는 플레이어가 서 있게 된다.
    /// </summary>
    /// <param name="conn">플레이어를 붙일 대상 연결.</param>
    [Server]
    private void SpawnGamePlayer(NetworkConnectionToClient conn)
    {
        // 아래 절차는 Mirror 기본 구현(NetworkManager.OnServerAddPlayer)과 같다 - id를 넣는 대목만 끼워 넣었다.
        Transform startPos = GetStartPosition();

        GameObject player = startPos != null
            ? Instantiate(playerPrefab, startPos.position, startPos.rotation)
            : Instantiate(playerPrefab);

        player.name = $"{playerPrefab.name} [connId={conn.connectionId}]";

        // 루트가 아니라 자식에 붙어 있어도 찾도록 자식 계층까지 뒤진다(자기 자신도 포함된다).
        PlayerCharacterSync characterSync = player.GetComponentInChildren<PlayerCharacterSync>(true);
        if (characterSync != null)
        {
            characterSync.ServerSetPlayerId(ResolvePlayerId(conn));
        }
        else
        {
            Util.LogWarning("[인게임] playerPrefab에 PlayerCharacterSync가 없어 로비에서 고른 캐릭터를 반영하지 못했습니다. " +
                            "프리팹에 컴포넌트를 부착하세요.");
        }

        NetworkServer.AddPlayerForConnection(conn, player);
    }


    /// <summary>
    /// 이 연결이 로비에서 고른 캐릭터의 시트 id. 고르지 않았거나 표 밖의 값이면 표의 0번으로 물러선다 -
    /// 로비를 거치지 않고 인게임 씬에서 바로 호스트를 켜던 기존 검증 방식이 계속 돌아가야 한다.
    /// </summary>
    /// <param name="conn">확인할 연결.</param>
    /// <returns>Player에게 넘길 PlayerData 시트 id.</returns>
    [Server]
    private int ResolvePlayerId(NetworkConnectionToClient conn)
    {
        // 표 자체가 비어 있으면 물러설 곳도 없으므로 시트의 기본 캐릭터로 간다.
        if (_characterPlayerIds == null || _characterPlayerIds.Length == 0) return Player.LightKnightId;

        if (!_characterByConnectionId.TryGetValue(conn.connectionId, out int characterId)) return _characterPlayerIds[0];
        if (characterId < 0 || characterId >= _characterPlayerIds.Length) return _characterPlayerIds[0];

        return _characterPlayerIds[characterId];
    }

    /// <summary>
    /// 아직 아무도 앉지 않은 가장 낮은 자리 번호. 방장이 먼저 들어오므로 방장이 0번(1P)을 받는다.
    /// 나갔다 들어온 자리를 다시 채울 수 있도록, 인원 수를 세지 않고 실제로 쓰이는 번호를 확인한다.
    /// </summary>
    /// <returns>배정할 자리 번호. 정원이 다 찼으면 MaxSlotCount(범위 밖 값)를 돌려준다.</returns>
    [Server]
    private int NextFreeSlotIndex()
    {
        bool[] isTaken = new bool[MaxSlotCount];

        foreach (NetworkConnectionToClient connection in NetworkServer.connections.Values)
        {
            if (connection == null || connection.identity == null) continue;

            LobbyPlayer lobbyPlayer = connection.identity.GetComponent<LobbyPlayer>();
            if (lobbyPlayer == null) continue;

            int slot = lobbyPlayer.SlotIndex;
            if (slot >= 0 && slot < isTaken.Length) isTaken[slot] = true;
        }

        for (int i = 0; i < isTaken.Length; i++)
        {
            if (!isTaken[i]) return i;
        }

        return MaxSlotCount;
    }


    /// <summary>
    /// 지금 활성 씬이 실제로 게임을 하는 씬인지. 씬 이름은 SceneController가 들고 있는 상수를 그대로 쓴다.
    /// "로비가 아닌가"가 아니라 "인게임인가"로 묻는 이유는, 타이틀·로딩처럼 플레이어가 있으면 안 되는
    /// 씬이 더 늘어나도 이 조건을 고치지 않아도 되기 때문이다.
    /// </summary>
    private bool IsInGameScene()
    {
        return SceneManager.GetActiveScene().name == SceneController.InGame;
    }

    /// <summary>
    /// 검증용 적을 스폰한다. 스폰 포인트가 없는 씬(로비 등)에서도 호스트를 켤 수 있어야 하므로,
    /// 조건이 안 맞으면 조용히 넘어간다 - 검증용 스폰이 없다고 해서 세션 자체가 실패하면 안 된다.
    /// </summary>
    private void SpawnTestEnemy()
    {
        EnemySpawnEntry[] entries = ResolveSpawnEntries();

        // 배열 자체가 없으면 아래 for의 Length에서 곧바로 터지므로 루프 밖에서 먼저 본다.
        if (entries == null || entries.Length == 0) return;

        for (int i = 0; i < entries.Length; i++)
        {
            EnemySpawnEntry entry = entries[i];
            if (entry == null || entry.Point == null) continue; // 인스펙터에 빈 칸이 섞여 있어도 그 칸만 건너뛴다.

            // 칸에 지정한 프리팹이 우선. 지정하지 않은 칸만 기본 프리팹으로 채운다.
            GameObject prefab = entry.EnemyPrefab != null ? entry.EnemyPrefab : _enemyPrefab;
            if (prefab == null)
            {
                Debug.LogWarning($"[TTNetworkManager] 스폰 칸 {i}에 프리팹이 없습니다. " +
                                 "칸에 직접 지정하거나 기본 프리팹을 채우세요.", this);
                continue;
            }

            // 각도까지 지점의 것을 그대로 쓴다 - EnemyController는 스폰 시점의 회전을 배치 각도로 삼아
            // 복귀(Return) 후 그 방향으로 되돌아본다.
            GameObject enemy = Instantiate(prefab, entry.Point.position, entry.Point.rotation);

            // 순찰 지점은 씬 트랜스폼이라 프리팹 인스펙터로는 가리킬 수 없다. 만든 직후에 넘겨준다.
            // 게스트의 EnemyController는 꺼져 있어(EnemyNetworkSync 참고) 순찰은 호스트에서만 돈다 -
            // 따라서 동기화할 값이 아니라 서버에서 한 번 주입하면 끝이다.
            if (enemy.TryGetComponent(out Enemy spawnedEnemy))
            {
                spawnedEnemy.ApplyPatrolPoints(entry.PatrolPoints);
            }

            NetworkServer.Spawn(enemy);
        }
    }


    /// <summary>
    /// 쓸 배치 목록을 정한다. 인게임 씬이 등록해둔 목록(EnemySpawnPoints)을 우선하고,
    /// 없으면 이 매니저의 인스펙터 값으로 물러선다.
    ///
    /// 씬 쪽을 우선하는 이유: 이 매니저는 로비에 놓여 씬을 넘나들므로 인게임 씬의 트랜스폼을
    /// 인스펙터로 가리킬 수 없다. 인스펙터 값은 인게임 씬에서 직접 호스트를 켜던 기존 검증 방식을
    /// 계속 쓸 수 있게 남겨둔 것이다.
    /// </summary>
    /// <returns>스폰에 쓸 배치 칸들. 어느 쪽에도 없으면 null.</returns>
    private EnemySpawnEntry[] ResolveSpawnEntries()
    {
        if (EnemySpawnPoints.Instance != null && EnemySpawnPoints.Instance.Entries != null)
        {
            return EnemySpawnPoints.Instance.Entries;
        }

        return _enemySpawnEntries;
    }

    /// <summary>
    /// 로비에서 캐릭터를 고를 때 서버가 기록해 둔다. LobbyPlayer.CmdSetCharacter가 부른다.
    /// 로비 오브젝트는 씬 전환 때 사라지므로, 그 값을 인게임까지 나르는 것은 이 매니저의 몫이다.
    /// </summary>
    /// <param name="connectionId">고른 사람의 연결 id.</param>
    /// <param name="characterId">고른 캐릭터 번호. -1이면 선택 해제.</param>
    [Server]
    public void ServerRememberCharacter(int connectionId, int characterId)
    {
        _characterByConnectionId[connectionId] = characterId;
    }


    /// <summary>
    /// 연결이 끊기면 기억해 둔 선택도 함께 지운다. connectionId는 재사용될 수 있어,
    /// 남겨두면 나중에 들어온 사람이 남의 선택을 물려받는다.
    /// </summary>
    /// <param name="conn">끊긴 연결.</param>
    public override void OnServerDisconnect(NetworkConnectionToClient conn)
    {
        _characterByConnectionId.Remove(conn.connectionId);

        base.OnServerDisconnect(conn);
    }

    #region Life Cycle  

    #endregion
}
