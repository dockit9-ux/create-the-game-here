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
    private Rid _navigationMap;
    private Vector3[] _navigationPath = [];
    private int _navigationPathIndex;
    private bool _navigationPathRequested;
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
        _navigationMap = _npc.GetWorld3D().NavigationMap;
        _navigationPath = [];
        _navigationPathIndex = 0;
        _navigationPathRequested = false;
        _phase = NpcDailyScheduleCatalog.PhaseAt(WorldService.Instance.WorldTimeHours);
        SetDestination(_phase, initial: true);
        _readyForRoutine = true;
        SetPhysicsProcess(true);
    }

    public override void _PhysicsProcess(double delta)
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

        Rid map = _navigationMap;
        if (NavigationServer3D.MapGetIterationId(map) == 0)
            return;

        Vector3 current = _npc.GlobalPosition;
        if (!_navigationPathRequested)
        {
            // Query the shared baked world map once per routine change. NPCs do
            // not need their own avoidance agent or a persistent server RID.
            _navigationPath = NavigationServer3D.MapGetPath(
                map, current, _destination, optimize: true);
            _navigationPathIndex = 0;
            _navigationPathRequested = true;

            while (_navigationPathIndex < _navigationPath.Length &&
                current.DistanceTo(_navigationPath[_navigationPathIndex]) <= .28f)
                _navigationPathIndex++;

            if (_navigationPath.Length == 0)
            {
                GD.PushWarning($"[EOTR][NPC] No baked path for daily route '{_npcId}' in '{_regionId}'.");
                _moving = false;
                _npc.SetAmbientAnimation("Idle");
                return;
            }
        }

        while (_navigationPathIndex < _navigationPath.Length &&
            current.DistanceTo(_navigationPath[_navigationPathIndex]) <= .30f)
            _navigationPathIndex++;

        if (_navigationPathIndex >= _navigationPath.Length)
        {
            _moving = false;
            _pauseRemaining = _schedule!.PauseAfterArrival;
            _npc.SetAmbientAnimation("Idle");
            _navigationPath = [];
            _navigationPathIndex = 0;
            return;
        }

        Vector3 nextPathPosition = _navigationPath[_navigationPathIndex];
        Vector3 offset = nextPathPosition - current;
        if (offset.LengthSquared() <= .025f * .025f)
            return;

        Vector3 direction = offset.Normalized();
        float safeDelta = Math.Clamp((float)delta, 0, .1f);
        Vector3 next = current.MoveToward(
            nextPathPosition, _schedule!.MoveSpeed * safeDelta);
        _npc.GlobalPosition = next;

        float wantedYaw = Mathf.Atan2(-direction.X, -direction.Z);
        Vector3 rotation = _npc.Rotation;
        rotation.Y = Mathf.RotateToward(
            rotation.Y, wantedYaw, Mathf.DegToRad(360f) * safeDelta);
        _npc.Rotation = rotation;
        _npc.SetAmbientAnimation("Walk");
    }

    public override void _ExitTree()
    {
        SetPhysicsProcess(false);
        _readyForRoutine = false;
        _navigationPath = [];
        _navigationPathIndex = 0;
        _navigationPathRequested = false;
        _navigationMap = default;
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
        _navigationPath = [];
        _navigationPathIndex = 0;
        _navigationPathRequested = false;
        if (_npc.GetWorld3D() is not null)
            _navigationMap = _npc.GetWorld3D().NavigationMap;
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
