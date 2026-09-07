using System.Collections.Generic;
using UnityEngine;

/// <summary>
/// 작성자 : 김형진
/// 이펙트 프리팹을 풀링해서 재생하는 싱글톤. 프리팹 참조 자체를 풀의 키로 쓴다.
///
/// 이펙트 "목록"(enum·중앙 테이블)을 이 클래스가 들지 않는 것이 설계의 핵심이다.
/// 목록을 중앙에 두면 여러 작업자가 같은 파일을 동시에 고치게 되고, 특히 enum은 인스펙터에
/// int로 직렬화되기 때문에 각자 끝에 항목을 추가한 뒤 머지하면 같은 정수를 갖게 되어
/// 컴파일은 통과하는데 이펙트만 뒤바뀌는 조용한 버그가 된다.
/// 어떤 이펙트를 쓸지는 각 사용처(캐릭터·무기 프리팹)가 인스펙터로 들고 있고,
/// 이 클래스는 넘겨받은 프리팹을 생성·재사용·반납하는 일만 한다.
///
/// 회수된 인스턴스는 이 오브젝트의 자식으로 보관한다. 캐릭터 계층에 두면 적이 풀로 반납될 때
/// (Enemy.ReturnToPool) 재생 중이던 이펙트까지 같이 사라지기 때문이다.
/// </summary>
public class EffectSpawner : MonoBehaviour
{
    public static EffectSpawner Instance { get; private set; }

    [Tooltip("풀에 남은 인스턴스가 없을 때 한 번에 미리 만들어 둘 개수.")]
    [SerializeField] private int _growCount = 4;

    [Tooltip("파티클이 없어 재생 길이를 알 수 없는 이펙트를 회수하기까지의 시간(초).")]
    [SerializeField] private float _fallbackLifetime = 2f;

    // 프리팹 참조 -> 그 프리팹으로 만든 대기 인스턴스들. 키가 프리팹이라 별도 id가 필요 없다.
    private readonly Dictionary<GameObject, Queue<EffectInstance>> _pools = new Dictionary<GameObject, Queue<EffectInstance>>();

    private Transform _poolRoot;

    #region LifeCycle

    private void Awake()
    {
        if (Instance != null && Instance != this)
        {
            Destroy(gameObject);
            return;
        }

        Instance = this;
        _poolRoot = transform;
    }


    private void OnDestroy()
    {
        if (Instance == this) Instance = null;
    }

    #endregion


    #region Play

    /// <summary>
    /// 이펙트를 지정 위치·회전으로 재생한다. 재생이 끝나면 자동으로 풀에 반납된다.
    /// </summary>
    /// <param name="prefab">재생할 이펙트 프리팹. 이 참조가 풀의 키가 된다.</param>
    /// <param name="position">재생할 월드 위치.</param>
    /// <param name="rotation">재생할 월드 회전.</param>
    /// <returns>재생을 시작한 인스턴스. 프리팹이 비어 있으면 null.</returns>
    public EffectInstance Play(GameObject prefab, Vector3 position, Quaternion rotation)
    {
        if (prefab == null)
        {
            Debug.LogWarning("[EffectSpawner] 이펙트 프리팹이 비어 있습니다. 호출한 쪽의 인스펙터 연결을 확인하세요.", this);
            return null;
        }

        EffectInstance instance = Take(prefab);

        // 활성화 전에 위치를 잡는다. 순서가 반대면 재사용된 인스턴스가 이전 위치에서 한 프레임 보인다.
        instance.transform.SetPositionAndRotation(position, rotation);
        instance.gameObject.SetActive(true);
        instance.Play();

        return instance;
    }


    /// <summary>회전이 필요 없는 이펙트용 간이 오버로드 (Quaternion.identity로 재생).</summary>
    /// <param name="prefab">재생할 이펙트 프리팹.</param>
    /// <param name="position">재생할 월드 위치.</param>
    /// <returns>재생을 시작한 인스턴스. 프리팹이 비어 있으면 null.</returns>
    public EffectInstance Play(GameObject prefab, Vector3 position)
    {
        return Play(prefab, position, Quaternion.identity);
    }


    /// <summary>
    /// 재생이 끝난 인스턴스를 풀로 되돌린다. EffectInstance가 수명을 다했을 때 스스로 호출한다.
    /// </summary>
    /// <param name="instance">반납할 인스턴스.</param>
    public void Release(EffectInstance instance)
    {
        if (instance == null) return;

        instance.gameObject.SetActive(false);
        instance.transform.SetParent(_poolRoot, false);

        GetPool(instance.PrefabKey).Enqueue(instance);
    }

    #endregion


    #region Pool

    /// <summary>풀에서 비활성 상태의 인스턴스를 하나 꺼낸다. 비어 있으면 먼저 채운다.</summary>
    private EffectInstance Take(GameObject prefab)
    {
        Queue<EffectInstance> pool = GetPool(prefab);

        // 반납된 뒤 외부에서 파괴된 인스턴스가 큐에 남아 있을 수 있다.
        // (이펙트 프리팹에 자동 삭제 스크립트가 들어있으면 비활성 상태로 대기 중이어도 Destroy가 실행된다.)
        // 파괴된 오브젝트는 Unity의 == null이 true로 잡아주므로 여기서 걸러내고 다음 것을 꺼낸다 -
        // 걸러내지 않으면 시체를 그대로 반환해 호출부에서 MissingReferenceException이 난다.
        while (pool.Count > 0)
        {
            EffectInstance pooled = pool.Dequeue();
            if (pooled != null) return pooled;
        }

        Grow(prefab, pool);

        return pool.Dequeue();
    }


    private Queue<EffectInstance> GetPool(GameObject prefab)
    {
        if (!_pools.TryGetValue(prefab, out Queue<EffectInstance> pool))
        {
            pool = new Queue<EffectInstance>();
            _pools.Add(prefab, pool);
        }

        return pool;
    }


    private void Grow(GameObject prefab, Queue<EffectInstance> pool)
    {
        // 인스펙터에서 0으로 두면 아무것도 못 만들고 곧바로 빈 큐를 Dequeue해 예외가 난다. 최소 1개는 보장한다.
        int growCount = Mathf.Max(1, _growCount);

        for (int i = 0; i < growCount; i++)
        {
            GameObject created = Instantiate(prefab, _poolRoot);
            created.SetActive(false);

            // EffectInstance를 여기서 보장한다 - 이펙트 담당자가 프리팹에 스크립트를 붙일 필요 없이
            // 파티클 프리팹만 만들어 어사인하면 되게 하기 위함.
            EffectInstance instance = created.GetComponent<EffectInstance>();
            if (instance == null) instance = created.AddComponent<EffectInstance>();

            instance.Bind(this, prefab, _fallbackLifetime);
            pool.Enqueue(instance);
        }
    }

    #endregion
}
