using Godot;
using EchoesOfTheRift.Actors;
using EchoesOfTheRift.Core;
using EchoesOfTheRift.Editor;
using EchoesOfTheRift.Systems;
using System;
using System.Collections.Generic;
using System.Linq;

namespace EchoesOfTheRift.World;

/// <summary>
/// Streams biome ground cover as deterministic 14m cells. WorkerThreadPool jobs
/// produce plain transform data only; all Godot rendering resources and MultiMesh
/// uploads are created on the main thread. This is a detail/HLOD layer over the
/// authored terrain, never a replacement for source environment or collision art.
/// </summary>
public partial class RegionalFoliageStreamer : Node3D
{
    private const float ChunkSize = 14f;
    private const float ChunkMargin = 0.85f;
    private const int MaxWorkerJobs = 2;
    private const int MaxChunkUploadsPerFrame = 1;
    private const float RefreshInterval = 0.22f;
    private const string FoliageShaderPath = "res://shaders/eotr_foliage_wind.gdshader";

    private readonly Dictionary<Vector2I, ChunkVisual> _loaded = new();
    private readonly Dictionary<Vector2I, ChunkJob> _jobs = new();
    private readonly Queue<ChunkRequest> _queue = new();
    private readonly HashSet<Vector2I> _queuedKeys = new();
    private readonly HashSet<Vector2I> _desiredKeys = new();

    private string _regionId = "";
    private PlayerCharacter? _player;
    private Shader? _foliageShader;
    private ShaderMaterial? _grassMaterial;
    private ShaderMaterial? _flowerMaterial;
    private ShaderMaterial? _understoryMaterial;
    private Mesh? _grassMesh;
    private Mesh? _flowerMesh;
    private Mesh? _understoryMesh;
    private Vector2I _lastCenter = new(int.MinValue, int.MinValue);
    private float _refreshClock;
    private bool _configured;
    private bool _shuttingDown;
    private bool _wasCommitted;
    private bool _qualityRebuildPending;
    private int _streamGeneration = 1;
    private string _activeQualityPreset = "";

    public string RegionId => _regionId;
    public int LoadedChunkCount => _loaded.Count;
    public int PendingChunkCount => _jobs.Count + _queue.Count;
    public int ActiveGrassInstanceCount =>
        _loaded.Values.Sum(chunk => chunk.GrassCount);
    public int ActiveFlowerInstanceCount =>
        _loaded.Values.Sum(chunk => chunk.FlowerCount);
    public int ActiveUnderstoryInstanceCount =>
        _loaded.Values.Sum(chunk => chunk.UnderstoryCount);

    private sealed class ChunkVisual
    {
        public required Node3D Root { get; init; }
        public required int GrassCount { get; init; }
        public required int FlowerCount { get; init; }
        public required int UnderstoryCount { get; init; }
    }

    private sealed class ChunkJob
    {
        public required ChunkRequest Request { get; init; }
        public required long TaskId { get; set; }
        public ChunkBuildResult? Result { get; set; }
        public string Failure { get; set; } = "";
    }

    private readonly record struct ChunkRequest(
        string RegionId, Vector2I Key, int Distance, int GrassBudget,
        int FlowerBudget, int UnderstoryBudget, int Seed, float HalfExtent, int Generation);

    private readonly record struct VegetationInstance(
        Vector3 LocalPosition, float Yaw, Vector3 Scale, Color Tint, Color CustomData);

    private sealed class ChunkBuildResult
    {
        public required VegetationInstance[] Grass { get; init; }
        public required VegetationInstance[] Flowers { get; init; }
        public required VegetationInstance[] Understory { get; init; }
    }

    public void ConfigureRegion(string regionId)
    {
        if (IsInsideTree())
            throw new InvalidOperationException("Foliage streamer must be configured before entering the scene tree.");
        _regionId = GameCatalog.NormalizeRegionId(regionId);
        _configured = true;
    }

    public override void _Ready()
    {
        if (!_configured || !GameCatalog.Regions.Any(region => region.Id == _regionId))
        {
            GD.PushError("[EOTR][FOLIAGE] Refusing to start without a known authored biome.");
            SetProcess(false);
            return;
        }

        _foliageShader = GD.Load<Shader>(FoliageShaderPath);
        if (_foliageShader is null)
        {
            GD.PushError("[EOTR][FOLIAGE] Mobile foliage wind shader is missing.");
            SetProcess(false);
            return;
        }

        _activeQualityPreset = MobilePerformanceProfile.NormalizePreset(GameState.Instance.QualityPreset);
        GameState.Instance.SettingsChanged += OnSettingsChanged;

        _grassMesh = BuildGrassTuftMesh();
        _flowerMesh = _regionId == "verdant_reach" ? BuildFlowerMesh() : null;
        _understoryMesh = BuildUnderstoryDetailMesh(_regionId);
        EotrProceduralPbrTextureFactory.ProceduralPbrTextureSet foliageTextures =
            EotrProceduralPbrTextureFactory.Get(_regionId, "foliage");
        _grassMaterial = BuildFoliageMaterial(
            GetGrassColor(_regionId), .075f, foliageTextures, "GroundCover");
        _flowerMaterial = _flowerMesh is null
            ? null
            : BuildFoliageMaterial(
                new Color(.84f, .75f, .42f), .11f, foliageTextures, "WildFlower");
        _understoryMaterial = BuildFoliageMaterial(
            GetUnderstoryColor(_regionId), .12f, foliageTextures, "BiomeUnderstory");

        AddToGroup("world_foliage_streamers");
        // Candidate regions are intentionally dormant until WorldRegionLoader commits
        // the transition. This avoids building a second radius of foliage during handoff.
        SetProcess(true);
    }

