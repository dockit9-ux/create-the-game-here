using Godot;
using EchoesOfTheRift.Core;
using EchoesOfTheRift.Systems;

namespace EchoesOfTheRift.World;

public enum AmbientRoutinePhase
{
    Morning,
    Work,
    Evening,
    Night
}

/// <summary>
/// Distance-budgeted daily schedule for an original, rigged regional NPC.
/// Morning/evening routes serve village life, the work route is chosen from the
/// NPC's catalogue role, and the night route returns the NPC close to home.
/// Movement always pauses for dialogue and inactive streamed regions.
/// </summary>
public partial class AmbientVillagerWanderBehaviour : Node3D
{
    [Export] public Godot.Collections.Array<Vector3> Waypoints { get; set; } = new();
    [Export] public Godot.Collections.Array<Vector3> WorkWaypoints { get; set; } = new();
    [Export] public Godot.Collections.Array<Vector3> EveningWaypoints { get; set; } = new();
    [Export] public Godot.Collections.Array<Vector3> NightWaypoints { get; set; } = new();
    [Export(PropertyHint.Range, "0.05,5.0,0.05")] public float MoveSpeed { get; set; } = 0.62f;
    [Export(PropertyHint.Range, "1,720,1")] public float TurnSpeedDegrees { get; set; } = 260f;
    [Export(PropertyHint.Range, "0,10,0.1")] public float PauseAtWaypointSeconds { get; set; } = 1.4f;
    [Export(PropertyHint.Range, "0,20,0.1")] public float WorkPauseAtWaypointSeconds { get; set; } = 5.5f;
    [Export(PropertyHint.Range, "0.05,2,0.01")] public float ArrivalDistance { get; set; } = 0.22f;
    [Export(PropertyHint.Range, "0,23.5,0.5")] public float NightStartHour { get; set; } = 20f;
    [Export(PropertyHint.Range, "0,23.5,0.5")] public float NightEndHour { get; set; } = 6f;

    private Node3D? _mover;
    private NpcDialogueController? _npc;
    private NpcRoutineProfile? _routineProfile;
    private int _waypointIndex;
    private double _pauseRemaining;
    private bool _routeReady;
    private bool _isMoving;
    private bool _isWorking;

    public AmbientRoutinePhase CurrentPhase { get; private set; } = AmbientRoutinePhase.Morning;
    public bool HasRoute => Waypoints is not null && Waypoints.Count >= 2;
    public bool HasWorkRoute => WorkWaypoints is not null && WorkWaypoints.Count >= 2;
    public bool HasEveningRoute => EveningWaypoints is not null && EveningWaypoints.Count >= 2;
    public bool HasNightRoute => NightWaypoints is not null && NightWaypoints.Count >= 2;
    public bool HasCompleteDailySchedule =>
        HasRoute && HasWorkRoute && HasEveningRoute && HasNightRoute;
    public bool IsMoving => _isMoving;
    public bool IsWorking => _isWorking;
    public bool IsUsingNightRoute => CurrentPhase == AmbientRoutinePhase.Night && HasNightRoute;

    public static AmbientRoutinePhase ResolvePhaseForHour(
        float hour, float nightStartHour = 20f, float nightEndHour = 6f)
    {
        if (!float.IsFinite(hour))
            hour = 9f;

        float normalizedHour = ((hour % 24f) + 24f) % 24f;
        bool isNight = nightStartHour > nightEndHour
            ? normalizedHour >= nightStartHour || normalizedHour < nightEndHour
            : normalizedHour >= nightStartHour && normalizedHour < nightEndHour;

        if (isNight || normalizedHour >= 20f)
            return AmbientRoutinePhase.Night;
        if (normalizedHour < 9f)
            return AmbientRoutinePhase.Morning;
        if (normalizedHour < 17f)
            return AmbientRoutinePhase.Work;
        return AmbientRoutinePhase.Evening;
    }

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
        if (_npc is not null)
            NpcRoutineCatalog.TryGet(_npc.NpcId, out _routineProfile);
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

        if (!IsActiveRegion ||
            (_npc is not null && (!_npc.IsInsideTree() || _npc.IsDialogueActive)))
        {
            StopRoutineActivity();
            return;
        }

        RefreshSchedule(force: false);
        Godot.Collections.Array<Vector3> route = GetActiveRoute();
        if (route.Count < 2)
            return;

        bool workRouteActive = CurrentPhase == AmbientRoutinePhase.Work && HasWorkRoute;
        if (_pauseRemaining > 0)
        {
            _pauseRemaining = Math.Max(0, _pauseRemaining - delta);
            if (workRouteActive)
                SetWorking(true);
            else
            {
                SetWorking(false);
                SetMoving(false);
            }
            return;
        }

