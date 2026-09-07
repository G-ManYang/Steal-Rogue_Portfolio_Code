using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.InputSystem;

// 작성자: 김형진

public class LobbyPopupOutSet : MonoBehaviour
{
    [SerializeField] private GameObject _lobbyMain;

    // Modifier: 형진 [패드 조작 도입 / 키보드 전용 Esc 대신 UI 액션맵의 Out(Start·Esc)과 Cancel(B·Q)을
    // 읽도록 교체 - Out은 깊이와 상관없이 창을 통째로 닫고, Cancel은 한 단계 뒤로라서 팝업 최상위에서만
    // 닫는다. 설정창처럼 안쪽 단계가 있는 경우 그쪽이 먼저 가져가므로 UICancelTracker로 구분한다]
    private void OnEnable()
    {
        if (_lobbyMain != null)
            _lobbyMain.SetActive(false);

        UIInput.Actions.Out.performed += HandleOut;
        UIInput.Actions.Cancel.performed += HandleCancel;
    }
    private void OnDisable()
    {
        // 숨기는 것은 각 흐름(LobbyMenuBtnController 등)이 직접 하고, 여기서는 "숨겨져 있었다면 되살린다"만 남았다.
        // 그래서 되살릴 대상이 없는 팝업(PlayType 등)은 이 칸을 비워둘 수 있어야 한다.
        if (_lobbyMain != null && _lobbyMain.activeSelf == false)
            _lobbyMain.SetActive(true);

        UIInput.Actions.Out.performed -= HandleOut;
        UIInput.Actions.Cancel.performed -= HandleCancel;
    }

    /// <summary>Out(Start/Esc) - 지금 어느 단계에 있든 이 창을 닫는다.</summary>
    private void HandleOut(InputAction.CallbackContext ctx)
    {
        gameObject.SetActive(false);
    }

    /// <summary>Cancel(B/Q) - 한 단계 뒤로. 안쪽 단계가 그 한 번을 이미 가져갔으면 여기서는 닫지 않는다.</summary>
    private void HandleCancel(InputAction.CallbackContext ctx)
    {
        if (UICancelTracker.IsClaimed) return;

        gameObject.SetActive(false);
    }
}
