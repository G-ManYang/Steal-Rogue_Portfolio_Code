using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.InputSystem.LowLevel;

/// <summary>
/// 작성자 : 김형진
/// 마우스 커서의 잠금·표시를 한 곳에서 관리한다. 씬 오브젝트도 인스펙터 배선도 없이 스스로 붙는다
/// (UIInput과 같은 방식) - 로비처럼 PlayerInputHandler가 없는 씬에서도 똑같이 동작해야 하기 때문이다.
///
/// 최종 표시는 두 가지가 겹쳐서 정해진다.
///   1) 지금 화면의 커서 정책(Policy) - 게임플레이 중엔 Locked, UI가 열리면 Confined.
///      알려주는 쪽이 없는 씬(로비)은 기본값 Free로 둔다.
///   2) 마지막으로 만진 입력 장치가 마우스인지 패드인지 - 패드를 잡는 순간 커서가 사라져야 한다.
/// Locked가 아니면서 마지막 입력이 마우스일 때만 커서를 보여준다.
///
/// Cursor.visible / lockState를 여기서만 쓰는 이유:
/// 여러 곳이 각자 쓰면 마지막에 실행된 쪽이 이기는 경합이 된다. PlayerInputHandler도 직접 쓰지 않고
/// SetPolicy로 의사만 전달한다. (GraphicSettingsPanel의 "Mouse Cursor Visibility" 옵션은
/// 아직 직접 Cursor.visible을 쓰므로, 그쪽과는 겹칠 수 있다 - 상후님 파일이라 이번엔 두었다.)
/// </summary>
public static class UICursor
{
    /// <summary>화면이 커서를 어떻게 다룰지.</summary>
    public enum Policy
    {
        /// <summary>게임플레이 중. 화면 중앙에 잠그고 항상 숨긴다 - 시점 조작이 마우스 이동량을 쓰기 때문.</summary>
        Locked,
        /// <summary>UI 사용 중. 창 안에 가두되, 마지막 입력이 마우스일 때만 보여준다.</summary>
        Confined,
        /// <summary>잠금 없음(로비·컴포넌트 종료 등). 마지막 입력이 마우스일 때만 보여준다.</summary>
        Free,
    }

    // 스틱이 살짝 흔들리는 정도로는 장치를 바꾸지 않기 위한 최소 입력 세기.
    private const float ActuationThreshold = 0.15f;

    // Resources 아래에 두는 이유: 이 클래스는 씬 오브젝트가 없어 인스펙터로 텍스처를 받을 방법이 없다.
    private const string CursorTextureResourcePath = "mouseCuser";

    private static Policy _policy = Policy.Free;
    private static bool _lastInputWasPointer = true;


    /// <summary>지금 커서가 보이는 상태인지. 다른 시스템이 참고만 하도록 읽기 전용으로 연다.</summary>
    public static bool IsPointerVisible => _policy != Policy.Locked && _lastInputWasPointer;


    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.BeforeSceneLoad)]
    private static void Initialize()
    {
        // 도메인 리로드를 끈 환경에서는 정적 값과 구독이 이전 플레이의 것으로 남는다. 여기서 초기화한다.
        _policy = Policy.Free;
        _lastInputWasPointer = true;

        InputSystem.onEvent -= HandleInputEvent;
        InputSystem.onEvent += HandleInputEvent;

        ApplyCursorTexture();
        Apply();
    }


    /// <summary>화면 쪽에서 커서 정책을 알린다. PlayerInputHandler가 컨텍스트 전환 때 부른다.</summary>
    /// <param name="policy">적용할 정책.</param>
    public static void SetPolicy(Policy policy)
    {
        if (_policy == policy) return;

        _policy = policy;
        Apply();
    }


    /// <summary>
    /// 커서를 지금 숨긴다(마우스를 다시 움직이면 도로 나타난다). UI 창을 닫는 쪽이 부르면
    /// "닫자마자 커서가 사라지는" 동작이 된다.
    /// </summary>
    public static void HideUntilPointerMoves()
    {
        SetLastInputWasPointer(false);
    }


    #region Private

    /// <summary>
    /// 마지막으로 만진 장치가 마우스인지 패드인지 판별한다.
    /// 키보드는 판단에서 뺀다 - 마우스를 놓고 키보드만 눌렀다고 커서가 사라지면 오히려 불편하다.
    /// </summary>
    private static void HandleInputEvent(InputEventPtr eventPtr, InputDevice device)
    {
        if (!eventPtr.IsA<StateEvent>() && !eventPtr.IsA<DeltaStateEvent>()) return;

        bool isPointerDevice = device is Mouse || device is Pen;
        bool isPadDevice = device is Gamepad;
        if (!isPointerDevice && !isPadDevice) return;

        // 실제로 의미 있는 크기의 입력이 있었을 때만 전환한다 - 스틱 드리프트로 커서가 깜빡이는 것을 막는다.
        bool actuated = false;
        foreach (InputControl _ in eventPtr.EnumerateChangedControls(device, ActuationThreshold))
        {
            actuated = true;
            break;
        }

        if (!actuated) return;

        SetLastInputWasPointer(isPointerDevice);
    }


    private static void SetLastInputWasPointer(bool isPointer)
    {
        if (_lastInputWasPointer == isPointer) return;

        _lastInputWasPointer = isPointer;
        Apply();
    }


    private static void Apply()
    {
        Cursor.lockState = _policy switch
        {
            Policy.Locked => CursorLockMode.Locked,
            Policy.Confined => CursorLockMode.Confined,
            _ => CursorLockMode.None,
        };

        Cursor.visible = IsPointerVisible;
    }


    /// <summary>커스텀 커서 이미지를 적용한다. 리소스가 없으면 OS 기본 커서를 그대로 쓴다.</summary>
    private static void ApplyCursorTexture()
    {
        Texture2D texture = Resources.Load<Texture2D>(CursorTextureResourcePath);
        if (texture == null) return;

        Cursor.SetCursor(texture, Vector2.zero, CursorMode.Auto);
    }

    #endregion
}
