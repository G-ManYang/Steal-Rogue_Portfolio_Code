/// <summary>
/// 작성자 : 김형진
/// 순찰 경로 순환 방식.
/// PingPong: 경로 끝에 도달하면 역방향으로 되돌아온다 (길목, 건물 내부 등 막힌 경로에 적합).
/// Loop: 경로 끝에서 다시 시작점으로 순환한다 (넓은 필드, 숲 등 둘러싸는 경로에 적합).
/// </summary>
public enum PatrolMode
{
    PingPong,
    Loop
}