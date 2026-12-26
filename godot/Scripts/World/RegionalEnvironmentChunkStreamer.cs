using Godot;
using EchoesOfTheRift.Actors;
using EchoesOfTheRift.Core;
using EchoesOfTheRift.Systems;
using System;
using System.Collections.Generic;
using System.Linq;

namespace EchoesOfTheRift.World;

/// <summary>
/// Streams the four expanded regions' Blender-authored LOD0 cells around the
/// player. Each cell is loaded as a PackedScene on Godot's threaded resource
/// loader; only immutable distance planning is sent to WorkerThreadPool.
/// The region's complete LOD1/LOD2 meshes remain resident as the far-field HLOD.
/// </summary>
public partial class RegionalEnvironmentChunkStreamer : Node3D
{
    public const float CellSizeMeters = 28f;
    public const int CellsPerAxis = 4;
    public const float NearFieldVisibilityMeters = 42f;
    public const float PrefetchRadiusMeters = 54f;
    public const float UnloadRadiusMeters = 64f;

    private const float CellHalfExtent = CellSizeMeters * .5f;
    private const float PlanIntervalSeconds = .20f;
    private const int MaxConcurrentLoads = 2;
    private const int MaxRequestsPerFrame = 1;
    private const int ThreadLoadInProgress = 1;
    private const int ThreadLoadFailed = 2;
    private const int ThreadLoadLoaded = 3;

    private string _regionId = "";
    private bool _configured;
    private bool _shuttingDown;
    private bool _wasCommitted;
    private PlayerCharacter? _player;

    private readonly Dictionary<Vector2I, Node3D> _loadedChunks = new();
    private readonly Dictionary<Vector2I, PendingChunkLoad> _pendingLoads = new();
    private readonly HashSet<Vector2I> _desiredCells = new();
    private readonly HashSet<Vector2I> _queuedCells = new();
    private readonly HashSet<Vector2I> _failedCells = new();
    private readonly Queue<Vector2I> _loadQueue = new();

    private ChunkPlanJob? _activePlan;
    private long _planTaskId = -1;
    private int _streamGeneration = 1;
    private float _planClock;

    public string RegionId => _regionId;
    public int LoadedChunkCount => _loadedChunks.Count;
    public int PendingChunkCount => _pendingLoads.Count + _loadQueue.Count;
    public int DesiredChunkCount => _desiredCells.Count;
    public int FailedChunkCount => _failedCells.Count;
    public string LastLoadFailure { get; private set; } = "";

    private readonly record struct ChunkPlanInput(
        Vector2I Key,
        Vector2 Center,
        bool WasLoaded);

    private readonly record struct PlannedCell(
        Vector2I Key,
        float DistanceSquared);

    private sealed class ChunkPlanResult
    {
        public required PlannedCell[] Cells { get; init; }
    }

    private sealed class ChunkPlanJob
    {
        public required ChunkPlanInput[] Inputs { get; init; }
        public required Vector2 Focus { get; init; }
        public required int Generation { get; init; }
        public ChunkPlanResult? Result { get; set; }
        public string Failure { get; set; } = "";
    }

    private sealed class PendingChunkLoad
    {
        public required string ResourcePath { get; init; }
        public int Generation { get; init; }
    }

    public void ConfigureRegion(string regionId)
    {
        if (IsInsideTree())
            throw new InvalidOperationException(
                "Environment chunk streamer must be configured before entering the scene tree.");

        _regionId = GameCatalog.NormalizeRegionId(regionId);
        if (_regionId == "verdant_reach" ||
            !RegionSceneCatalog.TryGetDefinition(_regionId, out _))
            throw new ArgumentException(
                $"Region '{regionId}' does not have the additive 4x4 AAA chunk source.",
                nameof(regionId));

        _configured = true;
    }

    public override void _Ready()
    {
        if (!_configured || !RegionSceneCatalog.HasSpatialChunks(_regionId))
        {
            LastLoadFailure =
                $"The complete 4x4 original Blender LOD0 chunk batch is unavailable for '{_regionId}'.";
            GD.PushError("[EOTR][WORLD_STREAM] " + LastLoadFailure);
            SetProcess(false);
            return;
        }

        AddToGroup("regional_environment_chunk_streamers");
        ProcessPriority = 25;
        SetProcess(true);
        GD.Print(
            $"[EOTR][WORLD_STREAM] {_regionId}: 4x4 authored LOD0 cells, " +
            $"HLOD visible from {NearFieldVisibilityMeters:0}m, " +
            $"prefetch={PrefetchRadiusMeters:0}m, unload={UnloadRadiusMeters:0}m.");
    }

