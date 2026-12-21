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
    int ExperienceReward,
    int CurrencyReward,
    string RewardItemId,
    int RewardItemQuantity,
    string FollowUpQuestId);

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

public sealed record CampaignEndingProfile(
    string Id,
    string ChapterAr,
    string ChapterEn,
    string TitleAr,
    string TitleEn,
    string StoryAr,
    string StoryEn,
    string SubtitleAr,
    string SubtitleEn,
    int RestorationChoices,
    int ShelterChoices);

/// <summary>
/// Five authored regional decisions. A choice is made only after its related
/// story quest has been completed, is saved in QuestSnapshot, grants a distinct
/// tangible reward, appears in the journal, and changes that NPC's later dialogue.
/// </summary>
public static class NarrativeChoiceCatalog
{
    private static readonly HashSet<string> RestorationOptionIds = new(StringComparer.Ordinal)
    {
        "preserve_roots", "rescue_workers", "reveal_record", "follow_lantern", "restore_names"
    };

    private static readonly HashSet<string> ShelterOptionIds = new(StringComparer.Ordinal)
    {
        "harvest_rootheart", "stabilize_furnace", "protect_refuge", "secure_landing", "seal_archive"
    };

    private static readonly CampaignEndingProfile RestoredDawn = new(
        "restored_dawn",
        "فجر أثيريا المستعاد", "THE RESTORED DAWN",
        "فجر الذاكرة", "DAWN OF MEMORY",
        "لم تُشفَ أثيريا بالقوة وحدها. حين اختارت المناطق حماية الجذور وإنقاذ العمال وكشف الحقيقة واتباع الضوء وإعادة الأسماء، عادت الينابيع لتنبض معاً. صار الناجون شهوداً على عالم يتذكر ولا ينسى.",
        "Aetheria was not healed by force alone. The regions chose to protect the roots, rescue the workers, reveal the truth, follow the lantern and restore the erased names. The five sources beat as one, and the survivors became keepers of a world that remembers.",
        "الينابيع الخمسة تحمل الآن أسماء من أعادوها إلى النور.",
        "The five sources now carry the names of those who brought them back to the light.",
        0, 0);

    private static readonly CampaignEndingProfile ShelteredDawn = new(
        "sheltered_dawn",
        "عهد الحراس", "THE GUARDIANS' COVENANT",
        "العهد الأخير", "THE LAST COVENANT",
        "عندما اختار أهل المناطق حماية الأحياء وتثبيت الممالك وترك بعض الأسرار مختومة، لم تعد الينابيع تحرس ذاكرة العالم وحدها؛ بل حرسها الأحياء. نجا العالم، لكنه سيتعلم ببطء ثمن الأسرار التي بقيت مغلقة.",
        "When the regions chose to shelter the living, stabilize the kingdoms and leave certain secrets sealed, the ancient sources were no longer the world's only guardians. The survivors became their wardens. Aetheria endured, though the cost of its buried truths will unfold slowly.",
        "نجت أثيريا بعهد جديد من الحماية وضبط القوة.",
        "Aetheria endured through a new covenant of protection and restraint.",
        0, 0);

    private static readonly CampaignEndingProfile FivefoldAccord = new(
        "fivefold_accord",
        "ميثاق الينابيع الخمسة", "THE FIVEFOLD ACCORD",
        "طريقان إلى فجر واحد", "TWO PATHS, ONE DAWN",
        "لم تتفق المناطق على طريق واحد. اختار بعضها كشف الذاكرة، واختار بعضها حماية من بقي حياً. فبنى الناجون ميثاقاً يجمع الحقيقة والأمان، ولم تعد الممالك كما كانت، لكنها اختارت أن تتشارك مسؤولية الينابيع الخمسة.",
        "The regions did not choose one road. Some brought their buried memories into the open; others protected those who remained. The survivors forged an accord between truth and shelter. The kingdoms were not restored as they had been, but they chose to share the burden of the five sources.",
        "لم يُعَد العالم كما كان؛ بل اختار أن يُبنى معاً.",
        "The world was not restored as it was; it chose to be rebuilt together.",
        0, 0);

