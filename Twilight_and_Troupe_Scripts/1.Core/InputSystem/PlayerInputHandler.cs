using System;
using UnityEngine;
using UnityEngine.InputSystem;

/// <summary>
/// 작성자 : 김형진
/// 게임패드 입력을 읽어 이벤트로 발행하는 핸들러.
/// PlayerController는 이 클래스의 이벤트를 구독하기만 하며, 서로 직접 참조하지 않는다(느슨한 결합).
///
/// InputContext로 입력을 게이팅한다. Gameplay가 아닐 때(UI/Cutscene)는 게임플레이 입력 이벤트를
/// 발행하지 않으므로, 상점·메뉴 사용 중에는 캐릭터 행동과 어그로 발생이 함께 멈춘다.
/// UI 시스템은 상점/메뉴를 열고 닫을 때 SetContext()로 컨텍스트를 전환한다.
/// </summary>
public class PlayerInputHandler : MonoBehaviour
{
    [Tooltip("게임플레이 중 마우스 커서를 화면 중앙에 가두고 숨긴다. " +
             "끄면 커서가 자유롭게 움직인다 - 에디터에서 인스펙터를 만지며 디버깅할 때 유용하다.")]
    [SerializeField] private bool _lockCursorInGameplay = true;

    private PlayerControls _controls;

    /// <summary>현재 입력 컨텍스트. 기본은 Gameplay.</summary>
    public InputContext Context { get; private set; } = InputContext.Gameplay;

    /// <summary>게임플레이 입력을 받아들이는 상태인지.</summary>
    private bool IsGameplay => Context == InputContext.Gameplay;

    // ===== 이동/시점 =====
    public event Action<Vector2> OnMove;
    public event Action<Vector2> OnLook;
    public event Action<bool> OnSprint; // true: 시작, false: 종료

    // ===== 액션(버튼) =====
    public event Action OnJump;
    public event Action OnDodge;    // B를 짧게 Tap했을 때만 발행 (구르기)
    public event Action<bool> OnRun; // B를 Hold 임계값 이상 누르고 있으면 true, 떼면 false (Run)
    public event Action OnLightAttack;
    public event Action OnHeavyAttack;
    public event Action OnWeaponSkill;
    public event Action OnPlayerSkill;
    public event Action OnUseConsumable;
    public event Action OnInteract;
    public event Action OnLockOn;
    public event Action OnSwitchWeapon;
    public event Action OnUseItem;
    public event Action OnNextItem;
    public event Action OnPreviousItem;

    /// <summary>
    /// 메뉴 열기/닫기 버튼(게임패드 Start / 키보드 Esc). IsGameplay로 게이팅하지 않는다 -
    /// 이 버튼 자체가 Gameplay/UI 컨텍스트를 오가며 여닫는 역할이라, 다른 버튼처럼 게이팅하면
    /// 메뉴가 열려 UI 컨텍스트로 바뀐 뒤에는 같은 버튼으로 다시 닫을 수 없게 된다.
    /// </summary>
    public event Action OnMenu;

    // Guard는 누르고 있는 동안 유지되는 상태라 시작/종료를 같이 알려준다.
    public event Action<bool> OnGuard;

    // (기존의 IsLockOn 토글 상태는 LockOnSystem으로 이관했다 - 타깃 사망/거리 초과로 시스템이
    //  강제 해제할 때 입력 쪽 상태와 실제 상태가 어긋나는 문제 때문. 이 클래스는 이제 버튼 눌림만 발행한다.
    //  락온 여부가 필요하면 LockOnSystem.IsLockedOn을 참조할 것.)

    [Header("Dodge / Run Hold")]
    [SerializeField] private float _runHoldThreshold = 0.2f; // 이 시간 이상 누르고 있으면 Tap이 아니라 Run으로 판정

    private bool _isDodgeButtonHeld;
    private float _dodgeButtonHeldTime;
    private bool _hasTransitionedToRun;

    private void Awake()
    {
        _controls = new PlayerControls();
    }

