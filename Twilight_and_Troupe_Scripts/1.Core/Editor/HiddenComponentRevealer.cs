using UnityEditor;
using UnityEngine;

/// <summary>
/// 선택한 오브젝트에서 HideFlags로 인스펙터에 숨겨진 컴포넌트를 다시 보이게 한다.
///
/// KinematicCharacterController처럼 OnValidate에서 Rigidbody·CapsuleCollider를 HideInInspector로
/// 숨기는 스크립트가 있는데, 그 스크립트만 다른 오브젝트로 옮기면 숨김 플래그는 남은 채
/// 관리 주체가 사라진다. 그러면 인스펙터에 안 보여서 지울 수도 수정할 수도 없게 되므로,
/// 그럴 때 이 메뉴로 플래그를 풀어 정리한다.
/// Author: 김형진
/// </summary>
public static class HiddenComponentRevealer
{
    private const string MenuPath = "Tools/숨겨진 컴포넌트 표시 (선택 오브젝트)";

    /// <summary>선택한 오브젝트들의 모든 컴포넌트에서 HideFlags를 제거한다.</summary>
    [MenuItem(MenuPath)]
    private static void RevealHiddenComponents()
    {
        int revealedCount = 0;

        foreach (GameObject selected in Selection.gameObjects)
        {
            foreach (Component component in selected.GetComponents<Component>())
            {
                // 스크립트가 빠진(Missing) 컴포넌트는 null로 들어온다.
                if (component == null) continue;
                if (component.hideFlags == HideFlags.None) continue;

                Undo.RecordObject(component, "Reveal Hidden Component");
                component.hideFlags = HideFlags.None;
                EditorUtility.SetDirty(component);
                revealedCount++;
            }
        }

        if (revealedCount == 0)
        {
            Debug.Log("[HiddenComponentRevealer] 숨겨진 컴포넌트가 없습니다.");
            return;
        }

        Debug.Log($"[HiddenComponentRevealer] 컴포넌트 {revealedCount}개의 숨김을 해제했습니다. 인스펙터에서 확인하세요.");
    }


    /// <summary>오브젝트를 하나 이상 선택했을 때만 메뉴를 활성화한다.</summary>
    /// <returns>실행 가능하면 true.</returns>
    [MenuItem(MenuPath, true)]
    private static bool ValidateRevealHiddenComponents()
    {
        return Selection.gameObjects.Length > 0;
    }
}
