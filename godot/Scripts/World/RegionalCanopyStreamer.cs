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
/// Streams biome-specific tree silhouettes as two GPU-instanced batches per cell:
/// tapered trunks and wind-deformed canopy clusters. WorkerThreadPool creates only
/// deterministic value data; Mesh/MultiMesh resources are created on the main thread.
/// Authored region LODs remain the far-field HLOD and are never replaced.
/// </summary>
public partial class RegionalCanopyStreamer : Node3D
{
    public const float CellSizeMeters = 28f;
    public const float PrefetchDistanceMeters = 58f;
    public const float UnloadDistanceMeters = 72f;

    private const float CellHalfExtent = CellSizeMeters * .5f;
    private const float RefreshIntervalSeconds = .28f;
    private const int MaxWorkerJobs = 2;
    private const int MaxCellUploadsPerFrame = 1;
    private const string FoliageShaderPath = "res://shaders/eotr_foliage_wind.gdshader";

    private readonly Dictionary<Vector2I, CanopyCell> _loaded = new();
    private readonly Dictionary<Vector2I, CanopyJob> _jobs = new();
    private readonly Queue<CanopyRequest> _queue = new();
    private readonly HashSet<Vector2I> _queuedKeys = new();
    private readonly HashSet<Vector2I> _desiredKeys = new();
    private readonly HashSet<Vector2I> _emptyKeys = new();

    private string _regionId = "";
    private PlayerCharacter? _player;
    private Mesh? _trunkMesh;
    private Mesh? _branchMesh;
    private Mesh? _broadleafMesh;
    private Mesh? _coniferMesh;
    private Material? _barkMaterial;
    private ShaderMaterial? _broadleafMaterial;
    private ShaderMaterial? _coniferMaterial;
    private Shader? _foliageShader;
    private Vector2I _lastCenter = new(int.MinValue, int.MinValue);
    private float _refreshClock;
    private bool _configured;
    private bool _shuttingDown;
    private bool _wasCommitted;
    private bool _qualityRebuildPending;
    private bool _castTreeShadows;
    private int _generation = 1;
    private string _activePreset = "";

    public string RegionId => _regionId;
    public int LoadedCellCount => _loaded.Count;
    public int PendingCellCount => _jobs.Count + _queue.Count;
    public int ActiveTreeCount => _loaded.Values.Sum(cell => cell.TreeCount);
    public int ActiveCanopyClusterCount => _loaded.Values.Sum(cell => cell.CanopyCount);
    public string LastBuildFailure { get; private set; } = "";

    private sealed class CanopyCell
    {
        public required Node3D Root { get; init; }
        public required int TreeCount { get; init; }
        public required int BranchCount { get; init; }
        public required int CanopyCount { get; init; }
    }

    private sealed class CanopyJob
    {
        public required CanopyRequest Request { get; init; }
        public required long TaskId { get; set; }
        public CanopyBuildResult? Result { get; set; }
        public string Failure { get; set; } = "";
    }

    private readonly record struct CanopyRequest(
        string RegionId,
        Vector2I Key,
        int Distance,
        int TreeBudget,
        int Seed,
        float HalfExtent,
        int Generation);

    private readonly record struct TreeInstance(
        Vector3 LocalBase,
        float Yaw,
        float Height,
        float Width,
        Color BarkTint,
        Color LeafTint,
        float WindPhase,
        float WindBend,
        float Wetness);

    private sealed class CanopyBuildResult
    {
        public required TreeInstance[] Trees { get; init; }
    }

    private readonly record struct TreePalette(
        Color Bark,
        Color Foliage,
        float Density,
        float Wetness,
        float MaximumSlope);

    public void ConfigureRegion(string regionId)
    {
        if (IsInsideTree())
            throw new InvalidOperationException(
                "Canopy streamer must be configured before entering the scene tree.");

        _regionId = GameCatalog.NormalizeRegionId(regionId);
        if (!GameCatalog.Regions.Any(region => region.Id == _regionId))
            throw new ArgumentException($"Unknown authored region '{regionId}'.", nameof(regionId));

        _configured = true;
    }

    public override void _Ready()
    {
        if (!_configured)
        {
            GD.PushError("[EOTR][CANOPY] Refusing to start without an authored region.");
            SetProcess(false);
            return;
        }

        _foliageShader = GD.Load<Shader>(FoliageShaderPath);
        if (_foliageShader is null)
        {
            GD.PushError("[EOTR][CANOPY] Shared mobile foliage wind shader is missing.");
            SetProcess(false);
            return;
        }

        _activePreset = MobilePerformanceProfile.NormalizePreset(GameState.Instance.QualityPreset);
        if (string.IsNullOrWhiteSpace(_activePreset))
            _activePreset = "medium";
        BuildRenderResources(_activePreset);
        GameState.Instance.SettingsChanged += OnSettingsChanged;
        AddToGroup("regional_canopy_streamers");
        ProcessPriority = 24;
        SetProcess(true);
    }

