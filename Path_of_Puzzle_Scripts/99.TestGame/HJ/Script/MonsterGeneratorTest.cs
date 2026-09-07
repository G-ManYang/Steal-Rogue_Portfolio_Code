using System.Collections;
using System.Collections.Generic;
using UnityEngine;

// 작성자: 김형진
public class MonsterGeneratorTest : MonoBehaviour
{
    public int id = 2000;
    public ButtonSystem buttonSystem;
    public EnemyData enemy;
    public GameObject preEnemy;

    public EnemySpawnerPool enemySpawnerPool;
    private void Start()
    {
        //buttonSystem.OnClickButton(() => { enemySpawnerPool.GenerateEnemy(id); });
        //// 임의 아이디 적용
        //enemySpawnerPool.GenerateEnemy(id);

    }

    //    private void Update()
    //    {
    //        if (Input.GetKeyDown(KeyCode.Space))
    //        {
    //            enemySpawnerPool.enemyController?.EnemyDamaged(50);
    //        }
    //    }
}
