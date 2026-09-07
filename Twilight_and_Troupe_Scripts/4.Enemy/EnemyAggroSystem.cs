using System.Collections.Generic;
using UnityEngine;

/// <summary>
/// 작성자 : 김형진
/// 적 한 마리가 "누구를 얼마나 미워하는가"를 관리하는 순수 로직 (MonoBehaviour 아님).
///
/// 2인 이상 협동을 전제로 하므로 어그로는 단일 수치가 아니라 플레이어별 게이지다.
/// 후보 스캔(주기적 물리 쿼리) -> 후보별 어그로 갱신 -> 현재 타겟 재선정의 3단계로 매 프레임 돌아간다.
///
/// EnemyController에서 분리한 이유: 이쪽은 "누구를 노릴지 판단"이고 컨트롤러는 "그 판단대로 실행"이다.
/// 컨트롤러가 둘 다 들고 있던 동안에는 플레이어별 딕셔너리 3개가 서로 다른 시점에 정리돼
/// 한쪽만 항목이 남는 문제가 있었다. 여기서는 RemoveCandidate 한 곳으로 모아 짝이 어긋나지 않게 한다.
///
/// 판정 기준값은 전부 Config로 주입받는다 - 인스펙터/시트 값의 소유자는 여전히 EnemyController다.
/// </summary>
public class EnemyAggroSystem
{
    /// <summary>
    /// 어그로 계산에 쓰는 튜닝값 묶음. EnemyController가 자신의 인스펙터/시트 값으로 채워 넘긴다.
    /// (추후 JSON 데이터로 교체되면 컨트롤러가 그 값을 여기에 그대로 흘려주기만 하면 된다.)
    /// </summary>
    public struct Config
    {
        public LayerMask PlayerLayerMask;
        public float ScanInterval;
        public int MaxCandidates;
        public float RetargetMargin;

        public float Range;              // 어그로를 누적할 수 있는 원형 범위 반경
        public float Max;
        public float ChaseThreshold;
        public float ApproachThreshold;

        public float DecayOutside;       // 범위 밖일 때 초당 감소량
        public float DecayInside;        // 범위 안이지만 정적일 때 초당 감소량
        public float RunAccumulateRate;  // 범위 안 + 달리는 중일 때 초당 누적량

        public float DetectionRange;     // 직접 시야 포착 판정용
        public float DetectionAngle;
    }

    /// <summary>이번 프레임의 적 자신의 위치/방향. 매 프레임 바뀌므로 Config와 분리해 Tick에 넘긴다.</summary>
    public struct SensorFrame
    {
        public Vector3 SelfPosition;
        public Vector3 MeasureOrigin;   // 사거리/각도를 재는 기준점 (몸통 오프셋 반영)
        public Vector3 Forward;
        public float DeltaTime;
    }

    private Config _config;

    // 플레이어별 어그로 게이지. Key가 없으면 어그로 0으로 간주.
    private readonly Dictionary<Transform, float> _aggroTable = new Dictionary<Transform, float>();
    // 플레이어별 마지막 인지 위치 (조사 상태에서 이 위치로 이동).
    private readonly Dictionary<Transform, Vector3> _lastKnownPositions = new Dictionary<Transform, Vector3>();
    // 플레이어별 PlayerController 캐시. 이동 상태(걷기/달리기/질주)를 위치 추정 없이 직접 조회하기 위함.
    private readonly Dictionary<Transform, PlayerController> _candidateControllers = new Dictionary<Transform, PlayerController>();

    // 이번 스캔에서 어그로 범위 안에 있는 것으로 확인된 후보. 매 프레임 조회하므로 HashSet을 쓴다.
    private readonly HashSet<Transform> _activeCandidates = new HashSet<Transform>();
    // 어그로 갱신 중 테이블이 바뀔 수 있어 키를 스냅샷해 순회한다. 매 프레임 할당하지 않도록 재사용한다.
    private readonly List<Transform> _iterationBuffer = new List<Transform>();

    private Collider[] _candidateBuffer;
    private float _scanTimer;

    // 활동 구역 밖인지 판정하는 함수 (EnemyPatrolRoute.IsBeyondLeash를 주입받는다).
    // null이면 구역 제한 없이 동작한다 - 주입 전이나 경로가 없는 적을 위한 기본값.
    private System.Func<Vector3, bool> _isOutsideActivityZone;

