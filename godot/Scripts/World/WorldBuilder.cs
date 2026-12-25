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
    private const string WillowhavenInteriorScenePath =
        "res://art/verdant_reach/EOTR_VerdantReach_WillowhavenElderHall.fbx";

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
            11.6f, 8.8f, 6.25f, .62f, .9f, new Color(.48f, .28f, .91f), 1.4f, 14f),
        new("verdant_reach", "EOTR_RootboundCavernInterior", -8f, -16f, .34f,
            9.2f, 7.2f, 5.2f, .38f, .78f, new Color(.37f, .78f, .42f), 1.18f, 9f),
        new("verdant_reach", "EOTR_FallenWatchtowerInterior", 8f, -16f, .18f,
            6.5f, 6.5f, 6f, .30f, .72f, new Color(.52f, .71f, .40f), .98f, 8f),
        new("ember_scar", "EOTR_AshenForgeInterior", 6f, -3f, .62f,
            8.4f, 7.2f, 4.8f, .42f, .82f, new Color(1f, .35f, .12f), 1.42f, 11f),
        new("frostveil", "EOTR_BlueglassCavernInterior", -8f, -15f, .50f,
            9.5f, 7.6f, 4.2f, .30f, .76f, new Color(.44f, .78f, 1f), 1.16f, 10f),
        new("drowned_mire", "EOTR_SunkenFerryInterior", -40f, -36f, 1.10f,
            9.6f, 6.2f, 4.0f, .42f, .85f, new Color(.25f, .78f, .62f), 1.12f, 10f),
        new("drowned_mire", "EOTR_DrownedChapelInterior", 8f, -16f, .42f,
            10f, 8f, 4.5f, .50f, .90f, new Color(.32f, .78f, .67f), 1.18f, 11f),
        new("hollow_citadel", "EOTR_AshenArchiveInterior", -7f, -14f, .46f,
            8.4f, 7.2f, 4.6f, .48f, .84f, new Color(.67f, .47f, .89f), 1.10f, 10f),
        new("hollow_citadel", "EOTR_VoidVaultInterior", 7f, -14f, .46f,
            8.4f, 7.4f, 4.8f, .62f, .90f, new Color(.62f, .27f, .97f), 1.36f, 12f)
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
    public int InteriorTreasureCacheCount =>
        FindDescendants<WorldInteractable>(this).Count(cache =>
            cache.Kind == WorldInteractable.InteractableKind.Chest &&
            cache.IsInGroup("world_interior_treasure_cache"));
    public int InteriorNavigationAnchorCount =>
        _navigationBuilder?.InteriorNavigationAnchorCount ?? 0;
    public int ConnectedInteriorNavigationAnchorCount =>
        _navigationBuilder?.ConnectedInteriorNavigationAnchorCount ?? 0;
    public bool AllInteriorFloorsAreNavigable =>
        _navigationBuilder?.AllInteriorFloorsAreNavigable ?? false;
    public int InteriorLightingCount => GetChildren().OfType<OmniLight3D>()
        .Count(light => light.IsInGroup("world_interior_light"));
    public int InteriorAcousticZoneCount => GetChildren().OfType<Area3D>()
        .Count(zone => zone.IsInGroup("world_interior_reverb"));

    public static int GetRegionalInteriorProfileCount(string regionId)
    {
        string normalized = GameCatalog.NormalizeRegionId(regionId);
        return normalized == "drowned_mire"
            ? DrownedMireHutProfiles.Length +
                RegionalInteriorProfiles.Count(profile => profile.RegionId == normalized)
            : RegionalInteriorProfiles.Count(profile => profile.RegionId == normalized);
    }

    public static int GetRegionalInteriorTreasureCacheCount(string regionId) =>
        RegionalInteriorProfiles.Count(profile =>
            profile.RegionId == GameCatalog.NormalizeRegionId(regionId));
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
        if (!TryAttachWillowhavenElderHall(artRoot, out string willowhavenFailure))
        {
            artRoot.QueueFree();
            Fail(willowhavenFailure);
            return;
        }

        if (!TryAttachRegionalInteriorAssets(artRoot, out string regionalInteriorFailure))
        {
            artRoot.QueueFree();
            Fail(regionalInteriorFailure);
            return;
        }

        CreateRegionalInteriorTreasureCaches(artRoot);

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
    private bool TryAttachWillowhavenElderHall(Node3D regionRoot, out string failure)
    {
        failure = "";
        if (_region.Id != "verdant_reach")
            return true;

        if (!ResourceLoader.Exists(WillowhavenInteriorScenePath, "PackedScene"))
        {
            failure = "The Blender-authored Willowhaven Elder Hall FBX is missing or has not been imported.";
            return false;
        }

        PackedScene? packed = GD.Load<PackedScene>(WillowhavenInteriorScenePath);
        if (packed is null)
        {
            failure = "The Willowhaven Elder Hall FBX did not import as a PackedScene.";
            return false;
        }

        Node? instance = packed.Instantiate();
        if (instance is not Node3D hall)
        {
            instance?.QueueFree();
            failure = "The Willowhaven Elder Hall FBX must expose a Node3D scene root.";
            return false;
        }

        hall.Name = "WillowhavenElderHall";
        hall.AddToGroup("region_interior");
        regionRoot.AddChild(hall);

        MeshInstance3D[] meshes = FindDescendants<MeshInstance3D>(hall)
            .Where(mesh => mesh.Mesh is not null)
            .ToArray();
        int surfaceCount = meshes.Sum(mesh => mesh.Mesh!.GetSurfaceCount());
        int staticBodies = FindDescendants<StaticBody3D>(hall).Count();
        int collisionShapes = FindDescendants<CollisionShape3D>(hall)
            .Count(shape => shape.Shape is not null && !shape.Disabled);
        bool collisionWasBuiltByImporter =
            hall.HasMeta("eotr_willowhaven_interior_collision_count") &&
            hall.GetMeta("eotr_willowhaven_interior_collision_count").AsInt32() >= 1;

        if (meshes.Length == 0 || surfaceCount < 8 || staticBodies < 1 ||
            collisionShapes < 1 || !collisionWasBuiltByImporter)
        {
            hall.QueueFree();
            failure = "Willowhaven Elder Hall failed imported geometry/PBR/static-collision acceptance: " +
                $"meshes={meshes.Length}, surfaces={surfaceCount}, staticBodies={staticBodies}, " +
                $"collisionShapes={collisionShapes}, importedCollision={collisionWasBuiltByImporter}.";
            return false;
        }

        hall.SetMeta("eotr_region_interior", "willowhaven_elder_hall");
        GD.Print(
            $"[EOTR][INTERIOR] Willowhaven Elder Hall imported from Blender FBX: " +
            $"{meshes.Length} visible mesh(es), {surfaceCount} PBR surface(s), " +
            $"{staticBodies} static body/bodies and {collisionShapes} collision shape(s).");
        return true;
    }

    private static string RegionalInteriorAssetPath(RegionalInteriorProfile profile)
    {
        string shortName = profile.RegionId switch
        {
            "ember_scar" => "EmberScar",
            "frostveil" => "Frostveil",
            "hollow_citadel" => "HollowCitadel",
            "verdant_reach" => "VerdantReach",
            "drowned_mire" => "DrownedMire",
            _ => throw new ArgumentOutOfRangeException(
                nameof(profile), profile.RegionId, "This region uses a dedicated interior asset path.")
        };

        string interiorName = profile.Name.StartsWith("EOTR_", StringComparison.Ordinal)
            ? profile.Name["EOTR_".Length..]
            : profile.Name;
        return $"res://art/regions_aaa/{profile.RegionId}/EOTR_{shortName}_AAA_{interiorName}.fbx";
    }

    private bool TryAttachRegionalInteriorAssets(Node3D regionRoot, out string failure)
    {
        failure = "";
        // Willowhaven Elder Hall is the pre-existing preserved interior and
        // is attached by TryAttachWillowhavenElderHall above. Only the fifteen
        // additive AAA interior FBXs use the RegionsAAA import path here.
        RegionalInteriorProfile[] requiredProfiles = RegionalInteriorProfiles
            .Where(profile => profile.RegionId == _region.Id &&
                profile.Name != "EOTR_WillowhavenElderHall")
            .ToArray();

        foreach (RegionalInteriorProfile profile in requiredProfiles)
        {
            string resourcePath = RegionalInteriorAssetPath(profile);
            if (!ResourceLoader.Exists(resourcePath, "PackedScene"))
            {
                failure = $"Required furnished interior FBX is missing or has not been imported: {resourcePath}.";
                return false;
            }

            PackedScene? packed = GD.Load<PackedScene>(resourcePath);
            if (packed is null)
            {
                failure = $"Required furnished interior failed to import as a PackedScene: {resourcePath}.";
                return false;
            }

            Node? instance = packed.Instantiate();
            if (instance is not Node3D interior)
            {
                instance?.QueueFree();
                failure = $"Regional interior must expose a Node3D root: {resourcePath}.";
                return false;
            }

            interior.Name = profile.Name;
            interior.AddToGroup("region_interior");
            regionRoot.AddChild(interior);

            MeshInstance3D[] meshes = FindDescendants<MeshInstance3D>(interior)
                .Where(mesh => mesh.Mesh is not null)
                .ToArray();
            int surfaceCount = meshes.Sum(mesh => mesh.Mesh!.GetSurfaceCount());
            int staticBodies = FindDescendants<StaticBody3D>(interior).Count(body =>
                body.IsInGroup("world_interior_collision"));
            int collisionShapes = FindDescendants<CollisionShape3D>(interior)
                .Count(shape => shape.Shape is not null && !shape.Disabled);
            bool importedCollision = interior.HasMeta("eotr_regional_interior_collision_count") &&
                interior.GetMeta("eotr_regional_interior_collision_count").AsInt32() == 1;

            if (meshes.Length == 0 || surfaceCount < 8 ||
                staticBodies != 1 || collisionShapes != 1 || !importedCollision)
            {
                interior.QueueFree();
                failure = $"Furnished interior failed visible-geometry/static-collision acceptance: " +
                    $"{profile.Name}; meshes={meshes.Length}, surfaces={surfaceCount}, " +
                    $"staticBodies={staticBodies}, collisionShapes={collisionShapes}, importedCollision={importedCollision}.";
                return false;
            }

            interior.SetMeta("eotr_regional_interior_id", profile.Name);
            GD.Print(
                $"[EOTR][INTERIOR] {profile.Name} imported as a walk-in furnished interior: " +
                $"{meshes.Length} visible mesh(es), {surfaceCount} PBR surface(s), " +
                "one static architecture collider.");
        }

        GD.Print(
            $"[EOTR][INTERIOR] {_region.Id}: attached {requiredProfiles.Length} additive furnished interior(s).");
        return true;
    }

    /// <summary>
    /// Every walk-in building, cave and dungeon receives one stable-ID treasure
    /// cache. It uses the existing transactional inventory, persistent-world and
    /// save-slot systems and is part of static collision navigation baking.
    /// </summary>
    private void CreateRegionalInteriorTreasureCaches(Node3D artRoot)
    {
        RegionalInteriorProfile[] profiles = RegionalInteriorProfiles
            .Where(profile => profile.RegionId == _region.Id)
            .ToArray();

        foreach (RegionalInteriorProfile profile in profiles)
        {
            float floor = RegionalTerrainHeight(profile.RegionId, profile.X, profile.SourceY) +
                profile.FloorOffset;
            string roomToken = profile.Name.Replace("EOTR_", "", StringComparison.Ordinal)
                .ToLowerInvariant();
            string stableId = $"cache.interior.{profile.RegionId}.{roomToken}";

            string rewardItem = profile.RegionId switch
            {
                "verdant_reach" => "item.healing_herb",
                "ember_scar" => "item.ember_core",
                "frostveil" => "item.frost_essence",
                "drowned_mire" => "item.rift_shard",
                _ => "item.rift_shard"
            };
            int rewardQuantity = profile.RegionId switch
            {
                "verdant_reach" => 3,
                "ember_scar" => 2,
                "frostveil" => 2,
                "drowned_mire" => 3,
                _ => 3
            };
            int regionTier = Math.Max(0, Array.FindIndex(
                GameCatalog.Regions.ToArray(), region => region.Id == profile.RegionId));
            string bonusItem = profile.Name.Contains("VoidVault", StringComparison.Ordinal)
                ? "item.ancient_key"
                : "";
            int bonusQuantity = string.IsNullOrWhiteSpace(bonusItem) ? 0 : 1;

            var cache = new WorldInteractable
            {
                Name = "InteriorTreasureCache_" + roomToken,
                Kind = WorldInteractable.InteractableKind.Chest,
                Position = new Vector3(
                    profile.X + profile.Width * .29f,
                    floor,
                    -profile.SourceY - profile.Depth * .20f),
                CollisionMask = 0,
                HealingReward = 0f,
                EnergyReward = 0f
            };
            cache.ConfigureTreasureCache(
                stableId,
                rewardItem,
                rewardQuantity,
                55 + regionTier * 25,
                bonusItem,
                bonusQuantity);
            cache.AddToGroup("world_interior_treasure_cache");
            cache.SetMeta("eotr_interior_id", profile.Name);
            cache.AddChild(new CollisionShape3D
            {
                Name = "TreasureInteractionAndWorldCollision",
                Position = new Vector3(0f, .58f, 0f),
                Shape = new BoxShape3D { Size = new Vector3(1.55f, 1.3f, 1.25f) }
            });

            Color woodColor;
            Color metalColor;
            switch (profile.RegionId)
            {
                case "verdant_reach":
                    woodColor = new Color(.24f, .115f, .047f);
                    metalColor = new Color(.62f, .40f, .16f);
                    break;
                case "ember_scar":
                    woodColor = new Color(.19f, .073f, .036f);
                    metalColor = new Color(.69f, .27f, .10f);
                    break;
                case "frostveil":
                    woodColor = new Color(.16f, .25f, .32f);
                    metalColor = new Color(.66f, .78f, .88f);
                    break;
                case "drowned_mire":
                    woodColor = new Color(.09f, .17f, .13f);
                    metalColor = new Color(.37f, .58f, .45f);
                    break;
                default:
                    woodColor = new Color(.13f, .075f, .17f);
                    metalColor = new Color(.60f, .43f, .76f);
                    break;
            }

            var wood = new StandardMaterial3D
            {
                AlbedoColor = woodColor,
                Metallic = .06f,
                Roughness = .78f
            };
            var iron = new StandardMaterial3D
            {
                AlbedoColor = metalColor,
                Metallic = .86f,
                Roughness = .29f
            };
            var sigil = new StandardMaterial3D
            {
                AlbedoColor = profile.LightColor,
                Metallic = .22f,
                Roughness = .21f,
                EmissionEnabled = true,
                Emission = profile.LightColor,
                EmissionEnergyMultiplier = 1.7f
            };

            AddInteriorCacheBox(cache, "ChestStonePlinth",
                new Vector3(1.47f, .12f, 1.06f), new Vector3(0f, .08f, 0f), iron);
            AddInteriorCacheBox(cache, "ChestTimberBody",
                new Vector3(1.28f, .58f, .87f), new Vector3(0f, .42f, 0f), wood);
            AddInteriorCacheBox(cache, "ChestFrontLowerBand",
                new Vector3(1.33f, .085f, .07f), new Vector3(0f, .24f, .47f), iron);
            AddInteriorCacheBox(cache, "ChestFrontUpperBand",
                new Vector3(1.33f, .075f, .07f), new Vector3(0f, .60f, .47f), iron);
            AddInteriorCacheBox(cache, "ChestLeftCornerIron",
                new Vector3(.085f, .68f, .93f), new Vector3(-.60f, .43f, 0f), iron);
            AddInteriorCacheBox(cache, "ChestRightCornerIron",
                new Vector3(.085f, .68f, .93f), new Vector3(.60f, .43f, 0f), iron);

            var lid = new Node3D
            {
                Name = "ChestLid",
                Position = new Vector3(0f, .69f, -.40f)
            };
            cache.AddChild(lid);
            AddInteriorCacheBox(lid, "ChestLidTimber",
                new Vector3(1.34f, .25f, .94f), new Vector3(0f, .12f, .40f), wood);
            AddInteriorCacheBox(lid, "ChestLidFrontIron",
                new Vector3(1.36f, .065f, .075f), new Vector3(0f, .06f, .84f), iron);
            AddInteriorCacheBox(lid, "ChestLidLeftIron",
                new Vector3(.075f, .06f, .92f), new Vector3(-.62f, .06f, .40f), iron);
            AddInteriorCacheBox(lid, "ChestLidRightIron",
                new Vector3(.075f, .06f, .92f), new Vector3(.62f, .06f, .40f), iron);
            AddInteriorCacheBox(cache, "ChestFrontLatch",
                new Vector3(.18f, .30f, .08f), new Vector3(0f, .57f, .51f), iron);
            AddInteriorCacheBox(cache, "ChestRiftSigil",
                new Vector3(.12f, .12f, .07f), new Vector3(0f, .63f, .56f), sigil);

            for (int rivet = 0; rivet < 4; rivet++)
            {
                float side = rivet % 2 == 0 ? -1f : 1f;
                float height = rivet < 2 ? .31f : .55f;
                AddInteriorCacheBox(cache, "ChestRivet_" + rivet,
                    new Vector3(.07f, .07f, .045f),
                    new Vector3(side * .52f, height, .515f), sigil);
            }

            // The static cache is parented to the imported art root so the regional
            // Recast bake sees its collision shape as a real obstacle.
            artRoot.AddChild(cache);
            GD.Print($"[EOTR][INTERIOR] Added persistent, region-themed cache '{stableId}' to {profile.Name}.");
        }

        GD.Print($"[EOTR][INTERIOR] {_region.Id}: {profiles.Length} interactive treasure caches composed.");
    }

    private static void AddInteriorCacheBox(
        Node parent, string name, Vector3 size, Vector3 position, Material material)
    {
        parent.AddChild(new MeshInstance3D
        {
            Name = name,
            Mesh = new BoxMesh { Size = size },
            Position = position,
            MaterialOverride = material,
            CastShadow = GeometryInstance3D.ShadowCastingSetting.On
        });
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

            // The Sunken Ferry and Drowned Chapel are full walk-in authored
            // interiors, separate from the ten stilt-hut acoustic trigger volumes.
            foreach (RegionalInteriorProfile profile in RegionalInteriorProfiles.Where(
                         item => item.RegionId == "drowned_mire"))
            {
                float ground = ResolveInteriorGroundHeight(profile.X, profile.SourceY);
                float floor = ground + profile.FloorOffset;
                Vector3 center = new(profile.X, floor + profile.Height * .5f, -profile.SourceY);
                if (AudioManager.Instance is not null &&
                    GodotObject.IsInstanceValid(AudioManager.Instance))
                {
                    Area3D zone = AudioManager.Instance.CreateInteriorReverbZone(
                        this, center,
                        new Vector3(profile.Width - .34f, profile.Height - .22f, profile.Depth - .34f),
                        profile.ReverbWet, profile.ReverbUniformity, profile.Name + "_Reverb");
                    zone.AddToGroup("world_interior_reverb");
                }

                Vector3 lamp = new(
                    profile.X, floor + profile.Height - .73f, -profile.SourceY + .08f);
                CreateInteriorLight(
                    profile.Name + "_LanternFill", lamp,
                    profile.LightColor, profile.LightEnergy, profile.LightRange);
                CreateInteriorReflectionProbe(
                    profile.Name + "_Reflection", center,
                    new Vector3(profile.Width, profile.Height, profile.Depth),
                    Math.Max(profile.Width, profile.Depth) * 1.8f);
            }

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
            "verdant_reach" => VerdantReachTerrainHeight(x, sourceY),
            "ember_scar" => EmberScarTerrainHeight(x, sourceY),
            "frostveil" => FrostveilTerrainHeight(x, sourceY),
            "drowned_mire" => DrownedMireTerrainHeight(x, sourceY),
            "hollow_citadel" => HollowCitadelTerrainHeight(x, sourceY),
            _ => 0f
        };
    }

    private static float VerdantReachTerrainHeight(float x, float y)
    {
        float height = MathF.Sin(x * .31f) * .22f +
            MathF.Cos(y * .27f) * .18f +
            MathF.Sin((x + y) * .18f) * .11f;
        float corridor = Math.Max(0f, 1f - MathF.Abs(x) / 3.6f) * .65f;
        return height * (1f - corridor);
    }

    /// <summary>
    /// Interior residents are authored at a profile's world X/Z anchor. Resolve
    /// their standing height from the same Blender-matched terrain and floor
    /// offset used by the imported walk-in interior, rather than ray-hitting a
    /// table, roof beam, prop or upper ledge in the joined architectural mesh.
    /// </summary>
    /// <summary>
    /// Returns one walkable floor sample just inside the main doorway of every
    /// authored room in this region. RegionalNavigationBuilder uses these samples
    /// as a hard readiness gate, so a visually imported cave or building cannot
    /// pass region loading unless its actual floor joined the baked Recast mesh.
    /// Includes the preserved Willowhaven Elder Hall and all fifteen additive
    /// interior/cave/dungeon kits.
    /// </summary>
    public static Vector3[] GetRegionalInteriorNavigationAnchors(string regionId)
    {
        string normalized = GameCatalog.NormalizeRegionId(regionId);
        return RegionalInteriorProfiles
            .Where(profile => profile.RegionId == normalized)
            .Select(profile =>
            {
                float floor = RegionalTerrainHeight(
                    profile.RegionId, profile.X, profile.SourceY) + profile.FloorOffset;
                return new Vector3(
                    profile.X,
                    floor + .14f,
                    -profile.SourceY + profile.Depth * .25f);
            })
            .ToArray();
    }

    public static bool TryResolveInteriorSpawnPosition(
        string regionId, Vector3 requested, out Vector3 resolved)
    {
        string normalized = GameCatalog.NormalizeRegionId(regionId);
        foreach (RegionalInteriorProfile profile in RegionalInteriorProfiles)
        {
            if (profile.RegionId != normalized ||
                !Mathf.IsEqualApprox(profile.X, requested.X) ||
                !Mathf.IsEqualApprox(-profile.SourceY, requested.Z))
                continue;

            float floor = RegionalTerrainHeight(
                profile.RegionId, profile.X, profile.SourceY) + profile.FloorOffset;
            resolved = new Vector3(requested.X, floor + .12f, requested.Z);
            return true;
        }

        resolved = requested;
        return false;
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
