
// 작성자 : 김형진
// 보상 카테고리 구분
public enum RewardCategory
{
    Status, // 스탯 영구 증가
    Heal,   // 즉시 체력 회복
    Buff    // 턴제 버프
}

/// <summary>
/// 보상 팝업에서 실제로 사용하는 보상 정보.
/// RewardData / BuffData 어느 쪽에서 왔든 이 형태로 통일합니다.
/// </summary>
public class RewardInfo
{
    public RewardCategory category;

    // 원본 데이터 ID (적용 시 DataManager 조회용)
    public int dataId;

    // 카드 표시용
    public string name;
    public string grade;
    public string desc;       // string.Format 완료된 최종 설명

    // Status / Heal 적용값
    public float value;

    // Buff 적용값
    public float value1;
    public int turnValue;
}