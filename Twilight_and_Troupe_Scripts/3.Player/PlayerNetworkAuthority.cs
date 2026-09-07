using System;
using FMODUnity;
using Mirror;
using UnityEngine;

/// <summary>
/// 작성자 : 김형진
/// 로컬 플레이어에게만 필요한 컴포넌트를 원격 플레이어에서 꺼두는 권위 바인더.
/// NetworkIdentity와 같은 오브젝트(Player_Base 루트)에 붙인다 - 자동 탐색이 자기 자식 계층만 훑기 때문이다.
///
/// 동작 방식은 "일단 전부 끄고 로컬일 때만 켠다"이다.
/// 반대로 "로컬이면 켠다"로 만들면 원격에서 켜진 채 시작하는 실수를 막을 방법이 없다.
///
/// 끄는 시점과 켜는 시점을 나눈 이유는 실행 순서 때문이다.
///   Awake -> OnEnable -> (네트워크 스폰) -> OnStartClient -> OnStartLocalPlayer
/// OnEnable 시점에는 자기가 로컬인지 원격인지 아직 알 수 없어, 그때는 판단 자체가 불가능하다.
///
/// PlayerController는 여기서 다루지 않는다. 원격에서도 피격 반응(CombatVitals)과
/// 애니메이션(FixedUpdate의 UpdateLocomotion)이 계속 돌아야 하므로 컴포넌트를 끄면 안 된다.
/// 원격의 이동 적용을 막는 것은 이 클래스가 아니라 이동 권위 처리의 몫이다.
///
/// KinematicCharacterController도 대상에서 뺐다. 자체 Update 루프가 없어 메서드 호출로만 움직이므로,
/// 컴포넌트를 꺼도 PlayerController가 부르는 Move가 그대로 먹힌다 - 끄는 의미가 없다.
/// </summary>
public class PlayerNetworkAuthority : NetworkBehaviour
{
    #region Fields

    [Header("Local Only (비우면 자동 탐색)")]

    [Tooltip("로컬 플레이어만 입력을 받는다. 원격에서 켜져 있으면 한 입력에 두 캐릭터가 함께 움직인다.")]
    [SerializeField] private PlayerInputHandler _inputHandler;

    [Tooltip("추적 카메라의 제어. 원격에서 켜져 있으면 두 캐릭터의 카메라가 서로 화면을 다툰다.")]
    [SerializeField] private CameraRig _cameraRig;

    [Tooltip("플레이어 제어. 자식 플레이어 컨트롤러를 통해 조작 제어를 연동")]
    [SerializeField] private PlayerController _playerController;

    [Tooltip("락온 대상 탐색. CameraRig와 같은 오브젝트에 있다.")]
    [SerializeField] private LockOnSystem _lockOnSystem;

    [Tooltip("실제로 화면을 그리는 카메라. CameraRig만 꺼도 이쪽이 살아 있으면 화면이 겹친다.")]
    [SerializeField] private Camera _playerCamera;

    [Tooltip("FMOD 리스너. 원격에서 켜져 있으면 리스너가 둘이 되어 경고가 뜨고 정위가 흔들린다.")]
    [SerializeField] private StudioListener _studioListener;

    [Header("Local Player 알림용 (끄고 켜는 대상이 아님)")]

    [Tooltip("이 플레이어의 전투 상태. 로컬로 확정되면 LocalPlayerVitals로 알려, 씬에 미리 놓인 HUD가 붙을 수 있게 한다.")]
    [SerializeField] private PlayerCombatVitals _combatVitals;

    private bool _componentsCached;


    #endregion


    #region LifeCycle

    private void Awake()
    {
        CacheComponents();

        // 네트워크 세션이 없는 단독 테스트 씬(PlayerRnd 등)에서는 아무것도 끄지 않는다.
        // 그런 씬에는 OnStartLocalPlayer가 영원히 오지 않으므로, 여기서 끄면 플레이어가 멈춘 채로 남는다.
        if (!IsNetworkSessionActive) return;

        SetLocalOnlyComponentsEnabled(false);
    }


