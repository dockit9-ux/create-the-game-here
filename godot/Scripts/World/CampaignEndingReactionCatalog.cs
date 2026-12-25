using Godot;
using EchoesOfTheRift.Core;
using EchoesOfTheRift.Systems;

namespace EchoesOfTheRift.World;

/// <summary>
/// Persistent post-campaign reactions from every authored settlement resident across all five regions.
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
    private static readonly IReadOnlyDictionary<string, string> NpcRegions =
        new Dictionary<string, string>(StringComparer.Ordinal)
        {
            ["npc.mira"] = "verdant_reach",
            ["npc.rami"] = "verdant_reach",
            ["npc.sahar"] = "verdant_reach",
            ["npc.nabil"] = "verdant_reach",
            ["npc.verdant.alen"] = "verdant_reach",
            ["npc.ember.marek"] = "ember_scar",
            ["npc.ember.baran"] = "ember_scar",
            ["npc.frost.eira"] = "frostveil",
            ["npc.frost.helia"] = "frostveil",
            ["npc.mire.salim"] = "drowned_mire",
            ["npc.mire.sada"] = "drowned_mire",
            ["npc.citadel.veyra"] = "hollow_citadel",
            ["npc.citadel.orin"] = "hollow_citadel"
        };

    private static readonly IReadOnlyList<string> NpcIds =
        Array.AsReadOnly(NpcRegions.Keys.OrderBy(id => id, StringComparer.Ordinal).ToArray());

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
                "I will guard the survivors and watch the throne. You chose to bear the Rift, and must prove each day that protection will not become control.")),

        // Additional Verdant Reach residents.
        new("npc.rami", "verdant_reach", "ending.seal_restored",
            new("سأعيد رسم مسارات الصيد حول الحراس الجدد. لن يضطر أحد إلى عبور الغابة وحده بعد الآن.",
                "I will redraw the hunting paths around the new wardens. No one should have to cross the forest alone again.")),
        new("npc.sahar", "verdant_reach", "ending.seal_restored",
            new("سأحفظ خرائط الشظايا في الأرشيف، كي لا يضطر باحث آخر إلى تكرار أخطائنا.",
                "I will preserve the shard maps in the archive, so no scholar has to repeat our mistakes.")),
        new("npc.nabil", "verdant_reach", "ending.seal_restored",
            new("سأرسم طريقاً آمناً إلى كل قرية. الحراسة الحقيقية أن يعرف الناس كيف يعودون إلى بيوتهم.",
                "I will map a safe road to every village. True guardianship means people know how to return home.")),
        new("npc.verdant.alen", "verdant_reach", "ending.seal_restored",
            new("ستتعافى الجذور ببطء. سأجمع بذوراً جديدة، وأزرعها بعيداً عن شقوق الختم.",
                "The roots will recover slowly. I will gather new seeds and plant them beyond the seal's fractures.")),
        new("npc.ember.baran", "ember_scar", "ending.seal_restored",
            new("سأصنع أواني تحفظ ماء الينابيع. لا ينبغي أن تعود النار لتسرق من المخيم أبسط حاجاته.",
                "I will make vessels that keep the spring water cool. The fire must never steal the camp's simplest needs again.")),
        new("npc.frost.helia", "frostveil", "ending.seal_restored",
            new("سأنسج رايات للحراس الجدد. لن تكون رايات حرب، بل علامات يعرف بها الضائعون طريق المأوى.",
                "I will weave banners for the new wardens. They will not be war flags, but beacons for anyone lost on the mountain.")),
        new("npc.mire.sada", "drowned_mire", "ending.seal_restored",
            new("سأعلّق فانوساً عند كل ممر آمن. لن يضطر طفل إلى اتباع أضواء الصدع مرة أخرى.",
                "I will hang a lantern at every safe passage. No child should ever have to follow the Rift's lights again.")),
        new("npc.citadel.orin", "hollow_citadel", "ending.seal_restored",
            new("سأختم السجل، لكنني سأترك أسماء الحراس والناجين مفتوحة للناس كي يقرؤوها.",
                "I will seal the archive, but leave the names of wardens and survivors open for everyone to read.")),

        // The Names Set Free — each settlement preserves a different part of the recovered memory.
        new("npc.rami", "verdant_reach", "ending.names_freed",
            new("سمعت صوت أخي بين الأسماء العائدة. سأترك قوس الصيد وأبحث عن كل من لم يعد إلى القرية بعد.",
                "I heard my brother among the returning names. I am laying down my bow to find everyone who has not yet returned to the village.")),
        new("npc.sahar", "verdant_reach", "ending.names_freed",
            new("الصفحات التي ظننتها فارغة كانت تحمل أسماءهم. سأعيد كتابة تاريخ الأطلال من البداية.",
                "The pages I thought were blank carried their names. I will rewrite the history of the ruins from its beginning.")),
        new("npc.nabil", "verdant_reach", "ending.names_freed",
            new("سأضيف أسماء المفقودين إلى خرائطي، وأضع علامة عند كل بيت عاد إليه صوته.",
                "I will add the lost to my maps and mark every home to which a voice has returned.")),
        new("npc.verdant.alen", "verdant_reach", "ending.names_freed",
            new("سأزرع شجرة لكل اسم تحرر. ستصبح الغابة سجلاً حياً لا يستطيع الصدع محوه.",
                "I will plant a tree for every name set free. The forest will become a living record the Rift cannot erase.")),
        new("npc.ember.baran", "ember_scar", "ending.names_freed",
            new("سأنقش أسماء عمال المسبك على جرار الطين. ستبقى قرب النار التي كانوا يحمونها.",
                "I will engrave the forge workers' names on clay jars and set them beside the fire they once protected.")),
        new("npc.frost.helia", "frostveil", "ending.names_freed",
            new("سأنسج أسماء المفقودين داخل وشاح طويل. سيقرأها كل ناجٍ حين يلتف به في البرد.",
                "I will weave the names of the lost into one long shawl. Every survivor will read them when the cold returns.")),
        new("npc.mire.sada", "drowned_mire", "ending.names_freed",
            new("سأكتب أسماء البحّارة على الفوانيس. ستعبر ذكراهم الماء بدلاً من أن تبقى محبوسة تحته.",
                "I will write the sailors' names on the lanterns. Their memory will cross the water instead of remaining trapped beneath it.")),
        new("npc.citadel.orin", "hollow_citadel", "ending.names_freed",
            new("سأفتح السجل المحظور لكل عائلة. لن يملك أحد وحده حق تسمية من فقدناهم.",
                "I will open the forbidden ledger to every family. No single keeper will own the right to name those we lost.")),

        // Sovereign of the Rift — the remaining residents respond with hope, fear and practical resolve.
        new("npc.rami", "verdant_reach", "ending.rift_bound",
            new("سأبقى صياداً، لكنني لن أوجه سهامي إليك ما دامت قوتك تحمي القرى. لا تجعلني أغير رأيي.",
                "I will remain a hunter, but I will not aim at you while your power protects the villages. Do not make me change my mind.")),
        new("npc.sahar", "verdant_reach", "ending.rift_bound",
            new("سأدرس أثر الصدع في سجلاتك. إن أردنا فهم هذه القوة، فعلينا مراقبتها دون أن نعبدها.",
                "I will study the Rift's traces in your records. To understand this power, we must observe it without worshipping it.")),
        new("npc.nabil", "verdant_reach", "ending.rift_bound",
            new("سأرسم طرق إخلاء جديدة حول البوابة. أتمنى ألا نستخدمها، لكن الخرائط يجب أن تقول الحقيقة.",
                "I will map new evacuation routes around the gate. I hope we never use them, but maps must tell the truth.")),
        new("npc.verdant.alen", "verdant_reach", "ending.rift_bound",
            new("بعض الجذور تخاف النبض الذي تحمله. سأراقبها، وأخبرك إن بدأ شيء في الغابة يتغير.",
                "Some roots fear the pulse you carry. I will watch them and tell you if anything in the forest begins to change.")),
        new("npc.ember.baran", "ember_scar", "ending.rift_bound",
            new("لن أصنع تمثالاً لقوتك. سأصنع أدوات إطفاء للقرى، حتى لا يعتمد الناس على رحمتك وحدها.",
                "I will not make a statue of your power. I will make fire tools for the villages, so people do not depend on your mercy alone.")),
        new("npc.frost.helia", "frostveil", "ending.rift_bound",
            new("سأحيك لك قفازات تعزل نبض الصدع. ليس لأنني أثق به، بل لأنني أريد أن تبقى أنت سيده.",
                "I will weave gloves that insulate the Rift's pulse. Not because I trust it, but because I want you to remain its master.")),
        new("npc.mire.sada", "drowned_mire", "ending.rift_bound",
            new("سأغيّر ألوان الفوانيس إذا اقتربت العاصفة منك. ستكون إشارة للناس كي يختاروا طريقهم بأنفسهم.",
                "I will change the lantern colors when a storm gathers around you. It will warn people so they can choose their own way.")),
        new("npc.citadel.orin", "hollow_citadel", "ending.rift_bound",
            new("سأدوّن كل مرة تستخدم فيها القوة لإنقاذ أحد. ستُحاسبك هذه الصفحات كما ستحفظ ما فعلته من خير.",
                "I will record every time you use the power to save someone. These pages will hold you accountable as surely as they preserve your good deeds."))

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
            if (!NpcRegions.TryGetValue(reaction.NpcId, out string? expectedRegion) ||
                !string.Equals(expectedRegion, reaction.RegionId, StringComparison.Ordinal))
                failures.Add("campaign-ending reaction is assigned to the wrong resident region: " + key);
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
