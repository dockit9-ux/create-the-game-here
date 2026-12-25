using Godot;
using EchoesOfTheRift.Core;

namespace EchoesOfTheRift.World;

public sealed record EnemySpawnSpec(
    string ArchetypeId,
    Vector3 Position,
    Vector3 PatrolOffset,
    float PatrolRadius = 3.5f);

public sealed record NpcSpawnSpec(string NpcId, Vector3 Position);
public sealed record ShopkeeperSpawnSpec(
    string MerchantId,
    string RoleId,
    string NameArabic,
    string NameEnglish,
    Vector3 Position);

/// <summary>
/// Authored progression curve for each biome. Health and damage rise as the
/// player enters later regions; movement rises more gently to preserve readable
/// attacks and fair mobile combat.
/// </summary>
public readonly record struct RegionDifficultyProfile(
    float Health,
    float Damage,
    float Movement);

/// <summary>
/// Authored population plan for all five regions. Each entry maps to the original
/// game catalogue ID; model presence is a hard requirement, not a cosmetic fallback.
/// Positions are Godot world coordinates in the region art's authored footprint.
/// </summary>
public static class RegionPopulationCatalog
{
    private static readonly IReadOnlyDictionary<string, IReadOnlyList<EnemySpawnSpec>> EnemySpawns =
        new Dictionary<string, IReadOnlyList<EnemySpawnSpec>>(StringComparer.Ordinal)
        {
            ["verdant_reach"] =
            [
                new("riftling", new(-10, 5, 4), new(2.5f, 0, 1.5f)),
                new("stalker", new(8, 5, 5), new(-2f, 0, 2.5f)),
                new("ranger", new(-13, 5, 13), new(2f, 0, -2.5f)),
                new("lurker", new(12, 5, 15), new(-2.5f, 0, -2f)),
                new("riftling", new(3, 5, -12), new(3f, 0, 1f)),
                new("stalker", new(-15, 5, -9), new(2f, 0, -2f))
            ],
            ["ember_scar"] =
            [
                new("brute", new(-12, 6, -8), new(2f, 0, 1f)),
                new("riftling", new(10, 6, -9), new(-2f, 0, 1f)),
                new("elite_guard", new(-13, 6, 11), new(2f, 0, 2f)),
                new("rift_hunter", new(13, 6, 12), new(-2f, 0, -2f)),
                new("stalker", new(4, 6, 18), new(3f, 0, 1f)),
                new("brute", new(-4, 6, -19), new(-2f, 0, 1f)),
                new("brute", new(38, 6, 34), new(-2f, 0, -2f), 5.0f),
                new("stalker", new(-40, 6, 34), new(2f, 0, -2f), 5.0f)
            ],
            ["frostveil"] =
            [
                new("skyrake", new(-12, 7, -9), new(3f, 0, 2f)),
                new("wraith", new(12, 7, -10), new(-2f, 0, 2f)),
                new("arcanist", new(-13, 7, 12), new(2f, 0, -2f)),
                new("ranger", new(13, 7, 13), new(-2f, 0, -2f)),
                new("elite_guard", new(0, 7, -19), new(3f, 0, 1f)),
                new("skyrake", new(19, 7, 1), new(0, 0, 3f)),
                new("wraith", new(-39, 7, 36), new(2f, 0, -2f), 5.0f),
                new("arcanist", new(39, 7, -36), new(-2f, 0, 2f), 5.0f)
            ],
            ["drowned_mire"] =
            [
                new("lurker", new(-13, 5, -9), new(2f, 0, 2f)),
                new("arcanist", new(13, 5, -9), new(-2f, 0, 2f)),
                new("stalker", new(-14, 5, 12), new(2f, 0, -2f)),
                new("rift_hunter", new(14, 5, 13), new(-2f, 0, -2f)),
                new("ranger", new(0, 5, 20), new(3f, 0, 1f)),
                new("lurker", new(0, 5, -19), new(-3f, 0, 1f)),
                new("lurker", new(39, 5, -36), new(-2f, 0, 2f), 5.5f),
                new("ranger", new(-40, 5, 36), new(2f, 0, -2f), 5.5f)
            ],
            ["hollow_citadel"] =
            [
                new("elite_guard", new(-13, 6, -12), new(2f, 0, 2f)),
                new("brute", new(13, 6, -12), new(-2f, 0, 2f)),
                new("wraith", new(-14, 6, 13), new(2f, 0, -2f)),
                new("rift_hunter", new(14, 6, 13), new(-2f, 0, -2f)),
                new("arcanist", new(0, 6, -21), new(3f, 0, 1f)),
                new("lurker", new(0, 6, 21), new(-3f, 0, -1f)),
                new("elite_guard", new(39, 6, 36), new(-2f, 0, -2f), 5.0f),
                new("wraith", new(-40, 6, -36), new(2f, 0, 2f), 5.0f)
            ]
        };

