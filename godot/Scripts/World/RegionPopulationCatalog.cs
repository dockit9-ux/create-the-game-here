using Godot;
using EchoesOfTheRift.Core;

namespace EchoesOfTheRift.World;

public sealed record EnemySpawnSpec(
    string ArchetypeId,
    Vector3 Position,
    Vector3 PatrolOffset,
    float PatrolRadius = 3.5f);

public sealed record NpcSpawnSpec(string NpcId, Vector3 Position);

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
                new("brute", new(-4, 6, -19), new(-2f, 0, 1f))
            ],
            ["frostveil"] =
            [
                new("skyrake", new(-12, 7, -9), new(3f, 0, 2f)),
                new("wraith", new(12, 7, -10), new(-2f, 0, 2f)),
                new("arcanist", new(-13, 7, 12), new(2f, 0, -2f)),
                new("ranger", new(13, 7, 13), new(-2f, 0, -2f)),
                new("elite_guard", new(0, 7, -19), new(3f, 0, 1f)),
                new("skyrake", new(19, 7, 1), new(0, 0, 3f))
            ],
            ["drowned_mire"] =
            [
                new("lurker", new(-13, 5, -9), new(2f, 0, 2f)),
                new("arcanist", new(13, 5, -9), new(-2f, 0, 2f)),
                new("stalker", new(-14, 5, 12), new(2f, 0, -2f)),
                new("rift_hunter", new(14, 5, 13), new(-2f, 0, -2f)),
                new("ranger", new(0, 5, 20), new(3f, 0, 1f)),
                new("lurker", new(0, 5, -19), new(-3f, 0, 1f))
            ],
            ["hollow_citadel"] =
            [
                new("elite_guard", new(-13, 6, -12), new(2f, 0, 2f)),
                new("brute", new(13, 6, -12), new(-2f, 0, 2f)),
                new("wraith", new(-14, 6, 13), new(2f, 0, -2f)),
                new("rift_hunter", new(14, 6, 13), new(-2f, 0, -2f)),
                new("arcanist", new(0, 6, -21), new(3f, 0, 1f)),
                new("lurker", new(0, 6, 21), new(-3f, 0, -1f))
            ]
        };

    private static readonly IReadOnlyDictionary<string, IReadOnlyList<NpcSpawnSpec>> NpcSpawns =
        new Dictionary<string, IReadOnlyList<NpcSpawnSpec>>(StringComparer.Ordinal)
        {
            ["verdant_reach"] =
            [
                new("npc.mira", new(-2.5f, .35f, 1.2f)),
                new("npc.rami", new(-5.2f, .35f, 2.4f)),
                new("npc.sahar", new(-1.4f, .35f, 4.0f)),
                new("npc.nabil", new(2.5f, .35f, 2.3f)),
                new("npc.verdant.alen", new(6.5f, .35f, -3.5f))
            ],
            ["ember_scar"] =
            [
                new("npc.ember.marek", new(-3.5f, .55f, 2.8f)),
                new("npc.ember.baran", new(4.8f, .55f, 4.6f))
            ],
            ["frostveil"] =
            [
                new("npc.frost.eira", new(-3.5f, .45f, 3.0f)),
                new("npc.frost.helia", new(4.5f, .45f, 4.6f))
            ],
            ["drowned_mire"] =
            [
                new("npc.mire.salim", new(-4.0f, .3f, 3.0f)),
                new("npc.mire.sada", new(4.5f, .3f, 4.5f))
            ],
            ["hollow_citadel"] =
            [
                new("npc.citadel.veyra", new(-3.5f, .6f, 4.0f)),
                new("npc.citadel.orin", new(4.5f, .6f, 5.0f))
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

        missing = absent.Distinct(StringComparer.Ordinal).ToArray();
        return missing.Length == 0;
    }

    public static int TotalEnemySpawns => EnemySpawns.Values.Sum(items => items.Count);
    public static int TotalNpcSpawns => NpcSpawns.Values.Sum(items => items.Count);
}
