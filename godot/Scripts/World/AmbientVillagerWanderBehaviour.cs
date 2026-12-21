using Godot;
using EchoesOfTheRift.Core;
using EchoesOfTheRift.Systems;

namespace EchoesOfTheRift.World;

/// <summary>
/// Distance-budgeted NPC routine attached beneath the original NPC interactable.
/// It moves the interactable parent (so its rig, prompt and trigger travel together),
/// uses an authored day route and a compact night/home route, and drives the original
/// imported Walk/Idle clips. It pauses during dialogue and with the gameplay tree.
/// </summary>
public partial class AmbientVillagerWanderBehaviour : Node3D
{
    [Export] public Godot.Collections.Array<Vector3> Waypoints { get; set; } = new();
    [Export] public Godot.Collections.Array<Vector3> DawnWaypoints { get; set; } = new();
    [Export] public Godot.Collections.Array<Vector3> EveningWaypoints { get; set; } = new();
    [Export] public Godot.Collections.Array<Vector3> NightWaypoints { get; set; } = new();
    [Export(PropertyHint.Range, "0.05,5.0,0.05")] public float MoveSpeed { get; set; } = 0.62f;
    [Export(PropertyHint.Range, "1,720,1")] public float TurnSpeedDegrees { get; set; } = 260f;
    [Export(PropertyHint.Range, "0,10,0.1")] public float PauseAtWaypointSeconds { get; set; } = 1.4f;
    [Export(PropertyHint.Range, "0.05,2,0.01")] public float ArrivalDistance { get; set; } = 0.22f;

    private Node3D? _mover;
    private NpcDialogueController? _npc;
    private int _waypointIndex;
    private double _pauseRemaining;
    private bool _routeReady;
    private bool _usingDawnRoute;
    private bool _usingEveningRoute;
    private bool _usingNightRoute;
    private bool _isMoving;
    private NpcRoutinePeriod _schedulePeriod = NpcRoutinePeriod.Day;

    public bool HasRoute => Waypoints is not null && Waypoints.Count >= 2;
    public bool HasDawnRoute => DawnWaypoints is not null && DawnWaypoints.Count >= 2;
    public bool HasEveningRoute => EveningWaypoints is not null && EveningWaypoints.Count >= 2;
    public bool HasNightRoute => NightWaypoints is not null && NightWaypoints.Count >= 2;
    public bool IsMoving => _isMoving;
    public bool IsUsingDawnRoute => _usingDawnRoute;
    public bool IsUsingEveningRoute => _usingEveningRoute;
    public bool IsUsingNightRoute => _usingNightRoute;
    public NpcRoutinePeriod CurrentSchedulePeriod => _schedulePeriod;

    private bool IsActiveRegion
    {
        get
        {
            if (_npc is null)
                return true;
            if (_npc.GetParent() is not WorldBuilder builder ||
                WorldService.Instance is null ||
                !GodotObject.IsInstanceValid(WorldService.Instance))
                return false;

            return GameCatalog.NormalizeRegionId(builder.ActiveRegionId) ==
                GameCatalog.NormalizeRegionId(WorldService.Instance.CurrentRegion.Id);
        }
    }

    public override void _Ready()
    {
        _mover = GetParent() as Node3D ?? this;
        _npc = GetParent() as NpcDialogueController;
        _routeReady = HasRoute;
        _waypointIndex = 0;
        _pauseRemaining = Math.Max(0, PauseAtWaypointSeconds);
        RefreshSchedule(force: true);
    }

