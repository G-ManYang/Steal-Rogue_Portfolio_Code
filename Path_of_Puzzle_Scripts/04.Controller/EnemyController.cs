
using System;
using UnityEngine;

//작성자: 김형진
[RequireComponent(typeof(EnemyActor))]
public class EnemyController : MonoBehaviour
{
    public EnemyData enemyData;
    public EnemyInfo enemyInfo = null;

    public int id => enemyData.id;
    public string EnemyName => enemyData.name;
    public float EnemyAttack => enemyInfo.enemyAttack;
    public ElementType EnemyElement => EnumParser.ToElement(enemyData.elementType);

    private EnemyActor _enemyActor;
    private EnemySpawnerPool _pool;

    public float hp => enemyInfo != null ? enemyInfo.currentHp : 0f;

    private void Awake()
    {
        _pool = GetComponentInParent<EnemySpawnerPool>();
        _enemyActor = GetComponent<EnemyActor>();
    }


    //public void EnemyAble(EnemyData enemyData, RunInfo runInfo)
    //{
    //    enemyInfo = new EnemyInfo();
    //    this.enemyData = enemyData;

    //    enemyInfo.id = enemyData.id;
    //    enemyInfo.maxHp = BalanceFormula.CalculateEnemyHp(enemyData, runInfo.currentFloor);
    //    enemyInfo.currentHp = enemyInfo.maxHp;
    //    enemyInfo.enemyAttack = BalanceFormula.CalculateEnemyAtk(enemyData, runInfo.currentFloor);
    //    enemyInfo.enemyElementStr = enemyData.elementType;

    //    if (_pool.enemyPools.ContainsKey(enemyData.id))
    //    {
    //        _enemyActor.SwapAnimationClips(this.enemyData);
    //    }
    //    gameObject.SetActive(true);
    //    SaveEnemyInfo();
    //}

    public void EnemyAble(EnemyInfo enemyInfo)
    {
        this.enemyData = GameManager.Instance.dataManager.dicEnemyDatas[enemyInfo.id];
        Util.Log($"enemyInfo 정보 {enemyInfo.id}, {enemyInfo.currentHp}");
        this.enemyInfo = enemyInfo;

        if (_pool.enemyPools.ContainsKey(enemyData.id))
        {
            _enemyActor.SwapAnimationClips(this.enemyData);
        }
        gameObject.SetActive(true);
        SaveEnemyInfo();
    }

    public void EnemyAttacking(float attackMag)
    {
        _enemyActor.SetEnemyState(EnemyState.Attack, attackMag);
    }

    public void EnemyDamaged(float damage)
    {
        enemyInfo.currentHp -= damage;

        Util.Log($"적에게 {damage}만큼 피해를 입혔습니다. 남은 적 체력: {enemyInfo.currentHp}");
        if (enemyInfo.currentHp <= 0)
        {
            enemyInfo.currentHp = 0;
            Util.Log("적이 사망애니메이션 실행.");
            _enemyActor.SetEnemyState(EnemyState.Die);
            return;
        }
        _enemyActor.SetEnemyState(EnemyState.GetHit);
        SaveEnemyInfo();
    }

    public void EnemyHeal(float healAmount)
    {
        enemyInfo.currentHp += healAmount;
        if (enemyInfo.currentHp > enemyInfo.maxHp)
            enemyInfo.currentHp = enemyInfo.maxHp;
    }

    public void EnemyDead()
    {
        Util.Log("적이 사망했습니다.");
        gameObject.SetActive(false);
        SaveEnemyInfo();
        _pool.EnemyDead();

        enemyInfo = null;

        //GameManager.Instance.EndRun();
    }

    private void SaveEnemyInfo()
    {
        if (enemyInfo != null)
        {
            GameManager.Instance.dataManager.SetEnemyInfo(enemyInfo);
        }
    }
}
