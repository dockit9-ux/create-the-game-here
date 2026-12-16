using Godot;
using EchoesOfTheRift.Actors;
using EchoesOfTheRift.Core;

namespace EchoesOfTheRift.World;

/// <summary>
/// Builds a region's live population from the independently imported Blender
/// actor scenes. It never falls back to capsules or primitive stand-ins.
/// </summary>
public readonly record struct WorldActorComposition(int Npcs, int Enemies, int Bosses);

public static class WorldActorComposer
{
    private sealed record NpcSpawn(string Id, Vector3 Position);
    private sealed record EnemySpawn(string Id, Vector3 Position);

    private static readonly IReadOnlyDictionary<string, NpcSpawn[]> NpcSpawns =
        new Dictionary<string, NpcSpawn[]>(StringComparer.Ordinal)
        {
            ["verdant_reach"] =
            [
                new("npc.mira", new(-3.5f, .8f, -1.4f)),
                new("npc.rami", new(-7.5f, .8f, 2.4f)),
                new("npc.sahar", new(1.2f, .8f, 4.0f)),
                new("npc.nabil", new(4.0f, .8f, -1.3f)),
                new("npc.verdant.alen", new(-1.1f, .8f, -5.0f))
            ],
            ["ember_scar"] =
            [
                new("npc.ember.marek", new(-4.8f, .8f, -1.4f)),
                new("npc.ember.baran", new(-1.0f, .8f, -4.3f))
            ],
            ["frostveil"] =
            [
                new("npc.frost.eira", new(-4.8f, .8f, -1.4f)),
                new("npc.frost.helia", new(-1.0f, .8f, -4.3f))
            ],
            ["drowned_mire"] =
            [
                new("npc.mire.salim", new(-4.8f, .8f, -1.4f)),
                new("npc.mire.sada", new(-1.0f, .8f, -4.3f))
            ],
            ["hollow_citadel"] =
            [
                new("npc.citadel.veyra", new(-4.8f, .8f, -1.4f)),
                new("npc.citadel.orin", new(-1.0f, .8f, -4.3f))
            ]
        };

    private static readonly IReadOnlyDictionary<string, EnemySpawn[]> EnemySpawns =
        new Dictionary<string, EnemySpawn[]>(StringComparer.Ordinal)
        {
            ["verdant_reach"] =
            [
                new("riftling", new(-11, 0, 8)),
                new("stalker", new(9, 0, 14)),
                new("ranger", new(7, 0, 9)),
                new("lurker", new(-14, 0, 16))
            ],
            ["ember_scar"] =
            [
                new("brute", new(12, 0, -7)),
                new("arcanist", new(-11, 0, 8)),
                new("rift_hunter", new(16, 0, 14)),
                new("stalker", new(-16, 0, -7))
            ],
            ["frostveil"] =
            [
                new("wraith", new(12, 0, -9)),
                new("skyrake", new(-11, 0, 10)),
                new("ranger", new(16, 0, 14)),
                new("elite_guard", new(-17, 0, -6))
            ],
            ["drowned_mire"] =
            [
                new("lurker", new(12, 0, -8)),
                new("riftling", new(-11, 0, 9)),
                new("arcanist", new(16, 0, 14)),
                new("rift_hunter", new(-17, 0, -6))
            ],
            ["hollow_citadel"] =
            [
                new("elite_guard", new(12, 0, -8)),
                new("brute", new(-11, 0, 9)),
                new("wraith", new(16, 0, 14)),
                new("rift_hunter", new(-17, 0, -6)),
                new("arcanist", new(4, 0, 19))
            ]
        };

    public static bool TryPopulateRegion(Node3D regionRoot, string regionId,
        out WorldActorComposition composition, out string failure)
    {
        composition = default;
        failure = "";

        if (regionRoot is null || !GodotObject.IsInstanceValid(regionRoot) ||
            !regionRoot.IsInsideTree())
        {
            failure = "World actors can only be composed beneath a live region scene.";
            return false;
        }

        string id = GameCatalog.NormalizeRegionId(regionId);
        if (!NpcSpawns.TryGetValue(id, out NpcSpawn[]? npcSpawns) ||
            !EnemySpawns.TryGetValue(id, out EnemySpawn[]? enemySpawns))
        {
            failure = $"No authored actor placement table exists for region '{id}'.";
            return false;
        }

        if (!ActorSceneCatalog.AllProductionActorsAvailable())
        {
            string[] missing = ActorSceneCatalog.GetMissingProductionActors();
            failure = "Original rigged actor scenes are incomplete: " + string.Join(", ", missing);
            return false;
        }

        int npcs = 0;
        int enemies = 0;
        int bosses = 0;

        foreach (NpcSpawn spawn in npcSpawns)
        {
            if (!TryCreateNpc(regionRoot, spawn))
            {
                failure = $"Could not create original NPC '{spawn.Id}' in '{id}'.";
                Cleanup(regionRoot, id);
                return false;
            }
            npcs++;
        }

        foreach (EnemySpawn spawn in enemySpawns)
        {
            if (!TryCreateEnemy(regionRoot, spawn))
            {
                failure = $"Could not create original enemy '{spawn.Id}' in '{id}'.";
                Cleanup(regionRoot, id);
                return false;
            }
            enemies++;
        }

        BossDefinition? bossDefinition = GameCatalog.Bosses.FirstOrDefault(boss => boss.RegionId == id);
        if (bossDefinition is null ||
            !TryCreateBoss(regionRoot, bossDefinition))
        {
            failure = $"Could not create the original regional boss for '{id}'.";
            Cleanup(regionRoot, id);
            return false;
        }
        bosses++;

        composition = new WorldActorComposition(npcs, enemies, bosses);
        return true;
    }

