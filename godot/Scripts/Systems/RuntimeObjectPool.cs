using Godot;
using System;
using System.Collections.Generic;
using System.Threading.Tasks;

namespace EchoesOfTheRift.Systems;

/// <summary>
/// Reuses scene instances by stable resource key. Pooled instances have processing,
/// visibility and collision disabled while stored. Components can reset their own state
/// through IPooledObject callbacks.
/// </summary>
public partial class RuntimeObjectPool : Node
{
    public static RuntimeObjectPool Instance { get; private set; } = null!;

    [Export(PropertyHint.Range, "1,64,1")]
    public int MaximumRetainedPerScene { get; set; } = 16;

    private readonly Dictionary<string, Queue<Node>> _available = new(StringComparer.Ordinal);
    private readonly Dictionary<string, PackedScene> _scenes = new(StringComparer.Ordinal);
    private readonly Dictionary<ulong, string> _sceneKeyByInstance = new();
    private readonly Dictionary<ulong, int> _leaseByInstance = new();
    private readonly Dictionary<ulong, ActivationSnapshot> _snapshots = new();
    private readonly HashSet<ulong> _storedInstances = new();
    private readonly HashSet<ulong> _activeInstances = new();

    private Node _storageRoot = null!;
    private int _nextLeaseId;

    public int ActiveCount => _activeInstances.Count;
    public int RetainedCount => _storedInstances.Count;
    public int CachedSceneCount => _scenes.Count;

    public int AvailableCount
    {
        get
        {
            int total = 0;
            foreach (Queue<Node> queue in _available.Values) total += queue.Count;
            return total;
        }
    }

    public override void _EnterTree() => Instance = this;

    public override void _Ready()
    {
        _storageRoot = new Node { Name = "Inactive Pooled Instances" };
        AddChild(_storageRoot);
    }

    public T? Rent<T>(
        string poolKey,
        PackedScene scene,
        Node parent,
        Transform3D? globalTransform = null) where T : Node
    {
        if (string.IsNullOrWhiteSpace(poolKey) || scene is null || parent is null ||
            !GodotObject.IsInstanceValid(parent) || !scene.CanInstantiate())
        {
            GD.PushWarning("[EOTR Pool] Rent rejected: invalid key, scene or parent.");
            return null;
        }

        if (_scenes.TryGetValue(poolKey, out PackedScene? registered) && registered != scene)
        {
            GD.PushError($"[EOTR Pool] Key '{poolKey}' was reused for a different PackedScene.");
            return null;
        }
        _scenes[poolKey] = scene;

        if (!_available.TryGetValue(poolKey, out Queue<Node>? queue))
        {
            queue = new Queue<Node>();
            _available.Add(poolKey, queue);
        }

        Node? instance = null;
        while (queue.Count > 0 && instance is null)
        {
            Node candidate = queue.Dequeue();
            ulong candidateId = candidate.GetInstanceId();
            if (!GodotObject.IsInstanceValid(candidate))
            {
                _storedInstances.Remove(candidateId);
                _snapshots.Remove(candidateId);
                _sceneKeyByInstance.Remove(candidateId);
                _leaseByInstance.Remove(candidateId);
                continue;
            }

            _storedInstances.Remove(candidateId);
            instance = candidate;
        }

        bool reused = instance is not null;
        if (instance is null)
        {
            instance = scene.Instantiate();
            parent.AddChild(instance);
            ulong newId = instance.GetInstanceId();
            _sceneKeyByInstance[newId] = poolKey;
            _snapshots[newId] = CaptureSnapshot(instance);
        }
        else
        {
            instance.Reparent(parent, true);
            RestoreSnapshot(instance);
        }

        if (instance is Node3D spatial && globalTransform.HasValue)
            spatial.GlobalTransform = globalTransform.Value;

        ulong id = instance.GetInstanceId();
        _leaseByInstance[id] = NextLeaseId();
        _activeInstances.Add(id);

        if (instance is IPooledObject pooled)
        {
            try
            {
                pooled.OnPoolRent();
            }
            catch (Exception exception)
            {
                GD.PushError($"[EOTR Pool] OnPoolRent failed for '{poolKey}': {exception}");
                Return(instance);
                return null;
            }
        }

        if (!reused && instance is Node3D newSpatial && globalTransform.HasValue)
            newSpatial.GlobalTransform = globalTransform.Value;

        return instance as T;
    }

