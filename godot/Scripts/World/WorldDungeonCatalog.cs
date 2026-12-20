using Godot;
using EchoesOfTheRift.Core;
using EchoesOfTheRift.Systems;

namespace EchoesOfTheRift.World;

public sealed record WorldDungeonFloorDefinition(
    int Index,
    string NameArabic,
    string NameEnglish,
    Vector3 SpawnPosition,
    Vector3 EncounterAnchor,
    Vector3[] SealPositions,
    Vector3? StairPosition,
    Vector3 TreasurePosition,
    string[] EnemyArchetypes,
    string RewardItemId,
    int RewardQuantity,
    int CurrencyReward,
    string BossId = "")
{
    public string EncounterId(string dungeonId) => $"{dungeonId}.floor.{Index}.encounter";
    public string SealId(string dungeonId, int sealIndex) =>
        $"{dungeonId}.floor.{Index}.seal.{sealIndex + 1}";
    public string CacheId(string dungeonId) => $"{dungeonId}.floor.{Index}.treasure";
}

public sealed record WorldDungeonDefinition(
    string Id,
    string RegionId,
    string InteriorId,
    string NameArabic,
    string NameEnglish,
    IReadOnlyList<WorldDungeonFloorDefinition> Floors);

/// <summary>
/// Three authored, three-floor dungeons. Every floor has its own combat encounter,
/// two seal objectives, a one-time treasure cache and a persistent stair transition.
/// </summary>
public static class WorldDungeonCatalog
{
    private static WorldDungeonDefinition Create(
        string id, string regionId, string interiorId,
        string nameArabic, string nameEnglish, Vector3 center,
        string[][] enemyFloors, string[][] rewards, string finalBossId)
    {
        Vector3 floorOneSpawn = center + new Vector3(0, 1.1f, 1.6f);
        Vector3 floorTwoSpawn = center + new Vector3(-5.7f, 4.65f, 5.6f);
        Vector3 floorThreeSpawn = center + new Vector3(5.7f, 9.05f, 5.6f);

        return new WorldDungeonDefinition(id, regionId, interiorId, nameArabic, nameEnglish,
        [
            new(1, "الطابق السفلي", "Lower Hall",
                floorOneSpawn,
                center + new Vector3(0, .28f, -1.0f),
                [center + new Vector3(-6.0f, .49f, -2.7f), center + new Vector3(6.0f, .49f, 2.7f)],
                center + new Vector3(-1.35f, .60f, 5.85f),
                center + new Vector3(6.0f, .79f, -4.8f),
                enemyFloors[0], rewards[0][0], int.Parse(rewards[0][1]), int.Parse(rewards[0][2])),
            new(2, "الطابق الأوسط", "Middle Gallery",
                floorTwoSpawn,
                center + new Vector3(-5.7f, 4.65f, 0),
                [center + new Vector3(-6.0f, 4.85f, 2.7f), center + new Vector3(6.0f, 4.85f, -2.7f)],
                center + new Vector3(1.35f, 5.05f, -5.85f),
                center + new Vector3(-6.0f, 5.15f, 4.8f),
                enemyFloors[1], rewards[1][0], int.Parse(rewards[1][1]), int.Parse(rewards[1][2])),
            new(3, "الطابق العلوي", "Upper Sanctum",
                floorThreeSpawn,
                center + new Vector3(5.7f, 9.05f, 0),
                [center + new Vector3(-6.0f, 9.25f, -2.7f), center + new Vector3(6.0f, 9.25f, 2.7f)],
                null,
                center + new Vector3(6.0f, 9.55f, -4.8f),
                enemyFloors[2], rewards[2][0], int.Parse(rewards[2][1]), int.Parse(rewards[2][2]), finalBossId)
        ]);
    }

