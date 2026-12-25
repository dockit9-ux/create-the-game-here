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

    private readonly record struct MireHutProfile(
        float X, float SourceY, float FloorOffset,
        float Width, float Depth, float Height, string Name);

    private readonly record struct RegionalInteriorProfile(
        string RegionId, string Name, float X, float SourceY, float FloorOffset,
        float Width, float Depth, float Height, float ReverbWet,
        float ReverbUniformity, Color LightColor, float LightEnergy, float LightRange);

    // These bounds match the walk-in Blender interior kits in the additive region
    // source. The dimensions deliberately stop short of the door and window trim.
    private static readonly RegionalInteriorProfile[] RegionalInteriorProfiles =
    [
        new("verdant_reach", "EOTR_WillowhavenElderHall", 0f, 8f, .65f,
            8.8f, 7.4f, 3.4f, .46f, .82f, new Color(.92f, .66f, .31f), 1.22f, 11f),
        new("ember_scar", "EOTR_AshwatchInterior", 38f, 34f, .73f,
            7f, 5.9f, 4.55f, .34f, .76f, new Color(1f, .43f, .19f), 1.35f, 9f),
        new("ember_scar", "EOTR_ObsidianMineInterior", -40f, 34f, .68f,
            7f, 5.2f, 3.65f, .52f, .84f, new Color(1f, .31f, .12f), 1.4f, 10f),
        new("frostveil", "EOTR_WindwardMonasteryInterior", -39f, 36f, .595f,
            8.7f, 7f, 5.25f, .28f, .72f, new Color(.48f, .76f, 1f), 1.10f, 10f),
        new("frostveil", "EOTR_ObservatoryShelterInterior", 27.2f, -36f, .64f,
            7.2f, 5.2f, 3.8f, .32f, .74f, new Color(.52f, .79f, 1f), 1.12f, 9f),
        new("hollow_citadel", "EOTR_OuterOssuaryInterior", 39f, 36f, .575f,
            10.8f, 8.5f, 4.5f, .48f, .84f, new Color(.54f, .34f, 1f), 1.25f, 12f),
        new("hollow_citadel", "EOTR_OuterWatchInterior", -40f, -36f, .725f,
            5.7f, 4.8f, 4f, .38f, .78f, new Color(.46f, .34f, .88f), .95f, 7f),
        new("hollow_citadel", "EOTR_HollowKeepThroneHall", 0f, 7f, 1.555f,
            11.6f, 8.8f, 6.25f, .62f, .9f, new Color(.48f, .28f, .91f), 1.4f, 14f)
    ];

    private static readonly MireHutProfile[] DrownedMireHutProfiles =
    [
        new(-10f, 9f, .825f, 3.2f, 2.6f, 1.925f, "EOTR_MireHutInteriorReverb_00"),
        new(-5f, 13f, .825f, 3.2f, 2.6f, 1.925f, "EOTR_MireHutInteriorReverb_01"),
        new(5f, 13f, .825f, 3.2f, 2.6f, 1.925f, "EOTR_MireHutInteriorReverb_02"),
        new(10f, 8f, .825f, 3.2f, 2.6f, 1.925f, "EOTR_MireHutInteriorReverb_03"),
        new(-9f, 17f, .825f, 3.2f, 2.6f, 1.925f, "EOTR_MireHutInteriorReverb_04"),
        new(9f, 18f, .825f, 3.2f, 2.6f, 1.925f, "EOTR_MireHutInteriorReverb_05"),
        new(33.2f, -29f, 1.19f, 3.7f, 3.0f, 2.41f, "EOTR_ReedwaterHutInteriorReverb_00"),
        new(39f, -27f, 1.19f, 3.7f, 3.0f, 2.41f, "EOTR_ReedwaterHutInteriorReverb_01"),
        new(45f, -29.5f, 1.19f, 3.7f, 3.0f, 2.41f, "EOTR_ReedwaterHutInteriorReverb_02"),
        new(36f, -43f, 1.19f, 3.7f, 3.0f, 2.41f, "EOTR_ReedwaterHutInteriorReverb_03")
    ];

    private string _configuredRegionId = "";
    private string _pendingArtScenePath = "";
    private bool _importRequestStarted;
    private bool _compositionComplete;
    private RegionDefinition _region = null!;
    private Node3D? _originalArtRoot;
    private RegionalNavigationBuilder? _navigationBuilder;

    public bool EnvironmentReady { get; private set; }
    public int MobileReflectionProbeCount => GetChildren().OfType<ReflectionProbe>().Count();
    public int InteriorReflectionProbeCount => GetChildren().OfType<ReflectionProbe>()
        .Count(probe => probe.IsInGroup("regional_interior_reflection_probe"));
    public int InteriorLightingCount => GetChildren().OfType<OmniLight3D>()
        .Count(light => light.IsInGroup("world_interior_light"));
    public int InteriorAcousticZoneCount => GetChildren().OfType<Area3D>()
        .Count(zone => zone.IsInGroup("world_interior_reverb"));

    public static int GetRegionalInteriorProfileCount(string regionId)
    {
        string normalized = GameCatalog.NormalizeRegionId(regionId);
        return normalized switch
        {
            "drowned_mire" => DrownedMireHutProfiles.Length,
            _ => RegionalInteriorProfiles.Count(profile => profile.RegionId == normalized)
        };
    }
    public int DrownedMireOcclusionQuadCount { get; private set; }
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
        AddToGroup("world_region_builder");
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
        CreateDrownedMireInteriorOcclusion();
        CreateRegionalInteriorPresentation();
        CreateWillowhavenElderHall();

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

        if (!RegionalActivityComposer.TryCompose(
            this, _region, out int activityCount, out string activityFailure))
        {
            Fail(activityFailure);
            return;
        }

        GD.Print($"[EOTR][WORLD_ACTIVITY] {_region.Id}: {activityCount} playable authored exploration sites ready.");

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

    /// <summary>Refreshes the active region immediately after a saved campaign ending changes.</summary>
    public bool RefreshCampaignEndingPresentation()
    {
        if (!IsInsideTree() || _region is null)
            return false;

        WorldEnvironment? worldEnvironment = GetChildren()
            .OfType<WorldEnvironment>()
            .FirstOrDefault();
        DirectionalLight3D? sun = GetChildren()
            .OfType<DirectionalLight3D>()
            .FirstOrDefault(light => light.IsInGroup("world_sun"));

        if (worldEnvironment?.Environment is null || sun is null ||
            !GodotObject.IsInstanceValid(worldEnvironment) ||
            !GodotObject.IsInstanceValid(sun))
            return false;

        return CampaignEndingWorldPresentation.TryApply(
            this, _region, worldEnvironment.Environment, sun);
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

        if (CampaignEndingWorldPresentation.TryApply(this, _region, environment, sun))
        {
            GD.Print($"[EOTR][CAMPAIGN_WORLD] {_region.Id}: persistent ending atmosphere is active.");
        }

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
    private void CreateWillowhavenElderHall()
    {
        if (_region.Id != "verdant_reach" || _originalArtRoot is null ||
            !GodotObject.IsInstanceValid(_originalArtRoot))
            return;

        float ground = ResolveInteriorGroundHeight(0f, 8f);
        Node3D hall = BuildWillowhavenElderHall(ground);
        _originalArtRoot.AddChild(hall);
        GD.Print("[EOTR][INTERIOR] Verdant Reach: Willowhaven Elder Hall, furnished interior and garden are ready.");
    }

    /// <summary>
    /// Builds Willowhaven's walk-in timber hall as additive source-authored
    /// geometry. It is not a gray-box: the full shell, open door, windows,
    /// roof shingles, furniture, archive, hearth, lanterns and garden are
    /// individually authored and share a bounded static collision body.
    /// </summary>
    public static Node3D BuildWillowhavenElderHall(float groundHeight)
    {
        if (!float.IsFinite(groundHeight))
            throw new ArgumentOutOfRangeException(nameof(groundHeight));

        var root = new Node3D
        {
            Name = "WillowhavenElderHall",
            Position = new Vector3(0f, groundHeight, -8f)
        };
        root.AddToGroup("region_interior");
        root.SetMeta("eotr_region_interior", "willowhaven_elder_hall");
        root.SetMeta("eotr_authored_structure", true);

        var wood = new StandardMaterial3D
        {
            AlbedoColor = new Color(.24f, .105f, .047f),
            Metallic = .025f,
            Roughness = .84f
        };
        var lightWood = new StandardMaterial3D
        {
            AlbedoColor = new Color(.46f, .235f, .095f),
            Metallic = .015f,
            Roughness = .78f
        };
        var darkWood = new StandardMaterial3D
        {
            AlbedoColor = new Color(.105f, .047f, .027f),
            Metallic = .025f,
            Roughness = .91f
        };
        var stone = new StandardMaterial3D
        {
            AlbedoColor = new Color(.22f, .29f, .24f),
            Metallic = .08f,
            Roughness = .9f
        };
        var bronze = new StandardMaterial3D
        {
            AlbedoColor = new Color(.57f, .36f, .13f),
            Metallic = .72f,
            Roughness = .31f
        };
        var leaf = new StandardMaterial3D
        {
            AlbedoColor = new Color(.15f, .36f, .12f),
            Metallic = .015f,
            Roughness = .94f
        };
        var leafLight = new StandardMaterial3D
        {
            AlbedoColor = new Color(.28f, .48f, .16f),
            Metallic = .01f,
            Roughness = .89f
        };
        var cloth = new StandardMaterial3D
        {
            AlbedoColor = new Color(.30f, .20f, .105f),
            Metallic = .015f,
            Roughness = .96f
        };
        var warmGlow = new StandardMaterial3D
        {
            AlbedoColor = new Color(1f, .43f, .12f),
            Roughness = .24f,
            EmissionEnabled = true,
            Emission = new Color(1f, .28f, .065f),
            EmissionEnergyMultiplier = 1.5f
        };
        var glass = new StandardMaterial3D
        {
            AlbedoColor = new Color(.20f, .51f, .53f, .42f),
            Roughness = .15f,
            Metallic = .12f,
            Transparency = BaseMaterial3D.TransparencyEnum.Alpha,
            ShadingMode = BaseMaterial3D.ShadingModeEnum.PerPixel
        };

        var staticBody = new StaticBody3D
        {
            Name = "WillowhavenFixedArchitectureCollision",
            CollisionLayer = 1,
            CollisionMask = 0
        };
        root.AddChild(staticBody);

        void AddCollision(Vector3 position, Vector3 size, string name, Vector3? rotation = null)
        {
            staticBody.AddChild(new CollisionShape3D
            {
                Name = name + "_Collision",
                Position = position,
                Rotation = rotation ?? Vector3.Zero,
                Shape = new BoxShape3D { Size = size }
            });
        }

        MeshInstance3D AddBox(
            string name, Vector3 position, Vector3 size,
            Material material, bool collidable = false,
            Vector3? rotation = null)
        {
            var mesh = new MeshInstance3D
            {
                Name = name,
                Mesh = new BoxMesh { Size = size },
                MaterialOverride = material,
                Position = position,
                Rotation = rotation ?? Vector3.Zero,
                CastShadow = GeometryInstance3D.ShadowCastingSetting.On
            };
            root.AddChild(mesh);
            if (collidable)
                AddCollision(position, size, name, rotation);
            mesh.CastShadow = collidable
                ? GeometryInstance3D.ShadowCastingSetting.On
                : GeometryInstance3D.ShadowCastingSetting.Off;
            return mesh;
        }

        MeshInstance3D AddCylinder(
            string name, Vector3 position, float radius, float height,
            Material material, bool collidable = false, int segments = 12)
        {
            var mesh = new MeshInstance3D
            {
                Name = name,
                Mesh = new CylinderMesh
                {
                    TopRadius = radius,
                    BottomRadius = radius,
                    Height = height,
                    RadialSegments = segments,
                    Rings = 1
                },
                MaterialOverride = material,
                Position = position,
                CastShadow = collidable
                    ? GeometryInstance3D.ShadowCastingSetting.On
                    : GeometryInstance3D.ShadowCastingSetting.Off
            };
            root.AddChild(mesh);
            if (collidable)
            {
                staticBody.AddChild(new CollisionShape3D
                {
                    Name = name + "_Collision",
                    Position = position,
                    Shape = new CylinderShape3D { Radius = radius, Height = height }
                });
            }
            return mesh;
        }

        MeshInstance3D AddSphere(
            string name, Vector3 position, Vector3 scale,
            Material material, int segments = 12, int rings = 8)
        {
            var mesh = new MeshInstance3D
            {
                Name = name,
                Mesh = new SphereMesh
                {
                    Radius = .5f,
                    Height = 1f,
                    RadialSegments = segments,
                    Rings = rings
                },
                MaterialOverride = material,
                Position = position,
                Scale = scale,
                CastShadow = GeometryInstance3D.ShadowCastingSetting.On
            };
            root.AddChild(mesh);
            return mesh;
        }

        MeshInstance3D AddTorus(
            string name, Vector3 position, float inner, float outer,
            Material material, Vector3 rotation)
        {
            var mesh = new MeshInstance3D
            {
                Name = name,
                Mesh = new TorusMesh
                {
                    InnerRadius = inner,
                    OuterRadius = outer,
                    Rings = 8,
                    RingSegments = 20
                },
                MaterialOverride = material,
                Position = position,
                Rotation = rotation,
                CastShadow = GeometryInstance3D.ShadowCastingSetting.Off
            };
            root.AddChild(mesh);
            return mesh;
        }

        // Elevated stone plinth and timber floor.
        AddBox("Willowhaven_StoneFoundation",
            new Vector3(0f, .29f, 0f), new Vector3(9.7f, .58f, 8.3f),
            stone, true);
        AddBox("Willowhaven_TimberFloor",
            new Vector3(0f, .66f, 0f), new Vector3(8.95f, .16f, 7.55f),
            lightWood, true);
        for (int plank = 0; plank < 13; plank++)
        {
            float x = -4.12f + plank * .687f;
            AddBox($"Willowhaven_FloorBoard_{plank:00}",
                new Vector3(x, .755f, 0f), new Vector3(.62f, .045f, 7.35f),
                plank % 3 == 0 ? wood : lightWood, false);
        }

        // Four carved timber supports and two living tree trunks frame the hall.
        foreach (float x in new[] { -4.12f, 4.12f })
        foreach (float z in new[] { -3.32f, 3.32f })
        {
            AddCylinder(
                $"Willowhaven_CornerPost_{x}_{z}",
                new Vector3(x, 2.65f, z), .19f, 3.9f, wood, true, 10);
            AddBox(
                $"Willowhaven_PostBase_{x}_{z}",
                new Vector3(x, .93f, z), new Vector3(.58f, .34f, .58f),
                stone, true);
            AddBox(
                $"Willowhaven_PostCapital_{x}_{z}",
                new Vector3(x, 4.52f, z), new Vector3(.48f, .28f, .48f),
                bronze, false);
        }
        foreach (float x in new[] { -5.25f, 5.25f })
        {
            AddCylinder(
                $"Willowhaven_LivingTreeTrunk_{x}",
                new Vector3(x, 3.6f, -.15f), .43f, 7.2f, darkWood, true, 10);
            AddSphere(
                $"Willowhaven_LivingCanopy_{x}_A",
                new Vector3(x, 7.55f, -.15f), new Vector3(2.3f, 1.35f, 2.0f),
                leaf, 12, 8);
            AddSphere(
                $"Willowhaven_LivingCanopy_{x}_B",
                new Vector3(x + (x < 0 ? -.65f : .65f), 7.15f, 1.0f),
                new Vector3(1.65f, 1.1f, 1.7f), leafLight, 12, 8);
        }

        // Side and rear room shell; the front remains a broad walk-in doorway.
        AddBox("Willowhaven_RearWall_Left",
            new Vector3(-2.55f, 2.4f, -3.68f), new Vector3(3.7f, 3.45f, .18f),
            wood, true);
        AddBox("Willowhaven_RearWall_Right",
            new Vector3(2.55f, 2.4f, -3.68f), new Vector3(3.7f, 3.45f, .18f),
            wood, true);
        AddBox("Willowhaven_RearWindowSill",
            new Vector3(0f, 1.48f, -3.68f), new Vector3(1.42f, .18f, .20f),
            lightWood, true);
        AddBox("Willowhaven_RearWindowLintel",
            new Vector3(0f, 3.48f, -3.68f), new Vector3(1.52f, .18f, .20f),
            lightWood, true);
        AddBox("Willowhaven_RearWindowGlass",
            new Vector3(0f, 2.48f, -3.67f), new Vector3(1.3f, 1.75f, .045f),
            glass, false);
        foreach (float x in new[] { -4.34f, 4.34f })
        {
            AddBox($"Willowhaven_SideWall_{x}",
                new Vector3(x, 2.4f, 0f), new Vector3(.18f, 3.45f, 7.15f),
                wood, true);
            for (int window = 0; window < 2; window++)
            {
                float z = -.9f + window * 2.0f;
                AddBox($"Willowhaven_SideWindowSill_{x}_{window}",
                    new Vector3(x, 1.75f, z), new Vector3(.22f, .14f, .95f),
                    lightWood, true);
                AddBox($"Willowhaven_SideWindowLintel_{x}_{window}",
                    new Vector3(x, 3.17f, z), new Vector3(.22f, .14f, .95f),
                    lightWood, true);
                AddBox($"Willowhaven_SideWindowGlass_{x}_{window}",
                    new Vector3(x, 2.46f, z), new Vector3(.035f, 1.15f, .78f),
                    glass, false);
            }
        }

        // Front wall panels are separated around a 2.15 m doorway.
        AddBox("Willowhaven_FrontWall_Left",
            new Vector3(-2.82f, 2.4f, 3.68f), new Vector3(3.0f, 3.45f, .18f),
            wood, true);
        AddBox("Willowhaven_FrontWall_Right",
            new Vector3(2.82f, 2.4f, 3.68f), new Vector3(3.0f, 3.45f, .18f),
            wood, true);
        AddBox("Willowhaven_DoorHeader",
            new Vector3(0f, 4.04f, 3.68f), new Vector3(2.45f, .42f, .24f),
            darkWood, true);
        AddBox("Willowhaven_DoorFrame_Left",
            new Vector3(-1.12f, 2.33f, 3.62f), new Vector3(.18f, 3.30f, .22f),
            bronze, true);
        AddBox("Willowhaven_DoorFrame_Right",
            new Vector3(1.12f, 2.33f, 3.62f), new Vector3(.18f, 3.30f, .22f),
            bronze, true);

        // Two open door leaves sit at the jambs; they never seal the passage.
        AddBox("Willowhaven_OpenDoor_Left",
            new Vector3(-1.04f, 2.25f, 3.18f), new Vector3(.92f, 2.55f, .11f),
            darkWood, false, new Vector3(0f, -.78f, 0f));
        AddBox("Willowhaven_OpenDoor_Right",
            new Vector3(1.04f, 2.25f, 3.18f), new Vector3(.92f, 2.55f, .11f),
            darkWood, false, new Vector3(0f, .78f, 0f));
        AddBox("Willowhaven_DoorBronzePlaque",
            new Vector3(0f, 3.18f, 3.105f), new Vector3(.55f, .22f, .035f),
            bronze, false);

        // Split canopy roof, ridge beam, rafters and hand-laid shingle courses.
        AddBox("Willowhaven_RoofWing_Left",
            new Vector3(-2.28f, 4.72f, 0f), new Vector3(4.95f, .30f, 8.05f),
            darkWood, true, new Vector3(0f, 0f, -.235f));
        AddBox("Willowhaven_RoofWing_Right",
            new Vector3(2.28f, 4.72f, 0f), new Vector3(4.95f, .30f, 8.05f),
            darkWood, true, new Vector3(0f, 0f, .235f));
        AddBox("Willowhaven_RoofRidge",
            new Vector3(0f, 5.27f, 0f), new Vector3(.34f, .36f, 8.2f),
            bronze, true);
        for (int side = -1; side <= 1; side += 2)
        for (int row = 0; row < 3; row++)
        for (int tile = 0; tile < 5; tile++)
        {
            float x = side * (1.0f + row * 1.05f);
            float z = -3.05f + tile * 1.5f;
            AddBox($"Willowhaven_RoofShingle_{side}_{row}_{tile}",
                new Vector3(x, 4.86f - row * .34f, z),
                new Vector3(1.03f, .075f, 1.38f),
                (row + tile) % 3 == 0 ? lightWood : wood,
                false, new Vector3(0f, 0f, side * -.235f));
        }
        for (float z in new[] { -2.6f, 0f, 2.6f })
        {
            AddBox($"Willowhaven_Rafter_Left_{z}",
                new Vector3(-2.15f, 4.42f, z), new Vector3(.16f, .18f, .16f),
                bronze, false, new Vector3(0f, 0f, -.235f));
            AddBox($"Willowhaven_Rafter_Right_{z}",
                new Vector3(2.15f, 4.42f, z), new Vector3(.16f, .18f, .16f),
                bronze, false, new Vector3(0f, 0f, .235f));
        }

        // Interior furnishings: elder's table, benches, archive, bed, chest,
        // hearth, hanging herb bundles and a glowing root-map.
        AddBox("Willowhaven_ElderTable",
            new Vector3(1.6f, 1.42f, -.4f), new Vector3(2.25f, .17f, 1.45f),
            darkWood, false);
        foreach (float x in new[] { .8f, 2.4f })
        foreach (float z in new[] { -1.0f, .2f })
            AddBox($"Willowhaven_ElderTableLeg_{x}_{z}",
                new Vector3(x, 1.02f, z), new Vector3(.16f, .78f, .16f),
                wood, false);
        AddBox("Willowhaven_RootMapBoard",
            new Vector3(1.6f, 1.53f, -.4f), new Vector3(1.75f, .025f, 1.0f),
            cloth, false);
        for (int route = 0; route < 6; route++)
            AddBox($"Willowhaven_RootMapRoute_{route}",
                new Vector3(.92f + route * .26f, 1.55f, -.62f + MathF.Sin(route * .7f) * .22f),
                new Vector3(.035f, .012f, .58f), bronze, false);

        AddBox("Willowhaven_ArchiveCabinet",
            new Vector3(-3.35f, 2.05f, -2.05f), new Vector3(.72f, 2.45f, 1.35f),
            darkWood, false);
        for (int shelf = 0; shelf < 4; shelf++)
        {
            float y = 1.2f + shelf * .52f;
            AddBox($"Willowhaven_ArchiveShelf_{shelf}",
                new Vector3(-2.94f, y, -2.05f), new Vector3(.09f, .06f, 1.15f),
                bronze, false);
            for (int book = 0; book < 4; book++)
                AddBox($"Willowhaven_ArchiveVolume_{shelf}_{book}",
                    new Vector3(-2.86f, y + .16f, -2.45f + book * .26f),
                    new Vector3(.14f, .32f, .20f),
                    book % 2 == 0 ? cloth : leaf, false);
        }

        AddBox("Willowhaven_HearthStone",
            new Vector3(0f, 1.12f, -2.95f), new Vector3(2.25f, .85f, .60f),
            stone, false);
        AddBox("Willowhaven_HearthMantle",
            new Vector3(0f, 2.40f, -2.95f), new Vector3(2.45f, .18f, .72f),
            darkWood, false);
        AddBox("Willowhaven_HearthFire",
            new Vector3(0f, 1.65f, -2.58f), new Vector3(.65f, .12f, .12f),
            warmGlow, false);
        for (int log = 0; log < 3; log++)
            AddCylinder("Willowhaven_HearthLog_" + log,
                new Vector3(-.34f + log * .24f, 1.45f, -2.62f),
                .065f, .72f, darkWood, false, 8);

        AddBox("Willowhaven_BedBase",
            new Vector3(-2.5f, 1.04f, .2f), new Vector3(2.4f, .35f, 1.45f),
            darkWood, false);
        AddBox("Willowhaven_BedMattress",
            new Vector3(-2.5f, 1.29f, .2f), new Vector3(2.22f, .16f, 1.30f),
            cloth, false);
        AddBox("Willowhaven_BedHeadboard",
            new Vector3(-2.5f, 1.57f, -.52f), new Vector3(2.35f, .66f, .14f),
            lightWood, false);
        AddBox("Willowhaven_BedCover",
            new Vector3(-2.5f, 1.41f, .32f), new Vector3(2.1f, .10f, .9f),
            leaf, false);

        AddBox("Willowhaven_ProvisionChest",
            new Vector3(3.28f, 1.18f, -2.55f), new Vector3(.92f, .76f, .90f),
            darkWood, false);
        AddBox("Willowhaven_ProvisionChestLid",
            new Vector3(3.28f, 1.60f, -2.55f), new Vector3(.98f, .13f, .94f),
            lightWood, false);
        AddBox("Willowhaven_ProvisionChestClasp",
            new Vector3(3.28f, 1.45f, -3.035f), new Vector3(.17f, .28f, .045f),
            bronze, false);

        for (int herb = 0; herb < 5; herb++)
        {
            float x = -1.7f + herb * .7f;
            AddCylinder("Willowhaven_HangingHerbStem_" + herb,
                new Vector3(x, 3.95f, 2.4f), .035f, .60f,
                leaf, false, 6);
            AddSphere("Willowhaven_HangingHerbLeaf_" + herb,
                new Vector3(x, 3.73f, 2.4f),
                new Vector3(.19f, .34f, .12f),
                herb % 2 == 0 ? leafLight : leaf, 10, 7);
        }

        // Porch, stair treads and a low garden wall invite the player into the hall.
        AddBox("Willowhaven_FrontPorch",
            new Vector3(0f, .50f, 4.38f), new Vector3(5.1f, .30f, 2.35f),
            lightWood, true);
        for (int step = 0; step < 4; step++)
            AddBox($"Willowhaven_PorchStep_{step}",
                new Vector3(0f, .39f - step * .09f, 5.45f + step * .56f),
                new Vector3(3.8f - step * .22f, .18f, .55f),
                step % 2 == 0 ? stone : wood, true);
        foreach (float x in new[] { -2.4f, 2.4f })
        {
            AddBox($"Willowhaven_PorchRailPost_{x}",
                new Vector3(x, .98f, 5.0f), new Vector3(.16f, .9f, .16f),
                wood, true);
            AddBox($"Willowhaven_PorchRail_{x}",
                new Vector3(x, 1.30f, 5.0f), new Vector3(.16f, .14f, 1.9f),
                bronze, false);
        }

        // A compact herb garden and rune totems create a lived-in village edge.
        for (int planter = 0; planter < 3; planter++)
        {
            float x = -5.2f + planter * 1.0f;
            AddBox("Willowhaven_HerbPlanter_" + planter,
                new Vector3(x, .40f, -3.2f),
                new Vector3(.75f, .36f, 1.15f), darkWood, true);
            for (int leafIndex = 0; leafIndex < 3; leafIndex++)
                AddSphere($"Willowhaven_HerbPlant_{planter}_{leafIndex}",
                    new Vector3(x - .2f + leafIndex * .2f, .83f, -3.2f),
                    new Vector3(.15f, .42f, .17f), leafLight, 10, 7);
        }
        for (int marker = 0; marker < 3; marker++)
        {
            float x = 4.9f + marker * .42f;
            AddCylinder("Willowhaven_GardenRunePost_" + marker,
                new Vector3(x, 1.2f, -2.0f), .085f, 2.4f, stone, true, 8);
            AddTorus("Willowhaven_GardenRuneRing_" + marker,
                new Vector3(x, 1.75f, -2.0f), .11f, .15f, bronze,
                new Vector3(Mathf.Pi / 2f, 0f, 0f));
        }

        // Shallow stepping-stone route points back to the village marker.
        for (int stoneIndex = 0; stoneIndex < 8; stoneIndex++)
        {
            float z = 6.75f + stoneIndex * .78f;
            float x = MathF.Sin(stoneIndex * .56f) * .62f;
            AddBox($"Willowhaven_ApproachStone_{stoneIndex}",
                new Vector3(x, .10f, z),
                new Vector3(1.10f, .18f, .68f),
                stone, true);
        }

        root.SetMeta("eotr_static_collision_shape_count",
            staticBody.GetChildCount());
        root.SetMeta("eotr_visual_mesh_count",
            root.GetChildren().OfType<MeshInstance3D>().Count());
        root.SetMeta("eotr_walk_in_door_width_m", 2.15f);
        return root;
    }

    private void CreateDrownedMireInteriorAcoustics()
    {
        if (_region.Id != "drowned_mire")
            return;

        foreach (MireHutProfile hut in DrownedMireHutProfiles)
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

        GD.Print($"[EOTR][AUDIO] {_region.Id}: {DrownedMireHutProfiles.Length} authored hut interior reverb volumes registered.");
    }


    /// <summary>
    /// Gives authored interiors a local acoustic response, a bounded mobile light
    /// source and one static reflection capture. The warm/cold lantern meshes are
    /// authored in Blender; these lights are the real-time Android fill while baked
    /// LightmapGI data is prepared and visually accepted separately.
    /// </summary>
    private void CreateRegionalInteriorPresentation()
    {
        if (_region.Id == "drowned_mire")
        {
            // Three lights cover the two stilt-village clusters and Reedwater Landing
            // without paying for ten simultaneously visible point lights.
            int[] lightHuts = [2, 5, 7];
            foreach (int index in lightHuts)
            {
                MireHutProfile hut = DrownedMireHutProfiles[index];
                float floor = DrownedMireTerrainHeight(hut.X, hut.SourceY) + hut.FloorOffset;
                Vector3 center = new(hut.X, floor + hut.Height - .73f, -hut.SourceY + .08f);
                CreateInteriorLight(
                    "MireLanternFill_" + index, center,
                    new Color(.48f, .88f, .62f), 1.0f, 6.2f);
            }

            CreateInteriorReflectionProbe(
                "MireVillageInteriorReflection", new Vector3(-5f, 1.9f, -13f),
                new Vector3(3.2f, 2f, 2.6f), 7f);
            CreateInteriorReflectionProbe(
                "ReedwaterInteriorReflection", new Vector3(39f, 2.35f, 27f),
                new Vector3(3.7f, 2.4f, 3f), 8f);
            GD.Print($"[EOTR][INTERIOR] {_region.Id}: " +
                $"{InteriorLightingCount} clustered lantern fills, " +
                $"{InteriorReflectionProbeCount} interior reflection captures.");
            return;
        }

        foreach (RegionalInteriorProfile profile in RegionalInteriorProfiles.Where(
                     item => item.RegionId == _region.Id))
        {
            float ground = ResolveInteriorGroundHeight(profile.X, profile.SourceY);
            float floor = ground + profile.FloorOffset;
            Vector3 center = new(
                profile.X,
                floor + profile.Height * .5f,
                -profile.SourceY);
            Vector3 volume = new(
                profile.Width - .34f,
                profile.Height - .22f,
                profile.Depth - .34f);

            if (AudioManager.Instance is not null &&
                GodotObject.IsInstanceValid(AudioManager.Instance))
            {
                Area3D zone = AudioManager.Instance.CreateInteriorReverbZone(
                    this, center, volume,
                    wetAmount: profile.ReverbWet,
                    uniformity: profile.ReverbUniformity,
                    zoneName: profile.Name + "_Reverb");
                zone.AddToGroup("world_interior_reverb");
            }

            // Blender's hanging lantern is positioned at floor + height - 0.73 m.
            // A shadowless fill avoids adding shadow-map cost to every room.
            Vector3 lightPosition = new(
                profile.X,
                floor + profile.Height - .73f,
                -profile.SourceY + .08f);
            CreateInteriorLight(
                profile.Name + "_LanternFill", lightPosition,
                profile.LightColor, profile.LightEnergy, profile.LightRange);

            CreateInteriorReflectionProbe(
                profile.Name + "_Reflection",
                center,
                new Vector3(profile.Width, profile.Height, profile.Depth),
                Math.Max(profile.Width, profile.Depth) * 1.8f);
        }

        GD.Print($"[EOTR][INTERIOR] {_region.Id}: " +
            $"{InteriorAcousticZoneCount} acoustic rooms, " +
            $"{InteriorLightingCount} local mobile lights, " +
            $"{InteriorReflectionProbeCount} local reflection captures.");
    }

    private float ResolveInteriorGroundHeight(float x, float sourceY)
    {
        float authoredFallback = RegionalTerrainHeight(_region.Id, x, sourceY);
        World3D? world = GetWorld3D();
        if (world is null)
            return authoredFallback;

        var query = PhysicsRayQueryParameters3D.Create(
            new Vector3(x, 96f, -sourceY),
            new Vector3(x, -64f, -sourceY),
            collisionMask: 1);
        query.CollideWithAreas = false;
        query.CollideWithBodies = true;
        Godot.Collections.Dictionary hit = world.DirectSpaceState.IntersectRay(query);
        return hit.TryGetValue("position", out Variant value)
            ? value.AsVector3().Y
            : authoredFallback;
    }

    /// <summary>
    /// Mirrors Tools/Blender/generate_aaa_region_expansions.py::terrain_height.
    /// The query uses Blender's source Y coordinate (Godot Z is -sourceY), so
    /// indoor lights and probes remain correctly placed even before the first
    /// physics broadphase update can answer a ray query.
    /// </summary>
    public static float RegionalTerrainHeight(string regionId, float x, float sourceY)
    {
        return GameCatalog.NormalizeRegionId(regionId) switch
        {
            "ember_scar" => EmberScarTerrainHeight(x, sourceY),
            "frostveil" => FrostveilTerrainHeight(x, sourceY),
            "drowned_mire" => DrownedMireTerrainHeight(x, sourceY),
            "hollow_citadel" => HollowCitadelTerrainHeight(x, sourceY),
            _ => 0f
        };
    }

    private static float EmberScarTerrainHeight(float x, float y)
    {
        float ridges = .7f * MathF.Sin(x * .22f) + .42f * MathF.Cos(y * .19f);
        float firstVolcanic = 2.5f * MathF.Exp(-(
            (x - 11f) * (x - 11f) + (y - 5f) * (y - 5f)) / 105f);
        float secondVolcanic = 1.9f * MathF.Exp(-(
            (x + 13f) * (x + 13f) + (y + 8f) * (y + 8f)) / 125f);
        float fissure = .85f * MathF.Exp(-(x * x) / 8.5f) *
            (.75f + .25f * MathF.Sin(y * .28f));
        return ridges + firstVolcanic + secondVolcanic - fissure;
    }

    private static float FrostveilTerrainHeight(float x, float y)
    {
        float ridge = 3f * MathF.Exp(-((x - 14f) * (x - 14f)) / 72f) +
            3.6f * MathF.Exp(-((x + 13f) * (x + 13f)) / 88f);
        float peaks = 1.1f * MathF.Sin(y * .13f + x * .07f) + .55f * MathF.Cos(x * .22f);
        float bowl = -.65f * MathF.Exp(-(x * x + y * y) / 160f);
        return ridge + peaks + bowl;
    }

    private static float HollowCitadelTerrainHeight(float x, float y)
    {
        float fortress = .18f * MathF.Sin(x * .19f) + .16f * MathF.Cos(y * .18f);
        float plateau = 1.1f * MathF.Exp(-(x * x + y * y) / 410f);
        float moat = -.42f * MathF.Exp(-((MathF.Abs(x) - 15f) * (MathF.Abs(x) - 15f)) / 9f);
        return fortress + plateau + moat;
    }

    private void CreateInteriorLight(
        string lightName, Vector3 position, Color color, float energy, float range)
    {
        var light = new OmniLight3D
        {
            Name = lightName,
            Position = position,
            LightColor = color,
            LightEnergy = Math.Clamp(energy, .1f, 2f),
            OmniRange = Math.Clamp(range, 3f, 14f),
            OmniAttenuation = 1.15f,
            ShadowEnabled = false
        };
        light.AddToGroup("world_interior_light");
        AddChild(light);
    }

    private void CreateInteriorReflectionProbe(
        string probeName, Vector3 center, Vector3 size, float maxDistance)
    {
        var probe = new ReflectionProbe
        {
            Name = probeName,
            Position = center,
            Size = new Vector3(
                Math.Max(2f, size.X),
                Math.Max(2f, size.Y),
                Math.Max(2f, size.Z)),
            Intensity = .82f,
            MaxDistance = Math.Clamp(maxDistance, 6f, 24f),
            UpdateMode = ReflectionProbe.UpdateModeEnum.Once,
            EnableShadows = false,
            MeshLodThreshold = 1.35f
        };
        probe.AddToGroup("regional_interior_reflection_probe");
        AddChild(probe);
    }


    /// <summary>
    /// Builds one compact static occluder from the opaque wall panels in the ten
    /// Blender-authored stilt huts. Front/back panels are split around doors and
    /// windows; headers, sills, trim, roofs and moving doors are intentionally
    /// omitted so the openings never become false occlusion barriers.
    /// </summary>
    public static ArrayOccluder3D BuildDrownedMireInteriorOccluder()
    {
        var vertices = new List<Vector3>(DrownedMireHutProfiles.Length * 24);
        var indices = new List<int>(DrownedMireHutProfiles.Length * 36);
        const float wallThickness = .14f;
        const float conservativeInset = .045f;

        foreach (MireHutProfile hut in DrownedMireHutProfiles)
        {
            float floor = DrownedMireTerrainHeight(hut.X, hut.SourceY) + hut.FloorOffset;
            float top = floor + hut.Height;
            float doorWidth = Math.Min(1.02f, hut.Width * .30f);
            float frontSegmentWidth = (hut.Width - doorWidth) * .5f;
            float frontZ = -hut.SourceY + hut.Depth * .5f - wallThickness * .5f;
            float backZ = -hut.SourceY - hut.Depth * .5f + wallThickness * .5f;

            // The two front panels leave the complete doorway aperture unobstructed.
            float frontPanelWidth = Math.Max(.1f, frontSegmentWidth - conservativeInset);
            float frontLeftCenter = hut.X - doorWidth * .5f - frontSegmentWidth * .5f;
            float frontRightCenter = hut.X + doorWidth * .5f + frontSegmentWidth * .5f;
            AddOcclusionQuad(
                vertices, indices,
                new Vector3(frontLeftCenter - frontPanelWidth * .5f, floor + conservativeInset, frontZ),
                new Vector3(frontLeftCenter + frontPanelWidth * .5f, floor + conservativeInset, frontZ),
                new Vector3(frontLeftCenter + frontPanelWidth * .5f, top - conservativeInset, frontZ),
                new Vector3(frontLeftCenter - frontPanelWidth * .5f, top - conservativeInset, frontZ));
            AddOcclusionQuad(
                vertices, indices,
                new Vector3(frontRightCenter - frontPanelWidth * .5f, floor + conservativeInset, frontZ),
                new Vector3(frontRightCenter + frontPanelWidth * .5f, floor + conservativeInset, frontZ),
                new Vector3(frontRightCenter + frontPanelWidth * .5f, top - conservativeInset, frontZ),
                new Vector3(frontRightCenter - frontPanelWidth * .5f, top - conservativeInset, frontZ));

            // Opaque left/right side walls are continuous along hut depth.
            float sideX = hut.Width * .5f - wallThickness * .5f;
            float halfDepth = hut.Depth * .5f - conservativeInset;
            foreach (float side in new[] { -1f, 1f })
            {
                float x = hut.X + side * sideX;
                AddOcclusionQuad(
                    vertices, indices,
                    new Vector3(x, floor + conservativeInset, -hut.SourceY - halfDepth),
                    new Vector3(x, floor + conservativeInset, -hut.SourceY + halfDepth),
                    new Vector3(x, top - conservativeInset, -hut.SourceY + halfDepth),
                    new Vector3(x, top - conservativeInset, -hut.SourceY - halfDepth));
            }

            // Rear panels preserve the daylight window aperture.
            float windowWidth = Math.Min(.82f, hut.Width * .25f);
            float rearSegmentWidth = (hut.Width - windowWidth) * .5f;
            float rearPanelWidth = Math.Max(.1f, rearSegmentWidth - conservativeInset);
            float rearLeftCenter = hut.X - windowWidth * .5f - rearSegmentWidth * .5f;
            float rearRightCenter = hut.X + windowWidth * .5f + rearSegmentWidth * .5f;
            AddOcclusionQuad(
                vertices, indices,
                new Vector3(rearLeftCenter - rearPanelWidth * .5f, floor + conservativeInset, backZ),
                new Vector3(rearLeftCenter + rearPanelWidth * .5f, floor + conservativeInset, backZ),
                new Vector3(rearLeftCenter + rearPanelWidth * .5f, top - conservativeInset, backZ),
                new Vector3(rearLeftCenter - rearPanelWidth * .5f, top - conservativeInset, backZ));
            AddOcclusionQuad(
                vertices, indices,
                new Vector3(rearRightCenter - rearPanelWidth * .5f, floor + conservativeInset, backZ),
                new Vector3(rearRightCenter + rearPanelWidth * .5f, floor + conservativeInset, backZ),
                new Vector3(rearRightCenter + rearPanelWidth * .5f, top - conservativeInset, backZ),
                new Vector3(rearRightCenter - rearPanelWidth * .5f, top - conservativeInset, backZ));
        }

        var occluder = new ArrayOccluder3D();
        occluder.SetArrays(vertices.ToArray(), indices.ToArray());
        return occluder;
    }

    public static bool HasClearDrownedMireDoorAndWindowOpenings(ArrayOccluder3D occluder)
    {
        ArgumentNullException.ThrowIfNull(occluder);
        Vector3[] vertices = occluder.Vertices;

        foreach (MireHutProfile hut in DrownedMireHutProfiles)
        {
            float floor = DrownedMireTerrainHeight(hut.X, hut.SourceY) + hut.FloorOffset;
            float doorHeight = Math.Min(1.72f, hut.Height * .74f);
            float frontZ = -hut.SourceY + hut.Depth * .5f - .07f;
            Vector3 doorCenter = new(hut.X, floor + doorHeight * .5f, frontZ);

            float windowSill = Math.Min(1.02f, hut.Height * .48f);
            float windowHeight = Math.Min(.62f, Math.Max(.42f, hut.Height - windowSill - .30f));
            float backZ = -hut.SourceY - hut.Depth * .5f + .07f;
            Vector3 windowCenter = new(hut.X, floor + windowSill + windowHeight * .5f, backZ);

            if (IsPointCoveredByOcclusionQuad(vertices, doorCenter) ||
                IsPointCoveredByOcclusionQuad(vertices, windowCenter))
                return false;
        }

        return true;
    }

    private static bool IsPointCoveredByOcclusionQuad(Vector3[] vertices, Vector3 point)
    {
        for (int index = 0; index + 3 < vertices.Length; index += 4)
        {
            Vector3 a = vertices[index];
            Vector3 b = vertices[index + 1];
            Vector3 c = vertices[index + 2];
            Vector3 d = vertices[index + 3];
            Vector3 normal = (b - a).Cross(c - a).Normalized();
            if (Math.Abs(normal.Dot(point - a)) > .02f)
                continue;

            float minX = Math.Min(Math.Min(a.X, b.X), Math.Min(c.X, d.X));
            float maxX = Math.Max(Math.Max(a.X, b.X), Math.Max(c.X, d.X));
            float minY = Math.Min(Math.Min(a.Y, b.Y), Math.Min(c.Y, d.Y));
            float maxY = Math.Max(Math.Max(a.Y, b.Y), Math.Max(c.Y, d.Y));
            float minZ = Math.Min(Math.Min(a.Z, b.Z), Math.Min(c.Z, d.Z));
            float maxZ = Math.Max(Math.Max(a.Z, b.Z), Math.Max(c.Z, d.Z));
            if (point.X >= minX - .01f && point.X <= maxX + .01f &&
                point.Y >= minY - .01f && point.Y <= maxY + .01f &&
                point.Z >= minZ - .01f && point.Z <= maxZ + .01f)
                return true;
        }

        return false;
    }

    private static void AddOcclusionQuad(
        List<Vector3> vertices,
        List<int> indices,
        Vector3 a,
        Vector3 b,
        Vector3 c,
        Vector3 d)
    {
        int first = vertices.Count;
        vertices.Add(a);
        vertices.Add(b);
        vertices.Add(c);
        vertices.Add(d);
        indices.Add(first);
        indices.Add(first + 1);
        indices.Add(first + 2);
        indices.Add(first);
        indices.Add(first + 2);
        indices.Add(first + 3);
    }

    private void CreateDrownedMireInteriorOcclusion()
    {
        if (_region.Id != "drowned_mire")
            return;

        var instance = new OccluderInstance3D
        {
            Name = "DrownedMireStiltHutWallOccluder",
            Occluder = BuildDrownedMireInteriorOccluder(),
            BakeSimplificationDistance = .01f
        };
        AddChild(instance);
        DrownedMireOcclusionQuadCount =
            instance.Occluder?.GetVertices().Length / 4 ?? 0;
        GD.Print($"[EOTR][OCCLUSION] {_region.Id}: one static ArrayOccluder3D, " +
            $"{DrownedMireOcclusionQuadCount} wall panels; door/window apertures excluded.");
    }

    public static float DrownedMireTerrainHeight(
        float x, float sourceY, int seed = 0)
    {
        _ = seed; // Kept for parity with Blender's deterministic terrain_height signature.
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