    /// <summary>현재 추적 중인 타겟. ResolveTarget()으로만 갱신된다 (인스펙터 고정 없음).</summary>
    public Transform CurrentTarget { get; private set; }

    /// <summary>현재 타겟 기준 어그로. 타겟이 없으면 0.</summary>
    public float CurrentAggro => AggroOf(CurrentTarget);

    /// <summary>
    /// 어그로 테이블 전체 (진단 표시 전용, 읽기 전용).
    /// 게임플레이 판단에는 쓰지 않는다 - 필요한 결론은 CurrentTarget/CurrentAggro가 이미 내려준다.
    /// </summary>
    public IReadOnlyDictionary<Transform, float> DebugAggroTable => _aggroTable;

    /// <summary>진단 표시용. 이 후보가 직전 스캔에서 어그로 범위 안으로 잡혔는지.</summary>
    public bool DebugIsInAggroRange(Transform candidate) => candidate != null && _activeCandidates.Contains(candidate);


    /// <summary>
    /// 튜닝값을 주입한다. 후보 버퍼 크기가 MaxCandidates에 달려 있어 여기서 함께 확보한다.
    /// 스폰마다 불려도 안전하다 - 크기가 그대로면 버퍼를 재사용한다.
    /// </summary>
    public void Configure(Config config)
    {
        _config = config;

        int size = Mathf.Max(1, config.MaxCandidates);
        if (_candidateBuffer == null || _candidateBuffer.Length != size)
            _candidateBuffer = new Collider[size];
    }


    /// <summary>
    /// 어그로 대상을 활동 구역 안으로 제한하는 판정 함수를 주입한다.
    /// 구역을 벗어난 대상은 후보로 잡히지도, 어그로를 유지하지도 못한다.
    ///
    /// EnemyPatrolRoute를 직접 참조하지 않고 함수로 받는 이유:
    /// 이 클래스가 아는 것은 "이 좌표가 구역 밖인가" 하나뿐이면 충분하다. 순찰 경로의 구성 방식이
    /// 바뀌어도 여기는 영향을 받지 않고, 구역 개념이 없는 적에게는 주입하지 않으면 그만이다.
    /// </summary>
    /// <param name="isOutsideActivityZone">좌표를 받아 활동 구역 밖이면 true를 반환하는 함수. null이면 제한 없음.</param>
    public void SetActivityZoneTest(System.Func<Vector3, bool> isOutsideActivityZone)
    {
        _isOutsideActivityZone = isOutsideActivityZone;
    }


    /// <summary>
    /// 매 프레임 어그로 파이프라인을 처리한다.
    /// 순서: 후보 스캔(주기적) -> 후보별 어그로 갱신 -> 현재 타겟 재선정.
    /// </summary>
    /// <param name="frame">이번 프레임의 적 위치/방향.</param>
    /// <param name="isRetargetLocked">전투 중(Attack)처럼 타겟을 바꾸면 안 되는 구간이면 true.</param>
    public void Tick(SensorFrame frame, bool isRetargetLocked)
    {
        ScanCandidatesIfDue(frame);
        UpdateAggroForCandidates(frame);
        ResolveTarget(frame.SelfPosition, isRetargetLocked);
    }


    #region 조회 / 수동 조작

    /// <summary>특정 대상의 어그로를 조회한다. 기록이 없으면 0.</summary>
    public float AggroOf(Transform target)
    {
        if (target == null) return 0f;
        return _aggroTable.TryGetValue(target, out float value) ? value : 0f;
    }


    /// <summary>특정 대상의 어그로를 즉시 최대치로 만든다 (직접 피격, 시야 포착 시).</summary>
    public void SetAggroMax(Transform target)
    {
        if (target == null) return;
        _aggroTable[target] = _config.Max;
    }


    /// <summary>특정 대상의 어그로를 일정량 더한다 (상한 Config.Max). 음수면 감소.</summary>
    public void AddAggro(Transform target, float amount)
    {
        if (target == null) return;
        _aggroTable[target] = Mathf.Clamp(AggroOf(target) + amount, 0f, _config.Max);
    }


    /// <summary>특정 대상이 마지막으로 인지된 위치를 기록한다 (피격/행동 통지/시야 포착 시).</summary>
    public void SetLastKnownPosition(Transform target, Vector3 position)
    {
        if (target == null) return;
        _lastKnownPositions[target] = position;
    }