    // Several named residents and service NPCs now live inside the additive,
    // Blender-authored walk-in buildings. Their positions use Godot (X, Y-up, Z),
    // matching Blender (X, Z-up, -source-Y). The others remain outside to keep
    // plazas, routes and village life populated.
    private static readonly IReadOnlyDictionary<string, IReadOnlyList<NpcSpawnSpec>> NpcSpawns =
        new Dictionary<string, IReadOnlyList<NpcSpawnSpec>>(StringComparer.Ordinal)
        {
            ["verdant_reach"] =
            [
                new("npc.mira", new(0f, .35f, -3.0f)),
                new("npc.rami", new(-5.6f, .35f, -4.8f)),
                new("npc.sahar", new(-5.6f, .35f, -11.2f)),
                new("npc.nabil", new(5.6f, .35f, -11.2f)),
                new("npc.verdant.alen", new(5.7f, .35f, -8.1f))
            ],
            ["ember_scar"] =
            [
                new("npc.ember.marek", new(38f, 2.2f, -34f)),
                new("npc.ember.baran", new(4.8f, .55f, 4.6f))
            ],
            ["frostveil"] =
            [
                new("npc.frost.eira", new(-39f, 2.2f, -36f)),
                new("npc.frost.helia", new(27.2f, 2.2f, 36f))
            ],
            ["drowned_mire"] =
            [
                new("npc.mire.salim", new(-4.0f, .3f, 3.0f)),
                new("npc.mire.sada", new(4.5f, .3f, 4.5f))
            ],
            ["hollow_citadel"] =
            [
                new("npc.citadel.veyra", new(39f, 2.4f, -36f)),
                new("npc.citadel.orin", new(-40f, 2.2f, 36f))
            ]
        };

    // Regional merchants are staged inside their matching walk-in service
    // buildings; their original rig, shop service and interaction radius remain.
    private static readonly IReadOnlyDictionary<string, IReadOnlyList<ShopkeeperSpawnSpec>> ShopkeeperSpawns =
        new Dictionary<string, IReadOnlyList<ShopkeeperSpawnSpec>>(StringComparer.Ordinal)
        {
            ["verdant_reach"] =
            [
                new("merchant.verdant.lina", "herbalist", "لينا العشّابة", "Lina, Herbalist", new(5.3f, .45f, -4.0f))
            ],
            ["ember_scar"] =
            [
                new("merchant.ember.tarek", "blacksmith", "طارق حدّاد الرماد", "Tarek, Ashfall Blacksmith", new(38f, 2.2f, -34f))
            ],
            ["frostveil"] =
            [
                new("merchant.frost.edda", "trader", "إدّا تاجرة الصقيع", "Edda, Frostholm Trader", new(27.2f, 2.2f, 36f))
            ],
            ["drowned_mire"] =
            [
                new("merchant.mire.nour", "herbalist", "نور عشّابة المستنقع", "Nour, Mire Herbalist", new(1.1f, .45f, -.4f))
            ],
            ["hollow_citadel"] =
            [
                new("merchant.citadel.khal", "blacksmith", "خال حدّاد الحراسة", "Khal, Last Vigil Blacksmith", new(-40f, 2.2f, 36f))
            ]
        };

