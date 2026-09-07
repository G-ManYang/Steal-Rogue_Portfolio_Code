/// <summary>
/// 현재/최대 체력을 조회할 수 있는 대상의 계약. 로그/UI 등에서 "남은 체력"을 확인할 때 쓴다.
/// 모든 IDamageable이 체력 개념을 갖는 건 아니라서(예: 한 방에 부서지는 상자) 별도 인터페이스로 분리한다.
/// Author: 김형진
/// </summary>
public interface IHealthReadable
{
    /// <summary>현재 체력.</summary>
    float CurrentHP { get; }

    /// <summary>최대 체력.</summary>
    float MaxHP { get; }
}
