using System;
using UnityEngine;

/// <summary>
/// 이펙트를 재생할 전투 이벤트의 종류.
/// 가드/패리는 플레이어에만 있으므로, 적 바인더에 지정하면 발동하지 않는다.
/// </summary>
public enum CombatEffectTrigger
{
    Damaged,
    Staggered,
    Critical,
    Died,
    GuardBlocked,
    Parried,
    LightAttack,
    HeavyAttack,
    SpecialAttack1,
    SpecialAttack2,
    // 수정자: 상후 [CombatEffectTrigger에 / 적 특수기 슬롯이 하나 늘면서 / SpecialAttack3을 맨 뒤에 추가 - 직렬화 값이 정수라 중간 삽입은 기존 바인딩을 밀어냄]
    SpecialAttack3,
    // 무기 스킬 / 캐릭터 고유 스킬 이펙트 연결용 - 위와 같은 이유로 맨 뒤에 추가.
    WeaponSkill,
    PlayerSkill,
}

/// <summary>
/// 공격 이펙트를 재생할 시점. 공격계 트리거(LightAttack~SpecialAttack3)에만 적용되며,
/// 피격 반응계(Damaged·Staggered 등)는 시점 구분이 없어 이 값을 보지 않는다.
/// </summary>
public enum CombatEffectTiming
{
    /// <summary>공격 모션이 재생되기 시작한 순간 (예비 동작 포함).</summary>
    OnStart,

    /// <summary>타격 판정이 열리는 순간 (히트박스가 켜지는 시점). 아직 맞았는지는 알 수 없다.</summary>
    OnHitBox,

    /// <summary>공격이 대상에 실제로 적중한 순간 (빗나가거나 가드로 막히면 발동하지 않는다).</summary>
    OnHit,
}


/// <summary>
/// 이벤트 하나에 이펙트 하나를 연결한 항목. 인스펙터에서 목록으로 편집한다.
/// </summary>
[Serializable]
public class CombatEffectBinding
{
    [Tooltip("이 이펙트를 재생할 전투 이벤트.")]
    public CombatEffectTrigger Trigger;

    [Tooltip("이펙트를 재생할 시점. 공격 이벤트에만 적용된다.")]
    public CombatEffectTiming Timing;

    [Tooltip("재생할 이펙트 프리팹. 비어 있으면 건너뛴다.")]
    public GameObject Prefab;

    [Tooltip("이펙트가 나올 기준 위치. 무기 본이나 히트박스를 지정하면 무기 위치에서 나온다. " +
             "비우면 캐릭터 본체를 기준으로 쓴다. 위치만 가져오고 회전은 아래 설정을 따른다.")]
    public Transform Origin;

    [Tooltip("기준 위치에서의 오프셋(m). 캐릭터가 바라보는 방향 기준이라 z는 앞, y는 위다.")]
    public Vector3 PositionOffset;

    [Tooltip("켜면 공격자 쪽을 바라보게 회전한다. 끄면 캐릭터가 보는 방향을 그대로 쓴다.")]
    public bool FaceAttacker;

    [Tooltip("이 바인딩을 적용할 무기 id 필터(WeaponData 시트 id). 0이면 무기와 무관하게 항상 적용된다 - " +
             "기존 바인딩은 전부 이 값이 0이라 동작이 그대로 유지된다. 값을 넣으면 그 무기가 장착돼 있을 때만 " +
             "재생된다 - 같은 Trigger(예: WeaponSkill)에 무기별로 여러 항목을 걸어 이펙트를 다르게 할 때 쓴다.")]
    public int WeaponId;
}


/// <summary>
/// 작성자 : 김형진
/// 전투 이벤트에 이펙트 프리팹을 연결해주는 바인더의 공통 기반.
/// 이벤트마다 스크립트를 새로 만들지 않고 인스펙터에서 프리팹만 어사인하면 되도록 하는 것이 목적이다.
///
/// 구독 대상이 PlayerCombatVitals / EnemyCombatVitals로 갈리는데, 이벤트가 제네릭 클래스
/// CombatVitals&lt;TStats&gt;에 있어 둘을 담을 공통 타입이 없다. 그래서 목록과 재생 로직만 여기에 두고,
/// 실제 구독은 구체 타입을 아는 파생 클래스가 맡는다.
///
/// 데미지 텍스트처럼 이벤트가 넘긴 "값"이 필요한 연출은 이 바인더로 처리하지 않는다
/// (EnemyDamageTextPresenter 참고). 여기서 다루는 건 위치와 방향만으로 성립하는 이펙트다.
/// </summary>
public abstract class CombatEffectBinder : MonoBehaviour
{
    [Tooltip("이벤트별로 재생할 이펙트 목록. 같은 이벤트에 여러 개를 걸면 전부 재생된다.")]
    [SerializeField] private CombatEffectBinding[] _bindings;