    private void BuildRenderResources(string preset)
    {
        _trunkMesh = new CylinderMesh
        {
            TopRadius = .16f,
            BottomRadius = .29f,
            Height = 1f,
            RadialSegments = 9,
            Rings = 2
        };

        // Tapered branch geometry replaces the old bead-like sphere branches.
        _branchMesh = new CylinderMesh
        {
            TopRadius = .035f,
            BottomRadius = .105f,
            Height = 1f,
            RadialSegments = 7,
            Rings = 1
        };

        // A canopy cluster is now a crossed, layered leaf-card mesh rather than a
        // solid sphere. It remains one instanced mesh/material draw per cell.
        _broadleafMesh = BuildBroadleafCanopyMesh();

        _coniferMesh = new CylinderMesh
        {
            TopRadius = .015f,
            BottomRadius = .72f,
            Height = 1f,
            RadialSegments = 9,
            Rings = 1
        };

        TreePalette palette = GetPalette(_regionId);

        // Runtime canopy uses the same cached tileable PBR map factory as imported
        // biome materials. Re-entering a region reuses its albedo/normal/ORM maps.
        EotrProceduralPbrTextureFactory.ProceduralPbrTextureSet barkTextures =
            EotrProceduralPbrTextureFactory.Get(_regionId, "bark");
        EotrProceduralPbrTextureFactory.ProceduralPbrTextureSet foliageTextures =
            EotrProceduralPbrTextureFactory.Get(_regionId, "foliage");

        _barkMaterial = BuildFoliageMaterial(
            palette.Bark, 0f, conifer: false, barkTextures, isTrunk: true);
        _broadleafMaterial = BuildFoliageMaterial(
            palette.Foliage, palette.Wetness, conifer: false, foliageTextures);
        _coniferMaterial = BuildFoliageMaterial(
            palette.Foliage, palette.Wetness * .7f, conifer: true, foliageTextures);

        _castTreeShadows = preset is "high" or "ultra";
    }

    private ShaderMaterial BuildFoliageMaterial(
        Color color,
        float wetness,
        bool conifer,
        EotrProceduralPbrTextureFactory.ProceduralPbrTextureSet textures,
        bool isTrunk = false)
    {
        var material = new ShaderMaterial
        {
            Shader = _foliageShader,
            ResourceName = $"EOTR_{_regionId}_{(isTrunk ? "Bark" : conifer ? "Conifer" : "Broadleaf")}_PBR_ASTC"
        };
        material.SetShaderParameter("base_color", color);
        material.SetShaderParameter("albedo_texture", textures.Albedo);
        material.SetShaderParameter("orm_texture", textures.Orm);
        material.SetShaderParameter("normal_texture", textures.Normal);
        material.SetShaderParameter("use_albedo_texture", true);
        material.SetShaderParameter("use_orm_texture", true);
        material.SetShaderParameter("use_normal_texture", true);
        material.SetShaderParameter("wind_strength", isTrunk ? .004f : conifer ? .028f : .055f);
        material.SetShaderParameter("wind_speed", isTrunk ? .24f : conifer ? .72f : 1.05f);
        material.SetShaderParameter("wind_frequency", isTrunk ? .16f : .42f);
        material.SetShaderParameter("gust_strength", isTrunk ? .025f : conifer ? .18f : .28f);
        material.SetShaderParameter("foliage_translucency", isTrunk ? .015f : conifer ? .08f : .19f);
        material.SetShaderParameter("foliage_roughness", isTrunk ? .93f : .86f);
        material.SetShaderParameter("foliage_metallic", isTrunk ? .005f : 0f);
        material.SetShaderParameter("instance_phase", 0f);
        material.SetShaderParameter("normal_strength", isTrunk ? .42f : .28f);
        material.SetShaderParameter("player_bend_strength", isTrunk ? 0f : .12f);
        GD.Print($"[EOTR][CANOPY_PBR] {_regionId} {(isTrunk ? "bark" : conifer ? "conifer" : "broadleaf")}: " +
            $"{textures.Compression}, ORM(AO=R/Roughness=G/Metallic=B).");
        return material;
    }

    public override void _Process(double delta)
    {
        if (_shuttingDown || _trunkMesh is null ||
            _broadleafMesh is null || _coniferMesh is null ||
            _barkMaterial is null || _broadleafMaterial is null ||
            _coniferMaterial is null)
            return;

        if (!IsCommittedRegion)
        {
            if (_wasCommitted)
                DeactivateRegion();

            PollWorkerJobs();
            return;
        }

        if (!_wasCommitted)
        {
            _wasCommitted = true;
            _lastCenter = new Vector2I(int.MinValue, int.MinValue);
        }

        if (_qualityRebuildPending)
        {
            PollWorkerJobs();
            if (_jobs.Count == 0)
            {
                _qualityRebuildPending = false;
                _lastCenter = new Vector2I(int.MinValue, int.MinValue);
                RefreshDesiredCells(force: true);
            }

            StartQueuedJobs();
            return;
        }

        if (_lastCenter.X == int.MinValue)
            RefreshDesiredCells(force: true);

        _refreshClock += (float)delta;
        if (_refreshClock >= RefreshIntervalSeconds)
        {
            _refreshClock = 0f;
            RefreshDesiredCells(force: false);
        }

        PollWorkerJobs();
        StartQueuedJobs();
    }

