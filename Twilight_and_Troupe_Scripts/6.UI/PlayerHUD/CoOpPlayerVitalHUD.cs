using UnityEngine;
using UnityEngine.UI;

/// <summary>
/// 작성자: 김형진
/// 아군(원격 플레이어)의 HP 게이지를 PlayerCombatVitals의 변경 이벤트에 연결한다.
/// PlayerVitalHUD와 같은 구조이되, 연결 대상이 PlayerNetworkAuthority.LocalPlayerVitals가 아니라
/// AllyPlayerVitals라는 점만 다르다. FP·스태미나는 아군 화면에 표시할 계획이 없어 다루지 않는다.
/// 값 계산은 하지 않고 통지받은 (current, max)를 슬라이더에 반영만 한다.
///
/// 아군 캐릭터 아이콘도 여기서 함께 다룬다(PlayerVitalHUD의 내 아이콘 처리와 대칭) -
/// 아군이 정해지는 시점을 이미 이 컴포넌트가 알고 있으므로, 그 신호를 다른 곳에 또 두지 않는다.
///
/// 아군이 없을 때(솔로, 또는 아직 아군이 합류하지 않은 상태) 코옵 HUD 패널을 꺼두는 것도 이 컴포넌트가 맡는다.
/// 반드시 별도 패널 오브젝트(_coopHudRoot)를 꺼야 한다 - 이 컴포넌트가 붙은 오브젝트 자신을 끄면
/// OnDisable이 함께 불려 OnAllyPlayerVitalsChanged 구독이 끊기고, 그 뒤로는 아군이 들어와도
/// 아무도 다시 켜주지 못한다(듀오에서도 계속 꺼진 채로 남는 버그의 원인이었다).
/// </summary>
public class CoOpPlayerVitalHUD : MonoBehaviour
{
    [Tooltip("비워두면 아군 플레이어가 스폰될 때 자동으로 연결된다. " +
             "씬에 플레이어가 미리 놓인 단독 테스트 씬에서만 직접 지정한다.")]
    [SerializeField] private PlayerCombatVitals _allyCombatVitals;

    // 실제로 구독 중인 대상. 인스펙터 지정값과 다를 수 있다(네트워크 씬에서는 스폰된 아군 플레이어로 바뀐다).
    private PlayerCombatVitals _boundVitals;
    // 아이콘 갱신을 위해 함께 붙잡아 두는 아군의 Player. 캐릭터 확정 통지(OnCharacterApplied)를 여기서 구독한다.
    private Player _boundPlayer;
    [SerializeField] private Slider _allyHP_Slider;

    [Tooltip("최대 HP 1당 늘어나는 슬라이더 너비(px). 0이면 길이를 건드리지 않는다. " +
             "레벨업·탈리스만 등으로 최대치가 바뀔 때마다 다시 계산된다.")]
    [SerializeField] private float _hpWidthPerPoint;

    [Header("Character Icon")]
    [Tooltip("아군이 지금 무슨 캐릭터인지 보여줄 아이콘(HUDCanvas_V5의 Co-Player UI/PlayerIcon 자리). 비우면 갱신하지 않는다. " +
             "스프라이트는 Player.GetIcon이 Resources/Sprite의 WhiteIcon/BlackIcon에서 직접 찾아오므로 여기서 따로 지정할 것이 없다.")]
    [SerializeField] private Image _allyCharacterIcon;

    [Header("Coop HUD")]
    [Tooltip("아군이 없을 때(솔로 플레이, 또는 아직 아군이 접속하지 않은 상태) 통째로 꺼둘 패널 " +
             "(HUDCanvas_V5의 Co-Player UI). 반드시 이 스크립트가 붙은 오브젝트가 아닌 다른 오브젝트를 지정할 것 - " +
             "자기 자신을 끄면 이 컴포넌트도 함께 꺼져 아군이 다시 들어와도 켜줄 주체가 사라진다. " +
             "비워두면 켜고 끄는 동작 자체를 하지 않는다.")]
    [SerializeField] private GameObject _coopHudRoot;

    #region LifeCycle

    private void Awake()
    {
        // 자기 자신을 지정하면 무효로 돌린다 - 켜고 끄는 로직(SetHudVisible)이 이 컴포넌트를 죽이면 안 된다.
        if (_coopHudRoot == gameObject)
        {
            Debug.LogWarning($"[{name}] CoOpPlayerVitalHUD의 Coop Hud Root에 자기 자신을 지정할 수 없습니다. " +
                             "이 컴포넌트가 붙지 않은 별도 오브젝트를 지정하세요. 켜고 끄는 동작을 비활성화합니다.", this);
            _coopHudRoot = null;
        }

        // 처음엔 아군이 없다고 보고 시작한다 - Bind가 곧바로(OnEnable에서) 실제 상태로 확정한다.
        SetHudVisible(false);
    }


    private void OnEnable()
    {
        PlayerNetworkAuthority.OnAllyPlayerVitalsChanged += HandleAllyPlayerVitalsChanged;

        // 이 HUD가 아군 스폰보다 늦게 켜졌으면 통지는 이미 지나갔다.
        // 그래서 구독만으로는 부족하고, 현재 값을 한 번 직접 확인해야 한다.
        Bind(PlayerNetworkAuthority.AllyPlayerVitals != null
            ? PlayerNetworkAuthority.AllyPlayerVitals
            : _allyCombatVitals);
    }


