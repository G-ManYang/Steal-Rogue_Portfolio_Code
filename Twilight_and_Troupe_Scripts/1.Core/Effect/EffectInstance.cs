using System.Collections;
using System.Collections.Generic;
using UnityEngine;

/// <summary>
/// 작성자 : 김형진
/// 풀에서 꺼내 재생 중인 이펙트 하나의 런타임 상태(Info)를 관리한다.
/// 정적 원본은 프리팹 자체이고, 이 컴포넌트는 "지금 재생 중인 인스턴스"만 다룬다.
/// EffectSpawner가 생성 시점에 자동으로 붙이므로 프리팹에 미리 붙여둘 필요는 없다.
/// </summary>
public class EffectInstance : MonoBehaviour
{
    // 재생 대상. 자식 파티클은 Play(true)가 함께 재생시키므로 최상위 파티클만 담는다.
    private ParticleSystem[] _rootParticles;

    private EffectSpawner _owner;
    private GameObject _prefabKey;
    private float _lifetime;
    private Coroutine _releaseRoutine;

    /// <summary>이 인스턴스를 만들어낸 원본 프리팹. 반납 시 어느 풀로 돌아갈지 결정한다.</summary>
    public GameObject PrefabKey => _prefabKey;

    #region LifeCycle

    private void OnDisable()
    {
        // 씬 전환 등으로 꺼지면 진행 중이던 반납 대기는 의미가 없다.
        // (코루틴은 비활성화 시 어차피 멈추므로 참조만 정리한다.)
        _releaseRoutine = null;
    }

    #endregion


    #region Bind

    /// <summary>
    /// 생성 직후 EffectSpawner가 1회 호출해 소속 풀과 재생 길이를 확정한다.
    /// </summary>
    /// <param name="owner">반납할 대상 스포너.</param>
    /// <param name="prefabKey">이 인스턴스의 원본 프리팹.</param>
    /// <param name="fallbackLifetime">파티클이 없어 길이를 알 수 없을 때 쓸 수명(초).</param>
    public void Bind(EffectSpawner owner, GameObject prefabKey, float fallbackLifetime)
    {
        _owner = owner;
        _prefabKey = prefabKey;

        ParticleSystem[] allParticles = GetComponentsInChildren<ParticleSystem>(true);

        _rootParticles = CollectRootParticles(allParticles);

        // 자체 연출로 길이가 정해지는 이펙트(데미지 텍스트 등)는 그 값을 우선한다.
        IEffectDuration customDuration = GetComponentInChildren<IEffectDuration>(true);

        _lifetime = customDuration != null
            ? customDuration.EffectDuration
            : CalculateLifetime(allParticles, fallbackLifetime);
    }

    #endregion


    #region Play

    /// <summary>이펙트를 처음부터 재생하고, 재생 길이만큼 뒤에 풀로 반납한다.</summary>
    public void Play()
    {
        for (int i = 0; i < _rootParticles.Length; i++)
        {
            // 재사용 인스턴스라 이전 재생의 잔여 파티클을 먼저 지운다.
            _rootParticles[i].Clear(true);
            _rootParticles[i].Play(true);
        }

        if (_releaseRoutine != null) StopCoroutine(_releaseRoutine);
        _releaseRoutine = StartCoroutine(Co_ReleaseAfterLifetime());
    }

    #endregion


    #region Lifetime

    /// <summary>
    /// 부모 계층에 다른 파티클이 없는 최상위 파티클만 골라낸다.
    /// 전부에 Play를 호출하면 자식이 두 번 재생돼 파티클 수가 어긋난다.
    /// </summary>
    private ParticleSystem[] CollectRootParticles(ParticleSystem[] allParticles)
    {
        List<ParticleSystem> roots = new List<ParticleSystem>();

        for (int i = 0; i < allParticles.Length; i++)
        {
            Transform parent = allParticles[i].transform.parent;

            if (parent == null || parent.GetComponentInParent<ParticleSystem>() == null)
            {
                roots.Add(allParticles[i]);
            }
        }

        return roots.ToArray();
    }


    /// <summary>
    /// 파티클의 지속시간 + 최대 수명 중 가장 긴 값을 재생 길이로 삼는다.
    /// 파티클이 하나도 없는 이펙트(메시·데칼 등)는 판단 근거가 없으므로 폴백 값을 쓴다.
    /// </summary>
    private float CalculateLifetime(ParticleSystem[] allParticles, float fallbackLifetime)
    {
        float longest = 0f;

        for (int i = 0; i < allParticles.Length; i++)
        {
            ParticleSystem.MainModule main = allParticles[i].main;
            float duration = main.duration + main.startLifetime.constantMax;

            if (duration > longest) longest = duration;
        }

        return longest > 0f ? longest : fallbackLifetime;
    }


    private IEnumerator Co_ReleaseAfterLifetime()
    {
        yield return new WaitForSeconds(_lifetime);

        _releaseRoutine = null;
        _owner.Release(this);
    }

    #endregion
}
