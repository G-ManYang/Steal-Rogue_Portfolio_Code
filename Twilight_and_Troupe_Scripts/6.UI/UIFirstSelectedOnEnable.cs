using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

/// <summary>
/// 작성자 : 김형진
/// 이 오브젝트가 활성화될 때 게임패드 Navigate가 움직일 첫 선택 대상을 EventSystem에 지정한다.
/// EventSystem은 아무도 선택돼 있지 않으면 Navigate 입력에 반응할 대상이 없다 - 새로 켜지는
/// 패널(설정창, 인벤토리, 로비 메뉴 등)마다 이 컴포넌트를 붙이고 첫 버튼만 지정하면 된다.
///
/// _autoSelectOnEnable을 끄면 활성화돼도 스스로는 선택을 지정하지 않고, _firstSelected를 그냥
/// 데이터로만 들고 있는다 - 설정창 탭 패널처럼 "열릴 때 저절로"가 아니라 "탭 버튼을 확정(Submit/클릭)한
/// 순간에만" 선택을 넘겨야 하는 경우, 외부 컨트롤러가 SelectFirst()를 직접 불러 쓴다.
/// (예: SettingsTabButton - 여러 탭 패널이 같은 시점에 활성화돼 서로 선택을 다투는 문제 때문에 도입.)
/// </summary>
public class UIFirstSelectedOnEnable : MonoBehaviour
{
    [Tooltip("이 오브젝트가 활성화될 때 선택될 대상.")]
    [SerializeField] private Selectable _firstSelected;

    [Tooltip("켜져 있으면 활성화될 때 자동으로 선택을 지정한다. 끄면 외부 컨트롤러가 SelectFirst()를 " +
             "직접 불러야 선택이 넘어간다 - 여러 패널이 같은 시점에 활성화돼 서로 선택을 다투는 경우에 끈다.")]
    [SerializeField] private bool _autoSelectOnEnable = true;

    // 현재 패널이 열리기 직전에 선택돼 있던 대상. 패널이 닫힐 때 다시 선택되도록 기억한다.
    private GameObject _previousSelected;

    #region LifeCycle

    private void OnEnable()
    {
        if (_autoSelectOnEnable) SelectFirst();
    }

    private void OnDisable()
    {
        if (_firstSelected == null || EventSystem.current == null || _previousSelected == null) return;
        EventSystem.current.SetSelectedGameObject(_previousSelected);
    }

    #endregion


    /// <summary>
    /// _firstSelected로 선택을 즉시 넘긴다. 자동 실행(_autoSelectOnEnable)을 꺼둔 패널에서는
    /// 이걸 외부 컨트롤러가 원하는 시점에 직접 부른다.
    /// </summary>
    public void SelectFirst()
    {
        if (_firstSelected == null || EventSystem.current == null) return;

        _previousSelected = EventSystem.current.currentSelectedGameObject;
        EventSystem.current.SetSelectedGameObject(_firstSelected.gameObject);
    }
}
