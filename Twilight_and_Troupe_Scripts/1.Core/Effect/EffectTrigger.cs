using System;
using UnityEngine;

/// <summary>
/// 이름으로 호출할 이펙트 하나. 인스펙터에서 목록으로 편집한다.
/// </summary>
[Serializable]
public class NamedEffect
{
    [Tooltip("호출에 쓸 이름. Animation Event의 String 칸에 이 값을 적는다.")]
    public string Key;

    [Tooltip("재생할 이펙트 프리팹.")]
    public GameObject Prefab;

    [Tooltip("재생 기준이 될 위치. 비우면 이 컴포넌트가 붙은 오브젝트를 기준으로 한다 (무기 끝, 발밑 등을 지정).")]
    public Transform SpawnPoint;

    [Tooltip("기준 위치에서의 오프셋(m). 기준의 회전을 따르므로 z는 앞, y는 위다.")]
    public Vector3 PositionOffset;
}


/// <summary>
/// 작성자 : 김형진
/// 이름을 지정해 이펙트를 재생하는 범용 컴포넌트.
/// 전투 이벤트가 아닌 시점(발검, 스킬 시전, 발자국 등)에 이펙트를 붙일 때 쓴다.
///
/// Animation Event에서 Play(string)를 호출하면 클립의 특정 프레임에 이펙트를 낼 수 있다.
/// 프로젝트 규약상 Inspector의 UnityEvent 연결은 금지지만 Animation Event는 예외다.
/// 코드에서 직접 부를 수도 있다.
///
/// 키가 문자열인 것은 Animation Event가 넘길 수 있는 형식이 제한적이기 때문이다.
/// 오타는 컴파일에 걸리지 않으므로, 찾지 못한 키는 경고 로그로 알린다.
/// </summary>
public class EffectTrigger : MonoBehaviour
{
    [Tooltip("이름으로 호출할 이펙트 목록.")]
    [SerializeField] private NamedEffect[] _effects;

    #region Play

    /// <summary>
    /// 지정한 이름의 이펙트를 재생한다. Animation Event에서 호출하는 것을 전제로 한다.
    /// </summary>
    /// <param name="key">재생할 이펙트의 이름. 목록의 Key와 일치해야 한다.</param>
    public void Play(string key)
    {
        if (_effects == null) return;

        // 테스트 씬처럼 스포너가 없는 경우도 있으므로 조용히 건너뛴다.
        if (EffectSpawner.Instance == null) return;

        for (int i = 0; i < _effects.Length; i++)
        {
            NamedEffect effect = _effects[i];

            if (effect == null || effect.Prefab == null) continue;
            if (effect.Key != key) continue;

            Transform origin = effect.SpawnPoint != null ? effect.SpawnPoint : transform;
            Vector3 position = origin.position + origin.rotation * effect.PositionOffset;

            EffectSpawner.Instance.Play(effect.Prefab, position, origin.rotation);
            return;
        }

        Debug.LogWarning($"[{gameObject.name}] '{key}' 이펙트를 찾지 못했습니다. " +
                         "Animation Event의 String 값과 목록의 Key가 같은지 확인하세요.", this);
    }

    #endregion
}