    /// <summary>마지막 인지 위치를 조회한다. 대상이 null이거나 기록이 없으면 false.</summary>
    public bool TryGetLastKnownPosition(Transform target, out Vector3 position)
    {
        position = Vector3.zero;
        if (target == null) return false;
        return _lastKnownPositions.TryGetValue(target, out position);
    }


    /// <summary>모든 대상의 어그로/인지 정보를 초기화한다 (Return 완료, 풀 재사용 시).</summary>
    public void Reset()
    {
        _aggroTable.Clear();
        _lastKnownPositions.Clear();
        _candidateControllers.Clear();
        _activeCandidates.Clear();
        _iterationBuffer.Clear();
        _scanTimer = 0f;
        CurrentTarget = null;
    }


    /// <summary>
    /// 플레이어의 단발 행동(공격/구르기)을 통지받아 어그로를 누적하고 그 위치를 기억한다.
    /// 어그로 범위 밖에서 일어난 행동은 무시한다 - 행동 종류별 가중치는 호출자(컨트롤러)가 정해 넘긴다.
    /// </summary>
    public void NotifyAction(Transform actor, Vector3 position, float weight, Vector3 selfPosition)
    {
        if (actor == null) return;
        if (EnemySensorUtility.HorizontalDistance(selfPosition, position) > _config.Range) return;
        if (IsOutsideActivityZone(position)) return; // 활동 구역 밖에서 낸 기척은 이 적의 관심사가 아니다.

        AddAggro(actor, weight);

        // 위치는 어그로가 올랐는지와 무관하게 항상 갱신한다.
        // 예전에는 "실제로 오른 경우에만" 갱신했는데, 어그로가 이미 최대치면 갱신이 통째로 멈춰버렸다.
        // 그 상태로 플레이어가 등 뒤로 구르면 마지막 인지 위치가 구르기 전 지점에 굳어, 적이 엉뚱한 곳을
        // 바라본 채 시야 밖의 플레이어를 영영 찾지 못했다. 위치는 보상이 아니라 정보라 항상 최신이어야 한다.
        SetLastKnownPosition(actor, position);
    }


    /// <summary>
    /// 현재 어그로 수치에 따라 가야 할 상태를 결정해 반환한다 (모든 적 공통 규칙).
    /// - Chase 임계치 이상: Chase (직접 추격)
    /// - Approach 임계치 이상: Investigate (마지막 위치 조사)
    /// - 그 미만: 돌아갈 경로가 있으면 Patrol, 없으면 Idle
    /// "언제 상태가 바뀌나"는 이 공통 규칙이 정하고, "그 상태에서 무엇을 하나"는 패턴이 담당한다.
    /// </summary>
    /// <param name="hasRoute">
    /// 돌아갈 순찰 경로가 있는지. 순찰 지점을 지정하지 않은 적도 스폰 위치 한 점짜리 경로를 가지므로,
    /// 경계가 풀리면 제자리에 서지 않고 스폰으로 돌아가게 된다.
    /// </param>
    /// <returns>이번 어그로 수치에서 있어야 할 상태.</returns>
    public EnemyState ResolveState(bool hasRoute)
    {
        float aggro = CurrentAggro;
        if (aggro >= _config.ChaseThreshold) return EnemyState.Chase;
        if (aggro >= _config.ApproachThreshold) return EnemyState.Investigate;
        return hasRoute ? EnemyState.Patrol : EnemyState.Idle;
    }

    #endregion


    #region 파이프라인 내부

    /// <summary>
    /// 어그로 범위 안의 플레이어 레이어 후보를 주기적으로 스캔한다 (매 프레임 물리쿼리 방지).
    /// Find류 대신 OverlapSphereNonAlloc + LayerMask로 후보를 얻는다.
    /// 스캔이 없는 프레임에는 직전 스캔 결과를 그대로 쓴다.
    /// </summary>
    private void ScanCandidatesIfDue(SensorFrame frame)
    {
        _scanTimer -= frame.DeltaTime;
        if (_scanTimer > 0f) return;
        _scanTimer = _config.ScanInterval;

        _activeCandidates.Clear();
        int count = Physics.OverlapSphereNonAlloc(
            frame.SelfPosition, _config.Range, _candidateBuffer, _config.PlayerLayerMask);

        for (int i = 0; i < count; i++)
        {
            Transform candidate = _candidateBuffer[i].transform;

            // 활동 구역 밖의 대상은 아예 후보로 잡지 않는다 (아래 갱신 단계에서 지워질 것을 미리 거른다).
            if (IsOutsideActivityZone(candidate.position)) continue;

            if (!_aggroTable.ContainsKey(candidate))
            {
                // 컨트롤러 조회를 사망 판정보다 먼저 하는 이유: 첫 스캔에는 캐시가 없어 조회 없이는 판정할 수 없다.
                PlayerController candidateController = candidate.GetComponentInParent<PlayerController>();
                if (candidateController != null && candidateController.IsIncapacitated) continue;

                _aggroTable[candidate] = 0f;
                _candidateControllers[candidate] = candidateController;
            }
            else if (IsIncapacitatedCandidate(candidate))
            {
                continue; // 이미 테이블에 있는 행동 불능자. 제거는 갱신 단계가 맡고, 여기서는 활성 후보로만 잡지 않는다.
            }

            _activeCandidates.Add(candidate);
        }
    }


