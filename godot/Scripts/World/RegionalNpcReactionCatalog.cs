using EchoesOfTheRift.Core;
using EchoesOfTheRift.Systems;

namespace EchoesOfTheRift.World;

/// <summary>
/// Short, authored epilogues for the people living in each settlement.
/// Their responses are unlocked by the player's saved village-protection
/// consequence, not by visiting a generic dialogue node or replaying an event.
/// </summary>
public sealed record RegionalNpcReaction(
    string NpcId,
    string RegionId,
    DialogueLine Reaction);

public static class RegionalNpcReactionCatalog
{
    private static readonly IReadOnlyList<RegionalNpcReaction> Reactions =
    [
        new("npc.mira", "verdant_reach",
            new("عاد المطر إلى الغابة من دون صرخات الصدع. ويلوهيفن مدينة لك، وسأخبر الحراس بما فعلت.",
                "The rain has returned without the Rift's screams. Willowhaven owes you, and I will tell the wardens what you did.")),
        new("npc.verdant.alen", "verdant_reach",
            new("لقد نجت الينابيع والجذور. سأضيف ما حدث إلى سجل الغابة؛ هذه المرة سيبقى الأمل أطول من الخوف.",
                "The springs and roots survived. I will add this to the forest record; this time hope will outlast the fear.")),

        new("npc.ember.marek", "ember_scar",
            new("وصلت أخبار إنقاذ مخيم آشْفول إلى المسبك. لم يعد الرماد يخفي طريق العودة، وسنبدأ إعادة البناء.",
                "News of Ashfall's rescue reached the forge. The ash no longer hides the road home; we can begin rebuilding.")),
        new("npc.ember.baran", "ember_scar",
            new("حافظت على أفران المخيم من السقوط. سأصنع لك شيئاً يليق بمن وقف أمام الجمر ولم يتراجع.",
                "You kept the camp's kilns from falling. I will make something worthy of the one who stood before the embers and did not retreat.")),

        new("npc.frost.eira", "frostveil",
            new("عاد الناجون من العاصفة البيضاء. سيُذكر اسمك في سجل فروستهولم إلى جانب أسماء الحراس الذين عادوا.",
                "The survivors of the whiteout are home. Your name will stand in Frostholm's record beside the wardens who returned.")),
        new("npc.frost.helia", "frostveil",
            new("لم تعد آثار الدورية تضيع تحت الثلج. لقد منحتنا وقتاً لنفهم ما يحدث في الجبال قبل العاصفة القادمة.",
                "The patrol's tracks no longer vanish beneath the snow. You gave us time to understand the mountains before the next storm.")),

        new("npc.mire.salim", "drowned_mire",
            new("أضاءت فوانيس ريدووتر من جديد. سيعرف المسافرون أن هناك طريقاً آمناً عبر المستنقع، ولو لليلة أخرى.",
                "Reedwater's lanterns shine again. Travelers will know there is a safe way through the Mire, at least for another night.")),
        new("npc.mire.sada", "drowned_mire",
            new("سمعت الفوانيس تغني من جديد فوق الماء. لم تنقذ المرسى وحده، بل أعدت للناس سبباً كي ينتظروا الغد.",
                "I heard the lanterns singing over the water again. You saved more than the landing; you gave people a reason to wait for tomorrow.")),

        new("npc.citadel.veyra", "hollow_citadel",
            new("صمد مأوى الحراسة الأخيرة أمام الصدع. لم يعد الناجون يختبئون في الظلام وحدهم؛ أصبح لهم مستقبل يمكن الدفاع عنه.",
                "The Last Vigil refuge held against the Rift. The survivors no longer hide alone in the dark; they have a future worth defending.")),
        new("npc.citadel.orin", "hollow_citadel",
            new("سأكتب أسماء الناجين في السجل، لا أسماء الذين فقدناهم فقط. لقد غيرت معنى الحراسة الأخيرة.",
                "I will write the survivors' names into the archive, not only the names we lost. You changed what the Last Vigil means."))
    ];

    public static IReadOnlyList<RegionalNpcReaction> All => Reactions;

    public static string SeenReactionFlag(string npcId) =>
        "world.npc_reaction_seen." + (npcId ?? "").Trim().Replace('.', '_');

    public static bool TryGetCompletedReaction(string npcId, out DialogueLine reaction)
    {
        RegionalNpcReaction? entry = Reactions.FirstOrDefault(item =>
            string.Equals(item.NpcId, npcId, StringComparison.Ordinal));
        if (entry is null ||
            WorldService.Instance.HasPersistentFlag(SeenReactionFlag(npcId)) ||
            !WorldService.Instance.HasPersistentFlag(
                RegionalActivityCatalog.VillageProtectedFlag(entry.RegionId)))
        {
            reaction = null!;
            return false;
        }

        reaction = entry.Reaction;
        return true;
    }

    public static bool MarkReactionSeen(string npcId)
    {
        if (!Reactions.Any(item =>
            string.Equals(item.NpcId, npcId, StringComparison.Ordinal)))
            return false;

        return WorldService.Instance.SetPersistentFlag(SeenReactionFlag(npcId));
    }

    public static bool Validate(out string[] issues)
    {
        var failures = new List<string>();
        var seen = new HashSet<string>(StringComparer.Ordinal);

        foreach (RegionalNpcReaction reaction in Reactions)
        {
            if (!seen.Add(reaction.NpcId))
                failures.Add("duplicate regional NPC reaction: " + reaction.NpcId);
            if (!GameCatalog.NpcById.ContainsKey(reaction.NpcId))
                failures.Add("regional NPC reaction references unknown character: " + reaction.NpcId);
            if (!GameCatalog.Regions.Any(region => region.Id == reaction.RegionId))
                failures.Add("regional NPC reaction references unknown region: " + reaction.RegionId);
            if (string.IsNullOrWhiteSpace(reaction.Reaction.Arabic) ||
                string.IsNullOrWhiteSpace(reaction.Reaction.English))
                failures.Add("regional NPC reaction is not bilingual: " + reaction.NpcId);
        }

        foreach (RegionDefinition region in GameCatalog.Regions)
        {
            if (Reactions.Count(item => item.RegionId == region.Id) < 2)
                failures.Add("region has fewer than two reactive settlement NPCs: " + region.Id);
        }

        issues = failures.Distinct(StringComparer.Ordinal).ToArray();
        return issues.Length == 0 && Reactions.Count >= 10;
    }
}
