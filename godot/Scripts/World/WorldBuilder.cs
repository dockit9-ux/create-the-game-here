using Godot;
using EchoesOfTheRift.Actors;
using EchoesOfTheRift.Core;
using EchoesOfTheRift.Systems;

namespace EchoesOfTheRift.World;

/// <summary>
/// Runtime region wrapper shared by all five authored regions. It asynchronously
/// loads a Godot-derived scene built from the original Blender FBX batch, rejects
/// missing geometry/collision, and only then exposes the region as ready to the
/// WorldRegionLoader. No placeholder environment is created.
/// </summary>
public partial class WorldBuilder : Node3D, IWorldRegionScene
{
    private const int ThreadLoadInProgress = 1;
    private const int ThreadLoadFailed = 2;
    private const int ThreadLoadLoaded = 3;

    private string _configuredRegionId = "";
    private string _pendingArtScenePath = "";
    private bool _importRequestStarted;
    private bool _compositionComplete;
    private RegionDefinition _region = null!;
    private Node3D? _originalArtRoot;

    public bool EnvironmentReady { get; private set; }
    public string EnvironmentLoadFailure { get; private set; } = "";
    public string ActiveRegionId => _region?.Id ?? "";

    public void ConfigureRegion(string regionId)
    {
        if (IsInsideTree())
            throw new InvalidOperationException("Region must be configured before the scene enters the tree.");

        _configuredRegionId = GameCatalog.NormalizeRegionId(regionId);
    }

    public override void _Ready()
    {
        string requestedRegion = string.IsNullOrWhiteSpace(_configuredRegionId)
            ? GameState.Instance.CurrentRegion
            : _configuredRegionId;

        _region = GameCatalog.GetRegion(requestedRegion);
        if (!RegionSceneCatalog.TryGetArtScenePath(_region.Id, out _pendingArtScenePath) ||
            !RegionSceneCatalog.HasOriginalAssets(_region.Id))
        {
            Fail($"Original region FBX batch or derived Godot scene is incomplete for '{_region.Id}'.");
            return;
        }

        CreateRegionEnvironment();

        Error request = ResourceLoader.LoadThreadedRequest(
            _pendingArtScenePath, "PackedScene", useSubThreads: false);
        if (request != Error.Ok)
        {
            Fail($"Could not queue threaded load for authored region art '{_pendingArtScenePath}': {request}");
            return;
        }

        _importRequestStarted = true;
        SetProcess(true);
    }

    public override void _Process(double delta)
    {
        if (!_importRequestStarted || _compositionComplete ||
            !string.IsNullOrEmpty(EnvironmentLoadFailure))
            return;

        ResourceLoader.ThreadLoadStatus status =
            ResourceLoader.LoadThreadedGetStatus(_pendingArtScenePath);

        switch ((int)status)
        {
            case ThreadLoadInProgress:
                return;
            case ThreadLoadLoaded:
                CompleteOriginalArtLoad();
                return;
            case ThreadLoadFailed:
            default:
                Fail($"Godot failed to load original art scene '{_pendingArtScenePath}'.");
                return;
        }
    }

    private void CompleteOriginalArtLoad()
    {
        PackedScene? packed = ResourceLoader.LoadThreadedGet(_pendingArtScenePath) as PackedScene;
        if (packed is null)
        {
            Fail("The threaded region resource did not resolve to a PackedScene.");
            return;
        }

        Node? instance = packed.Instantiate();
        if (instance is not Node3D artRoot)
        {
            instance?.QueueFree();
            Fail($"The authored art scene for '{_region.Id}' must have a Node3D root.");
            return;
        }

        int geometryCount = FindDescendants<GeometryInstance3D>(artRoot).Count();
        int collisionShapeCount = FindDescendants<CollisionShape3D>(artRoot)
            .Count(shape => shape.Shape is not null && !shape.Disabled);
        int staticBodyCount = FindDescendants<StaticBody3D>(artRoot).Count();

        if (geometryCount < 4 || collisionShapeCount <= 0 || staticBodyCount <= 0)
        {
            artRoot.QueueFree();
            Fail($"Authored region '{_region.Id}' failed geometry/collision validation: " +
                $"geometry={geometryCount}, staticBodies={staticBodyCount}, collisionShapes={collisionShapeCount}.");
            return;
        }

        artRoot.Name = "OriginalRegionArt";
        AddChild(artRoot);
        _originalArtRoot = artRoot;

        ApplyRuntimeLodScale(artRoot, Math.Clamp(GameState.Instance.LodDetailScale, .65f, 1.5f));
        CreateAuthoredSpawnPoint();
        CreateAuthoredMapInteractions();

        if (!RegionPopulationCatalog.HasCompleteOriginalPopulation(_region.Id, out string[] missingActors))
        {
            Fail($"Original actor scenes are incomplete for '{_region.Id}': {string.Join(", ", missingActors)}.");
            return;
        }

        if (!CreateOriginalRegionPopulation())
        {
            Fail($"Original enemy, boss or NPC population could not be instantiated for '{_region.Id}'.");
            return;
        }

        _compositionComplete = true;
        EnvironmentReady = true;
        SetProcess(false);

        GD.Print($"[EOTR][WORLD] Region '{_region.Id}' is ready from original art: " +
            $"geometry={geometryCount}, staticBodies={staticBodyCount}, collisionShapes={collisionShapeCount}.");
    }

