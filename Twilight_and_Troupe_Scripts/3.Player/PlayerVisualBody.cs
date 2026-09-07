using UnityEngine;

/// <summary>
/// 외형(Visual) 프리팹이 자기 몸 치수를 선언하는 컴포넌트.
/// 캐릭터마다 체형이 달라 같은 캡슐로는 맞지 않으므로, 치수를 외형 쪽이 들고 있다가
/// Player가 외형을 붙인 뒤 읽어서 KinematicCharacterController에 적용한다.
///
/// 본에서 자동 측정하지 않고 값을 적어두는 방식을 쓰는 이유:
/// 캡슐이 미묘하게 틀리면 에러 없이 "벽에 끼인다 / 계단을 못 오른다" 같은 증상으로만 나타나
/// 원인을 되짚기 어렵다. 값을 눈으로 보고 기즈모로 확인할 수 있게 둔다.
/// Author: 김형진
/// </summary>
public class PlayerVisualBody : MonoBehaviour
{
    /// <summary>기즈모에서 캡슐 위/아래 반구를 그릴 때 쓰는 최소 몸통 길이. 반지름의 2배보다 작으면 구 하나로 본다.</summary>
    private const float MinBodySegment = 0f;

    [Header("Capsule (이동/충돌 판정에 쓰는 몸 크기)")]
    [Tooltip("몸의 반지름(m). 어깨가 아니라 '벽에 닿는 폭' 기준으로 잡는다 - 너무 크면 좁은 길에 끼고, 너무 작으면 벽을 파고든다.")]
    [SerializeField] private float _radius = 0.3f;

    [Tooltip("캡슐 전체 높이(m). 발끝부터 머리끝까지. 천장 판정과 계단 오르기에 함께 쓰인다.")]
    [SerializeField] private float _height = 2.4f;

    [Tooltip("캡슐 중심의 로컬 오프셋. 발이 원점이면 보통 (0, 높이/2, 0)이 된다.")]
    [SerializeField] private Vector3 _center = new Vector3(0f, 1.2f, 0f);

    /// <summary>몸의 반지름.</summary>
    public float Radius => _radius;

    /// <summary>캡슐 전체 높이.</summary>
    public float Height => _height;

    /// <summary>캡슐 중심의 로컬 오프셋.</summary>
    public Vector3 Center => _center;


#if UNITY_EDITOR
    /// <summary>
    /// 선언한 치수를 씬 뷰에 그려 캐릭터 모델과 맞는지 눈으로 확인할 수 있게 한다.
    /// 값을 직접 적는 방식이라 이 확인 수단이 없으면 틀린 값을 알아채기 어렵다.
    /// </summary>
    private void OnDrawGizmosSelected()
    {
        Gizmos.color = Color.green;
        Gizmos.matrix = transform.localToWorldMatrix;

        // 캡슐의 위/아래 반구 중심. 몸통이 반지름 두 배보다 짧으면 두 중심이 겹쳐 구 하나로 보인다.
        float halfSegment = Mathf.Max(MinBodySegment, _height * 0.5f - _radius);
        Vector3 top = _center + Vector3.up * halfSegment;
        Vector3 bottom = _center - Vector3.up * halfSegment;

        Gizmos.DrawWireSphere(top, _radius);
        Gizmos.DrawWireSphere(bottom, _radius);

        // 두 반구를 잇는 몸통 윤곽 (앞뒤/좌우 네 줄).
        Gizmos.DrawLine(top + Vector3.right * _radius, bottom + Vector3.right * _radius);
        Gizmos.DrawLine(top - Vector3.right * _radius, bottom - Vector3.right * _radius);
        Gizmos.DrawLine(top + Vector3.forward * _radius, bottom + Vector3.forward * _radius);
        Gizmos.DrawLine(top - Vector3.forward * _radius, bottom - Vector3.forward * _radius);
    }
#endif
}
