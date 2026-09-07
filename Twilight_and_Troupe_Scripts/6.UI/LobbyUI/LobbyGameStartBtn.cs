using System.Collections;
using Mirror;
using UnityEngine;
using UnityEngine.UI;

/// <summary>
/// 작성자 : 김형진
/// 로비의 게임 시작 버튼. 세션 여부에 따라 씬을 넘기는 방법이 갈린다.
/// </summary>
public class LobbyGameStartBtn : MonoBehaviour
{
    [SerializeField] private Button[] _gameStartBtns;

    private void Start()
    {
        for (int i = 0; i < _gameStartBtns.Length; i++)
        {
            _gameStartBtns[i].onClick.AddListener(() => OnGameStartBtnClicked());
        }
    }

    private void OnGameStartBtnClicked()
    {
        // 세션 중이면 서버가 씬을 바꿔야 손님도 같이 따라온다.
        // 로컬 로드(SceneController)로 넘기면 이 클라이언트만 이동하고 Mirror는 씬이 바뀐 것조차 모른다 -
        // 그러면 플레이어 오브젝트를 다시 붙이는 절차(OnClientSceneChanged -> AddPlayer -> OnServerAddPlayer)가
        // 통째로 돌지 않아, 인게임에 도착해도 캐릭터가 생기지 않는다.
        if (NetworkServer.active)
        {
            NetworkManager.singleton.ServerChangeScene(SceneController.InGame);
            return;
        }

        // 손님은 시작 권한이 없다 - 방장이 씬을 바꾸면 알아서 따라온다.
        if (NetworkClient.active) return;

        StartSoloSession();
    }


    /// <summary>
    /// 솔로 플레이를 시작한다. 로컬 씬 로드가 아니라 호스트를 켜서 2인 플레이와 같은 경로를 탄다.
    ///
    /// 로컬 로드(SceneController.LoadSceneWithLoading)로 넘기면 안 되는 이유:
    /// 인게임 씬에는 플레이어가 배치돼 있지 않고, 플레이어를 만드는 곳은
    /// TTNetworkManager.OnServerAddPlayer 하나뿐이다. 그건 세션이 있어야 Mirror가 불러주므로,
    /// 세션 없이 씬만 넘기면 씬은 바뀌는데 캐릭터가 없는 상태가 된다(실제로 그 증상이 났다).
    ///
    /// 혼자여도 호스트를 켜는 것이 손해가 아닌 이유: 스폰·캐릭터 인계·권위 판정이 전부 2인 플레이와
    /// 같은 경로를 타므로 검증해야 할 경로가 하나로 줄어든다. 이 저장소가 네트워크 검증 전용이라 더 맞다.
    /// </summary>
    private void StartSoloSession()
    {
        if (NetworkManager.singleton == null)
        {
            Util.LogWarning("[로비] NetworkManager가 없어 게임을 시작하지 못했습니다.");
            return;
        }

        NetworkManager.singleton.StartHost();

        // 포트가 이미 물려 있는 등으로 호스트가 뜨지 못할 수 있다. 그대로 씬을 넘기면
        // 플레이어 없는 인게임에 도착하므로, 여기서 멈추고 로비에 남는다.
        if (!NetworkServer.active)
        {
            Util.LogWarning("[로비] 호스트를 켜지 못해 게임을 시작하지 못했습니다.");
            return;
        }

        ServerRememberSoloCharacter();

        StartCoroutine(Co_ChangeSceneAfterHostSettled());
    }


    /// <summary>
    /// 호스트의 로컬 클라이언트가 자리를 잡은 뒤에 씬을 바꾼다.
    ///
    /// 같은 프레임에 바꾸면 안 되는 이유: StartHost가 돌아온 시점에도 로컬 연결은 아직 붙는 중이고,
    /// 그 연결 완료(OnClientConnect -> AddPlayer)와 씬 전환이 같은 프레임에 엉키면
    /// 플레이어를 붙이는 절차가 어느 씬 기준으로 도는지가 어긋난다.
    ///
    /// 2인 플레이에서 이 문제가 없었던 것은 순서가 좋아서가 아니라, 코드 생성(StartHost)과
    /// 게임 시작 사이에 사용자가 준비를 누르는 수많은 프레임이 있었기 때문이다. 여기서는 그 상태를
    /// 한 프레임 대기로 재현한다 (LobbyDuoPanel.Co_Join이 StopHost 뒤에 한 프레임 쉬는 것과 같은 이유).
    /// </summary>
    private IEnumerator Co_ChangeSceneAfterHostSettled()
    {
        yield return null;

        // 대기하는 사이에 호스트가 꺼졌을 수 있다(연결 실패 등). 그때는 씬을 넘기지 않는다.
        if (!NetworkServer.active)
        {
            Util.LogWarning("[로비] 호스트가 유지되지 않아 게임을 시작하지 못했습니다.");
            yield break;
        }

        NetworkManager.singleton.ServerChangeScene(SceneController.InGame);
    }


    /// <summary>
    /// 솔로에서 고른 캐릭터를 서버에 기억시킨다. 2인 플레이에서 LobbyPlayer.CmdSetCharacter가 하는 일을,
    /// LobbyPlayer가 없는 솔로에서는 여기서 대신 한다.
    ///
    /// 호출 위치가 중요하다. StartHost보다 뒤여야 하고(그 전에는 서버도, 로컬 연결 번호도 없다),
    /// ServerChangeScene보다는 앞이어야 한다(인게임 스폰 SpawnGamePlayer가 이 값을 읽는다).
    /// </summary>
    private void ServerRememberSoloCharacter()
    {
        if (NetworkServer.localConnection == null) return;

        if (NetworkManager.singleton is TTNetworkManager manager)
        {
            // 아무것도 고르지 않았으면(-1) 그대로 넘긴다 - TTNetworkManager가 표의 0번으로 물러서 준다.
            manager.ServerRememberCharacter(NetworkServer.localConnection.connectionId,
                                            LobbyCharacterSelect.LocalSelectedCharacterId);
        }
    }
}