    /// <summary>
    /// 네트워크 세션이 없는 단독 씬에서는 OnStartLocalPlayer가 오지 않으므로 여기서 로컬로 확정한다.
    /// Awake가 아니라 Start인 이유는, 씬의 모든 Awake가 끝난 뒤여야 전투 상태 초기값이 채워져 있기 때문이다.
    /// </summary>
    private void Start()
    {
        if (IsNetworkSessionActive) return; // 세션 중에는 로컬 여부를 아직 알 수 없다 - OnStartLocalPlayer가 판단한다.

        PublishLocalPlayer();
    }


    private void OnDestroy()
    {
        ClearLocalPlayerIfMine();
        ClearAllyIfMine();
    }

    #endregion


    #region Network

    /// <summary>
    /// Mirror가 로컬 플레이어에게만 호출한다. 이 시점에야 자기가 로컬인지 확정되므로 여기서 켠다.
    /// </summary>
    public override void OnStartLocalPlayer()
    {
        base.OnStartLocalPlayer();

        SetLocalOnlyComponentsEnabled(true);
        PublishLocalPlayer();
    }

    /// <summary>씬 전환이나 접속 종료로 이 플레이어가 로컬 자격을 잃을 때. 붙어 있던 HUD를 떼어낸다.</summary>
    public override void OnStopLocalPlayer()
    {
        base.OnStopLocalPlayer();

        ClearLocalPlayerIfMine();
    }


    /// <summary>
    /// 모든 클라이언트의 모든 스폰된 플레이어에서 호출된다(로컬·원격 공통).
    /// isLocalPlayer는 스폰 메시지에 이미 실려 오므로 이 시점에 확정돼 있다 - 로컬이면 아무것도 하지 않는다
    /// (로컬 알림은 OnStartLocalPlayer가 별도로 담당). 원격이면 "내가 보는 아군"으로 알린다.
    /// </summary>
    public override void OnStartClient()
    {
        base.OnStartClient();

        if (isLocalPlayer) return;

        PublishAllyPlayer();
    }

    #endregion


    #region Local Player 알림

    /// <summary>
    /// 지금 이 클라이언트가 조종하는 플레이어의 전투 상태. 아직 없거나 사라졌으면 null.
    ///
    /// 씬에 미리 놓인 HUD는 런타임에 스폰되는 플레이어를 인스펙터로 참조할 수 없다.
    /// 그렇다고 HUD가 Find로 찾게 하면 컨벤션 금지 API인 데다, 원격 플레이어를 잘못 잡을 수도 있다.
    /// 그래서 "누가 로컬인가"를 아는 이쪽에서 한 곳으로 모아 알린다.
    /// </summary>
    public static PlayerCombatVitals LocalPlayerVitals { get; private set; }


    /// <summary>
    /// 지금 이 클라이언트가 보고 있는 화면의 카메라. Camera.main은 2인 세션에서 두 플레이어의 카메라가
    /// 동시에 존재할 때 어느 쪽을 돌려줄지 신뢰할 수 없어(활성화된 임의의 MainCamera 태그 하나), 대신
    /// LocalPlayerVitals와 같은 방식으로 "로컬로 확정되는 시점"에 직접 발행한다.
    /// 월드 공간 UI(데미지 텍스트 등)가 카메라를 바라보게 할 때 Camera.main 대신 이걸 쓸 것.
    /// </summary>
    public static Camera LocalPlayerCamera { get; private set; }


    /// <summary>
    /// LocalPlayerVitals가 정해지거나 사라질 때 발행된다. 사라진 경우 인자는 null이다.
    ///
    /// 구독자가 이 발행보다 늦게 켜질 수 있으므로, 구독 직후 LocalPlayerVitals를 한 번 직접 확인해야 한다.
    /// 이벤트만 기다리면 이미 스폰이 끝난 뒤에 켜진 HUD는 영영 통지를 못 받는다.
    /// </summary>
    public static event Action<PlayerCombatVitals> OnLocalPlayerVitalsChanged;


