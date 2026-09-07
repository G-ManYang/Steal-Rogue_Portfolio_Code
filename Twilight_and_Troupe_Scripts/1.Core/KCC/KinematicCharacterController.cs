using System;
using UnityEngine;

/// <summary>
/// 캡슐 캐스트 기반의 키네마틱 캐릭터 컨트롤러.
/// Rigidbody 물리에 이동을 맡기지 않고, 매 이동마다 직접 캡슐 캐스트로 충돌을 풀어 위치를 계산한다.
/// 충돌 처리 / 경사 이동 / 계단 오르내림(StepUp·SnapDown) / 침투 해소(Depenetrate)를 담당한다.
/// 접지 판정(GroundCheck)은 호출자(PlayerController)가 FixedUpdate 시작 시점에 직접 호출한다.
/// 작성자 : 김형진
/// </summary>
[RequireComponent(typeof(Rigidbody), typeof(CapsuleCollider))]
public class KinematicCharacterController : MonoBehaviour
{
    private CapsuleCollider capsuleCollider;
    private Rigidbody rb;

    [Header("Capsule Collider Setting")]
    public float Radius = 1.0f;
    public float Height = 1.0f;
    public Vector3 Center = Vector3.zero;

    [Header("Collision Setting")]
    public LayerMask CollisionLayer; // 비워두면(Nothing) 자기 자신 레이어만 제외하고 전체를 대상으로 잡는다.

    [Tooltip("'밟고 설 수 있는' 레이어. 접지 판정(GroundCheck)/계단 윗면 탐지/SnapDown에만 쓴다. " +
             "여기서 뺀 레이어는 몸으로는 계속 막히지만 그 위에 올라설 수는 없다 - 적 레이어를 빼면 " +
             "적을 밀치고 지나가지는 못하되 적 위에 올라타지도 못하게 된다. " +
             "비워두면(Nothing) CollisionLayer를 그대로 쓴다(기존 동작).")]
    public LayerMask GroundLayer;

    public float SkinWidth = 0.05f;  // 피부 두께(콜라이더가 표면에 파고들지 않도록 남기는 여유 간격).

    /// <summary>
    /// 접지/발판 판정에 쓸 마스크. GroundLayer를 지정하지 않은 기존 프리팹이 갑자기 바닥을 잃고
    /// 무한 낙하하지 않도록, 비어 있으면 CollisionLayer로 폴백한다.
    /// </summary>
    private LayerMask GroundMask => GroundLayer.value != 0 ? GroundLayer : CollisionLayer;

    // 경사면 설정
    [Range(0f, 90f)] public float MaxSlopeAngle = 45f;
    public float StepOffset;

    [Tooltip("접지 판정 기본 거리(발밑에서 이 거리 안에 바닥이 있으면 접지). 점프 상승/빠른 낙하 등 좁게 볼 때 쓰는 값.")]
    [SerializeField] private float GroundCheckDistance = 0.05f;
    [Tooltip("이 속도보다 '느리게' 하강할 때만 접지 판정을 StepOffset까지 넓혀 계단/턱에 붙게 한다(걸어서 하강). 이보다 빠른 낙하(점프/추락)는 좁게 봐 마지막 구간이 툭 스냅되지 않게 한다.")]
    [SerializeField] private float GroundSnapMaxDescendSpeed = 2.5f;

    private Vector3 groundNormal;
    public bool isGrounded { get; private set; }

    private bool isSteppedUp;
    private float distance = 0;
    private Vector3 direction = Vector3.zero;

    // 트리거 콜라이더는 항상 무시한다 (프로젝트 Physics 설정과 무관하게 여기서 고정).
    private const QueryTriggerInteraction IgnoreTrigger = QueryTriggerInteraction.Ignore;

    // ==================== 초기화 ====================

