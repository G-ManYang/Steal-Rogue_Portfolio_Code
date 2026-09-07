/// <summary>
/// 작성자 : 김형진
/// UI 액션맵(PlayerControls.UI) 하나를 프로젝트 전체가 공유해 쓰기 위한 진입점.
///
/// 이게 필요한 이유:
/// UI에서 Cancel(B/Q)·Out(Start/Esc)을 읽어야 하는 곳이 여럿인데(로비 팝업들, 설정창 탭 버튼들),
/// 각자 new PlayerControls()를 만들면 컴포넌트 수만큼 액션 에셋 사본이 생기고 Enable 상태도 따로 논다.
/// 인스펙터에 InputActionReference를 하나씩 꽂는 방법도 있지만, 같은 참조를 수십 군데 손으로 배선해야 하고
/// 한 칸만 비어도 조용히 동작하지 않는다.
///
/// PlayerInputHandler를 대신 쓰지 않는 이유:
/// 그쪽은 Player/Move 액션맵을 켜고 커서 잠금까지 관리한다 - 플레이어가 없는 로비 씬에 얹으면
/// 게임플레이 입력이 켜지고 마우스 커서가 잠긴다. UI 입력만 필요한 곳에는 맞지 않는다.
/// </summary>
public static class UIInput
{
    private static PlayerControls _controls;

    /// <summary>UI 액션들(Navigate/Submit/Cancel/Out 등). 처음 접근할 때 만들어지고 곧바로 활성화된다.</summary>
    public static PlayerControls.UIActions Actions
    {
        get
        {
            if (_controls == null)
            {
                _controls = new PlayerControls();
                _controls.UI.Enable();
            }

            return _controls.UI;
        }
    }
}
