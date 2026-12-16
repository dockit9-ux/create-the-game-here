using Godot;

namespace EchoesOfTheRift.Combat;

/// <summary>
/// Godot/C# port of Unity's DamageInfo value contract. Input values are sanitized
/// at the boundary so NaN/Infinity or invalid vectors cannot poison combat state.
/// </summary>
public readonly struct DamageInfo
{
    public float Amount { get; }
    public Vector3 Point { get; }
    public Vector3 Direction { get; }
    public Node3D? Source { get; }
    public bool IsCritical { get; }

    public DamageInfo(float amount, Vector3 point, Vector3 direction,
        Node3D? source, bool isCritical = false)
    {
        Amount = IsFinite(amount) ? Math.Max(0f, amount) : 0f;
        Point = IsFinite(point) ? point : Vector3.Zero;
        Direction = IsFinite(direction) && direction.LengthSquared() > 0.0001f
            ? direction.Normalized()
            : Vector3.Zero;
        Source = source;
        IsCritical = isCritical;
    }

    /// <summary>
    /// Resolves a safe attacker origin for legacy knockback/parry APIs. A live source
    /// node is authoritative; otherwise the sanitized incoming direction is used.
    /// </summary>
    public Vector3 ResolveSourcePosition(Node3D target)
    {
        if (Source is not null && GodotObject.IsInstanceValid(Source) && Source.IsInsideTree())
            return Source.GlobalPosition;

        return Direction.LengthSquared() > 0.0001f
            ? target.GlobalPosition - Direction
            : Vector3.Zero;
    }

    private static bool IsFinite(float value) =>
        !float.IsNaN(value) && !float.IsInfinity(value);

    private static bool IsFinite(Vector3 value) =>
        IsFinite(value.X) && IsFinite(value.Y) && IsFinite(value.Z);
}

/// <summary>Common damage-receiver contract ported from the Unity runtime.</summary>
public interface IDamageable
{
    bool IsAlive { get; }
    void ReceiveDamage(DamageInfo damage);
}
