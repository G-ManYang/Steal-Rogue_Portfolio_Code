using System;
using UnityEngine;
using UnityEngine.UI;
//작성자: 김형진
// 2차 작성자 : 우병헌(기존 기능 유지(일정 촉박) + 사운드 매니저 통한 재생구조로 변경)
[RequireComponent(typeof(Button))]
public class ButtonSystem : MonoBehaviour
{
    [SerializeField] private SoundType _soundType = SoundType.SFX_BtnClick;

    private Button _btn;

    private void Awake()
    {
        _btn = GetComponent<Button>();
    }

    // 버튼음 출력 기능 분화 및 사운드 매니저를 통한 재생
    private void OnEnable()
    {
        _btn.onClick.AddListener(PlayBtnSound);
    }

    private void OnDisable()
    {
        _btn.onClick.RemoveListener(PlayBtnSound);
    }

    private void PlayBtnSound()
    {
        GameManager.Instance.soundManager.PlaySFX(_soundType);
    }

    // 기존 기능 중 버튼 클릭 시, 할당된 메서드 발동 기능 유지.
    public void OnClickButton(Action onClick)
    {
        if (onClick == null)
            return;

        if(_btn = GetComponent<Button>())

        _btn.onClick.AddListener(() =>
        {
            onClick?.Invoke();
        });
    }
}