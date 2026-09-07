using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;

/// <summary>
/// 작성자 : 김형진
/// 인게임 메뉴(InGameUIMenu)의 좌측 아이콘 바(UIBar/SelectUI)를 클릭하면 오른쪽 내용 패널을 전환한다.
/// GameSettingsController와 같은 구조다 - 아이콘 바는 항상 남아 있고, 그 옆 패널만 한 번에 하나씩 켠다.
///
/// 지금까지 이 아이콘들(Inventory/Setting/Stats)에는 Button은커녕 클릭 이벤트 자체가 없어서,
/// 눌러도 아무 패널도 안 열렸다. 이 컴포넌트가 그 최소 배선이다 - 패드 첫 선택/내비게이션은
/// 이 위에 UIFirstSelectedOnEnable을 별도로 얹어서 처리한다(이 컨트롤러의 책임 밖).
/// </summary>
public class InGameMenuTabController : MonoBehaviour
{
    [System.Serializable]
    private class MenuTab
    {
        [SerializeField] private Button _iconButton;
        [SerializeField] private GameObject _panel;

        public Button IconButton => _iconButton;
        public GameObject Panel => _panel;
    }

    [Tooltip("아이콘 하나당 [버튼, 켤 패널] 한 쌍. 순서는 UIBar/SelectUI의 아이콘 순서와 맞춘다.")]
    [SerializeField] private List<MenuTab> _tabs;

    [SerializeField] private int _defaultTabIndex;

    private int _currentTabIndex;


    #region LifeCycle

    private void Start()
    {
        OpenTab(_defaultTabIndex);
    }


    private void OnEnable()
    {
        SubscribeEvents();
    }


    private void OnDisable()
    {
        UnsubscribeEvents();
    }

    #endregion


    /// <summary>
    /// 지정한 인덱스의 패널만 켜고 나머지는 꺼요. 패널은 상호 배타 - 항상 한 번에 하나만 열려요.
    /// </summary>
    /// <param name="tabIndex">열 탭의 인덱스.</param>
    public void OpenTab(int tabIndex)
    {
        if (_currentTabIndex == tabIndex && _tabs[tabIndex].Panel.activeSelf) return;

        for (int i = 0; i < _tabs.Count; i++)
        {
            _tabs[i].Panel.SetActive(i == tabIndex);
        }

        _currentTabIndex = tabIndex;
    }


    private void SubscribeEvents()
    {
        for (int i = 0; i < _tabs.Count; i++)
        {
            int capturedIndex = i; // 람다 클로저가 마지막 i 값을 참조하는 것을 방지하기 위한 지역 변수

            _tabs[i].IconButton.onClick.AddListener(() => OpenTab(capturedIndex));
        }
    }


    private void UnsubscribeEvents()
    {
        for (int i = 0; i < _tabs.Count; i++)
        {
            _tabs[i].IconButton.onClick.RemoveAllListeners();
        }
    }
}
