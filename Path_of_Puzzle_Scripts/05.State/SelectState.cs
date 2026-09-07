
using System;

// 작성자: 김형진

public class SelectState : IState
{
    public event Action OnRequestStartSelect;
    // 상태 진입시 1회 실행
    public void Enter()
    {
        Util.Log("셀렉트 스테이트 진입");
        OnRequestStartSelect?.Invoke();
    }

    // 이 상태에 있는 동안 매 프레임 실행
    public void Execute()
    {

    }

    // 상태 탈출시 1회 실행
    public void Exit()
    {
        Util.Log("셀렉트 스테이트 종료");

        //// *임시 위치
        //if (GameManager.Instance.dataManager.dicFloorDatas[GameManager.Instance.dataManager.runInfo.currentFloor].grade == EnemyGradeType.Boss)
        //{
        //    GameManager.Instance.ClearRun();
        //}
        //else
        //{
        //    FloorSystem.instance.UpFloor();
        //}
    }
}
