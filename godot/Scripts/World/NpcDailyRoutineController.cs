using Godot;
using EchoesOfTheRift.Actors;
using EchoesOfTheRift.Systems;

namespace EchoesOfTheRift.World;

/// <summary>
/// Drives a lightweight daily routine for a region NPC. It moves only within
/// authored local settlement offsets, pauses while dialogue is open, and follows
/// the active world's day clock. This does not replace navmesh pathfinding.
/// </summary>
public partial class NpcDailyRoutineController : Node
{
    private const double UpdateInterval = .10;

    private string _configuredNpcId = "";
    private string _configuredRegionId = "";
    private string _npcId = "";
    private string _regionId = "";
    private NpcDialogueController? _npc;
    private NpcDailySchedule? _schedule;
    private Vector3 _homePosition;
    private Vector3 _destination;
    private NpcDailyPhase _phase;
    private double _updateClock;
    private float _pauseRemaining;
    private bool _moving;
    private bool _readyForRoutine;

    public string NpcId => _npcId;
    public string RegionId => _regionId;
    public NpcDailyPhase CurrentPhase => _phase;
    public bool IsMoving => _moving;

    public void Configure(string npcId, string regionId)
    {
        if (IsInsideTree())
            throw new InvalidOperationException("NPC routine must be configured before entering the scene tree.");

        _configuredNpcId = npcId;
        _configuredRegionId = EchoesOfTheRift.Core.GameCatalog.NormalizeRegionId(regionId);
    }

    public override void _Ready()
    {
        _npc = GetParent() as NpcDialogueController;
        _npcId = _configuredNpcId;
        _regionId = _configuredRegionId;

        if (_npc is null || !GodotObject.IsInstanceValid(_npc) ||
            !_npc.IsInsideTree() ||
            !NpcDailyScheduleCatalog.TryGet(_npcId, out NpcDailySchedule schedule))
        {
            GD.PushWarning($"[EOTR][NPC] Daily routine unavailable for '{_npcId}'.");
            return;
        }

        _schedule = schedule;
        _homePosition = _npc.GlobalPosition;
        _phase = NpcDailyScheduleCatalog.PhaseAt(WorldService.Instance.WorldTimeHours);
        SetDestination(_phase, initial: true);
        _readyForRoutine = true;
        SetProcess(true);
    }

    public override void _Process(double delta)
    {
        if (!_readyForRoutine || _npc is null ||
            !GodotObject.IsInstanceValid(_npc) ||
            !IsActiveRegion() ||
            GetTree().Paused ||
            _npc.IsDialogueActive)
            return;

        _updateClock += delta;
        if (_updateClock < UpdateInterval)
            return;
        _updateClock = 0;

        NpcDailyPhase desiredPhase =
            NpcDailyScheduleCatalog.PhaseAt(WorldService.Instance.WorldTimeHours);
        if (desiredPhase != _phase)
            SetDestination(desiredPhase);

        if (_pauseRemaining > 0)
        {
            _pauseRemaining = Math.Max(0, _pauseRemaining - (float)delta);
            if (_pauseRemaining <= 0)
                _npc.SetAmbientAnimation("Idle");
            return;
        }

        if (!_moving)
        {
            _npc.SetAmbientAnimation("Idle");
            return;
        }

        Vector3 current = _npc.GlobalPosition;
        Vector3 offset = _destination - current;
        offset.Y = 0;

        if (offset.LengthSquared() <= .035f * .035f)
        {
            _npc.GlobalPosition = new Vector3(_destination.X, current.Y, _destination.Z);
            _moving = false;
            _pauseRemaining = _schedule!.PauseAfterArrival;
            _npc.SetAmbientAnimation("Idle");
            return;
        }

        Vector3 direction = offset.Normalized();
        float safeDelta = Math.Clamp((float)delta, 0, .1f);
        Vector3 next = current.MoveToward(
            new Vector3(_destination.X, current.Y, _destination.Z),
            _schedule!.MoveSpeed * safeDelta);
        _npc.GlobalPosition = next;

        float wantedYaw = Mathf.Atan2(-direction.X, -direction.Z);
        Vector3 rotation = _npc.Rotation;
        rotation.Y = Mathf.RotateToward(
            rotation.Y, wantedYaw, Mathf.DegToRad(360f) * safeDelta);
        _npc.Rotation = rotation;
        _npc.SetAmbientAnimation("Walk");
    }

    private bool IsActiveRegion()
    {
        if (_npc?.GetParent() is not WorldBuilder builder ||
            WorldService.Instance is null ||
            !GodotObject.IsInstanceValid(WorldService.Instance))
            return false;

        return EchoesOfTheRift.Core.GameCatalog.NormalizeRegionId(builder.ActiveRegionId) == _regionId &&
            EchoesOfTheRift.Core.GameCatalog.NormalizeRegionId(WorldService.Instance.CurrentRegion.Id) == _regionId;
    }

    private void SetDestination(NpcDailyPhase nextPhase, bool initial = false)
    {
        if (_npc is null || _schedule is null)
            return;

        _phase = nextPhase;
        Vector3 offset = NpcDailyScheduleCatalog.OffsetFor(_schedule, _phase);
        Vector3 requested = _homePosition + offset;
        _destination = ResolveGroundPosition(requested);
        _moving = _npc.GlobalPosition.DistanceSquaredTo(
            new Vector3(_destination.X, _npc.GlobalPosition.Y, _destination.Z)) > .035f * .035f;
        _pauseRemaining = initial ? .25f : .55f;

        if (!_moving)
            _npc.SetAmbientAnimation("Idle");
    }

    private Vector3 ResolveGroundPosition(Vector3 requested)
    {
        if (_npc?.GetWorld3D() is null)
            return new Vector3(requested.X, _homePosition.Y, requested.Z);

        var query = PhysicsRayQueryParameters3D.Create(
            requested + Vector3.Up * 8f,
            requested - Vector3.Up * 14f,
            collisionMask: 1);
        query.CollideWithAreas = false;
        query.CollideWithBodies = true;
        query.Exclude = new Godot.Collections.Array<Rid> { _npc.GetRid() };

        Godot.Collections.Dictionary hit = _npc.GetWorld3D().DirectSpaceState.IntersectRay(query);
        if (!hit.TryGetValue("position", out Variant positionValue))
            return new Vector3(requested.X, _homePosition.Y, requested.Z);

        Vector3 ground = positionValue.AsVector3();
        return new Vector3(requested.X, ground.Y + .025f, requested.Z);
    }
}