    private static readonly WorldDungeonDefinition[] Definitions =
    [
        Create("dungeon.ember.ashen_forge", "ember_scar", "loc.ember.ashen_forge",
            "سراديب المسبك", "Ashen Forge Depths", new(420, 0, 220),
            [
                ["brute", "riftling", "elite_guard"],
                ["arcanist", "rift_hunter", "brute"],
                ["elite_guard", "brute"]
            ],
            [
                ["item.ember_core", "1", "55"],
                ["item.rift_shard", "2", "90"],
                ["item.riftsteel_ingot", "1", "180"]
            ], "boss.ember_tyrant"),
        Create("dungeon.mire.drowned_chapel", "drowned_mire", "loc.mire.drowned_chapel",
            "أقبية الكنيسة الغارقة", "Drowned Chapel Catacombs", new(700, 0, 220),
            [
                ["lurker", "wraith", "stalker"],
                ["arcanist", "wraith", "rift_hunter"],
                ["wraith", "lurker"]
            ],
            [
                ["item.healing_herb", "2", "65"],
                ["item.ancient_key", "1", "100"],
                ["item.rift_elixir", "1", "190"]
            ], "boss.mire_oracle"),
        Create("dungeon.citadel.ashen_archive", "hollow_citadel", "loc.citadel.ashen_archive",
            "دهاليز أرشيف الرماد", "Ashen Archive Descent", new(780, 0, 220),
            [
                ["elite_guard", "arcanist", "wraith"],
                ["rift_hunter", "arcanist", "wraith"],
                ["brute", "elite_guard"]
            ],
            [
                ["item.rift_shard", "2", "80"],
                ["item.ancient_key", "1", "135"],
                ["item.riftsteel_ingot", "2", "260"]
            ], "boss.rift_sovereign")
    ];

    public static IReadOnlyList<WorldDungeonDefinition> All => Definitions;

    public static IReadOnlyList<WorldDungeonDefinition> ForRegion(string regionId)
    {
        string normalized = GameCatalog.NormalizeRegionId(regionId);
        return Definitions.Where(item => item.RegionId == normalized).ToArray();
    }

    public static bool TryGet(string dungeonId, out WorldDungeonDefinition dungeon)
    {
        dungeon = Definitions.FirstOrDefault(item => item.Id == dungeonId)!;
        return dungeon is not null;
    }

    public static bool TryGetByInterior(string interiorId, out WorldDungeonDefinition dungeon)
    {
        dungeon = Definitions.FirstOrDefault(item => item.InteriorId == interiorId)!;
        return dungeon is not null;
    }

    public static bool TryGetByEncounter(
        string encounterId, out WorldDungeonDefinition dungeon,
        out WorldDungeonFloorDefinition floor)
    {
        foreach (WorldDungeonDefinition candidate in Definitions)
        {
            WorldDungeonFloorDefinition? match = candidate.Floors
                .FirstOrDefault(item => item.EncounterId(candidate.Id) == encounterId);
            if (match is null)
                continue;
            dungeon = candidate;
            floor = match;
            return true;
        }

        dungeon = null!;
        floor = null!;
        return false;
    }

    public static bool TryGetFloor(
        string dungeonId, int floorIndex, out WorldDungeonFloorDefinition floor)
    {
        if (TryGet(dungeonId, out WorldDungeonDefinition dungeon))
        {
            floor = dungeon.Floors.FirstOrDefault(item => item.Index == floorIndex)!;
            return floor is not null;
        }

        floor = null!;
        return false;
    }

    public static bool IsCurrentFloor(string dungeonId, int floorIndex)
    {
        WorldPersistentState state = WorldPersistentState.Instance;
        return state.ActiveDungeonId == dungeonId && state.ActiveDungeonFloor == floorIndex;
    }

    public static bool AreFloorSealsActivated(string dungeonId, int floorIndex)
    {
        if (!TryGetFloor(dungeonId, floorIndex, out WorldDungeonFloorDefinition floor))
            return false;

        return Enumerable.Range(0, floor.SealPositions.Length)
            .All(index => WorldPersistentState.Instance.IsMechanismActivated(
                floor.SealId(dungeonId, index)));
    }

    public static bool IsFloorComplete(string dungeonId, int floorIndex)
    {
        if (!TryGet(dungeonId, out _) ||
            !TryGetFloor(dungeonId, floorIndex, out WorldDungeonFloorDefinition floor))
            return false;

        return WorldPersistentState.Instance.IsEncounterCleared(floor.EncounterId(dungeonId)) &&
            AreFloorSealsActivated(dungeonId, floorIndex);
    }

    public static bool CanAdvance(string dungeonId, int targetFloor)
    {
        if (!TryGet(dungeonId, out WorldDungeonDefinition dungeon) ||
            targetFloor < 2 || targetFloor > dungeon.Floors.Count ||
            !IsCurrentFloor(dungeonId, targetFloor - 1))
            return false;

        return IsFloorComplete(dungeonId, targetFloor - 1);
    }

