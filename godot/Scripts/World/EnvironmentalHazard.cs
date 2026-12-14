using Godot;
using EchoesOfTheRift.Actors;

namespace EchoesOfTheRift.World;

/// <summary>
/// Port of Unity EnvironmentalHazard: per-player interval damage, immediate first
/// tick on entry, no hits after exit, and an optional movement slow while overlapping.
/// </summary>
public partial class EnvironmentalHazard : Area3D
{
    [Export] public string HazardId { get; set; } = "hazard.generic";
    [Export] public float DamagePerTick { get; set; } = 8f;
    [Export(PropertyHint.Range, "0.1,10,0.05")] public float TickInterval { get; set; } = .75f;
    [Export(PropertyHint.Range, ".1,1,.05")] public float SlowMultiplier { get; set; } = 1f;

    private readonly Dictionary<ulong, double> _tickTimers = new();
    private string SlowKey => $"{HazardId}:{GetInstanceId()}";

    public override void _Ready()
    {
        BodyEntered += OnBodyEntered;
        BodyExited += OnBodyExited;
        CollisionLayer = 0;
        CollisionMask = 1;
    }

    public override void _PhysicsProcess(double delta)
    {
        foreach (ulong id in _tickTimers.Keys.ToArray())
        {
            double remaining = _tickTimers[id] - delta;
            if (remaining > 0)
            {
                _tickTimers[id] = remaining;
                continue;
            }

            Node? instance = GodotObject.InstanceFromId(id) as Node;
            if (instance is PlayerCharacter player && GodotObject.IsInstanceValid(player))
                player.TakeDamage(Math.Max(0, DamagePerTick), GlobalPosition);

            if (instance is null || !GodotObject.IsInstanceValid(instance))
                _tickTimers.Remove(id);
            else
                _tickTimers[id] = Math.Max(.1f, TickInterval);
        }
    }

    private void OnBodyEntered(Node3D body)
    {
        if (body is not PlayerCharacter player) return;
        player.ApplyEnvironmentalSlow(SlowKey, SlowMultiplier);
        // Unity applies the first damage tick immediately when the player enters.
        _tickTimers[body.GetInstanceId()] = .1;
    }

    private void OnBodyExited(Node3D body)
    {
        _tickTimers.Remove(body.GetInstanceId());
        if (body is PlayerCharacter player)
            player.ClearEnvironmentalSlow(SlowKey);
    }

    public override void _ExitTree()
    {
        foreach (ulong id in _tickTimers.Keys.ToArray())
        {
            if (GodotObject.InstanceFromId(id) is PlayerCharacter player &&
                GodotObject.IsInstanceValid(player))
                player.ClearEnvironmentalSlow(SlowKey);
        }
        _tickTimers.Clear();
    }
}