    public override void _Process(double delta)
    {
        if (_shuttingDown || _grassMesh is null || _grassMaterial is null ||
            _understoryMesh is null || _understoryMaterial is null)
            return;

        if (!IsCommittedRegion)
        {
            if (_wasCommitted)
                DeactivateStreamingRegion();

            // Completed workers are always collected, but no result is uploaded
            // after the region loses ownership of the world.
            PollWorkerJobs();
            return;
        }

        if (!_wasCommitted)
            _wasCommitted = true;

        if (_qualityRebuildPending)
        {
            // Settings changes invalidate the previous density generation. Let
            // outstanding CPU-only jobs finish, discard them, then build the
            // active radius with the newly selected quality budget.
            PollWorkerJobs();
            bool staleJobsRemain = _jobs.Values.Any(job =>
                job.Request.Generation != _streamGeneration);
            if (!staleJobsRemain)
            {
                _qualityRebuildPending = false;
                _lastCenter = new Vector2I(int.MinValue, int.MinValue);
                RefreshDesiredChunks(force: true);
            }

            StartQueuedJobs();
            return;
        }

        if (_lastCenter.X == int.MinValue)
            RefreshDesiredChunks(force: true);

        _refreshClock += (float)delta;
        if (_refreshClock >= RefreshInterval)
        {
            _refreshClock = 0f;
            RefreshDesiredChunks(force: false);
        }

        PollWorkerJobs();
        StartQueuedJobs();
    }

    private void OnSettingsChanged()
    {
        if (_shuttingDown || GameState.Instance is null)
            return;

        string nextPreset = MobilePerformanceProfile.NormalizePreset(GameState.Instance.QualityPreset);
        if (string.IsNullOrEmpty(nextPreset))
            nextPreset = "medium";
        if (string.Equals(nextPreset, _activeQualityPreset, StringComparison.Ordinal))
            return;

        _activeQualityPreset = nextPreset;
        _streamGeneration++;
        _qualityRebuildPending = true;
        _queue.Clear();
        _queuedKeys.Clear();
        _desiredKeys.Clear();

        foreach (ChunkVisual visual in _loaded.Values)
        {
            if (GodotObject.IsInstanceValid(visual.Root))
                visual.Root.QueueFree();
        }
        _loaded.Clear();

        GD.Print($"[EOTR][FOLIAGE] Quality changed to {nextPreset}; " +
            $"invalidated foliage generation {_streamGeneration}.");
    }

    private void DeactivateStreamingRegion()
    {
        _wasCommitted = false;
        _lastCenter = new Vector2I(int.MinValue, int.MinValue);
        _desiredKeys.Clear();
        _queue.Clear();
        _queuedKeys.Clear();

        foreach (ChunkVisual visual in _loaded.Values)
        {
            if (GodotObject.IsInstanceValid(visual.Root))
                visual.Root.QueueFree();
        }
        _loaded.Clear();
    }

    public override void _ExitTree()
    {
        _shuttingDown = true;
        if (GameState.Instance is not null && GodotObject.IsInstanceValid(GameState.Instance))
            GameState.Instance.SettingsChanged -= OnSettingsChanged;

        // Every WorkerThreadPool task must be awaited so its closure/result can be
        // released deterministically. Worker code never touches Godot Objects.
        foreach (ChunkJob job in _jobs.Values)
        {
            try
            {
                WorkerThreadPool.WaitForTaskCompletion(job.TaskId);
            }
            catch (Exception exception)
            {
                GD.PushWarning("[EOTR][FOLIAGE] Worker shutdown wait: " + exception.Message);
            }
        }

        _jobs.Clear();
        _queue.Clear();
        _queuedKeys.Clear();
        _desiredKeys.Clear();
        _loaded.Clear();

        // RefCounted shader/material/mesh resources are released with the scene graph.
        _grassMaterial = null;
        _flowerMaterial = null;
        _understoryMaterial = null;
        _grassMesh = null;
        _flowerMesh = null;
        _understoryMesh = null;
    }

    private bool IsCommittedRegion =>
        WorldService.Instance is not null &&
        GodotObject.IsInstanceValid(WorldService.Instance) &&
        GameCatalog.NormalizeRegionId(WorldService.Instance.CurrentRegion.Id) == _regionId;

    private Vector3 GetStreamingFocus()
    {
        if (!IsCommittedRegion)
            return Vector3.Zero;

        if (_player is null || !GodotObject.IsInstanceValid(_player) || !_player.IsInsideTree())
            _player = GetTree().GetFirstNodeInGroup("player") as PlayerCharacter;

        return _player is not null && GodotObject.IsInstanceValid(_player)
            ? _player.GlobalPosition
            : Vector3.Zero;
    }

    private void RefreshDesiredChunks(bool force)
    {
        Vector3 focus = GetStreamingFocus();
        var center = new Vector2I(
            Mathf.FloorToInt(focus.X / ChunkSize),
            Mathf.FloorToInt(focus.Z / ChunkSize));

        if (!force && center == _lastCenter)
            return;

        bool centerChanged = center != _lastCenter;
        _lastCenter = center;
        if (centerChanged)
        {
            _queue.Clear();
            _queuedKeys.Clear();
        }

        string preset = MobilePerformanceProfile.NormalizePreset(GameState.Instance.QualityPreset);
        int radius = GetChunkRadius(preset);
        _desiredKeys.Clear();

        var requests = new List<ChunkRequest>();
        for (int z = center.Y - radius; z <= center.Y + radius; z++)
        {
            for (int x = center.X - radius; x <= center.X + radius; x++)
            {
                var key = new Vector2I(x, z);
                if (!ChunkIntersectsRegion(key, _regionId))
                    continue;

                int distance = Math.Max(Math.Abs(x - center.X), Math.Abs(z - center.Y));
                int grassBudget = GetGrassBudget(_regionId, preset, distance);
                if (grassBudget <= 0)
                    continue;

                _desiredKeys.Add(key);
                if (_loaded.ContainsKey(key) || _jobs.ContainsKey(key) || _queuedKeys.Contains(key))
                    continue;

                int flowerBudget = _regionId == "verdant_reach"
                    ? Math.Max(0, grassBudget / (preset == "low" ? 30 : 18))
                    : 0;
                int understoryBudget = GetUnderstoryDetailBudget(_regionId, preset, distance);
                requests.Add(new ChunkRequest(
                    _regionId, key, distance, grassBudget, flowerBudget, understoryBudget,
                    StableChunkSeed(_regionId, x, z), GetRegionHalfExtent(_regionId),
                    _streamGeneration));
            }
        }

        foreach (ChunkRequest request in requests.OrderBy(item => item.Distance)
                     .ThenBy(item => item.Key.Y).ThenBy(item => item.Key.X))
        {
            _queue.Enqueue(request);
            _queuedKeys.Add(request.Key);
        }

        // Keep one-cell hysteresis to prevent edge popping during camera/player motion.
        Vector2I[] stale = _loaded.Keys.Where(key =>
            Math.Max(Math.Abs(key.X - center.X), Math.Abs(key.Y - center.Y)) > radius + 1 ||
            !ChunkIntersectsRegion(key, _regionId)).ToArray();

        foreach (Vector2I key in stale)
        {
            if (_loaded.Remove(key, out ChunkVisual? visual) &&
                GodotObject.IsInstanceValid(visual.Root))
                visual.Root.QueueFree();
        }

        GD.Print($"[EOTR][FOLIAGE] {_regionId}: focusCell={center}, wanted={_desiredKeys.Count}, " +
            $"loaded={_loaded.Count}, queued={_queue.Count}, workers={_jobs.Count}, preset={preset}.");
    }