    /// <summary>
    /// 어그로 테이블에 있는 모든 후보의 어그로를 갱신한다.
    /// - 범위 밖: 초당 DecayOutside 감소.
    /// - 범위 안 + 직접 시야 포착: 즉시 최대 (시야 포착 = 즉시 만땅은 모든 적 공통 규칙).
    /// - 범위 안 + 달리는 중: 초당 누적.
    /// - 범위 안 + 정적: 초당 감소.
    /// </summary>
    private void UpdateAggroForCandidates(SensorFrame frame)
    {
        if (_aggroTable.Count == 0) return;

        // 순회 중 테이블이 바뀔 수 있어 키를 스냅샷한다 (버퍼 재사용 - 매 프레임 새로 할당하지 않는다).
        _iterationBuffer.Clear();
        foreach (Transform key in _aggroTable.Keys) _iterationBuffer.Add(key);

        for (int i = 0; i < _iterationBuffer.Count; i++)
        {
            Transform candidate = _iterationBuffer[i];

            // 파괴된 대상(씬 전환/플레이어 소멸)은 세 딕셔너리에서 함께 지운다.
            if (candidate == null)
            {
                RemoveCandidate(candidate);
                continue;
            }

            // 활동 구역 밖으로 나간 대상은 어그로 대상에서 제외한다 - 감쇠를 기다리지 않고 즉시 지운다.
            // 스캔에서 거르는 것만으로는 부족하다: 이미 테이블에 있는 항목은 남아서 천천히 감쇠할 뿐이라,
            // 그동안 ResolveTarget이 계속 그 대상을 골라 적이 구역 밖까지 쫓아간다.
            // 구역 안으로 돌아오면 다음 스캔에서 어그로 0으로 다시 후보가 된다.
            if (IsOutsideActivityZone(candidate.position))
            {
                RemoveCandidate(candidate);
                continue;
            }

            // 쓰러진 대상도 구역 이탈과 같은 이유로 즉시 지운다. 감쇠를 기다리면 그동안 ResolveTarget이
            // 계속 그쪽을 골라, 적이 쓰러진 플레이어 앞을 지키며 다른 대상을 보지 않는다.
            // 부활하면 다음 스캔에서 어그로 0으로 다시 후보가 된다 - 즉 부활 직후에는 아무도 노리지 않는 상태로 시작한다.
            if (IsIncapacitatedCandidate(candidate))
            {
                RemoveCandidate(candidate);
                continue;
            }

            if (!_activeCandidates.Contains(candidate))
            {
                AddAggro(candidate, -_config.DecayOutside * frame.DeltaTime);
                continue;
            }

            bool directlySighted = EnemySensorUtility.IsWithinRangeAndAngle(
                frame.MeasureOrigin, frame.Forward, candidate.position,
                _config.DetectionRange, _config.DetectionAngle);

            if (directlySighted)
            {
                SetAggroMax(candidate);
                SetLastKnownPosition(candidate, candidate.position);
                continue;
            }

            // 감지 범위 밖 + 어그로 범위 안: 달리기/질주 중(기척 노출)이면 어그로 누적 + 위치 인지,
            // 기본 이동(정적, 기척을 숨김)이면 어그로만 감소하고 위치는 갱신하지 않는다.
            // 위치 추정 대신 PlayerController.MoveState를 직접 읽는다 (역산 속도는 스캔 주기 노이즈가 끼고,
            // 걷기 속도 값이 바뀔 때마다 이쪽 임계값도 같이 맞춰줘야 하는 이중 관리 문제가 있었다).
            if (IsRunning(candidate))
            {
                AddAggro(candidate, _config.RunAccumulateRate * frame.DeltaTime);
                SetLastKnownPosition(candidate, candidate.position);
            }
            else
            {
                AddAggro(candidate, -_config.DecayInside * frame.DeltaTime);
            }
        }
    }