    // 캡슐 콜라이더 설정을 인스펙터 값에 실시간 반영한다 (에디터 전용).
    private void OnValidate()
    {
        rb = GetComponent<Rigidbody>();
        capsuleCollider = GetComponent<CapsuleCollider>();

        if (capsuleCollider != null)
        {
            capsuleCollider.radius = Radius;
            capsuleCollider.height = Height;
            capsuleCollider.center = Center;
            capsuleCollider.hideFlags = HideFlags.HideInInspector; // 인스펙터에서 숨김(이 스크립트로만 제어).
        }

        if (rb != null)
        {
            rb.useGravity = false;
            rb.isKinematic = true;
            rb.hideFlags = HideFlags.HideInInspector;   // 인스펙터에서 숨김.
        }
    }

    /// <summary>
    /// 캡슐 치수를 런타임에 바꾼다. 캐릭터 외형이 교체돼 몸 크기가 달라질 때 호출한다.
    /// 이동 판정은 이 클래스의 Radius/Height/Center를 직접 쓰고 피격 판정은 CapsuleCollider를 쓰므로 둘을 함께 맞춘다 -
    /// 인스펙터에서 값을 맞춰주는 OnValidate는 에디터에서만 돌기 때문에, 런타임에는 이 메서드가 그 역할을 대신한다.
    /// </summary>
    /// <param name="radius">캡슐 반지름.</param>
    /// <param name="height">캡슐 전체 높이.</param>
    /// <param name="center">캡슐 중심의 로컬 오프셋.</param>
    public void ApplyCapsuleSize(float radius, float height, Vector3 center)
    {
        Radius = radius;
        Height = height;
        Center = center;

        // Awake보다 먼저 호출될 수 있어(외형을 만드는 쪽의 실행 순서가 앞선다) 여기서도 참조를 확보한다.
        if (capsuleCollider == null) capsuleCollider = GetComponent<CapsuleCollider>();
        if (capsuleCollider == null) return;

        capsuleCollider.radius = radius;
        capsuleCollider.height = height;
        capsuleCollider.center = center;
    }


    // 빌드/런타임에서 참조를 확보한다 (OnValidate는 빌드에서 안 돌 수 있어 Awake에서도 필수).
    private void Awake()
    {
        rb = GetComponent<Rigidbody>();
        capsuleCollider = GetComponent<CapsuleCollider>();

        // 레이어 미설정(0 = Nothing)이면 자기 자신 레이어만 제외하고 전체를 충돌 대상으로 잡는다.
        if (CollisionLayer == 0)
            CollisionLayer = ~(1 << gameObject.layer);
    }

    private void OnEnable()
    {
        if (capsuleCollider == null) capsuleCollider = GetComponent<CapsuleCollider>();
        capsuleCollider.enabled = true;
    }

    private void OnDisable()
    {
        if (capsuleCollider != null) capsuleCollider.enabled = false;
    }

    // (예전엔 Update에서 GroundCheck를 호출했다 - 이동/중력/애니메이터 갱신은 전부 FixedUpdate에서 도는데
    //  접지 판정만 Update에서 갱신하면 한 스텝 어긋난 값을 읽게 된다. 특히 착지 "프레임"(false->true 전환 감지)이
    //  정확해야 착지/점프 분기가 맞으므로, 이제 PlayerController의 FixedUpdate 시작 시점에 직접 호출한다.)

    // ==================== 이동 ====================

    /// <summary>속도(m/s가 아니라 이번 스텝의 이동 벡터)를 받아 충돌을 풀며 위치를 옮긴다. 호출자가 Time.fixedDeltaTime을 이미 곱해서 넘긴다.</summary>
    public void Move(Vector3 velocity)
    {
        Vector3 currentPosition = transform.position;

        HitCeiling = false; // 이번 Move에서의 천장 충돌 플래그 리셋 - MoveStep에서 상승 중 천장에 부딪히면 true가 된다.

        Depenetrate(ref currentPosition);   // 다른 콜라이더와 겹쳐 있으면 먼저 밀어내 해소한다.

        distance = 0;
        direction = Vector3.zero;

        isSteppedUp = false;

        // 경사면 위이고 상승 중이 아닐 때는, 이동 벡터를 경사면에 투영해 경사를 따라 미끄러지듯 이동하게 한다.
        if (isGrounded && velocity.y <= 0)
        {
            float currentSpeed = new Vector3(velocity.x, 0f, velocity.z).magnitude;
            Vector3 slopeDir = Vector3.ProjectOnPlane(velocity, groundNormal).normalized;
            velocity = slopeDir * currentSpeed;
        }

        int steps = Mathf.CeilToInt(velocity.magnitude / (Radius * 0.5f));
        steps = Mathf.Clamp(steps, 1, 8);   // 한 프레임 이동을 여러 번으로 쪼개는 세분 횟수(터널링 방지).
        Vector3 stepVelocity = velocity / steps;

        for (int integer = 0; integer < steps; integer++)
        {
            MoveStep(ref currentPosition, stepVelocity, steps);
        }

        Depenetrate(ref currentPosition);   // 위치를 확정하기 전에 한 번 더 겹침을 해소한다.


        if (isGrounded && velocity.y <= 0f)
            SnapDown(ref currentPosition, velocity);

        transform.position = currentPosition;
    }