    public static bool TryCompleteDungeon(string dungeonId)
    {
        if (!TryGet(dungeonId, out WorldDungeonDefinition dungeon) ||
            dungeon.Floors.Any(floor => !IsFloorComplete(dungeonId, floor.Index)))
            return false;

        if (!WorldPersistentState.Instance.MarkDungeonCompleted(dungeonId))
            return false;

        QuestService.Instance.AddProgressBySignal("world.dungeon.completed." + dungeonId);
        GD.Print($"[EOTR][DUNGEON] Completed '{dungeonId}' across all {dungeon.Floors.Count} floors.");
        return true;
    }

    public static bool Validate(out string failure)
    {
        failure = "";
        if (Definitions.Length != 3 ||
            Definitions.Select(item => item.Id).Distinct(StringComparer.Ordinal).Count() != Definitions.Length)
        {
            failure = "The three regional dungeons must have unique IDs.";
            return false;
        }

        foreach (WorldDungeonDefinition dungeon in Definitions)
        {
            if (!WorldInteriorCatalog.TryGetByLocation(dungeon.InteriorId, out WorldInteriorDefinition room) ||
                room.RegionId != dungeon.RegionId ||
                dungeon.Floors.Count != 3 ||
                dungeon.Floors.Select(item => item.Index).Distinct().Count() != 3)
            {
                failure = $"Dungeon '{dungeon.Id}' must map to one original three-floor interior.";
                return false;
            }

            foreach (WorldDungeonFloorDefinition floor in dungeon.Floors)
            {
                int expectedAdds = string.IsNullOrWhiteSpace(floor.BossId) ? 3 : 2;
                bool invalidBossAssignment =
                    (floor.Index == 3 && string.IsNullOrWhiteSpace(floor.BossId)) ||
                    (floor.Index < 3 && !string.IsNullOrWhiteSpace(floor.BossId)) ||
                    (!string.IsNullOrWhiteSpace(floor.BossId) &&
                     !GameCatalog.Bosses.Any(boss => boss.Id == floor.BossId) ||
                     !ActorSceneCatalog.HasBoss(floor.BossId));

                if (floor.EnemyArchetypes.Length != expectedAdds ||
                    floor.SealPositions.Length != 2 ||
                    floor.RewardQuantity <= 0 ||
                    invalidBossAssignment ||
                    !GameCatalog.Items.ContainsKey(GameCatalog.NormalizeItemId(floor.RewardItemId)) ||
                    floor.EnemyArchetypes.Any(item => !GameCatalog.Enemies.ContainsKey(item)) ||
                    string.IsNullOrWhiteSpace(floor.EncounterId(dungeon.Id)))
                {
                    failure = $"Dungeon '{dungeon.Id}' floor {floor.Index} has incomplete gameplay content.";
                    return false;
                }
            }
        }

        return true;
    }
}

