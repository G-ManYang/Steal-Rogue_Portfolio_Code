using System.Collections.Generic;
using Newtonsoft.Json;

//작성자: 김형진

public class RuneData
{
    public int id;
    public string name;
    public string k_name;
    public string elementType;
    public string skillType;
    public string desc;
    public List<GradeItem> Grade;

    public ElementType Element => EnumParser.ToElement(elementType);
    public SkillType Skill => EnumParser.ToSkillType(skillType);

    public RuneData() { }
}

/// <summary>
/// GradeItem은 룬의 등급별 효과를 나타내는 클래스입니다.
/// </summary>
/// value1, value2는 룬 효과에 따라 다르게 사용됩니다. 
/// 예를 들어, 공격력 증가 룬의 경우 value1은 공격력 증가량을 나타내고, 
/// 방어력 증가 룬의 경우 value1은 방어력 증가량을 나타낼 수 있습니다. 
/// maxGauge는 해당 등급에서 최대 게이지량을 나타냅니다.
public class GradeItem
{
    public string rarityType;   // "Common","Rare", "Epic", "Legendary"
    public float value1;   
    public float value2;
    public float maxGauge;

    public RarityType Rarity => EnumParser.ToRuneRarity(rarityType);
    GradeItem() { }
}
