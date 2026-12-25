using Godot;
using EchoesOfTheRift.Core;
using EchoesOfTheRift.Systems;

namespace EchoesOfTheRift.World;

/// <summary>
/// Persistent post-campaign reactions from one central resident of each region.
/// The selected finale changes what these characters say; every resident speaks
/// once per ending, and the seen flags survive save/restore.
/// </summary>
public sealed record CampaignEndingReaction(
    string NpcId,
    string RegionId,
    string EndingId,
    DialogueLine Reaction);

public static class CampaignEndingReactionCatalog
{
    private static readonly IReadOnlyList<string> NpcIds =
        Array.AsReadOnly(new string[]
        {
            "npc.mira",
            "npc.ember.marek",
            "npc.frost.eira",
            "npc.mire.salim",
            "npc.citadel.veyra"
        });

    private static readonly IReadOnlyList<CampaignEndingReaction> Reactions =
    [
        // Keeper of the Seal — the world is protected, but its people remember the cost.
        new("npc.mira", "verdant_reach", "ending.seal_restored",
            new("الغابة ستبقى تحت حراسة الختم، لكنني لن أسمح أن ننسى من دفعوا ثمن عودته.",
                "The forest will live beneath the seal's guard, but I will not let us forget those who paid for its return.")),
        new("npc.ember.marek", "ember_scar", "ending.seal_restored",
            new("سأصنع أقفالاً جديدة للممرات. هذه المرة ستكون للحماية، لا لحبس من نحب خلفها.",
                "I will forge new locks for the passes. This time they will protect the living, not imprison the ones we love behind them.")),
        new("npc.frost.eira", "frostveil", "ending.seal_restored",
            new("ستحرس القمم الختم، وسأدرّب جيلاً يعرف أن الحراسة مسؤولية وليست حكماً على الآخرين.",
                "The peaks will watch the seal. I will train a generation that knows guardianship is a duty, not a rule over others.")),
        new("npc.mire.salim", "drowned_mire", "ending.seal_restored",
            new("سأبقي فوانيس ريدووتر مضاءة. إن اقترب الصدع ثانية، فلن يجد أهل المستنقع نائمين.",
                "I will keep Reedwater's lanterns burning. Should the Rift draw near again, it will not find the Mire asleep.")),
        new("npc.citadel.veyra", "hollow_citadel", "ending.seal_restored",
            new("سأعيد بناء مأوى الحراسة الأخيرة، لكن أبوابه ستظل مفتوحة للناجين لا للأوامر وحدها.",
                "I will rebuild the Last Vigil refuge, but its doors will stay open to survivors, not only to commands.")),

        // The Names Set Free — grief is acknowledged and the lost are remembered.
        new("npc.mira", "verdant_reach", "ending.names_freed",
            new("عدت أسمع أسماء الذين فقدناهم. سأكتبها بين جذور الشجرة القديمة حتى لا يختفوا مرة أخرى.",
                "I can hear the names of those we lost again. I will write them among the old tree's roots so they are never erased twice.")),
        new("npc.ember.marek", "ember_scar", "ending.names_freed",
            new("سأنقش أسماء عمال المسبك على النحاس. لم يكونوا وقوداً للنار؛ كانوا عائلة تستحق أن تُذكر.",
                "I will engrave the forge workers' names in copper. They were never fuel for the fire; they were a family worth remembering.")),
        new("npc.frost.eira", "frostveil", "ending.names_freed",
            new("أخيراً نستطيع أن ننادي المفقودين بأسمائهم. سيحمل سجل فروستهولم قصصهم، لا أرقامهم فقط.",
                "At last we can call the lost by name. Frostholm's record will carry their stories, not merely their numbers.")),
        new("npc.mire.salim", "drowned_mire", "ending.names_freed",
            new("سمعت أصوات البحّارة تحت الماء. سأعلّق أسماءهم قرب كل فانوس كي يعرف كل عابر أنهم كانوا هنا.",
                "I heard the sailors' voices beneath the water. I will hang their names beside each lantern so every traveler knows they were here.")),
        new("npc.citadel.veyra", "hollow_citadel", "ending.names_freed",
            new("سيفتح أورين السجل للناس. لن تبقى ذكرى المفقودين سراً في القلعة بعد اليوم.",
                "Orin will open the archive to the people. The memory of the lost will no longer be a secret kept inside the citadel.")),

        // Sovereign of the Rift — hope remains, but trust must now be earned.
        new("npc.mira", "verdant_reach", "ending.rift_bound",
            new("أثق بما فعلته، لكنني سأراقب الجذور. القوة التي تحملها يجب أن تحمي الغابة كل يوم، لا في لحظة واحدة.",
                "I trust what you have done, but I will watch the roots. The power you carry must protect this forest every day, not just once.")),
        new("npc.ember.marek", "ember_scar", "ending.rift_bound",
            new("لن أصنع لك تاجاً من الصدع. سأصنع أدوات للناس كي لا يصبح مصيرهم معلقاً بقوة شخص واحد.",
                "I will not forge you a crown from the Rift. I will forge tools for the people, so their fate never rests on one person's power.")),
        new("npc.frost.eira", "frostveil", "ending.rift_bound",
            new("ستراقب الجبال خطواتك. إن بقيت القوة في خدمتك، فسنتعلم العيش معها؛ وإن خرجت عن السيطرة فسأكون أول من يواجهها.",
                "The mountains will watch your steps. If the power remains your servant, we will learn to live with it; if it slips your control, I will face it first.")),
        new("npc.mire.salim", "drowned_mire", "ending.rift_bound",
            new("الماء يسمع نبض الصدع في داخلك. سأبقي القوارب جاهزة، لكنني أتمنى ألا نحتاج إلى الهرب منك.",
                "The water hears the Rift beating inside you. I will keep the boats ready, though I hope we never need them to flee from you.")),
        new("npc.citadel.veyra", "hollow_citadel", "ending.rift_bound",
            new("سأحرس الناجين وأراقب العرش. اخترت أن تحمل الصدع، وعليك أن تثبت كل يوم أن الحماية لن تتحول إلى سيطرة.",
                "I will guard the survivors and watch the throne. You chose to bear the Rift, and must prove each day that protection will not become control."))
    ];

