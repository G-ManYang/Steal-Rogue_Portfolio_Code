using System.Collections.Generic;
using UnityEngine;

/// <summary>
/// 작성자 : 김형진
/// 적의 순찰 경로와 활동(leash) 범위를 관리하는 순수 로직 (MonoBehaviour 아님).
///
/// 경로는 '스폰 위치'를 시작점으로, 그 뒤에 지정된 순찰 포인트들을 순서대로 잇는다.
/// 따라서 스폰 -> P1 -> P2 -> ... 로 이동하며, PingPong/Loop 방식에 따라 끝에서의 처리가 달라진다.
///
/// 이 클래스는 이동 명령을 직접 내리지 않는다 - "지금 어디로 가야 하는가"를 판단해
/// PatrolStep으로 돌려주고, NavMeshAgent를 실제로 움직이는 것은 EnemyController의 몫이다.
/// 판단과 실행을 나누는 경계가 반환값 하나로 드러나도록 한 것이다.
/// </summary>
public class EnemyPatrolRoute
{
    /// <summary>이번 틱에 컨트롤러가 해야 할 이동 동작.</summary>
    public enum PatrolStep
    {
        /// <summary>아무것도 하지 않는다 (경로 없음, 또는 도착 후 대기 중).</summary>
        Hold,
        /// <summary>Destination으로 이동한다.</summary>
        MoveTo,
        /// <summary>제자리에 멈춘다 (지점에 막 도착한 순간).</summary>
        Stop,
    }

    /// <summary>순찰/활동 범위 튜닝값. EnemyController가 자신의 인스펙터 값으로 채워 넘긴다.</summary>
    public struct Config
    {
        public PatrolMode Mode;
        public float WaitTime;          // 지점 도착 후 다음 지점으로 가기 전 대기 시간(초)
        public float ArrivalThreshold;  // 이 거리 이내면 도착으로 판정
        public float LeashRange;        // 경로상의 어느 지점으로부터든 이 거리를 넘으면 활동 범위 밖
    }

    private Config _config;

    // 실제 이동 경로 (스폰 위치 + 지정된 순찰 포인트들).
    private readonly List<Vector3> _route = new List<Vector3>();
    private int _index;          // 현재 향하는 경로 인덱스
    private int _direction = 1;  // PingPong에서 진행 방향(+1/-1)
    private float _waitTimer;

    /// <summary>구성된 경로. 기즈모 등 읽기 전용 용도로만 쓴다.</summary>
    public IReadOnlyList<Vector3> Route => _route;


    public void Configure(Config config)
    {
        _config = config;
    }


    /// <summary>
    /// 스폰 위치와 순찰 포인트로 경로를 구성한다. 진행 인덱스/방향/대기 타이머도 함께 초기화한다.
    /// 스폰마다 호출한다 - 풀에서 재사용되는 적은 스폰 위치가 달라질 수 있다.
    /// </summary>
    public void Build(Vector3 spawnPosition, Transform[] patrolPoints)
    {
        _route.Clear();
        _route.Add(spawnPosition);

        if (patrolPoints != null)
        {
            foreach (Transform point in patrolPoints)
            {
                if (point != null) _route.Add(point.position);
            }
        }

        _index = 0;
        _direction = 1;
        _waitTimer = 0f;
    }


    /// <summary>
    /// 되돌아갈 경로가 있는지. Build를 거쳤다면 순찰 지점을 하나도 지정하지 않았어도 스폰 위치가
    /// 첫 지점으로 들어가므로 true다 - 순찰 지점이 없는 적은 "스폰을 지키는 순찰"을 하는 셈이다.
    /// 경계가 풀린 적을 그 자리에 세워둘지, 스폰으로 돌려보낼지를 이 값이 가른다.
    /// </summary>
    public bool HasRoute => _route.Count > 0;


    /// <summary>순찰 상태에 갓 진입했을 때 호출해 대기 타이머를 초기화한다 (진행 인덱스/방향은 유지).</summary>
    public void ResetWait()
    {
        _waitTimer = 0f;
    }


    /// <summary>
    /// 순찰 한 스텝을 진행한다. 현재 인덱스 지점으로 향하다가 도착하면 WaitTime만큼 대기한 뒤
    /// 다음 인덱스로 넘어간다. PingPong이면 끝에서 방향을 뒤집고, Loop이면 처음으로 돌아간다.
    /// </summary>
    /// <param name="selfPosition">적의 현재 위치.</param>
    /// <param name="deltaTime">이번 프레임 경과 시간.</param>
    /// <param name="destination">PatrolStep.MoveTo일 때만 유효한 목적지.</param>
    public PatrolStep Tick(Vector3 selfPosition, float deltaTime, out Vector3 destination)
    {
        destination = selfPosition;

        if (_route.Count == 0) return PatrolStep.Hold;

        // 경로가 스폰 한 점뿐이면(순찰 포인트를 지정하지 않았으면) 그 지점으로 돌아가 지킨다.
        // 이미 그 자리에 있으면 목적지가 자기 위치와 같아져 사실상 제자리 대기가 된다.
        if (_route.Count == 1)
        {
            destination = _route[0];
            return PatrolStep.MoveTo;
        }

        // 끝점 대기 중이면 타이머만 줄이고, 끝나면 다음 목표 인덱스로 전환.
        if (_waitTimer > 0f)
        {
            _waitTimer -= deltaTime;
            if (_waitTimer <= 0f) AdvanceIndex();
            return PatrolStep.Hold;
        }

        Vector3 target = _route[_index];
        if (EnemySensorUtility.HorizontalDistance(selfPosition, target) <= _config.ArrivalThreshold)
        {
            _waitTimer = _config.WaitTime; // 도착 -> 대기 시작
            return PatrolStep.Stop;
        }

        destination = target;
        return PatrolStep.MoveTo;
    }


    /// <summary>
    /// 적이 자신의 활동 범위(순찰 경로 주변)를 벗어났는지 판정한다.
    /// 경로상의 어느 지점(스폰 포함)으로부터든 LeashRange 이내이면 범위 안으로 본다.
    /// 경로가 아직 구성되지 않았으면 범위 안으로 본다 - 판단할 근거가 없는데 복귀시킬 이유가 없다.
    /// </summary>
    public bool IsBeyondLeash(Vector3 selfPosition)
    {
        if (_route.Count == 0) return false;

        foreach (Vector3 point in _route)
        {
            if (EnemySensorUtility.HorizontalDistance(selfPosition, point) <= _config.LeashRange)
                return false;
        }
        return true;
    }


    /// <summary>대기가 끝난 뒤 다음 순찰 목표 인덱스로 전환한다 (PingPong/Loop 방식에 따라).</summary>
    private void AdvanceIndex()
    {
        int count = _route.Count;

        if (_config.Mode == PatrolMode.Loop)
        {
            _index = (_index + 1) % count; // 끝 -> 처음으로 순환
            return;
        }

        // PingPong: 끝에 닿으면 방향을 뒤집는다.
        if (_index + _direction >= count || _index + _direction < 0)
        {
            _direction = -_direction;
        }
        _index += _direction;
    }
}