    /// <summary>
    /// 지금 이 클라이언트가 조종하는 플레이어의 컨트롤러. 아직 없거나 사라졌으면 null.
    ///
    /// Vitals·Camera와 같은 이유로 여기서 모아 알린다. 씬에 미리 놓인 UI(화톳불 팝업 등)가
    /// FindObjectOfType으로 컨트롤러를 찾으면 두 가지가 어긋난다 - 네트워크 스폰은 씬 UI의
    /// OnEnable보다 늦어 그 시점에는 아무것도 없고, 늦게 찾더라도 2인 세션에서는 원격 플레이어를
    /// 잡을 수 있다. "누가 로컬인가"를 아는 이쪽이 알려주는 것이 유일하게 정확하다.
    /// </summary>
    public static PlayerController LocalPlayerController { get; private set; }


    /// <summary>
    /// LocalPlayerController가 정해지거나 사라질 때 발행된다. 사라진 경우 인자는 null이다.
    /// OnLocalPlayerVitalsChanged와 마찬가지로, 구독 직후 LocalPlayerController를 한 번 직접 확인해야 한다.
    /// </summary>
    public static event Action<PlayerController> OnLocalPlayerControllerChanged;


    /// <summary>이 플레이어를 로컬로 확정해 알린다.</summary>
    private void PublishLocalPlayer()
    {
        // 컨트롤러를 먼저 알린다 - 아래 vitals 누락으로 빠져나가더라도, 컨트롤러만 있으면 되는
        // UI(화톳불 팝업 등)까지 함께 죽을 이유는 없다.
        if (_playerController != null)
        {
            LocalPlayerController = _playerController;
            OnLocalPlayerControllerChanged?.Invoke(LocalPlayerController);
        }

        if (_combatVitals == null)
        {
            Debug.LogWarning($"[{gameObject.name}] PlayerCombatVitals를 찾지 못해 로컬 플레이어를 알리지 못했습니다. " +
                             "HUD가 이 플레이어에 연결되지 않습니다.", this);
            return;
        }

        LocalPlayerVitals = _combatVitals;
        LocalPlayerCamera = _playerCamera;
        OnLocalPlayerVitalsChanged?.Invoke(LocalPlayerVitals);
    }


    /// <summary>
    /// 내가 알린 것이 아직 걸려 있으면 지운다.
    /// 자기 것인지 확인하는 이유는 이 콜백이 원격 플레이어에서도 오기 때문이다 -
    /// 확인 없이 지우면 원격 하나가 사라질 때 로컬 HUD까지 함께 떨어진다.
    /// </summary>
    private void ClearLocalPlayerIfMine()
    {
        // null끼리 같다고 판정해 남이 걸어둔 것을 지우는 일이 없도록, 내 참조가 실제로 있을 때만 견준다.
        if (_playerController != null && LocalPlayerController == _playerController)
        {
            LocalPlayerController = null;
            OnLocalPlayerControllerChanged?.Invoke(null);
        }

        if (LocalPlayerVitals != _combatVitals) return;

        LocalPlayerVitals = null;
        LocalPlayerCamera = null;
        OnLocalPlayerVitalsChanged?.Invoke(null);
    }

    #endregion


    #region Ally Player 알림

    /// <summary>
    /// 지금 이 클라이언트 화면에 같이 있는 아군(원격 플레이어)의 전투 상태. 아직 없거나 사라졌으면 null.
    /// LocalPlayerVitals와 같은 이유(런타임 스폰 참조 문제)로 한 곳에 모아 알린다.
    /// 2인 코옵 전제라 정적 프로퍼티 하나만 둔다 - 3인 이상이면 마지막 접속자만 남는다.
    /// </summary>
    public static PlayerCombatVitals AllyPlayerVitals { get; private set; }


    /// <summary>AllyPlayerVitals가 정해지거나 사라질 때 발행된다. 사라진 경우 인자는 null이다.</summary>
    public static event Action<PlayerCombatVitals> OnAllyPlayerVitalsChanged;


