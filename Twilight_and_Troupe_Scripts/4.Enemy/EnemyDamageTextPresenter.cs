using UnityEngine;

/// <summary>
/// 작성자 : 김형진
/// 적이 데미지를 받을 때 머리 위에 데미지 숫자를 띄운다.
/// 데미지 수치는 CombatVitals.OnDamaged가 알려주므로 맞은 쪽에서 구독한다
/// (때린 쪽인 WeaponHitBox는 계산 전 값만 알고 최종 데미지를 모른다).
/// 텍스트 오브젝트 자체는 EffectSpawner가 관리하므로, 적이 풀로 반납돼도 떠 있던 숫자는 사라지지 않는다.
/// </summary>
[RequireComponent(typeof(EnemyCombatVitals))]
public class EnemyDamageTextPresenter : MonoBehaviour
{
    [Tooltip("구독할 전투 수치 컴포넌트. 비우면 같은 오브젝트에서 자동 탐색한다.")]
    [SerializeField] private EnemyCombatVitals _vitals;

    [Tooltip("띄울 데미지 텍스트 프리팹. 비어 있으면 아무 것도 표시하지 않는다.")]
    [SerializeField] private GameObject _damageTextPrefab;

    [Tooltip("적 기준 표시 위치 오프셋(m). 머리 위로 올리는 데 쓴다.")]
    [SerializeField] private Vector3 _spawnOffset = new Vector3(0f, 2f, 0f);

    [Tooltip("연속 피격 시 숫자가 겹치지 않도록 좌우/앞뒤로 흩뿌리는 범위(m).")]
    [SerializeField] private float _scatterRadius = 0.3f;

    #region LifeCycle

    private void Awake()
    {
        if (_vitals == null) _vitals = GetComponent<EnemyCombatVitals>();
    }


    private void OnEnable()
    {
        _vitals.OnDamaged += HandleDamaged;
    }


    private void OnDisable()
    {
        _vitals.OnDamaged -= HandleDamaged;
    }

    #endregion


    #region Damage Text

    /// <summary>CombatVitals가 최종 데미지를 차감한 직후 통지받아 숫자를 띄운다.</summary>
    private void HandleDamaged(float amount, Transform attacker)
    {
        if (_damageTextPrefab == null) return;

        // 테스트 씬처럼 스포너가 없는 경우도 있으므로 조용히 건너뛴다 (전투 자체는 계속되어야 한다).
        if (EffectSpawner.Instance == null) return;

        EffectInstance instance = EffectSpawner.Instance.Play(_damageTextPrefab, GetSpawnPosition());
        if (instance == null) return;

        DamageText damageText = instance.GetComponentInChildren<DamageText>(true);
        if (damageText == null)
        {
            Debug.LogWarning($"[{gameObject.name}] 데미지 텍스트 프리팹에 DamageText가 없습니다. 프리팹 구성을 확인하세요.", this);
            return;
        }

        damageText.Show(amount);
    }


    private Vector3 GetSpawnPosition()
    {
        Vector3 scatter = new Vector3(
            Random.Range(-_scatterRadius, _scatterRadius),
            0f,
            Random.Range(-_scatterRadius, _scatterRadius));

        return transform.position + _spawnOffset + scatter;
    }

    #endregion
}
