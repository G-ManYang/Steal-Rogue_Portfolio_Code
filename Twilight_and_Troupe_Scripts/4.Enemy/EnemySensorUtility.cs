using UnityEngine;

/// <summary>
/// 작성자 : 김형진
/// 거리/시야각 판정처럼 여러 IEnemyPattern 구현체가 공통으로 필요로 하는 순수 계산을 모은 정적 유틸리티.
/// 상태나 참조를 들고 있지 않으며, 입력값만으로 결과를 반환한다.
/// </summary>
public static class EnemySensorUtility
{
    private const float DefaultHeight = 1.0f;

    /// <summary>대상이 origin 기준 range 이내 + 전방 시야각(angle, 도) 안에 있는지 판정한다. angle이 360 이상이면 전방향.</summary>
    public static bool IsWithinRangeAndAngle(Vector3 origin, Vector3 forward, Vector3 targetPosition, float range, float angle)
    {
        Vector3 toTarget = targetPosition - origin;
        toTarget.y = 0f;

        float distance = toTarget.magnitude;
        if (distance > range) return false;

        if (angle >= 360f) return true;
        if (toTarget.sqrMagnitude < 0.0001f) return true;

        float angleToTarget = Vector3.Angle(forward, toTarget);
        return angleToTarget <= angle * 0.5f;
    }

    /// <summary>수평(Y 무시) 거리를 계산한다.</summary>
    public static float HorizontalDistance(Vector3 a, Vector3 b)
    {
        a.y = 0f;
        b.y = 0f;
        return Vector3.Distance(a, b);
    }


    /// <summary>
    /// 조준, 발사 방향 계산에 쓸 좌표를 반환하는 메서드입니다.
    /// target.position(발밑)을 그대로 쓰지 않기 위해 작성하였습니다.
    /// 작성자: 남혜림
    /// </summary>
    /// <param name="target">지정할 타겟</param>
    /// <param name="heightOffset">타겟의 높이값</param>
    /// <returns></returns>
    public static Vector3 GetAimPoint(Transform target)
    {
        PlayerActor playerActor = target.GetComponentInParent<PlayerActor>();
        Util.Log($"[GetAimPoint] playerActor found: {playerActor != null}");

        if (playerActor == null)
        {
            playerActor = target.GetComponentInChildren<PlayerActor>();
            Util.Log($"[GetAimPoint] playerActor found: {playerActor != null}");
        }

        if (playerActor != null && playerActor.AimPoint != null)
        {
            Util.Log($"[GetAimPoint] target={target.name} -> AimPoint 사용: {playerActor.AimPoint.name} pos={playerActor.AimPoint.position}");
            return playerActor.AimPoint.position;
        }

        EnemyActor enemyActor = target.GetComponentInParent<EnemyActor>();

        if (enemyActor == null)
        {
            enemyActor = target.GetComponentInChildren<EnemyActor>();
        }

        if (enemyActor != null && enemyActor.AimPoint != null)
        {
            Util.Log($"[GetAimPoint] target={target.name} -> EnemyActor.AimPoint 사용: {enemyActor.AimPoint.position}");
            return enemyActor.AimPoint.position;
        }

        Debug.LogWarning($"[EnemySensorUtility] {target.name}에 AimPoint가 없어 fallback 높이({DefaultHeight})로 조준합니다.");
        return target.position + Vector3.up * DefaultHeight;  // 미어사인 시 기존 방식 (플레이어 발밑)으로 return
    }
}