    private static readonly CampaignEndingProfile UnresolvedEnding = new(
        "unresolved",
        "الينابيع تنتظر", "THE SOURCES STILL WAIT",
        "لم تكتمل الحكاية", "THE STORY IS NOT COMPLETE",
        "ما زالت بعض المناطق تنتظر قرارك الأخير. لا يمكن تحديد مصير أثيريا قبل اكتمال اختياراتها.",
        "Some regions are still waiting for your final decision. Aetheria's fate cannot be determined until every choice is recorded.",
        "أكمل القرارات الإقليمية لفتح الخاتمة.",
        "Complete the regional choices to reveal the ending.",
        0, 0);

    private static readonly NarrativeChoiceDefinition[] ChoiceData =
    [
        new(
            "choice.verdant.root_memory", "npc.verdant.alen", "quest.verdant.roots_that_remember",
            "ذاكرة الجذور", "The Memory of Roots",
            "تستطيع الجذور شفاء القرية، لكن قلبها الأخير يحمل ذاكرة الغابة. ماذا تختار؟",
            "The roots can heal the village, but their last heart carries the forest's memory. What will you choose?",
            new("preserve_roots", "احمِ قلب الجذور", "Preserve the Root Heart",
                "أعاد أهل القرية حماية البستان، وصارت الجذور ترسل ضوءاً أخضر كلما اقترب الصدع.",
                "The villagers protected the grove. Its roots now answer the Rift with a green light.",
                150, 70, "item.healing_herb", 3, "quest.choice.verdant.preserve_roots"),
            new("harvest_rootheart", "استخرج القلب لإنقاذ القرية", "Harvest the Heart to Save the Village",
                "استُخدم قلب الجذور لإنقاذ البيوت، لكن ذاكرة الغابة أصبحت أضعف. سيذكر ألين قرارك.",
                "The Root Heart saved the homes, but the forest's memory weakened. Alen will remember your decision.",
                90, 180, "item.rift_shard", 2, "quest.choice.verdant.harvest_rootheart")),
        new(
            "choice.ember.forge_workers", "npc.ember.marek", "quest.ember.ashen_forge",
            "مصير عمال المسبك", "The Forge Workers",
            "الحرارة ترتفع تحت المسبك. يمكنك إنقاذ العمال الآن أو تثبيت قلب الفرن قبل أن ينهار.",
            "Heat is rising beneath the forge. You can rescue the workers now or stabilize the furnace before it collapses.",
            new("rescue_workers", "أنقذ العمال أولاً", "Rescue the Workers First",
                "عاد العمال إلى عائلاتهم، وأقسم مَرْكِن أن يصنع لك عتاداً لا ينسى جميلك.",
                "The workers returned to their families. Marek vowed to craft equipment worthy of your kindness.",
                180, 60, "item.ember_core", 2, "quest.choice.ember.rescue_workers"),
            new("stabilize_furnace", "ثبّت قلب الفرن", "Stabilize the Furnace",
                "استقر قلب الفرن وأصبح المسبك أكثر أماناً، لكن بعض العمال غادروا قبل عودتك.",
                "The furnace heart stabilized and the forge became safer, though some workers left before you returned.",
                100, 210, "item.riftsteel_ingot", 1, "quest.choice.ember.stabilize_furnace")),
        new(
            "choice.frost.brothers_record", "npc.frost.eira", "quest.frost.blueglass_cavern",
            "سجل الأخ المفقود", "The Missing Watcher's Record",
            "يحمل السجل حقيقة قد تهز ملاذ فروستفيل. هل تكشفه للناس أم تحميهم من الحقيقة الآن؟",
            "The record holds a truth that could shake Frostholm. Will you reveal it or protect the refuge from it for now?",
            new("reveal_record", "اكشف الحقيقة", "Reveal the Truth",
                "قرأ أهل الملاذ السجل، واختاروا مواجهة الماضي معاً. لن تنسى إيرا أنك وثقت بهم.",
                "The refuge read the record and chose to face its past together. Eira will remember your trust in them.",
                170, 90, "item.frost_essence", 2, "quest.choice.frost.reveal_record"),
            new("protect_refuge", "احمِ الملاذ من الذعر", "Protect the Refuge from Panic",
                "حفظت السجل بعيداً عن العامة حتى يهدأ الخوف. بقيت الحقيقة مع إيرا وأصبحت مسؤوليتكما.",
                "You kept the record from the public until fear subsides. The truth remains between you and Eira.",
                100, 190, "item.greater_healing_herb", 1, "quest.choice.frost.protect_refuge")),
        new(
            "choice.mire.last_ferry", "npc.mire.salim", "quest.mire.drowned_chapel",
            "مصباح العبّارة الأخيرة", "The Last Ferry Lantern",
            "يقود المصباح إلى ركاب لم يعودوا، لكن تشغيله قد يجذب حراس المستنقع. هل تتبع الضوء أم تؤمن المرسى؟",
            "The lantern points to passengers who never returned, but lighting it may attract the Mire's guardians. Follow the light or secure the landing?",
            new("follow_lantern", "اتبع الضوء وابحث عن الركاب", "Follow the Light and Search",
                "عثر سليم على أثر الركاب، وعادت العبّارة تحمل أسماء من ظن الجميع أنهم فُقدوا.",
                "Salim found the passengers' trail. The ferry returned carrying the names of those everyone thought lost.",
                190, 60, "item.rift_shard", 2, "quest.choice.mire.follow_lantern"),
            new("secure_landing", "أمّن المرسى أولاً", "Secure the Landing First",
                "أصبح المرسى آمناً للمسافرين، لكن سر المصباح ما زال ينتظر من يلاحقه.",
                "The landing is now safe for travellers, but the lantern's secret still waits to be followed.",
                110, 200, "item.rift_elixir", 1, "quest.choice.mire.secure_landing")),
        new(
            "choice.citadel.vanished_names", "npc.citadel.veyra", "quest.citadel.void_vault",
            "الأسماء الممحوة", "The Erased Names",
            "يمكن إعادة أسماء الحراس إلى السجل، لكن ذلك يوقظ ذاكرة القلعة. هل تعيد الأسماء أم تغلق السجل؟",
            "The watchers' names can be restored, but doing so awakens the Citadel's memory. Restore them or seal the archive?",
            new("restore_names", "أعد الأسماء إلى السجل", "Restore the Names",
                "عادت أسماء الحراس، وبدأت أصواتهم ترشد الناجين عبر القلعة. حملت فيرا قرارك إلى النهاية.",
                "The watchers' names returned, and their voices began guiding survivors through the Citadel. Veyra carried your choice toward the end.",
                220, 80, "item.ancient_key", 1, "quest.choice.citadel.restore_names"),
            new("seal_archive", "أغلق السجل لحماية الأحياء", "Seal the Archive to Protect the Living",
                "أُغلق السجل وتراجعت الأصوات، فنجا من بقي في القلعة. بقيت الأسماء المحذوفة سراً لم يُحل.",
                "The archive sealed and the voices faded, protecting those still in the Citadel. The erased names remain an unsolved secret.",
                130, 230, "item.riftsteel_ingot", 2, "quest.choice.citadel.seal_archive"))
    ];

