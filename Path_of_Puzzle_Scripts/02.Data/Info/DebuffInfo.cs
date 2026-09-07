using Newtonsoft.Json; // 네임스페이스 추가 필요

// 작성자 김형진
public class DeBuffInfo
{
    public int id;
    public string name;
    public string k_name;
    public int turnValue;

    // get-only 속성 대신 일반 속성으로 변경하여 JSON에서 직접 읽고 쓰기 가능하도록 수정
    public string desc { get; set; }

    public bool canOverlap;
    public float value;

    // JSON 저장/불러오기에 포함되도록 어트리뷰트 추가
    [JsonProperty]
    private string _descFormat;

    public DeBuffInfo()
    {
    }

    public DeBuffInfo(DeBuffData data, GradeItem runeGrade)
    {
        id = data.id;
        name = data.name;
        k_name = data.k_name;
        _descFormat = data.desc; // 포맷 문자열 내부 저장
        canOverlap = data.canOverlap;
        value = data.value;
        turnValue = (int)runeGrade.value1;

        // 객체 생성 시점에 desc 텍스트 완성하여 할당
        desc = string.Format(_descFormat, value, turnValue);
    }
}