    /// <summary>회전을 계산할 수 있는 최소 방향 길이(제곱). 이보다 짧으면 방향이 불안정해 자기 회전을 쓴다.</summary>
    private const float MinFaceDirectionSqrMagnitude = 0.0001f;

    #region Play

    /// <summary>
    /// 지정한 이벤트에 연결된 이펙트를 모두 재생한다. 파생 클래스의 이벤트 핸들러가 호출한다.
    /// 시점 구분이 없는 피격 반응계(Damaged·Staggered·Died 등)용이며, 바인딩의 Timing 값은 검사하지 않는다 -
    /// 그래서 이 경로로 재생되는 바인딩은 인스펙터에서 Timing을 무엇으로 두든 영향이 없다.
    /// </summary>
    /// <param name="trigger">발생한 이벤트 종류.</param>
    /// <param name="attacker">공격자. 없는 이벤트(스태거·사망 등)는 null을 넘긴다.</param>
    /// <param name="weaponId">이 재생을 유발한 무기 id. 무기와 무관한 이벤트는 기본값 0(필터 없음)을 그대로 쓴다.</param>
    protected void PlayBindings(CombatEffectTrigger trigger, Transform attacker, int weaponId = 0)
    {
        PlayBindingsInternal(trigger, attacker, null, weaponId);
    }


    /// <summary>
    /// 지정한 이벤트·시점에 연결된 이펙트를 모두 재생한다. 공격계 이벤트용으로,
    /// 같은 공격이라도 인스펙터에서 그 시점(Timing)에 걸어둔 바인딩만 골라 재생한다.
    /// </summary>
    /// <param name="trigger">발생한 이벤트 종류.</param>
    /// <param name="attacker">이펙트가 바라볼 상대. 없으면 null을 넘긴다.</param>
    /// <param name="timing">재생 시점. 이 값과 다른 Timing이 지정된 바인딩은 건너뛴다.</param>
    /// <param name="weaponId">이 재생을 유발한 무기 id. 무기와 무관한 이벤트는 기본값 0(필터 없음)을 그대로 쓴다.</param>
    protected void PlayBindings(CombatEffectTrigger trigger, Transform attacker, CombatEffectTiming timing, int weaponId = 0)
    {
        PlayBindingsInternal(trigger, attacker, timing, weaponId);
    }


    /// <summary>
    /// 두 PlayBindings 오버로드의 공통 본체. timing이 null이면 시점을 구분하지 않고 전부 재생한다.
    /// weaponId는 binding.WeaponId가 0이 아닐 때만 검사한다 - 0(기본값)인 바인딩은 무기와 무관하게 항상 재생되므로
    /// 기존 바인딩(전부 0)의 동작은 그대로 유지된다.
    /// </summary>
    private void PlayBindingsInternal(CombatEffectTrigger trigger, Transform attacker, CombatEffectTiming? timing, int weaponId)
    {
        if (_bindings == null) return;

        // 테스트 씬처럼 스포너가 없는 경우도 있으므로 조용히 건너뛴다 (전투 자체는 계속되어야 한다).
        if (EffectSpawner.Instance == null) return;

        for (int i = 0; i < _bindings.Length; i++)
        {
            CombatEffectBinding binding = _bindings[i];

            if (binding == null || binding.Prefab == null) continue;
            if (binding.Trigger != trigger) continue;
            if (timing.HasValue && binding.Timing != timing.Value) continue;
            if (binding.WeaponId != 0 && binding.WeaponId != weaponId) continue;

            // 회전에는 Origin을 쓰지 않는다 - 무기 본의 로컬 축은 리그마다 제각각이라
            // 그대로 따르면 이펙트가 예측 불가능하게 기울어진다. 위치만 무기에서 가져온다.
            Quaternion rotation = GetRotation(binding, attacker);
            Transform origin = binding.Origin != null ? binding.Origin : transform;
            Vector3 position = origin.position + rotation * binding.PositionOffset;

            EffectSpawner.Instance.Play(binding.Prefab, position, rotation);
        }
    }


    /// <summary>
    /// 이펙트 회전을 정한다. 공격자를 바라보게 하는 경우에도 수평 성분만 쓴다 -
    /// 혈흔처럼 중력 방향이 베이크된 이펙트가 기울어지면 어색해지기 때문이다.
    /// </summary>
    private Quaternion GetRotation(CombatEffectBinding binding, Transform attacker)
    {
        if (!binding.FaceAttacker || attacker == null) return transform.rotation;

        Vector3 toAttacker = attacker.position - transform.position;
        toAttacker.y = 0f;

        if (toAttacker.sqrMagnitude <= MinFaceDirectionSqrMagnitude) return transform.rotation;

        return Quaternion.LookRotation(toAttacker);
    }

    #endregion
}
