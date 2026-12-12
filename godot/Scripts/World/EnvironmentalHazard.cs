using Godot;
using EchoesOfTheRift.Actors;

namespace EchoesOfTheRift.World;

public partial class EnvironmentalHazard : Area3D
{
    [Export] public string HazardId { get; set; } = "hazard.generic";
    [Export] public float DamagePerTick { get; set; } = 8f;
    [Export] public float TickInterval { get; set; } = 1f;
    [Export] public float SlowMultiplier { get; set; } = 1f;
    private readonly Dictionary<ulong, double> _tickTimers = new();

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
                player.TakeDamage(DamagePerTick, GlobalPosition);
            if (instance is null || !GodotObject.IsInstanceValid(instance))
                _tickTimers.Remove(id);
            else
                _tickTimers[id] = Math.Max(.1f, TickInterval);
        }
    }

    private void OnBodyEntered(Node3D body)
    {
        if (body is PlayerCharacter)
            _tickTimers[body.GetInstanceId()] = .1;
    }

    private void OnBodyExited(Node3D body) => _tickTimers.Remove(body.GetInstanceId());
}
