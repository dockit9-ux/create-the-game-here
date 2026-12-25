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

    private static readonly IReadOnlyList<CampaignEndingDefinition> Definitions =
        Array.AsReadOnly(new CampaignEndingDefinition[]
        {
            new(
                "ending.seal_restored",
                SealRestoredFlag,
                "حارس الختم",
                "Keeper of the Seal",
                "أعدت الشظايا إلى قلب الختم، وأصبحت حارساً للبوابة. ستبقى الأختام تحت مراقبتك، ولن تُمحى أسماء الذين ضحّوا من أجل العالم.",
                "You returned the shards to the heart of the seal and became the gate's guardian. The seals will remain watched, and the names of those who sacrificed themselves will not be erased."),
            new(
                "ending.names_freed",
                NamesFreedFlag,
                "الأسماء المحرّرة",
                "The Names Set Free",
                "فتحت السجل المحظور وحرّرت الأصوات التي احتجزها الصدع. عادت الأسماء إلى أهلها، وتحولت ذكريات المفقودين من قيود إلى إرث يحفظه الجميع.",
                "You opened the forbidden ledger and freed the voices trapped by the Rift. The names returned to their people, and the memories of the lost became a shared inheritance instead of chains."),
            new(
                "ending.rift_bound",
                RiftBoundFlag,
                "سيادة الصدع",
                "Sovereign of the Rift",
                "اخترت حمل قوة الصدع بدلاً من دفنها. أصبحت قادراً على توجيهها، لكن العالم سيظل يراقبك خشية أن تتحول الحماية إلى حكم لا ينتهي.",
                "You chose to bear the Rift's power instead of burying it. You can now direct its force, but the world will watch you closely, fearing that protection may become an endless reign.")
        });

    public static IReadOnlyList<CampaignEndingDefinition> All => Definitions;
    public static int Count => Definitions.Count;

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
