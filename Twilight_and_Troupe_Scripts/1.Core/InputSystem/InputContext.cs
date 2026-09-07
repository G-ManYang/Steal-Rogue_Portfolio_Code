/// <summary>
/// 작성자 : 김형진
/// 입력 컨텍스트. 현재 어떤 입력을 받아들일지 결정한다.
/// Gameplay가 아닐 때는 PlayerInputHandler가 게임플레이용 입력 이벤트를 발행하지 않아,
/// 캐릭터 행동과 어그로 발생이 자연스럽게 함께 멈춘다.
/// </summary>
public enum InputContext
{
    Gameplay, // 정상 플레이: 이동/공격/구르기 등 모든 게임플레이 입력 허용
    UI,       // 상점/메뉴 등 UI 사용 중: 게임플레이 입력 차단 (UI 탐색은 별도 처리)
    Cutscene, // 컷신: 모든 게임플레이 입력 차단
}