    /// <summary>
    /// 입력 컨텍스트를 전환한다 (UI 시스템 등이 상점/메뉴 열고 닫을 때 호출).
    /// Gameplay에서 벗어날 때는 눌려있던 연속 입력(Sprint/Run/Guard 등)이 켜진 채로 남지 않도록 정리한다.
    /// </summary>
    public void SetContext(InputContext context)
    {
        if (Context == context) return;
        Context = context;

        if (!IsGameplay)
        {
            // UI/컷신 진입 시: 눌림 유지형 입력들이 켜진 상태로 고착되지 않게 종료 신호를 보낸다.
            CancelHeldInputs();
        }

        ApplyCursorState();
    }


    /// <summary>
    /// 현재 컨텍스트에 맞는 마우스 커서 상태를 적용한다.
    ///
    ///   Gameplay / Cutscene  화면 중앙에 잠그고 숨긴다. 시점 조작이 마우스 이동량을 쓰므로,
    ///                        잠그지 않으면 커서가 화면 밖으로 나가 다른 창을 클릭하면서 조작이 끊긴다.
    ///   UI                   커서를 보이되 창 안에 가둔다(Confined). 메뉴는 클릭해야 하지만
    ///                        커서가 게임 화면을 벗어나는 것은 여전히 막아야 한다.
    ///
    /// 에디터에서는 Esc를 누르면 잠금이 풀린다(Unity 기본 동작). 인스펙터를 만져야 할 때 그렇게 빠져나오고,
    /// 게임 화면을 다시 클릭하면 OnApplicationFocus가 잠금을 되돌린다.
    ///
    /// 실제로 Cursor를 건드리는 것은 UICursor다 - 여기서는 "이 화면이 포인터를 쓰는 상황인가"만 알린다.
    /// 커서를 만지는 곳이 둘 이상이면 마지막에 실행된 쪽이 이기는 경합이 되고, 패드 입력으로 커서를
    /// 숨기는 판단은 이 클래스가 알 수 없는 정보(마지막으로 만진 장치)까지 필요하기 때문이다.
    /// </summary>
    private void ApplyCursorState()
    {
        if (!_lockCursorInGameplay)
        {
            UICursor.SetPolicy(UICursor.Policy.Free);
            return;
        }

        UICursor.SetPolicy(Context == InputContext.UI ? UICursor.Policy.Confined : UICursor.Policy.Locked);
    }


    /// <summary>
    /// 창 포커스가 돌아왔을 때 커서 잠금을 다시 건다.
    ///
    /// 다른 창을 클릭하면 OS가 포커스를 가져가면서 Unity의 커서 잠금이 풀린다. 돌아와도 자동으로
    /// 복구되지 않아 커서가 화면 위에 남고, 그 상태로 시점을 돌리면 커서가 화면 밖으로 빠져나가
    /// 다시 다른 창을 클릭하게 된다 - 한 번 풀리면 계속 끊기는 원인이 이것이다.
    /// </summary>
    /// <param name="hasFocus">true면 이 애플리케이션이 포커스를 얻은 것.</param>
    private void OnApplicationFocus(bool hasFocus)
    {
        if (!hasFocus) return;

        ApplyCursorState();
    }

    /// <summary>눌림 유지형(Sprint/Run/Guard) 입력을 강제로 종료 처리한다.</summary>
    private void CancelHeldInputs()
    {
        if (_hasTransitionedToRun)
        {
            _hasTransitionedToRun = false;
            OnRun?.Invoke(false);
        }
        _isDodgeButtonHeld = false;

        OnSprint?.Invoke(false);
        OnGuard?.Invoke(false);
        OnMove?.Invoke(Vector2.zero);
    }

