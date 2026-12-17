using Godot;
using EchoesOfTheRift.Core;
using EchoesOfTheRift.Actors;
using EchoesOfTheRift.Systems;

namespace EchoesOfTheRift.World;

/// <summary>
/// Distance-budgets original regional actors for Android. WorkerThreadPool only
/// evaluates immutable position snapshots; all Godot node/physics/visibility
/// changes are applied on the main thread after the task completes.
/// </summary>
public partial class RegionActorStreamingManager : Node
{
    [Export(PropertyHint.Range, "8,80,1")]
    public float FullSimulationRadius { get; set; } = 38f;

    [Export(PropertyHint.Range, "20,140,1")]
    public float VisibilityRadius { get; set; } = 72f;

    [Export(PropertyHint.Range, ".1,2,.05")]
    public float UpdateIntervalSeconds { get; set; } = .45f;

    private readonly record struct Candidate(
        ulong InstanceId,
        Vector3 Position,
        bool KeepActive);

    private Candidate[] _pendingCandidates = [];
    private readonly HashSet<ulong> _managedInstanceIds = new();
    private bool[] _pendingVisible = [];
    private bool[] _pendingSimulation = [];
    private long _workerTaskId = -1;
    private double _updateClock;

    public int LastTrackedActorCount { get; private set; }
    public int LastVisibleActorCount { get; private set; }
    public int LastSimulatedActorCount { get; private set; }

    private bool IsActiveRegion
    {
        get
        {
            if (GetParent() is not WorldBuilder builder ||
                WorldService.Instance is null ||
                !GodotObject.IsInstanceValid(WorldService.Instance))
                return false;

            return GameCatalog.NormalizeRegionId(builder.ActiveRegionId) ==
                GameCatalog.NormalizeRegionId(WorldService.Instance.CurrentRegion.Id);
        }
    }

    public override void _Ready()
    {
        AddToGroup("region_actor_streamers");
        ProcessPriority = 40;
        SetProcess(true);
        GD.Print($"[EOTR][STREAM] Actor streaming ready: " +
            $"simulation radius={FullSimulationRadius:0}m, visibility radius={VisibilityRadius:0}m, " +
            $"worker interval={UpdateIntervalSeconds:0.00}s.");
    }

    public override void _Process(double delta)
    {
        if (GetTree().Paused || !IsActiveRegion)
            return;

        if (_workerTaskId >= 0)
        {
            if (!WorkerThreadPool.IsTaskCompleted(_workerTaskId))
                return;

            WorkerThreadPool.WaitForTaskCompletion(_workerTaskId);
            _workerTaskId = -1;
            ApplyCompletedSnapshot();
            return;
        }

        _updateClock += delta;
        if (_updateClock < Math.Max(.1f, UpdateIntervalSeconds))
            return;

        _updateClock = 0;
        StartSnapshotTask();
    }

    private void StartSnapshotTask()
    {
        PlayerCharacter? player = GetTree().GetFirstNodeInGroup("player") as PlayerCharacter;
        if (player is null || !GodotObject.IsInstanceValid(player) || !player.IsInsideTree())
            return;

        var candidates = new List<Candidate>();
        _managedInstanceIds.Clear();
        AddCandidates("enemies", candidates);
        AddCandidates("npcs", candidates);
        AddCandidates("shopkeepers", candidates);

        if (candidates.Count == 0)
        {
            LastTrackedActorCount = 0;
            LastVisibleActorCount = 0;
            LastSimulatedActorCount = 0;
            return;
        }

        Candidate[] snapshot = candidates.ToArray();
        Vector3 playerPosition = player.GlobalPosition;
        float simulationRadiusSquared = Math.Max(8f, FullSimulationRadius) *
            Math.Max(8f, FullSimulationRadius);
        float visibilityRadius = Math.Max(FullSimulationRadius, VisibilityRadius);
        float visibilityRadiusSquared = visibilityRadius * visibilityRadius;

        _pendingCandidates = snapshot;
        _pendingVisible = new bool[snapshot.Length];
        _pendingSimulation = new bool[snapshot.Length];

        // The worker reads only immutable value data. It never calls Godot APIs,
        // accesses scene nodes, or touches the physics server.
        _workerTaskId = WorkerThreadPool.AddTask(Callable.From(() =>
            CalculateDistanceBudget(
                snapshot,
                playerPosition,
                simulationRadiusSquared,
                visibilityRadiusSquared,
                _pendingVisible,
                _pendingSimulation)),
            false,
            "EOTR Android regional actor distance budget");
    }

