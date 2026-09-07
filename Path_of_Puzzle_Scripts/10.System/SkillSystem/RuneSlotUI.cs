using UnityEngine;
using UnityEngine.UI;
// 작성자 : 김형진
// 2차 작성자 : 우병헌
public class RuneSlotUI : MonoBehaviour
{
    [SerializeField] private Image _iconImage; 
    [SerializeField] private Image _backgroundImage; 
    [SerializeField] private Image _runeOutline;
    [SerializeField] private Image _activeImage;
    [SerializeField] private Image _fillImage; // FillAmount 0~1
    [SerializeField] private GameObject _readyEffect;
    [SerializeField] private ButtonSystem _button;

    [SerializeField] private Sprite _activeDefaultImage;
    [SerializeField] private Sprite _activeWaterImage;

    public bool isActive;
    public int SlotIndex;  // Inspector에서 0~3 지정

    [SerializeField] private RuneSlotController _controller;

    void Awake()
    {
        if (_button == null)
            _button = GetComponent<ButtonSystem>();

        if(_controller == null)
            _controller = GetComponentInParent<RuneSlotController>();
        _button.OnClickButton(OnClickSlot);

        _button.OnClickButton(() => _controller.OnSlotButtonClicked(SlotIndex));
    }

    private void OnClickSlot()
    {
        if (_controller == null)
        {
            Util.LogWarning($"{name} : RuneSlotConroller 없음");
            return;
        }
        _controller.OnSlotButtonClicked(SlotIndex);
    }

    public void SetGauge(float current, float max)
    {
        _fillImage.fillAmount = 1 - (max > 0 ? current / max : 0f);

        bool isReady = current >= max;

        _activeImage.gameObject.SetActive(isReady);
    }

    public void SetReady(bool ready)
    {
        _readyEffect.SetActive(ready);
    }

    public void PlayFireEffect()
    {
        // 발동 이펙트 재생
    }

    // 룬 아이디, 희귀도에 따라 UI 변경
    public void SetRuneImageColor(int runeId, string rarity)
    {
        Color32 _commonColor = new Color32(237, 237, 237, 255);
        Color32 _epicColor = new Color32(162, 89, 255, 255);
        Color32 _legendColor = new Color32(255, 159, 67, 255);
        Color32 _emptyColor = new Color32(120, 85, 60, 255);

        Color32 _fireColor = new Color32(231, 111, 81, 255);
        Color32 _waterColor = new Color32(78, 168, 222, 255);
        Color32 _electricColor = new Color32(244, 211, 94, 255);
        Color32 _grassColor = new Color32(106, 176, 74, 255);

        Color32 _activeFireColor = new Color32(255, 112, 112, 144);
        Color32 _activeWaterColor = new Color32(113, 137, 248, 144);
        Color32 _activeElectricColor = new Color32(255, 255, 255, 144);
        Color32 _activeGrassColor = new Color32(100, 255, 115, 144);

        if(runeId <= 0) // 미장착 시 룬 아이콘, 속성 배경, 스킬게이지 UI 비활성화 및 레어도 테두리 색상 변경
        {
            _iconImage.gameObject.SetActive(false);
            _backgroundImage.gameObject.SetActive(false);
            _fillImage.gameObject.SetActive(false);
            _activeImage.gameObject.SetActive(false);

            _activeImage.sprite = _activeDefaultImage;

            _runeOutline.color = _emptyColor;

            return;
        }

        _iconImage.gameObject.SetActive(true);
        _backgroundImage.gameObject.SetActive(true);
        _fillImage.gameObject.SetActive(true);

        _iconImage.sprite = Resources.Load<Sprite>($"RuneImage/{runeId}"); // id 에 맞는 룬 이미지 변경
        _activeImage.sprite = _activeDefaultImage; // id 에 맞는 스킬 활성화 이미지 변경
        string elementType = GameManager.Instance.dataManager.dicRuneDatas[runeId].elementType;

        if (GameManager.Instance.dataManager.dicRuneDatas[runeId].Skill == SkillType.Passive) // 스킬 타입에 따라 스킬게이지 UI 비활성화 유무 결정
        { 
            _fillImage.gameObject.SetActive(false);
            _activeImage.gameObject.SetActive(false);
        }

        switch (rarity) // 희귀도에 따라 레어도 테두리 색상 변경
        {
            case "Common":
                _runeOutline.color = _commonColor;
                break;
            case "Epic":
                _runeOutline.color = _epicColor;
                break;
            case "Legendary":
                _runeOutline.color = _legendColor;
                break;
        }

        switch (elementType) // 속성에 따라 속성배경 색상 변경
        {
            case "Fire":
                _backgroundImage.color = _fireColor;
                _activeImage.color = _activeFireColor;
                break;
            case "Water":
                _backgroundImage.color = _waterColor;
                _activeImage.sprite = _activeWaterImage;
                _activeImage.color = _activeWaterColor;
                break;
            case "Electric":
                _backgroundImage.color = _electricColor;
                _activeImage.color = _activeElectricColor;
                break;
            case "Grass":
                _backgroundImage.color = _grassColor;
                _activeImage.color = _activeGrassColor;
                break;
        }
    }
}