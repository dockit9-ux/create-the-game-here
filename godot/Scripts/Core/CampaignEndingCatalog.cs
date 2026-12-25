namespace EchoesOfTheRift.Core;

public sealed record CampaignEndingDefinition(
    string Id,
    string PersistentFlag,
    string TitleArabic,
    string TitleEnglish,
    string EpilogueArabic,
    string EpilogueEnglish);

/// <summary>
/// Three mutually exclusive, persistent conclusions to the five-region campaign.
/// Orin offers the choices after the Rift Sovereign is defeated. The two deeper
/// conclusions require story evidence gathered through his earlier dialogue.
/// </summary>
public static class CampaignEndingCatalog
{
    public const string SealRestoredFlag = "campaign.ending.seal_restored";
    public const string NamesFreedFlag = "campaign.ending.names_freed";
    public const string RiftBoundFlag = "campaign.ending.rift_bound";

    private static readonly IReadOnlyDictionary<string, IReadOnlyList<string>> RequiredEvidence =
        new Dictionary<string, IReadOnlyList<string>>(StringComparer.Ordinal)
        {
            ["ending.seal_restored"] = Array.Empty<string>(),
            ["ending.names_freed"] = Array.AsReadOnly(new[]
            {
                "story.orin.shared_record",
                "story.sahar.sample_examined",
                "story.eira.blueglass_research",
                "story.salim.chapel_route",
                "story.veyra.seal_fragment"
            }),
            ["ending.rift_bound"] = Array.AsReadOnly(new[]
            {
                "story.orin.forbidden_ledger",
                "story.marek.forge_oath",
                "story.baran.ember_clay",
                "story.helia.wind_map"
            })
        };

    private static readonly IReadOnlyList<CampaignEndingDefinition> Definitions =
        Array.AsReadOnly(new CampaignEndingDefinition[]
        {
            new(
                "ending.seal_restored",
                SealRestoredFlag,
                "حارس الختم",
                "Keeper of the Seal",
                "أعدت الشظايا إلى قلب الختم، وأصبحت حارساً للبوابة. عادت جذور ويلوهيفن إلى النمو، واستعاد مسبك الرماد دفأه، وعادت أبراج فروستفيل لإضاءة الممرات، وأبحرت فوانيس المستنقع من جديد. بقيت أسماء الذين ضحّوا محفوظة، لكن الحراسة أصبحت عهدك الذي لا ينتهي.",
                "You returned the shards to the heart of the seal and became the gate's guardian. Willowhaven's roots began to grow again, the Ashen Forge regained its warmth, Frostveil's watchtowers lit the passes, and the Mire's lanterns sailed once more. The sacrificed were remembered, but guarding the seal became your lifelong vow."),
            new(
                "ending.names_freed",
                NamesFreedFlag,
                "الأسماء المحرّرة",
                "The Names Set Free",
                "فتحت السجل المحظور بعد أن جمعت شهادات من الغابة والجليد والمستنقع وحارسة الختم. تحرّرت الأصوات التي احتجزها الصدع، وعادت الأسماء إلى سجلات أهلها. في ويلوهيفن رُويت حكايات المفقودين حول الموقد، وفي فروستفيل سُمعت أصوات الحراس من دون خوف، وصارت الذكريات إرثاً مشتركاً لا قيداً.",
                "You opened the forbidden ledger after gathering testimony from the forest, the ice, the Mire and the Keeper of the Seal. The voices trapped by the Rift were freed and the names returned to their people's records. In Willowhaven, the lost were remembered around the hearth; in Frostveil, the watchers' voices were heard without fear. Memory became a shared inheritance, not a chain."),
            new(
                "ending.rift_bound",
                RiftBoundFlag,
                "سيادة الصدع",
                "Sovereign of the Rift",
                "اخترت حمل قوة الصدع بعد أن قرأت السجل المحظور وسمعت عهد الحدادين وخرائط الريح. أصبحت قادراً على توجيه الطاقة التي كانت تمزق المناطق الخمس، لكن كل استخدام لها يوقظ صدى جديداً. ازدهرت المدن تحت حمايتك، غير أن الثقة لن تُمنح لك إلى الأبد؛ عليك أن تثبت أن القوة لن تتحول إلى حكم.",
                "You chose to bear the Rift's power after reading the forbidden ledger and hearing the smiths' oath and the wind maps. You can now direct the energy that once tore through the five regions, but every use awakens a new echo. The settlements prosper beneath your protection, yet trust is never permanent; you must prove that power will not become tyranny.")
        });

