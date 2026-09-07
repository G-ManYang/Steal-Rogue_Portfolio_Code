//작성자: 김형진

using System.Collections.Generic;

public interface IRuneSkill
{
    RuneData RuneData { get; }
    RuneInfo RuneInfo { get; }
    ElementType Element { get; }  // 스킬의 속성
    SkillType SkillType { get; }    // 스킬의 종류 (액티브, 패시브 등)

    float MaxGauge { get; }

    void OnActivate(BattleInfo battleInfo);  // 스킬 발동 시 실행되는 메서드

    void OnPassiveTrigger(BattleInfo battleInfo, ChainResult chainResults);  // ← 변경

    void OnPassiveTurnEnd();
}