    private bool IsCommittedRegion =>
        WorldService.Instance is not null &&
        GodotObject.IsInstanceValid(WorldService.Instance) &&
        GameCatalog.NormalizeRegionId(WorldService.Instance.CurrentRegion.Id) == _regionId;

    private Vector3 GetStreamingFocus()
    {
        if (_player is null ||
            !GodotObject.IsInstanceValid(_player) ||
            !_player.IsInsideTree())
            _player = GetTree().GetFirstNodeInGroup("player") as PlayerCharacter;

        return _player is not null &&
            GodotObject.IsInstanceValid(_player) &&
            _player.IsInsideTree()
            ? ToLocal(_player.GlobalPosition)
            : Vector3.Zero;
    }

    private void OnSettingsChanged()
    {
        if (_shuttingDown || GameState.Instance is null)
            return;

        string preset = MobilePerformanceProfile.NormalizePreset(GameState.Instance.QualityPreset);
        if (string.IsNullOrWhiteSpace(preset))
            preset = "medium";

        if (preset == _activePreset)
            return;

        _activePreset = preset;
        _generation++;
        _qualityRebuildPending = true;
        _lastCenter = new Vector2I(int.MinValue, int.MinValue);
        _desiredKeys.Clear();
        _emptyKeys.Clear();
        _queue.Clear();
        _queuedKeys.Clear();

        foreach (CanopyCell cell in _loaded.Values)
        {
            if (GodotObject.IsInstanceValid(cell.Root))
                cell.Root.QueueFree();
        }
        _loaded.Clear();

        BuildRenderResources(preset);
        GD.Print($"[EOTR][CANOPY] Quality changed to {preset}; canopy generation {_generation} rebuilt.");
    }

    private void DeactivateRegion()
    {
        _wasCommitted = false;
        _generation++;
        _lastCenter = new Vector2I(int.MinValue, int.MinValue);
        _desiredKeys.Clear();
        _emptyKeys.Clear();
        _queue.Clear();
        _queuedKeys.Clear();
        _refreshClock = 0f;

        foreach (CanopyCell cell in _loaded.Values)
        {
            if (GodotObject.IsInstanceValid(cell.Root))
                cell.Root.QueueFree();
        }
        _loaded.Clear();
    }

    public override void _ExitTree()
    {
        _shuttingDown = true;
        if (GameState.Instance is not null && GodotObject.IsInstanceValid(GameState.Instance))
            GameState.Instance.SettingsChanged -= OnSettingsChanged;

        foreach (CanopyJob job in _jobs.Values)
        {
            try
            {
                WorkerThreadPool.WaitForTaskCompletion(job.TaskId);
            }
            catch (Exception exception)
            {
                GD.PushWarning("[EOTR][CANOPY] Worker shutdown: " + exception.Message);
            }
        }

        _jobs.Clear();
        _queue.Clear();
        _queuedKeys.Clear();
        _desiredKeys.Clear();
        _emptyKeys.Clear();
        _loaded.Clear();
        _trunkMesh = null;
        _branchMesh = null;
        _broadleafMesh = null;
        _coniferMesh = null;
        _barkMaterial = null;
        _broadleafMaterial = null;
        _coniferMaterial = null;
        _foliageShader = null;
    }

    private void RefreshDesiredCells(bool force)
    {
        Vector3 focus = GetStreamingFocus();
        var center = new Vector2I(
            Mathf.FloorToInt(focus.X / CellSizeMeters),
            Mathf.FloorToInt(focus.Z / CellSizeMeters));

        bool desiredCellsMissing = _desiredKeys.Any(key =>
            !_loaded.ContainsKey(key) &&
            !_jobs.ContainsKey(key) &&
            !_queuedKeys.Contains(key) &&
            !_emptyKeys.Contains(key));
        if (!force && center == _lastCenter && !desiredCellsMissing)
            return;

        _lastCenter = center;
        _queue.Clear();
        _queuedKeys.Clear();
        _desiredKeys.Clear();

        string preset = MobilePerformanceProfile.NormalizePreset(GameState.Instance.QualityPreset);
        int radius = RegionalFoliageStreamer.GetChunkRadius(preset);
        float halfExtent = RegionalFoliageStreamer.GetRegionHalfExtent(_regionId);
        var requests = new List<CanopyRequest>();

        for (int z = center.Y - radius; z <= center.Y + radius; z++)
        {
            for (int x = center.X - radius; x <= center.X + radius; x++)
            {
                var key = new Vector2I(x, z);
                if (!CellIntersectsRegion(key, halfExtent))
                    continue;

                int distance = Math.Max(Math.Abs(x - center.X), Math.Abs(z - center.Y));
                int treeBudget = GetTreeBudget(_regionId, preset, distance);
                if (treeBudget <= 0)
                    continue;

                _desiredKeys.Add(key);
                if (_loaded.ContainsKey(key) || _jobs.ContainsKey(key) ||
                    _queuedKeys.Contains(key) || _emptyKeys.Contains(key))
                    continue;

                requests.Add(new CanopyRequest(
                    _regionId, key, distance, treeBudget,
                    StableSeed(_regionId, x, z), halfExtent, _generation));
            }
        }

        foreach (CanopyRequest request in requests
                     .OrderBy(item => item.Distance)
                     .ThenBy(item => item.Key.Y)
                     .ThenBy(item => item.Key.X))
        {
            _queue.Enqueue(request);
            _queuedKeys.Add(request.Key);
        }

        float unloadCellRadius = radius + UnloadDistanceMeters / CellSizeMeters - 1f;
        float unloadCellRadiusSquared = unloadCellRadius * unloadCellRadius;
        Vector2I[] stale = _loaded.Keys.Where(key =>
        {
            int dx = key.X - center.X;
            int dz = key.Y - center.Y;
            return (dx * dx) + (dz * dz) > unloadCellRadiusSquared ||
                !CellIntersectsRegion(key, halfExtent);
        }).ToArray();

        foreach (Vector2I key in stale)
        {
            if (_loaded.Remove(key, out CanopyCell? cell) &&
                GodotObject.IsInstanceValid(cell.Root))
                cell.Root.QueueFree();
            _emptyKeys.Remove(key);
        }
    }