    private static bool TryCreateNpc(Node3D parent, NpcSpawn spawn)
    {
        if (!ActorSceneCatalog.HasNpc(spawn.Id) ||
            !GameCatalog.NpcById.ContainsKey(spawn.Id))
            return false;

        Node3D? visual = LoadVisual(ActorSceneCatalog.NpcScenePath(spawn.Id));
        if (visual is null)
            return false;

        var npc = new NpcDialogueController
        {
            Name = "NPC_" + spawn.Id.Replace('.', '_'),
            NpcId = spawn.Id,
            Position = ResolveGroundPosition(parent, spawn.Position)
        };
        AttachVisual(npc, visual, scale: .92f);
        npc.AddChild(new CollisionShape3D
        {
            Name = "DialogueInteractionRadius",
            Position = new Vector3(0, 1.0f, 0),
            Shape = new SphereShape3D { Radius = 1.55f }
        });
        parent.AddChild(npc);
        return true;
    }

    private static bool TryCreateEnemy(Node3D parent, EnemySpawn spawn)
    {
        if (!ActorSceneCatalog.HasEnemy(spawn.Id))
            return false;

        Node3D? visual = LoadVisual(ActorSceneCatalog.EnemyScenePath(spawn.Id));
        if (visual is null)
            return false;

        var enemy = new EnemyCharacter
        {
            Name = "Enemy_" + spawn.Id,
            ArchetypeId = spawn.Id,
            Position = ResolveGroundPosition(parent, spawn.Position),
            CollisionLayer = 2,
            CollisionMask = 1
        };
        AttachVisual(enemy, visual);
        enemy.AddChild(new CollisionShape3D
        {
            Name = "OriginalActorBody",
            Position = new Vector3(0, 1.02f, 0),
            Shape = new CapsuleShape3D { Radius = .46f, Height = 2.05f }
        });
        parent.AddChild(enemy);
        return true;
    }

    private static bool TryCreateBoss(Node3D parent, BossDefinition definition)
    {
        if (!ActorSceneCatalog.HasBoss(definition.Id))
            return false;

        Node3D? visual = LoadVisual(ActorSceneCatalog.BossScenePath(definition.Id));
        if (visual is null)
            return false;

        MapLocationDefinition? bossSite = GameCatalog.MapLocations.FirstOrDefault(location =>
            location.RegionId == definition.RegionId && location.Kind == MapLocationKind.Boss);
        Vector3 requestedPosition = bossSite?.MarkerPosition ?? new Vector3(7, .8f, 7);

        var boss = new BossCharacter
        {
            Name = "Boss_" + definition.Id.Replace('.', '_'),
            BossId = definition.Id,
            Position = ResolveGroundPosition(parent, requestedPosition),
            CollisionLayer = 2,
            CollisionMask = 1
        };
        boss.Configure(definition);
        AttachVisual(boss, visual, scale: 1.28f);
        boss.AddChild(new CollisionShape3D
        {
            Name = "OriginalBossBody",
            Position = new Vector3(0, 1.35f, 0),
            Shape = new CapsuleShape3D { Radius = .68f, Height = 2.7f }
        });
        parent.AddChild(boss);
        return true;
    }

    private static Node3D? LoadVisual(string path)
    {
        PackedScene? packed = GD.Load<PackedScene>(path);
        if (packed is null || !packed.CanInstantiate())
        {
            GD.PushError("Original rigged actor scene is not loadable: " + path);
            return null;
        }

        Node? instance = packed.Instantiate();
        if (instance is not Node3D visual)
        {
            instance?.Free();
            GD.PushError("Original rigged actor root must inherit Node3D: " + path);
            return null;
        }

        return visual;
    }

    private static void AttachVisual(Node3D actor, Node3D visual, float scale = 1f)
    {
        var visualRoot = new Node3D
        {
            Name = "Visual",
            Scale = Vector3.One * scale
        };
        actor.AddChild(visualRoot);
        visualRoot.AddChild(visual);
    }

    private static Vector3 ResolveGroundPosition(Node3D parent, Vector3 requested)
    {
        if (parent.GetWorld3D() is null)
            return requested;

        try
        {
            PhysicsRayQueryParameters3D query = PhysicsRayQueryParameters3D.Create(
                requested + Vector3.Up * 28f,
                requested - Vector3.Up * 28f,
                collisionMask: 1);
            query.CollideWithAreas = false;
            query.CollideWithBodies = true;

            Godot.Collections.Dictionary hit = parent.GetWorld3D()
                .DirectSpaceState.IntersectRay(query);
            if (hit.TryGetValue("position", out Variant value))
            {
                Vector3 ground = value.AsVector3();
                requested.Y = ground.Y + .04f;
            }
        }
        catch (Exception exception)
        {
            GD.PushWarning("Actor ground probe used its authored fallback: " + exception.Message);
        }

        return requested;
    }

    private static void Cleanup(Node3D parent, string regionId)
    {
        foreach (Node child in parent.GetChildren().ToArray())
        {
            if (child.Name.ToString().StartsWith("NPC_", StringComparison.Ordinal) ||
                child.Name.ToString().StartsWith("Enemy_", StringComparison.Ordinal) ||
                child.Name.ToString().StartsWith("Boss_" + regionId, StringComparison.Ordinal))
                child.QueueFree();
        }
    }
}
