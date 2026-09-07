using UnityEngine;

/// <summary>
/// 작성자 : 김형진
/// 가장 단순한 기본 근접 적 패턴.
/// 이 클래스는 "각 상태에서 무엇을 어떻게 하는가"(행동)만 담당한다.
/// "어그로 수치에 따라 언제 상태가 바뀌는가"(전환 규칙)는 모든 적 공통이므로 EnemyController가 처리한다.
/// 상태별 전환 소유권 표는 EnemyStateAuthority / IEnemyPattern 주석 참고.
/// 그래서 패턴은 어그로 임계치를 직접 비교하지 않고, 컨트롤러가 정해준 CurrentState에 맞춰 행동만 한다.
/// 판단 기준값(사거리/각도 등)은 EnemyController가 보관한다 (추후 JSON 데이터로 교체).
/// 다른 적 타입(원거리, 보스 등)은 이 클래스를 복사하지 않고 IEnemyPattern을 새로 구현한다.
/// </summary>
public class EnemyPattern_BasicMelee : IEnemyPattern
{
    private const int MaxComboCount = 4;

    // Combo / Retreat (테스트용 - 추후 데이터로 교체)
    // 후퇴 이동 자체는 컨트롤러(PerformRetreat)가 실행한다. 여기 값은 "얼마나 물러날지"의 판단이라 패턴이 쥔다.
    private const float RetreatDistance = 3f;
    private const float RetreatDuration = 0.8f;
    // 공격 간격(초). 컨트롤러가 쿨타임을 관리하던 것을 패턴 자체 타이머로 이관했다 (기존 컨트롤러 기본값 1.5s와 동일).
    private const float AttackInterval = 1.5f;

    // Approach Sway (테스트용 - 추후 데이터로 교체)
    private const float SwayTriggerRange = 5f; // 이 거리 이내에서만 측면 스웨이 적용
    private const float SwayAmount = 1.2f;      // 좌우 흔들림 폭
    private const float SwayFrequency = 1.5f;   // 좌우 전환 속도

    // 조사 위치 도착 판정 거리.
    private const float InvestigateArrivalThreshold = 0.6f;

    private int _currentComboIndex; // 0이면 콤보 미진행 상태
    private float _attackCooldownTimer; // 패턴이 직접 관리하는 공격 간격 타이머 (컨트롤러 쿨타임 삭제 대응).


    // 다중 타겟 - "시야 포착 = 즉시 만땅" 규칙은 후보 전체에 공통 적용되는 규칙이라
    // EnemyController.UpdateAggroForCandidates()로 이관했다. 패턴은 상태별 행동만 담당한다.
    public void Tick(EnemyController controller)
    {
        switch (controller.CurrentState)
        {
            case EnemyState.Idle:
                TickIdle(controller);
                break;

            case EnemyState.Patrol:
                TickPatrol(controller);
                break;

            case EnemyState.Investigate:
                TickInvestigate(controller);
                break;

            case EnemyState.Chase:
                TickChase(controller);
                break;

            case EnemyState.Attack:
                TickAttack(controller);
                break;

            case EnemyState.Return:
                TickReturn(controller);
                break;
        }
    }

    // 어그로 전환은 컨트롤러가 담당하므로, Idle/Patrol은 순수하게 "평상시 행동"만 수행한다.

    private void TickIdle(EnemyController controller)
    {
        // 제자리 대기. (순찰 지점이 있으면 컨트롤러의 어그로 전환이 Patrol로 보내며, 그건 ResolveAggroState가 처리.)
        controller.StopMoving();
    }

    private void TickPatrol(EnemyController controller)
    {
        controller.TickPatrol();
    }

    /// <summary>
    /// 조사: 플레이어가 마지막으로 인지된 위치로 가서, 도착하면 잠깐 두리번거린다.
    /// 두리번거리는 동안 어그로가 자연 감소해 30 밑으로 떨어지면 컨트롤러가 Patrol/Idle로 되돌린다.
    /// 도중에 어그로가 다시 차오르면(70+) 컨트롤러가 Chase로 올린다. 즉 전환은 컨트롤러에 맡기고 여기선 이동만.
    /// </summary>
    private void TickInvestigate(EnemyController controller)
    {
        if (!controller.HasLastKnownPosition)
        {
            controller.StopMoving();
            return;
        }

        Vector3 target = controller.LastKnownPosition;
        float distance = EnemySensorUtility.HorizontalDistance(controller.Self.position, target);

        if (distance > InvestigateArrivalThreshold)
        {
            // 아직 도착 전: 마지막 위치로 이동.
            controller.MoveTo(target);
            return;
        }

        // 도착: 멈춰서 두리번거린다. 일정 시간이 지나도 여기서는 상태를 바꾸지 않는다
        // (어그로 감소로 인한 복귀 전환은 컨트롤러가 처리). 도착 후엔 제자리 회전 등으로 살피는 연출만.
        controller.StopMoving();
        controller.TickInvestigateLookAround();
        // TODO: 두리번거리는 좌우 회전 연출(FaceTarget을 주변으로 흔드는 등)을 추후 추가.
    }