    private void StartQueuedJobs()
    {
        while (!_shuttingDown && _jobs.Count < MaxWorkerJobs && _queue.Count > 0)
        {
            CanopyRequest request = _queue.Dequeue();
            _queuedKeys.Remove(request.Key);

            if (request.Generation != _generation ||
                !_desiredKeys.Contains(request.Key) ||
                _loaded.ContainsKey(request.Key) ||
                _jobs.ContainsKey(request.Key))
                continue;

            var job = new CanopyJob { Request = request, TaskId = -1 };
            try
            {
                job.TaskId = WorkerThreadPool.AddTask(
                    Callable.From(() => GenerateCellOnWorker(job)),
                    highPriority: false,
                    description: $"EOTR canopy {_regionId} {request.Key}");
                _jobs.Add(request.Key, job);
            }
            catch (Exception exception)
            {
                LastBuildFailure = exception.Message;
                GD.PushWarning($"[EOTR][CANOPY] Could not queue cell {request.Key}: {exception.Message}");
            }
        }
    }

    private static void GenerateCellOnWorker(CanopyJob job)
    {
        try
        {
            job.Result = GenerateCellData(job.Request);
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

        int uploads = 0;
        foreach (Vector2I key in _jobs.Keys.ToArray())
        {
            if (!_jobs.TryGetValue(key, out CanopyJob? job) ||
                !WorkerThreadPool.IsTaskCompleted(job.TaskId))
                continue;

            bool stale = job.Request.Generation != _generation ||
                !_desiredKeys.Contains(key) ||
                !IsCommittedRegion;

            if (!stale && uploads >= MaxCellUploadsPerFrame)
                break;

            _jobs.Remove(key);
            Error wait = WorkerThreadPool.WaitForTaskCompletion(job.TaskId);
            if (stale)
                continue;

            if (wait != Error.Ok || job.Result is null)
            {
                LastBuildFailure = $"Cell {key}: {job.Failure} ({wait})";
                GD.PushWarning("[EOTR][CANOPY] " + LastBuildFailure);
                continue;
            }

            CreateCellVisual(job.Request, job.Result);
            uploads++;
        }
    }

    private void CreateCellVisual(CanopyRequest request, CanopyBuildResult result)
    {
        if (result.Trees.Length == 0)
        {
            // Remember a legitimately empty/path-blocked cell so the planner
            // does not regenerate it every refresh interval.
            _emptyKeys.Add(request.Key);
            return;
        }

        if (_trunkMesh is null || _branchMesh is null ||
            _broadleafMesh is null || _coniferMesh is null ||
            _barkMaterial is null || _broadleafMaterial is null || _coniferMaterial is null)
            return;

        float originX = request.Key.X * CellSizeMeters;
        float originZ = request.Key.Y * CellSizeMeters;
        var root = new Node3D
        {
            Name = $"CanopyCell_{request.Key.X}_{request.Key.Y}",
            Position = new Vector3(originX, 0f, originZ)
        };

        var trunks = new MultiMesh
        {
            TransformFormat = MultiMesh.TransformFormatEnum.Transform3D,
            UseColors = true,
            UseCustomData = true,
            Mesh = _trunkMesh,
            InstanceCount = result.Trees.Length
        };

        bool coniferBiome = request.RegionId == "frostveil";
        int branchesPerTree = GetBranchCount(request.RegionId);
        int branchInstances = result.Trees.Length * branchesPerTree;
        var branches = new MultiMesh
        {
            TransformFormat = MultiMesh.TransformFormatEnum.Transform3D,
            UseColors = true,
            UseCustomData = true,
            Mesh = _branchMesh,
            InstanceCount = branchInstances
        };

        int clusterCount = GetCanopyClusterCount(request.RegionId);
        int canopyInstances = result.Trees.Length * clusterCount;
        var canopies = new MultiMesh
        {
            TransformFormat = MultiMesh.TransformFormatEnum.Transform3D,
            UseColors = true,
            UseCustomData = true,
            Mesh = coniferBiome ? _coniferMesh : _broadleafMesh,
            InstanceCount = canopyInstances
        };

        for (int index = 0; index < result.Trees.Length; index++)
        {
            TreeInstance tree = result.Trees[index];
            Basis rotation = new Basis(Vector3.Up, tree.Yaw);
            Basis trunkBasis = rotation.Scaled(new Vector3(tree.Width, tree.Height, tree.Width));
            trunks.SetInstanceTransform(index, new Transform3D(
                trunkBasis, tree.LocalBase + Vector3.Up * (tree.Height * .5f)));
            trunks.SetInstanceColor(index, tree.BarkTint);
            trunks.SetInstanceCustomData(index,
                new Color(tree.WindPhase, .5f, tree.Wetness, 1f));

            AddBranchInstances(
                branches, index * branchesPerTree, tree,
                branchesPerTree, coniferBiome);

            if (coniferBiome)
                AddConiferCanopyInstances(canopies, index * clusterCount, tree, rotation);
            else
                AddBroadleafCanopyInstances(canopies, index * clusterCount, tree, rotation, clusterCount);
        }

        var trunkNode = new MultiMeshInstance3D
        {
            Name = "InstancedTreeTrunks",
            Multimesh = trunks,
            MaterialOverride = _barkMaterial,
            CastShadow = _castTreeShadows
                ? GeometryInstance3D.ShadowCastingSetting.On
                : GeometryInstance3D.ShadowCastingSetting.Off,
            CustomAabb = new Aabb(
                new Vector3(-CellSizeMeters, -1f, -CellSizeMeters),
                new Vector3(CellSizeMeters * 2f, 22f, CellSizeMeters * 2f)),
            VisibilityRangeBegin = 0f,
            VisibilityRangeEnd = 118f,
            VisibilityRangeFadeMode = GeometryInstance3D.VisibilityRangeFadeModeEnum.Disabled
        };

        var branchNode = new MultiMeshInstance3D
        {
            Name = coniferBiome ? "InstancedConiferBranches" : "InstancedBroadleafBranches",
            Multimesh = branches,
            MaterialOverride = _barkMaterial,
            CastShadow = _castTreeShadows
                ? GeometryInstance3D.ShadowCastingSetting.On
                : GeometryInstance3D.ShadowCastingSetting.Off,
            CustomAabb = new Aabb(
                new Vector3(-CellSizeMeters, -1f, -CellSizeMeters),
                new Vector3(CellSizeMeters * 2f, 20f, CellSizeMeters * 2f)),
            VisibilityRangeBegin = 0f,
            VisibilityRangeEnd = 118f,
            VisibilityRangeFadeMode = GeometryInstance3D.VisibilityRangeFadeModeEnum.Disabled
        };
        branchNode.AddToGroup("world_foliage", true);
        branchNode.SetMeta("eotr_multimesh_branches", true);
        branchNode.SetMeta("eotr_branch_instance_count", branchInstances);

        var canopyNode = new MultiMeshInstance3D
        {
            Name = coniferBiome ? "InstancedConiferCanopies" : "InstancedBroadleafCanopies",
            Multimesh = canopies,
            MaterialOverride = coniferBiome ? _coniferMaterial : _broadleafMaterial,
            CastShadow = _castTreeShadows
                ? GeometryInstance3D.ShadowCastingSetting.On
                : GeometryInstance3D.ShadowCastingSetting.Off,
            CustomAabb = new Aabb(
                new Vector3(-CellSizeMeters, -1f, -CellSizeMeters),
                new Vector3(CellSizeMeters * 2f, 24f, CellSizeMeters * 2f)),
            VisibilityRangeBegin = 0f,
            VisibilityRangeEnd = 118f,
            VisibilityRangeFadeMode = GeometryInstance3D.VisibilityRangeFadeModeEnum.Disabled
        };
        canopyNode.AddToGroup("world_foliage", true);
        canopyNode.SetMeta("eotr_multimesh_canopy", true);
        canopyNode.SetMeta("eotr_tree_instance_count", result.Trees.Length);

        root.AddChild(trunkNode);
        root.AddChild(branchNode);
        root.AddChild(canopyNode);
        AddChild(root);

        _loaded[request.Key] = new CanopyCell
        {
            Root = root,
            TreeCount = result.Trees.Length,
            BranchCount = branchInstances,
            CanopyCount = canopyInstances
        };
    }

    private static ArrayMesh BuildBroadleafCanopyMesh()
    {
        var vertices = new List<Vector3>(360);
        var normals = new List<Vector3>(360);
        var uv = new List<Vector2>(360);

        for (int leaf = 0; leaf < 12; leaf++)
        {
            float angle = Mathf.Tau * leaf / 12f;
            Vector3 radial = new(MathF.Cos(angle), 0f, MathF.Sin(angle));
            Vector3 tangent = new(-radial.Z, 0f, radial.X);
            float tier = .12f + (leaf % 4) * .085f;
            float reach = .58f + (leaf % 3) * .12f;
            Vector3 root = radial * .16f + Vector3.Up * (tier - .08f);
            Vector3 middle = radial * (reach * .56f) +
                Vector3.Up * (tier + .08f) + tangent * .10f;
            Vector3 tip = radial * reach + Vector3.Up * (tier + .22f) +
                tangent * (.12f + (leaf % 2) * .04f);
            float width = .13f + (leaf % 3) * .025f;
            Vector3 rootLeft = root - tangent * (width * .36f);
            Vector3 rootRight = root + tangent * (width * .36f);
            Vector3 midLeft = middle - tangent * width;
            Vector3 midRight = middle + tangent * width;

            AddCanopyTriangle(vertices, normals, uv, rootLeft, midLeft, tip,
                new Vector2(.42f, 0f), new Vector2(.06f, .55f), new Vector2(.5f, 1f));
            AddCanopyTriangle(vertices, normals, uv, rootRight, tip, midRight,
                new Vector2(.58f, 0f), new Vector2(.5f, 1f), new Vector2(.94f, .55f));
            AddCanopyTriangle(vertices, normals, uv, midLeft, middle, midRight,
                new Vector2(.06f, .55f), new Vector2(.5f, .42f), new Vector2(.94f, .55f));

            // A second crossed surface gives each leaf volume from oblique camera angles.
            Vector3 crossMid = middle + radial * .035f - Vector3.Up * .025f;
            Vector3 crossTip = tip + tangent * .075f;
            AddCanopyTriangle(vertices, normals, uv,
                root - tangent * .035f, crossMid, crossTip,
                new Vector2(.46f, 0f), new Vector2(.12f, .52f), new Vector2(.5f, 1f));
            AddCanopyTriangle(vertices, normals, uv,
                root + tangent * .035f, crossTip, crossMid,
                new Vector2(.54f, 0f), new Vector2(.5f, 1f), new Vector2(.88f, .52f));
        }

        var arrays = new Godot.Collections.Array();
        arrays.Resize((int)Mesh.ArrayType.Max);
        arrays[(int)Mesh.ArrayType.Vertex] = vertices.ToArray();
        arrays[(int)Mesh.ArrayType.Normal] = normals.ToArray();
        arrays[(int)Mesh.ArrayType.TexUV] = uv.ToArray();
        var mesh = new ArrayMesh { ResourceName = "EOTR_Instanced_Broadleaf_LeafCluster" };
        mesh.AddSurfaceFromArrays(Mesh.PrimitiveType.Triangles, arrays);
        return mesh;
    }

    private static void AddCanopyTriangle(
        List<Vector3> vertices, List<Vector3> normals, List<Vector2> uv,
        Vector3 a, Vector3 b, Vector3 c, Vector2 uvA, Vector2 uvB, Vector2 uvC)
    {
        Vector3 normal = (b - a).Cross(c - a).Normalized();
        vertices.Add(a); vertices.Add(b); vertices.Add(c);
        normals.Add(normal); normals.Add(normal); normals.Add(normal);
        uv.Add(uvA); uv.Add(uvB); uv.Add(uvC);
    }

    public static bool ValidateLayeredBroadleafCanopyMesh()
    {
        // ArrayMesh is RefCounted in Godot; release the managed reference on
        // return instead of calling Node.Free() on a shared resource.
        ArrayMesh mesh = BuildBroadleafCanopyMesh();
        if (mesh.GetSurfaceCount() != 1)
            return false;

        Godot.Collections.Array arrays = mesh.SurfaceGetArrays(0);
        Vector3[] vertices = arrays[(int)Mesh.ArrayType.Vertex].AsVector3Array();
        Vector2[] uv = arrays[(int)Mesh.ArrayType.TexUV].AsVector2Array();
        return vertices.Length >= 180 && vertices.Length % 3 == 0 &&
            uv.Length == vertices.Length;
    }

    private static void AddBranchInstances(
        MultiMesh multiMesh, int startIndex, TreeInstance tree,
        int branchCount, bool coniferBiome)
    {
        for (int branch = 0; branch < branchCount; branch++)
        {
            float angle = Mathf.Tau * branch / branchCount +
                tree.Yaw + tree.WindPhase * .35f;
            float tier = branch % 2 == 0 ? .52f : .69f;
            float tilt = coniferBiome ? .88f : .62f;
            float length = tree.Height * (coniferBiome ? .145f : .19f);
            float thickness = tree.Width * (coniferBiome ? .13f : .17f);

            // Rotate each branch radially around the trunk; only the trunk's
            // own yaw is inherited through the world-space angle.
            Basis orientation = new Basis(Vector3.Up, angle) *
                new Basis(Vector3.Back, -tilt);
            Basis scaled = orientation.Scaled(
                new Vector3(thickness, length, thickness));
            Vector3 radial = new(Mathf.Sin(angle), 0f, Mathf.Cos(angle));
            Vector3 position = tree.LocalBase +
                Vector3.Up * (tree.Height * tier) +
                radial * (tree.Width * (coniferBiome ? .42f : .58f));

            int instanceIndex = startIndex + branch;
            multiMesh.SetInstanceTransform(instanceIndex, new Transform3D(scaled, position));
            multiMesh.SetInstanceColor(instanceIndex, tree.BarkTint);
            multiMesh.SetInstanceCustomData(instanceIndex,
                new Color(tree.WindPhase + branch * .19f, tree.WindBend, tree.Wetness, 1f));
        }
    }

    private static void AddBroadleafCanopyInstances(
        MultiMesh multiMesh, int startIndex, TreeInstance tree,
        Basis rotation, int clusterCount)
    {
        Vector3[] offsets =
        [
            new(0f, .82f, 0f),
            new(-.52f, .66f, -.08f),
            new(.52f, .66f, -.04f),
            new(-.12f, .68f, .48f),
            new(.12f, .69f, -.48f),
            new(0f, .47f, .03f)
        ];
        Vector3[] scales =
        [
            new(1.03f, .76f, .96f),
            new(.76f, .66f, .74f),
            new(.78f, .67f, .74f),
            new(.76f, .68f, .70f),
            new(.76f, .67f, .70f),
            new(.73f, .62f, .73f)
        ];

        for (int cluster = 0; cluster < clusterCount; cluster++)
        {
            Vector3 offset = rotation * (offsets[cluster] * tree.Width);
            Vector3 clusterScale = scales[cluster] *
                new Vector3(tree.Width * 1.65f, tree.Height * .34f, tree.Width * 1.55f);

            Basis basis = rotation.Scaled(clusterScale);
            Vector3 position = tree.LocalBase + Vector3.Up * (tree.Height * .68f) + offset;
            multiMesh.SetInstanceTransform(startIndex + cluster, new Transform3D(basis, position));
            multiMesh.SetInstanceColor(startIndex + cluster, tree.LeafTint);
            multiMesh.SetInstanceCustomData(startIndex + cluster,
                new Color(tree.WindPhase + cluster * .11f, tree.WindBend, tree.Wetness, 1f));
        }
    }

    private static void AddConiferCanopyInstances(
        MultiMesh multiMesh, int startIndex, TreeInstance tree, Basis rotation)
    {
        float[] heights = [.48f, .62f, .75f, .87f];
        float[] radii = [1.0f, .78f, .57f, .36f];
        for (int layer = 0; layer < heights.Length; layer++)
        {
            float radius = radii[layer] * tree.Width * 2.55f;
            float height = tree.Height * .36f;
            Vector3 scale = new(radius, height, radius);
            Vector3 position = tree.LocalBase + Vector3.Up * (tree.Height * heights[layer]);
            multiMesh.SetInstanceTransform(startIndex + layer,
                new Transform3D(rotation.Scaled(scale), position));
            multiMesh.SetInstanceColor(startIndex + layer, tree.LeafTint);
            multiMesh.SetInstanceCustomData(startIndex + layer,
                new Color(tree.WindPhase + layer * .17f, tree.WindBend, tree.Wetness, 1f));
        }
    }

    private static CanopyBuildResult GenerateCellData(CanopyRequest request)
    {
        var random = new Random(request.Seed);
        float originX = request.Key.X * CellSizeMeters;
        float originZ = request.Key.Y * CellSizeMeters;
        var trees = new List<TreeInstance>(request.TreeBudget);
        TreePalette palette = GetPalette(request.RegionId);

        int attempts = request.TreeBudget * 18 + 48;
        for (int attempt = 0; attempt < attempts && trees.Count < request.TreeBudget; attempt++)
        {
            float x = originX + 2.6f + (float)random.NextDouble() * (CellSizeMeters - 5.2f);
            float z = originZ + 2.6f + (float)random.NextDouble() * (CellSizeMeters - 5.2f);

            if (Math.Abs(x) > request.HalfExtent - .8f ||
                Math.Abs(z) > request.HalfExtent - .8f ||
                !IsTreePointValid(request.RegionId, x, z))
                continue;

            float ground = RegionalFoliageStreamer.SampleTerrainHeight(request.RegionId, x, z);
            float slope = SampleSlope(request.RegionId, x, z);
            if (!float.IsFinite(ground) || !float.IsFinite(slope) ||
                slope > palette.MaximumSlope)
                continue;

            float scale = .82f + (float)random.NextDouble() * .48f;
            float height = request.RegionId == "frostveil"
                ? 7.2f + scale * 3.2f
                : request.RegionId == "drowned_mire"
                    ? 6.4f + scale * 3.5f
                    : request.RegionId == "hollow_citadel"
                        ? 5.5f + scale * 2.1f
                        : 6.0f + scale * 3.1f;
            float width = request.RegionId == "frostveil"
                ? .36f + scale * .17f
                : .42f + scale * .21f;
            float variation = .88f + (float)random.NextDouble() * .23f;

            Color bark = new(
                Mathf.Clamp(palette.Bark.R * variation, 0f, 1f),
                Mathf.Clamp(palette.Bark.G * variation, 0f, 1f),
                Mathf.Clamp(palette.Bark.B * variation, 0f, 1f),
                1f);
            Color leaf = new(
                Mathf.Clamp(palette.Foliage.R * variation, 0f, 1f),
                Mathf.Clamp(palette.Foliage.G * variation, 0f, 1f),
                Mathf.Clamp(palette.Foliage.B * variation, 0f, 1f),
                1f);

            trees.Add(new TreeInstance(
                new Vector3(x - originX, ground + .02f, z - originZ),
                (float)random.NextDouble() * Mathf.Tau,
                height,
                width,
                bark,
                leaf,
                (float)random.NextDouble(),
                .72f + (float)random.NextDouble() * .56f,
                palette.Wetness));
        }

        return new CanopyBuildResult { Trees = trees.ToArray() };
    }

    private static bool IsTreePointValid(string regionId, float x, float z)
    {
        if (!RegionalFoliageStreamer.IsFoliagePointValid(regionId, x, z))
            return false;

        string id = GameCatalog.NormalizeRegionId(regionId);
        if (id == "verdant_reach")
        {
            // Keep the authored shrine, north gate and bridge/riverside approach readable.
            if (DistanceSquared(x, z, 0f, 2.1f) < 7.5f * 7.5f ||
                DistanceSquared(x, z, 0f, 6.6f) < 6.0f * 6.0f)
                return false;

            return DistanceToSegment(x, z, (-3f, -7f), (-4.6f, 7f)) > 4.8f;
        }

        if (id == "hollow_citadel")
        {
            if (DistanceSquared(x, z, 0f, 7f) < 14f * 14f)
                return false;
        }

        return true;
    }

    private static float SampleSlope(string regionId, float x, float z)
    {
        const float step = .55f;
        float dx = (RegionalFoliageStreamer.SampleTerrainHeight(regionId, x + step, z) -
            RegionalFoliageStreamer.SampleTerrainHeight(regionId, x - step, z)) / (step * 2f);
        float dz = (RegionalFoliageStreamer.SampleTerrainHeight(regionId, x, z + step) -
            RegionalFoliageStreamer.SampleTerrainHeight(regionId, x, z - step)) / (step * 2f);
        return MathF.Sqrt(dx * dx + dz * dz);
    }

    public static int GetTreeBudget(string regionId, string preset, int distance)
    {
        string quality = MobilePerformanceProfile.NormalizePreset(preset);
        int radius = RegionalFoliageStreamer.GetChunkRadius(quality);
        if (distance < 0 || distance > radius)
            return 0;

        int baseBudget = quality switch
        {
            "low" => distance == 0 ? 3 : 1,
            "medium" => distance == 0 ? 6 : distance == 1 ? 4 : 2,
            "high" => distance == 0 ? 8 : distance == 1 ? 6 : 3,
            "ultra" => distance == 0 ? 9 : distance == 1 ? 7 : distance == 2 ? 4 : 2,
            _ => distance == 0 ? 5 : distance == 1 ? 3 : 1
        };

        float density = GetPalette(GameCatalog.NormalizeRegionId(regionId)).Density;
        return Math.Max(0, (int)MathF.Round(baseBudget * density));
    }

    public static int GetBranchCount(string regionId) =>
        GameCatalog.NormalizeRegionId(regionId) switch
        {
            "frostveil" => 6,
            "ember_scar" => 4,
            "hollow_citadel" => 4,
            "drowned_mire" => 5,
            _ => 6
        };

    public static int GetCanopyClusterCount(string regionId) =>
        GameCatalog.NormalizeRegionId(regionId) switch
        {
            "frostveil" => 4,
            "ember_scar" => 4,
            "hollow_citadel" => 4,
            _ => 6
        };

    private static TreePalette GetPalette(string regionId) =>
        GameCatalog.NormalizeRegionId(regionId) switch
        {
            "verdant_reach" => new TreePalette(
                new Color(.22f, .085f, .035f),
                new Color(.14f, .34f, .095f),
                1.0f, .22f, .72f),
            "ember_scar" => new TreePalette(
                new Color(.11f, .055f, .035f),
                new Color(.28f, .14f, .065f),
                .58f, .06f, .86f),
            "frostveil" => new TreePalette(
                new Color(.19f, .22f, .24f),
                new Color(.24f, .43f, .48f),
                .76f, .38f, 1.18f),
            "drowned_mire" => new TreePalette(
                new Color(.11f, .075f, .045f),
                new Color(.085f, .25f, .13f),
                .88f, .92f, .78f),
            "hollow_citadel" => new TreePalette(
                new Color(.10f, .075f, .16f),
                new Color(.17f, .12f, .25f),
                .34f, .12f, .82f),
            _ => new TreePalette(
                new Color(.22f, .085f, .035f),
                new Color(.14f, .34f, .095f),
                .8f, .18f, .75f)
        };

    private static bool CellIntersectsRegion(Vector2I key, float halfExtent)
    {
        float minX = key.X * CellSizeMeters;
        float minZ = key.Y * CellSizeMeters;
        return minX <= halfExtent && minX + CellSizeMeters >= -halfExtent &&
            minZ <= halfExtent && minZ + CellSizeMeters >= -halfExtent;
    }

    private static float DistanceSquared(float x, float z, float cx, float cz)
    {
        float dx = x - cx;
        float dz = z - cz;
        return dx * dx + dz * dz;
    }

    private static float DistanceToSegment(
        float x, float z, (float X, float Z) start, (float X, float Z) end)
    {
        float dx = end.X - start.X;
        float dz = end.Z - start.Z;
        float lengthSquared = dx * dx + dz * dz;
        float t = lengthSquared <= .0001f
            ? 0f
            : Math.Clamp(((x - start.X) * dx + (z - start.Z) * dz) / lengthSquared, 0f, 1f);
        return MathF.Sqrt(DistanceSquared(
            x, z, start.X + dx * t, start.Z + dz * t));
    }

    private static int StableSeed(string regionId, int x, int z)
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
}
