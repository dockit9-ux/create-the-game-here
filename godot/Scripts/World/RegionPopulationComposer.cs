using Godot;
using EchoesOfTheRift.Actors;
using EchoesOfTheRift.Core;
using EchoesOfTheRift.Systems;

namespace EchoesOfTheRift.World;

/// <summary>
/// The single source of truth for instantiating a region's actual gameplay
/// population. Both WorldBuilder and the headless acceptance suite use this
/// exact composer; missing original rigs fail the whole candidate region.
/// </summary>
public readonly record struct RegionPopulationSummary(int Enemies, int Bosses, int Npcs, int Shopkeepers);

public static class RegionPopulationComposer
{
    public static bool TryCompose(Node3D regionRoot, RegionDefinition region,
        out RegionPopulationSummary summary, out string failure)
    {
        summary = default;
        failure = "";

        if (regionRoot is null || !GodotObject.IsInstanceValid(regionRoot) ||
            !regionRoot.IsInsideTree())
        {
            failure = "Region population requires a live Node3D parent.";
            return false;
        }

        if (!RegionPopulationCatalog.HasCompleteOriginalPopulation(region.Id, out string[] missing))
        {
            failure = $"Original population assets are incomplete for '{region.Id}': {string.Join(", ", missing)}.";
            return false;
        }

        PackedScene? enemyTemplate = ResourceLoader.Load<PackedScene>("res://scenes/actors/enemy.tscn");
        PackedScene? bossTemplate = ResourceLoader.Load<PackedScene>("res://scenes/actors/boss.tscn");
        if (enemyTemplate is null || bossTemplate is null)
        {
            failure = "Enemy or boss controller scene is missing.";
            return false;
        }

        var created = new List<Node>();
        int enemyCount = 0;
        int bossCount = 0;
        int npcCount = 0;
        int shopkeeperCount = 0;

        foreach (EnemySpawnSpec spec in RegionPopulationCatalog.EnemiesFor(region.Id))
        {
            if (!ActorSceneCatalog.HasEnemy(spec.ArchetypeId))
                return Fail($"Missing original enemy scene '{spec.ArchetypeId}'.", created, out summary, out failure);

            EnemyCharacter? enemy = enemyTemplate.Instantiate<EnemyCharacter>();
            if (enemy is null)
                return Fail($"Could not instantiate enemy controller '{spec.ArchetypeId}'.", created, out summary, out failure);

            enemy.ArchetypeId = spec.ArchetypeId;
            enemy.Name = $"Enemy_{spec.ArchetypeId}_{enemyCount}";
            enemy.Position = spec.Position;
            Vector3 offset = spec.PatrolOffset;
            enemy.ConfigurePatrol(
            [
                spec.Position + offset,
                spec.Position - offset
            ]);

            regionRoot.AddChild(enemy);
            created.Add(enemy);
            if (!enemy.HasOriginalActorVisual)
                return Fail($"Enemy '{spec.ArchetypeId}' did not load its original skinned visual.", created, out summary, out failure);

            RegionDifficultyProfile difficulty = RegionPopulationCatalog.DifficultyFor(region.Id);
            enemy.ApplyEncounterScaling(
                difficulty.Health, difficulty.Damage, difficulty.Movement);
            enemyCount++;
        }

        BossDefinition? bossDefinition = RegionPopulationCatalog.BossFor(region.Id);
        if (bossDefinition is null || !ActorSceneCatalog.HasBoss(bossDefinition.Id))
            return Fail($"Missing original boss definition or rig for region '{region.Id}'.", created, out summary, out failure);

        if (!WorldService.Instance.CompletedBosses.Contains(bossDefinition.Id))
        {
            BossCharacter? boss = bossTemplate.Instantiate<BossCharacter>();
            if (boss is null)
                return Fail($"Could not instantiate boss controller '{bossDefinition.Id}'.", created, out summary, out failure);

            boss.BossId = bossDefinition.Id;
            boss.Name = "Boss_" + bossDefinition.Id.Replace('.', '_');
            MapLocationDefinition? bossLocation = GameCatalog.MapLocations.FirstOrDefault(location =>
                location.RegionId == region.Id && location.Kind == MapLocationKind.Boss);
            boss.Position = bossLocation?.TravelPosition ?? new Vector3(0, .8f, 0);

            regionRoot.AddChild(boss);
            created.Add(boss);
            if (!boss.HasOriginalActorVisual)
                return Fail($"Boss '{bossDefinition.Id}' did not load its original skinned visual.", created, out summary, out failure);
            bossCount++;
        }

        foreach (NpcSpawnSpec spec in RegionPopulationCatalog.NpcsFor(region.Id))
        {
            string scenePath = ActorSceneCatalog.NpcScenePath(spec.NpcId);
            if (!ActorSceneCatalog.HasNpc(spec.NpcId))
                return Fail($"Missing original NPC scene '{spec.NpcId}'.", created, out summary, out failure);

            var npc = new NpcDialogueController
            {
                Name = "NPC_" + spec.NpcId.Replace('.', '_'),
                NpcId = spec.NpcId,
                Position = ResolveNpcGroundPosition(regionRoot, region.Id, spec.Position),
                CollisionLayer = 0,
                CollisionMask = 1
            };
            npc.AddChild(new CollisionShape3D
            {
                Name = "DialogueInteractionRadius",
                Shape = new SphereShape3D { Radius = 1.35f }
            });

            if (!npc.AttachOriginalVisual(scenePath))
            {
                npc.Free();
                return Fail($"NPC '{spec.NpcId}' could not load its original skinned visual.", created, out summary, out failure);
            }

            regionRoot.AddChild(npc);
            created.Add(npc);
            if (!npc.HasOriginalActorVisual)
                return Fail($"NPC '{spec.NpcId}' lost its original visual while entering the scene tree.", created, out summary, out failure);

            if (!NpcRoutineCatalog.TryGet(spec.NpcId, out NpcRoutineProfile? routineProfile) ||
                routineProfile is null)
                return Fail($"Missing authored four-period routine for NPC '{spec.NpcId}'.",
                    created, out summary, out failure);

            Vector3 home = npc.GlobalPosition;
            IEnumerable<Vector3> WorldRoute(IEnumerable<Vector3> offsets) =>
                offsets.Select(offset => home + offset);

            var routine = new AmbientVillagerWanderBehaviour
            {
                Name = "AmbientRoutine_" + spec.NpcId.Replace('.', '_'),
                MoveSpeed = routineProfile.MoveSpeed,
                TurnSpeedDegrees = routineProfile.TurnSpeedDegrees,
                PauseAtWaypointSeconds = routineProfile.PauseAtWaypointSeconds,
                ArrivalDistance = .22f
            };
            npc.AddChild(routine);
            routine.Configure(
                WorldRoute(routineProfile.DayOffsets),
                speed: routineProfile.MoveSpeed,
                rotationSpeed: routineProfile.TurnSpeedDegrees,
                pauseSeconds: routineProfile.PauseAtWaypointSeconds,
                nightRoute: WorldRoute(routineProfile.NightOffsets),
                eveningRoute: WorldRoute(routineProfile.EveningOffsets),
                dawnRoute: WorldRoute(routineProfile.DawnOffsets));
            npcCount++;
        }

        foreach (ShopkeeperSpawnSpec spec in RegionPopulationCatalog.ShopkeepersFor(region.Id))
        {
            if (!ActorSceneCatalog.HasMerchant(spec.MerchantId))
                return Fail($"Missing original merchant scene '{spec.MerchantId}'.", created, out summary, out failure);

            var merchant = new ShopkeeperInteractable
            {
                Name = "Shopkeeper_" + spec.MerchantId.Replace('.', '_'),
                MerchantId = spec.MerchantId,
                RoleId = spec.RoleId,
                NameArabic = spec.NameArabic,
                NameEnglish = spec.NameEnglish,
                Position = ResolveNpcGroundPosition(regionRoot, spec.Position),
                CollisionLayer = 0,
                CollisionMask = 1
            };
            merchant.AddChild(new CollisionShape3D
            {
                Name = "ShopkeeperInteractionRadius",
                Position = new Vector3(0, 1.0f, 0),
                Shape = new SphereShape3D { Radius = 1.55f }
            });

            if (!merchant.AttachOriginalVisual())
            {
                merchant.Free();
                return Fail($"Shopkeeper '{spec.MerchantId}' could not load its original rigged visual.", created, out summary, out failure);
            }

            regionRoot.AddChild(merchant);
            created.Add(merchant);
            if (!merchant.HasOriginalActorVisual)
                return Fail($"Shopkeeper '{spec.MerchantId}' lost its original visual while entering the scene tree.", created, out summary, out failure);

            if (!MerchantRoutineCatalog.TryGet(spec.MerchantId, out MerchantRoutineProfile? merchantRoutineProfile) ||
                merchantRoutineProfile is null ||
                !string.Equals(merchantRoutineProfile.RoleId, spec.RoleId, StringComparison.Ordinal))
                return Fail($"Missing authored four-period merchant routine for '{spec.MerchantId}'.",
                    created, out summary, out failure);

            var merchantRoutine = new AmbientMerchantRoutineBehaviour
            {
                Name = "MerchantRoutine_" + spec.MerchantId.Replace('.', '_')
            };
            merchantRoutine.Configure(merchantRoutineProfile);
            merchant.AddChild(merchantRoutine);

            // Keep the merchant's shop readable on mobile without dynamic shadows.
            // The low-energy fill is local to the authored shop/workshop position;
            // the interior's cached static light texture remains the primary fill.
            var merchantInteriorFill = new OmniLight3D
            {
                Name = "ShopkeeperInteriorFillLight_" + spec.MerchantId.Replace('.', '_'),
                Position = merchant.Position + new Vector3(0f, 2.65f, 0f),
                LightColor = ResolveMerchantInteriorLightColor(region.Id),
                LightEnergy = .32f,
                OmniRange = 4.75f,
                ShadowEnabled = false
            };
            regionRoot.AddChild(merchantInteriorFill);
            created.Add(merchantInteriorFill);
            shopkeeperCount++;
        }

        summary = new RegionPopulationSummary(enemyCount, bossCount, npcCount, shopkeeperCount);
        GD.Print($"[EOTR][WORLD] Original region population accepted for '{region.Id}': " +
            $"{enemyCount} enemies, {bossCount} active boss, {npcCount} NPCs, {shopkeeperCount} shopkeepers.");
        return true;
    }