    public bool Return(Node? instance)
    {
        if (instance is null || !GodotObject.IsInstanceValid(instance)) return false;

        ulong id = instance.GetInstanceId();
        if (_storedInstances.Contains(id)) return false;
        if (!_sceneKeyByInstance.TryGetValue(id, out string? poolKey) ||
            !_available.TryGetValue(poolKey, out Queue<Node>? queue))
            return false;

        if (instance is IPooledObject pooled)
        {
            try
            {
                pooled.OnPoolReturn();
            }
            catch (Exception exception)
            {
                GD.PushError($"[EOTR Pool] OnPoolReturn failed for '{poolKey}': {exception}");
            }
        }

        _activeInstances.Remove(id);
        if (queue.Count >= Math.Max(1, MaximumRetainedPerScene))
        {
            ForgetInstance(instance);
            instance.QueueFree();
            return true;
        }

        StopTransientAudio(instance);
        DisableSnapshot(instance);

        if (instance.GetParent() is not null)
            instance.Reparent(_storageRoot, false);

        _storedInstances.Add(id);
        queue.Enqueue(instance);
        return true;
    }

    /// <summary>
    /// Delayed release is lease-safe: an old timer cannot return an instance that
    /// has already been rented for a newer projectile or effect.
    /// </summary>
    public async Task<bool> ReturnAfterAsync(Node? instance, double delaySeconds)
    {
        if (instance is null || !GodotObject.IsInstanceValid(instance)) return false;
        ulong id = instance.GetInstanceId();
        int lease = _leaseByInstance.GetValueOrDefault(id, -1);
        if (lease < 0 || _storedInstances.Contains(id)) return false;

        float delay = (float)Math.Max(0, double.IsFinite(delaySeconds) ? delaySeconds : 0);
        await ToSignal(GetTree().CreateTimer(
            delay, processAlways: false, processInPhysics: false, ignoreTimeScale: true),
            SceneTreeTimer.SignalName.Timeout);

        if (!GodotObject.IsInstanceValid(instance) ||
            _leaseByInstance.GetValueOrDefault(id, -1) != lease ||
            _storedInstances.Contains(id))
            return false;

        return Return(instance);
    }

    /// <summary>
    /// Instantiates a pooled scene during a loading/menu phase, allows one frame for
    /// Godot's Mobile/Forward+ pipeline system to observe it, then stores it inactive.
    /// This complements Godot's automatic ubershader/pipeline precompilation.
    /// </summary>
    public async Task<bool> WarmSceneAsync<T>(
        string poolKey, PackedScene scene, Node parent) where T : Node
    {
        T? instance = Rent<T>(poolKey, scene, parent);
        if (instance is null) return false;

        if (instance is Node3D spatial) spatial.Visible = false;
        if (instance is CanvasItem canvas) canvas.Visible = false;
        instance.SetProcess(false);
        instance.SetPhysicsProcess(false);

        // Wait until RenderingServer has processed the frame, not merely until _process begins.
        await ToSignal(RenderingServer.Singleton, new StringName("frame_post_draw"));

        if (!GodotObject.IsInstanceValid(instance)) return false;
        instance.SetProcess(true);
        instance.SetPhysicsProcess(true);
        return Return(instance);
    }

    public int GetLeaseId(Node? instance)
    {
        if (instance is null || !GodotObject.IsInstanceValid(instance)) return -1;
        return _leaseByInstance.GetValueOrDefault(instance.GetInstanceId(), -1);
    }

    private int NextLeaseId()
    {
        unchecked
        {
            _nextLeaseId++;
            if (_nextLeaseId <= 0) _nextLeaseId = 1;
        }
        return _nextLeaseId;
    }