    public static IReadOnlyList<string> RequiredNpcIds => NpcIds;
    public static IReadOnlyList<CampaignEndingReaction> All => Reactions;

    public static string SeenReactionFlag(string npcId, string endingId) =>
        "world.campaign_ending_reaction_seen." +
        (endingId ?? "").Trim().Replace('.', '_') + "." +
        (npcId ?? "").Trim().Replace('.', '_');

    private static CampaignEndingDefinition? ResolveCurrentEnding()
    {
        if (WorldService.Instance is null ||
            !GodotObject.IsInstanceValid(WorldService.Instance))
            return null;

        HashSet<string> flags = WorldService.Instance.PersistentFlags
            .Where(pair => pair.Value)
            .Select(pair => pair.Key)
            .ToHashSet(StringComparer.Ordinal);
        return CampaignEndingCatalog.Resolve(flags);
    }

    public static bool TryGetReaction(
        string npcId,
        out DialogueLine reaction,
        out string endingId)
    {
        reaction = null!;
        endingId = "";
        if (string.IsNullOrWhiteSpace(npcId))
            return false;

        CampaignEndingDefinition? ending = ResolveCurrentEnding();
        if (ending is null)
            return false;

        CampaignEndingReaction? entry = Reactions.FirstOrDefault(item =>
            item.NpcId == npcId && item.EndingId == ending.Id);
        if (entry is null ||
            WorldService.Instance.HasPersistentFlag(SeenReactionFlag(npcId, ending.Id)))
            return false;

        reaction = entry.Reaction;
        endingId = ending.Id;
        return true;
    }

    public static bool MarkReactionSeen(string npcId, string endingId)
    {
        if (WorldService.Instance is null ||
            !GodotObject.IsInstanceValid(WorldService.Instance) ||
            !Reactions.Any(item => item.NpcId == npcId && item.EndingId == endingId))
            return false;

        return WorldService.Instance.SetPersistentFlag(
            SeenReactionFlag(npcId, endingId));
    }

    public static bool Validate(out string[] issues)
    {
        var failures = new List<string>();
        var keys = new HashSet<string>(StringComparer.Ordinal);

        foreach (CampaignEndingReaction reaction in Reactions)
        {
            string key = reaction.EndingId + "|" + reaction.NpcId;
            if (!keys.Add(key))
                failures.Add("duplicate campaign-ending reaction: " + key);
            if (!CampaignEndingCatalog.All.Any(ending => ending.Id == reaction.EndingId))
                failures.Add("campaign-ending reaction references unknown ending: " + reaction.EndingId);
            if (!GameCatalog.NpcById.ContainsKey(reaction.NpcId))
                failures.Add("campaign-ending reaction references unknown NPC: " + reaction.NpcId);
            if (!GameCatalog.Regions.Any(region => region.Id == reaction.RegionId))
                failures.Add("campaign-ending reaction references unknown region: " + reaction.RegionId);
            if (string.IsNullOrWhiteSpace(reaction.Reaction.Arabic) ||
                string.IsNullOrWhiteSpace(reaction.Reaction.English))
                failures.Add("campaign-ending reaction is not bilingual: " + key);
        }

        foreach (CampaignEndingDefinition ending in CampaignEndingCatalog.All)
        {
            foreach (string npcId in NpcIds)
            {
                if (Reactions.Count(item =>
                    item.EndingId == ending.Id && item.NpcId == npcId) != 1)
                    failures.Add("ending must have exactly one reaction for " +
                        ending.Id + " / " + npcId);
            }
        }

        issues = failures.Distinct(StringComparer.Ordinal).ToArray();
        return issues.Length == 0 &&
            Reactions.Count == CampaignEndingCatalog.Count * NpcIds.Count;
    }
}