    // 한 세분 스텝의 이동. 최대 4번까지 충돌을 풀며(캡슐 캐스트 -> 계단 오르기 or 미끄러짐) 남은 거리를 소진한다.
    private void MoveStep(ref Vector3 currentPosition, Vector3 velocity, int steps)
    {
        for (int integer = 0; integer < 4; integer++)
        {
            distance = velocity.magnitude;  // 남은 이동 거리

            if (distance <= 0.001f) break;  // 이동할 거리가 없으면 종료

            direction = velocity.normalized;    // 이동 방향

            // 현재 위치 기준으로 캡슐의 위/아래 캐스트 지점을 구한다.
            GetCapsulePoints(currentPosition, out Vector3 point1, out Vector3 point2);

            // 이동 방향으로 캡슐 캐스트 -> 충돌 여부 확인 (트리거 무시).
            if (Physics.CapsuleCast(point1, point2, Radius, direction, out RaycastHit hit, distance + SkinWidth, CollisionLayer, IgnoreTrigger))
            {
                float safeDistance = Mathf.Max(0f, hit.distance - SkinWidth);
                currentPosition += direction * safeDistance;

                // 상승 중(direction.y > 0)인데 아래를 향한 면(normal.y < 0)에 부딪힘 = 천장에 머리를 박았다.
                // 이 플래그를 안 세우면 호출자(PlayerController)가 상승 속도를 유지한 채 천장에 붙어 미끄러지므로,
                // 호출자가 이 값을 보고 수직 속도를 0으로 꺾는다.
                if (direction.y > 0.01f && hit.normal.y < -0.1f)
                    HitCeiling = true;

                // 미끄러짐(Sliding) 처리
                float remainingDistance = distance - safeDistance; // 항상 0 이상 보장
                Vector3 remainingVector = direction * remainingDistance;

                if (StepUPCheck(point2, direction, hit.point, out float stepHeight)) // 계단 오르기 체크
                {
                    // 실제 턱 높이만큼만 올린다 (기존엔 항상 StepOffset을 올려, 낮은 턱에서 과하게 떠올라
                    // 공중판정 -> 낙하 -> 착지 모션이 뜨는 문제가 있었다). SkinWidth만 여유로 더한다.
                    currentPosition += Vector3.up * (stepHeight + SkinWidth);
                    currentPosition += direction * 0.05f;
                    // 실제 착지(높이 미세 보정)는 Move 끝의 SnapDown에 맡긴다.

                    float nextDistance = Mathf.Max(0f, remainingDistance - 0.05f);
                    velocity = direction * nextDistance;
                    isSteppedUp = true;
                    continue;
                }
                // 계단이 아니면, 남은 이동 벡터를 부딪힌 면(hit.normal)에 투영해 벽을 따라 미끄러지게 한다.
                velocity = Vector3.ProjectOnPlane(remainingVector, hit.normal);
            }
            else
            {
                // 부딪힘 없음 -> stepVelocity만큼 그대로 이동하고 루프 종료.
                currentPosition += velocity;
                break;
            }
        }
    }

    // ==================== 유틸리티 ====================

