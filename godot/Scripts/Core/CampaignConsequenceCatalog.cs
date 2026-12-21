using System;
using System.Collections.Generic;
using System.Linq;

namespace EchoesOfTheRift.Core;

public enum CampaignEndingRoute
{
    Unresolved,
    Restoration,
    Balance,
    Containment
}

public sealed record CampaignConsequenceOutcome(
    int DecisionsRecorded,
    int RestorationDecisions,
    int ContainmentDecisions,
    CampaignEndingRoute Route,
    bool HasAllFiveDecisions);

public sealed record CampaignFinalBossProfile(
    float HealthMultiplier,
    float DamageMultiplier,
    float AttackCooldownMultiplier);

/// <summary>
/// Resolves the five permanent regional decisions into one of three authored
/// campaign routes. An ending is never selected until all five decisions exist.
/// </summary>
public static class CampaignConsequenceCatalog
{
    public static CampaignConsequenceOutcome Resolve(
        IReadOnlyDictionary<string, string> recordedChoices)
    {
        int recorded = 0;
        int restoration = 0;
        int containment = 0;

        foreach (NarrativeChoiceDefinition choice in NarrativeChoiceCatalog.Choices)
        {
            if (!recordedChoices.TryGetValue(choice.Id, out string? optionId) ||
                !NarrativeChoiceCatalog.TryResolveOption(
                    choice.Id, optionId, out _, out NarrativeChoiceOption? option) ||
                option is null)
                continue;

            recorded++;
            if (option.IsRestoration)
                restoration++;
            else
                containment++;
        }

        bool complete = recorded == NarrativeChoiceCatalog.Choices.Count;
        CampaignEndingRoute route = !complete
            ? CampaignEndingRoute.Unresolved
            : restoration >= 4
                ? CampaignEndingRoute.Restoration
                : containment >= 4
                    ? CampaignEndingRoute.Containment
                    : CampaignEndingRoute.Balance;

        return new CampaignConsequenceOutcome(recorded, restoration, containment, route, complete);
    }

    public static CampaignFinalBossProfile GetFinalBossProfile(CampaignEndingRoute route) => route switch
    {
        // Rebuilding alliances makes the final encounter more forgiving.
        CampaignEndingRoute.Restoration => new(.94f, .88f, 1.06f),
        // The balanced route preserves the authored baseline encounter.
        CampaignEndingRoute.Balance => new(1.08f, 1f, 1f),
        // Choosing containment strengthens the Sovereign and accelerates its attacks.
        CampaignEndingRoute.Containment => new(1.24f, 1.16f, .92f),
        _ => new(1f, 1f, 1f)
    };

    public static string GetRouteId(CampaignConsequenceOutcome outcome) => outcome.Route switch
    {
        CampaignEndingRoute.Restoration => "restoration",
        CampaignEndingRoute.Balance => "balance",
        CampaignEndingRoute.Containment => "containment",
        _ => "unresolved"
    };

    public static string GetEndingTitle(CampaignEndingRoute route, bool english) => route switch
    {
        CampaignEndingRoute.Restoration => english ? "The Living Memory" : "الذاكرة الحيّة",
        CampaignEndingRoute.Balance => english ? "The Shattered Accord" : "العهد المتشظّي",
        CampaignEndingRoute.Containment => english ? "The Silent Seal" : "الختم الصامت",
        _ => english ? "The Rift Remains Open" : "ما زال الصدع مفتوحاً"
    };

    public static string GetEndingBody(CampaignEndingRoute route, bool english) => route switch
    {
        CampaignEndingRoute.Restoration => english
            ? "The five regions chose to remember and rebuild. Their restored bonds answer the Rift together, allowing the world to heal without erasing its past."
            : "اختارت المناطق الخمس التذكّر وإعادة البناء. تجيب روابطها المستعادة الصدع معاً، فيبدأ العالم بالتعافي دون محو ماضيه.",
        CampaignEndingRoute.Balance => english
            ? "The regions carry both rescue and sacrifice. The Rift is bound, but its echo remains in the world as a warning that every choice has a cost."
            : "حملت المناطق آثار الإنقاذ والتضحية معاً. قُيّد الصدع، لكن صداه بقي في العالم تذكيراً بأن لكل اختيار ثمناً.",
        CampaignEndingRoute.Containment => english
            ? "The five regions chose safety over remembrance. The Rift is sealed behind a silent archive, and the forgotten names remain beyond its doors."
            : "اختارت المناطق الخمس الأمان على حساب الذاكرة. أُغلق الصدع خلف أرشيف صامت، وبقيت الأسماء المنسية وراء أبوابه.",
        _ => english
            ? "The five regional decisions are not complete. The final route cannot be determined yet."
            : "لم تكتمل قرارات المناطق الخمسة بعد. لا يمكن تحديد مسار النهاية حتى الآن."
    };

