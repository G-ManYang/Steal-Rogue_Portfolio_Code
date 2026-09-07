//작성자: 김형진

public class RuneInfo
{
    public int id;
    public string name;
    public float currentGauge; // 현재 스킬 게이지량, 런 진행 중 변하는 값
    public GradeItem gradeItem; //룬 데이터에 위치, 런 진행 중 변하는 값인 gradeItem을 RuneInfo로 옮김

    public int equipSlotIndex;  // 장착된 슬롯 인덱스, -1이면 미장착 상태

    public RuneInfo(int id, string name, float currentGauge,GradeItem gradeItem)
    {
        this.id = id;
        this.name = name;
        this.currentGauge = currentGauge;
        this.gradeItem = gradeItem;
        this.equipSlotIndex = -1; // 기본값은 미장착 상태
    }

    public void GetGauge(float amount)
    {
        currentGauge += amount;
    }
}
