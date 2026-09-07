using TMPro;
using UnityEngine;
using UnityEngine.UI;

/// <summary>
/// 작성자 : 김형진
/// 플레이어의 HP·FP·스태미나 게이지를 PlayerCombatVitals의 변경 이벤트에 연결한다.
/// 값 계산은 하지 않고 통지받은 (current, max)를 슬라이더에 반영만 한다.
/// 캐릭터 아이콘도 함께 다룬다 - HP 등과 달리 게임 중 바뀌지 않는 값이라 이벤트가 아니라 Bind 시점에 한 번만 정한다.
/// </summary>
public class PlayerVitalHUD : MonoBehaviour
{
    [Tooltip("비워두면 로컬 플레이어가 스폰될 때 자동으로 연결된다. " +
             "씬에 플레이어가 미리 놓인 단독 테스트 씬에서만 직접 지정한다.")]
    [SerializeField] private PlayerCombatVitals _playerCombatVitals;

    // 실제로 구독 중인 대상. 인스펙터 지정값과 다를 수 있다(네트워크 씬에서는 스폰된 로컬 플레이어로 바뀐다).
    private PlayerCombatVitals _boundVitals;
    [SerializeField] private Slider _playerHP_Slider;
    [SerializeField] private Slider _playerFP_Slider;
    [SerializeField] private Slider _playerStamina_Slider;
    [SerializeField] private TMP_Text _flaskCharges;

    [Header("Max에 따른 슬라이더 길이 (0이면 길이를 건드리지 않음)")]
    [Tooltip("최대 HP 1당 늘어나는 슬라이더 너비(px). 레벨업·탈리스만 등으로 최대치가 바뀔 때마다 다시 계산된다.")]
    [SerializeField] private float _hpWidthPerPoint;
    [SerializeField] private float _fpWidthPerPoint;
    [SerializeField] private float _staminaWidthPerPoint;

    [Header("Character Icon")]
    [Tooltip("지금 내 캐릭터가 무엇인지 보여줄 아이콘(HUDCanvas_V5의 Player UI/Hero_art 자리). 비우면 갱신하지 않는다. " +
             "스프라이트는 Player.GetIcon이 Resources/Sprite의 WhiteIcon/BlackIcon에서 직접 찾아오므로 여기서 따로 지정할 것이 없다.")]
    [SerializeField] private Image _characterIcon;

    #region LifeCycle

    private void OnEnable()
    {
        PlayerNetworkAuthority.OnLocalPlayerVitalsChanged += HandleLocalPlayerVitalsChanged;

        // 이 HUD가 플레이어 스폰보다 늦게 켜졌으면 통지는 이미 지나갔다.
        // 그래서 구독만으로는 부족하고, 현재 값을 한 번 직접 확인해야 한다.
        Bind(PlayerNetworkAuthority.LocalPlayerVitals != null
            ? PlayerNetworkAuthority.LocalPlayerVitals
            : _playerCombatVitals);
    }


    /// <summary>
    /// Start는 씬의 모든 Awake가 끝난 뒤에 호출되는 것이 보장되므로,
    /// 초기화 순서와 무관하게 여기서 실제 초기값으로 게이지를 확정한다.
    /// 네트워크 씬에서는 이 시점에 아직 붙은 대상이 없을 수 있고, 그때는 Bind가 붙는 순간 갱신한다.
    /// </summary>
    private void Start()
    {
        if (_boundVitals == null) return;

        RefreshAll();
    }


    private void OnDisable()
    {
        PlayerNetworkAuthority.OnLocalPlayerVitalsChanged -= HandleLocalPlayerVitalsChanged;

        Unbind();
    }

    #endregion


    #region Bind

    /// <summary>로컬 플레이어가 정해지거나 사라졌을 때. 사라진 경우 인자는 null이다.</summary>
    /// <param name="vitals">새로 붙을 대상. null이면 떼어내기만 한다.</param>
    private void HandleLocalPlayerVitalsChanged(PlayerCombatVitals vitals)
    {
        Bind(vitals);
    }


