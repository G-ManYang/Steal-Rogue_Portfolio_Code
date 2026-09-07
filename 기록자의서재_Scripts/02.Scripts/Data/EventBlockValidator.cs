using System;
using System.Collections.Generic;
using System.Text.RegularExpressions;

// 작성자: 김형진

// 기록자의 등불 — 이벤트 블록 검증기
// 근거: general_block_generation_prompt.md [검증 규칙 요약] V-1 ~ V-12
//
// 검증에 실패한 블록은 예외를 던지지 않고 풀에서 제외한다.
// 블록 하나가 잘못되어도 나머지는 정상 동작해야 하기 때문이다.

public static class EventBlockValidator
{
    private static readonly Regex IdPattern = new Regex(@"^\d{4}$");

    /// <summary>블록 하나를 검증한다. 반환 목록이 비어 있으면 통과.</summary>
    /// <param name="block">검사할 블록</param>
    /// <param name="knownStoryIds">story.json 의 id 목록. null 이면 V-12 를 건너뛴다.</param>
    /// <param name="seenIds">이미 등록된 id 집합. null 이면 V-1 중복 검사를 건너뛴다.</param>
    public static List<string> Validate(
        EventBlock block,
        ICollection<string> knownStoryIds = null,
        ICollection<string> seenIds = null)
    {
        var errors = new List<string>();

        if (block == null)
        {
            errors.Add("블록이 null 입니다.");
            return errors;
        }

        ValidateIdentity(block, knownStoryIds, seenIds, errors);
        ValidateBody(block, errors);
        ValidateChoices(block, errors);
        ValidateSlot(block, errors);

        return errors;
    }

    /// <summary>여러 블록을 검증해 통과한 것만 돌려준다. 실패분은 <paramref name="rejected"/> 에 담긴다.</summary>
    public static List<EventBlock> Filter(
        IEnumerable<EventBlock> blocks,
        out Dictionary<string, List<string>> rejected,
        ICollection<string> knownStoryIds = null)
    {
        var passed = new List<EventBlock>();
        var seenIds = new HashSet<string>();
        rejected = new Dictionary<string, List<string>>();

        if (blocks == null) return passed;

        foreach (var block in blocks)
        {
            var errors = Validate(block, knownStoryIds, seenIds);
            string key = (block != null && !string.IsNullOrEmpty(block.id))
                ? block.id
                : "(id 없음 #" + (passed.Count + rejected.Count) + ")";

            if (errors.Count == 0)
            {
                seenIds.Add(block.id);
                passed.Add(block);
            }
            else if (!rejected.ContainsKey(key))
            {
                rejected.Add(key, errors);
            }
        }

        return passed;
    }

    // V-1 / V-12 — id 형식·유일성, 필수 필드, story_id 존재
    private static void ValidateIdentity(
        EventBlock block,
        ICollection<string> knownStoryIds,
        ICollection<string> seenIds,
        List<string> errors)
    {
        if (string.IsNullOrEmpty(block.id))
        {
            errors.Add("V-1: id 가 비어 있습니다.");
        }
        else
        {
            if (!IdPattern.IsMatch(block.id))
            {
                errors.Add("V-1: id 형식이 C### (4자리 숫자) 가 아닙니다 — " + block.id);
            }
            else if (block.category == EventCategory.General
                     && block.BlockNumber < EventBlockSchema.MainEpisodeBlockNumberLimit)
            {
                errors.Add("V-1: general 블록이 주요 에피소드 대역(C000~C099)을 씁니다 — " + block.id);
            }

            if (seenIds != null && seenIds.Contains(block.id))
            {
                errors.Add("V-1: id 가 중복됩니다 — " + block.id);
            }
        }

        if (string.IsNullOrEmpty(block.storyId))
        {
            errors.Add("V-1: story_id 가 비어 있습니다.");
        }
        else if (knownStoryIds != null && !knownStoryIds.Contains(block.storyId))
        {
            errors.Add("V-12: story_id 가 story.json 에 없습니다 — " + block.storyId);
        }

        if (string.IsNullOrEmpty(block.category))
        {
            errors.Add("V-1: category 가 비어 있습니다.");
        }
        else if (block.category != EventCategory.General
                 && block.category != EventCategory.Soul
                 && block.category != EventCategory.Restore)
        {
            errors.Add("V-1: 알 수 없는 category — " + block.category);
        }
    }