    private void StartQueuedJobs()
    {
        while (!_shuttingDown && _jobs.Count < MaxWorkerJobs && _queue.Count > 0)
        {
            ChunkRequest request = _queue.Dequeue();
            _queuedKeys.Remove(request.Key);

            if (request.Generation != _streamGeneration ||
                !_desiredKeys.Contains(request.Key) || _loaded.ContainsKey(request.Key) ||
                _jobs.ContainsKey(request.Key))
                continue;

            var job = new ChunkJob { Request = request, TaskId = -1L };
            try
            {
                job.TaskId = WorkerThreadPool.AddTask(
                    Callable.From(() => GenerateChunkOnWorker(job)),
                    highPriority: false,
                    description: $"EOTR foliage {request.RegionId} {request.Key}");
                _jobs.Add(request.Key, job);
            }
            catch (Exception exception)
            {
                GD.PushWarning($"[EOTR][FOLIAGE] Could not queue cell {request.Key}: {exception.Message}");
            }
        }
    }

    private static void GenerateChunkOnWorker(ChunkJob job)
    {
        try
        {
            job.Result = GenerateChunkData(job.Request);
        }
        catch (Exception exception)
        {
            job.Failure = exception.ToString();
        }
    }

    private void PollWorkerJobs()
    {
        if (_jobs.Count == 0)
            return;

        Vector2I[] completed = _jobs
            .Where(pair => WorkerThreadPool.IsTaskCompleted(pair.Value.TaskId))
            .Select(pair => pair.Key)
            .ToArray();

        int uploads = 0;
        foreach (Vector2I key in completed)
        {
            if (!_jobs.Remove(key, out ChunkJob? job))
                continue;

            Error wait = WorkerThreadPool.WaitForTaskCompletion(job.TaskId);
            if (wait != Error.Ok || job.Result is null)
            {
                GD.PushWarning($"[EOTR][FOLIAGE] Cell {key} generation failed: {job.Failure} ({wait}).");
                continue;
            }

            if (job.Request.Generation != _streamGeneration ||
                !_desiredKeys.Contains(key) || _loaded.ContainsKey(key))
                continue;

            CreateChunkVisual(job.Request, job.Result);
            uploads++;
            if (uploads >= MaxChunkUploadsPerFrame)
                break;
        }

        // Completed-but-not-uploaded cells remain in _jobs only if a frame upload
        // cap interrupted the loop; all other tasks are already fully disposed.
    }

    private void CreateChunkVisual(ChunkRequest request, ChunkBuildResult result)
    {
        if (_grassMesh is null || _grassMaterial is null || result.Grass.Length == 0)
            return;

        float originX = request.Key.X * ChunkSize;
        float originZ = request.Key.Y * ChunkSize;
        var root = new Node3D
        {
            Name = $"FoliageCell_{request.Key.X}_{request.Key.Y}",
            Position = new Vector3(originX, 0f, originZ)
        };

        AddChild(root);
        MultiMeshInstance3D grass = CreateMultiMeshInstance(
            "GrassTufts", _grassMesh, _grassMaterial, result.Grass);
        root.AddChild(grass);

        if (result.Flowers.Length > 0 && _flowerMesh is not null && _flowerMaterial is not null)
        {
            MultiMeshInstance3D flowers = CreateMultiMeshInstance(
                "WildFlowers", _flowerMesh, _flowerMaterial, result.Flowers);
            root.AddChild(flowers);
        }

        if (result.Understory.Length > 0 && _understoryMesh is not null &&
            _understoryMaterial is not null)
        {
            MultiMeshInstance3D understory = CreateMultiMeshInstance(
                "BiomeUnderstoryDetails", _understoryMesh, _understoryMaterial, result.Understory);
            understory.VisibilityRangeEnd = ChunkSize * 6.25f;
            understory.SetMeta("eotr_understory_region", request.RegionId);
            root.AddChild(understory);
        }

        _loaded.Add(request.Key, new ChunkVisual
        {
            Root = root,
            GrassCount = result.Grass.Length,
            FlowerCount = result.Flowers.Length,
            UnderstoryCount = result.Understory.Length
        });
    }

    private static MultiMeshInstance3D CreateMultiMeshInstance(
        string name, Mesh mesh, ShaderMaterial material, VegetationInstance[] instances)
    {
        var multimesh = new MultiMesh
        {
            TransformFormat = MultiMesh.TransformFormatEnum.Transform3D,
            UseColors = true,
            UseCustomData = true,
            Mesh = mesh,
            InstanceCount = instances.Length
        };

        for (int index = 0; index < instances.Length; index++)
        {
            VegetationInstance item = instances[index];
            Basis rotation = new Basis(Vector3.Up, item.Yaw);
            Basis scaled = rotation.Scaled(item.Scale);
            multimesh.SetInstanceTransform(index,
                new Transform3D(scaled, item.LocalPosition));
            multimesh.SetInstanceColor(index, item.Tint);
            multimesh.SetInstanceCustomData(index, item.CustomData);
        }

        var instance = new MultiMeshInstance3D
        {
            Name = name,
            Multimesh = multimesh,
            MaterialOverride = material,
            CastShadow = GeometryInstance3D.ShadowCastingSetting.Off,
            CustomAabb = new Aabb(
                new Vector3(-ChunkSize, -2.0f, -ChunkSize),
                new Vector3(ChunkSize * 2f, 9f, ChunkSize * 2f)),
            VisibilityRangeBegin = 0f,
            VisibilityRangeEnd = ChunkSize * 5.5f,
            VisibilityRangeFadeMode = GeometryInstance3D.VisibilityRangeFadeModeEnum.Disabled
        };

        instance.AddToGroup("world_foliage", true);
        instance.SetMeta("eotr_multimesh_vegetation", true);
        instance.SetMeta("eotr_instance_count", instances.Length);
        return instance;
    }

