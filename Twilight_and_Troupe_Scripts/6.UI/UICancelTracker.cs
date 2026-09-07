using UnityEngine;

/// <summary>
/// 작성자 : 김형진
/// Cancel(뒤로 = B/Q)을 지금 안쪽 단계가 가져가고 있는지 추적한다.
///
/// Cancel은 "한 단계 뒤로"다. 팝업 최상위에서는 그 한 단계가 곧 창을 닫는 것이지만, 설정창처럼
/// 안쪽에 단계가 더 있는 경우(탭 목록 -> 패널 안쪽)에는 안쪽이 먼저 한 단계를 소비해야 한다.
/// 안쪽 단계에 들어간 쪽이 Claim(), 빠져나올 때 Release()를 부르고, 창을 닫는 쪽(LobbyPopupOutSet)은
/// IsClaimed일 때 닫지 않는다. SettingsPopupTracker가 ESC에 대해 하던 역할과 같은 구조다.
///
/// 해제된 프레임까지 IsClaimed를 true로 유지하는 이유:
/// 같은 Cancel 입력 하나에 안쪽(SettingsTabButton)과 바깥쪽(LobbyPopupOutSet)의 콜백이 모두 불리는데,
/// 그 호출 순서는 구독 순서에 달려 있어 보장할 수 없다. 안쪽이 먼저 불려 Release()까지 끝낸 뒤
/// 바깥쪽이 검사하면 "아무도 안 가져갔다"로 보여 창까지 닫혀버린다. 그래서 해제된 프레임 동안은
/// 계속 점유 중으로 답해, 어느 순서로 불리든 그 한 번의 입력은 안쪽만 소비하게 한다.
/// </summary>
public static class UICancelTracker
{
    private static int _claimCount;
    private static int _releasedFrame = -1;

    /// <summary>안쪽 단계가 Cancel을 가져가고 있는지. 해제된 그 프레임 동안도 true로 본다(위 주석 참고).</summary>
    public static bool IsClaimed => _claimCount > 0 || _releasedFrame == Time.frameCount;


    /// <summary>안쪽 단계에 들어갈 때 부른다.</summary>
    public static void Claim()
    {
        _claimCount++;
    }


    /// <summary>안쪽 단계에서 빠져나올 때 부른다. 들어간 적 없이 불러도 안전하다.</summary>
    public static void Release()
    {
        if (_claimCount <= 0) return;

        _claimCount--;
        _releasedFrame = Time.frameCount;
    }
}