    // 본문 — phase / weight / narration
    private static void ValidateBody(EventBlock block, List<string> errors)
    {
        if (block.phase == null || block.phase.Length == 0)
        {
            errors.Add("V-1: phase 가 비어 있습니다.");
        }
        else
        {
            foreach (var p in block.phase)
            {
                if (p != EventPhase.Early && p != EventPhase.Mid && p != EventPhase.Late)
                {
                    errors.Add("V-1: 알 수 없는 phase — " + p);
                }
            }
        }

        if (block.weight < EventBlockSchema.MinWeight || block.weight > EventBlockSchema.MaxWeight)
        {
            errors.Add(string.Format("V-1: weight 는 {0}~{1} 이어야 합니다 — {2}",
                EventBlockSchema.MinWeight, EventBlockSchema.MaxWeight, block.weight));
        }

        if (block.narration == null || block.narration.Length == 0)
        {
            errors.Add("V-1: narration 이 비어 있습니다.");
        }
        else
        {
            for (int i = 0; i < block.narration.Length; i++)
            {
                if (string.IsNullOrEmpty(block.narration[i]))
                {
                    errors.Add("V-1: narration[" + i + "] 이 빈 줄입니다.");
                }
            }
        }
    }

    // V-2 / V-3 / V-4 / V-7 / V-9 — 선택지
    private static void ValidateChoices(EventBlock block, List<string> errors)
    {
        if (block.choices == null || block.choices.Length == 0)
        {
            errors.Add("V-2: choices 가 비어 있습니다.");
            return;
        }

        if (block.choices.Length < EventBlockSchema.MinChoices
            || block.choices.Length > EventBlockSchema.MaxChoices)
        {
            errors.Add(string.Format("V-2: choices 는 {0}~{1}개여야 합니다 — {2}개",
                EventBlockSchema.MinChoices, EventBlockSchema.MaxChoices, block.choices.Length));
        }

        int noCheckCount = 0;

        for (int i = 0; i < block.choices.Length; i++)
        {
            var choice = block.choices[i];
            string at = "choices[" + i + "]";

            if (choice == null)
            {
                errors.Add("V-2: " + at + " 이 null 입니다.");
                continue;
            }

            if (string.IsNullOrEmpty(choice.label))
            {
                errors.Add("V-2: " + at + " 에 label 이 없습니다.");
            }

            ValidateActionType(block, choice, at, errors);

            if (choice.check == null)
            {
                noCheckCount++;

                if (choice.onFail != null)
                {
                    errors.Add("V-2: " + at + " 은 check 가 null 인데 on_fail 이 있습니다.");
                }
                if (choice.failText != null)
                {
                    errors.Add("V-2: " + at + " 은 check 가 null 인데 fail_text 가 있습니다.");
                }
            }
            else
            {
                ValidateCheck(choice, at, errors);
            }

            ValidateEffects(choice.onSuccess, choice, at + ".on_success", errors);
            ValidateEffects(choice.onFail, choice, at + ".on_fail", errors);
            ValidateCost(choice.cost, at + ".cost", errors);
        }

        if (noCheckCount < 1)
        {
            errors.Add("V-2: 판정 없는 선택지(check: null)가 최소 1개 필요합니다.");
        }
    }

    private static void ValidateActionType(
        EventBlock block, EventChoice choice, string at, List<string> errors)
    {
        if (string.IsNullOrEmpty(choice.actionType))
        {
            errors.Add("V-1: " + at + " 에 action_type 이 없습니다.");
            return;
        }

        bool known = choice.actionType == EventActionType.General
                  || choice.actionType == EventActionType.None
                  || choice.actionType == EventActionType.Record
                  || choice.actionType == EventActionType.Restore;

        if (!known)
        {
            errors.Add("V-1: " + at + " 알 수 없는 action_type — " + choice.actionType);
            return;
        }

        // record / restore 는 soul·restore 카테고리 전용
        if (block.category == EventCategory.General
            && (choice.actionType == EventActionType.Record
                || choice.actionType == EventActionType.Restore))
        {
            errors.Add("V-1: general 블록에서는 action_type '" + choice.actionType + "' 을 쓸 수 없습니다 — " + at);
        }
    }

    // V-3 / V-4
    private static void ValidateCheck(EventChoice choice, string at, List<string> errors)
    {
        var check = choice.check;

        if (string.IsNullOrEmpty(check.stat))
        {
            errors.Add("V-3: " + at + ".check 에 stat 이 없습니다.");
        }
        else if (check.stat == EventStat.Oil)
        {
            errors.Add("V-3: " + at + ".check.stat 에 oil 은 쓸 수 없습니다.");
        }
        else if (check.stat != EventStat.Plausibility
                 && check.stat != EventStat.Self
                 && check.stat != EventStat.Reputation)
        {
            errors.Add("V-3: " + at + ".check 알 수 없는 stat — " + check.stat);
        }

        if (check.difficulty < EventBlockSchema.MinDifficulty
            || check.difficulty > EventBlockSchema.MaxDifficulty)
        {
            errors.Add(string.Format("V-3: {0}.check.difficulty 는 {1}~{2} 여야 합니다 — {3}",
                at, EventBlockSchema.MinDifficulty, EventBlockSchema.MaxDifficulty, check.difficulty));
        }

        // V-4 실패 나선 차단 — 판정에 쓴 스탯을 on_fail 에서 음수로 깎지 않는다
        if (choice.onFail != null && !string.IsNullOrEmpty(check.stat))
        {
            if (choice.onFail.GetStat(check.stat) < 0)
            {
                errors.Add("V-4: " + at + ".on_fail 이 판정 스탯(" + check.stat + ")을 음수로 깎습니다.");
            }
        }
    }