    public override void _Process(double delta)
    {
        if (_shuttingDown)
            return;

        PollDistancePlan();
        PollChunkLoads();

        if (!IsCommittedRegion)
        {
            if (_wasCommitted)
                DeactivateRegion();
            return;
        }

        if (!_wasCommitted)
        {
            _wasCommitted = true;
            _streamGeneration++;
            _planClock = PlanIntervalSeconds;
        }

        _planClock += (float)delta;
        if (_planClock >= PlanIntervalSeconds)
        {
            _planClock = 0f;
            StartDistancePlan();
        }

        StartQueuedLoads();
    }

    private bool IsCommittedRegion
    {
        get
        {
            WorldService? service = WorldService.Instance;
            if (service is null || !GodotObject.IsInstanceValid(service))
                return false;

            return GameCatalog.NormalizeRegionId(service.CurrentRegion.Id) == _regionId;
        }
    }

    public static Vector2 GetCellCenter(int cellX, int cellY)
    {
        if (cellX < 0 || cellX >= CellsPerAxis ||
            cellY < 0 || cellY >= CellsPerAxis)
            throw new ArgumentOutOfRangeException(
                nameof(cellX), "Chunk coordinates must be within the authored 4x4 grid.");

        return new Vector2(
            (cellX - 1.5f) * CellSizeMeters,
            (cellY - 1.5f) * CellSizeMeters);
    }

    public static Vector2I GetCellKey(Vector2 localPosition)
    {
        int x = Mathf.Clamp(
            Mathf.FloorToInt((localPosition.X + 56f) / CellSizeMeters),
            0, CellsPerAxis - 1);
        int y = Mathf.Clamp(
            Mathf.FloorToInt((localPosition.Y + 56f) / CellSizeMeters),
            0, CellsPerAxis - 1);
        return new Vector2I(x, y);
    }

    public static float DistanceSquaredToCellBounds(
        Vector2 localPosition, int cellX, int cellY)
    {
        Vector2 center = GetCellCenter(cellX, cellY);
        float dx = MathF.Max(MathF.Abs(localPosition.X - center.X) - CellHalfExtent, 0f);
        float dy = MathF.Max(MathF.Abs(localPosition.Y - center.Y) - CellHalfExtent, 0f);
        return dx * dx + dy * dy;
    }

    private void StartDistancePlan()
    {
        if (_planTaskId >= 0 || !_wasCommitted || !IsCommittedRegion)
            return;

        if (_player is null ||
            !GodotObject.IsInstanceValid(_player) ||
            !_player.IsInsideTree())
            _player = GetTree().GetFirstNodeInGroup("player") as PlayerCharacter;

        if (_player is null ||
            !GodotObject.IsInstanceValid(_player) ||
            !_player.IsInsideTree())
            return;

        Vector3 localPlayer = ToLocal(_player.GlobalPosition);
        Vector2 focus = new(localPlayer.X, localPlayer.Z);
        var inputs = new ChunkPlanInput[CellsPerAxis * CellsPerAxis];
        int index = 0;

        for (int cellY = 0; cellY < CellsPerAxis; cellY++)
        {
            for (int cellX = 0; cellX < CellsPerAxis; cellX++)
            {
                var key = new Vector2I(cellX, cellY);
                inputs[index++] = new ChunkPlanInput(
                    key,
                    GetCellCenter(cellX, cellY),
                    _loadedChunks.ContainsKey(key));
            }
        }

        var job = new ChunkPlanJob
        {
            Inputs = inputs,
            Focus = focus,
            Generation = _streamGeneration
        };

        try
        {
            _activePlan = job;
            _planTaskId = WorkerThreadPool.AddTask(
                Callable.From(() => CalculatePlanOnWorker(job)),
                highPriority: false,
                description: $"EOTR {_regionId} immutable LOD0 chunk distance plan");
        }
        catch (Exception exception)
        {
            _activePlan = null;
            _planTaskId = -1;
            LastLoadFailure = "Could not queue the regional chunk distance plan: " + exception.Message;
            GD.PushError("[EOTR][WORLD_STREAM] " + LastLoadFailure);
        }
    }

