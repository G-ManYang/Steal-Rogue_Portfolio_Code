/// <summary>
/// 작성자 : 김형진
/// 플레이어가 "실제로 수행한" 단발 행동(사건)의 종류. 입력이 들어온 것이 아니라 행동이 성립한 순간을 가리킨다.
/// (예: 공중에서 구르기 입력이 와도 실제로 구르지 않았다면 발행되지 않는다.)
/// PlayerController가 행동 성립 시점에 OnPlayerAction 이벤트로 "한 번" 발행하고,
/// 어그로 시스템 등 여러 구독자가 이를 받아 반응한다.
/// (달리기/질주처럼 "지속되는 상태"는 사건이 아니므로 여기 넣지 않고 PlayerStateType으로 분리한다.)
/// </summary>
public enum PlayerActionType
{
    LightAttack, // 약공
    HeavyAttack, // 강공
    Roll,        // 구르기
}