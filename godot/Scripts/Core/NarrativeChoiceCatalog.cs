using System;
using System.Collections.Generic;
using System.Linq;

namespace EchoesOfTheRift.Core;

public sealed record NarrativeChoiceOption(
    string Id,
    string LabelAr,
    string LabelEn,
    string AftermathAr,
    string AftermathEn,
    bool IsRestoration,
    int ExperienceReward,
    int CurrencyReward,
    string RewardItemId,
    int RewardItemQuantity);

public sealed record NarrativeChoiceDefinition(
    string Id,
    string NpcId,
    string UnlockQuestId,
    string NameAr,
    string NameEn,
    string PromptAr,
    string PromptEn,
    NarrativeChoiceOption First,
    NarrativeChoiceOption Second);

/// <summary>
/// Five bilingual, permanent campaign decisions authored against the current
/// five-region NPC and quest catalogue. Each choice changes later dialogue,
/// the campaign journal, tangible rewards and the final convergence route.
/// </summary>
public static class NarrativeChoiceCatalog
{
    private static readonly NarrativeChoiceDefinition[] ChoiceData =
    [
        new(
            "choice.verdant.root_memory", "npc.verdant.alen", "quest.verdant.roots_that_remember",
            "ذاكرة الجذور", "The Memory of Roots",
            "اكتشفتَ أن قلب الكهف يستطيع إنقاذ القرية، لكنه يحمل ذاكرة الغابة الأخيرة. هل تحمي الذاكرة أم تستخرج القلب؟",
            "The cavern's heart can save the village, but it carries the forest's last memory. Will you preserve it or harvest it?",
            new("preserve_roots", "احمِ قلب الجذور", "Preserve the Root Heart",
                "حمت القرية قلب الجذور، وعادت الجذور تنير الطريق كلما اقترب الصدع. سيذكر ألين أنك اخترت بقاء الغابة.",
                "The village protected the Root Heart, and the roots now light the path when the Rift draws near. Alen remembers that you chose the forest.",
                true, 150, 70, "item.healing_herb", 3),
            new("harvest_rootheart", "استخرج القلب لإنقاذ القرية", "Harvest the Heart to Save the Village",
                "استُخدم القلب لإنقاذ البيوت، لكن ذاكرة الغابة خفتت. سيذكر ألين الثمن الذي دفعته القرية.",
                "The Heart saved the homes, but the forest's memory dimmed. Alen remembers the price the village paid.",
                false, 90, 180, "item.rift_shard", 2)),
        new(
            "choice.ember.kiln_future", "npc.ember.baran", "quest.ember.ashen_pottery",
            "مصير فرن الرماد", "The Kiln Beneath the Ash",
            "عاد الفرن إلى الحياة، لكن قلب الجمر لا يكفي للفرن والبوابة معاً. هل تمنح الحرفيين مستقبلهم أم تحصّن الممر؟",
            "The kiln is alive again, but the Ember Core cannot power both the workshop and the pass. Will you restore the craft or fortify the route?",
            new("restore_kiln", "أبقِ قلب الجمر للفرن والحرفيين", "Keep the Ember Heart for the Kiln",
                "عاد الفرن إلى العمل، وبدأ الحرفيون يصنعون أدوات تساعد القرى على التعافي. سيحمل باران هذا الوعد إلى بقية المناطق.",
                "The kiln returned to work, and its craftsmen began making tools to help the settlements recover. Baran will carry that promise to the other regions.",
                true, 180, 60, "item.ember_core", 2),
            new("fortify_pass", "حوّل القلب إلى تحصين للممر", "Use the Heart to Fortify the Pass",
                "أُغلقت الشقوق حول الممر وأصبح عبوره أكثر أماناً، لكن الفرن لن يعود إلى عمله قريباً.",
                "The fractures around the pass were sealed, making travel safer, but the kiln will remain cold for some time.",
                false, 100, 210, "item.riftsteel_ingot", 1)),
        new(
            "choice.frost.watcher_record", "npc.frost.helia", "quest.frost.windward_records",
            "سجل الحراس المفقودين", "The Missing Watchers' Record",
            "يكشف السجل ما حدث للحراس، لكن نشره قد يوقظ خوف الملاذ. هل تكشف الحقيقة أم تحفظها حتى يهدأ الناس؟",
            "The record reveals what happened to the watchers, but publishing it may unsettle the refuge. Will you reveal the truth or keep it safe until the people are ready?",
            new("reveal_record", "اكشف الحقيقة لأهل الملاذ", "Reveal the Record to the Refuge",
                "قرأ أهل الملاذ السجل وقرروا مواجهة الماضي معاً. بدأت أسماء الحراس تعود إلى الذاكرة.",
                "The refuge read the record and chose to face its past together. The watchers' names began returning to memory.",
                true, 170, 90, "item.frost_essence", 2),
            new("protect_refuge", "احمِ الملاذ من الذعر", "Protect the Refuge from Panic",
                "حُفظ السجل بعيداً عن العامة حتى تهدأ العاصفة. بقيت الحقيقة مسؤولية مشتركة بينك وبين هيليا.",
                "The record was kept from the public until the storm of fear passes. The truth remains a shared burden between you and Helia.",
                false, 100, 190, "item.greater_healing_herb", 1)),
        new(
            "choice.mire.last_lantern", "npc.mire.sada", "quest.mire.last_lantern",
            "مصباح العبّارة الأخيرة", "The Last Ferry Lantern",
            "يقود المصباح إلى ركاب لم يعودوا، لكن تشغيله قد يجذب حراس المستنقع. هل تتبع الضوء أم تؤمّن المرسى؟",
            "The lantern points to passengers who never returned, but lighting it may draw the Mire's guardians. Will you follow the light or secure the landing?",
            new("follow_lantern", "اتبع الضوء وابحث عن الركاب", "Follow the Light and Search",
                "وجدت سدى آثار الركاب، وعادت أسماء المفقودين إلى سجل العبّارة. ظل الضوء دليلاً للمسافرين.",
                "Sada found the passengers' trail, and the missing names returned to the ferry ledger. The lantern became a guide for travellers.",
                true, 190, 60, "item.rift_shard", 2),
            new("secure_landing", "أمّن المرسى أولاً", "Secure the Landing First",
                "أُمنت طرق المرسى وأصبح المسافرون أكثر أماناً، لكن سر المصباح ما زال ينتظر من يلاحقه.",
                "The landing routes were secured and travellers became safer, but the lantern's secret still waits to be followed.",
                false, 110, 200, "item.rift_elixir", 1)),
        new(
            "choice.citadel.erased_names", "npc.citadel.orin", "quest.citadel.names_in_ash",
            "الأسماء الممحوة", "The Erased Names",
            "يمكن إعادة أسماء الحراس إلى السجل، لكن ذلك يوقظ ذاكرة القلعة. هل تعيد الأسماء أم تغلق الأرشيف لحماية الأحياء؟",
            "The watchers' names can be restored, but doing so awakens the Citadel's memory. Will you restore them or seal the archive to protect the living?",
            new("restore_names", "أعد الأسماء إلى السجل", "Restore the Names",
                "عادت أسماء الحراس، وبدأت أصواتهم ترشد الناجين عبر القلعة. حمل أورين قرارك إلى لحظة المواجهة الأخيرة.",
                "The watchers' names returned, and their voices began guiding survivors through the Citadel. Orin will carry your choice into the final confrontation.",
                true, 220, 80, "item.ancient_key", 1),
            new("seal_archive", "أغلق الأرشيف لحماية الأحياء", "Seal the Archive to Protect the Living",
                "أُغلق الأرشيف وتراجعت الأصوات، فنجا من بقي في القلعة. بقيت الأسماء المحذوفة سراً لم يُحل.",
                "The archive was sealed and the voices faded, protecting those still in the Citadel. The erased names remain an unsolved secret.",
                false, 130, 230, "item.riftsteel_ingot", 2))
    ];

