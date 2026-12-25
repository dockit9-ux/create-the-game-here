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
    private bool _campaignChoiceEventBound;
    private RegionDefinition _region = null!;
    private Node3D? _originalArtRoot;
    private RegionalNavigationBuilder? _navigationBuilder;

    public bool EnvironmentReady { get; private set; }
    public int MobileReflectionProbeCount => FindDescendants<ReflectionProbe>(this).Count();
    public int DrownedMireOcclusionQuadCount { get; private set; }
    public int RegionalLandmarkOcclusionQuadCount { get; private set; }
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

    public override void _ExitTree()
    {
        if (_campaignChoiceEventBound &&
            QuestService.Instance is not null &&
            GodotObject.IsInstanceValid(QuestService.Instance))
        {
            QuestService.Instance.StoryChoiceRecorded -= OnCampaignStoryChoiceRecorded;
            _campaignChoiceEventBound = false;
        }
    }

    /// <summary>
    /// Detaches all region-local navigation surfaces before the owner queues the
    /// imported LOD/collision hierarchy for deletion. This is required both for
    /// successful region swaps and for rejected candidate regions.
    /// </summary>
    public bool PrepareForUnload()
    {
        EnvironmentReady = false;
        SetProcess(false);
        SetPhysicsProcess(false);
        bool allNavigationSurfacesDetached = true;
        foreach (RegionalNavigationBuilder builder in FindDescendants<RegionalNavigationBuilder>(this))
        {
            if (!GodotObject.IsInstanceValid(builder))
                continue;
            allNavigationSurfacesDetached &= builder.PrepareForRelease();
        }

        // The imported FBX art root owns every original LOD mesh and terrain
        // collision node. NavigationServer and Jolt references have been
        // detached above, so dispose the complete owned subtree exactly once.
        // QueueFree on each nested FBX child before deleting its parents caused
        // orphaned LOD0/1/2 meshes and terrain collision nodes in headless and
        // rapid region-unload tests. Match OriginalActorVisual ownership:
        // detach the topmost imported root, then synchronously free that root.
        Node3D? importedRoot = _originalArtRoot;
        _originalArtRoot = null;
        if (importedRoot is not null && GodotObject.IsInstanceValid(importedRoot))
            allNavigationSurfacesDetached &= ReleaseImportedArtHierarchy(importedRoot, this);
        return allNavigationSurfacesDetached;
    }

    /// <summary>
    /// Called when the entire region owner is leaving the SceneTree. Detach
    /// NavigationServer references and disable Jolt collision now, but leave
    /// imported art parent-owned so Godot releases it with the region subtree.
    /// Descendant RemoveChild/Free calls are unsafe from the parent's _ExitTree.
    /// </summary>
    public bool PrepareForTreeExit()
    {
        EnvironmentReady = false;
        SetProcess(false);
        SetPhysicsProcess(false);

        bool allNavigationSurfacesDetached = true;
        foreach (RegionalNavigationBuilder builder in FindDescendants<RegionalNavigationBuilder>(this))
        {
            if (!GodotObject.IsInstanceValid(builder))
                continue;
            allNavigationSurfacesDetached &= builder.PrepareForRelease();
        }

        Node3D? importedRoot = _originalArtRoot;
        _originalArtRoot = null;
        if (importedRoot is not null && GodotObject.IsInstanceValid(importedRoot))
        {
            foreach (CollisionObject3D collision in FindDescendants<CollisionObject3D>(importedRoot))
            {
                if (!GodotObject.IsInstanceValid(collision))
                    continue;
                collision.CollisionLayer = 0;
                collision.CollisionMask = 0;
            }

            allNavigationSurfacesDetached &=
                ReleaseImportedArtHierarchy(importedRoot, this);
        }

        return allNavigationSurfacesDetached;
    }

    private void OnCampaignStoryChoiceRecorded(string choiceId, string optionId)
    {
        CampaignChapterDefinition? chapter = CampaignChapterJournal.Chapters.FirstOrDefault(item =>
            item.RegionId == _region.Id);
        if (chapter is null || chapter.StoryChoiceId != choiceId ||
            !EnvironmentReady || !IsInsideTree())
            return;

        if (!CampaignChoiceWorldConsequenceComposer.TryApply(
            this, _region.Id, out bool applied, out string failure))
        {
            GD.PushWarning("[EOTR][CAMPAIGN_WORLD] " + failure);
            return;
        }

        if (applied)
            GD.Print($"[EOTR][CAMPAIGN_WORLD] {_region.Id} changed immediately after choice '{choiceId}' -> '{optionId}'.");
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

        int validatedArtLeaves = ValidateImportedArtHierarchy(artRoot);
        int geometryCount = FindDescendants<GeometryInstance3D>(artRoot).Count();
        int collisionShapeCount = FindDescendants<CollisionShape3D>(artRoot)
            .Count(shape => shape.Shape is not null && !shape.Disabled);
        int staticBodyCount = FindDescendants<StaticBody3D>(artRoot).Count();

        // Verdant Reach keeps all three authored LOD levels resident. The four
        // expanded regions keep HLOD1/HLOD2 in this parent scene while their
        // sixteen near-field LOD0 chunks stream independently around the player.
        int minimumResidentGeometry = _region.Id == "verdant_reach" ? 3 : 2;
        bool nearFieldLodReady = _region.Id == "verdant_reach" ||
            RegionSceneCatalog.HasSpatialChunks(_region.Id);
        if (validatedArtLeaves < 3 ||
            geometryCount < minimumResidentGeometry ||
            !nearFieldLodReady ||
            collisionShapeCount <= 0 || staticBodyCount <= 0)
        {
            artRoot.QueueFree();
            Fail($"Authored region '{_region.Id}' failed flat-scene geometry/collision validation: " +
                $"validated={validatedArtLeaves}, geometry={geometryCount}/{minimumResidentGeometry}, " +
                $"nearFieldLodReady={nearFieldLodReady}, staticBodies={staticBodyCount}, " +
                $"collisionShapes={collisionShapeCount}.");
            return;
        }

        artRoot.Name = "OriginalRegionArt";
        AddChild(artRoot);
        _originalArtRoot = artRoot;
        CreateDrownedMireInteriorAcoustics();
        CreateDrownedMireInteriorOcclusion();
        CreateRegionalLandmarkOcclusion();

        if (!RegionalInteriorComposer.TryCompose(
            this, _region, out int interiorCount, out string interiorFailure))
        {
            Fail(interiorFailure);
            return;
        }
        GD.Print($"[EOTR][INTERIORS] {_region.Id}: {interiorCount} enterable interiors ready; " +
            $"validated imported leaves={validatedArtLeaves}.");

        // The region navigation builder registers the original art root beneath
        // its NavigationRegion only after both nodes have entered the SceneTree.
        // It parses static collision geometry explicitly, excluding runtime actors,
        // particles and foliage streamers, then bakes the snapshot asynchronously.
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

        if (!CampaignChoiceWorldConsequenceComposer.TryApply(
            this, _region.Id, out bool consequenceApplied, out string consequenceFailure))
        {
            Fail(consequenceFailure);
            return;
        }
        if (consequenceApplied)
            GD.Print($"[EOTR][CAMPAIGN_WORLD] Restored saved choice landmark for '{_region.Id}'.");
        if (QuestService.Instance is not null &&
            GodotObject.IsInstanceValid(QuestService.Instance))
        {
            QuestService.Instance.StoryChoiceRecorded += OnCampaignStoryChoiceRecorded;
            _campaignChoiceEventBound = true;
        }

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

        // A cave/dungeon encounter is only exposed after its own Recast floor
        // and corridor mesh has synchronized with the same active NavigationMap.
        RegionalNavigationBuilder[] interiorNavigation = FindDescendants<RegionalNavigationBuilder>(this)
            .Where(builder => builder.IsInGroup("regional_interior_navigation_builders"))
            .ToArray();
        foreach (RegionalNavigationBuilder interiorBuilder in interiorNavigation)
        {
            if (!string.IsNullOrWhiteSpace(interiorBuilder.Failure))
            {
                Fail("Regional interior navigation failed: " + interiorBuilder.Failure);
                return;
            }
            if (!interiorBuilder.IsReady || interiorBuilder.PolygonCount <= 0)
                return;
        }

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
        // Interior box probes are owned by the generated region art scene.
        // Add the two outdoor captures only when they are not already present
        // as direct WorldBuilder children.
        if (GetChildren().OfType<ReflectionProbe>().Any(probe =>
            probe.IsInGroup("world_reflection_probe")))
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

    /// <summary>
    /// Creates conservative static occluders for authored, opaque landmark
    /// surfaces in the expanded biomes. The Ember/Frost roofs and sealed
    /// entrance doors are actual FBX surfaces; walking approaches/open arches
    /// remain uncovered. Drowned Mire's ten open-sided huts use their own
    /// sixty-panel wall occluder above.
    /// </summary>
    public static ArrayOccluder3D BuildRegionalLandmarkOccluder(string regionId)
    {
        string id = GameCatalog.NormalizeRegionId(regionId);
        var vertices = new List<Vector3>();
        var indices = new List<int>();

        if (id == "ember_scar")
        {
            // Ashwatch roof: source Blender (x,y,z) -> Godot (x,z,-y).
            float roofBase = EmberScarTerrainHeight(38f, 34f) + 6.31f;
            AddOcclusionQuad(
                vertices, indices,
                new Vector3(32.2f, roofBase, -38.7f),
                new Vector3(43.8f, roofBase, -38.7f),
                new Vector3(43.8f, roofBase, -29.3f),
                new Vector3(32.2f, roofBase, -29.3f));

            // The mine's dark entrance is a deliberately sealed opaque portal
            // surface; its flanking arch and the route in front stay visible.
            float mineZ = EmberScarTerrainHeight(-40f, 34f);
            float entrancePlaneZ = -(34f - .10f);
            AddOcclusionQuad(
                vertices, indices,
                new Vector3(-42.35f, mineZ + .30f, entrancePlaneZ),
                new Vector3(-37.65f, mineZ + .30f, entrancePlaneZ),
                new Vector3(-37.65f, mineZ + 4.40f, entrancePlaneZ),
                new Vector3(-42.35f, mineZ + 4.40f, entrancePlaneZ));
        }
        else if (id == "frostveil")
        {
            // Monastery roof is a solid overhead surface; open courtyard edges
            // and the approach path are intentionally not part of this mesh.
            float roofBase = FrostveilTerrainHeight(-39f, 36f) + 6.575f;
            AddOcclusionQuad(
                vertices, indices,
                new Vector3(-45.1f, roofBase, -40.6f),
                new Vector3(-32.9f, roofBase, -40.6f),
                new Vector3(-32.9f, roofBase, -31.4f),
                new Vector3(-45.1f, roofBase, -31.4f));

            // FBX-authored monastery door is a solid, closed metal panel.
            float monasteryZ = FrostveilTerrainHeight(-39f, 36f);
            AddOcclusionQuad(
                vertices, indices,
                new Vector3(-40.6f, monasteryZ + .1f, -30.18f),
                new Vector3(-37.4f, monasteryZ + .1f, -30.18f),
                new Vector3(-37.4f, monasteryZ + 4.5f, -30.18f),
                new Vector3(-40.6f, monasteryZ + 4.5f, -30.18f));
        }
        else if (id == "hollow_citadel")
        {
            // Outer Ossuary SealDoor: an authored closed rune slab, not an
            // inferred wall. The flanking columns/courtyard remain uncovered.
            float ossuaryZ = HollowCitadelTerrainHeight(39f, 36f);
            float doorPlaneZ = -(36f - 5.1f);
            AddOcclusionQuad(
                vertices, indices,
                new Vector3(36.8f, ossuaryZ + .2f, doorPlaneZ),
                new Vector3(41.2f, ossuaryZ + .2f, doorPlaneZ),
                new Vector3(41.2f, ossuaryZ + 4.8f, doorPlaneZ),
                new Vector3(36.8f, ossuaryZ + 4.8f, doorPlaneZ));
        }

        var result = new ArrayOccluder3D();
        result.SetArrays(vertices.ToArray(), indices.ToArray());
        return result;
    }

    public static bool ValidateRegionalLandmarkOccluder(string regionId)
    {
        string id = GameCatalog.NormalizeRegionId(regionId);
        ArrayOccluder3D occluder = BuildRegionalLandmarkOccluder(id);
        Vector3[] vertices = occluder.Vertices;
        int expectedQuads = id switch
        {
            "ember_scar" or "frostveil" => 2,
            "hollow_citadel" => 1,
            _ => 0
        };
        if (vertices.Length != expectedQuads * 4 ||
            occluder.GetIndices().Length != expectedQuads * 6)
            return false;

        bool PointCovered(Vector3 point) =>
            Enumerable.Range(0, expectedQuads)
                .Any(index => IsPointCoveredByOcclusionQuad(vertices.Skip(index * 4).Take(4).ToArray(), point));

        return id switch
        {
            "ember_scar" =>
                PointCovered(new Vector3(38f, EmberScarTerrainHeight(38f, 34f) + 6.31f, -34f)) &&
                PointCovered(new Vector3(-40f, EmberScarTerrainHeight(-40f, 34f) + 2.35f, -33.9f)) &&
                !PointCovered(new Vector3(-40f, EmberScarTerrainHeight(-40f, 34f) + 2.35f, -31.5f)),
            "frostveil" =>
                PointCovered(new Vector3(-39f, FrostveilTerrainHeight(-39f, 36f) + 6.575f, -36f)) &&
                PointCovered(new Vector3(-39f, FrostveilTerrainHeight(-39f, 36f) + 2.3f, -30.18f)) &&
                !PointCovered(new Vector3(-39f, FrostveilTerrainHeight(-39f, 36f) + 2.3f, -27.7f)),
            "hollow_citadel" =>
                PointCovered(new Vector3(39f, HollowCitadelTerrainHeight(39f, 36f) + 2.5f, -30.9f)) &&
                !PointCovered(new Vector3(39f, HollowCitadelTerrainHeight(39f, 36f) + 2.5f, -27.9f)),
            _ => expectedQuads == 0
        };
    }

    private static float EmberScarTerrainHeight(float x, float sourceY)
    {
        float ridges = .7f * MathF.Sin(x * .22f) + .42f * MathF.Cos(sourceY * .19f);
        float volcanic = 2.5f * MathF.Exp(-((x - 11f) * (x - 11f) +
            (sourceY - 5f) * (sourceY - 5f)) / 105f);
        volcanic += 1.9f * MathF.Exp(-((x + 13f) * (x + 13f) +
            (sourceY + 8f) * (sourceY + 8f)) / 125f);
        float fissure = .85f * MathF.Exp(-(x * x) / 8.5f) *
            (.75f + .25f * MathF.Sin(sourceY * .28f));
        return ridges + volcanic - fissure;
    }

    private static float FrostveilTerrainHeight(float x, float sourceY)
    {
        float ridge = 3f * MathF.Exp(-((x - 14f) * (x - 14f)) / 72f) +
            3.6f * MathF.Exp(-((x + 13f) * (x + 13f)) / 88f);
        float peaks = 1.1f * MathF.Sin(sourceY * .13f + x * .07f) +
            .55f * MathF.Cos(x * .22f);
        float bowl = -.65f * MathF.Exp(-(x * x + sourceY * sourceY) / 160f);
        return ridge + peaks + bowl;
    }

    private static float HollowCitadelTerrainHeight(float x, float sourceY)
    {
        float fortress = .18f * MathF.Sin(x * .19f) + .16f * MathF.Cos(sourceY * .18f);
        float plateau = 1.1f * MathF.Exp(-(x * x + sourceY * sourceY) / 410f);
        float moat = -.42f * MathF.Exp(-((Math.Abs(x) - 15f) *
            (Math.Abs(x) - 15f)) / 9f);
        return fortress + plateau + moat;
    }

    private void CreateRegionalLandmarkOcclusion()
    {
        ArrayOccluder3D occluder = BuildRegionalLandmarkOccluder(_region.Id);
        int quadCount = occluder.GetVertices().Length / 4;
        if (quadCount == 0)
            return;

        var instance = new OccluderInstance3D
        {
            Name = "RegionalLandmarkStaticOccluder_" + _region.Id,
            Occluder = occluder,
            BakeSimplificationDistance = .01f
        };
        AddChild(instance);
        RegionalLandmarkOcclusionQuadCount = quadCount;
        GD.Print($"[EOTR][OCCLUSION] {_region.Id}: {quadCount} authored static landmark panels; " +
            "sealed surfaces only, walking approaches remain uncovered.");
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

            // Each authored LockedArea exit is a real world interactable. The
            // gate catalogue binds it to the next region; the existing level
            // requirement and async WorldRegionLoader remain the sole entry path.
            if (location.Kind == MapLocationKind.LockedArea &&
                RegionGateCatalog.TryGetForRegion(_region.Id, out RegionGateDefinition? gate) &&
                gate is not null &&
                gate.LocationId == location.Id)
            {
                var regionGate = new WorldInteractable
                {
                    Name = "RegionGate_" + location.Id.Replace('.', '_'),
                    Kind = WorldInteractable.InteractableKind.RegionGate,
                    Identifier = location.Id,
                    DestinationRegionId = gate.DestinationRegionId,
                    Position = location.TravelPosition,
                    CollisionLayer = 1,
                    CollisionMask = 1
                };
                regionGate.ConfigureRegionGate(GameCatalog.GetRegion(gate.DestinationRegionId));
                regionGate.AddChild(new CollisionShape3D
                {
                    Name = "RegionGateInteractionShape",
                    Position = new Vector3(0f, 1.6f, 0f),
                    Shape = new BoxShape3D { Size = new Vector3(3.2f, 3.4f, 1.4f) }
                });
                var portalVisual = new RegionGatePortalVisual
                {
                    Name = "RegionGatePortalVisual"
                };
                portalVisual.Configure(gate.DestinationRegionId);
                regionGate.AddChild(portalVisual);
                AddChild(regionGate);
            }

            // Caves, dungeons and secret sites are separate playable spaces,
            // not just map markers or outdoor wave spawners. Their deterministic
            // origin lets the exact player position be restored from an offline save.
            if (RegionalInteriorCatalog.TryGetForLocation(
                location.Id, out RegionalInteriorDefinition? interior) &&
                interior is not null)
            {
                var entrance = new WorldInteractable
                {
                    Name = "InteriorEntrance_" + location.Id.Replace('.', '_'),
                    Kind = WorldInteractable.InteractableKind.InteriorEntrance,
                    Identifier = location.Id,
                    TeleportDestination = ToGlobal(
                        interior.Origin + interior.EntrySpawnPosition),
                    Position = location.MarkerPosition + interior.ExteriorEntranceOffset,
                    CollisionLayer = WorldInteractionLayers.Interactable,
                    CollisionMask = 0
                };
                entrance.AddChild(new CollisionShape3D
                {
                    Name = "InteriorEntranceInteractionShape",
                    Position = new Vector3(0f, 1.55f, 0f),
                    Shape = new BoxShape3D { Size = new Vector3(3.0f, 3.2f, 1.4f) }
                });
                var entranceVisual = new RegionGatePortalVisual
                {
                    Name = "InteriorEntranceVisual"
                };
                entranceVisual.Configure(_region.Id);
                entrance.AddChild(entranceVisual);
                AddChild(entrance);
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

    /// <summary>
    /// Releases the generated region wrapper and every nested imported FBX branch.
    /// Godot's imported scene roots can leave their immediate MeshInstance/physics
    /// children orphaned when only the wrapper is freed. Walk every branch
    /// deepest-first, detach each child from its live parent, and free it before
    /// freeing that parent. Call only after navigation and Jolt references detach.
    /// </summary>
    /// <summary>
    /// Flattens nested imported FBX visual/collision leaves into the owning region
    /// art root before that root enters the SceneTree. Original meshes, materials,
    /// collision shapes, per-geometry LOD ranges and world transforms are retained.
    /// Only the redundant nested PackedScene wrappers remain as empty containers.
    /// </summary>
    /// <summary>
    /// Establishes one explicit ownership boundary for every original FBX visual
    /// and collision node before the imported scene enters the SceneTree. The
    /// imported hierarchy and all local transforms remain untouched: moving
    /// importer-owned children through Node.Reparent can invalidate Godot's
    /// child-name table for certain nested FBX subscenes.
    /// </summary>
    /// <summary>
    /// Audits imported mesh and collision nodes without mutating the PackedScene
    /// hierarchy, parent-name map, ownership or local transforms.
    /// </summary>
    public static int ValidateImportedArtHierarchy(Node3D importedRoot)
    {
        if (importedRoot is null || !GodotObject.IsInstanceValid(importedRoot))
            return 0;
        if (importedRoot.IsInsideTree())
            throw new InvalidOperationException(
                "Imported art hierarchy must be validated before entering the SceneTree.");

        Node[] descendants = FindDescendants<Node>(importedRoot).Skip(1).ToArray();
        int visualAndCollisionNodes = descendants.Count(node =>
            node is MeshInstance3D || node is StaticBody3D);
        int nestedVisualMeshes = descendants.Count(node =>
            node is MeshInstance3D mesh && mesh.GetParent() != importedRoot);
        int nestedCollisionBodies = descendants.Count(node =>
            node is StaticBody3D body && body.GetParent() != importedRoot);

        // Godot's FBX importer legitimately keeps render LODs and static collision
        // inside named wrapper nodes. This is valid content, not a reason to reject
        // the region. Preserve the source hierarchy exactly; teardown is handled by
        // the deferred orphan sweep after the imported root has been queued.
        GD.Print($"[EOTR][ART_VALIDATE] root={importedRoot.Name}; " +
            $"visualAndCollisionNodes={visualAndCollisionNodes}; " +
            $"nestedVisualMeshes={nestedVisualMeshes}; " +
            $"nestedCollisionBodies={nestedCollisionBodies}; hierarchyPreserved=True.");
        return visualAndCollisionNodes;
    }

    public static bool ReleaseImportedArtHierarchy(Node3D importedRoot, Node? expectedParent)
    {
        if (importedRoot is null || !GodotObject.IsInstanceValid(importedRoot))
            return true;

        Node? actualParent = importedRoot.GetParent();
        if (expectedParent is not null && actualParent != expectedParent ||
            expectedParent is null && actualParent is not null)
        {
            GD.PushWarning(
                $"[EOTR][WORLD_RELEASE] Imported art root '{importedRoot.Name}' " +
                "was not parented to its expected owner.");
            return false;
        }

        Node[] importedDescendants = FindDescendants<Node>(importedRoot)
            .Skip(1)
            .ToArray();
        ulong[] importedNodeIds = importedDescendants
            .Select(node => node.GetInstanceId())
            .ToArray();
        string rootName = importedRoot.Name.ToString();

        // Capture the SceneTree before QueueFree. During parent/scene shutdown,
        // Godot may detach a queued child immediately; calling GetTree afterwards
        // can dereference a null native SceneTree even though the node wrapper lives.
        SceneTree? tree = importedRoot.IsInsideTree() ? importedRoot.GetTree() : null;
        bool ownerCanRunDeferredSweep = expectedParent is null ||
            (expectedParent.IsInsideTree() && !expectedParent.IsQueuedForDeletion());
        bool canScheduleSweep = tree is not null &&
            GodotObject.IsInstanceValid(tree) &&
            ownerCanRunDeferredSweep;

        // Delete the complete imported root through Godot's deferred scene-tree
        // pass. After that pass, clean only descendant nodes that actually became
        // parentless orphan survivors. Never reparent or manually detach FBX nodes.
        if (!importedRoot.IsQueuedForDeletion())
            importedRoot.QueueFree();

        if (canScheduleSweep && tree is not null)
        {
            SceneTreeTimer orphanSweep = tree.CreateTimer(.05);
            orphanSweep.Timeout += () =>
            {
                int queuedOrphans = 0;
                int survivingParentedNodes = 0;
                foreach (Node importedNode in importedDescendants)
                {
                    if (!GodotObject.IsInstanceValid(importedNode))
                        continue;

                    if (importedNode.GetParent() is not null)
                    {
                        survivingParentedNodes++;
                        continue;
                    }

                    if (!importedNode.IsQueuedForDeletion())
                    {
                        importedNode.QueueFree();
                        if (importedNode.IsQueuedForDeletion())
                            queuedOrphans++;
                    }
                }

                GD.Print($"[EOTR][WORLD_RELEASE_SWEEP] root={rootName}; " +
                    $"captured={importedNodeIds.Length}; queuedOrphans={queuedOrphans}; " +
                    $"stillParented={survivingParentedNodes}.");
            };
        }

        bool rootQueued = importedRoot.IsQueuedForDeletion();
        GD.Print($"[EOTR][WORLD_RELEASE] descendants={importedDescendants.Length}; " +
            $"rootQueued={rootQueued}; parentOwned={importedRoot.GetParent() == expectedParent}; " +
            $"orphanSweepScheduled={canScheduleSweep}.");
        return rootQueued;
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
