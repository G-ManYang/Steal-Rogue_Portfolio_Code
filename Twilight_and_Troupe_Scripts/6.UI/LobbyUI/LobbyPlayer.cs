using System;
using System.Collections.Generic;
using Mirror;
using TMPro;
using UnityEngine;

/// <summary>
/// 작성자 : 김형진
/// 로비에 들어와 있는 플레이어 한 명. 로비 씬에서만 존재하며 인게임으로 넘어갈 때 파괴된다.
///
/// 이 컴포넌트는 참가자 셀(LobbyPlayerCell) 프리팹의 루트에 붙는다 - 즉 화면에 보이는 그 행 자체다.
/// 상태를 나르는 일과 그것을 그리는 일을 한 오브젝트가 같이 한다.
/// 굳이 나누지 않은 이유: 셀이 곧 한 참가자라, 셀이 사라지면 표시도 같이 사라져야 어긋나지 않는다.
///
/// 로비에서는 캐릭터가 실물로 생기지 않고 UI만 켜지므로, 나르는 것은
/// "몇 번 자리인가 / 무엇을 골랐나 / 준비됐나" 세 가지뿐이다.
///
/// 이 오브젝트가 각 연결의 player object가 되므로 isLocalPlayer로 "내 것"을 가릴 수 있다 -
/// 캐릭터 선택이나 Ready를 누를 때 남의 자리를 건드리지 않게 하는 기준이 이것이다.
///
/// 스폰될 때는 부모가 없어 화면에 안 보인다. 자리 번호를 받는 순간 LobbyPlayerSlots가 알려주는
/// 자리로 스스로 들어간다 (PlaceIntoSlot 참고).
/// </summary>
public class LobbyPlayer : NetworkBehaviour
{
    #region UI

    [Header("UI (이 셀이 직접 그리는 것들)")]
    [Tooltip("참가자 이름표. 비우면 이름은 표시하지 않는다.")]
    [SerializeField] private TMP_Text _nameLabel;

    [Tooltip("준비 완료 표시(체크마크). 준비되면 켜진다. 비우면 표시하지 않는다.")]
    [SerializeField] private GameObject _readyMark;

    [Tooltip("자리 번호 표시(1P / 2P). 비우면 표시하지 않는다.")]
    [SerializeField] private TMP_Text _slotLabel;

    [Tooltip("고른 캐릭터별로 켜고 끌 이미지. 배열 순서가 곧 캐릭터 id다(0번, 1번...). " +
             "아직 안 골랐으면(-1) 전부 꺼진다.")]
    [SerializeField] private GameObject[] _characterIcons;

    [Tooltip("자리별로 다르게 보여야 하는 장식. 배열 순서가 곧 자리 번호다(0 = 1P, 1 = 2P). " +
             "목업처럼 1P/2P 행 색이 다를 때 쓴다. 비워두면 자리와 무관하게 같은 모습이 된다.")]
    [SerializeField] private GameObject[] _slotVisuals;

    [Tooltip("아직 이름을 받지 못한 참가자에게 보여줄 문구.")]
    [SerializeField] private string _emptyNameText = "Steam Account Or Nickname";

    #endregion


    #region Registry

    /// <summary>지금 로비에 있는 모든 플레이어. 슬롯 UI가 이 목록을 보고 그린다.</summary>
    public static readonly List<LobbyPlayer> All = new List<LobbyPlayer>();

    /// <summary>
    /// 참가자가 들어오거나 나가거나, 누군가의 상태(자리·캐릭터·Ready)가 바뀔 때 발행된다.
    /// UI는 이걸 받아 통째로 다시 그린다 - 무엇이 바뀌었는지 일일이 가리는 것보다 단순하고, 로비는 그래도 될 만큼 가볍다.
    /// </summary>
    public static event Action OnLobbyChanged;

    /// <summary>지정한 자리에 앉아 있는 플레이어. 비어 있으면 null.</summary>
    /// <param name="slotIndex">찾을 자리 번호. 0이 1P(방장), 1이 2P.</param>
    public static LobbyPlayer FindBySlot(int slotIndex)
    {
        for (int i = 0; i < All.Count; i++)
        {
            if (All[i] != null && All[i].SlotIndex == slotIndex) return All[i];
        }

        return null;
    }

    /// <summary>이 클라이언트가 조종하는 로비 플레이어. 아직 스폰 전이면 null.</summary>
    public static LobbyPlayer Local
    {
        get
        {
            for (int i = 0; i < All.Count; i++)
            {
                if (All[i] != null && All[i].isLocalPlayer) return All[i];
            }

            return null;
        }
    }

