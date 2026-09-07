using System;
using UnityEngine;

// 작성자: 김형진

public class PuzzleState : IState
{
    // 구독자: TurnController.HandleRequestStartTurn
    // 진입 시 플레이어 턴 시작 요청
    public event Action OnPuzzleStarted;
    public event Action OnPuzzleEnd;
    bool isFirstTurn = true;

    public void Enter()
    {
        Util.Log("퍼즐 스테이트 진입");
        // * 퍼즐 스테이트에서 몬스터 생성
        //EnemySpawnerPool spawnerPool = GameObject.FindFirstObjectByType<EnemySpawnerPool>();
        //spawnerPool.GenerateEnemy(2000);

        // 첫턴 자동 호출 방지 (중복 턴 실행 방지)
        if (!isFirstTurn)
        {
            OnPuzzleStarted?.Invoke();
        }
        else
        {
            isFirstTurn = false;
        }
    }

    // 퍼즐 입력은 ChainController, 턴 타이머는 TurnSystem이 처리
    public void Execute() { }

    public void Exit()
    {
        OnPuzzleEnd?.Invoke();
        Util.Log("퍼즐 스테이트 종료");
    }
}
