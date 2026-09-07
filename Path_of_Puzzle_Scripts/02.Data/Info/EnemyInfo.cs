// 작성자 김형진
using System.Collections.Generic;

// 현재 전투 중인 적 정보
public class EnemyInfo
{
    public int id;
    public float maxHp;
    public float currentHp;
    public float enemyAttack;
    public string enemyElementStr;

    public ElementType enemyElement => EnumParser.ToElement(enemyElementStr);

    public Dictionary<int, BuffInfo> buffInfos = new Dictionary<int, BuffInfo>();
    public Dictionary<int, DeBuffInfo> debuffInfos = new Dictionary<int, DeBuffInfo>();

    public void AddBuff(BuffInfo buffInfo)
    => buffInfos.Add(buffInfo.id,buffInfo);
    public void AddDeBuff(DeBuffInfo deBuffInfo)
    {
       debuffInfos.Add(deBuffInfo.id, deBuffInfo);
        Util.Log($"적에게 {deBuffInfo.name} 디버프가 걸렸습니다.");
    }
}