    #endregion


    #region Sync State

    [SyncVar(hook = nameof(OnSyncedValueChanged))]
    private int _slotIndex = -1; // -1 = 아직 자리를 못 받음. 서버가 스폰 직후 정해준다.

    [SyncVar(hook = nameof(OnSyncedValueChanged))]
    private string _nickname = string.Empty;

    [SyncVar(hook = nameof(OnSyncedValueChanged))]
    private int _characterId = -1; // -1 = 아직 고르지 않음.

    [SyncVar(hook = nameof(OnSyncedValueChanged))]
    private bool _isReady;

    /// <summary>몇 번 자리인지. 0이 1P(방장), 1이 2P.</summary>
    public int SlotIndex => _slotIndex;

    public string Nickname => _nickname;

    /// <summary>고른 캐릭터 id. -1이면 아직 안 골랐다. 이 값은 UI를 켜고 끄는 데만 쓴다 - 로비에 캐릭터 실물은 없다.</summary>
    public int CharacterId => _characterId;

    public bool IsReady => _isReady;

    /// <summary>이 플레이어가 방장인지. 0번 자리를 방장으로 본다.</summary>
    public bool IsHostSlot => _slotIndex == 0;

    #endregion


    #region LifeCycle

    public override void OnStartClient()
    {
        base.OnStartClient();

        if (!All.Contains(this)) All.Add(this);

        // 자리 번호는 서버가 스폰 직후에 정해주므로 이 시점에는 아직 -1일 수 있다.
        // 그때는 여기서 자리를 못 잡고, 번호가 도착하는 순간 훅이 다시 부른다.
        PlaceIntoSlot();
        Refresh();

        RaiseLobbyChanged();
    }


    public override void OnStopClient()
    {
        base.OnStopClient();

        All.Remove(this);
        RaiseLobbyChanged();
    }

    #endregion


    #region Sync Hooks

    /// <summary>
    /// 어떤 값이 바뀌든 이 셀을 다시 그린다. 값별로 훅을 나누지 않은 이유는,
    /// 하는 일이 "이 셀 전체 다시 그리기" 하나뿐이라 구분해봐야 같은 곳으로 모이기 때문이다.
    /// 자리 번호가 바뀌었을 수도 있으므로 붙을 자리도 함께 다시 확인한다.
    /// </summary>
    private void OnSyncedValueChanged(int oldValue, int newValue) => Redraw();
    private void OnSyncedValueChanged(string oldValue, string newValue) => Redraw();
    private void OnSyncedValueChanged(bool oldValue, bool newValue) => Redraw();

    private void Redraw()
    {
        PlaceIntoSlot();
        Refresh();
        RaiseLobbyChanged();
    }

    private void RaiseLobbyChanged() => OnLobbyChanged?.Invoke();

    #endregion


    #region View

    /// <summary>
    /// 자리 표지판 밑으로 들어간다. 스폰된 오브젝트는 부모가 없어 Canvas 밖에 있으므로, 붙기 전에는 화면에 보이지 않는다.
    /// 자리 번호를 아직 못 받았거나(-1) 씬에 표지판이 없으면 아무것도 하지 않는다 - 번호가 오면 훅이 다시 부른다.
    ///
    /// 위치·크기는 건드리지 않는다. 표지판에 붙은 레이아웃 그룹이 칸을 잡아주므로,
    /// 여기서 RectTransform을 손대면 다음 레이아웃 계산에 어차피 덮어써지고 서로 다투기만 한다.
    /// </summary>
    private void PlaceIntoSlot()
    {
        if (_slotIndex < 0) return;
        if (LobbyPlayerSlots.Instance == null) return;

        RectTransform container = LobbyPlayerSlots.Instance.CellContainer;
        if (container == null) return;

        if (transform.parent != container) transform.SetParent(container, false);

        // 자리 번호대로 줄 세운다 - 레이아웃 그룹은 자식 순서대로 칸을 채우므로,
        // 손님 셀이 먼저 도착하더라도 1P가 앞칸에 오게 된다.
        transform.SetSiblingIndex(_slotIndex);
    }


