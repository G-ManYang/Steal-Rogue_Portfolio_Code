using TMPro;
using UnityEngine;
using UnityEngine.UI;

/// <summary>
/// 작성자 : 김형진
/// 대기실의 캐릭터 선택 흐름을 맡는다.
/// Duo 대기실에서 CharacterChoice를 누르면 Solo 패널을 "선택기"로 열고, 거기서 캐릭터를 고른 뒤
/// 선택 완료를 누르면 서버에 확정하고 대기실로 돌아온다.
///
/// Solo 패널을 그대로 재사용하는 이유: 캐릭터 이미지·이름·설명·스탯이 이미 거기 다 있다.
/// 같은 것을 Duo 쪽에 한 벌 더 만들면 스탯 표기를 두 곳에서 관리하게 된다.
/// 두 역할을 가르는 것은 버튼 하나뿐이라, 시작 버튼과 선택 완료 버튼을 같은 자리에 겹쳐 두고 갈아 끼운다.
///
/// 붙는 자리: GameReadyPopUp이다. Solo 패널이나 Duo 패널에 붙이면, 자기가 속한 패널이 꺼지는 순간
/// 자기도 함께 꺼져서 "돌아오기"를 처리할 주체가 사라진다. 두 패널의 부모는 팝업이 열려 있는 동안
/// 계속 켜져 있으므로 여기가 유일하게 안전한 자리다.
///
/// 고르는 즉시 서버에 알리지 않는 이유: 스탯을 구경만 하다 나가는 사람이 상대의 캐릭터를 잠가버리면 안 된다.
/// 확정은 선택 완료를 누를 때 한 번만 일어나고, 그 전까지 고른 값은 이 클라이언트 안에만 있다.
/// </summary>
public class LobbyCharacterSelect : MonoBehaviour
{
    #region Fields

    [Header("Open / Close")]
    [Tooltip("Duo 대기실에서 선택기를 여는 버튼 (DuoMenuSpace/CharacterChoice).")]
    [SerializeField] private Button _openPickerBtn;

    [Tooltip("선택기로 쓸 패널 (SoloMenuSpace).")]
    [SerializeField] private GameObject _pickerPanel;

    [Tooltip("선택기를 닫고 돌아갈 대기실 패널 (DuoMenuSpace).")]
    [SerializeField] private GameObject _duoPanel;

    [Header("Buttons")]
    [Tooltip("캐릭터 선택 버튼. 배열 순서가 곧 캐릭터 번호다(0번, 1번...). " +
             "LobbyPlayer의 Character Icons, TTNetworkManager의 Character Player Ids와 순서를 맞춰야 한다.")]
    [SerializeField] private Button[] _characterBtns;

    [Tooltip("고른 캐릭터를 확정하고 대기실로 돌아가는 버튼. Solo 패널의 GameStartBtn과 같은 자리에 겹쳐 둔다.")]
    [SerializeField] private Button _selectDoneBtn;

    [Tooltip("선택기 모드에서 감출 Solo 패널의 게임 시작 버튼. 선택기를 닫을 때 다시 켠다 - " +
             "꺼둔 채로 두면 나중에 솔로 플레이로 들어왔을 때 시작 버튼이 없다.")]
    [SerializeField] private GameObject _soloGameStartBtnRoot;

    [Header("Preview")]
    [Tooltip("캐릭터별 큰 이미지(선택기 가운데에 서는 그림). 배열 순서가 곧 캐릭터 번호이고, " +
             "고른 것 하나만 켜진다. 비워두면 이미지를 바꾸지 않는다.")]
    [SerializeField] private GameObject[] _characterPreviews;

    [Tooltip("아직 아무것도 고르지 않았을 때 세워둘 번호. 0이면 첫 캐릭터가 보인다. " +
             "-1로 두면 아무것도 켜지 않아 가운데가 빈 채로 열린다.")]
    [SerializeField] private int _defaultPreviewIndex;