    private static ChunkBuildResult GenerateChunkData(ChunkRequest request)
    {
        var random = new Random(request.Seed);
        float originX = request.Key.X * ChunkSize;
        float originZ = request.Key.Y * ChunkSize;
        var grass = new List<VegetationInstance>(request.GrassBudget);
        var flowers = new List<VegetationInstance>(request.FlowerBudget);
        var understory = new List<VegetationInstance>(request.UnderstoryBudget);

        int attempts = Math.Max(request.GrassBudget * 4, request.GrassBudget + 64);
        for (int attempt = 0; attempt < attempts && grass.Count < request.GrassBudget; attempt++)
        {
            float x = originX + ChunkMargin + (float)random.NextDouble() * (ChunkSize - 2f * ChunkMargin);
            float z = originZ + ChunkMargin + (float)random.NextDouble() * (ChunkSize - 2f * ChunkMargin);
            if (Math.Abs(x) > request.HalfExtent || Math.Abs(z) > request.HalfExtent)
                continue;
            if (!IsFoliagePointValid(request.RegionId, x, z))
                continue;

            float height = SampleTerrainHeight(request.RegionId, x, z);
            float slope = ComputeSlope(request.RegionId, x, z);
            if (!float.IsFinite(height) || !float.IsFinite(slope) || slope > GetMaximumSlope(request.RegionId))
                continue;

            float scale = GetHeightScale(request.RegionId) *
                (.72f + (float)random.NextDouble() * .66f);
            float yaw = (float)random.NextDouble() * Mathf.Tau;
            float phase = (float)random.NextDouble();
            float variation = .82f + (float)random.NextDouble() * .34f;
            float bend = .72f + (float)random.NextDouble() * .56f;
            float wetness = GetWetness(request.RegionId);
            Color tint = GetInstanceTint(request.RegionId, variation, (float)random.NextDouble());
            grass.Add(new VegetationInstance(
                new Vector3(x - originX, height + .025f, z - originZ),
                yaw,
                new Vector3(scale, scale, scale),
                tint,
                new Color(phase, bend, wetness, 1f)));

            if (flowers.Count < request.FlowerBudget &&
                random.NextDouble() < GetFlowerProbability(request.RegionId))
            {
                float flowerScale = .55f + (float)random.NextDouble() * .65f;
                flowers.Add(new VegetationInstance(
                    new Vector3(x - originX, height + .04f + scale * .68f, z - originZ),
                    yaw + (float)random.NextDouble() * .8f,
                    new Vector3(flowerScale, flowerScale, flowerScale),
                    new Color(variation, .88f, .66f, 1f),
                    new Color(phase, bend * .38f, wetness, 1f)));
            }
        }

        int detailAttempts = Math.Max(request.UnderstoryBudget * 9, request.UnderstoryBudget + 24);
        for (int attempt = 0; attempt < detailAttempts &&
             understory.Count < request.UnderstoryBudget; attempt++)
        {
            float x = originX + ChunkMargin + (float)random.NextDouble() * (ChunkSize - 2f * ChunkMargin);
            float z = originZ + ChunkMargin + (float)random.NextDouble() * (ChunkSize - 2f * ChunkMargin);
            if (Math.Abs(x) > request.HalfExtent || Math.Abs(z) > request.HalfExtent ||
                !IsFoliagePointValid(request.RegionId, x, z))
                continue;

            float height = SampleTerrainHeight(request.RegionId, x, z);
            float slope = ComputeSlope(request.RegionId, x, z);
            if (!float.IsFinite(height) || !float.IsFinite(slope) ||
                slope > GetMaximumSlope(request.RegionId))
                continue;

            float scale = .58f + (float)random.NextDouble() * .72f;
            float yaw = (float)random.NextDouble() * Mathf.Tau;
            float phase = (float)random.NextDouble();
            float bend = .55f + (float)random.NextDouble() * .9f;
            float variation = .84f + (float)random.NextDouble() * .32f;
            Color baseTint = GetUnderstoryColor(request.RegionId);
            Color tint = new(
                Mathf.Clamp(baseTint.R * variation, 0f, 1f),
                Mathf.Clamp(baseTint.G * variation, 0f, 1f),
                Mathf.Clamp(baseTint.B * variation, 0f, 1f),
                1f);
            understory.Add(new VegetationInstance(
                new Vector3(x - originX, height + .035f, z - originZ),
                yaw,
                new Vector3(scale, scale, scale),
                tint,
                new Color(phase, bend, GetWetness(request.RegionId), 1f)));
        }

        return new ChunkBuildResult
        {
            Grass = grass.ToArray(),
            Flowers = flowers.ToArray(),
            Understory = understory.ToArray()
        };
    }

    private static float ComputeSlope(string regionId, float x, float z)
    {
        const float step = .4f;
        float dx = (SampleTerrainHeight(regionId, x + step, z) -
            SampleTerrainHeight(regionId, x - step, z)) / (step * 2f);
        float dz = (SampleTerrainHeight(regionId, x, z + step) -
            SampleTerrainHeight(regionId, x, z - step)) / (step * 2f);
        return MathF.Sqrt(dx * dx + dz * dz);
    }