    private void OnEnable()
    {
        _controls.Player.Enable();
        // Move는 Player와 별개 맵이다 - 메뉴가 열려 Player 맵이 꺼져도 이동은 계속돼야 하기 때문에 분리해뒀다.
        _controls.Move.Enable();
        ApplyCursorState();

        // ---- Move / Look ----
        _controls.Move.Move.performed += HandleMove;
        _controls.Move.Move.canceled += HandleMove;

        _controls.Player.Look.performed += HandleLook;
        _controls.Player.Look.canceled += HandleLook;

        // ---- Sprint (Hold) ----
        _controls.Player.Sprint.started += HandleSprintStarted;
        _controls.Player.Sprint.canceled += HandleSprintCanceled;

        // ---- 단발성 버튼 액션 ----
        _controls.Player.Jump.performed += HandleJump;
        _controls.Player.LightAttack.performed += HandleLightAttack;
        _controls.Player.HeavyAttack.performed += HandleHeavyAttack;
        _controls.Player.WeaponSkill.performed += HandleWeaponSkill;
        _controls.Player.PlayerSkill.performed += HandlePlayerSkill;
        _controls.Player.UseConsumable.performed += HandleUseConsumable;
        _controls.Player.Interact.performed += HandleInteract;
        _controls.Player.SwitchWeapon.performed += HandleSwitchWeapon;
        _controls.Player.UseItem.performed += HandleUseItem;
        _controls.Player.NextItem.performed += HandleNextItem;
        _controls.Player.PreviousItem.performed += HandlePreviousItem;

        // ---- Menu (IsGameplay 게이팅 없음 - OnMenu 선언부 주석 참고) ----
        _controls.Player.Menu.performed += HandleMenu;

        // ---- Dodge(Tap) / Run(Hold) - 같은 물리 키(B)를 시간 기준으로 분기 ----
        _controls.Player.Dodge.started += HandleDodgeButtonStarted;
        _controls.Player.Dodge.canceled += HandleDodgeButtonCanceled;

        // ---- LockOn (버튼 눌림만 발행 - 토글/타깃 상태는 LockOnSystem 소유) ----
        _controls.Player.LockOn.performed += HandleLockOn;

        // ---- Guard (누르는 동안 유지) ----
        _controls.Player.Guard.started += HandleGuardStarted;
        _controls.Player.Guard.canceled += HandleGuardCanceled;
    }

    private void OnDisable()
    {
        // ---- Move / Look ----
        _controls.Move.Move.performed -= HandleMove;
        _controls.Move.Move.canceled -= HandleMove;

        _controls.Player.Look.performed -= HandleLook;
        _controls.Player.Look.canceled -= HandleLook;

        // ---- Sprint ----
        _controls.Player.Sprint.started -= HandleSprintStarted;
        _controls.Player.Sprint.canceled -= HandleSprintCanceled;

        // ---- 단발성 액션 ----
        _controls.Player.Jump.performed -= HandleJump;
        _controls.Player.LightAttack.performed -= HandleLightAttack;
        _controls.Player.HeavyAttack.performed -= HandleHeavyAttack;
        _controls.Player.WeaponSkill.performed -= HandleWeaponSkill;
        _controls.Player.PlayerSkill.performed -= HandlePlayerSkill;
        _controls.Player.UseConsumable.performed -= HandleUseConsumable;
        _controls.Player.Interact.performed -= HandleInteract;
        _controls.Player.SwitchWeapon.performed -= HandleSwitchWeapon;
        _controls.Player.UseItem.performed -= HandleUseItem;
        _controls.Player.NextItem.performed -= HandleNextItem;
        _controls.Player.PreviousItem.performed -= HandlePreviousItem;

        // ---- Menu ----
        _controls.Player.Menu.performed -= HandleMenu;

        // ---- LockOn ----
        _controls.Player.LockOn.performed -= HandleLockOn;

        // ---- Dodge / Run ----
        _controls.Player.Dodge.started -= HandleDodgeButtonStarted;
        _controls.Player.Dodge.canceled -= HandleDodgeButtonCanceled;

        // ---- Guard ----
        _controls.Player.Guard.started -= HandleGuardStarted;
        _controls.Player.Guard.canceled -= HandleGuardCanceled;

        _controls.Player.Disable();
        _controls.Move.Disable();

        // 커서 잠금은 반드시 풀고 나간다. 안 풀면 이 컴포넌트가 꺼진 뒤(씬 전환, 사망 처리,
        // 네트워크 원격 인스턴스 등)에도 커서가 잠긴 채 남아 조작할 방법이 없어진다.
        UICursor.SetPolicy(UICursor.Policy.Free);
    }

    private void Update()
    {
        // B 버튼을 누르고 있는 동안 시간을 누적해, 임계값을 넘는 순간 Run으로 전환한다.
        if (!_isDodgeButtonHeld) return;

        _dodgeButtonHeldTime += Time.deltaTime;

        if (!_hasTransitionedToRun && _dodgeButtonHeldTime >= _runHoldThreshold)
        {
            _hasTransitionedToRun = true;
            OnRun?.Invoke(true);
        }
    }