    [Header("Info Text")]
    [Tooltip("캐릭터 이름을 띄울 텍스트. 비우면 이름을 갱신하지 않는다.")]
    [SerializeField] private TMP_Text _characterNameText;

    [Tooltip("캐릭터 설명을 띄울 텍스트. 비우면 설명을 갱신하지 않는다.")]
    [SerializeField] private TMP_Text _characterDescText;

    [Tooltip("캐릭터 선택 버튼 번호를 PlayerData 시트 id로 바꾸는 표. 배열 순서가 곧 캐릭터 번호이고, " +
             "값은 Player.LightKnightId / DarkKnightId 등 시트 id다. _characterBtns와 순서를 맞춰야 한다.")]
    [SerializeField] private int[] _characterPlayerDataIds = { Player.LightKnightId, Player.DarkKnightId };

    // 선택기에서 고른 값. 선택기가 열려 있는 동안에만 독립적으로 움직이고,
    // 닫혀 있을 때는 서버에 확정된 값(LobbyPlayer.CharacterId)을 그대로 비춘다. -1이면 아무것도 안 골랐다.
    private int _pendingCharacterId = -1;

    /// <summary>
    /// 이 클라이언트가 선택기에서 마지막으로 고른 캐릭터 번호. 아직 고르지 않았으면 -1.
    ///
    /// 정적으로 따로 내보내는 이유: 솔로 플레이는 로비에서 세션을 켜지 않아 LobbyPlayer가 없고,
    /// 그래서 고른 값을 서버로 나르는 CmdSetCharacter 경로를 탈 수 없다.
    /// 게임 시작 버튼이 호스트를 켜는 순간 이 값을 읽어 TTNetworkManager에 직접 넣는다
    /// (LobbyGameStartBtn.ServerRememberSoloCharacter 참고).
    ///
    /// 인스턴스가 아니라 값만 노출하므로 팝업이 꺼졌다 켜지는 것과 무관하게 유지된다.
    /// 2인 플레이는 이 값을 쓰지 않는다 - 그쪽은 LobbyPlayer가 정식 경로로 나른다.
    /// </summary>
    public static int LocalSelectedCharacterId { get; private set; } = -1;

    /// <summary>
    /// 지금 선택기가 열려 있는지. 표시할 값이 "고르는 중인 값"인지 "확정된 값"인지를 가르는 기준이다.
    ///
    /// 별도 플래그를 두지 않고 패널의 활성 상태에서 유도하는 이유: 선택기는 Duo의 CharacterChoice로도
    /// 열리지만 LobbyMenuBtnController가 솔로 플레이로 직접 켜기도 한다. 플래그로 들고 있으면
    /// 후자에서 값이 어긋나, 캐릭터를 고르는 즉시 Refresh가 그것을 지워버린다.
    /// </summary>
    private bool IsPickerOpen => _pickerPanel != null && _pickerPanel.activeInHierarchy;

    #endregion


    #region LifeCycle

    private void Start()
    {
        if (_openPickerBtn != null) _openPickerBtn.onClick.AddListener(OnOpenPickerClicked);
        if (_selectDoneBtn != null) _selectDoneBtn.onClick.AddListener(OnSelectDoneClicked);

        for (int i = 0; i < _characterBtns.Length; i++)
        {
            if (_characterBtns[i] == null) continue;

            int characterId = i; // 람다가 루프 변수를 붙잡지 않도록 지역 변수로 고정한다.
            _characterBtns[i].onClick.AddListener(() => OnCharacterBtnClicked(characterId));
        }
    }


    private void OnEnable()
    {
        LobbyPlayer.OnLobbyChanged += Refresh;

        // 팝업을 다시 열 때마다 버튼을 원래대로 돌려놓는다.
        // ESC로 선택기 도중에 팝업을 닫았다면 버튼이 갈아 끼워진 채로 남아 있기 때문이다.
        //
        // 여기서 패널(Solo/Duo)까지 건드리지 않는 이유: 어느 패널을 열지는 LobbyMenuBtnController가
        // 정하고, 그쪽이 팝업을 먼저 켠 뒤 패널을 켠다. 여기서 Duo를 켜버리면 솔로 플레이로 들어갈 때
        // 두 패널이 동시에 켜진다.
        SetPickerButtons(false);

        Refresh();
    }