public static class WorldDungeonComposer
{
    public static int Compose(Node3D regionRoot, string regionId)
    {
        if (!WorldDungeonCatalog.Validate(out string failure))
        {
            GD.PushError("[EOTR][DUNGEON] Dungeon content rejected: " + failure);
            return -1;
        }

        int created = 0;
        foreach (WorldDungeonDefinition dungeon in WorldDungeonCatalog.ForRegion(regionId))
        foreach (WorldDungeonFloorDefinition floor in dungeon.Floors)
        {
            for (int sealIndex = 0; sealIndex < floor.SealPositions.Length; sealIndex++)
            {
                var seal = new WorldInteractable
                {
                    Name = $"DungeonSeal_{dungeon.Id.Replace('.', '_')}_{floor.Index}_{sealIndex + 1}",
                    Kind = WorldInteractable.InteractableKind.DungeonSigil,
                    Identifier = floor.SealId(dungeon.Id, sealIndex),
                    DungeonId = dungeon.Id,
                    DungeonFloor = floor.Index,
                    Position = floor.SealPositions[sealIndex],
                    CollisionLayer = 1,
                    CollisionMask = 1
                };
                AddSigilVisual(seal);
                seal.AddChild(new CollisionShape3D
                {
                    Name = "DungeonSigilInteractionShape",
                    Shape = new SphereShape3D { Radius = 1.05f }
                });
                regionRoot.AddChild(seal);
                created++;
            }

            var treasure = new WorldInteractable
            {
                Name = $"DungeonTreasure_{dungeon.Id.Replace('.', '_')}_{floor.Index}",
                Kind = WorldInteractable.InteractableKind.Chest,
                Identifier = floor.CacheId(dungeon.Id),
                ItemId = floor.RewardItemId,
                ItemQuantity = floor.RewardQuantity,
                CurrencyReward = floor.CurrencyReward,
                DungeonId = dungeon.Id,
                DungeonFloor = floor.Index,
                Position = floor.TreasurePosition,
                CollisionLayer = 1,
                CollisionMask = 1
            };
            WorldInteriorActivityComposer.AddTreasureChestVisual(treasure);
            treasure.AddChild(new CollisionShape3D
            {
                Name = "DungeonTreasureInteractionShape",
                Shape = new SphereShape3D { Radius = .95f }
            });
            regionRoot.AddChild(treasure);
            created++;

            if (floor.StairPosition is Vector3 stairPosition && floor.Index < dungeon.Floors.Count)
            {
                var stairs = new WorldInteractable
                {
                    Name = $"DungeonStairs_{dungeon.Id.Replace('.', '_')}_{floor.Index}",
                    Kind = WorldInteractable.InteractableKind.DungeonStair,
                    Identifier = dungeon.Id + ".stairs." + floor.Index,
                    DungeonId = dungeon.Id,
                    DungeonFloor = floor.Index,
                    DungeonTargetFloor = floor.Index + 1,
                    Position = stairPosition,
                    CollisionLayer = 1,
                    CollisionMask = 1
                };
                AddStairVisual(stairs);
                stairs.AddChild(new CollisionShape3D
                {
                    Name = "DungeonStairInteractionShape",
                    Shape = new BoxShape3D { Size = new Vector3(2.0f, 2.2f, 1.8f) }
                });
                regionRoot.AddChild(stairs);
                created++;
            }
        }

        GD.Print($"[EOTR][DUNGEON] Region '{regionId}' composed {created} dungeon objectives and transitions.");
        return created;
    }

    private static void AddSigilVisual(WorldInteractable parent)
    {
        StandardMaterial3D material = new()
        {
            AlbedoColor = new Color(.48f, .24f, .96f),
            Metallic = .46f,
            Roughness = .24f,
            EmissionEnabled = true,
            Emission = new Color(.19f, .06f, .52f),
            EmissionEnergyMultiplier = .85f
        };
        parent.AddChild(new MeshInstance3D
        {
            Name = "DungeonSealObelisk",
            Mesh = new CylinderMesh
            {
                TopRadius = .035f,
                BottomRadius = .23f,
                Height = 1.05f,
                RadialSegments = 6,
                Rings = 1
            },
            Position = new Vector3(0, .30f, 0),
            MaterialOverride = material,
            CastShadow = GeometryInstance3D.ShadowCastingSetting.On
        });
        parent.AddChild(new MeshInstance3D
        {
            Name = "DungeonSealCore",
            Mesh = new SphereMesh { Radius = .17f, Height = .34f, RadialSegments = 12, Rings = 6 },
            Position = new Vector3(0, .92f, 0),
            MaterialOverride = material
        });
    }

    private static void AddStairVisual(WorldInteractable parent)
    {
        StandardMaterial3D material = new()
        {
            AlbedoColor = new Color(.30f, .58f, .88f),
            Metallic = .55f,
            Roughness = .27f,
            EmissionEnabled = true,
            Emission = new Color(.08f, .24f, .48f),
            EmissionEnergyMultiplier = .7f
        };
        parent.AddChild(new MeshInstance3D
        {
            Name = "DungeonStairMarker",
            Mesh = new CylinderMesh { TopRadius = .52f, BottomRadius = .76f, Height = .18f, RadialSegments = 8 },
            Position = new Vector3(0, -.35f, 0),
            MaterialOverride = material
        });
        parent.AddChild(new MeshInstance3D
        {
            Name = "DungeonStairBeacon",
            Mesh = new SphereMesh { Radius = .20f, Height = .40f, RadialSegments = 12, Rings = 6 },
            Position = new Vector3(0, .42f, 0),
            MaterialOverride = material
        });
    }
}
