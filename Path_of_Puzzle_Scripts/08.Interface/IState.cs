//작성자: 김형진
public interface IState
{
    // 상태 진입시 1회 실행
    void Enter();

    // 이 상태에 있는 동안 매 프레임 실행
    void Execute();
    
    // 상태 탈출시 1회 실행
    void Exit();
}