    private void OnDisable()
    {
        // static 이벤트라 해제하지 않으면 씬을 다시 로드해도 죽은 객체가 목록에 남는다.
        LobbyPlayer.OnLobbyChanged -= Refresh;
    }

    #endregion


    #region Input

    /// <summary>대기실에서 선택기를 연다. 이미 고른 캐릭터가 있으면 그 상태에서 시작한다.</summary>
    private void OnOpenPickerClicked()
    {
        // 선택기를 열기 전까지 _pendingCharacterId는 확정값을 비추고 있었으므로 따로 맞출 것이 없다.
        OpenPicker();
        Refresh();
    }


    /// <summary>
    /// 선택기에서 캐릭터를 고른다. 아직 서버에는 알리지 않는다.
    /// 남이 이미 고른 캐릭터도 여기서는 막지 않는다 - 이름/설명을 구경하는 것까지 막을 이유는 없고,
    /// 정말 막아야 하는 것은 확정(OnSelectDoneClicked)뿐이다. Refresh가 선택 완료 버튼을 잠가 처리한다.
    /// </summary>
    /// <param name="characterId">누른 버튼의 번호.</param>
    private void OnCharacterBtnClicked(int characterId)
    {
        _pendingCharacterId = characterId;
        LocalSelectedCharacterId = characterId; // 솔로 경로(LobbyGameStartBtn)가 읽어갈 값.

        Refresh();
    }


    /// <summary>고른 캐릭터를 서버에 확정하고 대기실로 돌아간다.</summary>
    private void OnSelectDoneClicked()
    {
        LobbyPlayer local = LobbyPlayer.Local;

        // 접속 전(로비 플레이어가 없음)이면 확정할 곳이 없다. 패널은 그대로 닫아 준다.
        if (local != null && _pendingCharacterId >= 0) local.CmdSetCharacter(_pendingCharacterId);

        ClosePicker();
        Refresh();
    }

    #endregion


    #region View

    /// <summary>대기실을 감추고 선택기를 연다.</summary>
    private void OpenPicker()
    {
        if (_duoPanel != null) _duoPanel.SetActive(false);
        if (_pickerPanel != null) _pickerPanel.SetActive(true);

        SetPickerButtons(true);
    }


    /// <summary>선택기를 닫고 대기실로 돌아간다.</summary>
    private void ClosePicker()
    {
        if (_pickerPanel != null) _pickerPanel.SetActive(false);
        if (_duoPanel != null) _duoPanel.SetActive(true);

        SetPickerButtons(false);
    }


    /// <summary>
    /// 같은 자리에 겹쳐 둔 두 버튼 중 하나만 켠다. 패널 가시성과 나눠 둔 이유는,
    /// 팝업이 열릴 때(OnEnable) 버튼만 원위치시키고 패널은 건드리면 안 되기 때문이다.
    /// </summary>
    /// <param name="isPicking">선택기를 여는 중이면 true.</param>
    private void SetPickerButtons(bool isPicking)
    {
        if (_selectDoneBtn != null) _selectDoneBtn.gameObject.SetActive(isPicking);
        if (_soloGameStartBtnRoot != null) _soloGameStartBtnRoot.SetActive(!isPicking);
    }


