// 작성자 : 김형진

using Newtonsoft.Json.Serialization;

public static class RuneSkillFactory
{
    public static IRuneSkill Create(RuneInfo info)
    {
        if (info == null) return null;

        var data = GameManager.Instance.dataManager.dicRuneDatas[info.id];
        if (data == null) return null;

        // RuneData.skillType 또는 id에 따라 구체 스킬 클래스 분기
        IRuneSkill skill = CreateConcreteSkill(data);
        if (skill is BaseRuneSkill baseSkill)
            baseSkill.Initialize(info);

        return skill;
    }

    // 실제 스킬 클래스 매핑 (RuneData.id 또는 별도 식별자 기반)
    private static IRuneSkill CreateConcreteSkill(RuneData data)
    {
        // 데미지 부스트 룬 공통 분류
        if (data.id == 1003 || data.id == 1103 || data.id == 1203 || data.id == 1303)
        {
            return new DamageBoostRune();
            // 생성된 룬 내부에서 부모의 this.Element(또는 data.Element)를 보고 스스로 속성을 판별합니다.
        }

        // 폭발 룬 공통 분류
        if (data.id == 1004 || data.id == 1104 || data.id == 1204 || data.id == 1304)
        {
            return new BoardClearRune();
            // 생성된 룬 내부에서 부모의 this.Element(또는 data.Element)를 보고 스스로 속성을 판별합니다.
        }

        // 블록 등장 확률 증가 패시브 룬 공통 분류
        if (data.id == 1005 || data.id == 1105 || data.id == 1205 || data.id == 1305)
        {
            return new SpawnRune();
        }

        // 스킬 게이지 획득량 증가 패시브 룬 공통 분류
        if (data.id == 1006 || data.id == 1106 || data.id == 1206 || data.id == 1306)
        {
            return new SkillGaugeRune();
        }

        // 예시:
        switch (data.id)
        {
            case 1000: return new BurnRune();
            case 1001: return new LeechLifeRune();
            case 1002: return new ExplosionRune();
            case 1003: return new DamageBoostRune();
            case 1005: return new SpawnRune();
            case 1006: return new SkillGaugeRune();

            case 1100: return new ProtectRune();
            case 1101: return new AttackDownRune();
            case 1102: return new IceShieldRune();
            case 1103: return new DamageBoostRune();
            case 1105: return new SpawnRune();
            case 1106: return new SkillGaugeRune();

            case 1200: return new FeverGaugeRune();
            case 1201: return new ParalysisRune();
            case 1202: return new DamageBoostRune();
            case 1203: return new DamageBoostRune();
            case 1205: return new SpawnRune();
            case 1206: return new SkillGaugeRune();

            case 1300: return new HealthRune();
            case 1301: return new DrainRune();
            case 1302: return new SeedRune();
            case 1303: return new DamageBoostRune();
            case 1305: return new SpawnRune();
            case 1306: return new SkillGaugeRune();

        }
        return new BaseRuneSkill();  // 기본
    }
}