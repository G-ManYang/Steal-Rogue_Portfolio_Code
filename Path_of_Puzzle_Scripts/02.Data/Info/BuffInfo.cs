// 작성자 김형진
using System.Collections.Generic;

public class BuffInfo
{
    public int id;
    public string name;
    public string k_name;
    public int turnValue;
    public string buffTypeStr;
    public string desc;
    public float value1;
    public string rewardTypeStr;

    public BuffInfo() { }

    public BuffInfo(BuffData data, BuffGradeItem buffGradeItem)
    {
        id = data.id;
        name = data.name;
        k_name = data.k_name;
        buffTypeStr = data.buffTypeStr;

        desc = string.Format(buffGradeItem.desc, turnValue, value1);
        value1 = buffGradeItem.value1;
        rewardTypeStr = buffGradeItem.rewardTypeStr;
        turnValue = buffGradeItem.turnValue;
    }
}