    public static float SampleTerrainHeight(string regionId, float x, float z)
    {
        if (!float.IsFinite(x) || !float.IsFinite(z))
            return 0f;

        return GameCatalog.NormalizeRegionId(regionId) switch
        {
            "verdant_reach" =>
                (MathF.Sin(x * .31f) * .22f +
                 MathF.Cos(z * .27f) * .18f +
                 MathF.Sin((x + z) * .18f) * .11f) *
                (1f - Math.Clamp(1f - Math.Abs(x) / 3.6f, 0f, 1f) * .65f),
            "ember_scar" =>
                .7f * MathF.Sin(x * .22f) + .42f * MathF.Cos(z * .19f) +
                2.5f * MathF.Exp(-((x - 11f) * (x - 11f) + (z - 5f) * (z - 5f)) / 105f) +
                1.9f * MathF.Exp(-((x + 13f) * (x + 13f) + (z + 8f) * (z + 8f)) / 125f) -
                .85f * MathF.Exp(-(x * x) / 8.5f) * (.75f + .25f * MathF.Sin(z * .28f)),
            "frostveil" =>
                3f * MathF.Exp(-((x - 14f) * (x - 14f)) / 72f) +
                3.6f * MathF.Exp(-((x + 13f) * (x + 13f)) / 88f) +
                1.1f * MathF.Sin(z * .13f + x * .07f) +
                .55f * MathF.Cos(x * .22f) -
                .65f * MathF.Exp(-(x * x + z * z) / 160f),
            "drowned_mire" =>
                .22f * MathF.Sin(x * .33f) + .18f * MathF.Cos(z * .28f) +
                .75f * MathF.Exp(-((x - 10f) * (x - 10f) + (z + 5f) * (z + 5f)) / 75f) +
                .65f * MathF.Exp(-((x + 12f) * (x + 12f) + (z - 8f) * (z - 8f)) / 92f) -
                .42f * MathF.Exp(-(x * x) / 28f) -
                .30f * MathF.Exp(-((x - 10f) * (x - 10f)) / 18f),
            "hollow_citadel" =>
                .18f * MathF.Sin(x * .19f) + .16f * MathF.Cos(z * .18f) +
                1.1f * MathF.Exp(-(x * x + z * z) / 410f) -
                .42f * MathF.Exp(-((MathF.Abs(x) - 15f) * (MathF.Abs(x) - 15f)) / 9f),
            _ => 0f
        };
    }

    public static bool IsFoliagePointValid(string regionId, float x, float z)
    {
        string id = GameCatalog.NormalizeRegionId(regionId);
        if (!float.IsFinite(x) || !float.IsFinite(z) ||
            Math.Abs(x) > GetRegionHalfExtent(id) || Math.Abs(z) > GetRegionHalfExtent(id))
            return false;

        switch (id)
        {
            case "verdant_reach":
                float riverX = -4.6f + MathF.Sin((z + 10.5f) / 21f * MathF.Tau * 2.2f) * 1.7f;
                return Math.Abs(x - riverX) > 2.25f;
            case "ember_scar":
                bool emberStartPathClear = DistanceToPolyline(x, z,
                    (-18f, -18f), (-13f, -13f), (-8f, -7f), (-3f, 0f)) > 2.0f;
                bool ashwatchRouteClear = DistanceToPolyline(x, z,
                    (-3f, 0f), (10f, 12f), (24f, 23f), (38f, 34f)) > 2.8f;
                bool obsidianMineRouteClear = DistanceToPolyline(x, z,
                    (-3f, 0f), (-17f, 12f), (-29f, 25f), (-40f, 34f)) > 2.6f;
                bool ashwatchFootprintClear = !WithinRadius(x, z, 38f, 34f, 8.5f);
                bool obsidianMineFootprintClear = !WithinRadius(x, z, -40f, 34f, 7.5f);
                return emberStartPathClear && ashwatchRouteClear && obsidianMineRouteClear &&
                    ashwatchFootprintClear && obsidianMineFootprintClear;
            case "frostveil":
                if (Math.Abs(x) < 6.2f && z > -8f && z < 9f)
                    return false;
                bool frostStartPathClear = DistanceToPolyline(x, z,
                    (-18f, -17f), (-12f, -12f), (-7f, -5f), (0f, 2f)) > 2.2f;
                bool monasteryRouteClear = DistanceToPolyline(x, z,
                    (0f, 2f), (-16f, 15f), (-27f, 26f), (-39f, 36f)) > 3.0f;
                bool observatoryRouteClear = DistanceToPolyline(x, z,
                    (0f, 2f), (16f, -12f), (28f, -26f), (39f, -36f)) > 2.7f;
                bool monasteryFootprintClear = !WithinRadius(x, z, -39f, 36f, 10.5f);
                bool observatoryFootprintClear = !WithinRadius(x, z, 39f, -36f, 6.0f);
                return frostStartPathClear && monasteryRouteClear && observatoryRouteClear &&
                    monasteryFootprintClear && observatoryFootprintClear;
            case "drowned_mire":
                bool boardwalkClear = DistanceToPolyline(x, z,
                    (-18f, -17f), (-12f, -12f), (-7f, -5f), (0f, 2f)) > 2.4f;
                bool centralWaterChannel = Math.Abs(x) < 2.0f && z > -8f && z < 8f;
                bool landingRouteClear = DistanceToPolyline(x, z,
                    (0f, 2f), (16f, -12f), (27f, -26f), (39f, -36f)) > 2.8f;
                bool ferryRouteClear = DistanceToPolyline(x, z,
                    (0f, 2f), (-16f, 16f), (-28f, 27f), (-40f, 36f)) > 2.6f;
                bool landingFootprintClear = !WithinRadius(x, z, 39f, -36f, 14.0f);
                bool ferryFootprintClear = !WithinRadius(x, z, -40f, 36f, 7.5f);
                return boardwalkClear && !centralWaterChannel && landingRouteClear &&
                    ferryRouteClear && landingFootprintClear && ferryFootprintClear;
            case "hollow_citadel":
                bool keepFootprint = Math.Abs(x) < 7.5f && z > 0f && z < 15f;
                bool outerWallBand =
                    Math.Abs(Math.Abs(x) - 18f) < 1.4f ||
                    Math.Abs(Math.Abs(z) - 18f) < 1.4f;
                bool riftApproach = DistanceToPolyline(x, z,
                    (-18f, -18f), (-12f, -14f), (-6f, -9f), (0f, -4f)) > 2.8f;
                bool ossuaryRouteClear = DistanceToPolyline(x, z,
                    (0f, -4f), (15f, 10f), (27f, 24f), (39f, 36f)) > 3.0f;
                bool outerWatchRouteClear = DistanceToPolyline(x, z,
                    (0f, -4f), (-15f, -16f), (-28f, -27f), (-40f, -36f)) > 2.7f;
                bool ossuaryFootprintClear = !WithinRadius(x, z, 39f, 36f, 12.0f);
                bool outerWatchFootprintClear = !WithinRadius(x, z, -40f, -36f, 7.5f);
                return !keepFootprint && !outerWallBand && riftApproach &&
                    ossuaryRouteClear && outerWatchRouteClear &&
                    ossuaryFootprintClear && outerWatchFootprintClear;
            default:
                return false;
        }
    }

