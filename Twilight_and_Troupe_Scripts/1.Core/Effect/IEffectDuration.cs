/// <summary>
/// 작성자 : 김형진
/// 파티클이 아니라 자체 연출로 재생 길이가 정해지는 이펙트가 구현한다 (데미지 텍스트 등).
/// EffectInstance는 기본적으로 파티클의 지속시간에서 수명을 추론하는데,
/// 파티클이 없는 이펙트는 그 근거가 없으므로 이 인터페이스로 직접 알려준다.
/// </summary>
public interface IEffectDuration
{
    /// <summary>재생이 끝나 풀로 반납되기까지의 시간(초).</summary>
    float EffectDuration { get; }
}
