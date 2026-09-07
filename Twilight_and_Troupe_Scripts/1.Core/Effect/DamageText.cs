using System.Collections;
using TMPro;
using UnityEngine;

/// <summary>
/// 작성자 : 김형진
/// 피격 시 월드 공간에 뜨는 데미지 숫자. 위로 떠오르며 서서히 사라지고, 항상 카메라를 향한다.
/// 생성·반납은 EffectSpawner가 맡고, 이 클래스는 한 번의 표시 연출만 담당한다.
/// 재생 길이를 파티클로 알 수 없으므로 IEffectDuration으로 직접 알려준다.
/// </summary>
public class DamageText : MonoBehaviour, IEffectDuration
{
    [Header("References")]
    [Tooltip("숫자를 표시할 텍스트. 비우면 자식 계층에서 자동 탐색한다.")]
    [SerializeField] private TMP_Text _text;
    [Tooltip("바라볼 카메라. 비우면 PlayerNetworkAuthority.LocalPlayerCamera(로컬로 확정된 카메라)를 쓰고, 그마저 없으면 Camera.main으로 폴백한다.")]
    [SerializeField] private Camera _targetCamera;

    [Header("Motion")]
    [Tooltip("표시 후 사라지기까지의 시간(초).")]
    [SerializeField] private float _duration = 1f;
    [Tooltip("표시되는 동안 위로 떠오르는 거리(m).")]
    [SerializeField] private float _riseDistance = 1f;
    [Tooltip("시간에 따른 투명도. 1이 완전 불투명이다.")]
    [SerializeField] private AnimationCurve _alphaCurve = AnimationCurve.EaseInOut(0f, 1f, 1f, 0f);

    private Vector3 _startPosition;
    private Coroutine _playRoutine;

    /// <summary>EffectInstance가 반납 시점을 계산할 때 쓴다.</summary>
    public float EffectDuration => _duration;

    #region LifeCycle

    private void Awake()
    {
        if (_text == null) _text = GetComponentInChildren<TMP_Text>(true);

        // 카메라는 여기서 캐싱하지 않는다 - 이 오브젝트는 EffectSpawner가 풀링해서 재사용하므로
        // Awake는 딱 한 번만 돈다. 2인 세션에서는 Camera.main이 어느 플레이어의 카메라를 줄지
        // 신뢰할 수 없어(둘 다 존재), 한 번 잘못 캐싱되면 그 세션 내내 안 고쳐진다.
        // 대신 Billboard()에서 매 프레임 다시 확인한다 - 인스펙터로 직접 지정된 값이 있으면 그걸 우선한다.
    }


    private void LateUpdate()
    {
        Billboard();
    }


    private void OnDisable()
    {
        _playRoutine = null;
    }

    #endregion


    #region Show

    /// <summary>
    /// 데미지 숫자를 표시하고 연출을 시작한다. 위치는 호출 전에 EffectSpawner가 잡아둔 상태여야 한다.
    /// </summary>
    /// <param name="amount">표시할 데미지. 소수점은 반올림해 정수로 보여준다.</param>
    public void Show(float amount)
    {
        if (_text != null) _text.text = Mathf.RoundToInt(amount).ToString();

        _startPosition = transform.position;

        if (_playRoutine != null) StopCoroutine(_playRoutine);
        _playRoutine = StartCoroutine(Co_Play());
    }

    #endregion


    #region Motion

    private IEnumerator Co_Play()
    {
        float elapsed = 0f;

        // 시작 프레임의 상태를 먼저 반영해, 재사용된 인스턴스가 이전 연출의 끝 상태로 한 프레임 보이지 않게 한다.
        ApplyProgress(0f);

        while (elapsed < _duration)
        {
            elapsed += Time.deltaTime;
            ApplyProgress(Mathf.Clamp01(elapsed / _duration));

            yield return null;
        }

        _playRoutine = null;
    }


    private void ApplyProgress(float normalizedTime)
    {
        transform.position = _startPosition + Vector3.up * (_riseDistance * normalizedTime);

        if (_text == null) return;

        Color color = _text.color;
        color.a = _alphaCurve.Evaluate(normalizedTime);
        _text.color = color;
    }


    /// <summary>텍스트가 항상 카메라 정면을 향하게 한다. 카메라를 못 찾았으면 그대로 둔다.</summary>
    private void Billboard()
    {
        // 인스펙터로 직접 지정된 값이 있으면 그걸 최우선한다 (단독 씬 등 명시적 조립).
        // 없으면 "로컬로 확정된" 카메라를 쓴다 - 2인 세션에서 Camera.main은 어느 쪽 카메라인지
        // 신뢰할 수 없다(원격 플레이어의 카메라를 잡을 수 있다). PlayerNetworkAuthority가 없는
        // 완전 단독 실행 상황을 위해 Camera.main을 마지막 폴백으로 둔다.
        Camera camera = _targetCamera != null ? _targetCamera : PlayerNetworkAuthority.LocalPlayerCamera;
        if (camera == null) camera = Camera.main;
        if (camera == null) return;

        transform.forward = camera.transform.forward;
    }

    #endregion
}
