using UnityEngine;

/// <summary>
/// 작성자 : 김형진
/// KriptoFX VolumetricBloodFX 프리팹을 EffectSpawner의 풀에서 재사용할 수 있게 맞춰주는 어댑터.
/// 에셋을 직접 고치면 업데이트 시 유실되므로, 바깥에서 보정하는 방식을 택했다.
///
/// 처리하는 것은 두 가지다.
/// 1. BFX_ManualAnimationUpdate는 애니메이션이 끝나면 Renderer를 끄는데, 다시 켜주는 코드가 없다.
///    그대로 풀에 넣으면 두 번째 사용부터 분출 메시가 보이지 않는다. OnEnable에서 초기 상태로 되돌린다.
///    (데칼 쪽은 BFX_ShaderProperies가 OnEnable에서 스스로 되살리므로 건드리지 않는다.)
/// 2. 이 프리팹에는 파티클이 없어 EffectInstance가 재생 길이를 추론할 수 없다.
///    IEffectDuration으로 핏자국 지속 시간을 직접 알려준다.
///
/// 겸해서 게임 톤에 맞는 값을 BFX_BloodSettings에 주입한다. 에셋 기본값은 한 번 크게 보여주는 연출
/// 기준이라(핏자국 30초), 타격마다 나오는 이펙트에 그대로 쓰면 바닥에 자국이 계속 쌓인다.
/// </summary>
public class BloodEffectAdapter : MonoBehaviour, IEffectDuration
{
    [Tooltip("값을 주입할 원본 설정 컴포넌트. 비우면 자식 계층에서 자동 탐색한다.")]
    [SerializeField] private BFX_BloodSettings _bloodSettings;

    [Header("게임 톤 설정 (BFX_BloodSettings에 주입)")]
    [Tooltip("핏자국이 남아있는 시간(초). 타격마다 나오는 이펙트라 원본 기본값(30초)보다 짧게 잡는다.")]
    [Range(MinDecalLifeTime, MaxDecalLifeTime)]
    [SerializeField] private float _decalLifeTime = 5f;

    [Tooltip("분출 애니메이션 재생 속도. 1이 원본 속도다.")]
    [SerializeField] private float _animationSpeed = 1f;

    [Tooltip("이펙트 자체 발광 세기.")]
    [Range(0f, 1f)]
    [SerializeField] private float _lightIntensity = 1f;

    /// <summary>BFX_BloodSettings.DecalLifeTimeSeconds가 허용하는 범위. 원본 Range 특성과 맞춰둔다.</summary>
    private const float MinDecalLifeTime = 5f;
    private const float MaxDecalLifeTime = 1000f;

    // 프리팹이 조립된 시점의 Renderer 활성 상태. 일괄로 켜지 않고 이 상태로 되돌린다
    // (원래 꺼둔 채 조립된 Renderer를 실수로 켜지 않기 위함).
    private Renderer[] _renderers;
    private bool[] _rendererEnabledOnAwake;

    /// <summary>EffectInstance가 반납 시점을 계산할 때 쓴다. 핏자국이 가장 늦게까지 남으므로 그 값을 따른다.</summary>
    public float EffectDuration => _decalLifeTime;

    #region LifeCycle

    private void Awake()
    {
        if (_bloodSettings == null) _bloodSettings = GetComponentInChildren<BFX_BloodSettings>(true);

        CacheRendererStates();
    }


    private void OnEnable()
    {
        ApplySettings();
        RestoreRenderers();
    }

    #endregion


    #region Pool Reset

    private void CacheRendererStates()
    {
        _renderers = GetComponentsInChildren<Renderer>(true);
        _rendererEnabledOnAwake = new bool[_renderers.Length];

        for (int i = 0; i < _renderers.Length; i++)
        {
            _rendererEnabledOnAwake[i] = _renderers[i].enabled;
        }
    }


    /// <summary>이전 재생이 끝나며 꺼진 Renderer를 조립 당시 상태로 되돌린다.</summary>
    private void RestoreRenderers()
    {
        for (int i = 0; i < _renderers.Length; i++)
        {
            if (_renderers[i] == null) continue;

            _renderers[i].enabled = _rendererEnabledOnAwake[i];
        }
    }

    #endregion


    #region Settings

    /// <summary>
    /// 게임 톤 값을 원본 설정에 밀어 넣는다. 에셋 스크립트들이 매 프레임 이 컴포넌트를 읽으므로,
    /// 재생이 시작되기 전인 OnEnable에서 넣으면 이번 재생부터 반영된다.
    /// </summary>
    private void ApplySettings()
    {
        if (_bloodSettings == null)
        {
            Debug.LogWarning($"[{gameObject.name}] BFX_BloodSettings를 찾지 못했습니다. 프리팹 구성을 확인하세요.", this);
            return;
        }

        _bloodSettings.DecalLifeTimeSeconds = _decalLifeTime;
        _bloodSettings.AnimationSpeed = _animationSpeed;
        _bloodSettings.LightIntensityMultiplier = _lightIntensity;
    }

    #endregion
}