    // V-7 / V-9
    private static void ValidateEffects(
        EventEffects effects, EventChoice choice, string at, List<string> errors)
    {
        if (effects == null) return;

        CheckStatRange(effects.plausibility, at + ".plausibility", errors);
        CheckStatRange(effects.self, at + ".self", errors);
        CheckStatRange(effects.reputation, at + ".reputation", errors);
        CheckStatRange(effects.oil, at + ".oil", errors);

        if (effects.souls != 0 && effects.souls != 1)
        {
            errors.Add("V-7: " + at + ".souls 는 0 또는 1 이어야 합니다 — " + effects.souls);
        }

        if (effects.progress != 0 && effects.progress != -1)
        {
            errors.Add("V-7: " + at + ".progress 는 0 또는 -1 이어야 합니다 — " + effects.progress);
        }

        // V-9 progress: -1 이면 cost 가 있어야 한다
        if (effects.progress == -1 && (choice.cost == null || choice.cost.IsEmpty))
        {
            errors.Add("V-9: " + at + ".progress 가 -1 이면 cost 가 필요합니다.");
        }
    }

    private static void CheckStatRange(int value, string at, List<string> errors)
    {
        if (value < EventBlockSchema.MinStatDelta || value > EventBlockSchema.MaxStatDelta)
        {
            errors.Add(string.Format("V-7: {0} 는 {1}~{2} 범위여야 합니다 — {3}",
                at, EventBlockSchema.MinStatDelta, EventBlockSchema.MaxStatDelta, value));
        }
    }

    // V-7 — cost 에는 souls·progress 를 넣을 수 없다
    private static void ValidateCost(EventEffects cost, string at, List<string> errors)
    {
        if (cost == null) return;

        if (cost.souls != 0)
        {
            errors.Add("V-7: " + at + " 에 souls 는 넣을 수 없습니다.");
        }
        if (cost.progress != 0)
        {
            errors.Add("V-7: " + at + " 에 progress 는 넣을 수 없습니다.");
        }
    }

    // V-6 / V-10 — 슬롯
    private static void ValidateSlot(EventBlock block, List<string> errors)
    {
        var slot = block.slots;
        if (slot == null) return;

        if (string.IsNullOrEmpty(slot.displaySpan))
        {
            errors.Add("V-10: slots.display_span 이 비어 있습니다.");
        }
        else if (!ContainsSpan(block.narration, slot.displaySpan))
        {
            errors.Add("V-10: slots.display_span 이 narration 의 어느 줄에도 없습니다 — " + slot.displaySpan);
        }

        if (slot.replacements == null || slot.replacements.Length == 0)
        {
            errors.Add("V-6: slots.replacements 가 비어 있습니다.");
            return;
        }

        if (slot.replacements.Length < EventBlockSchema.MinReplacements
            || slot.replacements.Length > EventBlockSchema.MaxReplacements)
        {
            errors.Add(string.Format("V-6: replacements 는 {0}~{1}개여야 합니다 — {2}개",
                EventBlockSchema.MinReplacements, EventBlockSchema.MaxReplacements, slot.replacements.Length));
        }

        for (int i = 0; i < slot.replacements.Length; i++)
        {
            var rep = slot.replacements[i];
            string at = "slots.replacements[" + i + "]";

            if (rep == null)
            {
                errors.Add("V-6: " + at + " 이 null 입니다.");
                continue;
            }

            if (rep.targetMod < EventBlockSchema.MinTargetMod
                || rep.targetMod > EventBlockSchema.MaxTargetMod)
            {
                errors.Add(string.Format("V-6: {0}.target_mod 는 {1}~{2} 여야 합니다 — {3}",
                    at, EventBlockSchema.MinTargetMod, EventBlockSchema.MaxTargetMod, rep.targetMod));
            }

            if (rep.cost == null || rep.cost.oil == 0)
            {
                errors.Add("V-6: " + at + ".cost.oil 은 필수입니다.");
            }

            if (rep.rewrittenNarration == null || rep.rewrittenNarration.Length == 0)
            {
                errors.Add("V-10: " + at + ".rewritten_narration 이 비어 있습니다.");
            }
            else if (!string.IsNullOrEmpty(rep.value)
                     && !ContainsSpan(rep.rewrittenNarration, rep.value))
            {
                errors.Add("V-10: " + at + ".value 가 rewritten_narration 에 없습니다 — " + rep.value);
            }
        }
    }

    private static bool ContainsSpan(string[] lines, string span)
    {
        if (lines == null || string.IsNullOrEmpty(span)) return false;

        for (int i = 0; i < lines.Length; i++)
        {
            if (!string.IsNullOrEmpty(lines[i]) && lines[i].Contains(span)) return true;
        }
        return false;
    }
}
