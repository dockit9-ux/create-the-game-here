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
    private RegionalNavigationBuilder? _navigationBuilder;

    public bool EnvironmentReady { get; private set; }
    public int MobileReflectionProbeCount => GetChildren().OfType<ReflectionProbe>().Count();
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
        if (!_importRequestStarted || !string.IsNullOrEmpty(EnvironmentLoadFailure))
            return;

        if (_compositionComplete)
        {
            PollNavigationReadiness();
            return;
        }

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
        CreateDrownedMireInteriorAcoustics();

        // The active NavigationRegion3D becomes the parent of the original
        // imported art root so its baker can parse only the region's static
        // collision geometry, excluding dynamic actors and foliage streamers.
        _navigationBuilder = new RegionalNavigationBuilder
        {
            Name = "RegionalNavigationBuilder"
        };
        _navigationBuilder.Configure(artRoot, _region.Id);
        AddChild(_navigationBuilder);

        CreateMobileReflectionProbes();
        if (_region.Id != "verdant_reach")
        {
            // The four expanded biomes keep only HLOD1/HLOD2 in the resident
            // region scene. Their original LOD0 FBX cells are streamed around
            // the player by the dedicated mobile chunk manager.
            var environmentChunkStreamer = new RegionalEnvironmentChunkStreamer
            {
                Name = "RegionalEnvironmentChunkStreamer"
            };
            environmentChunkStreamer.ConfigureRegion(_region.Id);
            AddChild(environmentChunkStreamer);
        }

        var foliageStreamer = new RegionalFoliageStreamer { Name = "RegionalFoliageStreamer" };
        foliageStreamer.ConfigureRegion(_region.Id);
        AddChild(foliageStreamer);

        var canopyStreamer = new RegionalCanopyStreamer { Name = "RegionalCanopyStreamer" };
        canopyStreamer.ConfigureRegion(_region.Id);
        AddChild(canopyStreamer);

        var wildlifeStreamer = new RegionalWildlifeStreamer { Name = "RegionalWildlifeStreamer" };
        wildlifeStreamer.ConfigureRegion(_region.Id);
        AddChild(wildlifeStreamer);

        ApplyRuntimeLodScale(artRoot, Math.Clamp(GameState.Instance.LodDetailScale, .65f, 1.5f));
        CreateAuthoredSpawnPoint();
        CreateAuthoredMapInteractions();

        if (!RegionPopulationCatalog.HasCompleteOriginalPopulation(_region.Id, out string[] missingActors))
        {
            Fail($"Original actor scenes are incomplete for '{_region.Id}': {string.Join(", ", missingActors)}.");
            return;
        }

        if (!CreateOriginalRegionPopulation(out string populationFailure))
        {
            Fail(populationFailure);
            return;
        }

        AddChild(new RegionActorStreamingManager
        {
            Name = "RegionActorStreamingManager",
            FullSimulationRadius = 38f,
            VisibilityRadius = 72f,
            UpdateIntervalSeconds = .45f
        });

        _compositionComplete = true;
        EnvironmentReady = false;
        SetProcess(true);

        GD.Print($"[EOTR][WORLD] Region '{_region.Id}' finished content composition; " +
            $"navigation bake is pending ({geometryCount} geometry, {staticBodyCount} static bodies, " +
            $"{collisionShapeCount} collision shapes).");
    }

    private void PollNavigationReadiness()
    {
        if (_navigationBuilder is null)
        {
            Fail("Regional navigation builder was not created.");
            return;
        }

        if (!string.IsNullOrWhiteSpace(_navigationBuilder.Failure))
        {
            Fail(_navigationBuilder.Failure);
            return;
        }

        if (!_navigationBuilder.IsReady)
            return;

        EnvironmentReady = true;
        SetProcess(false);
        GD.Print(
            $"[EOTR][WORLD] Region '{_region.Id}' is ready: " +
            $"navigation polygons={_navigationBuilder.PolygonCount}.");
    }

    private bool CreateOriginalRegionPopulation(out string failure)
    {
        if (!RegionPopulationComposer.TryCompose(
            this, _region, out RegionPopulationSummary population, out failure))
            return false;

        GD.Print($"[EOTR][WORLD] Original population spawned for '{_region.Id}': " +
            $"{population.Enemies} enemies, {population.Bosses} active boss, " +
            $"{population.Npcs} NPCs and {population.Shopkeepers} shopkeepers.");
        return true;
    }

    private void CreateRegionEnvironment()
    {
        Shader? skyShader = GD.Load<Shader>("res://shaders/eotr_procedural_sky.gdshader");
        ShaderMaterial? skyMaterial = skyShader is null
            ? null
            : new ShaderMaterial { Shader = skyShader };

        if (skyMaterial is null)
            GD.PushError("[EOTR][SKY] Required mobile procedural sky shader is missing.");

        var environment = new Godot.Environment
        {
            BackgroundMode = skyMaterial is null
                ? Godot.Environment.BGMode.Color
                : Godot.Environment.BGMode.Sky,
            BackgroundColor = _region.FogColor.Darkened(.28f),
            Sky = skyMaterial is null ? null : new Sky { SkyMaterial = skyMaterial },
            AmbientLightSource = skyMaterial is null
                ? Godot.Environment.AmbientSource.Color
                : Godot.Environment.AmbientSource.Sky,
            AmbientLightColor = _region.AmbientColor,
            AmbientLightEnergy = .72f,
            FogEnabled = true,
            FogLightColor = _region.FogColor,
            FogDensity = _region.FogDensity,
            TonemapMode = Godot.Environment.ToneMapper.Aces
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

        // These systems are created inside the candidate region before it becomes
        // active, so weather/sky and particle budgets are ready at the same commit.
        AddChild(new WorldAtmosphere { Name = "WorldAtmosphere" });
        AddChild(new RegionalWeatherFx { Name = "RegionalWeatherFx" });

        MobilePerformanceProfile.Instance.Apply();
    }

    private void CreateMobileReflectionProbes()
    {
        if (MobileReflectionProbeCount > 0)
            return;

        // Two static captures keep the active region well below Mobile's limit
        // of eight probes per mesh resource. UPDATE_ONCE avoids per-frame recapture.
        Vector3[] anchors = _region.Id switch
        {
            "verdant_reach" =>
            [
                new Vector3(0f, 2.4f, 0f),
                new Vector3(0f, 2.8f, 8.5f)
            ],
            "ember_scar" =>
            [
                new Vector3(-4.5f, 2.8f, 3.5f),
                new Vector3(5f, 2.7f, -6f)
            ],
            "frostveil" =>
            [
                new Vector3(-3f, 2.6f, 4f),
                new Vector3(5.5f, 2.6f, -5f)
            ],
            "drowned_mire" =>
            [
                new Vector3(-3.5f, 2.2f, 4f),
                new Vector3(5f, 2.1f, -5.5f)
            ],
            "hollow_citadel" =>
            [
                new Vector3(-3.8f, 3f, 4.5f),
                new Vector3(5.2f, 3f, -5.2f)
            ],
            _ => [new Vector3(0f, 2.5f, 0f), new Vector3(0f, 2.5f, 8f)]
        };

        for (int index = 0; index < anchors.Length; index++)
        {
            var probe = new ReflectionProbe
            {
                Name = $"MobileReflectionProbe_{_region.Id}_{index + 1}",
                Position = anchors[index],
                Size = new Vector3(18f, 9f, 18f),
                Intensity = .72f,
                MaxDistance = 34f,
                UpdateMode = ReflectionProbe.UpdateModeEnum.Once,
                EnableShadows = false,
                MeshLodThreshold = 1.35f
            };
            probe.AddToGroup("world_reflection_probe");
            AddChild(probe);
        }

        GD.Print($"[EOTR][REFLECTION] {_region.Id}: " +
            $"{MobileReflectionProbeCount} static mobile reflection captures configured.");
    }


    /// <summary>
    /// Reverb volumes follow the Blender-authored Drowned Mire hut positions.
    /// Blender Z-up converts to Godot (X, Y-up, -source-Y).
    /// </summary>
    private void CreateDrownedMireInteriorAcoustics()
    {
        if (_region.Id != "drowned_mire")
            return;

        var huts = new (float X, float SourceY, float FloorOffset,
            float Width, float Depth, float Height, string Name)[]
        {
            (-10f, 9f, .825f, 3.2f, 2.6f, 1.925f, "EOTR_MireHutInteriorReverb_00"),
            (-5f, 13f, .825f, 3.2f, 2.6f, 1.925f, "EOTR_MireHutInteriorReverb_01"),
            (5f, 13f, .825f, 3.2f, 2.6f, 1.925f, "EOTR_MireHutInteriorReverb_02"),
            (10f, 8f, .825f, 3.2f, 2.6f, 1.925f, "EOTR_MireHutInteriorReverb_03"),
            (-9f, 17f, .825f, 3.2f, 2.6f, 1.925f, "EOTR_MireHutInteriorReverb_04"),
            (9f, 18f, .825f, 3.2f, 2.6f, 1.925f, "EOTR_MireHutInteriorReverb_05"),
            (33.2f, -29f, 1.19f, 3.7f, 3.0f, 2.41f, "EOTR_ReedwaterHutInteriorReverb_00"),
            (39f, -27f, 1.19f, 3.7f, 3.0f, 2.41f, "EOTR_ReedwaterHutInteriorReverb_01"),
            (45f, -29.5f, 1.19f, 3.7f, 3.0f, 2.41f, "EOTR_ReedwaterHutInteriorReverb_02"),
            (36f, -43f, 1.19f, 3.7f, 3.0f, 2.41f, "EOTR_ReedwaterHutInteriorReverb_03")
        };

        foreach (var hut in huts)
        {
            float centerHeight = DrownedMireTerrainHeight(hut.X, hut.SourceY) +
                hut.FloorOffset + hut.Height * .5f;
            Vector3 center = new(hut.X, centerHeight, -hut.SourceY);
            Vector3 size = new(
                Math.Max(1f, hut.Width - .34f),
                Math.Max(1f, hut.Height - .22f),
                Math.Max(1f, hut.Depth - .34f));
            AudioManager.Instance.CreateInteriorReverbZone(
                this, center, size, wetAmount: .26f,
                uniformity: .72f, zoneName: hut.Name);
        }

        GD.Print($"[EOTR][AUDIO] {_region.Id}: {huts.Length} authored hut interior reverb volumes registered.");
    }

    private static float DrownedMireTerrainHeight(float x, float sourceY)
    {
        float wetland = .22f * MathF.Sin(x * .33f) + .18f * MathF.Cos(sourceY * .28f);
        float dx = x - 10f;
        float dy = sourceY + 5f;
        float islandA = .75f * MathF.Exp(-(dx * dx + dy * dy) / 75f);
        dx = x + 12f;
        dy = sourceY - 8f;
        float islandB = .65f * MathF.Exp(-(dx * dx + dy * dy) / 92f);
        float channels = -.42f * MathF.Exp(-(x * x) / 28f) -
            .30f * MathF.Exp(-((x - 10f) * (x - 10f)) / 18f);
        return wetland + islandA + islandB + channels;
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
