using System;
using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;

// 작성자: 김형진

public class LobbyMenuBtnController : MonoBehaviour
{
    [SerializeField] private Button[] _menuBtns;
    [SerializeField] private Button[] _playTypeBtns;
    [SerializeField] private GameObject _gamePlayTypePopup;
    [SerializeField] private GameObject _gameReadyPopUp;
    [SerializeField] private GameObject _soloTypePanel;
    [SerializeField] private GameObject _duoTypePanel;
    [SerializeField] private GameObject _settingCanvas;
    [SerializeField] private GameObject _loadGameCanvas;

    #region LifeCycle
    private void Start()
    {
        for (int i = 0; i < _menuBtns.Length; i++)
        {
            int index = i;
            _menuBtns[i].onClick.AddListener(() => OnMenuBtnClicked(index));
        }
        for (int i = 0; i < _playTypeBtns.Length; i++)
        {
            int index = i;
            _playTypeBtns[i].onClick.AddListener(() => OnPlayTypeBtnClicked(index));
        }
    }


    private void OnEnable()
    {
        _gamePlayTypePopup.SetActive(false);
        _gameReadyPopUp.SetActive(false);
        _soloTypePanel.SetActive(false);
        _duoTypePanel.SetActive(false);
        _settingCanvas.SetActive(false);
    }
    #endregion


    private void OnMenuBtnClicked(int index)
    {
        switch (index)
        {
            case 0:
                // Handle Continue button click
                Debug.Log("Continue button clicked");
                _gamePlayTypePopup.SetActive(true);
                break;
            case 1:
                // Handle Load Game button click
                Debug.Log("Load Game button clicked");
                _loadGameCanvas.SetActive(true);
                break;
            case 2:
                // Handle "New Game button click
                Debug.Log("New Game button clicked");
                _gamePlayTypePopup.SetActive(true);
                break;
            case 3:
                // Handle System button click
                Debug.Log("System button clicked");
                this.gameObject.SetActive(false);
                _settingCanvas.SetActive(true);
                break;
            case 4:
                // Handle Exit Game button click 추후 기능 추가
                Debug.Log("Exit Game button clicked");
                break;

        }
    }


    /// <summary>
    /// 어느 패널을 열지 먼저 정하고, 팝업은 마지막에 켠다.
    ///
    /// 순서가 중요한 이유: 팝업을 먼저 켜면 그 순간 아래 컴포넌트들의 OnEnable이 도는데,
    /// 그 시점에는 Solo/Duo 중 무엇을 여는지가 아직 정해지지 않아 두 패널이 모두 꺼져 있다.
    /// 그래서 LobbyCharacterSelect가 "선택기가 닫혀 있다"고 판단해 캐릭터 프리뷰를 전부 꺼버렸고,
    /// 패널이 뒤이어 켜져도 다시 그릴 계기가 없어 가운데가 빈 채로 남았다.
    ///
    /// 팝업이 꺼져 있는 동안의 SetActive(true)는 OnEnable을 부르지 않는다(계층상 여전히 비활성이므로).
    /// 그래서 마지막에 팝업을 켜는 순간 패널 상태가 이미 확정된 채로 OnEnable이 돌아간다.
    /// </summary>
    /// <param name="index">0이면 솔로, 1이면 듀오.</param>
    private void OnPlayTypeBtnClicked(int index)
    {
        this.gameObject.SetActive(false);

        switch (index)
        {
            case 0:
                _soloTypePanel.SetActive(true);
                break;
            case 1:
                _duoTypePanel.SetActive(true);
                break;
        }

        _gameReadyPopUp.SetActive(true);
    }

}
