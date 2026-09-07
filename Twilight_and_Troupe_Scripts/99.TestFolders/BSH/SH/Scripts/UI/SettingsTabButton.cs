using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.InputSystem;

/// <summary>
/// 작성자 : 김형진
/// 설정창 좌측 탭 버튼 하나에 붙는다. 선택(패드 Navigate로 도달하거나 마우스로 클릭)되면 관련 패널을
/// 미리보기로 전환하고, 확정(A/클릭)하면 그 패널의 첫 선택 대상으로 포커스를 넘긴다. 패널 안쪽으로
/// 들어간 뒤 B/Q를 누르면 다시 이 탭 버튼(탭 목록)으로 포커스를 돌려보낸다.
///
/// 선택(OnSelect)과 확정(OnSubmit/OnPointerClick)을 나누는 이유:
/// 탭 사이를 Navigate로 훑어보는 동안마다 패널 안쪽으로 포커스가 끌려들어가면, 탭 목록 자체를
/// 더 이상 방향키로 오갈 수 없게 된다. 그래서 선택에서는 패널만 바꾸고 포커스는 탭 목록에 그대로
/// 두고, 확정에서만 포커스를 패널로 넘긴다.
///
/// 패널의 첫 선택은 UIFirstSelectedOnEnable._autoSelectOnEnable을 꺼서 자동 실행을 막아뒀다 -
/// 여러 탭 패널이 미리보기 전환 때마다 활성화되므로, 자동 실행이 켜져 있으면 그때마다 선택을
/// 다시 빼앗아 간다. 그래서 확정 시점에만 이 컴포넌트가 직접 SelectFirst()를 부른다.
///
/// 되돌아가기(B/Q)는 액션맵의 Cancel 액션을 그대로 읽는다 - Start/Esc(창 전체 닫기, Out 액션)와
/// B/Q(패널에서 한 단계만 빠져나가기, Cancel 액션)를 액션맵에서부터 이름을 나눠뒀기 때문이다.
/// 패널 안에 있을 때만 구독하는 이유: 항상 구독해두면 탭 목록 단계에서 B/Q를 눌러도(원래는 아무
/// 반응이 없어야 할 상황) ExitPanel()이 불려 불필요하게 선택을 자기 자신으로 되돌리게 된다.
/// </summary>
public class SettingsTabButton : MonoBehaviour, ISelectHandler, ISubmitHandler, IPointerClickHandler
{
    [Tooltip("이 탭이 활성화할 GameSettingsController의 탭 인덱스.")]
    [SerializeField] private int _tabIndex;

    [SerializeField] private GameSettingsController _settingsController;

    [Tooltip("이 탭의 패널에 붙어 있는 첫 선택 지정 컴포넌트. 확정 시 이걸로 포커스를 넘긴다.")]
    [SerializeField] private UIFirstSelectedOnEnable _panelFirstSelected;

    // 지금 이 탭의 패널 안쪽으로 포커스가 들어가 있는지. 이 상태일 때만 Cancel 액션을 구독한다.
    private bool _isFocusInsidePanel;


    private void OnDisable()
    {
        ClearPanelFocus();
    }


    public void OnSelect(BaseEventData eventData)
    {
        ClearPanelFocus();

        _settingsController.OpenTab(_tabIndex);
    }


    public void OnSubmit(BaseEventData eventData)
    {
        EnterPanel();
    }


    public void OnPointerClick(PointerEventData eventData)
    {
        EnterPanel();
    }


    /// <summary>패널 안쪽으로 포커스를 넘긴다. 패널 전환 자체는 OnSelect가 이미 끝냈으므로 여기서는 하지 않는다.</summary>
    private void EnterPanel()
    {
        if (_panelFirstSelected == null || _isFocusInsidePanel) return;

        _isFocusInsidePanel = true;
        UICancelTracker.Claim();                        // 이 동안의 Cancel은 창 닫기가 아니라 탭 목록 복귀다.
        UIInput.Actions.Cancel.performed += HandleCancel;

        _panelFirstSelected.SelectFirst();
    }


    /// <summary>패널에서 빠져나와 이 탭 버튼(탭 목록)으로 포커스를 되돌린다.</summary>
    private void ExitPanel()
    {
        ClearPanelFocus();

        if (EventSystem.current != null) EventSystem.current.SetSelectedGameObject(gameObject);
    }


    /// <summary>
    /// 패널 안쪽 상태(플래그 · Cancel 점유 · 구독)를 한 번에 되돌린다. 포커스를 어디로 옮길지는 부르는 쪽이 정한다.
    /// 세 가지가 항상 같이 움직여야 해서 한 곳에 모았다 - 따로 두면 점유만 남거나 구독만 남는 경우가 생긴다.
    /// </summary>
    private void ClearPanelFocus()
    {
        if (!_isFocusInsidePanel) return;

        _isFocusInsidePanel = false;
        UICancelTracker.Release();
        UIInput.Actions.Cancel.performed -= HandleCancel;
    }


    private void HandleCancel(InputAction.CallbackContext ctx)
    {
        ExitPanel();
    }
}
