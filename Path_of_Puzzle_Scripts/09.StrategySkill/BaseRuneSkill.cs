using System.Collections.Generic;

// 작성자: 김형진

public class BaseRuneSkill : IRuneSkill
{
    public virtual RuneData RuneData
        => RuneInfo != null ? GameManager.Instance.dataManager.dicRuneDatas[RuneInfo.id] : null;
    public virtual RuneInfo RuneInfo { get; protected set; } = null;
    public virtual ElementType Element { get; protected set; } = ElementType.None;
    public virtual SkillType SkillType { get; protected set; } = SkillType.Active;
    public virtual float MaxGauge { get; protected set; } = 100f;

    protected GradeItem _sourceGradeData;

    public virtual void Initialize(RuneInfo info)
    {
        this.RuneInfo = info;
        this._sourceGradeData = info.gradeItem;
        this.MaxGauge = info.gradeItem.maxGauge;

        if (RuneInfo != null)
        {
            this.Element = GameManager.Instance.dataManager.dicRuneDatas[RuneInfo.id].Element;
            this.SkillType = GameManager.Instance.dataManager.dicRuneDatas[RuneInfo.id].Skill;
        }
    }

    public virtual void OnActivate(BattleInfo battleInfo) { }
    public virtual void OnPassiveTrigger(BattleInfo battleInfo, ChainResult chainResults) { }

    public virtual void OnPassiveTurnEnd() { }
}