    private static ActivationSnapshot CaptureSnapshot(Node root)
    {
        var snapshot = new ActivationSnapshot();
        foreach (Node node in Traverse(root))
        {
            snapshot.ProcessModes.Add(new ProcessModeState(node, node.ProcessMode));

            if (node is CollisionObject3D collisionObject)
                snapshot.CollisionObjects.Add(new CollisionObjectState(
                    collisionObject, collisionObject.CollisionLayer, collisionObject.CollisionMask));

            if (node is Area3D area)
                snapshot.Areas.Add(new AreaState(area, area.Monitoring, area.Monitorable));

            if (node is CollisionShape3D shape)
                snapshot.Shapes.Add(new CollisionShapeState(shape, shape.Disabled));

            if (node is GpuParticles3D particles)
                snapshot.Particles.Add(new ParticleState(particles, particles.Emitting));
        }

        if (root is Node3D spatial) snapshot.RootVisible3D = spatial.Visible;
        if (root is CanvasItem canvas) snapshot.RootVisibleCanvas = canvas.Visible;
        return snapshot;
    }

    private void DisableSnapshot(Node root)
    {
        ulong id = root.GetInstanceId();
        if (!_snapshots.TryGetValue(id, out ActivationSnapshot? snapshot)) return;

        foreach (ProcessModeState state in snapshot.ProcessModes)
            if (GodotObject.IsInstanceValid(state.Node))
                state.Node.ProcessMode = ProcessModeEnum.Disabled;

        foreach (CollisionObjectState state in snapshot.CollisionObjects)
        {
            if (!GodotObject.IsInstanceValid(state.Node)) continue;
            state.Node.CollisionLayer = 0;
            state.Node.CollisionMask = 0;
        }

        foreach (AreaState state in snapshot.Areas)
        {
            if (!GodotObject.IsInstanceValid(state.Node)) continue;
            state.Node.Monitoring = false;
            state.Node.Monitorable = false;
        }

        foreach (CollisionShapeState state in snapshot.Shapes)
            if (GodotObject.IsInstanceValid(state.Node))
                state.Node.Disabled = true;

        foreach (ParticleState state in snapshot.Particles)
            if (GodotObject.IsInstanceValid(state.Node))
                state.Node.Emitting = false;

        if (root is Node3D spatial) spatial.Visible = false;
        if (root is CanvasItem canvas) canvas.Visible = false;
    }

    private void RestoreSnapshot(Node root)
    {
        ulong id = root.GetInstanceId();
        if (!_snapshots.TryGetValue(id, out ActivationSnapshot? snapshot)) return;

        foreach (CollisionObjectState state in snapshot.CollisionObjects)
        {
            if (!GodotObject.IsInstanceValid(state.Node)) continue;
            state.Node.CollisionLayer = state.Layer;
            state.Node.CollisionMask = state.Mask;
        }

        foreach (AreaState state in snapshot.Areas)
        {
            if (!GodotObject.IsInstanceValid(state.Node)) continue;
            state.Node.Monitoring = state.Monitoring;
            state.Node.Monitorable = state.Monitorable;
        }

        foreach (CollisionShapeState state in snapshot.Shapes)
            if (GodotObject.IsInstanceValid(state.Node))
                state.Node.Disabled = state.Disabled;

        foreach (ParticleState state in snapshot.Particles)
            if (GodotObject.IsInstanceValid(state.Node))
                state.Node.Emitting = state.Emitting;

        if (root is Node3D spatial) spatial.Visible = snapshot.RootVisible3D;
        if (root is CanvasItem canvas) canvas.Visible = snapshot.RootVisibleCanvas;

        foreach (ProcessModeState state in snapshot.ProcessModes)
            if (GodotObject.IsInstanceValid(state.Node))
                state.Node.ProcessMode = state.Mode;
    }

    private static IEnumerable<Node> Traverse(Node root)
    {
        yield return root;
        foreach (Node child in root.GetChildren())
            foreach (Node descendant in Traverse(child))
                yield return descendant;
    }

    private static void StopTransientAudio(Node root)
    {
        foreach (Node node in Traverse(root))
        {
            switch (node)
            {
                case AudioStreamPlayer player: player.Stop(); break;
                case AudioStreamPlayer2D player2D: player2D.Stop(); break;
                case AudioStreamPlayer3D player3D: player3D.Stop(); break;
            }
        }
    }

