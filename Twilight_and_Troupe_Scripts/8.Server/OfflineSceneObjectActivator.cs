using Mirror;
using UnityEngine;
using UnityEngine.SceneManagement;

/// <summary>
/// 작성자 : 김형진
/// 네트워크 세션 없이 단독 실행할 때, Mirror가 꺼둔 씬 네트워크 오브젝트를 도로 켜준다.
///
/// 왜 필요한가:
/// Mirror의 NetworkScenePostProcess는 [PostProcessScene]이라 Play를 누를 때마다 실행되고,
/// 씬에 놓인 NetworkIdentity 오브젝트를 세션 유무와 무관하게 전부 SetActive(false) 한다
/// ("스폰되기 전에 Start/Update가 돌지 않게" 하려는 것). 다시 켜주는 곳은 서버가 도는
/// NetworkServer.SpawnObjects() 하나뿐이라, 세션 없이 씬만 실행하면 영영 꺼진 채로 남는다.
/// 그래서 적을 미리 배치해 둔 단독 씬은 적이 통째로 사라지고, Player_Net을 놓아둔 씬은
/// 캐릭터가 나타나지 않으며, 그 캐릭터가 알려주기로 되어 있던 HUD도 붙지 못한다.
///
/// 왜 이런 방식인가:
/// 꺼진 오브젝트는 자기 스크립트가 돌지 않으므로 스스로 되살아날 수 없다. 그래서 씬 바깥에서,
/// 씬 로드가 끝난 뒤 한 번 훑어주는 진입점이 필요하다. 씬마다 되살리는 오브젝트를 하나씩
/// 놓아두는 방법도 있지만, 그러면 단독 실행할 씬을 새로 만들 때마다 사람이 그걸 기억해야 한다.
///
/// 세션이 있으면 아무것도 하지 않는다 - 그때는 Mirror가 끄고 켜는 주인이고, 여기서 손대면
/// 스폰 전에 켜진 오브젝트가 생겨 서버·클라이언트의 씬 오브젝트 상태가 어긋난다.
/// SpawnObjects()는 이미 켜져 있는 씬 오브젝트도 그대로 스폰하므로, 단독으로 켜 둔 씬에서
/// 나중에 호스트를 시작하는 기존 검증 방식도 그대로 동작한다.
/// </summary>
public static class OfflineSceneObjectActivator
{
    #region Entry

    /// <summary>
    /// 첫 씬이 올라온 직후 한 번 돌고, 이후의 씬 로드에도 계속 반응하도록 구독해 둔다.
    /// AfterSceneLoad인 이유는 NetworkScenePostProcess가 씬을 처리한 뒤여야 하기 때문이다 -
    /// 그보다 이르면 아직 꺼지지 않은 것을 보고 지나쳐, 곧이어 꺼진 채로 남는다.
    /// </summary>
    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
    private static void Initialize()
    {
        ActivateSceneObjects(SceneManager.GetActiveScene());

        // 중복 구독 방지: 이 메서드는 플레이 세션당 한 번만 호출되지만, 도메인 리로드를 끈
        // 설정에서는 정적 상태가 남아 두 번 걸릴 수 있어 먼저 떼고 붙인다.
        SceneManager.sceneLoaded -= HandleSceneLoaded;
        SceneManager.sceneLoaded += HandleSceneLoaded;
    }


    private static void HandleSceneLoaded(Scene scene, LoadSceneMode mode)
    {
        ActivateSceneObjects(scene);
    }

    #endregion


    #region Activate

    /// <summary>
    /// 지정한 씬에서 Mirror가 꺼둔 네트워크 오브젝트를 다시 켠다. 세션 중에는 아무것도 하지 않는다.
    /// </summary>
    /// <param name="scene">검사할 씬. 로드가 끝나지 않았으면 건너뛴다.</param>
    private static void ActivateSceneObjects(Scene scene)
    {
        if (!scene.IsValid() || !scene.isLoaded) return;

        // 세션이 살아 있으면 껐다 켜는 주인은 Mirror다 - 여기서 손대지 않는다.
        if (NetworkServer.active || NetworkClient.active) return;

        GameObject[] roots = scene.GetRootGameObjects();
        int activated = 0;

        for (int i = 0; i < roots.Length; i++)
        {
            // 꺼진 오브젝트까지 포함해 찾아야 한다 - 되살릴 대상이 바로 그 꺼진 것들이다.
            NetworkIdentity[] identities = roots[i].GetComponentsInChildren<NetworkIdentity>(true);

            for (int j = 0; j < identities.Length; j++)
            {
                if (!IsDisabledSceneObject(identities[j])) continue;

                identities[j].gameObject.SetActive(true);
                activated++;
            }
        }

        if (activated > 0)
        {
            Util.Log($"[단독 실행] '{scene.name}'에서 Mirror가 꺼둔 네트워크 오브젝트 {activated}개를 다시 켰습니다. " +
                     "세션을 시작하면 이 경로는 돌지 않습니다.");
        }
    }


    /// <summary>
    /// Mirror가 꺼둔 씬 오브젝트인지 판정한다.
    ///
    /// sceneId로 거르는 이유: 0이면 씬에 원래 있던 것이 아니라 런타임에 만들어진 인스턴스라,
    /// NetworkScenePostProcess가 끈 대상이 아니다. 그런 것까지 켜면 남이 의도적으로 꺼둔 것을
    /// 임의로 되살리게 된다.
    /// </summary>
    /// <param name="identity">검사할 네트워크 식별자.</param>
    /// <returns>되살려야 할 대상이면 true.</returns>
    private static bool IsDisabledSceneObject(NetworkIdentity identity)
    {
        if (identity == null) return false;
        if (identity.sceneId == 0) return false;

        return !identity.gameObject.activeSelf;
    }

    #endregion
}
