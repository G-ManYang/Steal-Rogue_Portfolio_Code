using System;
using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

// 작성자: 김형진

public class InGameUIManager : MonoBehaviour
{
    [SerializeField] private GameObject _hopePopup;
    [SerializeField] private GameObject _inGameUIMenu;

    [Tooltip("메뉴가 열릴 때 게임패드 Navigate가 움직일 첫 대상. 비워두면 첫 선택을 지정하지 않는다 - " +
             "그 경우 게임패드로는 메뉴가 열려도 스틱/방향패드로 아무 것도 선택되지 않는다.")]
    [SerializeField] private Selectable _menuFirstSelected;

    [Tooltip("비워두면 로컬 플레이어가 스폰될 때 자동으로 연결된다. " +
             "씬에 플레이어가 미리 놓인 단독 테스트 씬에서만 직접 지정한다.")]
    [SerializeField] private PlayerController _playerController;

    // 실제로 구독 중인 대상. 인스펙터 지정값과 다를 수 있다(네트워크 씬에서는 스폰된 로컬 플레이어로 바뀐다).
    private PlayerController _boundController;

    private void Start()
    {
        if (_hopePopup != null) _hopePopup.SetActive(false);
        if (_inGameUIMenu != null) _inGameUIMenu.SetActive(false);
    }

    /// <summary>
    /// FindObjectOfType으로 찾지 않는 이유가 둘이다.
    /// 하나, 네트워크 스폰은 씬 UI의 OnEnable보다 늦다 - 로비에서 넘어오면 이 시점에 플레이어가 아직 없어
    /// 참조가 null인 채로 구독을 시도하다 터졌다.
    /// 둘, 늦게 찾더라도 2인 세션에서는 원격 플레이어를 잡을 수 있어 남의 상호작용에 팝업이 뜬다.
    /// 그래서 "누가 로컬인가"를 아는 PlayerNetworkAuthority의 통지를 받는다 (PlayerVitalHUD와 같은 방식).
    /// </summary>
    private void OnEnable()
    {
        PlayerNetworkAuthority.OnLocalPlayerControllerChanged += HandleLocalPlayerControllerChanged;

        // 이 UI가 플레이어 스폰보다 늦게 켜졌으면 통지는 이미 지나갔다.
        // 그래서 구독만으로는 부족하고, 현재 값을 한 번 직접 확인해야 한다.
        Bind(PlayerNetworkAuthority.LocalPlayerController != null
            ? PlayerNetworkAuthority.LocalPlayerController
            : _playerController);
    }

    private void OnDisable()
    {
        PlayerNetworkAuthority.OnLocalPlayerControllerChanged -= HandleLocalPlayerControllerChanged;

        Unbind();
    }

    /// <summary>로컬 플레이어가 정해지거나 사라졌을 때. 사라진 경우 인자는 null이다.</summary>
    /// <param name="controller">새로 붙을 대상. null이면 떼어내기만 한다.</param>
    private void HandleLocalPlayerControllerChanged(PlayerController controller)
    {
        Bind(controller);
    }

    /// <summary>화톳불 통지를 지정한 컨트롤러에 연결한다. 이미 다른 대상에 붙어 있으면 먼저 떼어낸다.</summary>
    /// <param name="controller">연결할 대상. null이면 연결하지 않는다.</param>
    private void Bind(PlayerController controller)
    {
        if (_boundController == controller) return;

        Unbind();

        if (controller == null) return;

        _boundController = controller;
        _boundController.OnHopeInteractAction += ShowHopePopup;
        _boundController.DisHopeInteractAction += HideHopePopup;

        // 게임패드 Start(Menu)를 여기서 구독한다 - InputHandler는 원격 플레이어일 땐
        // PlayerNetworkAuthority가 비활성화해두므로, 로컬 플레이어에게만 실제로 발행된다.
        _boundController.InputHandler.OnMenu += ToggleMenu;
    }

    /// <summary>붙어 있던 대상에서 구독을 떼어낸다. 붙은 적이 없으면 아무것도 하지 않는다.</summary>
    private void Unbind()
    {
        if (_boundController == null) return;

        _boundController.OnHopeInteractAction -= ShowHopePopup;
        _boundController.DisHopeInteractAction -= HideHopePopup;
        _boundController.InputHandler.OnMenu -= ToggleMenu;
        _boundController = null;
    }

    /// <summary>
    /// 희망(화톳불) 팝업 -> 메뉴 팝업 -> 없음 순으로 하나를 닫거나, 아무것도 안 떠 있으면 메뉴를 연다.
    /// 키보드 Esc와 게임패드 Menu(Start)가 이 메서드 하나를 공유한다.
    /// </summary>
    private void ToggleMenu()
    {
        // 인스펙터가 비어 있으면 아래 activeSelf에서 매 프레임 터진다 - Start의 가드와 같은 이유로 여기서도 막는다.
        if (_hopePopup == null || _inGameUIMenu == null) return;

        if (_hopePopup.activeSelf)
        {
            HideHopePopup();
        }
        else if (_inGameUIMenu.activeSelf)
        {
            HideMenuPopup();
        }
        else
        {
            ShowMenuPopup();
        }
    }

    private void ShowHopePopup()
    {

        CameraManager.Instance.OnUIPopup();
        _hopePopup.SetActive(true);
    }

    private void HideHopePopup()
    {
        CameraManager.Instance.OffUIPopup();
        _hopePopup.SetActive(false);
    }

    private void ShowMenuPopup()
    {
        CameraManager.Instance.OnUIPopup();
        _inGameUIMenu.SetActive(true);
        _boundController.InputHandler.SetContext(InputContext.UI);

        // 게임패드 Navigate는 EventSystem에 선택된 대상이 있어야 움직인다 - 켜질 때마다 직접 지정한다.
        if (_menuFirstSelected != null && EventSystem.current != null)
        {
            EventSystem.current.SetSelectedGameObject(_menuFirstSelected.gameObject);
        }
    }

    private void HideMenuPopup()
    {
        CameraManager.Instance.OffUIPopup();
        _boundController.InputHandler.SetContext(InputContext.Gameplay);

        if (EventSystem.current != null && EventSystem.current.currentSelectedGameObject != null)
        {
            EventSystem.current.SetSelectedGameObject(null);
        }

        _inGameUIMenu.SetActive(false);
    }
}
