using UnityEngine;

/// <summary>
/// 작성자 : 김형진
/// 무기 하나에 대응하는 애니메이터 오버라이드 컨트롤러를 들고 있는 애셋.
///
/// WeaponData.cs는 엑셀 컨버터가 매번 덮어쓰는 자동 생성 파일이라(비-partial 필드 전제),
/// AnimationClip·AnimatorOverrideController 같은 참조를 그쪽에 얹으면 다음 임포트 때 사라진다.
/// PlayerVisualBody가 스탯(데이터)과 물리 치수(비주얼)를 분리해둔 것과 같은 이유로,
/// 무기 쪽도 애니메이션 참조를 이렇게 별도 애셋으로 분리한다.
///
/// 사용법: 무기별로 이 애셋을 하나씩 만들고, Override Controller는 베이스 플레이어 컨트롤러를
/// 대상으로 만든 뒤 이 무기가 실제로 다르게 재생해야 하는 스테이트(WeaponSkill 등)만 클립을
/// 바꿔 넣는다 - 나머지 스테이트는 베이스 값을 그대로 물려받으므로, 나중에 약공/강공 등
/// 다른 스테이트까지 무기별로 분기하고 싶어지면 이 애셋의 Override Controller에 항목만
/// 추가하면 되고 코드 수정은 필요 없다.
/// </summary>
[CreateAssetMenu(fileName = "WeaponAnimationSet", menuName = "TT/Player/Weapon Animation Set")]
public class WeaponAnimationSet : ScriptableObject
{
    [Tooltip("WeaponData 시트의 id와 일치해야 매칭된다.")]
    [SerializeField] private int _weaponId;

    [Tooltip("이 무기를 장착했을 때 적용할 오버라이드 컨트롤러. 베이스 플레이어 Animator Controller를 " +
             "대상(Runtime Animator Controller)으로 만들고, 이 무기가 다르게 재생해야 하는 스테이트만 채워 넣을 것.")]
    [SerializeField] private AnimatorOverrideController _overrideController;

    /// <summary>WeaponData 시트의 id.</summary>
    public int WeaponId => _weaponId;

    /// <summary>이 무기 장착 시 적용할 오버라이드 컨트롤러.</summary>
    public AnimatorOverrideController OverrideController => _overrideController;
}
