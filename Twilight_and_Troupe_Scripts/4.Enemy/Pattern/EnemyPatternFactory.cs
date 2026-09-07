using System;
using System.Collections.Generic;
using UnityEngine;

/// <summary>
/// patternId(시트 문자열) → IEnemyPattern 인스턴스 생성을 전담하는 팩토리.
/// 리플렉션 대신 명시 등록을 쓴다 - 클래스 리네임에 안전하고, IL2CPP 코드 스트리핑 문제가 없다.
///
/// 중요: Create()는 호출할 때마다 "새 인스턴스"를 만든다.
/// 패턴 구현체는 콤보 카운트/후퇴 타이머 등 인스턴스 상태를 가지므로,
/// 절대 하나를 만들어 여러 적이 공유하게 캐싱하면 안 된다.
///
/// 새 패턴 추가 절차: IEnemyPattern 구현체 작성 → 아래 _creators에 한 줄 등록 → 시트 patternId에 키 기입.
/// 작성자: 김형진
/// </summary>
public static class EnemyPatternFactory
{
    // creator가 EnemyController를 받는다 - 원거리 등 일부 패턴이 컨트롤러에서 FirePoint/MissilePool 같은
    // 씬/프리팹 참조를 꺼내 생성자에 주입해야 하기 때문. 참조가 필요 없는 패턴은 ctrl 인자를 무시한다.
    private static readonly Dictionary<string, Func<EnemyController, IEnemyPattern>> _creators =
        new Dictionary<string, Func<EnemyController, IEnemyPattern>>(StringComparer.OrdinalIgnoreCase)
        {
            { "melee_Base", ctrl => new EnemyPattern_BasicMelee() },
            // 수정자: 상후 [Laxasia 키를 / Elete 오타를 Elite로 바로잡으면서 / 하드코딩 문자열 대신 패턴 클래스의 PATTERN_ID를 참조하도록]
            // 수정자: 상후 [EnemyPattern_EliteLaxasia 생성자를 / 특수기2가 번개 구체 난사로 교체되며 스포너 프리팹이 하나 더 필요해져서 / SpecialAttack2EffectPrefab을 두 번째 인자로 추가]
            // 수정자: 상후 [두 번째 인자를 / 번개 구체 난사가 특수기3 슬롯으로 옮겨가면서 / SpecialAttack3EffectPrefab으로 교체]
            { EnemyPattern_EliteLaxasia.PATTERN_ID, ctrl => new EnemyPattern_EliteLaxasia(ctrl.SpecialAttack1EffectPrefab, ctrl.SpecialAttack3EffectPrefab) },
            // 수정자: 상후 [Crown 키를 / Elete 오타 수정과 함께 상수와 팩토리 키가 서로 달랐던 걸 바로잡으려고 / PATTERN_ID를 참조하도록]
            { EnemyPattern_EliteCrown.PATTERN_ID, ctrl => new EnemyPattern_EliteCrown() },
            { "TheGreatBear_Elete", ctrl => new EnemyPattern_GreatBear() },
            { "Wizard_Normal", ctrl => new WIP_NormalRangedMonster(ctrl.FirePoint, ctrl.MissilePool) },
            { "Witch_Elete", ctrl => new WIP_EleteRangedMonster(ctrl.FirePoint, ctrl.MissilePool) },
            { "RedHood_Boss", ctrl => new EnemyPattern_RedHood()  },
        };

    /// <summary>
    /// patternId에 해당하는 패턴을 새로 생성한다.
    /// 미등록/공란이면 기본 근접 패턴으로 대체하되 에러 로그를 남긴다
    /// (게임을 세우진 않지만, 부트 검증(DataManager)이 이미 같은 오타를 에러로 잡아준다).
    /// </summary>
    public static IEnemyPattern Create(string patternId, EnemyController controller)
    {
        if (string.IsNullOrWhiteSpace(patternId))
        {
            Debug.LogWarning("[EnemyPatternFactory] patternId가 비어 있어 기본 근접 패턴(melee_basic)을 사용합니다.");
            return new EnemyPattern_BasicMelee();
        }

        if (_creators.TryGetValue(patternId, out Func<EnemyController, IEnemyPattern> creator))
        {
            return creator(controller);
        }

        Debug.LogError($"[EnemyPatternFactory] 등록되지 않은 patternId: '{patternId}'. 기본 근접 패턴으로 대체합니다. " +
                       "시트 오타이거나 _creators 등록 누락입니다.");
        return new EnemyPattern_BasicMelee();
    }

    /// <summary>부트 검증용. 시트의 patternId가 등록돼 있는지 확인한다 (DataManager가 로드 직후 호출).</summary>
    public static bool IsRegistered(string patternId)
    {
        return !string.IsNullOrWhiteSpace(patternId) && _creators.ContainsKey(patternId);
    }
}