    private bool CreateOriginalRegionPopulation()
    {
        PackedScene? enemyTemplate = ResourceLoader.Load<PackedScene>("res://scenes/actors/enemy.tscn");
        PackedScene? bossTemplate = ResourceLoader.Load<PackedScene>("res://scenes/actors/boss.tscn");
        if (enemyTemplate is null || bossTemplate is null)
        {
            GD.PushError("[EOTR][WORLD] Enemy or boss controller scene is missing.");
            return false;
        }

        foreach (EnemySpawnSpec spec in RegionPopulationCatalog.EnemiesFor(_region.Id))
        {
            if (!ActorSceneCatalog.HasEnemy(spec.ArchetypeId))
                return false;

            EnemyCharacter? enemy = enemyTemplate.Instantiate<EnemyCharacter>();
            if (enemy is null)
                return false;

            enemy.ArchetypeId = spec.ArchetypeId;
            enemy.Name = "Enemy_" + spec.ArchetypeId + "_" + GetChildCount();
            enemy.Position = spec.Position;
            Vector3 offset = spec.PatrolOffset;
            enemy.ConfigurePatrol(
            [
                spec.Position + offset,
                spec.Position - offset
            ]);
            AddChild(enemy);
        }

        BossDefinition? bossDefinition = RegionPopulationCatalog.BossFor(_region.Id);
        if (bossDefinition is null || !ActorSceneCatalog.HasBoss(bossDefinition.Id))
            return false;

        if (!WorldService.Instance.CompletedBosses.Contains(bossDefinition.Id))
        {
            BossCharacter? boss = bossTemplate.Instantiate<BossCharacter>();
            if (boss is null)
                return false;

            boss.BossId = bossDefinition.Id;
            boss.Name = "Boss_" + bossDefinition.Id.Replace('.', '_');
            MapLocationDefinition? bossLocation = GameCatalog.MapLocations.FirstOrDefault(location =>
                location.RegionId == _region.Id && location.Kind == MapLocationKind.Boss);
            boss.Position = bossLocation?.TravelPosition ?? new Vector3(0, .8f, 0);
            AddChild(boss);
        }

        foreach (NpcSpawnSpec spec in RegionPopulationCatalog.NpcsFor(_region.Id))
        {
            string npcScenePath = ActorSceneCatalog.NpcScenePath(spec.NpcId);
            if (!ActorSceneCatalog.HasNpc(spec.NpcId))
                return false;

            var npc = new NpcDialogueController
            {
                Name = "NPC_" + spec.NpcId.Replace('.', '_'),
                NpcId = spec.NpcId,
                Position = ResolveNpcGroundPosition(spec.Position),
                CollisionLayer = 0,
                CollisionMask = 1
            };
            npc.AddChild(new CollisionShape3D
            {
                Name = "DialogueInteractionRadius",
                Shape = new SphereShape3D { Radius = 1.35f }
            });

            if (!npc.AttachOriginalVisual(npcScenePath))
            {
                npc.Free();
                return false;
            }

            AddChild(npc);
        }

        GD.Print($"[EOTR][WORLD] Original population spawned for '{_region.Id}': " +
            $"{RegionPopulationCatalog.EnemiesFor(_region.Id).Count} enemies, " +
            $"boss={bossDefinition.Id}, {RegionPopulationCatalog.NpcsFor(_region.Id).Count} NPCs.");
        return true;
    }

    private Vector3 ResolveNpcGroundPosition(Vector3 requested)
    {
        if (GetWorld3D() is null)
            return requested;

        var query = PhysicsRayQueryParameters3D.Create(
            requested + Vector3.Up * 22f,
            requested - Vector3.Up * 22f,
            collisionMask: 1);
        query.CollideWithAreas = false;
        query.CollideWithBodies = true;

        Godot.Collections.Dictionary hit = GetWorld3D().DirectSpaceState.IntersectRay(query);
        if (!hit.TryGetValue("position", out Variant value))
        {
            GD.PushWarning($"No original terrain hit beneath NPC spawn {requested}; keeping authored position.");
            return requested;
        }

        Vector3 ground = value.AsVector3();
        return new Vector3(requested.X, ground.Y + .025f, requested.Z);
    }