    /// <summary>
    /// Worker-only function. It reads value snapshots and writes a value result;
    /// it never reads a scene node, resource, physics server or RenderingServer.
    /// </summary>
    private static void CalculatePlanOnWorker(ChunkPlanJob job)
    {
        try
        {
            var candidates = new List<PlannedCell>(job.Inputs.Length);
            float prefetchSquared = PrefetchRadiusMeters * PrefetchRadiusMeters;
            float unloadSquared = UnloadRadiusMeters * UnloadRadiusMeters;

            foreach (ChunkPlanInput input in job.Inputs)
            {
                float dx = MathF.Max(
                    MathF.Abs(job.Focus.X - input.Center.X) - CellHalfExtent, 0f);
                float dz = MathF.Max(
                    MathF.Abs(job.Focus.Y - input.Center.Y) - CellHalfExtent, 0f);
                float distanceSquared = dx * dx + dz * dz;
                float limit = input.WasLoaded ? unloadSquared : prefetchSquared;

                if (distanceSquared <= limit)
                    candidates.Add(new PlannedCell(input.Key, distanceSquared));
            }

            candidates.Sort((left, right) =>
            {
                int distance = left.DistanceSquared.CompareTo(right.DistanceSquared);
                if (distance != 0)
                    return distance;

                int row = left.Key.Y.CompareTo(right.Key.Y);
                return row != 0 ? row : left.Key.X.CompareTo(right.Key.X);
            });

            job.Result = new ChunkPlanResult { Cells = candidates.ToArray() };
        }
        catch (Exception exception)
        {
            job.Failure = exception.ToString();
        }
    }

    private void PollDistancePlan()
    {
        if (_planTaskId < 0 || _activePlan is null ||
            !WorkerThreadPool.IsTaskCompleted(_planTaskId))
            return;

        Error wait = WorkerThreadPool.WaitForTaskCompletion(_planTaskId);
        ChunkPlanJob job = _activePlan;
        _activePlan = null;
        _planTaskId = -1;

        if (wait != Error.Ok || job.Result is null)
        {
            LastLoadFailure = "Regional chunk distance plan failed: " + job.Failure;
            GD.PushError("[EOTR][WORLD_STREAM] " + LastLoadFailure);
            return;
        }

        if (!_wasCommitted || job.Generation != _streamGeneration ||
            !IsCommittedRegion)
            return;

        _desiredCells.Clear();
        _loadQueue.Clear();
        _queuedCells.Clear();

        foreach (PlannedCell cell in job.Result.Cells)
        {
            _desiredCells.Add(cell.Key);
            if (!_loadedChunks.ContainsKey(cell.Key) &&
                !_pendingLoads.ContainsKey(cell.Key) &&
                !_failedCells.Contains(cell.Key))
            {
                _loadQueue.Enqueue(cell.Key);
                _queuedCells.Add(cell.Key);
            }
        }

        Vector2I[] stale = _loadedChunks.Keys
            .Where(key => !_desiredCells.Contains(key))
            .ToArray();

        foreach (Vector2I key in stale)
        {
            if (_loadedChunks.Remove(key, out Node3D? root) &&
                GodotObject.IsInstanceValid(root))
                root.QueueFree();
        }
    }

    private void StartQueuedLoads()
    {
        if (!_wasCommitted || !IsCommittedRegion)
            return;

        int startedThisFrame = 0;
        while (_pendingLoads.Count < MaxConcurrentLoads &&
               _loadQueue.Count > 0 &&
               startedThisFrame < MaxRequestsPerFrame)
        {
            Vector2I key = _loadQueue.Dequeue();
            _queuedCells.Remove(key);

            if (!_desiredCells.Contains(key) ||
                _loadedChunks.ContainsKey(key) ||
                _pendingLoads.ContainsKey(key) ||
                _failedCells.Contains(key))
                continue;

            if (!RegionSceneCatalog.TryGetChunkScenePath(
                    _regionId, key.X, key.Y, out string path))
            {
                FailCell(key, "No authored PackedScene path exists in RegionSceneCatalog.");
                continue;
            }

            Error request = ResourceLoader.LoadThreadedRequest(
                path, "PackedScene", useSubThreads: false);

            if (request != Error.Ok)
            {
                FailCell(key, $"Threaded resource request failed for '{path}': {request}");
                continue;
            }

            _pendingLoads.Add(key, new PendingChunkLoad
            {
                ResourcePath = path,
                Generation = _streamGeneration
            });
            startedThisFrame++;
        }
    }

