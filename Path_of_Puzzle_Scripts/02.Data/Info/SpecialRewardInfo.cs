
// 작성자 : 김형진
// 보상 카테고리 구분

/// <summary>
/// 보상 팝업에서 실제로 사용하는 보상 정보.
/// RewardData / BuffData 어느 쪽에서 왔든 이 형태로 통일합니다.
/// </summary>
public class SpecialRewardInfo
{
    public string element;

    // 원본 데이터 ID (적용 시 DataManager 조회용)
    public int dataId;

    // 카드 표시용
    public string name;
    public string rarity;

    // 설명
    public string desc;       
    public float value1;
    public float value2;

}