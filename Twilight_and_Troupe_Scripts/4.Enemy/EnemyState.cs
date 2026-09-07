/// <summary>
/// 작성자 : 김형진
/// 적의 거시적 행동 상태. EnemyController가 보유하며, IEnemyPattern 구현체들이 참조한다.
/// </summary>
public enum EnemyState
{
    Idle,
    Patrol,
    Investigate, // 어그로 30~70: 플레이어가 마지막으로 행동한 위치로 가서 두리번거리며 조사
    Chase,       // 어그로 70~100: 플레이어를 직접 추격
    Return,
    Attack,
    Stagger,
    Dead
}