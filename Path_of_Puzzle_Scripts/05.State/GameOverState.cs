
using System;

// 작성자: 김형진

public class GameOverState : IState
{
    public event Action OnRequestStartGameOver;

    // 상태 진입시 1회 실행
    public void Enter()
    {
        Util.Log("게임오버 스테이트 진입");
        OnRequestStartGameOver?.Invoke();

        Util.Log("게임 오버..");
    }

    // 이 상태에 있는 동안 매 프레임 실행
    public void Execute()
    {

    }

    // 상태 탈출시 1회 실행
    public void Exit()
    {
        Util.Log("게임오버 스테이트 종료");
    }
}