        SetWorking(false);
        Vector3 destination = route[_waypointIndex % route.Count];
        Vector3 direction = destination - _mover.GlobalPosition;
        direction.Y = 0;

        if (direction.LengthSquared() <= ArrivalDistance * ArrivalDistance)
        {
            _waypointIndex = (_waypointIndex + 1) % route.Count;
            _pauseRemaining = workRouteActive
                ? Math.Max(0, WorkPauseAtWaypointSeconds)
                : Math.Max(0, PauseAtWaypointSeconds);
            SetMoving(false);
            if (workRouteActive)
                SetWorking(true);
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

    private Godot.Collections.Array<Vector3> GetActiveRoute() => CurrentPhase switch
    {
        AmbientRoutinePhase.Work when HasWorkRoute => WorkWaypoints,
        AmbientRoutinePhase.Evening when HasEveningRoute => EveningWaypoints,
        AmbientRoutinePhase.Night when HasNightRoute => NightWaypoints,
        _ => Waypoints
    };

    private void RefreshSchedule(bool force)
    {
        float hour = WorldService.Instance is not null &&
            GodotObject.IsInstanceValid(WorldService.Instance)
            ? WorldService.Instance.WorldTimeHours
            : 9f;
        AmbientRoutinePhase nextPhase = ResolvePhaseForHour(
            hour, NightStartHour, NightEndHour);

        if (!force && nextPhase == CurrentPhase)
            return;

        CurrentPhase = nextPhase;
        _waypointIndex = 0;
        _pauseRemaining = .35f;
        StopRoutineActivity();
    }

    private NpcRoutinePeriod CurrentRoutinePeriod => CurrentPhase switch
    {
        AmbientRoutinePhase.Morning => NpcRoutinePeriod.Dawn,
        AmbientRoutinePhase.Work => NpcRoutinePeriod.Day,
        AmbientRoutinePhase.Evening => NpcRoutinePeriod.Evening,
        AmbientRoutinePhase.Night => NpcRoutinePeriod.Night,
        _ => NpcRoutinePeriod.Day
    };

    private void SetStationaryPeriodAnimation()
    {
        if (_npc is null)
            return;

        string clip = _routineProfile is not null
            ? NpcRoutineCatalog.GetAmbientAnimation(_routineProfile, CurrentRoutinePeriod)
            : "Idle";
        _npc.SetAmbientRoutineAnimation(clip);
    }

    private void SetMoving(bool moving)
    {
        if (moving && _isWorking)
            SetWorking(false);
        if (_isMoving == moving)
        {
            if (!moving && !_isWorking)
                SetStationaryPeriodAnimation();
            return;
        }

        _isMoving = moving;
        if (moving)
            _npc?.SetAmbientRoutineAnimation("Walk");
        else if (!_isWorking)
            SetStationaryPeriodAnimation();
    }

    private void SetWorking(bool working)
    {
        if (working && _isMoving)
            _isMoving = false;

        if (_isWorking == working)
        {
            if (!working)
                SetStationaryPeriodAnimation();
            return;
        }

        _isWorking = working;
        if (working)
            _npc?.SetAmbientRoutineAnimation("Work");
        else
            SetStationaryPeriodAnimation();
    }

    private void StopRoutineActivity()
    {
        SetMoving(false);
        SetWorking(false);
    }

    private static Godot.Collections.Array<Vector3> CopyRoute(IEnumerable<Vector3>? route)
    {
        var points = new Godot.Collections.Array<Vector3>();
        if (route is null)
            return points;

        foreach (Vector3 point in route)
            points.Add(point);
        return points;
    }

    public void Configure(
        IEnumerable<Vector3> route,
        float speed = 0.62f,
        float rotationSpeed = 260f,
        float pauseSeconds = 1.4f,
        IEnumerable<Vector3>? nightRoute = null,
        IEnumerable<Vector3>? workRoute = null,
        IEnumerable<Vector3>? eveningRoute = null)
    {
        Waypoints = CopyRoute(route);
        NightWaypoints = CopyRoute(nightRoute);
        WorkWaypoints = CopyRoute(workRoute);
        EveningWaypoints = CopyRoute(eveningRoute);

        MoveSpeed = Math.Max(0.05f, speed);
        TurnSpeedDegrees = Math.Max(1f, rotationSpeed);
        PauseAtWaypointSeconds = Math.Max(0, pauseSeconds);
        WorkPauseAtWaypointSeconds = Math.Max(0, WorkPauseAtWaypointSeconds);
        _waypointIndex = 0;
        _pauseRemaining = PauseAtWaypointSeconds;
        _routeReady = HasRoute;
        RefreshSchedule(force: true);
    }
}
