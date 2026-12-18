using Godot;
using EchoesOfTheRift.Actors;

namespace EchoesOfTheRift.Systems;

public partial class TargetLockController : Node
{
    [Export] public float MaximumLockDistance { get; set; } = 28f;
    [Export] public float MaximumLockAngleDegrees { get; set; } = 78f;
    private PlayerCharacter _owner = null!;
    public EnemyCharacter? CurrentTarget { get; private set; }

    public override void _Ready() => _owner = GetParent<PlayerCharacter>();

    public override void _Process(double delta)
    {
        if (CurrentTarget is null) return;
        if (!GodotObject.IsInstanceValid(CurrentTarget) ||
            !CurrentTarget.IsInsideTree() ||
            !CurrentTarget.IsInGroup("enemies") ||
            _owner.GlobalPosition.DistanceTo(CurrentTarget.GlobalPosition) > MaximumLockDistance)
        {
            Unlock();
            return;
        }
        _owner.FaceTarget(CurrentTarget.GlobalPosition, (float)delta);
    }

    public bool Toggle()
    {
        if (CurrentTarget is not null)
        {
            Unlock();
            return false;
        }

        EnemyCharacter? best = FindBestTarget();
        if (best is null) return false;
        CurrentTarget = best;
        return true;
    }

    public void Unlock() => CurrentTarget = null;

    public bool LockTo(EnemyCharacter target)
    {
        if (!GodotObject.IsInstanceValid(target) || !target.IsInGroup("enemies") ||
            _owner.GlobalPosition.DistanceTo(target.GlobalPosition) > MaximumLockDistance)
            return false;
        CurrentTarget = target;
        return true;
    }

    public EnemyCharacter? FindAimAssistTarget()
    {
        if (CurrentTarget is not null && GodotObject.IsInstanceValid(CurrentTarget) &&
            CurrentTarget.IsInsideTree())
            return CurrentTarget;
        return FindBestTarget(Math.Min(MaximumLockAngleDegrees, 24f));
    }

    private EnemyCharacter? FindBestTarget(float? maximumAngleOverride = null)
    {
        EnemyCharacter? best = null;
        float bestScore = float.MaxValue;
        Vector3 forward = -_owner.GlobalBasis.Z;
        foreach (Node node in _owner.GetTree().GetNodesInGroup("enemies"))
        {
            if (node is not EnemyCharacter enemy || !GodotObject.IsInstanceValid(enemy)) continue;
            Vector3 offset = enemy.GlobalPosition - _owner.GlobalPosition;
            float distance = offset.Length();
            if (distance < .1f || distance > MaximumLockDistance) continue;
            float angle = Mathf.RadToDeg(Mathf.Acos(Mathf.Clamp(forward.Dot(offset.Normalized()), -1, 1)));
            float allowedAngle = maximumAngleOverride ?? MaximumLockAngleDegrees;
            if (angle > allowedAngle) continue;
            float score = distance + angle * .055f;
            if (score >= bestScore) continue;
            bestScore = score;
            best = enemy;
        }
        return best;
    }
}