    public static IReadOnlyList<NarrativeChoiceDefinition> Choices => ChoiceData;

    public static bool IsFollowUpQuestUnlocked(string questId, IReadOnlyDictionary<string, string> recordedChoices)
    {
        HashSet<string> authoredOptionIds = ChoiceData
            .SelectMany(choice => new[] { choice.First.Id, choice.Second.Id })
            .ToHashSet(StringComparer.Ordinal);
        HashSet<string> classifiedOptionIds = RestorationOptionIds
            .Concat(ShelterOptionIds)
            .ToHashSet(StringComparer.Ordinal);
        if (RestorationOptionIds.Overlaps(ShelterOptionIds) ||
            !authoredOptionIds.SetEquals(classifiedOptionIds))
            return false;

        foreach (NarrativeChoiceDefinition choice in ChoiceData)
        {
            if (string.Equals(choice.First.FollowUpQuestId, questId, StringComparison.Ordinal))
                return recordedChoices.TryGetValue(choice.Id, out string? firstSelected) &&
                    string.Equals(firstSelected, choice.First.Id, StringComparison.Ordinal);
            if (string.Equals(choice.Second.FollowUpQuestId, questId, StringComparison.Ordinal))
                return recordedChoices.TryGetValue(choice.Id, out string? secondSelected) &&
                    string.Equals(secondSelected, choice.Second.Id, StringComparison.Ordinal);
        }
        return true;
    }

