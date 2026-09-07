using System;
using Newtonsoft.Json;

// 기록자의 등불 — 이벤트 블록 데이터 스키마 (정본)
// 근거: 데이터 스키마 명세 v2 §7-1-1 / general_block_generation_prompt.md [4층]
//
// 이 파일이 게임 런타임·검증기·콘텐츠 생성이 공유하는 단일 스키마다.
// (콘텐츠 파이프라인 폴더 "기록자의 등불/EventBlock.cs" 는 이 파일의 스펙 사본이며,
//  수정이 생기면 이쪽을 정본으로 삼고 그쪽에 반영한다.)
//
// JSON 키가 snake_case 이므로 [JsonProperty] 로 매핑한다.
// 선택적 필드(conditions, slots, cost, check, success_text ...)는 "없음"과 "0"을 구분해야 하므로
// 참조형은 null, 조건 수치는 nullable(int?)로 둔다. Unity JsonUtility 로는 이 구분이 되지 않는다.

/// 작성자: 김형진
/// <summary>이벤트 블록 한 개. general / soul / restore 공통 스키마.</summary>
[Serializable]
public class EventBlock
{
    /// <summary>
    /// "C###" 4자리 숫자. 앞 1자리 = 챕터 번호, 뒤 3자리 = 블록 번호.
    /// C000~C099 = 주요 에피소드(등장 시점 고정), C100~C999 = 일반 랜덤 풀(순서 무관).
    /// </summary>
    [JsonProperty("id")] public string id;

    /// <summary>story.json 에 존재해야 한다 (V-12).</summary>
    [JsonProperty("story_id")] public string storyId;

    /// <summary>작업용 제목. 화면에는 표시되지 않는다.</summary>
    [JsonProperty("title")] public string title;

    /// <summary><see cref="EventCategory"/> 참조.</summary>
    [JsonProperty("category")] public string category;

    /// <summary><see cref="EventPhase"/> 참조. 보통 원소 1개.</summary>
    [JsonProperty("phase")] public string[] phase;

    /// <summary>출현 조건. 조건이 없으면 null.</summary>
    [JsonProperty("conditions")] public EventConditions conditions;

    /// <summary>추첨 가중치 1~20. 클수록 자주 뽑힌다.</summary>
    [JsonProperty("weight")] public int weight;

    /// <summary>
    /// soul/restore 블록의 강제 출현 시점(진행도). 예: 오노린 4, 알랭 9.
    /// general 블록은 지정하지 않는다(null). 랜덤 풀 대신 정해진 시점에 출현시킨다.
    /// ※ 명세 v2 확인 전까지 값의 정확한 척도(진행도/턴)는 잠정.
    /// </summary>
    [JsonProperty("force_at")] public int? forceAt;

    /// <summary>true 면 한 회차에 한 번만 출현한다.</summary>
    [JsonProperty("once")] public bool once;

    /// <summary>
    /// 선택 전 서술문. 1~2문장씩 끊은 줄 목록(4~6줄 권장).
    /// 기록자('나') 1인칭, 감정을 주입하지 않는 담담한 톤.
    /// </summary>
    [JsonProperty("narration")] public string[] narration;

    /// <summary>재서술 슬롯. general 블록은 현재 보류 상태이므로 null.</summary>
    [JsonProperty("slots")] public EventSlot slots;

    /// <summary>
    /// soul 카테고리 블록이 다루는 영혼. general 블록은 null.
    /// ※ JSON 키·구조는 명세 v2 확인 전까지 잠정(DataManager 초기본 기준).
    /// </summary>
    [JsonProperty("soul")] public EventSoul soul;

    /// <summary>선택지 2~4개. 판정 없는 선택지(check == null)가 최소 1개 있어야 한다.</summary>
    [JsonProperty("choices")] public EventChoice[] choices;

    public bool HasSlot { get { return slots != null; } }
    public bool HasConditions { get { return conditions != null; } }
    public bool HasSoul { get { return soul != null; } }
    public bool IsForced { get { return forceAt.HasValue; } }

    /// <summary>id 앞 1자리에서 챕터 번호를 얻는다. 형식이 어긋나면 -1.</summary>
    public int ChapterNumber
    {
        get
        {
            int n = BlockNumberRaw;
            return n < 0 ? -1 : n / 1000;
        }
    }

    /// <summary>id 뒤 3자리 블록 번호. 형식이 어긋나면 -1.</summary>
    public int BlockNumber
    {
        get
        {
            int n = BlockNumberRaw;
            return n < 0 ? -1 : n % 1000;
        }
    }

    /// <summary>주요 에피소드 대역(C000~C099)에 속하는가.</summary>
    public bool IsMainEpisode
    {
        get
        {
            int n = BlockNumber;
            return n >= 0 && n < 100;
        }
    }