    public static IReadOnlyList<CampaignEndingDefinition> All => Definitions;
    public static int Count => Definitions.Count;

    /// <summary>Persistent witness flags required by the two secret conclusions.</summary>
    public static IReadOnlyList<string> RequiredStoryEvidence(string endingId) =>
        RequiredEvidence.GetValueOrDefault(endingId) ?? Array.Empty<string>();

    public static int CountCollectedStoryEvidence(
        string endingId, IReadOnlySet<string> persistentFlags) =>
        persistentFlags is null
            ? 0
            : RequiredStoryEvidence(endingId).Count(persistentFlags.Contains);

    public static bool HasRequiredStoryEvidence(
        string endingId, IReadOnlySet<string> persistentFlags) =>
        persistentFlags is not null &&
        RequiredStoryEvidence(endingId).All(persistentFlags.Contains);

    /// <summary>
    /// Returns an ending only when exactly one known outcome flag is present.
    /// Conflicting save data fails closed instead of inventing a winning outcome.
    /// </summary>
    public static CampaignEndingDefinition? Resolve(IReadOnlySet<string> persistentFlags)
    {
        if (persistentFlags is null)
            return null;

        CampaignEndingDefinition[] selected = Definitions
            .Where(ending => persistentFlags.Contains(ending.PersistentFlag))
            .ToArray();
        return selected.Length == 1 ? selected[0] : null;
    }

    public static bool HasAnyEnding(IReadOnlySet<string> persistentFlags) =>
        persistentFlags is not null &&
        Definitions.Any(ending => persistentFlags.Contains(ending.PersistentFlag));

    public static bool HasConflictingEndings(IReadOnlySet<string> persistentFlags) =>
        persistentFlags is not null &&
        Definitions.Count(ending => persistentFlags.Contains(ending.PersistentFlag)) > 1;

    public static bool Validate(out string[] issues)
    {
        var failures = new List<string>();
        var ids = new HashSet<string>(StringComparer.Ordinal);
        var flags = new HashSet<string>(StringComparer.Ordinal);

        if (Definitions.Count != 3)
            failures.Add("The campaign must define exactly three distinct endings.");

        var authoredStoryFlags = GameCatalog.Npcs
            .Where(npc => npc.DialogueGraph is not null)
            .SelectMany(npc => npc.DialogueGraph!.Values)
            .SelectMany(node => node.Choices)
            .SelectMany(choice => choice.Effects)
            .Where(effect => effect.Type == DialogueEffectType.SetPersistentFlag)
            .Select(effect => effect.Value)
            .ToHashSet(StringComparer.Ordinal);

        if (RequiredEvidence.Count != Definitions.Count)
            failures.Add("Every ending must have exactly one story-evidence contract.");
        foreach (CampaignEndingDefinition ending in Definitions)
        {
            if (!RequiredEvidence.ContainsKey(ending.Id))
                failures.Add(ending.Id + ": story-evidence contract is missing.");
            foreach (string requiredFlag in RequiredStoryEvidence(ending.Id))
            {
                if (string.IsNullOrWhiteSpace(requiredFlag) ||
                    !authoredStoryFlags.Contains(requiredFlag))
                    failures.Add(ending.Id + ": required witness flag has no NPC dialogue choice: " + requiredFlag);
            }
        }

        foreach (CampaignEndingDefinition ending in Definitions)
        {
            if (string.IsNullOrWhiteSpace(ending.Id) || !ids.Add(ending.Id))
                failures.Add("Ending IDs must be unique and non-empty.");
            if (string.IsNullOrWhiteSpace(ending.PersistentFlag) ||
                !ending.PersistentFlag.StartsWith("campaign.ending.", StringComparison.Ordinal) ||
                !flags.Add(ending.PersistentFlag))
                failures.Add(ending.Id + ": outcome flag must be unique and use the campaign.ending namespace.");
            if (string.IsNullOrWhiteSpace(ending.TitleArabic) ||
                string.IsNullOrWhiteSpace(ending.TitleEnglish) ||
                string.IsNullOrWhiteSpace(ending.EpilogueArabic) ||
                string.IsNullOrWhiteSpace(ending.EpilogueEnglish))
                failures.Add(ending.Id + ": Arabic and English titles and epilogues are required.");
        }

        issues = failures.ToArray();
        return issues.Length == 0;
    }
}