    public static bool TryGetNpcFollowUpQuest(string npcId, IReadOnlyDictionary<string, string> recordedChoices, out string questId)
    {
        foreach (NarrativeChoiceDefinition choice in ChoiceData)
        {
            if (!string.Equals(choice.NpcId, npcId, StringComparison.Ordinal) ||
                !recordedChoices.TryGetValue(choice.Id, out string? selected))
                continue;
            if (string.Equals(selected, choice.First.Id, StringComparison.Ordinal))
            {
                questId = choice.First.FollowUpQuestId;
                return true;
            }
            if (string.Equals(selected, choice.Second.Id, StringComparison.Ordinal))
            {
                questId = choice.Second.FollowUpQuestId;
                return true;
            }
        }
        questId = "";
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
        definition = ChoiceData.FirstOrDefault(choice =>
            string.Equals(choice.Id, choiceId, StringComparison.Ordinal));
        option = definition is null
            ? null
            : new[] { definition.First, definition.Second }.FirstOrDefault(item =>
                string.Equals(item.Id, optionId, StringComparison.Ordinal));
        return definition is not null && option is not null;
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

    /// <summary>
    /// The final campaign gate requires one persisted decision in each region
    /// and completion of the follow-up quest selected by that decision.
    /// The unchosen, mutually exclusive alternative is never required.
    /// </summary>
    public static bool AreRegionalConsequencesComplete(
        IReadOnlySet<string> completedQuestIds,
        IReadOnlyDictionary<string, string> recordedChoices)
    {
        ArgumentNullException.ThrowIfNull(completedQuestIds);
        ArgumentNullException.ThrowIfNull(recordedChoices);

        return ChoiceData.All(choice =>
            recordedChoices.TryGetValue(choice.Id, out string? optionId) &&
            TryResolveOption(choice.Id, optionId, out _, out NarrativeChoiceOption? option) &&
            option is not null &&
            completedQuestIds.Contains(GameCatalog.NormalizeQuestId(option.FollowUpQuestId)));
    }

    /// <summary>Return the selected consequences for the localized final epilogue.</summary>
    public static IReadOnlyList<string> GetEndingConsequences(
        bool english,
        IReadOnlyDictionary<string, string> recordedChoices)
    {
        ArgumentNullException.ThrowIfNull(recordedChoices);
        List<string> lines = [];
        foreach (NarrativeChoiceDefinition choice in ChoiceData)
        {
            if (!recordedChoices.TryGetValue(choice.Id, out string? optionId) ||
                !TryResolveOption(choice.Id, optionId, out _, out NarrativeChoiceOption? option) ||
                option is null)
                continue;

            string region = english ? choice.NameEn : choice.NameAr;
            string aftermath = english ? option.AftermathEn : option.AftermathAr;
            lines.Add($"{region}: {aftermath}");
        }
        return lines;
    }

    /// <summary>
    /// Resolves the closing campaign state from all five saved regional decisions.
    /// Rescue/truth/restoration choices, shelter/stability choices and mixed choices
    /// produce different final epilogues.
    /// </summary>
    public static CampaignEndingProfile ResolveCampaignEnding(
        IReadOnlyDictionary<string, string> recordedChoices)
    {
        ArgumentNullException.ThrowIfNull(recordedChoices);
        int restoration = 0;
        int shelter = 0;
        int resolved = 0;

        foreach (NarrativeChoiceDefinition choice in ChoiceData)
        {
            if (!recordedChoices.TryGetValue(choice.Id, out string? optionId) ||
                !TryResolveOption(choice.Id, optionId, out _, out NarrativeChoiceOption? option) ||
                option is null)
                continue;

            resolved++;
            if (RestorationOptionIds.Contains(option.Id))
                restoration++;
            else if (ShelterOptionIds.Contains(option.Id))
                shelter++;
        }

        if (resolved != ChoiceData.Length ||
            restoration + shelter != ChoiceData.Length)
            return UnresolvedEnding with
            {
                RestorationChoices = restoration,
                ShelterChoices = shelter
            };

        // With five binary regional decisions, a simple 3/2 majority always
        // exists. Reserve the pure endings for a strong 4-or-5 decision alignment;
        // a 3/2 split deliberately unlocks the Fivefold Accord route.
        CampaignEndingProfile profile = restoration >= 4
            ? RestoredDawn
            : shelter >= 4 ? ShelteredDawn : FivefoldAccord;
        return profile with
        {
            RestorationChoices = restoration,
            ShelterChoices = shelter
        };
    }

    public static bool Validate(out string reason)
    {
        if (ChoiceData.Length != 5 ||
            ChoiceData.Select(choice => choice.Id).Distinct(StringComparer.Ordinal).Count() != ChoiceData.Length ||
            ChoiceData.Select(choice => choice.NpcId).Distinct(StringComparer.Ordinal).Count() != ChoiceData.Length)
        {
            reason = "Exactly five unique regional choices with one assigned NPC each are required.";
            return false;
        }

        foreach (NarrativeChoiceDefinition choice in ChoiceData)
        {
            if (!GameCatalog.NpcById.TryGetValue(choice.NpcId, out NpcDefinition? npc) ||
                !GameCatalog.Quests.ContainsKey(choice.UnlockQuestId) ||
                (npc.QuestId != choice.UnlockQuestId &&
                 npc.AdditionalQuestIds?.Contains(choice.UnlockQuestId, StringComparer.Ordinal) != true))
            {
                reason = $"Narrative choice '{choice.Id}' has an unknown NPC or is not tied to that NPC's completed story quest.";
                return false;
            }

            NarrativeChoiceOption[] options = [choice.First, choice.Second];
            if (options.Select(option => option.Id).Distinct(StringComparer.Ordinal).Count() != 2 ||
                options.Select(option => option.FollowUpQuestId).Distinct(StringComparer.Ordinal).Count() != 2 ||
                options.Any(option =>
                    string.IsNullOrWhiteSpace(option.LabelAr) ||
                    string.IsNullOrWhiteSpace(option.LabelEn) ||
                    string.IsNullOrWhiteSpace(option.AftermathAr) ||
                    string.IsNullOrWhiteSpace(option.AftermathEn) ||
                    option.ExperienceReward < 0 ||
                    option.CurrencyReward < 0 ||
                    !GameCatalog.Items.ContainsKey(option.RewardItemId) ||
                    option.RewardItemQuantity <= 0 ||
                    string.IsNullOrWhiteSpace(option.FollowUpQuestId) ||
                    !GameCatalog.Quests.ContainsKey(option.FollowUpQuestId)))
            {
                reason = $"Narrative choice '{choice.Id}' has missing text or an invalid consequence reward.";
                return false;
            }
        }

        reason = "";
        return true;
    }
}