    /// <summary>"1234" -> 1234. 형식이 어긋나면 -1.</summary>
    private int BlockNumberRaw
    {
        get
        {
            if (string.IsNullOrEmpty(id) || id.Length != 4) return -1;

            foreach (char c in id)
            {
                if (c < '0' || c > '9') return -1;
            }

            int value;
            if (!int.TryParse(id, out value)) return -1;
            return value;
        }
    }

    public bool IsPhase(string targetPhase)
    {
        if (phase == null) return false;
        for (int i = 0; i < phase.Length; i++)
        {
            if (phase[i] == targetPhase) return true;
        }
        return false;
    }
}

/// <summary>선택지 한 개.</summary>
[Serializable]
public class EventChoice
{
    /// <summary>선택지에 표시되는 문구. 결과·수치는 드러내지 않는다.</summary>
    [JsonProperty("label")] public string label;

    /// <summary><see cref="EventActionType"/> 참조.</summary>
    [JsonProperty("action_type")] public string actionType;

    /// <summary>선불 비용. souls·progress 는 넣을 수 없다 (V-7). 없으면 null.</summary>
    [JsonProperty("cost")] public EventEffects cost;

    /// <summary>판정. 판정 없는 선택지면 null.</summary>
    [JsonProperty("check")] public EventCheck check;

    /// <summary>판정 성공 시 또는 무판정 시 효과.</summary>
    [JsonProperty("on_success")] public EventEffects onSuccess;

    /// <summary>판정 실패 시 효과. check 가 null 이면 이쪽도 null.</summary>
    [JsonProperty("on_fail")] public EventEffects onFail;

    /// <summary>판정 성공 시 또는 무판정 시 결과 서술. 1~2문장씩 끊은 줄 목록.</summary>
    [JsonProperty("success_text")] public string[] successText;

    /// <summary>판정 실패 시 결과 서술. check 가 null 이면 null.</summary>
    [JsonProperty("fail_text")] public string[] failText;

    public bool HasCheck { get { return check != null; } }

    /// <summary>이 선택지 결과로 표시할 줄 목록. 없으면 null(results.json 공용 문구 사용).</summary>
    public string[] GetResultText(bool success)
    {
        return success ? successText : failText;
    }

    /// <summary>이 선택지 결과로 적용할 효과. 없으면 null.</summary>
    public EventEffects GetEffects(bool success)
    {
        return success ? onSuccess : onFail;
    }
}

/// <summary>판정. 굴림값이 difficulty 이상이면 성공.</summary>
[Serializable]
public class EventCheck
{
    /// <summary>판정에 쓰는 스탯. oil 은 쓸 수 없다 (V-3).</summary>
    [JsonProperty("stat")] public string stat;

    /// <summary>
    /// 난이도 1~19. 10 = 중간 기준점.
    /// 값이 클수록 어렵고(19 = 매우 어려움), 작을수록 쉽다(1 = 매우 쉬움).
    /// </summary>
    [JsonProperty("difficulty")] public int difficulty;
}

/// <summary>
/// 스탯 변화량 묶음. on_success / on_fail / cost 에 공통으로 쓴다.
/// 키가 없으면 0 = 변화 없음이므로 nullable 이 아니다.
/// </summary>
[Serializable]
public class EventEffects
{
    /// <summary>개연성. -40~+40 (10 단위 권장).</summary>
    [JsonProperty("plausibility")] public int plausibility;

    /// <summary>자아. -40~+40.</summary>
    [JsonProperty("self")] public int self;

    /// <summary>평판. -40~+40.</summary>
    [JsonProperty("reputation")] public int reputation;

    /// <summary>등불 기름. -40~+40.</summary>
    [JsonProperty("oil")] public int oil;

    /// <summary>기록한 영혼. 0 또는 1.</summary>
    [JsonProperty("souls")] public int souls;

    /// <summary>진행도. 0 또는 -1. -1이면 cost 가 반드시 있어야 한다 (V-9).</summary>
    [JsonProperty("progress")] public int progress;

    /// <summary>StatKey 4종 중 하나를 이름으로 읽는다. 알 수 없는 키면 0.</summary>
    public int GetStat(string statKey)
    {
        switch (statKey)
        {
            case EventStat.Plausibility: return plausibility;
            case EventStat.Self: return self;
            case EventStat.Reputation: return reputation;
            case EventStat.Oil: return oil;
            default: return 0;
        }
    }

    public bool IsEmpty
    {
        get
        {
            return plausibility == 0 && self == 0 && reputation == 0
                && oil == 0 && souls == 0 && progress == 0;
        }
    }
}

/// <summary>
/// 출현 조건. 평평한 키만 사용한다.
/// 값이 null 이면 그 조건은 검사하지 않는다.
/// </summary>
[Serializable]
public class EventConditions
{
    [JsonProperty("plausibility_min")] public int? plausibilityMin;
    [JsonProperty("plausibility_max")] public int? plausibilityMax;

