/// <summary>
/// 컨버터가 자동 생성하는 EnemyData partial 확장.
/// 자동 생성 파일(EnemyData.cs)은 시트 재변환 때마다 덮어써지므로,
/// 손으로 쓰는 코드(인터페이스 구현/편의 프로퍼티)는 절대 그 파일에 넣지 말고 이 파일에 둔다.
///
/// 전제: ExcelToJsonConverter의 클래스 생성부가 "public partial class" 를 출력하도록 한 단어 수정돼 있어야 한다.
/// (GenerateCSharpClass 내 sb.AppendLine($"public class {className}") → "public partial class")
///
/// ICombatStats를 여기서 구현하면 CharacterState&lt;T&gt; 제네릭 제약에 EnemyData를 그대로 쓸 수 있어,
/// 기존 EnemyStats가 하던 역할을 데이터 클래스가 직접 승계한다.
/// 작성자: 김형진
/// </summary>
public partial class EnemyData : ICombatStats
{
    float ICombatStats.MaxHP => maxHp;
    float ICombatStats.Poise => poise;
}