    public static IReadOnlyList<EnemySpawnSpec> EnemiesFor(string regionId)
    {
        string id = GameCatalog.NormalizeRegionId(regionId);
        return EnemySpawns.GetValueOrDefault(id) ?? Array.Empty<EnemySpawnSpec>();
    }

    public static IReadOnlyList<NpcSpawnSpec> NpcsFor(string regionId)
    {
        string id = GameCatalog.NormalizeRegionId(regionId);
        return NpcSpawns.GetValueOrDefault(id) ?? Array.Empty<NpcSpawnSpec>();
    }

    public static IReadOnlyList<ShopkeeperSpawnSpec> ShopkeepersFor(string regionId)
    {
        string id = GameCatalog.NormalizeRegionId(regionId);
        return ShopkeeperSpawns.GetValueOrDefault(id) ?? Array.Empty<ShopkeeperSpawnSpec>();
    }

    public static IReadOnlyList<string> AllMerchantIds =>
        ShopkeeperSpawns.Values.SelectMany(items => items)
            .Select(item => item.MerchantId).ToArray();

    public static RegionDifficultyProfile DifficultyFor(string regionId)
    {
        string id = GameCatalog.NormalizeRegionId(regionId);
        return id switch
        {
            "verdant_reach" => new(1.00f, 1.00f, 1.00f),
            "ember_scar" => new(1.16f, 1.09f, 1.02f),
            "frostveil" => new(1.32f, 1.18f, 1.04f),
            "drowned_mire" => new(1.48f, 1.27f, 1.06f),
            "hollow_citadel" => new(1.66f, 1.38f, 1.08f),
            _ => new(1.00f, 1.00f, 1.00f)
        };
    }

    public static BossDefinition? BossFor(string regionId)
    {
        string id = GameCatalog.NormalizeRegionId(regionId);
        return GameCatalog.Bosses.FirstOrDefault(boss => boss.RegionId == id);
    }

    public static bool HasCompleteOriginalPopulation(string regionId, out string[] missing)
    {
        string id = GameCatalog.NormalizeRegionId(regionId);
        var absent = new List<string>();

        foreach (EnemySpawnSpec spawn in EnemiesFor(id))
        {
            if (!GameCatalog.Enemies.ContainsKey(spawn.ArchetypeId) ||
                !ActorSceneCatalog.HasEnemy(spawn.ArchetypeId))
                absent.Add("enemy:" + spawn.ArchetypeId);
        }

        foreach (NpcSpawnSpec spawn in NpcsFor(id))
        {
            if (!ActorSceneCatalog.HasNpc(spawn.NpcId))
                absent.Add("npc:" + spawn.NpcId);
        }

        BossDefinition? boss = BossFor(id);
        if (boss is null || !ActorSceneCatalog.HasBoss(boss.Id))
            absent.Add("boss:" + (boss?.Id ?? id));

        foreach (ShopkeeperSpawnSpec shopkeeper in ShopkeepersFor(id))
        {
            if (!ActorSceneCatalog.HasMerchant(shopkeeper.MerchantId))
                absent.Add("merchant:" + shopkeeper.MerchantId);
        }

        missing = absent.Distinct(StringComparer.Ordinal).ToArray();
        return missing.Length == 0;
    }

    public static int TotalEnemySpawns => EnemySpawns.Values.Sum(items => items.Count);
    public static int TotalNpcSpawns => NpcSpawns.Values.Sum(items => items.Count);
    public static int TotalShopkeeperSpawns => ShopkeeperSpawns.Values.Sum(items => items.Count);
}
