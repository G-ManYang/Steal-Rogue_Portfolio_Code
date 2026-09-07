using UnityEngine;

/// <summary>
/// 작성자 : 김형진
/// 로비에서 참가자 셀(LobbyPlayerCell)이 들어갈 자리를 알려주는 표지판.
///
/// 그리는 일도, 자리를 잡아주는 일도 하지 않는다 - 셀은 스폰되면서 자기 UI를 직접 들고 오고,
/// 칸의 위치·크기는 이 오브젝트에 붙은 레이아웃(GridLayoutGroup 등)이 정한다.
/// 여기서 답하는 것은 "그 셀을 누구 밑에 넣을 것인가" 하나뿐이다.
///
/// 이런 표지판이 따로 필요한 이유: UI는 Canvas 아래에 있어야 그려지는데, 네트워크로 스폰된
/// 오브젝트는 부모 없이 태어나므로 씬 쪽에서 붙을 곳을 알려줄 누군가가 있어야 한다.
///
/// 정적 접근을 두는 이유: 셀은 런타임에 스폰돼 인스펙터로 이 컴포넌트를 참조할 수 없다.
/// (PlayerNetworkAuthority.LocalPlayerVitals와 같은 이유·같은 방식이다.)
/// </summary>
public class LobbyPlayerSlots : MonoBehaviour
{
    /// <summary>지금 씬에 있는 자리 표지판. 로비 씬이 아니면 null이다.</summary>
    public static LobbyPlayerSlots Instance { get; private set; }

    [Tooltip("참가자 셀이 들어갈 부모. 비우면 이 오브젝트 자신을 쓴다. " +
             "칸 배치는 여기 붙은 레이아웃 그룹이 담당하므로 셀은 순서만 맞춰 들어간다.")]
    [SerializeField] private RectTransform _cellContainer;

    /// <summary>참가자 셀이 들어갈 부모. 인스펙터가 비어 있으면 이 오브젝트 자신이다.</summary>
    public RectTransform CellContainer => _cellContainer != null ? _cellContainer : transform as RectTransform;

    #region LifeCycle

    private void Awake()
    {
        Instance = this;
    }


    private void OnDestroy()
    {
        // 내가 등록한 것이 아직 걸려 있을 때만 지운다 - 씬 전환으로 새 표지판이 먼저 들어섰다면 그쪽을 지우면 안 된다.
        if (Instance == this) Instance = null;
    }

    #endregion
}
