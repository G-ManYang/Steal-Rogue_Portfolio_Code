using System;
using System.Collections;
using System.Collections.Generic;
using UnityEngine;

// 작성자: 김형진

/// <summary>
/// 적 스포너 풀 클래스입니다. 적을 생성하고 관리하는 역할을 합니다.
/// </summary>
public class EnemySpawnerPool : MonoBehaviour
{
    public int id = 0;
    public EnemyData enemyData;
    public Transform enemysPoolTransform;
    public bool isEnemyAlive = false;
    public Dictionary<int, EnemyController> enemyPools = new Dictionary<int, EnemyController>();

    [Header("Event")]
    [SerializeField] public EnemyController enemyController;
    [SerializeField] private BattleController battleController;

    public event Action<EnemyController> OnEnemyGenerated;
    public event Action<EnemyGradeType> OnEnemyDead;

    public void GenerateEnemy(int id)
    {
        if (isEnemyAlive)
        {
            Util.LogWarning("이미 적이 존재합니다. 새로운 적을 생성할 수 없습니다.");
            return;
        }

        this.id = id;

        if (GameManager.Instance.dataManager.enemyInfo != null)
        {
            Util.Log("EnemyInfo가 존재합니다. 해당 정보를 사용하여 적을 생성합니다.");
            this.id = GameManager.Instance.dataManager.enemyInfo.id;

            InstantiateEnemy();
            enemyPools[this.id].EnemyAble(GameManager.Instance.dataManager.enemyInfo);
        }
        else
        {
            InstantiateEnemy();
            //enemyPools[this.id].EnemyAble(enemyData, GameManager.Instance.dataManager.runInfo);
        }

        // BattleController.StartBattle 호출
        battleController.StartBattle();
        OnEnemyGenerated?.Invoke(enemyController);
    }

    private void InstantiateEnemy()
    {
        enemyData = GameManager.Instance.dataManager.dicEnemyDatas[id];
        if (!enemyPools.ContainsKey(id))    //적이 없을 때만 프리팹 생성 
        {
            Util.Log($"적 프리팹 로드: EnemyPrefab/{enemyData.gradeType}/{enemyData.name}");

            var go = Instantiate(Resources.Load<GameObject>
                ($"EnemyPrefab/{enemyData.gradeType}/{enemyData.name}"), enemysPoolTransform);

            go.GetComponent<EnemyController>().enemyData = enemyData;
            enemyPools.Add(id, go.GetComponent<EnemyController>());
        }
        enemyController = enemyPools[id];
        isEnemyAlive = true;
    }

    public void EnemyDead()
    {
        if (!isEnemyAlive) return;
        Util.Log($"적 이름 : {enemyController.enemyData.name}이(가) 죽었습니다.");
        isEnemyAlive = false;
        var grade = enemyData.Grade;
        enemyData = null;
        enemyController = null;
        
        // 적이 죽었을 때 필요한 처리를 여기에 추가할 수 있습니다.
        //* 임시처리
        //FloorSystem.instance.UpFloor();

        OnEnemyDead?.Invoke(grade);

    }
}