    private void TickChase(EnemyController controller)
    {
        // 활동(Leash) 범위를 벗어나면 어그로를 풀고 복귀 (어그로가 만땅이어도 Leash 이탈이 우선).
        if (controller.IsBeyondLeash())
        {
            controller.ResetAggro();
            controller.RequestStateChange(EnemyState.Return);
            return;
        }

        // 사거리에 들어오면 공격.
        if (controller.CurrentTarget != null && IsPlayerInAttackRange(controller))
        {
            controller.RequestStateChange(EnemyState.Attack);
            return;
        }

        // 추격 목표는 '마지막으로 인지한 위치'. 시야에 보이면 매 틱 그 위치가 갱신되므로 실제 플레이어를 쫓고,
        // 시야를 잃어도 마지막 위치까지는 달려간다 (그 사이 어그로가 식으면 컨트롤러가 전투를 회수한다).
        Vector3 targetPosition = controller.HasLastKnownPosition
            ? controller.LastKnownPosition
            : controller.Self.position;

        // 시야를 잃었으면 목표 쪽으로 몸부터 돌린다.
        //
        // 추격은 정지 거리(ChaseKeepDistance)를 두고 멈추는데, 플레이어가 등 뒤로 굴러 들어오면 목표가
        // 이미 그 안쪽이라 NavMeshAgent가 한 발도 움직이지 않는다. 자동 회전은 이동 방향을 따라가는
        // 방식이라 움직임이 없으면 몸도 안 돌고, 몸이 안 돌면 시야각(EnemyBase는 120도) 안에 영영
        // 들어오지 않는다. 그렇게 어그로만 계속 깎여 전투가 풀리던 것을 여기서 끊는다.
        // (에이전트가 실제로 이동 중이면 자동 회전이 다음 프레임에 덮어쓰므로 이 호출은 영향이 없다.)
        if (!IsPlayerDetected(controller))
        {
            controller.FaceTarget(targetPosition);
        }

        float distance = EnemySensorUtility.HorizontalDistance(controller.Self.position, targetPosition);
        if (distance <= SwayTriggerRange)
        {
            targetPosition = ApplyApproachSway(controller, targetPosition);
        }

        controller.MoveTo(targetPosition);
    }

    /// <summary>목적지에 좌우로 흔들리는 오프셋을 더해, 직선이 아니라 살짝 측면으로 도는 접근 모션을 만든다.</summary>
    private Vector3 ApplyApproachSway(EnemyController controller, Vector3 targetPosition)
    {
        Vector3 toTarget = targetPosition - controller.Self.position;
        toTarget.y = 0f;
        if (toTarget.sqrMagnitude < 0.0001f) return targetPosition;

        Vector3 sideDirection = Vector3.Cross(Vector3.up, toTarget.normalized);
        float sway = Mathf.Sin(Time.time * SwayFrequency) * SwayAmount;

        return targetPosition + sideDirection * sway;
    }