    private void CreateRegionEnvironment()
    {
        var environment = new Godot.Environment
        {
            BackgroundMode = Godot.Environment.BGMode.Color,
            BackgroundColor = _region.FogColor.Darkened(.28f),
            AmbientLightSource = Godot.Environment.AmbientSource.Color,
            AmbientLightColor = _region.AmbientColor,
            AmbientLightEnergy = .72f,
            FogEnabled = true,
            FogLightColor = _region.FogColor,
            FogDensity = _region.FogDensity,
            TonemapMode = Godot.Environment.ToneMapper.Filmic
        };
        var worldEnvironment = new WorldEnvironment { Environment = environment };
        worldEnvironment.AddToGroup("world_environment");
        AddChild(worldEnvironment);

        var sun = new DirectionalLight3D
        {
            RotationDegrees = new Vector3(-47, -28, 0),
            LightEnergy = 1.05f,
            ShadowEnabled = true
        };
        sun.AddToGroup("world_sun");
        AddChild(sun);

        MobilePerformanceProfile.Instance.Apply();
    }

    private void CreateAuthoredSpawnPoint()
    {
        Vector3 position = _region.Id switch
        {
            "verdant_reach" => new Vector3(0, 1, 0),
            // Blender FBX export maps source (X, Y, Z-up) to Godot (X, Y-up, Z).
            // The source spawn (-18, -18, height) therefore becomes (-18, height, +18).
            "ember_scar" => new Vector3(-18, .7f, 18),
            "frostveil" => new Vector3(-18, .7f, 17),
            "drowned_mire" => new Vector3(-18, .55f, 17),
            "hollow_citadel" => new Vector3(-18, .8f, 18),
            _ => new Vector3(0, 1, 0)
        };

        AddChild(new RegionSpawnPoint
        {
            Name = "AuthoredRegionSpawn",
            RegionId = _region.Id,
            Position = position
        });
    }

    private void CreateAuthoredMapInteractions()
    {
        foreach (MapLocationDefinition location in GameCatalog.MapLocations)
        {
            if (location.RegionId != _region.Id)
                continue;

            var trigger = new WorldLocationTrigger
            {
                Name = "Discover_" + location.Id.Replace('.', '_'),
                LocationId = location.Id,
                Position = location.MarkerPosition
            };
            trigger.AddChild(new CollisionShape3D
            {
                Name = "DiscoveryRadius",
                Shape = new SphereShape3D
                {
                    Radius = location.Kind is MapLocationKind.Boss or MapLocationKind.Dungeon ? 4.5f : 2.8f
                }
            });
            AddChild(trigger);

            if (location.Kind == MapLocationKind.Shrine)
            {
                var shrine = new WorldInteractable
                {
                    Name = "Shrine_" + location.Id.Replace('.', '_'),
                    Kind = WorldInteractable.InteractableKind.Shrine,
                    Identifier = location.Id,
                    Position = location.TravelPosition,
                    CollisionLayer = 1,
                    CollisionMask = 1
                };
                shrine.AddChild(new CollisionShape3D
                {
                    Name = "InteractionShape",
                    Shape = new BoxShape3D { Size = new Vector3(2.2f, 2.4f, 2.2f) }
                });
                AddChild(shrine);
            }
        }
    }

    private static void ApplyRuntimeLodScale(Node root, float detailScale)
    {
        foreach (GeometryInstance3D geometry in FindDescendants<GeometryInstance3D>(root))
        {
            float begin = geometry.VisibilityRangeBegin;
            float end = geometry.VisibilityRangeEnd;
            if (begin > 0)
                geometry.VisibilityRangeBegin = begin * detailScale;
            if (end > 0)
                geometry.VisibilityRangeEnd = end * detailScale;
        }
    }

    private void Fail(string reason)
    {
        EnvironmentLoadFailure = reason;
        EnvironmentReady = false;
        SetProcess(false);
        GD.PushError("[EOTR][WORLD] Region composition failed: " + reason);
    }

    private static IEnumerable<T> FindDescendants<T>(Node root) where T : Node
    {
        if (root is T match)
            yield return match;

        foreach (Node child in root.GetChildren())
        {
            foreach (T nested in FindDescendants<T>(child))
                yield return nested;
        }
    }
}