    private static bool WithinRadius(float x, float z, float centerX, float centerZ, float radius)
    {
        float dx = x - centerX;
        float dz = z - centerZ;
        return (dx * dx) + (dz * dz) < radius * radius;
    }

    private static float DistanceToPolyline(float x, float z,
        (float X, float Z) a, (float X, float Z) b,
        (float X, float Z) c, (float X, float Z) d)
    {
        return Math.Min(
            Math.Min(DistanceToSegment(x, z, a, b), DistanceToSegment(x, z, b, c)),
            DistanceToSegment(x, z, c, d));
    }

    private static float DistanceToSegment(
        float x, float z, (float X, float Z) start, (float X, float Z) end)
    {
        float dx = end.X - start.X;
        float dz = end.Z - start.Z;
        float lengthSquared = dx * dx + dz * dz;
        float t = lengthSquared <= 0.0001f
            ? 0f
            : Math.Clamp(((x - start.X) * dx + (z - start.Z) * dz) / lengthSquared, 0f, 1f);
        float closestX = start.X + dx * t;
        float closestZ = start.Z + dz * t;
        float offsetX = x - closestX;
        float offsetZ = z - closestZ;
        return MathF.Sqrt(offsetX * offsetX + offsetZ * offsetZ);
    }

    public static int GetChunkRadius(string preset) =>
        MobilePerformanceProfile.NormalizePreset(preset) switch
        {
            "low" => 1,
            "medium" => 2,
            "high" => 2,
            "ultra" => 3,
            _ => 2
        };

    public static int GetGrassBudget(string regionId, string preset, int distance)
    {
        if (distance < 0 || distance > GetChunkRadius(preset))
            return 0;

        string quality = MobilePerformanceProfile.NormalizePreset(preset);
        int amount = quality switch
        {
            "low" => distance == 0 ? 120 : 52,
            "medium" => distance == 0 ? 270 : distance == 1 ? 175 : 62,
            "high" => distance == 0 ? 450 : distance == 1 ? 300 : 108,
            "ultra" => distance == 0 ? 620 : distance == 1 ? 420 : distance == 2 ? 185 : 72,
            _ => 180
        };

        string id = GameCatalog.NormalizeRegionId(regionId);
        float biomeScale = id switch
        {
            "frostveil" => .62f,
            "ember_scar" => .82f,
            "hollow_citadel" => .78f,
            "drowned_mire" => 1.08f,
            _ => 1f
        };

        return Math.Max(0, (int)Math.Round(amount * biomeScale));
    }

    public static float GetRegionHalfExtent(string regionId) =>
        GameCatalog.NormalizeRegionId(regionId) switch
        {
            "verdant_reach" => 26f,
            "ember_scar" => 56f,
            "frostveil" => 56f,
            "drowned_mire" => 56f,
            "hollow_citadel" => 56f,
            _ => 0f
        };

    private static float GetMaximumSlope(string regionId) =>
        GameCatalog.NormalizeRegionId(regionId) switch
        {
            "frostveil" => 1.25f,
            "ember_scar" => .85f,
            _ => .72f
        };

    private static float GetHeightScale(string regionId) =>
        GameCatalog.NormalizeRegionId(regionId) switch
        {
            "frostveil" => .56f,
            "ember_scar" => .62f,
            "drowned_mire" => 1.16f,
            "hollow_citadel" => .72f,
            _ => 1f
        };

    private static float GetWetness(string regionId) =>
        GameCatalog.NormalizeRegionId(regionId) switch
        {
            "drowned_mire" => .92f,
            "verdant_reach" => .2f,
            "frostveil" => .36f,
            _ => .06f
        };

    public static int GetUnderstoryDetailBudget(string regionId, string preset, int distance)
    {
        string quality = MobilePerformanceProfile.NormalizePreset(preset);
        int maximumDistance = GetChunkRadius(quality);
        if (distance < 0 || distance > maximumDistance)
            return 0;

        int baseBudget = quality switch
        {
            "low" => distance == 0 ? 4 : 2,
            "medium" => distance == 0 ? 9 : distance == 1 ? 5 : 2,
            "high" => distance == 0 ? 14 : distance == 1 ? 8 : 3,
            "ultra" => distance == 0 ? 18 : distance == 1 ? 11 : distance == 2 ? 5 : 2,
            _ => 6
        };

        float biomeScale = GameCatalog.NormalizeRegionId(regionId) switch
        {
            "verdant_reach" => 1.08f,
            "ember_scar" => .92f,
            "frostveil" => .82f,
            "drowned_mire" => 1.18f,
            "hollow_citadel" => .86f,
            _ => .75f
        };
        return Math.Max(1, (int)MathF.Round(baseBudget * biomeScale));
    }

    public static Color GetUnderstoryColor(string regionId) =>
        GameCatalog.NormalizeRegionId(regionId) switch
        {
            "verdant_reach" => new Color(.22f, .48f, .13f),
            "ember_scar" => new Color(.52f, .27f, .085f),
            "frostveil" => new Color(.52f, .78f, .88f),
            "drowned_mire" => new Color(.18f, .47f, .22f),
            "hollow_citadel" => new Color(.36f, .20f, .52f),
            _ => new Color(.25f, .35f, .24f)
        };

