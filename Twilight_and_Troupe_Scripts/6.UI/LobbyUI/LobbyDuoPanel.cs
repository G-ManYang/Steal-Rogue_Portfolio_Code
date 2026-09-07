using System.Collections;
using UnityEngine;
using UnityEngine.UI;
using TMPro;
using Mirror;

/// <summary>
/// 작성자 : 김형진
/// 2인 플레이 패널의 접속 담당. 방을 여는 쪽은 "코드 생성"을 눌러 호스트가 되고,
/// 들어가는 쪽은 남이 준 코드를 입력해 손님으로 붙는다.
///
/// 패널을 여는 것만으로 호스트가 되지 않게 한 이유: 그러면 들어가려는 사람도 자기 방이 먼저 열려서,
/// 붙기 전에 그 방을 접어야 하는 이상한 순서가 된다. 어느 쪽인지는 사용자가 버튼으로 정한다.
///
/// 로비 상태(슬롯·캐릭터·Ready) 동기화는 여기서 다루지 않는다 - 접속만 책임진다.
/// </summary>
public class LobbyDuoPanel : MonoBehaviour
{

    [Header("Invite Code")]
    [Tooltip("로컬이 호스트일 때 게스트에게 줄 초대 코드")]
    [SerializeField] private TMP_Text _inviteCodeText;
    [Tooltip("이 버튼을 눌러야 호스트가 되고 코드가 만들어진다")]
    [SerializeField] private Button _createCodeBtn;
    [Tooltip("호스트가 준 초대 코드 입력칸")]
    [SerializeField] private TMP_InputField _joinCodeInput;
    [Tooltip("입력한 코드로 접속 시도하는 버튼")]
    [SerializeField] private Button _enterBtn;

    [Header("Host Address")]
    [Tooltip("호스트 주소를 자동 탐색하는 대신 직접 지정하는 칸")]
    [SerializeField] private string _hostAddressOverride;

    private void OnEnable()
    {
        if (_createCodeBtn != null) _createCodeBtn.onClick.AddListener(OnCreateCodeClicked);
        if (_enterBtn != null) _enterBtn.onClick.AddListener(OnEnterClicked);

        RefreshCodeText();
    }

    private void OnDisable()
    {
        if (_createCodeBtn != null) _createCodeBtn.onClick.RemoveListener(OnCreateCodeClicked);
        if (_enterBtn != null) _enterBtn.onClick.RemoveListener(OnEnterClicked);
    }


    /// <summary>
    /// 패널을 다시 열었을 때의 표시를 맞춘다.
    /// 아직 방을 만들지 않았으면 코드 칸을 비워둔다 - 코드가 미리 보이면 이미 방이 열린 것으로 오해한다.
    /// </summary>
    private void RefreshCodeText()
    {
        bool isHosting = NetworkServer.active;

        if (_createCodeBtn != null) _createCodeBtn.interactable = !isHosting && !NetworkClient.active;

        if (isHosting)
        {
            ShowInviteCode();
            return;
        }

        if (_inviteCodeText != null) _inviteCodeText.text = string.Empty;
    }


    private void OnCreateCodeClicked()
    {
        BecomeHost();
    }


    private void BecomeHost()
    {
        if (NetworkServer.active || NetworkClient.active) return; // 이미 세션 중이면 방치

        NetworkManager.singleton.StartHost();

        if (_createCodeBtn != null) _createCodeBtn.interactable = false; // 방은 한 번만 연다.
        ShowInviteCode();
    }


    private void ShowInviteCode()
    {
        if (_inviteCodeText == null) return;

        string address = string.IsNullOrWhiteSpace(_hostAddressOverride) ? InviteCode.GetLocalIPv4() : _hostAddressOverride.Trim();

        ushort port = GetTransportPort();
        string code = InviteCode.Encode(address, port);

        _inviteCodeText.text = string.IsNullOrEmpty(code) ? "코드 생성 실패" : code;
    }

    private void OnEnterClicked()
    {
        if (_joinCodeInput == null) return;

        if (!InviteCode.TryDecode(_joinCodeInput.text, out string address, out ushort port))
        {
            Util.LogWarning($"[로비] 초대 코드를 알아볼 수 없습니다: {_joinCodeInput.text}");
            return;
        }

        StartCoroutine(Co_Join(address, port));
    }


    /// <summary>
    /// 남의 방에 붙는다. 코드 생성을 눌러 이미 방을 열어둔 상태라면 그것부터 접는다.
    /// 보통은 둘 중 하나만 하므로 걸릴 일이 없지만, 눌러놓고 마음을 바꾼 경우를 위해 남겨둔다.
    ///
    /// 방을 접고 한 프레임 쉬었다 붙는 이유: StopHost가 돌아온 시점에도 트랜스포트의 소켓 정리가
    /// 그 프레임 안에 끝나 있다는 보장이 없다. 곧바로 StartClient를 부르면 아직 살아 있는 이전 세션 위에
    /// 새 접속을 얹게 되어, 접속이 실패하거나 끊긴 상태로 붙은 것처럼 보인다.
    /// </summary>
    /// <param name="address">붙을 호스트 주소.</param>
    /// <param name="port">붙을 호스트 포트.</param>
    private IEnumerator Co_Join(string address, ushort port)
    {
        if (NetworkServer.active)
        {
            NetworkManager.singleton.StopHost();
            yield return null;
        }

        NetworkManager.singleton.networkAddress = address;
        SetTransportPort(port);
        NetworkManager.singleton.StartClient();
    }


    /// <summary>
    /// 트랜스포트의 포트를 읽는다. Mirror의 Transport는 포트를 공통 인터페이스로 노출하지 않아
    /// 구현체(KcpTransport)를 직접 확인한다 - 트랜스포트를 바꾸면 여기도 함께 고쳐야 한다.
    /// </summary>
    private ushort GetTransportPort()
    {
        if (Transport.active is kcp2k.KcpTransport kcp) return kcp.port;

        return 7777; // Mirror 기본 포트.
    }


    private void SetTransportPort(ushort port)
    {
        if (Transport.active is kcp2k.KcpTransport kcp) kcp.port = port;
    }

}
