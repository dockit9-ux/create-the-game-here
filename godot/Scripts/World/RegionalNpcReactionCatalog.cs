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
    DialogueLine Reaction,
    string UnlockBossId = "");

public static class RegionalNpcReactionCatalog
{
    private static readonly IReadOnlyList<RegionalNpcReaction> Reactions =
    [
        new("npc.mira", "verdant_reach",
            new("انطفأ حارس الجذور أخيراً. لم يعد الصدع يسرق ذكريات الغابة، لكن الطريق إلى الختم التالي بدأ يظهر الآن.",
                "The Roots Guardian is finally silent. The Rift can no longer steal the forest's memories, but the road to the next seal is beginning to appear."),
            "boss.verdant_guardian"),
        new("npc.verdant.alen", "verdant_reach",
            new("لقد نجت الينابيع والجذور. سأضيف ما حدث إلى سجل الغابة؛ هذه المرة سيبقى الأمل أطول من الخوف.",
                "The springs and roots survived. I will add this to the forest record; this time hope will outlast the fear.")),

        new("npc.ember.marek", "ember_scar",
            new("سقط طاغية الجمر، وعاد قلب المسبك إلى نبضه الطبيعي. الشظية التي تركها تشير إلى العاصفة التي تنتظر خلف الجليد.",
                "The Ember Tyrant has fallen, and the forge heart beats normally again. The shard it left behind points toward the storm beyond the ice."),
            "boss.ember_tyrant"),
        new("npc.ember.baran", "ember_scar",
            new("حافظت على أفران المخيم من السقوط. سأصنع لك شيئاً يليق بمن وقف أمام الجمر ولم يتراجع.",
                "You kept the camp's kilns from falling. I will make something worthy of the one who stood before the embers and did not retreat.")),

        new("npc.frost.eira", "frostveil",
            new("انكسر حارس الصقيع، وانكشف السجل الذي أخفى أسماء الدورية. آخر صفحة تحمل رسماً لمعبد غارق تحت المستنقع.",
                "The Frost Warden is broken, and the record hiding the patrol's names is open. Its final page depicts a drowned chapel beneath the Mire."),
            "boss.frost_warden"),
        new("npc.frost.helia", "frostveil",
            new("لم تعد آثار الدورية تضيع تحت الثلج. لقد منحتنا وقتاً لنفهم ما يحدث في الجبال قبل العاصفة القادمة.",
                "The patrol's tracks no longer vanish beneath the snow. You gave us time to understand the mountains before the next storm.")),

        new("npc.mire.salim", "drowned_mire",
            new("سكت عرّاف المستنقع، وانحسرت المياه عن الممر المؤدي إلى القلعة. ما وجدته في المعبد هو مفتاح الختم الأخير.",
                "The Mire Oracle is silent, and the water has withdrawn from the path to the Citadel. What you found in the chapel is the key to the final seal."),
            "boss.mire_oracle"),
        new("npc.mire.sada", "drowned_mire",
            new("سمعت الفوانيس تغني من جديد فوق الماء. لم تنقذ المرسى وحده، بل أعدت للناس سبباً كي ينتظروا الغد.",
                "I heard the lanterns singing over the water again. You saved more than the landing; you gave people a reason to wait for tomorrow.")),

        new("npc.citadel.veyra", "hollow_citadel",
            new("انكسر سيّد الصدع، واستعاد الختم صوته. لم يعد هذا السجل مجرد ذكرى؛ لقد أنقذت ما تبقى من العالم.",
                "The Rift Sovereign has fallen, and the seal has found its voice again. This archive is no longer only a memory; you saved what remains of the world."),
            "boss.rift_sovereign"),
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
            WorldService.Instance.HasPersistentFlag(SeenReactionFlag(npcId)))
        {
            reaction = null!;
            return false;
        }

        // Main quest-givers react to the saved boss milestone. Other residents
        // continue to react to the saved village-protection consequence.
        bool outcomeComplete = string.IsNullOrWhiteSpace(entry.UnlockBossId)
            ? WorldService.Instance.HasPersistentFlag(
                RegionalActivityCatalog.VillageProtectedFlag(entry.RegionId))
            : WorldService.Instance.CompletedBosses.Contains(entry.UnlockBossId);
        if (!outcomeComplete)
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

            if (!string.IsNullOrWhiteSpace(reaction.UnlockBossId))
            {
                BossDefinition? boss = GameCatalog.Bosses.FirstOrDefault(item =>
                    string.Equals(item.Id, reaction.UnlockBossId, StringComparison.Ordinal));
                if (boss is null || boss.RegionId != reaction.RegionId)
                    failures.Add("boss epilogue references a missing or cross-region boss: " +
                        reaction.NpcId + " -> " + reaction.UnlockBossId);
            }
        }

        foreach (RegionDefinition region in GameCatalog.Regions)
        {
            IReadOnlyList<RegionalNpcReaction> regional = Reactions
                .Where(item => item.RegionId == region.Id).ToArray();
            if (regional.Count < 2)
                failures.Add("region has fewer than two reactive settlement NPCs: " + region.Id);
            if (!regional.Any(item => !string.IsNullOrWhiteSpace(item.UnlockBossId)))
                failures.Add("region has no boss-victory epilogue: " + region.Id);
            if (!regional.Any(item => string.IsNullOrWhiteSpace(item.UnlockBossId)))
                failures.Add("region has no village-protection epilogue: " + region.Id);
        }

        issues = failures.Distinct(StringComparer.Ordinal).ToArray();
        return issues.Length == 0 && Reactions.Count >= 10;
    }
}