    private static Color ResolveMerchantInteriorLightColor(string regionId) =>
        GameCatalog.NormalizeRegionId(regionId) switch
        {
            "ember_scar" => new Color(1f, .48f, .24f),
            "frostveil" => new Color(.58f, .79f, 1f),
            "drowned_mire" => new Color(.48f, .92f, .78f),
            "hollow_citadel" => new Color(.78f, .56f, 1f),
            _ => new Color(1f, .78f, .48f)
        };

    private static Vector3 ResolveNpcGroundPosition(Node3D regionRoot, string regionId, Vector3 requested)
    {
        if (WorldBuilder.TryResolveInteriorSpawnPosition(regionId, requested, out Vector3 interiorFloor))
            return interiorFloor;

        if (regionRoot.GetWorld3D() is null)
            return requested;

        var query = PhysicsRayQueryParameters3D.Create(
            requested + Vector3.Up * 22f,
            requested - Vector3.Up * 22f,
            collisionMask: 1);
        query.CollideWithAreas = false;
        query.CollideWithBodies = true;

        Godot.Collections.Dictionary hit = regionRoot.GetWorld3D().DirectSpaceState.IntersectRay(query);
        if (!hit.TryGetValue("position", out Variant value))
            return requested;

        Vector3 ground = value.AsVector3();
        return new Vector3(requested.X, ground.Y + .025f, requested.Z);
    }

    private static bool Fail(string reason, IEnumerable<Node> created,
        out RegionPopulationSummary summary, out string failure)
    {
        foreach (Node node in created)
        {
            if (GodotObject.IsInstanceValid(node))
                node.QueueFree();
        }

        summary = default;
        failure = reason;
        GD.PushError("[EOTR][WORLD] Original population rejected: " + reason);
        return false;
    }
}
