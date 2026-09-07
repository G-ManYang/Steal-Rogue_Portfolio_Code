//작성자: 김형진
public class ChainResult
{
    public string chainElementStr;
    public ElementType chainElement => EnumParser.ToElement(chainElementStr);

    public int chainCount;   // 이번 체인에서 연결한 블록 수
    public int comboCount;   // 현재 콤보 수 (누적)
    public bool isWeakHit;    // 몬스터 약점 속성 여부 (PuzzleBoard → BattleManager 판단)

    // PuzzleBoard에서 생성할 때 쓰는 생성자
    public ChainResult(string element, int chain, int combo, bool weakHit)
    {
        chainElementStr = element;
        chainCount = chain;
        comboCount = combo;
        isWeakHit = weakHit;
    }
}