    // ===== 입력 핸들러 (게임플레이 컨텍스트가 아니면 발행하지 않음) =====

    private void HandleMove(InputAction.CallbackContext ctx)
    {
        //if (!IsGameplay) return;
        OnMove?.Invoke(ctx.ReadValue<Vector2>());
    }

    private void HandleLook(InputAction.CallbackContext ctx)
    {
        if (!IsGameplay) return;
        OnLook?.Invoke(ctx.ReadValue<Vector2>());
    }

    private void HandleSprintStarted(InputAction.CallbackContext ctx)
    {
        if (!IsGameplay) return;
        OnSprint?.Invoke(true);
    }

    private void HandleSprintCanceled(InputAction.CallbackContext ctx)
    {
        if (!IsGameplay) return;
        OnSprint?.Invoke(false);
    }

    private void HandleJump(InputAction.CallbackContext ctx)
    {
        if (!IsGameplay) return;
        OnJump?.Invoke();
    }

    private void HandleLightAttack(InputAction.CallbackContext ctx)
    {
        if (!IsGameplay) return;
        OnLightAttack?.Invoke();
    }

    private void HandleHeavyAttack(InputAction.CallbackContext ctx)
    {
        if (!IsGameplay) return;
        OnHeavyAttack?.Invoke();
    }

    private void HandleWeaponSkill(InputAction.CallbackContext ctx)
    {
        if (!IsGameplay) return;
        OnWeaponSkill?.Invoke();
    }

    private void HandlePlayerSkill(InputAction.CallbackContext ctx)
    {
        if (!IsGameplay) return;
        OnPlayerSkill?.Invoke();
    }

    private void HandleUseConsumable(InputAction.CallbackContext ctx)
    {
        if (!IsGameplay) return;
        OnUseConsumable?.Invoke();
    }

    private void HandleInteract(InputAction.CallbackContext ctx)
    {
        if (!IsGameplay) return;
        OnInteract?.Invoke();
    }

    private void HandleMenu(InputAction.CallbackContext ctx)
    {
        OnMenu?.Invoke();
    }

    private void HandleSwitchWeapon(InputAction.CallbackContext ctx)
    {
        if (!IsGameplay) return;
        OnSwitchWeapon?.Invoke();
    }

    private void HandleUseItem(InputAction.CallbackContext ctx)
    {
        if (!IsGameplay) return;
        OnUseItem?.Invoke();
    }

    private void HandleNextItem(InputAction.CallbackContext ctx)
    {
        if (!IsGameplay) return;
        OnNextItem?.Invoke();
    }

    private void HandlePreviousItem(InputAction.CallbackContext ctx)
    {
        if (!IsGameplay) return;
        OnPreviousItem?.Invoke();
    }

    private void HandleGuardStarted(InputAction.CallbackContext ctx)
    {
        if (!IsGameplay) return;
        OnGuard?.Invoke(true);
    }

    private void HandleGuardCanceled(InputAction.CallbackContext ctx)
    {
        if (!IsGameplay) return;
        OnGuard?.Invoke(false);
    }

    private void HandleDodgeButtonStarted(InputAction.CallbackContext ctx)
    {
        if (!IsGameplay) return;
        _isDodgeButtonHeld = true;
        _dodgeButtonHeldTime = 0f;
        _hasTransitionedToRun = false;
    }

    private void HandleDodgeButtonCanceled(InputAction.CallbackContext ctx)
    {
        if (!_isDodgeButtonHeld) return; // 게이팅 중 시작이 무시됐다면 종료도 무시.
        _isDodgeButtonHeld = false;

        if (_hasTransitionedToRun)
        {
            // Hold 임계값을 넘겨 Run으로 전환된 상태였다면, 뗄 때 Run 종료만 알린다 (Dodge는 발행하지 않음).
            OnRun?.Invoke(false);
        }
        else
        {
            // 임계값을 넘기지 못하고 뗐다면 Tap으로 판정해 Dodge를 발행한다.
            OnDodge?.Invoke();
        }
    }

    private void HandleLockOn(InputAction.CallbackContext ctx)
    {
        if (!IsGameplay) return;
        OnLockOn?.Invoke(); // 토글/타깃 관리는 LockOnSystem이 담당 - 여기서는 버튼 눌림만 알린다.
    }
}