    /// <summary>
    /// 지금 고른 것(또는 구경 중인 것)을 표시한다.
    /// 캐릭터 버튼은 남이 고른 것도 항상 누를 수 있다 - 이름/설명은 구경만 해도 읽을 수 있어야 한다.
    /// 대신 그 상태로는 확정할 수 없도록 선택 완료 버튼만 잠근다. 최종 차단은 여전히
    /// 서버(LobbyPlayer.CmdSetCharacter)가 하고, 여기서는 눈으로 보여주는 것까지만 맡는다.
    /// </summary>
    private void Refresh()
    {
        LobbyPlayer local = LobbyPlayer.Local;

        if (!IsPickerOpen)
        {
            // 선택기가 닫혀 있는 동안에는 확정된 값을 그대로 비춘다 - 대기실에서 보여줄 것은
            // "고르는 중인 값"이 아니라 "지금 정해진 캐릭터"다. 서버가 확정을 거부했다면
            // 여기서 원래 값으로 되돌아오므로, 거부를 따로 통지받을 필요도 없다.
            _pendingCharacterId = local != null ? local.CharacterId : -1;
        }

        // 선택 완료 버튼은 원래 확정 외에 "대기실로 돌아가기"도 겸해 항상 눌렸다. 그 성격은 유지하되,
        // 지금 구경 중인 캐릭터가 남이 이미 가진 것이면 확정 자체가 무의미하므로 이때만 잠근다.
        // 아직 아무것도 안 골랐을 때(-1)는 잠그지 않는다 - 그마저 막으면 선택기에서 빠져나올 길이 없다.
        if (_selectDoneBtn != null)
        {
            _selectDoneBtn.interactable = _pendingCharacterId < 0 || !IsTakenByOther(_pendingCharacterId);
        }

        // 아무것도 고르지 않았을 때(-1) 가운데를 통째로 비워두면 UI가 깨진 것처럼 보이므로,
        // Default Preview Index로 기본 캐릭터를 세워둘 수 있게 했다. -1로 두면 빈 채로 연다.
        int previewIndex = _pendingCharacterId >= 0 ? _pendingCharacterId : _defaultPreviewIndex;
        SetActiveByIndex(_characterPreviews, previewIndex);
        RefreshInfoText(previewIndex);
    }


    /// <summary>
    /// 지금 미리보기 중인 캐릭터의 이름/설명을 텍스트에 반영한다. 버튼 번호를 그대로 쓰지 않고
    /// PlayerData 시트 id로 바꿔서 조회한다 - 시트의 id 체계(1000, 1001...)와 버튼 번호(0, 1...)가 다르다.
    /// </summary>
    /// <param name="previewIndex">지금 세워둔 미리보기 번호. 범위 밖이면(-1 등) 빈칸으로 둔다.</param>
    private void RefreshInfoText(int previewIndex)
    {
        if (_characterNameText == null && _characterDescText == null) return;

        PlayerData data = null;
        if (previewIndex >= 0 && _characterPlayerDataIds != null && previewIndex < _characterPlayerDataIds.Length)
        {
            data = DataManager.Instance.GetPlayerById(_characterPlayerDataIds[previewIndex]);
        }

        if (_characterNameText != null) _characterNameText.text = data != null ? data.displayName : string.Empty;
        if (_characterDescText != null) _characterDescText.text = data != null ? data.desc : string.Empty;
    }


    /// <summary>나를 제외한 누군가가 이미 그 캐릭터를 쥐고 있는지.</summary>
    /// <param name="characterId">확인할 캐릭터 번호.</param>
    private bool IsTakenByOther(int characterId)
    {
        LobbyPlayer local = LobbyPlayer.Local;

        for (int i = 0; i < LobbyPlayer.All.Count; i++)
        {
            LobbyPlayer other = LobbyPlayer.All[i];
            if (other == null || other == local) continue;

            if (other.CharacterId == characterId) return true;
        }

        return false;
    }


    /// <summary>
    /// 배열에서 지정한 번째만 켜고 나머지는 끈다. 번호가 범위 밖(-1 등)이면 전부 끈다.
    /// LobbyPlayer.SetActiveByIndex와 같은 방식이다 - 켜고 끄는 규칙을 두 곳에서 다르게 하지 않기 위함.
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
}