    /// <summary>주어진 위치 기준으로 캡슐 캐스트에 쓰는 위/아래 구(sphere) 중심 좌표를 구한다.</summary>
    public void GetCapsulePoints(Vector3 currentPosition, out Vector3 point1, out Vector3 point2)
    {
        Vector3 centerPos = currentPosition + (transform.rotation * Center);
        float offset = Mathf.Max(0f, (Height / 2f) - Radius);
        point1 = centerPos + transform.up * offset;
        point2 = centerPos + (-transform.up) * offset;
    }

    // 다른 콜라이더와 겹쳐 있으면 겹친 방향/깊이를 구해 바깥으로 밀어내 침투를 해소한다.
    private void Depenetrate(ref Vector3 currentPosition)
    {
        GetCapsulePoints(currentPosition, out Vector3 point1, out Vector3 point2);

        // 트리거 무시
        Collider[] overlaps = Physics.OverlapCapsule(
            point1, point2, Radius, CollisionLayer, IgnoreTrigger);

        foreach (Collider col in overlaps)
        {
            // 자기 자신 콜라이더는 제외
            if (col == capsuleCollider) continue;

            // 자기 계층에 붙은 콜라이더도 제외한다.
            // 참조 비교로 캡슐 하나만 걸러내면, 무기/외형처럼 자식으로 달린 콜라이더는 그대로 남아
            // 캐릭터가 자기 몸을 밀어낸다. 겹침이 매 프레임 해소되지 않으므로 그대로 튕겨 날아간다.
            // (외형이 런타임에 생성되는 구조라 인스펙터로는 확인되지 않고 실행 중에만 나타난다.)
            if (col.transform.IsChildOf(transform)) continue;

            if (Physics.ComputePenetration(
                capsuleCollider, currentPosition, transform.rotation,
                col, col.transform.position, col.transform.rotation,
                out Vector3 direction, out float distance))
            {
                // 겹친 만큼(+SkinWidth) 바깥으로 밀어냄
                currentPosition += direction * (distance + SkinWidth);
            }
        }
    }

    /// <summary>이번 Move 호출 중 상승하다가 천장에 부딪혔는지. 호출자가 이 값을 보고 수직 속도를 0으로 리셋한다.</summary>
    public bool HitCeiling { get; private set; }

    /// <summary>
    /// 접지 여부를 판정한다. 반드시 물리 스텝(FixedUpdate)의 시작 시점에 호출자(PlayerController)가 직접 호출할 것 -
    /// 그래야 같은 스텝의 중력/착지 감지/애니메이터 갱신이 모두 같은 접지값을 읽는다.
    /// verticalVelocity를 넘기면, 걸어서 턱을 내려가는 '느린 하강'일 때만 접지 판정을 StepOffset까지 넓힌다.
    /// </summary>
    public void GroundCheck(float verticalVelocity = 0f)
    {
        GetCapsulePoints(transform.position, out Vector3 point1, out Vector3 point2);

        // 걸어서 턱을 내려가는 순간엔 아직 낙하 속도가 거의 0이다(SnapDown이 매 프레임 잡아줘 중력이 안 쌓임).
        // 그 "느린 하강"일 때만 접지 판정을 StepOffset까지 넓혀 SnapDown 사거리와 맞춘다
        // (GroundCheck가 SnapDown보다 좁아 0.2~StepOffset 턱에서 먼저 공중 판정을 내려 SnapDown이 꺼지던 문제 해결).
        // 점프 상승/빠른 낙하는 좁게 봐 점프는 즉시 뜨고 착지는 마지막 구간이 스냅되지 않게 한다.
        bool slowDescent = verticalVelocity <= 0f && verticalVelocity > -GroundSnapMaxDescendSpeed;
        float probeDistance = slowDescent ? Mathf.Max(GroundCheckDistance, StepOffset) : GroundCheckDistance;

        // 발밑으로 스피어 캐스트 (트리거 무시). CollisionLayer가 아니라 GroundMask를 쓰는 이유:
        // "부딪히는 것"과 "밟고 설 수 있는 것"은 다르다. 적 캡슐 윗면은 반구라 꼭대기 법선이 거의 수직이어서
        // 아래 각도 검사를 그대로 통과해버린다 - 그래서 적을 발판으로 삼아 올라탈 수 있었다.
        if (Physics.SphereCast(point2, Radius, Vector3.down, out RaycastHit hit, probeDistance + SkinWidth, GroundMask, IgnoreTrigger))
        {
            float angle = Vector3.Angle(Vector3.up, hit.normal);

            // 오를 수 있는 경사(MaxSlopeAngle 미만)에 닿았을 때만 접지로 인정한다.
            if (angle < MaxSlopeAngle)
            {
                groundNormal = hit.normal;
                isGrounded = true;
            }
            else
            {
                // 모서리 법선 폴백: 계단/턱 모서리에 스피어가 걸리면 법선이 급경사로 잡혀,
                // 실제로는 평평한 바닥 위인데도 접지가 풀린다 (접지가 풀리면 StepUPCheck도 거부돼
                // 계단 중간부터 못 올라가는 증상이 된다). 발밑 수직 얇은 레이로 진짜 바닥을 한 번 더 확인한다.
                if (Physics.Raycast(point2, Vector3.down, out RaycastHit fallbackHit, Radius + probeDistance + SkinWidth, GroundMask, IgnoreTrigger)
                    && Vector3.Angle(Vector3.up, fallbackHit.normal) < MaxSlopeAngle)
                {
                    groundNormal = fallbackHit.normal;
                    isGrounded = true;
                }
                else
                {
                    groundNormal = Vector3.up;
                    isGrounded = false;
                }
            }
        }
        else
        {
            groundNormal = Vector3.up;
            isGrounded = false;
        }
    }