    /// <summary>
    /// Returns the five permanent player decisions in campaign order. The ending
    /// screen uses these lines so the epilogue reflects the actual saved choices,
    /// not only the aggregate route classification.
    /// </summary>
    public static IReadOnlyList<string> GetDecisionRecapLines(
        IReadOnlyDictionary<string, string> recordedChoices,
        bool english)
    {
        var lines = new List<string>(NarrativeChoiceCatalog.Choices.Count);
        foreach (NarrativeChoiceDefinition choice in NarrativeChoiceCatalog.Choices)
        {
            if (!recordedChoices.TryGetValue(choice.Id, out string? optionId) ||
                !NarrativeChoiceCatalog.TryResolveOption(
                    choice.Id, optionId, out _, out NarrativeChoiceOption? option) ||
                option is null)
                continue;

            string choiceName = english ? choice.NameEn : choice.NameAr;
            string optionLabel = english ? option.LabelEn : option.LabelAr;
            lines.Add(choiceName + ": " + optionLabel);
        }

        return lines.AsReadOnly();
    }

    public static string GetJournalSummary(CampaignConsequenceOutcome outcome, bool english)
    {
        string counts = english
            ? $"Restoration {outcome.RestorationDecisions}/5 · Containment {outcome.ContainmentDecisions}/5"
            : $"الترميم {outcome.RestorationDecisions}/5 · الاحتواء {outcome.ContainmentDecisions}/5";
        if (!outcome.HasAllFiveDecisions)
            return english
                ? $"Campaign decisions {outcome.DecisionsRecorded}/5 · {counts}"
                : $"قرارات الحملة {outcome.DecisionsRecorded}/5 · {counts}";
        return $"{GetEndingTitle(outcome.Route, english)} · {counts}";
    }

    public static bool Validate(out string reason)
    {
        if (!NarrativeChoiceCatalog.Validate(out reason))
            return false;

        var allRestoration = NarrativeChoiceCatalog.Choices.ToDictionary(
            choice => choice.Id, choice => choice.First.Id, StringComparer.Ordinal);
        var allContainment = NarrativeChoiceCatalog.Choices.ToDictionary(
            choice => choice.Id, choice => choice.Second.Id, StringComparer.Ordinal);
        CampaignConsequenceOutcome restoration = Resolve(allRestoration);
        CampaignConsequenceOutcome containment = Resolve(allContainment);

        CampaignFinalBossProfile restoredBoss = GetFinalBossProfile(CampaignEndingRoute.Restoration);
        CampaignFinalBossProfile balancedBoss = GetFinalBossProfile(CampaignEndingRoute.Balance);
        CampaignFinalBossProfile containedBoss = GetFinalBossProfile(CampaignEndingRoute.Containment);

        if (!restoration.HasAllFiveDecisions ||
            restoration.Route != CampaignEndingRoute.Restoration ||
            containment.Route != CampaignEndingRoute.Containment ||
            restoration.RestorationDecisions != 5 ||
            containment.ContainmentDecisions != 5 ||
            restoredBoss.HealthMultiplier >= containedBoss.HealthMultiplier ||
            restoredBoss.DamageMultiplier >= balancedBoss.DamageMultiplier ||
            containedBoss.DamageMultiplier <= balancedBoss.DamageMultiplier ||
            restoredBoss.AttackCooldownMultiplier <= containedBoss.AttackCooldownMultiplier)
        {
            reason = "The five-choice routes must resolve to distinct endings and meaningfully tune the final boss.";
            return false;
        }

        reason = "";
        return true;
    }
}
