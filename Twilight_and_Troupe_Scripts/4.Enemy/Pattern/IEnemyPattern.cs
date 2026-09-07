/// <summary>
/// 작성자 : 김형진
/// 적의 구체적인 행동 규칙(전투 중 무엇을 어떻게 할지)을 정의하는 인터페이스.
/// 새로운 적 타입을 추가할 때는 EnemyController를 수정하지 않고 이 인터페이스의 새 구현체만 추가하면 된다.
///
/// 상태 전환의 소유권은 패턴과 컨트롤러가 나눠 갖는다. 정확한 규칙은 EnemyStateAuthority에 있고,
/// 요약하면 다음과 같다 - 이 표를 벗어난 요청은 에디터에서 경고로 잡힌다.
///
/// | 상태                            | 전환 판단 주체                                   |
/// |---------------------------------|--------------------------------------------------|
/// | Idle, Patrol, Investigate       | 컨트롤러 (어그로 수치). 패턴은 요청하지 않는다.  |
/// | Chase                           | 컨트롤러(어그로) + 패턴(전투 종료 후 복귀)       |
/// | Attack, Return                  | 패턴 전용                                        |
/// | Stagger, Dead                   | 외부(전투 시스템). 패턴은 통지만 받는다.         |
///
/// 그래서 패턴은 어그로 임계치를 직접 비교하지 않고, 컨트롤러가 정해준 CurrentState에 맞춰 행동만 한다.
/// 전투를 끝내고 평상시로 돌아갈 때는 Patrol/Idle을 고르지 말고 controller.ReleaseToAggroState()를 부른다.
/// </summary>
public interface IEnemyPattern
{
    /// <summary>
    /// 매 프레임 호출된다. 패턴은 이 안에서 거리/각도 등을 직접 판단해
    /// controller.RequestStateChange(), controller.MoveTo(), controller.PerformAttack() 등을 호출해 실행을 지시한다.
    /// </summary>
    void Tick(EnemyController controller);

    /// <summary>Stagger 상태에 진입했을 때 1회 호출 (외부 요인으로 강제 전이되므로 패턴이 판단할 필요 없이 통지만 받는다).</summary>
    void OnStaggered(EnemyController controller);
}