    /// <summary>
    /// Removes a pool created for a short-lived test or scene lifetime. The key
    /// must have no active lease; retained instances are queued for deletion and
    /// the cached PackedScene wrapper is released immediately.
    /// </summary>
    public bool ForgetPoolKey(string poolKey)
    {
        if (string.IsNullOrWhiteSpace(poolKey))
            return false;

        bool hasActiveLease = _activeInstances.Any(id =>
            _sceneKeyByInstance.TryGetValue(id, out string? key) &&
            string.Equals(key, poolKey, StringComparison.Ordinal));
        if (hasActiveLease)
            return false;

        int released = 0;
        if (_available.TryGetValue(poolKey, out Queue<Node>? queue))
        {
            while (queue.Count > 0)
            {
                Node instance = queue.Dequeue();
                if (!GodotObject.IsInstanceValid(instance))
                    continue;
                ForgetInstance(instance);
                if (instance.IsInsideTree())
                    instance.QueueFree();
                else
                    instance.Free();
                released++;
            }
            _available.Remove(poolKey);
        }

        if (_scenes.Remove(poolKey, out PackedScene? scene) &&
            GodotObject.IsInstanceValid(scene))
            scene.Dispose();

        GD.Print($"[EOTR][POOL_CLEANUP] key={poolKey}; retainedInstancesReleased={released}.");
        return true;
    }

    /// <summary>
    /// Drops all retained instances and PackedScene wrappers at an application
    /// boundary. Active nodes remain owned by their scene parents and are released
    /// by normal SceneTree teardown; the pool no longer holds managed references.
    /// </summary>
    public int ClearForShutdown()
    {
        int releasedInstances = 0;
        foreach (Queue<Node> queue in _available.Values)
        {
            while (queue.Count > 0)
            {
                Node instance = queue.Dequeue();
                if (!GodotObject.IsInstanceValid(instance))
                    continue;
                ForgetInstance(instance);
                if (instance.IsInsideTree())
                    instance.QueueFree();
                else
                    instance.Free();
                releasedInstances++;
            }
        }

        foreach (PackedScene scene in _scenes.Values)
            if (GodotObject.IsInstanceValid(scene))
                scene.Dispose();

        _available.Clear();
        _scenes.Clear();
        _sceneKeyByInstance.Clear();
        _leaseByInstance.Clear();
        _snapshots.Clear();
        _storedInstances.Clear();
        _activeInstances.Clear();
        GD.Print($"[EOTR][POOL_CLEANUP] shutdown retainedInstancesReleased={releasedInstances}.");
        return releasedInstances;
    }

    private void ForgetInstance(Node instance)
    {
        ulong id = instance.GetInstanceId();
        _storedInstances.Remove(id);
        _activeInstances.Remove(id);
        _sceneKeyByInstance.Remove(id);
        _leaseByInstance.Remove(id);
        _snapshots.Remove(id);
    }

    public override void _ExitTree()
    {
        ClearForShutdown();
        if (Instance == this) Instance = null!;
    }

    private sealed class ActivationSnapshot
    {
        public readonly List<ProcessModeState> ProcessModes = new();
        public readonly List<CollisionObjectState> CollisionObjects = new();
        public readonly List<AreaState> Areas = new();
        public readonly List<CollisionShapeState> Shapes = new();
        public readonly List<ParticleState> Particles = new();
        public bool RootVisible3D = true;
        public bool RootVisibleCanvas = true;
    }

    private readonly record struct ProcessModeState(Node Node, ProcessModeEnum Mode);
    private readonly record struct CollisionObjectState(CollisionObject3D Node, uint Layer, uint Mask);
    private readonly record struct AreaState(Area3D Node, bool Monitoring, bool Monitorable);
    private readonly record struct CollisionShapeState(CollisionShape3D Node, bool Disabled);
    private readonly record struct ParticleState(GpuParticles3D Node, bool Emitting);
}

public interface IPooledObject
{
    void OnPoolRent();
    void OnPoolReturn();
}