    private static readonly IReadOnlyDictionary<string, NarrativeChoiceDefinition> ById =
        ChoiceData.ToDictionary(choice => choice.Id, StringComparer.Ordinal);

    public static IReadOnlyList<NarrativeChoiceDefinition> Choices => ChoiceData;

    public static bool TryGet(string choiceId, out NarrativeChoiceDefinition? definition)
    {
        if (ById.TryGetValue(choiceId ?? "", out NarrativeChoiceDefinition? found))
        {
            definition = found;
            return true;
        }
        definition = null;
        return false;
    }

    public static bool TryGetPending(
        string npcId,
        IReadOnlySet<string> completedQuestIds,
        IReadOnlyDictionary<string, string> recordedChoices,
        out NarrativeChoiceDefinition? definition)
    {
        definition = ChoiceData.FirstOrDefault(choice =>
            string.Equals(choice.NpcId, npcId, StringComparison.Ordinal) &&
            completedQuestIds.Contains(choice.UnlockQuestId) &&
            !recordedChoices.ContainsKey(choice.Id));
        return definition is not null;
    }

    public static bool TryResolveOption(
        string choiceId,
        string optionId,
        out NarrativeChoiceDefinition? definition,
        out NarrativeChoiceOption? option)
    {
        definition = null;
        option = null;
        if (!TryGet(choiceId, out definition) || definition is null)
            return false;

        option = string.Equals(definition.First.Id, optionId, StringComparison.Ordinal)
            ? definition.First
            : string.Equals(definition.Second.Id, optionId, StringComparison.Ordinal)
                ? definition.Second
                : null;
        return option is not null;
    }

