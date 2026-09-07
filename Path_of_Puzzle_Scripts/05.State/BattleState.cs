//작성자: 김형진

using System;
using System.Diagnostics;


public class BattleState : IState
{
    // 구독자: BattleController.HandleBattleStart
    // 진입 시 전투 코루틴(BattleRoutine) 실행 요청
    public event Action OnRequestStartBattle;

    public void Enter()
    {
        Util.Log("배틀 스테이트 진입");
        OnRequestStartBattle?.Invoke();
    }

    // 전투는 코루틴 기반으로 진행되므로 프레임 단위 처리 없음
    public void Execute() { }

    public void Exit()
    {
        Util.Log("배틀 스테이트 종료");
    }
}
