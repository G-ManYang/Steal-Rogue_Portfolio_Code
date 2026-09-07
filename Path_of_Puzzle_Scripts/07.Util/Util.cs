using System;
using UnityEngine;
//작성자: 김형진

public static class Util
{
    // 이 속성(Attribute)을 붙이면 게임이 켜질 때 유니티가 이 메서드를 자동으로 한 번 실행해 줘요.
    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.BeforeSceneLoad)]
    private static void Initialize()
    {
#if !UNITY_EDITOR
        // 에디터가 아닌 빌드 환경에서는 로그를 꺼서 성능을 대폭 향상시켜요.
        Debug.unityLogger.logEnabled = false; 
#endif
    }

    // static 메서드이므로 어디서든 UtilityCode.Log("..."); 형태로 즉시 쓸 수 있습니다.
    public static void Log(object message)
    {
        Debug.Log($"[Util] {message}");
    }


    public static void LogWarning(object message)
    {
        Debug.LogWarning($"[Util] {message}");
    }
}