    [JsonProperty("self_min")] public int? selfMin;
    [JsonProperty("self_max")] public int? selfMax;

    [JsonProperty("reputation_min")] public int? reputationMin;
    [JsonProperty("reputation_max")] public int? reputationMax;

    [JsonProperty("oil_min")] public int? oilMin;
    [JsonProperty("oil_max")] public int? oilMax;

    [JsonProperty("souls_min")] public int? soulsMin;
    [JsonProperty("souls_max")] public int? soulsMax;

    /// <summary>
    /// 이 인물이 이미 삭제된(다음 판본에서 누락된) 뒤에만 출현.
    /// character_id 로 가정했다 — 스키마 명세 v2 확인 필요.
    /// </summary>
    [JsonProperty("requires_erased")] public string requiresErased;
}

/// <summary>재서술 슬롯. 현재 general 블록에서는 사용 보류.</summary>
[Serializable]
public class EventSlot
{
    /// <summary>narration 배열의 한 줄 안에 실제로 존재하는 부분 문자열이어야 한다 (V-10).</summary>
    [JsonProperty("display_span")] public string displaySpan;

    /// <summary>기본 표시 값. C# 예약어라 필드명은 defaultValue 로 둔다.</summary>
    [JsonProperty("default")] public string defaultValue;

    /// <summary>교체안 2~3개.</summary>
    [JsonProperty("replacements")] public EventSlotReplacement[] replacements;
}

/// <summary>슬롯 교체안 한 개.</summary>
[Serializable]
public class EventSlotReplacement
{
    [JsonProperty("value")] public string value;

    /// <summary>oil 필수, plausibility 는 선택 (V-6).</summary>
    [JsonProperty("cost")] public EventEffects cost;

    /// <summary>1~5 정수. 음수 금지.</summary>
    [JsonProperty("target_mod")] public int targetMod;

    /// <summary>해당 줄을 교체한 narration 전체 배열 (V-10).</summary>
    [JsonProperty("rewritten_narration")] public string[] rewrittenNarration;
}

/// <summary>
/// soul 카테고리 블록이 다루는 영혼(다음 판본에서 빠질 자).
/// ※ 필드 이름은 명세 v2 확인 전까지 잠정 — DataManager 초기본 기준.
/// </summary>
[Serializable]
public class EventSoul
{
    /// <summary>characters.json 에 존재하는 인물 id (V-8).</summary>
    [JsonProperty("character_id")] public string characterId;

    /// <summary><see cref="EventSoulState"/> 참조. fading | erased.</summary>
    [JsonProperty("soul_state")] public string soulState;
}

public static class EventCategory
{
    public const string General = "general";
    public const string Soul = "soul";
    public const string Restore = "restore";
}

public static class EventPhase
{
    public const string Early = "early";
    public const string Mid = "mid";
    public const string Late = "late";
}

public static class EventActionType
{
    public const string General = "general";
    public const string None = "none";

    /// <summary>soul 카테고리 전용. general 블록에서는 쓸 수 없다.</summary>
    public const string Record = "record";

    /// <summary>restore 카테고리 전용. general 블록에서는 쓸 수 없다.</summary>
    public const string Restore = "restore";
}

public static class EventStat
{
    public const string Plausibility = "plausibility";
    public const string Self = "self";
    public const string Reputation = "reputation";

    /// <summary>판정(check.stat)에는 쓸 수 없다 (V-3).</summary>
    public const string Oil = "oil";
}

/// <summary>영혼 상태. fading = 옅어지는 중, erased = 판본에서 누락됨.</summary>
public static class EventSoulState
{
    public const string Fading = "fading";
    public const string Erased = "erased";
}

/// <summary>스키마 상수. 검증기와 생성 규약이 함께 참조한다.</summary>
public static class EventBlockSchema
{
    public const int MinWeight = 1;
    public const int MaxWeight = 20;

    public const int MinChoices = 2;
    public const int MaxChoices = 4;

    /// <summary>난이도 1~19, 10이 중간.</summary>
    public const int MinDifficulty = 1;
    public const int MaxDifficulty = 19;
    public const int MediumDifficulty = 10;

    /// <summary>StatKey 4종의 효과 범위.</summary>
    public const int MinStatDelta = -40;
    public const int MaxStatDelta = 40;

    public const int MinTargetMod = 1;
    public const int MaxTargetMod = 5;

    public const int MinReplacements = 2;
    public const int MaxReplacements = 3;

    /// <summary>주요 에피소드 대역의 상한(미포함). 이 아래 번호는 랜덤 풀에 넣지 않는다.</summary>
    public const int MainEpisodeBlockNumberLimit = 100;
}
