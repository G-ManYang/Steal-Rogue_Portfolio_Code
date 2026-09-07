using UnityEngine;

/// <summary>
/// 작성자 : 김형진
/// 인게임 씬에 놓인 적 배치 목록. 이 컴포넌트를 인게임 씬 어딘가에 하나 두고 칸을 채운다.
/// 한 칸(EnemySpawnEntry)이 "어디에 / 어떤 적을 / 어디를 순찰하게"를 함께 들고 있다.
///
/// TTNetworkManager가 이 배치를 직접 들고 있지 못하는 이유:
/// 그 매니저는 로비 씬에 놓여 dontDestroyOnLoad로 씬을 넘나든다. 인스펙터 참조는 같은 씬 안에서만
/// 성립하므로, 다른 씬(인게임)의 트랜스폼을 가리키게 할 수 없다 - 실제로 매니저를 로비로 옮긴 순간
/// 기존 스폰 지점 참조가 전부 빈 칸이 됐다.
///
/// 그래서 "지점을 아는 쪽"인 인게임 씬이 스스로 등록하고, 매니저는 씬 전환이 끝난 뒤 이걸 찾아 쓴다.
/// (LobbyPlayerSlots.Instance와 같은 이유·같은 방식이다.)
/// </summary>
public class EnemySpawnPoints : MonoBehaviour
{
    /// <summary>지금 씬에 있는 적 배치 목록. 인게임 씬이 아니면 null이다.</summary>
    public static EnemySpawnPoints Instance { get; private set; }

    [Tooltip("적 배치 칸들. 지점이 비어 있는 칸은 스폰 때 건너뛴다.")]
    [SerializeField] private EnemySpawnEntry[] _entries;

    /// <summary>등록된 배치 칸들. 하나도 없으면 빈 배열이 아니라 null일 수 있으니 호출부가 확인한다.</summary>
    public EnemySpawnEntry[] Entries => _entries;

    private void Awake()
    {
        Instance = this;
    }


    private void OnDestroy()
    {
        // 내가 등록한 것이 아직 걸려 있을 때만 지운다 - 씬 전환으로 새 목록이 먼저 들어섰다면 그쪽을 지우면 안 된다.
        if (Instance == this) Instance = null;
    }
}
