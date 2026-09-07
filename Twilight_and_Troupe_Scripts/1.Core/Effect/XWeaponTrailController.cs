using UnityEngine;
using XftWeapon;

/// <summary>
/// 작성자 : 김형진
/// 무기에 붙은 X-WeaponTrail을 공격 구간에만 켜고 끈다.
/// 트레일은 생성·반납이 아니라 켜고 끄는 지속 연출이라 EffectSpawner를 거치지 않는다.
/// 외부 에셋(XWeaponTrail)을 직접 호출하는 지점을 이 클래스 하나로 모아,
/// 에셋을 교체하더라도 호출부(PlayerController 등)는 그대로 두도록 격리한다.
/// </summary>
public class XWeaponTrailController : MonoBehaviour
{
    [Tooltip("제어할 X-WeaponTrail. 비우면 자식 계층에서 자동 탐색한다.")]
    [SerializeField] private XWeaponTrail _trail;

    [Tooltip("공격이 끝난 뒤 트레일이 사라지기까지의 시간(초). 0이면 즉시 사라진다.")]
    [SerializeField] private float _fadeOutTime = 0.2f;

    // 한 번도 재생하지 않았으면 정지 요청을 무시한다.
    // XWeaponTrail.Deactivate()는 내부 버퍼(mVertexPool)를 참조하는데, 그 버퍼는 Init()에서 만들어진다.
    // 트레일 오브젝트가 비활성으로 조립되면 Start()가 돌지 않아 Init 전이고, 그 상태로 Deactivate가
    // 들어오면 NullReference가 난다. Play()는 Activate()로 Init을 먼저 태우므로 안전하다.
    private bool _hasPlayed;

    #region LifeCycle

    private void Awake()
    {
        // 트레일 오브젝트는 비활성 상태로 조립될 수 있으므로 비활성 포함으로 탐색한다.
        if (_trail == null) _trail = GetComponentInChildren<XWeaponTrail>(true);
    }

    #endregion


    #region Trail

    /// <summary>공격 시작 시 호출한다. 이전 스윙의 잔상이 남아 있으면 초기화하고 새로 시작한다.</summary>
    public void Play()
    {
        if (_trail == null) return;

        // XWeaponTrail.Activate()는 이미 활성 상태면 아무 것도 하지 않고 리턴한다.
        // 그런데 StopSmoothly로 페이드가 시작돼도 페이드가 끝나기 전까지는 활성 상태로 남아 있어서,
        // 콤보 2타에서 Activate만 부르면 이전 페이드가 그대로 진행돼 트레일이 안 보인다.
        // 그래서 Deactivate로 페이드 상태를 리셋한 뒤 다시 켠다.
        _trail.Activate();   // 최초 호출이면 내부 초기화(Init)를 여기서 태운다.
        _trail.Deactivate(); // 남아 있던 페이드 상태 리셋.
        _trail.Activate();   // 이번 스윙 시작.

        _hasPlayed = true;
    }


    /// <summary>공격이 끝났을 때 호출한다. 뚝 끊기지 않도록 서서히 사라진다.</summary>
    public void Stop()
    {
        if (_trail == null || !_hasPlayed) return;

        if (_fadeOutTime <= 0f)
        {
            _trail.Deactivate();
            return;
        }

        _trail.StopSmoothly(_fadeOutTime);
    }


    /// <summary>스태거·사망처럼 연출을 즉시 끊어야 할 때 호출한다.</summary>
    public void StopImmediate()
    {
        if (_trail == null || !_hasPlayed) return;

        _trail.Deactivate();
    }

    #endregion
}
