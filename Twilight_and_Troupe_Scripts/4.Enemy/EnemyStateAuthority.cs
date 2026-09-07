/// <summary>
/// 작성자 : 김형진
/// EnemyState를 '일반'과 '전투'로 나누고, 각 상태의 전환을 누가 주관하는지 정하는 정책 표.
///
/// 적의 상태머신은 EnemyController와 IEnemyPattern 두 곳에 나뉘어 있다. 이 사실 자체는 의도된
/// 설계지만, 어느 상태를 누가 소유하는지가 코드 어디에도 적혀 있지 않아 패턴 구현체마다 규약이
/// 제각각이 되는 문제가 있었다. 그 규칙을 한 곳에 모아 코드로 만든 것이 이 클래스다.
///
///   일반  Idle / Patrol / Investigate      컨트롤러가 어그로 수치로 전환
///     |   aggro >= AggroChaseThreshold  -> 전투 개시
///     v
///   전투  Chase / Attack                   패턴이 전환을 주관, 컨트롤러는 손을 뗀다
///     |   aggro <  AggroApproachThreshold -> 컨트롤러가 회수
///     |   활동(Leash) 범위 이탈           -> 컨트롤러가 복귀로 보낸다
///     v
///   복귀  Return                           컨트롤러가 전담. 패턴 Tick은 이 동안 돌지 않는다
///     |   스폰 도착 -> 어그로 초기화 후 일반으로
///     v
///   일반
///
/// 진입(70)과 이탈(30) 임계치가 다른 것이 곧 전투 모드의 히스테리시스다. 전투 도중 어그로가
/// 잠깐 흔들려도 컨트롤러가 패턴을 끌어내지 않고, 확실히 식었을 때만 회수한다.
/// (예전에는 Chase가 일반/전투 양쪽 주인을 갖고 있어 두 판단이 같은 프레임에 경쟁했다.)
///
/// 복귀(Return)를 전투에서 떼어낸 이유:
/// Return은 "회수당해야 할 전투 상태"가 아니라 이미 전투를 끝내고 집으로 걸어가는 절차다.
/// 전투로 묶어두면 어그로가 낮다는 이유로 컨트롤러가 그 즉시 회수해버려, 복귀 이동이 단 한 번도
/// 실행되지 않는다. 또한 리쉬 검사를 패턴마다 따로 구현하게 되어, 구현을 빠뜨린 적은
/// 활동 범위를 벗어나도 무한히 추격한다. 두 문제 모두 소유권을 컨트롤러로 옮겨 해소한다.
///
/// Stagger/Dead는 어느 쪽도 판단하지 않는다 - 데미지/포이즈 시스템이 강제로 트리거한다.
///
/// 모드는 별도 플래그가 아니라 CurrentState로 판별한다. 동기화할 상태를 늘리지 않기 위함이다.
/// </summary>
public static class EnemyStateAuthority
{
    /// <summary>
    /// 평상시(비전투) 상태인지. 이 상태들에 한해 EnemyController가 매 프레임 어그로 단계를 보고
    /// 자동 전환한다 (EnemyController.ApplyEngagementTransition 참고).
    /// </summary>
    public static bool IsPassive(EnemyState state)
    {
        return state == EnemyState.Idle
            || state == EnemyState.Patrol
            || state == EnemyState.Investigate;
    }


    /// <summary>
    /// 전투 상태인지. 이 상태들에서는 패턴이 흐름을 주관하고, 컨트롤러의 어그로 자동 전환은
    /// 아무것도 하지 않는다 - 어그로가 이탈 임계치 밑으로 떨어질 때 회수하는 것이 유일한 개입이다.
    ///
    /// Chase가 여기 들어가는 이유: 추격은 이미 전투 행동이고, 그 안에서 "붙을지/거리를 둘지"의
    /// 판단은 적 종류마다 달라 패턴이 쥐고 있어야 한다.
    ///
    /// Return은 여기 없다 - 복귀는 전투가 아니라 전투를 끝낸 뒤의 절차이므로 IsReturning이 맡는다.
    /// </summary>
    public static bool IsCombat(EnemyState state)
    {
        return state == EnemyState.Chase
            || state == EnemyState.Attack;
    }


    /// <summary>
    /// 활동 구역으로 복귀하는 중인지. 이 상태는 EnemyController가 전담한다 -
    /// 진입(리쉬 이탈 감지), 이동(스폰 지점으로), 종료(도착 후 어그로 초기화)가 모두 컨트롤러 몫이고,
    /// 복귀 중에는 패턴 Tick 자체가 돌지 않는다.
    ///
    /// 어그로 하락에 의한 회수(ApplyEngagementTransition) 대상이 아니다. 복귀는 이미 전투를
    /// 끝낸 상태라, 어그로가 낮다는 이유로 회수하면 복귀 이동을 시작하기도 전에 끝나버린다.
    /// </summary>
    public static bool IsReturning(EnemyState state) => state == EnemyState.Return;


    /// <summary>
    /// 외부 요인(데미지/포이즈 시스템)이 강제로 진입시키는 상태인지.
    /// 패턴도 컨트롤러의 어그로 규칙도 이 상태로의 진입을 판단하지 않는다 - 통지만 받는다.
    /// </summary>
    public static bool IsExternallyForced(EnemyState state)
    {
        return state == EnemyState.Stagger
            || state == EnemyState.Dead;
    }


    /// <summary>
    /// 패턴이 RequestStateChange로 직접 요청해도 되는 상태인지 - 전투 상태와 복귀가 해당한다.
    ///
    /// 일반 상태(Idle/Patrol/Investigate)는 어그로 수치가 정하는 결과라, 패턴이 직접 지정하면
    /// 다음 프레임에 컨트롤러가 어그로 규칙대로 다시 계산해 덮어쓴다.
    /// 전투를 끝내고 평상시로 돌아가고 싶다면 상태를 고르지 말고
    /// EnemyController.ReleaseToAggroState()를 부르면 된다.
    ///
    /// Return을 계속 허용하는 이유:
    /// 복귀의 소유권은 컨트롤러로 옮겼지만, 기존 패턴들이 "대상을 잃었으니 돌아가라"는 뜻으로
    /// Return을 요청하는 코드를 그대로 갖고 있다. 여기서 막으면 그 호출들이 전부 소유권 위반
    /// 경고를 띄우게 된다. 요청은 받아주되 실제 복귀 절차는 컨트롤러가 수행하므로 동작은 같다.
    /// </summary>
    public static bool IsPatternRequestable(EnemyState state) => IsCombat(state) || IsReturning(state);
}
