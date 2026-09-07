using UnityEngine;
using UnityEngine.UI;

/// <summary>
/// 쓰러진 플레이어 위에 떠서 부활 상황을 보여주는 월드 공간 게이지.
/// 바깥 링은 부활 가능한 시간이 얼마나 남았는지를, 안쪽 링은 아군이 부활 게이지를 얼마나 깎았는지를 나타낸다.
/// 다운이 아닐 때는 통째로 꺼두므로 평상시 비용은 없다.
///
/// 위치가 아니라 각도만 카메라에 맞춘다 - 쓰러진 자리에 그대로 붙어 있어야 아군이 어디를 때려야 하는지 읽힌다.
/// 작성자 : 김형진
/// </summary>
public class PlayerDownedGauge : MonoBehaviour
{
    [Header("References")]
    [Tooltip("상태를 읽어올 대상. 비우면 부모 계층에서 찾는다.")]
    [SerializeField] private PlayerController _playerController;
    [Tooltip("게이지 전체를 켜고 끄는 루트. 비워두면 같은 계층의 Canvas를 껐다 켜는 방식으로 동작한다. " +
             "이 스크립트가 붙은 오브젝트 자신을 지정하면 안 된다 - 꺼지는 순간 LateUpdate도 멈춰 다시 켜지지 않는다.")]
    [SerializeField] private GameObject _root;
    [Tooltip("바깥 링 - 부활 가능한 시간이 얼마나 남았는지. Image Type을 Filled로 두어야 한다.")]
    [SerializeField] private Image _timeRing;
    [Tooltip("안쪽 링 - 남은 부활 게이지. 아군이 때릴수록 줄어든다. Image Type을 Filled로 두어야 한다.")]
    [SerializeField] private Image _reviveRing;
    [Tooltip("바라볼 카메라. 비우면 PlayerNetworkAuthority.LocalPlayerCamera(로컬로 확정된 카메라)를 쓰고, 그마저 없으면 Camera.main으로 폴백한다.")]
    [SerializeField] private Camera _targetCamera;

    // _root를 지정하지 않았을 때 대신 껐다 켜는 캔버스. 오브젝트를 비활성화하지 않으므로 이 스크립트는 계속 돈다.
    private Canvas _canvas;

    #region LifeCycle

    private void Awake()
    {
        if (_playerController == null) _playerController = GetComponentInParent<PlayerController>();

        // 카메라는 여기서 캐싱하지 않는다 - 2인 세션에서는 두 플레이어의 카메라가 동시에 존재해
        // Camera.main이 어느 쪽을 줄지 신뢰할 수 없고, Awake 시점에는 아직 로컬/원격 판정 전이다.
        // 대신 Billboard()에서 매 프레임 다시 확인한다 (DamageText와 같은 이유).

        // 자기 자신을 루트로 지정하면 꺼지는 순간 이 스크립트도 멈춰 되살아나지 못한다. 그 배선은 무효로 돌린다.
        if (_root == gameObject)
        {
            Debug.LogWarning($"[{name}] PlayerDownedGauge의 Root에 자기 자신을 지정할 수 없습니다. Canvas를 껐다 켜는 방식으로 대체합니다.", this);
            _root = null;
        }

        if (_root == null) _canvas = GetComponentInParent<Canvas>();

        SetVisible(false);
    }


    // 카메라가 이번 프레임의 위치로 옮겨간 뒤에 각도를 맞춰야 한 프레임 늦게 따라오는 떨림이 없다.
    private void LateUpdate()
    {
        if (_playerController == null) return;

        if (!_playerController.IsDowned)
        {
            SetVisible(false);
            return;
        }

        SetVisible(true);
        UpdateFills();
        Billboard();
    }

    #endregion


    #region Gauge

    private void UpdateFills()
    {
        if (_timeRing != null)
        {
            _timeRing.fillAmount = GetRatio(_playerController.DownedRemainingTime, _playerController.DownedTotalTime);
        }

        if (_reviveRing != null)
        {
            _reviveRing.fillAmount = GetRatio(_playerController.ReviveGauge, _playerController.ReviveGaugeMax);
        }
    }


    /// <summary>비율을 0~1로 환산한다. 총량이 0이면(설정 누락) 가득 찬 것으로 본다 - 빈 링이 깜빡이는 것보다 낫다.</summary>
    private float GetRatio(float current, float max)
    {
        if (max <= 0f) return 1f;

        return Mathf.Clamp01(current / max);
    }


    private void Billboard()
    {
        // 인스펙터로 직접 지정된 값이 있으면 그걸 최우선한다 (단독 씬 등 명시적 조립).
        // 없으면 "로컬로 확정된" 카메라를 쓴다 - 2인 세션에서 Camera.main은 원격 플레이어의 카메라를
        // 잡을 수 있다. PlayerNetworkAuthority가 없는 완전 단독 실행을 위해 Camera.main을 마지막 폴백으로 둔다.
        Camera camera = _targetCamera != null ? _targetCamera : PlayerNetworkAuthority.LocalPlayerCamera;
        if (camera == null) camera = Camera.main;
        if (camera == null) return;

        transform.forward = camera.transform.forward;
    }


    private void SetVisible(bool isVisible)
    {
        if (_root != null)
        {
            if (_root.activeSelf != isVisible) _root.SetActive(isVisible);
            return;
        }

        if (_canvas == null) return;
        if (_canvas.enabled != isVisible) _canvas.enabled = isVisible;
    }

    #endregion
}
