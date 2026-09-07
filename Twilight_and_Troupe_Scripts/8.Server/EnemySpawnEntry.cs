using System;
using UnityEngine;

/// <summary>
/// 작성자 : 김형진
/// 인게임 씬에 적 하나를 배치하는 한 칸의 설정. "어디에 / 어떤 적을 / 어디를 순찰하게"를 한 묶음으로 둔다.
///
/// 위치를 잡는 용도로만 쓴다 - 스폰하는 쪽이 이 칸에서 프리팹·지점·순찰 포인트를 읽어가고,
/// 그 뒤로는 이 오브젝트를 다시 참조하지 않는다. 스폰 자체는 TTNetworkManager가 한다.
///
/// 순찰 포인트가 여기 있는 이유:
/// 순찰 지점은 씬에 놓인 트랜스폼인데, 스폰되는 적은 프리팹이라 인스펙터로 씬 오브젝트를 가리킬 수 없다.
/// 그래서 지점을 아는 쪽(씬)이 들고 있다가 스폰 직후에 넘겨주는 것 말고는 길이 없다.
/// </summary>
[Serializable]
public class EnemySpawnEntry
{
    [Tooltip("이 지점에 만들 적 프리팹. 비우면 TTNetworkManager의 기본 프리팹을 쓴다. " +
             "NetworkIdentity가 있어야 하고 NetworkManager의 Registered Spawnable Prefabs에도 등록해야 한다.")]
    [SerializeField] private GameObject _enemyPrefab;

    [Tooltip("적이 나타날 지점. 이 트랜스폼의 위치와 각도를 그대로 쓴다. 비어 있으면 이 칸은 건너뛴다.")]
    [SerializeField] private Transform _point;

    [Tooltip("이 적이 돌 순찰 지점들. 비우면 스폰 자리를 지킨다. 경로는 '스폰 -> 위에서부터 순서대로'로 구성된다.")]
    [SerializeField] private Transform[] _patrolPoints;

    /// <summary>이 칸에 지정된 적 프리팹. 지정하지 않았으면 null이며, 호출부가 기본 프리팹으로 대신한다.</summary>
    public GameObject EnemyPrefab => _enemyPrefab;

    /// <summary>적이 나타날 지점. 비어 있으면 null이므로 호출부가 건너뛴다.</summary>
    public Transform Point => _point;

    /// <summary>순찰 지점들. 지정하지 않았으면 null이거나 빈 배열이다.</summary>
    public Transform[] PatrolPoints => _patrolPoints;
}
