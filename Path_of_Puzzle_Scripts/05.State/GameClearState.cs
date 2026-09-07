using System;

// 작성자: 김형진

public class GameClearState : IState
{

    public event Action OnRequestStartGameClear;

    // 상태 진입시 1회 실행
    public void Enter()
    {
        Util.Log("게임 클리어 스테이트 진입");
        OnRequestStartGameClear?.Invoke();

        Util.Log("게임 클리어..");
    }

    // 이 상태에 있는 동안 매 프레임 실행
    public void Execute()
    {

    }

    // 상태 탈출시 1회 실행
    public void Exit()
    {

    }
}