    private static float GetFlowerProbability(string regionId) =>
        GameCatalog.NormalizeRegionId(regionId) == "verdant_reach" ? .31f : 0f;

    private static int StableChunkSeed(string regionId, int x, int z)
    {
        unchecked
        {
            int seed = 0x2D2816;
            foreach (char character in regionId)
                seed = (seed * 31) + character;
            seed = (seed * 397) ^ x;
            seed = (seed * 397) ^ z;
            return seed;
        }
    }

    private static bool ChunkIntersectsRegion(Vector2I key, string regionId)
    {
        float minX = key.X * ChunkSize;
        float minZ = key.Y * ChunkSize;
        float half = GetRegionHalfExtent(regionId);
        return minX <= half && minX + ChunkSize >= -half &&
            minZ <= half && minZ + ChunkSize >= -half;
    }

    private static Color GetGrassColor(string regionId) =>
        GameCatalog.NormalizeRegionId(regionId) switch
        {
            "ember_scar" => new Color(.31f, .22f, .12f, 1f),
            "frostveil" => new Color(.46f, .65f, .70f, 1f),
            "drowned_mire" => new Color(.12f, .29f, .16f, 1f),
            "hollow_citadel" => new Color(.19f, .16f, .28f, 1f),
            _ => new Color(.16f, .34f, .09f, 1f)
        };

    private static Color GetInstanceTint(string regionId, float variation, float hue)
    {
        Color baseColor = GetGrassColor(regionId);
        float hueShift = (hue - .5f) * .08f;
        return new Color(
            Mathf.Clamp(baseColor.R * variation + hueShift, 0f, 1f),
            Mathf.Clamp(baseColor.G * variation, 0f, 1f),
            Mathf.Clamp(baseColor.B * (1f - hueShift), 0f, 1f),
            1f);
    }

    private static ShaderMaterial BuildFoliageMaterial(
        Color color,
        float translucency,
        EotrProceduralPbrTextureFactory.ProceduralPbrTextureSet textures,
        string surfaceFamily)
    {
        var material = new ShaderMaterial
        {
            Shader = GD.Load<Shader>(FoliageShaderPath),
            ResourceName = $"EOTR_InstancedBiome_{surfaceFamily}_ASTC_PBR"
        };
        material.SetShaderParameter("base_color", color);
        material.SetShaderParameter("albedo_texture", textures.Albedo);
        material.SetShaderParameter("normal_texture", textures.Normal);
        material.SetShaderParameter("orm_texture", textures.Orm);
        material.SetShaderParameter("use_albedo_texture", true);
        material.SetShaderParameter("use_normal_texture", true);
        material.SetShaderParameter("use_orm_texture", true);
        material.SetShaderParameter("wind_strength", surfaceFamily == "GroundCover" ? .075f : .045f);
        material.SetShaderParameter("wind_speed", surfaceFamily == "GroundCover" ? 1.25f : .92f);
        material.SetShaderParameter("gust_strength", surfaceFamily == "GroundCover" ? .32f : .22f);
        material.SetShaderParameter("foliage_translucency", translucency);
        material.SetShaderParameter("foliage_roughness", surfaceFamily == "GroundCover" ? .88f : .78f);
        material.SetShaderParameter("foliage_metallic", 0f);
        material.SetShaderParameter("normal_strength", .24f);
        material.SetShaderParameter("instance_phase", 0f);
        GD.Print($"[EOTR][GROUND_COVER_PBR] {textures.Biome}/{surfaceFamily}: " +
            $"{textures.Compression}, ORM(AO=R/Roughness=G/Metallic=B).");
        return material;
    }

    private static Mesh BuildGrassTuftMesh()
    {
        var vertices = new List<Vector3>(72);
        var normals = new List<Vector3>(72);
        var uv = new List<Vector2>(72);

        for (int blade = 0; blade < 6; blade++)
        {
            float angle = blade * Mathf.Tau / 6f;
            float height = .68f + (blade % 3) * .13f;
            float width = .105f + (blade % 2) * .018f;
            float bend = .12f + (blade % 3) * .045f;
            Vector3 side = new(MathF.Cos(angle), 0f, MathF.Sin(angle));
            Vector3 forward = new(-side.Z, 0f, side.X);

            Vector3 baseCenter = Vector3.Zero;
            Vector3 middleCenter = forward * (bend * .44f) + Vector3.Up * (height * .52f);
            Vector3 tip = forward * bend + Vector3.Up * height;

            Vector3 baseLeft = baseCenter - side * (width * .5f);
            Vector3 baseRight = baseCenter + side * (width * .5f);
            Vector3 midLeft = middleCenter - side * (width * .31f);
            Vector3 midRight = middleCenter + side * (width * .31f);

            AddTriangle(vertices, normals, uv, baseLeft, baseRight, midRight,
                new Vector2(0f, 0f), new Vector2(1f, 0f), new Vector2(.82f, .52f));
            AddTriangle(vertices, normals, uv, baseLeft, midRight, midLeft,
                new Vector2(0f, 0f), new Vector2(.82f, .52f), new Vector2(.18f, .52f));
            AddTriangle(vertices, normals, uv, midLeft, midRight, tip,
                new Vector2(.18f, .52f), new Vector2(.82f, .52f), new Vector2(.5f, 1f));
        }

        return BuildArrayMesh(vertices, normals, uv, "EOTR_Instanced_GrassTuft");
    }

    private static Mesh BuildFlowerMesh()
    {
        var vertices = new List<Vector3>(60);
        var normals = new List<Vector3>(60);
        var uv = new List<Vector2>(60);
        const int petals = 5;
        for (int petal = 0; petal < petals; petal++)
        {
            float angle = petal * Mathf.Tau / petals;
            Vector3 direction = new(MathF.Cos(angle), 0f, MathF.Sin(angle));
            Vector3 tangent = new(-direction.Z, 0f, direction.X);
            Vector3 center = Vector3.Up * .53f;
            Vector3 root = center - direction * .045f;
            Vector3 tip = center + direction * .115f + Vector3.Up * .035f;
            Vector3 left = center + tangent * .055f;
            Vector3 right = center - tangent * .055f;

            AddTriangle(vertices, normals, uv, root, left, tip,
                new Vector2(.5f, .5f), new Vector2(.1f, .55f), new Vector2(1f, .8f));
            AddTriangle(vertices, normals, uv, root, tip, right,
                new Vector2(.5f, .5f), new Vector2(1f, .8f), new Vector2(.1f, .45f));
        }
        return BuildArrayMesh(vertices, normals, uv, "EOTR_Instanced_WildFlower");
    }

