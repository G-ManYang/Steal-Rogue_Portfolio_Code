using System;
using UnityEngine;

/// <summary>
/// 작성자 : 김형진
/// 런타임 HP/Poise 보유 및 변경 이벤트 발행을 담당한다. 플레이어/적 공통으로 사용한다.
/// 데미지 "계산"(공식 적용)은 CombatManager의 책임이고, 이 클래스는 계산된 최종값을 "차감"만 한다.
/// IDamageable(데미지)과 IPoiseBreakable(포이즈/크리티컬)을 모두 구현하는, 스탯 기반 전투 캐릭터용 컴포넌트다.
/// (상자/항아리처럼 스탯·포이즈가 없는 대상은 이 클래스를 쓰지 않고 IDamageable만 직접 구현한다.)
/// TStats는 ICombatStats를 구현하는 정적 스탯 타입(PlayerStats, EnemyData 등)이다.
/// class 제약: ResetForSpawn에서 null(=스탯 유지) 표현과 외부 데이터 주입을 위해 참조 타입만 허용한다.
/// </summary>
public class CombatVitals<TStats> : MonoBehaviour, IDamageable, IPoiseBreakable, IHealthReadable
    where TStats : class, ICombatStats, new()
{
    [SerializeField] private TStats _stats = new TStats();

    public TStats Stats => _stats;

    public float CurrentHP { get; private set; }
    public float CurrentPoise { get; private set; }
    public float MaxHP => _stats.MaxHP;

    public bool IsDead { get; private set; }

    public event Action<float, float> OnHPChanged;       // (current, max)
    public event Action<float, Transform> OnDamaged;      // (데미지 amount, 가한 대상) - 히트 리액션 + 어그로 트리거용
    public event Action<float, float> OnPoiseChanged;    // (current, max)
    public event Action OnStaggered;                      // Poise가 0 이하로 떨어진 순간
    public event Action<Transform> OnCritical;            // 유효한 크리티컬(스태거 중 등)이 실제로 발동한 순간 - attacker 전달
    public event Action<float> OnDied;

    protected virtual void Awake()
    {
        // 필드 이니셜라이저가 있어도, 직렬화/에디터 조작으로 비었을 가능성에 대비한 방어.
        // (제네릭 데이터 클래스는 [Serializable]이 아니면 인스펙터에 노출되지 않는다.)
        if (_stats == null) _stats = new TStats();

        CurrentHP = _stats.MaxHP;
        CurrentPoise = _stats.Poise;
    }

    /// <summary>
    /// 풀 재사용/스폰 시 초기화한다.
    /// - stats를 주면 정적 스탯 원본을 교체한다 (데이터 파이프라인의 최종 주입 지점).
    /// - null이면 기존 스탯을 유지한 채 HP/포이즈만 만회한다.
    /// - 사망 플래그를 반드시 해제한다 - 이게 없으면 죽었던 적이 재스폰 후 ApplyDamage를 전부 무시하는
    ///   무적 상태가 된다 (풀 재사용 무적 버그).
    /// </summary>
    public void ResetForSpawn(TStats stats = null)
    {
        if (stats != null) _stats = stats;
        else if (_stats == null) _stats = new TStats(); // 어떤 경로로든 null이면 최소한 예외는 막는다.

        IsDead = false;
        CurrentHP = MaxHP;
        RecoverPoise();
        OnHPChanged?.Invoke(CurrentHP, _stats.MaxHP); // 스탯이 바뀌었을 수 있으므로 UI 등 구독자에게 통지.
    }

    public void ApplyDamage(float amount, Transform attacker)
    {
        if (IsDead || amount <= 0f) return;

        CurrentHP = Mathf.Max(0f, CurrentHP - amount);
        OnHPChanged?.Invoke(CurrentHP, _stats.MaxHP);
        OnDamaged?.Invoke(amount, attacker);

        if (CurrentHP <= 0f)
        {
            IsDead = true;
            OnDied?.Invoke(amount);
        }
    }

    public void ApplyPoiseDamage(float amount)
    {
        if (IsDead || amount <= 0f) return;

        CurrentPoise = Mathf.Max(0f, CurrentPoise - amount);
        OnPoiseChanged?.Invoke(CurrentPoise, _stats.Poise);

        if (CurrentPoise <= 0f)
        {
            OnStaggered?.Invoke();
        }
    }

    /// <summary>
    /// 추가 이유: HP를 한 번에 MaxHP로 채우기 위해 추가 작성 (화톳불, 레벨업 시 필요)
    /// 작성자: 남혜림
    /// </summary>
    public void FullyRestoreHP()
    {
        CurrentHP = MaxHP;
        OnHPChanged?.Invoke(CurrentHP, _stats.MaxHP);
    }

    /// <summary>
    /// 현재 HP를 지정한 값으로 강제 설정한다 (0 ~ MaxHP로 clamp).
    /// 데미지 경로를 거치지 않으므로 OnDamaged는 발행하지 않는다 - 히트 리액션이나 어그로를 유발하지 않고
    /// 수치만 바꾸는 것이 목적이다(체력 구간별 패턴 변화 테스트 등).
    /// 0까지 내리면 ApplyDamage와 동일하게 사망 처리한다 - HP가 0인데 살아있는 상태가 생기지 않도록.
    /// </summary>
    /// <param name="value">설정할 HP. 범위를 벗어나면 0 ~ MaxHP로 잘린다.</param>
    public void SetHP(float value)
    {
        if (IsDead) return;

        CurrentHP = Mathf.Clamp(value, 0f, MaxHP);
        OnHPChanged?.Invoke(CurrentHP, _stats.MaxHP);

        if (CurrentHP <= 0f)
        {
            IsDead = true;
            OnDied?.Invoke(value);
        }
    }

    /// <summary>
    /// 현재 HP에 지정한 만큼 더한다 (0 ~ MaxHP로 clamp). 성배병 등 즉시 회복 아이템이 쓴다.
    /// SetHP(절대값 지정)와 달리 상대값을 더하므로, 호출부가 CurrentHP를 미리 읽어올 필요가 없다.
    /// 데미지 경로를 거치지 않으므로 OnDamaged는 발행하지 않는다.
    /// </summary>
    /// <param name="amount">회복량. 0 이하면 무시한다 - 데미지를 주는 경로는 ApplyDamage를 따로 쓴다.</param>
    public void Heal(float amount)
    {
        if (IsDead || amount <= 0f) return;

        CurrentHP = Mathf.Clamp(CurrentHP + amount, 0f, MaxHP);
        OnHPChanged?.Invoke(CurrentHP, _stats.MaxHP);
    }

    /// <summary>
    /// ApplyDamage와 달리, 데미지 경로를 거치지 않고 OnDamaged 이벤트만 발행한다.
    /// </summary>
    /// <param name="amount"></param>
    /// <param name="attacker"></param>
    public void NotifyDamageCosmetic(float amount, Transform attacker)
    {
        OnDamaged?.Invoke(amount, attacker);
    }


    /// <summary>PoiseRecoveryTime 경과 후 외부(상태 복귀 로직)가 호출해 포이즈를 회복시킨다.</summary>
    public void RecoverPoise()
    {
        CurrentPoise = _stats.Poise;
        OnPoiseChanged?.Invoke(CurrentPoise, _stats.Poise);
    }

    /// <summary>
    /// 지금이 스태거 등으로 크리티컬을 받을 수 있는 상태인지. 기본은 닫힘(false).
    /// 스태거 진입/이탈 같은 조건은 이 클래스가 모르므로(EnemyState는 EnemyController가 관리),
    /// 소유자(예: EnemyController)가 SetCriticalWindowOpen으로 열고 닫아준다.
    /// 주의: 이 값이 유일한 크리티컬 조건은 아니다 (예: 백스탭은 어그로 수치로 별도 판정한다).
    /// 그래서 TriggerCritical 내부에서 이 값으로 게이트를 걸지 않고, 공격자가 자기 조건에 맞춰 미리 조회만 하게 한다.
    /// </summary>
    public bool CanBeCriticallyHit { get; private set; }

    /// <summary>크리티컬 유효 구간을 열거나 닫는다 (예: 스태거 진입 시 열고, 회복 시 닫음).</summary>
    public void SetCriticalWindowOpen(bool isOpen)
    {
        CanBeCriticallyHit = isOpen;
    }

    /// <summary>
    /// 크리티컬 처리를 적용한다. 유효성 검증은 이미 공격자(호출한 쪽)가 끝냈다는 전제로, 여기서는 무조건 통지한다.
    /// (조건이 스태거 하나뿐이 아니게 되면서 - 백스탭은 어그로 기준 - 이 클래스가 "유효한 크리티컬이 뭔지"를
    /// 전부 알 수는 없어졌다. 배율 적용 등 데미지 계산은 CombatManager.CalculateDamage 쪽 책임이고,
    /// 여기서는 구독자(EnemyController 등)에게 통지해 연출(앞/뒤 처형 애니메이션 등)을 맡긴다.)
    /// </summary>
    public void TriggerCritical(Transform attacker)
    {
        OnCritical?.Invoke(attacker);
    }
}