    /// <summary>
    /// 해당 좌표가 이 적의 활동 구역 밖인지. 판정 함수가 주입되지 않았으면 항상 false(제한 없음)를 반환한다.
    /// </summary>
    private bool IsOutsideActivityZone(Vector3 position)
    {
        return _isOutsideActivityZone != null && _isOutsideActivityZone(position);
    }


    /// <summary>
    /// 후보가 행동 불능(다운 또는 사망) 상태인지. 캐시된 PlayerController가 없거나 파괴됐으면 살아 있는 것으로 본다
    /// (판단 근거가 없을 때 어그로를 지우면, 조회 실패한 대상이 조용히 무적이 되는 쪽이 더 위험하다).
    /// 다운과 사망을 구분하지 않는 이유: 어느 쪽이든 반격하지 못하는 대상이라 계속 노릴 이유가 없다.
    /// </summary>
    private bool IsIncapacitatedCandidate(Transform candidate)
    {
        if (!_candidateControllers.TryGetValue(candidate, out PlayerController playerController)) return false;
        if (playerController == null) return false;

        return playerController.IsIncapacitated;
    }


    /// <summary>후보가 지금 달리기/질주 중인지. 캐시된 PlayerController가 없거나 파괴됐으면 false.</summary>
    private bool IsRunning(Transform candidate)
    {
        if (!_candidateControllers.TryGetValue(candidate, out PlayerController playerController)) return false;
        if (playerController == null) return false;

        PlayerStateType moveState = playerController.MoveState;
        return moveState == PlayerStateType.Run || moveState == PlayerStateType.Sprint;
    }


    /// <summary>
    /// 한 후보를 모든 테이블에서 제거한다.
    /// 세 딕셔너리가 같은 키를 공유하므로 제거도 반드시 한 곳에서 함께 해야 한다 -
    /// 따로 지우면 어그로만 사라지고 위치/컨트롤러 캐시는 남아 계속 쌓인다.
    /// </summary>
    private void RemoveCandidate(Transform candidate)
    {
        _aggroTable.Remove(candidate);
        _lastKnownPositions.Remove(candidate);
        _candidateControllers.Remove(candidate);
        _activeCandidates.Remove(candidate);

        if (CurrentTarget == candidate) CurrentTarget = null;
    }


    /// <summary>
    /// 현재 타겟을 재평가한다.
    /// - 전투 중(Attack: 콤보+후퇴 포함)에는 타겟을 바꾸지 않는다. 후퇴가 끝나 Chase로 복귀하는 시점에 자연히 재평가된다.
    /// - 어그로가 가장 높은 후보를 우선하되, 이미 타겟이 있으면 RetargetMargin 이상 벌어져야 교체한다 (히스테리시스로 깜빡임 방지).
    /// - 동률이면 더 가까운 쪽을 우선한다.
    /// </summary>
    private void ResolveTarget(Vector3 selfPosition, bool isRetargetLocked)
    {
        if (isRetargetLocked) return;

        Transform bestCandidate = null;
        float bestAggro = 0f;

        foreach (var entry in _aggroTable)
        {
            if (entry.Key == null || entry.Value <= 0f) continue;

            if (bestCandidate == null || entry.Value > bestAggro)
            {
                bestCandidate = entry.Key;
                bestAggro = entry.Value;
            }
            else if (Mathf.Approximately(entry.Value, bestAggro))
            {
                float distToNew = EnemySensorUtility.HorizontalDistance(selfPosition, entry.Key.position);
                float distToBest = EnemySensorUtility.HorizontalDistance(selfPosition, bestCandidate.position);
                if (distToNew < distToBest) bestCandidate = entry.Key;
            }
        }

        if (bestCandidate == null) return; // 유효 후보 없음 -> 기존 타겟 유지 (곧 어그로 감소로 자연 복귀).

        if (CurrentTarget == null || bestCandidate == CurrentTarget)
        {
            CurrentTarget = bestCandidate;
            return;
        }

        if (bestAggro > AggroOf(CurrentTarget) + _config.RetargetMargin)
        {
            CurrentTarget = bestCandidate;
        }
    }

    #endregion
}
