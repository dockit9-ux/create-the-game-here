using Godot;
using EchoesOfTheRift.Actors;
using EchoesOfTheRift.Combat;

namespace EchoesOfTheRift.World;

/// <summary>
/// Port of Unity EnvironmentalHazard: trigger-only overlap, immediate first damage
/// on entry, subsequent interval damage, no further hits after exit, and an
/// independently tracked movement slow while the player remains inside.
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
        DamagePerTick = SanitizeDamage(DamagePerTick);
        TickInterval = SanitizeInterval(TickInterval);
        SlowMultiplier = SanitizeSlow(SlowMultiplier);
        Monitorable = true;
        Monitoring = true;
    }

    /// <summary>
    /// Unity-compatible runtime configuration. The Area3D itself is the Godot
    /// trigger volume, so collision-layer/mask semantics are established here.
    /// </summary>
    public void Configure(float damage, float interval)
    {
        DamagePerTick = SanitizeDamage(damage);
        TickInterval = SanitizeInterval(interval);
        CollisionLayer = 0;
        CollisionMask = 1;
        Monitoring = true;
        Monitorable = true;
    }

    private static float SanitizeDamage(float value) =>
        float.IsFinite(value) ? Math.Max(0f, value) : 0f;

    private static float SanitizeInterval(float value) =>
        float.IsFinite(value) ? Math.Max(.1f, value) : .75f;

    private static float SanitizeSlow(float value) =>
        float.IsFinite(value) ? Math.Clamp(value, .1f, 1f) : 1f;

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
            if (instance is PlayerCharacter player &&
                GodotObject.IsInstanceValid(player) &&
                player.IsInsideTree() &&
                player.IsAlive)
            {
                ApplyDamageTick(player);
                _tickTimers[id] = TickInterval;
            }
            else
            {
                _tickTimers.Remove(id);
                if (instance is PlayerCharacter stalePlayer &&
                    GodotObject.IsInstanceValid(stalePlayer))
                    stalePlayer.ClearEnvironmentalSlow(SlowKey);
            }
        }
    }

    private void OnBodyEntered(Node3D body)
    {
        if (body is not PlayerCharacter player || !player.IsAlive)
            return;

        player.ApplyEnvironmentalSlow(SlowKey, SlowMultiplier);

        // Unity's OnTriggerStay damages on its first active physics step.
        // Apply that first tick at entry, then schedule the next tick for the
        // full authored interval; do not insert an artificial startup delay.
        ApplyDamageTick(player);
        _tickTimers[body.GetInstanceId()] = TickInterval;
    }

    private void ApplyDamageTick(PlayerCharacter player)
    {
        float damage = SanitizeDamage(DamagePerTick);
        if (damage <= 0f || !player.IsAlive)
            return;

        Vector3 incomingDirection = player.GlobalPosition - GlobalPosition;
        incomingDirection.Y = 0f;
        player.ReceiveDamage(new DamageInfo(
            damage,
            GlobalPosition,
            incomingDirection,
            this));
    }

    private void OnBodyExited(Node3D body)
    {
        _tickTimers.Remove(body.GetInstanceId());
        if (body is PlayerCharacter player && GodotObject.IsInstanceValid(player))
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