    // 이동 방향 앞에 계단/턱이 있고 그 위로 오를 수 있으면 true와 함께 턱 높이(stepHeight)를 반환한다.
    private bool StepUPCheck(Vector3 lowPos, Vector3 direction, Vector3 hitPoint, out float stepHeight)
    {
        stepHeight = 0f;

        if (StepOffset <= 0f) return false;
        if (!isGrounded || direction.y > 0.1f) return false;

        // 발밑(캡슐 최하단)과 그 높이
        Vector3 lowestPoint = lowPos - transform.up * Radius;
        float footY = lowestPoint.y;

        // 탐지 방향은 수평 이동 방향(플레이어가 가려는 쪽). 항상 크기가 있어 낮은 턱/높은 턱 모두 안정적이다.
        // (벽 법선 기반은 낮은 턱에서 모서리 법선이 수직으로 잡혀 수평 방향이 망가졌다.)
        Vector3 stepDir = new Vector3(direction.x, 0f, direction.z);
        if (stepDir.sqrMagnitude < 0.0001f) return false;
        stepDir = stepDir.normalized;

        // 다운 스캔: 접촉점(hitPoint) 너머 계단 윗면 위에서 아래로 쏴 계단 윗면을 찾는다.
        // 모든 기준 높이는 발밑 footY 기준이라, 캐릭터가 계단을 올라가면 판정 범위도 함께 올라간다(항상 '현재 발밑 + StepOffset'까지).
        Vector3 scanXZ = new Vector3(hitPoint.x, 0f, hitPoint.z) + stepDir * (SkinWidth + 0.05f);
        Vector3 downRayPos = new Vector3(scanXZ.x, footY + StepOffset + SkinWidth, scanXZ.z);

        // 여기서 찾는 것은 '올라설 면'이므로 GroundMask로 본다. 무릎 꿇은 적처럼 낮게 걸리는 대상이
        // CollisionLayer에만 있고 GroundMask에 없으면, 벽처럼 막히기만 하고 그 위로는 올라가지 않는다.
        if (!Physics.Raycast(downRayPos, Vector3.down, out RaycastHit downHit, StepOffset + SkinWidth * 2f, GroundMask, IgnoreTrigger))
            return false; // 계단 윗면 없음(=진짜 벽 또는 틈) -> 오르지 않는다.

        if (Vector3.Angle(Vector3.up, downHit.normal) > MaxSlopeAngle) return false; // 윗면이 너무 가파르면 못 오름.

        stepHeight = Mathf.Max(0f, downHit.point.y - footY);
        if (stepHeight > StepOffset + SkinWidth) return false; // StepOffset보다 높으면 계단이 아니라 벽으로 취급.

        // 머리 위 여유 체크: 올라설 계단 윗면 위로 캡슐 높이만큼 공간이 있는지 본다.
        // (예전엔 '정면으로 멀리' 쏘는 벽 체크라, 계단에 들어서면 두 칸 위 계단의 옆면을 벽으로 오인해
        //  일정 높이 이상 못 올라갔다. 머리 위만 보면 계단은 위가 뚫려 있어 통과하고, 낮은 천장/처마 밑에서만 막힌다.)
        // 머리 위 여유는 GroundMask가 아니라 CollisionLayer로 본다 - 밟을 수 없는 것(적 등)이라도
        // 머리 위를 막고 있으면 올라설 공간이 없는 건 마찬가지다.
        Vector3 stepTop = new Vector3(scanXZ.x, downHit.point.y, scanXZ.z);
        if (Physics.Raycast(stepTop + Vector3.up * SkinWidth, Vector3.up, Height - SkinWidth * 2f, CollisionLayer, IgnoreTrigger))
            return false;

        return true;
    }