    /// <summary>
    /// 게이지를 지정한 전투 상태에 연결한다. 이미 다른 대상에 붙어 있으면 먼저 떼어낸다.
    /// 구독과 동시에 갱신하는 이유는, 붙는 시점이 스폰 직후라 값이 이미 정해져 있는데
    /// 다음 변경 이벤트가 올 때까지 게이지가 0으로 남기 때문이다.
    /// </summary>
    /// <param name="vitals">연결할 대상. null이면 연결하지 않는다.</param>
    private void Bind(PlayerCombatVitals vitals)
    {
        if (_boundVitals == vitals) return;

        Unbind();

        if (vitals == null) return;

        _boundVitals = vitals;
        _boundVitals.OnHPChanged += UpdateHP;
        _boundVitals.OnFPChanged += UpdateFP;
        _boundVitals.OnStaminaChanged += UpdateStamina;
        _boundVitals.OnFlaskChargesChanged += UpdateFlaskCharges;

        RefreshAll();
        UpdateCharacterIcon(vitals);
    }


    /// <summary>현재 붙어 있는 대상에서 구독을 해제한다. 붙은 것이 없으면 아무것도 하지 않는다.</summary>
    private void Unbind()
    {
        if (_boundVitals == null) return;

        _boundVitals.OnHPChanged -= UpdateHP;
        _boundVitals.OnFPChanged -= UpdateFP;
        _boundVitals.OnStaminaChanged -= UpdateStamina;
        _boundVitals.OnFlaskChargesChanged -= UpdateFlaskCharges;

        _boundVitals = null;
    }

    #endregion


    #region Gauge

    private void RefreshAll()
    {
        Util.Log("플레이어 생명력/FP/스태미나 HUD를 초기화합니다.");
        PlayerStats stats = _boundVitals.Stats;

        UpdateHP(_boundVitals.CurrentHP, _boundVitals.MaxHP);
        UpdateFP(_boundVitals.CurrentFP, stats.MaxFP);
        UpdateStamina(_boundVitals.CurrentStamina, stats.MaxStamina);
        UpdateFlaskCharges(_boundVitals.CurrentFlaskCharges, _boundVitals.MaxFlaskCharges);
    }


    private void UpdateHP(float currentHP, float maxHP)
    {
        ApplyToSlider(_playerHP_Slider, currentHP, maxHP, _hpWidthPerPoint);
    }


    private void UpdateFP(float currentFP, float maxFP)
    {
        ApplyToSlider(_playerFP_Slider, currentFP, maxFP, _fpWidthPerPoint);
    }


    private void UpdateStamina(float currentStamina, float maxStamina)
    {
        ApplyToSlider(_playerStamina_Slider, currentStamina, maxStamina, _staminaWidthPerPoint);
    }


    /// <summary>성배병 잔여 충전 수를 표시한다. 연결되지 않았으면 조용히 건너뛴다.</summary>
    private void UpdateFlaskCharges(int currentCharges, int maxCharges)
    {
        if (_flaskCharges == null) return;

        _flaskCharges.text = currentCharges.ToString();
    }


    /// <summary>
    /// 슬라이더 최대치·현재값을 반영한다. 연결되지 않은 슬라이더는 조용히 건너뛴다.
    /// widthPerPoint가 0보다 크면 최대치에 맞춰 슬라이더 자신의 RectTransform 너비도 같이 늘린다 -
    /// Fill Area 등 자식들이 부모에 꽉 차게(anchor stretch) 잡혀 있어, 이 폭만 바꾸면 배경·Fill이 함께 늘어난다.
    /// 매 히트(current 변경)마다 다시 계산해도 max가 그대로면 같은 값이 나오므로 굳이 나눠 부르지 않는다.
    /// </summary>
    private void ApplyToSlider(Slider slider, float current, float max, float widthPerPoint)
    {
        if (slider == null) return;

        slider.maxValue = max;
        slider.value = current;

        if (widthPerPoint <= 0f) return;

        RectTransform rect = (RectTransform)slider.transform;
        rect.sizeDelta = new Vector2(max * widthPerPoint, rect.sizeDelta.y);
    }


    /// <summary>
    /// 지금 붙은 캐릭터의 아이콘을 표시한다. Player와 PlayerCombatVitals는 항상 같은 오브젝트에 있다
    /// (Player가 [RequireComponent(typeof(PlayerCombatVitals))]) - 그래서 vitals에서 곧바로 찾는다.
    /// </summary>
    /// <param name="vitals">방금 붙은 대상.</param>
    private void UpdateCharacterIcon(PlayerCombatVitals vitals)
    {
        if (_characterIcon == null) return;

        Player player = vitals.GetComponent<Player>();
        if (player == null)
        {
            Debug.LogWarning($"[{name}] 같은 오브젝트에서 Player를 찾지 못해 캐릭터 아이콘을 갱신하지 못했습니다.", this);
            return;
        }

        Sprite icon = Player.GetIcon(player.PlayerId);
        if (icon != null) _characterIcon.sprite = icon;
    }

    #endregion
}