    /// <summary>동기화된 값들을 이 셀의 UI에 반영한다.</summary>
    private void Refresh()
    {
        if (_nameLabel != null)
        {
            _nameLabel.text = string.IsNullOrWhiteSpace(_nickname) ? _emptyNameText : _nickname;
        }

        if (_slotLabel != null && _slotIndex >= 0)
        {
            _slotLabel.text = $"{_slotIndex + 1}P"; // 0번 자리가 1P다.
        }

        if (_readyMark != null) _readyMark.SetActive(_isReady);

        SetActiveByIndex(_characterIcons, _characterId);
        SetActiveByIndex(_slotVisuals, _slotIndex);
    }


    /// <summary>
    /// 배열에서 지정한 번째만 켜고 나머지는 끈다. 번호가 범위 밖(-1 등)이면 전부 끈다.
    /// 캐릭터 아이콘과 자리별 장식이 같은 방식이라 한 곳으로 모았다.
    /// </summary>
    /// <param name="targets">켜고 끌 대상들. 배열 순서가 곧 번호다.</param>
    /// <param name="activeIndex">켤 번째. 범위 밖이면 전부 끈다.</param>
    private void SetActiveByIndex(GameObject[] targets, int activeIndex)
    {
        if (targets == null) return;

        for (int i = 0; i < targets.Length; i++)
        {
            if (targets[i] == null) continue;

            bool shouldBeActive = i == activeIndex;
            if (targets[i].activeSelf != shouldBeActive) targets[i].SetActive(shouldBeActive);
        }
    }

    #endregion


    #region Server

    /// <summary>서버가 자리 번호를 정해준다. 스폰 직후 TTNetworkManager가 한 번 부른다.</summary>
    /// <param name="slotIndex">배정할 자리 번호.</param>
    [Server]
    public void ServerSetSlotIndex(int slotIndex)
    {
        _slotIndex = slotIndex;
    }

    #endregion


    #region Commands

    /// <summary>내가 고른 캐릭터를 서버에 알린다. 소유자만 호출된다(requiresAuthority 기본값).</summary>
    /// <param name="characterId">고른 캐릭터 id. -1이면 선택 해제.</param>
    [Command]
    public void CmdSetCharacter(int characterId)
    {
        // 남이 이미 고른 캐릭터는 받지 않는다. 클라이언트에서 버튼을 회색으로 만들어 두더라도
        // 두 사람이 같은 순간에 누르면 둘 다 통과하므로, 최종 판정은 서버가 한 번 더 한다.
        if (characterId >= 0 && ServerIsCharacterTaken(characterId)) return;

        _characterId = characterId;

        // 캐릭터를 물리면 준비도 함께 풀린다 - 안 고른 채로 Ready만 남으면
        // 인게임에서 무엇을 만들지 정할 수 없는 상태로 시작 조건이 열려버린다.
        if (characterId < 0) _isReady = false;

        // 이 오브젝트는 씬 전환 때 파괴되므로, 인계할 값은 씬을 넘어 사는 매니저가 대신 기억한다.
        if (NetworkManager.singleton is TTNetworkManager manager)
        {
            manager.ServerRememberCharacter(connectionToClient.connectionId, characterId);
        }
    }


    /// <summary>
    /// 나 말고 다른 참가자가 이미 그 캐릭터를 쥐고 있는지.
    ///
    /// All 목록 대신 NetworkServer.connections를 도는 이유: All은 OnStartClient에서 채워지는 화면 쪽
    /// 목록이라 서버 단독 실행에서는 비어 있다. 자리 배정(NextFreeSlotIndex)이 인원 수 대신 실제
    /// 연결을 세는 것과 같은 이유다.
    /// </summary>
    /// <param name="characterId">확인할 캐릭터 번호.</param>
    /// <returns>다른 참가자가 이미 골랐으면 true.</returns>
    [Server]
    private bool ServerIsCharacterTaken(int characterId)
    {
        foreach (NetworkConnectionToClient connection in NetworkServer.connections.Values)
        {
            if (connection == null || connection.identity == null) continue;

            LobbyPlayer other = connection.identity.GetComponent<LobbyPlayer>();
            if (other == null || other == this) continue;

            if (other._characterId == characterId) return true;
        }

        return false;
    }


    /// <summary>내 준비 상태를 서버에 알린다.</summary>
    /// <param name="isReady">준비됐으면 true.</param>
    [Command]
    public void CmdSetReady(bool isReady)
    {
        _isReady = isReady;
    }


    /// <summary>내 표시 이름을 서버에 알린다.</summary>
    /// <param name="nickname">표시할 이름.</param>
    [Command]
    public void CmdSetNickname(string nickname)
    {
        _nickname = nickname;
    }

    #endregion
}