    /// <summary>원격 플레이어인 나를 "아군"으로 확정해 알린다.</summary>
    private void PublishAllyPlayer()
    {
        if (_combatVitals == null)
        {
            Debug.LogWarning($"[{gameObject.name}] PlayerCombatVitals를 찾지 못해 아군으로 알리지 못했습니다. " +
                             "아군 HUD가 이 플레이어에 연결되지 않습니다.", this);
            return;
        }

        AllyPlayerVitals = _combatVitals;
        OnAllyPlayerVitalsChanged?.Invoke(AllyPlayerVitals);
    }


    /// <summary>내가 알린 아군 통지가 아직 걸려 있으면 지운다. ClearLocalPlayerIfMine과 같은 이유로 자기 것인지 확인한다.</summary>
    private void ClearAllyIfMine()
    {
        if (AllyPlayerVitals != _combatVitals) return;

        AllyPlayerVitals = null;
        OnAllyPlayerVitalsChanged?.Invoke(null);
    }

    #endregion


    #region Authority

    /// <summary>지금 네트워크 세션(호스트 / 서버 / 클라이언트) 안에서 돌고 있는지.</summary>
    public static bool IsNetworkSessionActive => NetworkServer.active || NetworkClient.active;


    /// <summary>로컬 전용 컴포넌트를 한꺼번에 켜거나 끈다.</summary>
    /// <param name="isEnabled">켜면 true, 끄면 false.</param>
    private void SetLocalOnlyComponentsEnabled(bool isEnabled)
    {
        if (_inputHandler != null) _inputHandler.enabled = isEnabled;
        if (_cameraRig != null) _cameraRig.enabled = isEnabled;
        if (_lockOnSystem != null) _lockOnSystem.enabled = isEnabled;
        if (_playerCamera != null) _playerCamera.enabled = isEnabled;
        if (_studioListener != null) _studioListener.enabled = isEnabled;
    }

    #endregion


    #region Cache

    /// <summary>
    /// 인스펙터가 비어 있는 참조를 자식 계층에서 채운다.
    /// 조립 상태에 따라 꺼져 있을 수 있으므로 비활성 포함으로 탐색한다.
    /// </summary>
    private void CacheComponents()
    {
        if (_componentsCached) return;


        if (_inputHandler == null) _inputHandler = GetComponentInChildren<PlayerInputHandler>(true);
        if (_cameraRig == null) _cameraRig = GetComponentInChildren<CameraRig>(true);
        if (_playerController == null) _playerController = GetComponentInChildren<PlayerController>(true);
        if (_lockOnSystem == null) _lockOnSystem = GetComponentInChildren<LockOnSystem>(true);
        if (_playerCamera == null) _playerCamera = GetComponentInChildren<Camera>(true);
        if (_studioListener == null) _studioListener = GetComponentInChildren<StudioListener>(true);
        if (_combatVitals == null) _combatVitals = GetComponentInChildren<PlayerCombatVitals>(true);

        _componentsCached = true;

        WarnIfAnyMissing();
    }


    /// <summary>
    /// 못 찾은 참조를 한 줄로 모아 경고한다.
    /// 누락은 "원격에서도 켜져 있다"는 증상으로만 드러나 원인을 되짚기 어려우므로, 조립 시점에 알린다.
    /// </summary>
    private void WarnIfAnyMissing()
    {
        string missing = string.Empty;

        if (_inputHandler == null) missing += " PlayerInputHandler";
        if (_cameraRig == null) missing += " CameraRig";
        if (_lockOnSystem == null) missing += " LockOnSystem";
        if (_playerCamera == null) missing += " Camera";
        if (_studioListener == null) missing += " StudioListener";

        if (missing.Length == 0) return;

        Debug.LogWarning($"[{gameObject.name}] 로컬 전용 컴포넌트를 찾지 못했습니다:{missing}. " +
                         "이 컴포넌트는 NetworkIdentity와 같은 오브젝트(Player_Base 루트)에 붙여야 " +
                         "자식 계층 전체를 탐색합니다. 누락된 것은 원격 플레이어에서도 켜진 채로 남습니다.", this);
    }

    #endregion
}