    /// <summary>
    /// Start는 씬의 모든 Awake가 끝난 뒤에 호출되는 것이 보장되므로,
    /// 초기화 순서와 무관하게 여기서 실제 초기값으로 게이지를 확정한다.
    /// 네트워크 씬에서는 이 시점에 아직 아군이 붙지 않았을 수 있고, 그때는 Bind가 붙는 순간 갱신한다.
    /// </summary>
    private void Start()
    {
        if (_boundVitals == null) return;

        RefreshAll();
    }


    private void OnDisable()
    {
        PlayerNetworkAuthority.OnAllyPlayerVitalsChanged -= HandleAllyPlayerVitalsChanged;

        Unbind();
    }

    #endregion


    #region Bind

    /// <summary>아군이 정해지거나 사라졌을 때. 사라진 경우 인자는 null이다.</summary>
    /// <param name="vitals">새로 붙을 대상. null이면 떼어내기만 한다.</param>
    private void HandleAllyPlayerVitalsChanged(PlayerCombatVitals vitals)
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
        SetHudVisible(vitals != null);

        if (vitals == null) return;

        _boundVitals = vitals;
        _boundVitals.OnHPChanged += UpdateHP;

        RefreshAll();
        UpdateCharacterIcon(vitals);
    }


    /// <summary>현재 붙어 있는 대상에서 구독을 해제한다. 붙은 것이 없으면 아무것도 하지 않는다.</summary>
    private void Unbind()
    {
        if (_boundPlayer != null)
        {
            _boundPlayer.OnCharacterApplied -= HandleAllyCharacterApplied;
            _boundPlayer = null;
        }

        if (_boundVitals == null) return;

        _boundVitals.OnHPChanged -= UpdateHP;

        _boundVitals = null;
    }


    /// <summary>아군의 캐릭터가 뒤늦게 확정됐을 때. 아이콘만 다시 그린다.</summary>
    /// <param name="playerId">확정된 시트 id.</param>
    private void HandleAllyCharacterApplied(int playerId)
    {
        ApplyIcon(playerId);
    }


    /// <summary>
    /// 아군 유무에 따라 코옵 HUD 패널을 켜고 끈다. 지정된 패널이 없으면(인스펙터 미설정) 조용히 건너뛴다 -
    /// 이 기능 없이도 게이지 자체는 동작해야 하므로 필수로 두지 않는다.
    /// </summary>
    /// <param name="isVisible">아군이 있으면 true.</param>
    private void SetHudVisible(bool isVisible)
    {
        if (_coopHudRoot == null) return;
        if (_coopHudRoot.activeSelf != isVisible) _coopHudRoot.SetActive(isVisible);
    }

    #endregion


    #region Gauge

    private void RefreshAll()
    {
        UpdateHP(_boundVitals.CurrentHP, _boundVitals.MaxHP);
    }


    private void UpdateHP(float currentHP, float maxHP)
    {
        ApplyToSlider(_allyHP_Slider, currentHP, maxHP);
    }


    /// <summary>
    /// 슬라이더 최대치·현재값을 반영한다. 연결되지 않은 슬라이더는 조용히 건너뛴다.
    /// _hpWidthPerPoint가 0보다 크면 최대 HP에 맞춰 슬라이더 자신의 RectTransform 너비도 같이 늘린다 -
    /// PlayerVitalHUD.ApplyToSlider와 같은 이유(Fill Area 등 자식이 부모에 꽉 차게 잡혀 있음)다.
    /// </summary>
    private void ApplyToSlider(Slider slider, float current, float max)
    {
        if (slider == null) return;

        slider.maxValue = max;
        slider.value = current;

        if (_hpWidthPerPoint <= 0f) return;

        RectTransform rect = (RectTransform)slider.transform;
        rect.sizeDelta = new Vector2(max * _hpWidthPerPoint, rect.sizeDelta.y);
    }


    /// <summary>
    /// 지금 붙은 아군의 아이콘을 표시한다. PlayerVitalHUD.UpdateCharacterIcon과 같은 이유로
    /// Player와 PlayerCombatVitals는 항상 같은 오브젝트에 있어 vitals에서 곧바로 찾는다.
    ///
    /// 지금 값으로 한 번 그리고, 캐릭터 확정 통지도 함께 구독한다 - 아군 통지(PlayerNetworkAuthority)가
    /// 캐릭터 확정(PlayerCharacterSync)보다 먼저 오는 경우가 있어, 이 시점의 PlayerId는 아직
    /// 프리팹 기본값일 수 있다(Player.OnCharacterApplied 주석 참고).
    /// </summary>
    /// <param name="vitals">방금 붙은 대상.</param>
    private void UpdateCharacterIcon(PlayerCombatVitals vitals)
    {
        if (_allyCharacterIcon == null) return;

        _boundPlayer = vitals.GetComponent<Player>();
        if (_boundPlayer == null)
        {
            Debug.LogWarning($"[{name}] 같은 오브젝트에서 Player를 찾지 못해 아군 아이콘을 갱신하지 못했습니다.", this);
            return;
        }

        _boundPlayer.OnCharacterApplied += HandleAllyCharacterApplied;
        ApplyIcon(_boundPlayer.PlayerId);
    }


    /// <summary>시트 id에 해당하는 아이콘을 실제로 꽂는다. 없는 id면 기존 그림을 그대로 둔다.</summary>
    /// <param name="playerId">그릴 캐릭터의 시트 id.</param>
    private void ApplyIcon(int playerId)
    {
        if (_allyCharacterIcon == null) return;

        Sprite icon = Player.GetIcon(playerId);
        if (icon != null) _allyCharacterIcon.sprite = icon;
    }

    #endregion
}