    public static bool TryGetRecordedAftermath(
        string npcId,
        IReadOnlyDictionary<string, string> recordedChoices,
        out DialogueLine line)
    {
        foreach (NarrativeChoiceDefinition choice in ChoiceData)
        {
            if (!string.Equals(choice.NpcId, npcId, StringComparison.Ordinal) ||
                !recordedChoices.TryGetValue(choice.Id, out string? optionId) ||
                !TryResolveOption(choice.Id, optionId, out _, out NarrativeChoiceOption? option) ||
                option is null)
                continue;

            line = new DialogueLine(option.AftermathAr, option.AftermathEn);
            return true;
        }

        line = new DialogueLine("", "");
        return false;
    }

    public static bool Validate(out string reason)
    {
        if (ChoiceData.Length != 5 ||
            ChoiceData.Select(choice => choice.Id).Distinct(StringComparer.Ordinal).Count() != ChoiceData.Length ||
            ChoiceData.Select(choice => choice.NpcId).Distinct(StringComparer.Ordinal).Count() != ChoiceData.Length)
        {
            reason = "Exactly five unique campaign choices, each assigned to one NPC, are required.";
            return false;
        }

        foreach (NarrativeChoiceDefinition choice in ChoiceData)
        {
            if (!GameCatalog.NpcById.TryGetValue(choice.NpcId, out NpcDefinition? npc) ||
                !GameCatalog.Quests.ContainsKey(choice.UnlockQuestId) ||
                !string.Equals(npc.QuestId, choice.UnlockQuestId, StringComparison.Ordinal) ||
                string.IsNullOrWhiteSpace(choice.NameAr) ||
                string.IsNullOrWhiteSpace(choice.NameEn) ||
                string.IsNullOrWhiteSpace(choice.PromptAr) ||
                string.IsNullOrWhiteSpace(choice.PromptEn))
            {
                reason = $"Choice '{choice.Id}' is not linked to an existing NPC and that NPC's current story quest.";
                return false;
            }

            NarrativeChoiceOption[] options = [choice.First, choice.Second];
            if (options.Select(option => option.Id).Distinct(StringComparer.Ordinal).Count() != 2 ||
                options.Any(option =>
                    string.IsNullOrWhiteSpace(option.Id) ||
                    string.IsNullOrWhiteSpace(option.LabelAr) ||
                    string.IsNullOrWhiteSpace(option.LabelEn) ||
                    string.IsNullOrWhiteSpace(option.AftermathAr) ||
                    string.IsNullOrWhiteSpace(option.AftermathEn) ||
                    option.ExperienceReward < 0 ||
                    option.CurrencyReward < 0 ||
                    !GameCatalog.Items.ContainsKey(option.RewardItemId) ||
                    option.RewardItemQuantity <= 0))
            {
                reason = $"Choice '{choice.Id}' has duplicate options, missing bilingual text or an invalid reward.";
                return false;
            }
        }

        reason = "";
        return true;
    }
}