    private void AddCandidates(string group, List<Candidate> candidates)
    {
        foreach (Node node in GetTree().GetNodesInGroup(group))
        {
            if (node is not Node3D ||
                node is not IRegionStreamable streamable ||
                !GodotObject.IsInstanceValid(node) ||
                !node.IsInsideTree())
                continue;

            ulong instanceId = node.GetInstanceId();
            _managedInstanceIds.Add(instanceId);
            candidates.Add(new Candidate(
                instanceId,
                streamable.StreamWorldPosition,
                streamable.KeepStreamActive));
        }
    }

    private static void CalculateDistanceBudget(
        Candidate[] candidates,
        Vector3 playerPosition,
        float simulationRadiusSquared,
        float visibilityRadiusSquared,
        bool[] visible,
        bool[] simulationEnabled)
    {
        for (int index = 0; index < candidates.Length; index++)
        {
            Candidate candidate = candidates[index];
            Vector3 offset = candidate.Position - playerPosition;
            float distanceSquared =
                offset.X * offset.X + offset.Y * offset.Y + offset.Z * offset.Z;

            bool simulate = candidate.KeepActive ||
                distanceSquared <= simulationRadiusSquared;
            bool show = candidate.KeepActive ||
                distanceSquared <= visibilityRadiusSquared;

            simulationEnabled[index] = simulate;
            visible[index] = show;
        }
    }

    private void ApplyCompletedSnapshot()
    {
        int visibleCount = 0;
        int simulationCount = 0;
        int count = Math.Min(_pendingCandidates.Length,
            Math.Min(_pendingVisible.Length, _pendingSimulation.Length));

        for (int index = 0; index < count; index++)
        {
            Candidate candidate = _pendingCandidates[index];
            Node? node = GodotObject.InstanceFromId(candidate.InstanceId) as Node;
            if (node is not Node3D ||
                node is not IRegionStreamable streamable ||
                !GodotObject.IsInstanceValid(node) ||
                !node.IsInsideTree())
                continue;

            bool show = _pendingVisible[index] || candidate.KeepActive;
            bool simulate = _pendingSimulation[index] || candidate.KeepActive;
            streamable.SetStreamingState(show, simulate);
            if (show) visibleCount++;
            if (simulate) simulationCount++;
        }

        LastTrackedActorCount = count;
        LastVisibleActorCount = visibleCount;
        LastSimulatedActorCount = simulationCount;

        if (count > 0)
            GD.Print($"[EOTR][STREAM] Actors tracked={count}, visible={visibleCount}, " +
                $"full simulation={simulationCount}.");
    }

    public override void _ExitTree()
    {
        if (_workerTaskId >= 0)
        {
            WorkerThreadPool.WaitForTaskCompletion(_workerTaskId);
            _workerTaskId = -1;
        }

        // Restore all still-live actors when their region is being removed or the
        // manager is detached, so later reuse never inherits an inactive state.
        foreach (ulong instanceId in _managedInstanceIds)
        {
            Node? node = GodotObject.InstanceFromId(instanceId) as Node;
            if (node is IRegionStreamable streamable &&
                GodotObject.IsInstanceValid(node) &&
                node.IsInsideTree())
                streamable.SetStreamingState(true, true);
        }
        _managedInstanceIds.Clear();
    }
}
