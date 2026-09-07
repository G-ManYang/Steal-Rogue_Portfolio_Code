using System;
using System.Collections;

/// <summary>
/// 무거운 초기화를 Awake/Start가 아닌 로딩 구간으로 옮기기 위한 인터페이스.
/// 구현체는 Awake에서 SceneController.RegisterInitializer(this)를 호출한다.
/// 작성자: 김형진
/// </summary>
public interface ISceneInitializer
{
    /// <summary> 실행 순서. 낮을수록 먼저 실행된다. </summary>
    int InitializeOrder { get; }

    /// <summary>
    /// 초기화를 여러 프레임에 나눠 수행한다.
    /// 무거운 반복문은 일정 횟수마다 yield return null로 프레임을 넘겨야 한다.
    /// </summary>
    /// <param name="onProgress">0 ~ 1 범위의 단계 내 진행률 보고용</param>
    IEnumerator InitializeAsync(Action<float> onProgress);
}