    private void TickAttack(EnemyController controller)
    {
        // 공격 간격은 패턴이 직접 관리한다 (컨트롤러 쿨타임 삭제 대응). Attack 상태 동안 매 틱 감소.
        if (_attackCooldownTimer > 0f) _attackCooldownTimer -= Time.deltaTime;

        // 시야 상실은 후퇴 중에도 검사한다 - 물러나는 사이 플레이어가 숨거나 도망가면 즉시 알아챈다.
        // (예전에는 후퇴를 패턴이 자체 타이머로 굴려서, 후퇴가 끝날 때까지 이 검사가 통째로 멈췄다.)
        if (!IsPlayerDetected(controller))
        {
            // 시야를 잃으면 콤보를 끊고, 어그로가 남아있으면 다시 추격, 식었으면 복귀.
            // 아래 상태 전환이 이동을 새로 지시하면서 진행 중이던 후퇴도 함께 취소된다.
            controller.CancelAttack();
            ResetCombo();
            controller.RequestStateChange(
                controller.Aggro >= controller.AggroChaseThreshold ? EnemyState.Chase : EnemyState.Return);
            return;
        }

        // 후퇴 중에는 여기서 끝낸다. 사거리 검사를 이 위에 두면 안 된다 -
        // 사거리를 벗어나는 것이 곧 후퇴의 목적이라, 검사에 걸려 시작하자마자 Chase로 튕겨 나간다.
        // 이동과 회전은 컨트롤러가 맡고 있으므로 StopMoving/FaceTarget도 부르지 않는다(부르면 후퇴가 취소된다).
        if (controller.IsRetreating) return;

        if (!IsPlayerInAttackRange(controller))
        {
            // 콤보 중간에 사거리를 벗어났다면(후퇴가 끝난 직후 포함) 중단하고 다시 추적한다.
            controller.CancelAttack();
            ResetCombo();
            controller.RequestStateChange(EnemyState.Chase);
            return;
        }

        controller.StopMoving();
        controller.FaceTarget(controller.CurrentTarget.position);

        if (_attackCooldownTimer > 0f) return;

        // 콤보를 시작하기 전에 그랩을 먼저 노려본다 (콤보 도중에는 끼어들지 않는다 - 콤보 시작 시점에만 시도).
        // 그랩은 콤보/스태거 여부와 무관한 독립 공격이라 성공하면 여기서 바로 끝내고, 실패(쿨다운/사거리)하면 평소 콤보로 진행한다.
        if (_currentComboIndex == 0 && controller.TryGrabPlayer())
        {
            return;
        }

        // 콤보의 다음 단을 진행한다. 4단까지 다 쓰면 한 번 물러나 간격을 벌린다.
        // 후퇴 이동은 컨트롤러가 실행하고, 끝나면 IsRetreating이 false가 되어 다음 콤보가 이어진다.
        if (_currentComboIndex >= MaxComboCount)
        {
            ResetCombo();
            controller.PerformRetreat(RetreatDistance, RetreatDuration);
            return;
        }

        _currentComboIndex += 1;
        controller.PerformAttack(_currentComboIndex);
        _attackCooldownTimer = AttackInterval; // 다음 타까지 간격 확보 (컨트롤러가 아니라 패턴이 관리).
    }

    private void ResetCombo()
    {
        _currentComboIndex = 0;
    }

    private void TickReturn(EnemyController controller)
    {
        // 복귀 도중에도 시야에 들어오면 위 Tick 진입부에서 어그로가 차므로, 여기선 어그로가 높으면 추격으로 전환.
        if (controller.Aggro >= controller.AggroChaseThreshold)
        {
            controller.RequestStateChange(EnemyState.Chase);
            return;
        }

        controller.MoveTo(controller.SpawnPosition);

        float distanceToSpawn = EnemySensorUtility.HorizontalDistance(controller.Self.position, controller.SpawnPosition);
        if (distanceToSpawn <= controller.ReturnArrivalThreshold)
        {
            controller.ResetAggro();          // 복귀 완료 -> 어그로 완전 초기화.
            controller.ReleaseToAggroState(); // 갈 곳(Patrol/Idle)은 어그로 규칙이 정한다 - 패턴이 고르지 않는다.
        }
    }

    public void OnStaggered(EnemyController controller)
    {
        // 후퇴 중이었다면 컨트롤러가 스태거 진입에서 이미 끊고 자동 회전까지 되돌려놨다 - 여기서는 콤보만 리셋한다.
        ResetCombo();
    }

    // ===== 판단용 헬퍼 =====

    private bool IsPlayerDetected(EnemyController controller)
    {
        if (controller.CurrentTarget == null) return false;
        // 거리/각도의 기준점은 MeasureOrigin(측정 시작 위치 오프셋 반영). 방향은 몸통 forward 그대로.
        return EnemySensorUtility.IsWithinRangeAndAngle(
            controller.MeasureOrigin, controller.Self.forward, controller.CurrentTarget.position,
            controller.DetectionRange, controller.DetectionAngle);
    }

    private bool IsPlayerInAttackRange(EnemyController controller)
    {
        return EnemySensorUtility.IsWithinRangeAndAngle(
            controller.MeasureOrigin, controller.Self.forward, controller.CurrentTarget.position,
            controller.AttackRange, controller.AttackAngle);
    }
}