    // 접지 상태에서 하강 중일 때, StepOffset 이내의 낮은 지면 차이를 아래로 붙여준다(계단 내려가기 등에서 공중에 뜨지 않게).
    private void SnapDown(ref Vector3 currentPosition, Vector3 velocity)
    {
        GetCapsulePoints(currentPosition, out Vector3 point1, out Vector3 point2);

        float castOriginOffset = StepOffset + SkinWidth;
        Vector3 castOrigin = point2 + Vector3.up * castOriginOffset;

        // StepOffset만큼의 낙차까지 감지할 수 있게 사거리를 잡는다(그 이하 턱은 붙여 내리고, 그 이상은 정상 낙하).
        float castDistance = castOriginOffset + StepOffset + SkinWidth + 0.1f;

        // 얇은 중심 레이가 아니라 캡슐 바닥과 같은 반지름의 스피어캐스트로 '실제 발이 닿을 면'을 찾는다.
        // 중심 레이는 캡슐 중심 한 점만 보므로, 스텝업 직후처럼 캡슐 일부만 계단 위에 걸친 상태에서
        // 중심 아래의 낮은 바닥을 보고 방금 올린 캐릭터를 도로 끌어내렸다 (끌어내림<->스텝업 반복 = 턱을 비벼야 겨우 올라가고, 계단 연속 등반이 막히는 증상).
        // 붙여 내릴 대상도 '설 수 있는 면'이어야 하므로 GroundMask를 쓴다
        // (적 위에서 SnapDown이 걸리면 접지가 되살아나 다시 올라탄 상태가 된다).
        if (Physics.SphereCast(castOrigin, Radius, Vector3.down, out RaycastHit snapHit, castDistance, GroundMask, IgnoreTrigger))
        {
            float snapAngle = Vector3.Angle(Vector3.up, snapHit.normal);

            // 모서리(급경사 법선)에 걸친 동안은 스냅하지 않는다 - 스텝업 직후의 걸침 상태를 보존해 끌어내림을 막고,
            // 캡슐이 완전히 계단 위로 넘어가 평평한 면이 잡히는 순간 자연스럽게 붙는다.
            if (snapAngle <= MaxSlopeAngle)
            {
                float actualDrop = snapHit.distance - castOriginOffset - SkinWidth;
                float dropDistance = Mathf.Max(0f, actualDrop);

                currentPosition += Vector3.down * dropDistance;
                isGrounded = true;
            }
        }
    }

    // 선택 시 캡슐 형태(위/아래 구 + 옆선)를 기즈모로 그려 콜라이더 크기를 눈으로 확인한다.
    private void OnDrawGizmosSelected()
    {
        GetCapsulePoints(transform.position, out Vector3 p1, out Vector3 p2);
        Gizmos.color = Color.green;
        Gizmos.DrawWireSphere(p1, Radius);
        Gizmos.DrawWireSphere(p2, Radius);
        Gizmos.DrawLine(p1 + transform.right * Radius, p2 + transform.right * Radius);
        Gizmos.DrawLine(p1 - transform.right * Radius, p2 - transform.right * Radius);
    }
}
