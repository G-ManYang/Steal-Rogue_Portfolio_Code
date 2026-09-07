using Mirror;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

/// <summary>
/// 작성자 : 김형진
/// 대기실의 준비/시작 흐름을 그리는 곳. 두 사람 모두 "준비 완료" 버튼만 갖고 있다가,
/// 둘 다 준비되면 방장의 버튼만 "게임 시작"으로 갈린다.
///
/// 손님에게 시작 버튼을 아예 보여주지 않는 이유: 눌러도 아무 일이 없는 버튼이 보이면
/// "내가 눌러야 하나"로 오해한다. 씬을 바꾸는 것은 서버뿐이고 손님은 따라올 뿐이다.
///
/// 시작 버튼의 클릭 처리를 여기서 하지 않는 이유: 그것은 LobbyGameStartBtn의 몫이다.
/// 한 버튼의 onClick에 두 곳이 리스너를 달면 씬 전환이 두 번 걸린다.
/// 여기서 정하는 것은 "언제 보이는가" 하나뿐이다.
///
/// 방장 판정을 SlotIndex(0번 자리)가 아니라 NetworkServer.active로 하는 이유:
/// 실제로 ServerChangeScene을 부를 수 있는 쪽이 서버이고, LobbyGameStartBtn도 같은 기준으로 갈라진다.
/// 판정 기준이 어긋나면 버튼은 보이는데 눌러도 안 먹는 상태가 난다.
/// </summary>
public class LobbyReadyPanel : MonoBehaviour
{
    #region Fields

    [Header("Ready")]
    [Tooltip("내 준비 상태를 켜고 끄는 버튼.")]
    [SerializeField] private Button _readyBtn;

    [Tooltip("준비 상태에 따라 문구를 바꿀 라벨. 비우면 문구는 바꾸지 않는다.")]
    [SerializeField] private TMP_Text _readyBtnLabel;

    [Tooltip("아직 준비하지 않았을 때의 버튼 문구.")]
    [SerializeField] private string _readyText = "준비 완료";

    [Tooltip("이미 준비했을 때의 버튼 문구. 다시 누르면 준비가 풀린다.")]
    [SerializeField] private string _cancelText = "준비 취소";

    [Header("Game Start")]
    [Tooltip("둘 다 준비됐을 때 방장에게만 켜줄 시작 버튼의 루트. 클릭 처리는 LobbyGameStartBtn이 맡는다.")]
    [SerializeField] private GameObject _gameStartBtnRoot;

    /// <summary>시작에 필요한 인원. TTNetworkManager의 자리 수(MaxSlotCount)와 같은 값이다.</summary>
    private const int RequiredPlayerCount = 2;

    #endregion


    #region LifeCycle

    private void Start()
    {
        if (_readyBtn != null) _readyBtn.onClick.AddListener(OnReadyBtnClicked);

        Refresh();
    }


    private void OnEnable()
    {
        LobbyPlayer.OnLobbyChanged += Refresh;
        Refresh();
    }


    private void OnDisable()
    {
        // static 이벤트라 해제하지 않으면 씬을 다시 로드해도 죽은 객체가 목록에 남는다.
        LobbyPlayer.OnLobbyChanged -= Refresh;
    }

    #endregion


    #region Input

    private void OnReadyBtnClicked()
    {
        LobbyPlayer local = LobbyPlayer.Local;
        if (local == null) return;

        local.CmdSetReady(!local.IsReady);
    }

    #endregion


    #region View

    /// <summary>
    /// 지금 상태에 맞게 두 버튼을 켜고 끈다. 무엇이 바뀌었는지 가리지 않고 통째로 다시 판단하는 것은
    /// LobbyPlayer가 셀을 통째로 다시 그리는 것과 같은 이유다 - 로비는 그래도 될 만큼 가볍다.
    /// </summary>
    private void Refresh()
    {
        LobbyPlayer local = LobbyPlayer.Local;
        bool canStart = local != null && NetworkServer.active && IsEveryoneReady();

        if (_gameStartBtnRoot != null) _gameStartBtnRoot.SetActive(canStart);

        if (_readyBtn != null)
        {
            // 시작 버튼이 뜨는 순간 방장의 준비 버튼은 내린다 - 같은 자리에 둘이 겹치지 않게.
            _readyBtn.gameObject.SetActive(local != null && !canStart);

            // 캐릭터를 고르기 전에는 준비할 수 없다. 준비만 되고 캐릭터가 -1이면
            // 인게임에서 어느 외형을 만들지 정할 수 없는 상태로 시작 조건이 열린다.
            //
            // 잠그지 않으면 IsEveryoneReady가 CharacterId를 걸러 시작 자체는 막히지만, 화면에는
            // "둘 다 준비했는데 시작 버튼이 안 뜨는" 원인 불명 상태로만 보인다. 막는 지점을 눌리는 쪽에 둔다.
            _readyBtn.interactable = local != null && local.CharacterId >= 0;
        }

        if (_readyBtnLabel != null && local != null)
        {
            _readyBtnLabel.text = local.IsReady ? _cancelText : _readyText;
        }
    }


    /// <summary>정원이 다 찼고, 전원이 캐릭터를 고른 채 준비를 마쳤는지.</summary>
    private bool IsEveryoneReady()
    {
        int count = 0;

        for (int i = 0; i < LobbyPlayer.All.Count; i++)
        {
            LobbyPlayer player = LobbyPlayer.All[i];
            if (player == null) continue;

            if (!player.IsReady || player.CharacterId < 0) return false;

            count++;
        }

        return count >= RequiredPlayerCount;
    }

    #endregion
}