    private void PollChunkLoads()
    {
        if (_pendingLoads.Count == 0)
            return;

        foreach (KeyValuePair<Vector2I, PendingChunkLoad> pair in _pendingLoads.ToArray())
        {
            Vector2I key = pair.Key;
            PendingChunkLoad pending = pair.Value;
            ResourceLoader.ThreadLoadStatus status =
                ResourceLoader.LoadThreadedGetStatus(pending.ResourcePath);

            if ((int)status == ThreadLoadInProgress)
                continue;

            _pendingLoads.Remove(key);

            if ((int)status != ThreadLoadLoaded)
            {
                FailCell(key,
                    $"Godot could not load authored chunk '{pending.ResourcePath}' (status={(int)status}).");
                continue;
            }

            PackedScene? packed =
                ResourceLoader.LoadThreadedGet(pending.ResourcePath) as PackedScene;
            if (packed is null)
            {
                FailCell(key,
                    $"The imported chunk '{pending.ResourcePath}' is not a PackedScene.");
                continue;
            }

            // A request can finish after the player leaves the cell. Do not
            // instantiate stale geometry; its HLOD remains the correct far view.
            if (!_wasCommitted ||
                pending.Generation != _streamGeneration ||
                !_desiredCells.Contains(key) ||
                !IsCommittedRegion)
            {
                // The asynchronous request completed after this cell became stale.
                // Release its temporary PackedScene wrapper even though no scene
                // instance will be created.
                packed.Dispose();
                continue;
            }

            Node? instance = null;
            try
            {
                instance = packed.Instantiate();
            }
            finally
            {
                packed.Dispose();
            }
            if (instance is not Node3D chunkRoot)
            {
                instance?.QueueFree();
                FailCell(key,
                    $"Authored LOD0 chunk '{pending.ResourcePath}' must have a Node3D root.");
                continue;
            }

            int geometryCount = CountGeometry(chunkRoot);
            if (geometryCount <= 0)
            {
                chunkRoot.Free();
                FailCell(key,
                    $"Authored LOD0 chunk '{pending.ResourcePath}' contains no render geometry.");
                continue;
            }

            chunkRoot.Name = $"StreamedLOD0_{_regionId}_{key.X}_{key.Y}";
            chunkRoot.AddToGroup("regional_environment_chunks");
            chunkRoot.SetMeta("eotr_region_id", _regionId);
            chunkRoot.SetMeta("eotr_chunk_x", key.X);
            chunkRoot.SetMeta("eotr_chunk_y", key.Y);
            AddChild(chunkRoot);

            DrownedMireHutBindingSummary mireBindings =
                DrownedMireHutGameplayComposer.BindChunk(
                    chunkRoot, this, _regionId, key.X, key.Y);
            if (mireBindings.TreasureCaches > 0 || mireBindings.CraftingStations > 0)
            {
                GD.Print(
                    $"[EOTR][MIRE_GAMEPLAY] LOD0 cell ({key.X},{key.Y}): " +
                    $"{mireBindings.TreasureCaches} source chests and " +
                    $"{mireBindings.CraftingStations} source crafting tables bound.");
            }

            _loadedChunks[key] = chunkRoot;

            GD.Print(
                $"[EOTR][WORLD_STREAM] {_regionId} LOD0 cell ({key.X},{key.Y}) ready; " +
                $"geometry={geometryCount}, loaded={_loadedChunks.Count}.");
        }
    }

    private void DeactivateRegion()
    {
        _wasCommitted = false;
        _streamGeneration++;
        _planClock = 0f;
        _desiredCells.Clear();
        _loadQueue.Clear();
        _queuedCells.Clear();

        foreach (Node3D root in _loadedChunks.Values)
        {
            if (GodotObject.IsInstanceValid(root))
                root.QueueFree();
        }
        _loadedChunks.Clear();
    }

    private void FailCell(Vector2I key, string reason)
    {
        _failedCells.Add(key);
        LastLoadFailure = $"{_regionId} chunk ({key.X},{key.Y}): {reason}";
        GD.PushError("[EOTR][WORLD_STREAM] " + LastLoadFailure);
    }

    private static int CountGeometry(Node root)
    {
        int count = root is GeometryInstance3D ? 1 : 0;
        foreach (Node child in root.GetChildren())
            count += CountGeometry(child);
        return count;
    }

    public override void _ExitTree()
    {
        _shuttingDown = true;

        if (_planTaskId >= 0)
        {
            WorkerThreadPool.WaitForTaskCompletion(_planTaskId);
            _planTaskId = -1;
            _activePlan = null;
        }

        _pendingLoads.Clear();
        _loadQueue.Clear();
        _queuedCells.Clear();
        _desiredCells.Clear();
        _loadedChunks.Clear();
    }
}
