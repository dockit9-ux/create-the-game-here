using System;
using System.Collections.Generic;
using System.Linq;

namespace EchoesOfTheRift.Core;

public sealed record CampaignConsequenceOutcome(
    int DecisionsRecorded,
    int RestorationDecisions,
    int ContainmentDecisions,
    string RouteId,
    bool HasAllFiveDecisions);

/// <summary>
/// Resolves the five regional player decisions into a persistent campaign route.
/// The route changes the true finale's enemy composition, boss challenge profile
/// and epilogue. A partial set of choices is deliberately not mislabelled as an ending.
/// </summary>
public static class CampaignConsequenceCatalog
{
    public const int RequiredDecisionCount = 5;

    public static CampaignConsequenceOutcome Evaluate(
        IReadOnlyDictionary<string, string>? recordedChoices)
    {
        int recorded = 0;
        int restoration = 0;
        int containment = 0;

        if (recordedChoices is not null)
        {
            foreach (NarrativeChoiceDefinition choice in NarrativeChoiceCatalog.Choices)
            {
                if (!recordedChoices.TryGetValue(choice.Id, out string? selected))
                    continue;

                if (string.Equals(selected, choice.First.Id, StringComparison.Ordinal))
                {
                    recorded++;
                    restoration++;
                }
                else if (string.Equals(selected, choice.Second.Id, StringComparison.Ordinal))
                {
                    recorded++;
                    containment++;
                }
            }
        }

        bool complete = recorded == RequiredDecisionCount;
        string route = !complete
            ? "unresolved"
            : restoration >= 4
                ? "restoration"
                : restoration <= 1
                    ? "containment"
                    : "balance";

        return new CampaignConsequenceOutcome(
            recorded, restoration, containment, route, complete);
    }

    public static string GetEncounterRouteId(string routeId) =>
        routeId is "restoration" or "containment" ? routeId : "balance";

    public static string GetRouteTitle(string routeId, bool english) =>
        (routeId, english) switch
        {
            ("restoration", true) => "The Living Accord",
            ("containment", true) => "The Sealed Legacy",
            ("balance", true) => "The Measured Dawn",
            ("restoration", false) => "عهد الحياة",
            ("containment", false) => "الإرث المختوم",
            ("balance", false) => "فجر الاتزان",
            (_, true) => "An Unfinished Choice",
            _ => "قرار لم يكتمل"
        };

    public static string GetEndingBody(CampaignConsequenceOutcome outcome, bool english)
    {
        if (!outcome.HasAllFiveDecisions)
        {
            return english
                ? $"The Rift has fallen silent, but only {outcome.DecisionsRecorded} of the five regional decisions were recorded. The other histories remain unsettled; return to the people of Aetheria to complete what was left unanswered."
                : $"خفت صوت الصدع، لكن القرارات الإقليمية المحفوظة هي {outcome.DecisionsRecorded} من أصل خمسة. ما تبقى من مصائر الناس لم يُحسم بعد؛ عُد إلى أهل أثيريا وأكمل ما تركته بلا جواب.";
        }

        return (outcome.RouteId, english) switch
        {
            ("restoration", true) =>
                "You chose to preserve what could still live. The villages kept their roots, the forge kept its people, the refuge faced its truth, the ferry found its lost, and the Citadel remembered its names. The five regions answer the Rift together.",
            ("restoration", false) =>
                "اخترت أن تحمي ما بقي قابلاً للحياة. احتفظت القرى بجذورها، وعاد عمال المسبك، وواجه الملاذ حقيقته، وعثرت العبّارة على المفقودين، واستعادت القلعة أسماءها. توحّدت المناطق الخمس في مواجهة الصدع.",
            ("containment", true) =>
                "You chose safety through restraint. The furnace was secured, the refuge shielded, the landing protected and the archive sealed. Aetheria survives, but some truths and promises remain buried beneath the quiet.",
            ("containment", false) =>
                "اخترت الأمان عبر الاحتواء. ثُبّت قلب الفرن، وحُمي الملاذ، وتأمّن المرسى، وأُغلق السجل. نجت أثيريا، لكن بعض الحقائق والوعود بقيت مدفونة تحت الصمت.",
            ("balance", true) =>
                "You refused an easy answer. Some communities were asked to remember, others to endure, and every region carried a different part of the cost. The Rift fell, not because the past was erased, but because Aetheria chose to face it together.",
            ("balance", false) =>
                "لم تختر إجابة سهلة. طُلب من بعض المجتمعات أن تتذكر، ومن أخرى أن تصمد، وحملت كل منطقة جزءاً مختلفاً من الثمن. سقط الصدع لا لأن الماضي مُحي، بل لأن أثيريا قررت مواجهته معاً.",
            (_, true) =>
                $"The Rift fell silent, but {outcome.DecisionsRecorded} of five regional decisions were recorded. The remaining stories are still waiting for their answer.",
            _ =>
                $"خفت صوت الصدع، لكن القرارات المحفوظة هي {outcome.DecisionsRecorded} من أصل خمسة. ما تبقى من الحكايات ما زال ينتظر إجابته."
        };
    }