    public override void _PhysicsProcess(double delta)
    {
        if (!_routeReady || !HasRoute || _mover is null ||
            !GodotObject.IsInstanceValid(_mover) || !_mover.IsInsideTree() || delta <= 0)
            return;

        if (!IsActiveRegion)
        {
            SetMoving(false);
            return;
        }

        if (_npc is not null && (!_npc.IsInsideTree() || _npc.IsDialogueActive))
        {
            SetMoving(false);
            return;
        }

        RefreshSchedule(force: false);
        Godot.Collections.Array<Vector3> route = _schedulePeriod switch
        {
            NpcRoutinePeriod.Dawn when HasDawnRoute => DawnWaypoints,
            NpcRoutinePeriod.Evening when HasEveningRoute => EveningWaypoints,
            NpcRoutinePeriod.Night when HasNightRoute => NightWaypoints,
            _ => Waypoints
        };

        if (_pauseRemaining > 0)
        {
            _pauseRemaining = Math.Max(0, _pauseRemaining - delta);
            SetMoving(false);
            return;
        }

        Vector3 destination = route[_waypointIndex % route.Count];
        Vector3 direction = destination - _mover.GlobalPosition;
        direction.Y = 0;

        if (direction.LengthSquared() <= ArrivalDistance * ArrivalDistance)
        {
            _waypointIndex = (_waypointIndex + 1) % route.Count;
            _pauseRemaining = Math.Max(0, PauseAtWaypointSeconds);
            SetMoving(false);
            return;
        }

        Vector3 facing = direction.Normalized();
        float turnWeight = Mathf.Clamp(
            (float)(TurnSpeedDegrees * Mathf.Pi / 180.0 * delta), 0, 1);
        Basis targetBasis = Basis.LookingAt(facing, Vector3.Up);
        _mover.GlobalBasis =
            _mover.GlobalBasis.Slerp(targetBasis, turnWeight).Orthonormalized();

        Vector3 next = _mover.GlobalPosition.MoveToward(
            destination, Math.Max(0.05f, MoveSpeed) * (float)delta);
        next.Y = _mover.GlobalPosition.Y;
        _mover.GlobalPosition = next;
        SetMoving(true);
    }

    public static NpcRoutinePeriod ResolveSchedulePeriod(float worldHour)
    {
        if (!float.IsFinite(worldHour))
            return NpcRoutinePeriod.Day;

        float hour = ((worldHour % 24f) + 24f) % 24f;
        if (hour >= 20f || hour < 5f)
            return NpcRoutinePeriod.Night;
        if (hour >= 5f && hour < 8f)
            return NpcRoutinePeriod.Dawn;
        if (hour >= 17f)
            return NpcRoutinePeriod.Evening;
        return NpcRoutinePeriod.Day;
    }

    private void RefreshSchedule(bool force)
    {
        float hour = WorldService.Instance is not null &&
            GodotObject.IsInstanceValid(WorldService.Instance)
                ? WorldService.Instance.WorldTimeHours
                : 9f;
        NpcRoutinePeriod nextPeriod = ResolveSchedulePeriod(hour);
        if (!force && nextPeriod == _schedulePeriod)
            return;

        _schedulePeriod = nextPeriod;
        _usingDawnRoute = nextPeriod == NpcRoutinePeriod.Dawn && HasDawnRoute;
        _usingEveningRoute = nextPeriod == NpcRoutinePeriod.Evening && HasEveningRoute;
        _usingNightRoute = nextPeriod == NpcRoutinePeriod.Night && HasNightRoute;
        _waypointIndex = 0;
        _pauseRemaining = .25f;
        SetMoving(false);
    }

    private void SetMoving(bool moving)
    {
        if (_isMoving == moving)
            return;

        _isMoving = moving;
        _npc?.SetAmbientMovementAnimation(moving);
    }

    public void Configure(
        IEnumerable<Vector3> dayRoute,
        float speed = 0.62f,
        float rotationSpeed = 260f,
        float pauseSeconds = 1.4f,
        IEnumerable<Vector3>? nightRoute = null,
        IEnumerable<Vector3>? eveningRoute = null,
        IEnumerable<Vector3>? dawnRoute = null)
    {
        static Godot.Collections.Array<Vector3> ToGodotRoute(IEnumerable<Vector3>? points)
        {
            var result = new Godot.Collections.Array<Vector3>();
            if (points is not null)
                foreach (Vector3 point in points)
                    result.Add(point);
            return result;
        }

        Waypoints = ToGodotRoute(dayRoute);
        DawnWaypoints = ToGodotRoute(dawnRoute);
        EveningWaypoints = ToGodotRoute(eveningRoute);
        NightWaypoints = ToGodotRoute(nightRoute);

        MoveSpeed = Math.Max(0.05f, speed);
        TurnSpeedDegrees = Math.Max(1f, rotationSpeed);
        PauseAtWaypointSeconds = Math.Max(0, pauseSeconds);
        _waypointIndex = 0;
        _pauseRemaining = PauseAtWaypointSeconds;
        _routeReady = HasRoute;
        RefreshSchedule(force: true);
    }
}