    private static Mesh BuildUnderstoryDetailMesh(string regionId)
    {
        string biome = GameCatalog.NormalizeRegionId(regionId);
        var vertices = new List<Vector3>(240);
        var normals = new List<Vector3>(240);
        var uv = new List<Vector2>(240);

        int bladeCount = biome switch
        {
            "frostveil" => 7,
            "drowned_mire" => 5,
            "hollow_citadel" => 6,
            "ember_scar" => 5,
            _ => 8
        };
        float height = biome switch
        {
            "frostveil" => .92f,
            "drowned_mire" => 1.12f,
            "hollow_citadel" => .88f,
            "ember_scar" => .78f,
            _ => .82f
        };
        float width = biome switch
        {
            "drowned_mire" => .105f,
            "frostveil" => .075f,
            "hollow_citadel" => .085f,
            _ => .13f
        };

        for (int blade = 0; blade < bladeCount; blade++)
        {
            float angle = blade * Mathf.Tau / bladeCount;
            Vector3 radial = new(MathF.Cos(angle), 0f, MathF.Sin(angle));
            Vector3 tangent = new(-radial.Z, 0f, radial.X);
            float localHeight = height * (biome == "drowned_mire" && blade < 3
                ? 1.12f
                : .72f + (blade % 3) * .16f);
            float localWidth = width * (biome == "frostveil" ? .72f : 1f);
            float lean = biome switch
            {
                "ember_scar" => .10f,
                "hollow_citadel" => .18f,
                "drowned_mire" => .08f,
                _ => .14f
            };

            Vector3 root = radial * .035f;
            Vector3 middle = radial * lean + Vector3.Up * (localHeight * .55f);
            Vector3 tip = radial * (lean * 1.9f) + Vector3.Up * localHeight;
            Vector3 rootLeft = root - tangent * (localWidth * .5f);
            Vector3 rootRight = root + tangent * (localWidth * .5f);
            Vector3 midLeft = middle - tangent * (localWidth * .32f);
            Vector3 midRight = middle + tangent * (localWidth * .32f);

            AddTriangle(vertices, normals, uv, rootLeft, rootRight, midRight,
                new Vector2(0f, 0f), new Vector2(1f, 0f), new Vector2(.82f, .56f));
            AddTriangle(vertices, normals, uv, rootLeft, midRight, midLeft,
                new Vector2(0f, 0f), new Vector2(.82f, .56f), new Vector2(.18f, .56f));
            AddTriangle(vertices, normals, uv, midLeft, midRight, tip,
                new Vector2(.18f, .56f), new Vector2(.82f, .56f), new Vector2(.5f, 1f));

            if (biome == "frostveil" || biome == "hollow_citadel")
            {
                // Faceted mineral needles and thorn tips break up the soft grass silhouette.
                Vector3 finLeft = middle - tangent * (localWidth * 1.35f);
                Vector3 finRight = middle + tangent * (localWidth * 1.35f);
                Vector3 shardTip = tip + radial * .08f + Vector3.Up * .16f;
                AddTriangle(vertices, normals, uv, finLeft, finRight, shardTip,
                    new Vector2(.15f, .5f), new Vector2(.85f, .5f), new Vector2(.5f, 1f));
            }
            else if (biome == "drowned_mire")
            {
                // Reeds carry narrow seed-head leaves above the broad wetland blades.
                Vector3 head = tip + Vector3.Up * .11f;
                Vector3 headLeft = head - tangent * (localWidth * .24f);
                Vector3 headRight = head + tangent * (localWidth * .24f);
                AddTriangle(vertices, normals, uv, headLeft, headRight,
                    head + Vector3.Up * .19f,
                    new Vector2(.25f, .72f), new Vector2(.75f, .72f), new Vector2(.5f, 1f));
            }
            else if (biome == "ember_scar")
            {
                // Scorched shoots split into shorter, sharply angled side blades.
                Vector3 branchRoot = middle - tangent * (localWidth * .38f);
                Vector3 branchTip = middle - tangent * (localWidth * 1.55f) +
                    Vector3.Up * (localHeight * .22f);
                AddTriangle(vertices, normals, uv, branchRoot,
                    branchRoot + tangent * (localWidth * .36f), branchTip,
                    new Vector2(.2f, .45f), new Vector2(.8f, .45f), new Vector2(.5f, .82f));
            }
        }

        return BuildArrayMesh(vertices, normals, uv, $"EOTR_{biome}_Instanced_Understory");
    }

    private static void AddTriangle(
        List<Vector3> vertices, List<Vector3> normals, List<Vector2> uv,
        Vector3 a, Vector3 b, Vector3 c, Vector2 uvA, Vector2 uvB, Vector2 uvC)
    {
        Vector3 normal = (b - a).Cross(c - a).Normalized();
        vertices.Add(a); vertices.Add(b); vertices.Add(c);
        normals.Add(normal); normals.Add(normal); normals.Add(normal);
        uv.Add(uvA); uv.Add(uvB); uv.Add(uvC);
    }

    private static ArrayMesh BuildArrayMesh(
        List<Vector3> vertices, List<Vector3> normals, List<Vector2> uv, string resourceName)
    {
        var arrays = new Godot.Collections.Array();
        arrays.Resize((int)Mesh.ArrayType.Max);
        arrays[(int)Mesh.ArrayType.Vertex] = vertices.ToArray();
        arrays[(int)Mesh.ArrayType.Normal] = normals.ToArray();
        arrays[(int)Mesh.ArrayType.TexUV] = uv.ToArray();

        var mesh = new ArrayMesh { ResourceName = resourceName };
        mesh.AddSurfaceFromArrays(Mesh.PrimitiveType.Triangles, arrays);
        return mesh;
    }
}