    public static string GetDecisionSummary(CampaignConsequenceOutcome outcome, bool english) =>
        english
            ? $"Regional decisions recorded: {outcome.DecisionsRecorded}/{RequiredDecisionCount} · restoration {outcome.RestorationDecisions} · containment {outcome.ContainmentDecisions}"
            : $"القرارات الإقليمية المحفوظة: {outcome.DecisionsRecorded}/{RequiredDecisionCount} · الترميم {outcome.RestorationDecisions} · الاحتواء {outcome.ContainmentDecisions}";

    public static bool Validate(out string reason)
    {
        if (NarrativeChoiceCatalog.Choices.Count != RequiredDecisionCount)
        {
            reason = $"Exactly {RequiredDecisionCount} regional decisions are required.";
            return false;
        }

        var restorationProbe = new Dictionary<string, string>(StringComparer.Ordinal);
        var containmentProbe = new Dictionary<string, string>(StringComparer.Ordinal);
        foreach (NarrativeChoiceDefinition choice in NarrativeChoiceCatalog.Choices)
        {
            restorationProbe[choice.Id] = choice.First.Id;
            containmentProbe[choice.Id] = choice.Second.Id;
        }

        CampaignConsequenceOutcome restoration = Evaluate(restorationProbe);
        CampaignConsequenceOutcome containment = Evaluate(containmentProbe);
        CampaignConsequenceOutcome balanced = Evaluate(new Dictionary<string, string>(StringComparer.Ordinal)
        {
            [NarrativeChoiceCatalog.Choices[0].Id] = NarrativeChoiceCatalog.Choices[0].First.Id,
            [NarrativeChoiceCatalog.Choices[1].Id] = NarrativeChoiceCatalog.Choices[1].First.Id,
            [NarrativeChoiceCatalog.Choices[2].Id] = NarrativeChoiceCatalog.Choices[2].First.Id,
            [NarrativeChoiceCatalog.Choices[3].Id] = NarrativeChoiceCatalog.Choices[3].Second.Id,
            [NarrativeChoiceCatalog.Choices[4].Id] = NarrativeChoiceCatalog.Choices[4].Second.Id
        });
        CampaignConsequenceOutcome partial = Evaluate(
            new Dictionary<string, string>(StringComparer.Ordinal)
            {
                [NarrativeChoiceCatalog.Choices[0].Id] = NarrativeChoiceCatalog.Choices[0].First.Id
            });

        if (restoration.RouteId != "restoration" ||
            containment.RouteId != "containment" ||
            balanced.RouteId != "balance" ||
            partial.RouteId != "unresolved" ||
            partial.HasAllFiveDecisions ||
            restoration.DecisionsRecorded != RequiredDecisionCount ||
            containment.DecisionsRecorded != RequiredDecisionCount)
        {
            reason = "Regional decision routes did not resolve to the expected finale outcomes.";
            return false;
        }

        reason = "";
        return true;
    }
}
