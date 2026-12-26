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
public enum AmbientRoutinePhase
{
    Morning,
    Work,
    Evening,
    Night
}

public partial class AmbientVillagerWanderBehaviour : Node3D
{
    public const float NightStartHour = 20f;
    public const float NightEndHour = 5f;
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
    private NpcRoutineProfile? _routineProfile;
    private int _waypointIndex;
    private double _pauseRemaining;
    private bool _routeReady;
    private bool _usingDawnRoute;
    private bool _usingEveningRoute;
    private bool _usingNightRoute;
    private bool _isMoving;
    private NpcRoutinePeriod _schedulePeriod = NpcRoutinePeriod.Day;
    private NavigationAgent3D? _navigationAgent;
    private Vector3 _navigationTarget;
    private bool _hasNavigationTarget;
    private double _navigationPathWait;
    private double _pendingAvoidanceDelta;
    private bool _awaitingAvoidanceVelocity;

    public bool HasRoute => Waypoints is not null && Waypoints.Count >= 2;
    public Godot.Collections.Array<Vector3> WorkWaypoints => Waypoints;
    public bool HasWorkRoute => HasRoute;
    public bool HasCompleteDailySchedule =>
        HasWorkRoute && HasDawnRoute && HasEveningRoute && HasNightRoute;
    public AmbientRoutinePhase CurrentPhase => _schedulePeriod switch
    {
        NpcRoutinePeriod.Dawn => AmbientRoutinePhase.Morning,
        NpcRoutinePeriod.Day => AmbientRoutinePhase.Work,
        NpcRoutinePeriod.Evening => AmbientRoutinePhase.Evening,
        NpcRoutinePeriod.Night => AmbientRoutinePhase.Night,
        _ => AmbientRoutinePhase.Work
    };
    public bool HasNavigationAgent => _navigationAgent is not null &&
        GodotObject.IsInstanceValid(_navigationAgent);
    public bool UsesDynamicAvoidance => HasNavigationAgent && _navigationAgent!.AvoidanceEnabled;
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
        if (_npc is not null)
            NpcRoutineCatalog.TryGet(_npc.NpcId, out _routineProfile);
        _routeReady = HasRoute;
        _waypointIndex = 0;
        _pauseRemaining = Math.Max(0, PauseAtWaypointSeconds);

        // NPCs use the region's already-baked static-collision mesh. RVO
        // separation keeps the thirteen local agents from walking through
        // each other while their parent interactables follow the safe path.
        _navigationAgent = new NavigationAgent3D
        {
            Name = "SettlementNavigationAgent",
            NavigationLayers = 1,
            Radius = .32f,
            Height = 1.65f,
            PathDesiredDistance = .32f,
            TargetDesiredDistance = .42f,
            PathMaxDistance = 1.15f,
            MaxSpeed = Math.Max(.25f, MoveSpeed),
            NeighborDistance = 3.2f,
            MaxNeighbors = 6,
            TimeHorizonAgents = 1.1f,
            AvoidanceEnabled = true
        };
        _navigationAgent.VelocityComputed += OnNavigationVelocityComputed;
        AddChild(_navigationAgent);
        _navigationAgent.SetNavigationMap(GetWorld3D().NavigationMap);

        RefreshSchedule(force: true);
    }

    public override void _ExitTree()
    {
        _awaitingAvoidanceVelocity = false;
        if (_navigationAgent is not null && GodotObject.IsInstanceValid(_navigationAgent))
        {
            _navigationAgent.VelocityComputed -= OnNavigationVelocityComputed;
            _navigationAgent.Velocity = Vector3.Zero;
        }
    }

    public override void _PhysicsProcess(double delta)
    {
        if (!_routeReady || !HasRoute || _mover is null ||
            !GodotObject.IsInstanceValid(_mover) || !_mover.IsInsideTree() || delta <= 0)
            return;

        if (!IsActiveRegion)
        {
            StopNavigationMovement();
            return;
        }

        if (_npc is not null && (!_npc.IsInsideTree() || _npc.IsDialogueActive))
        {
            StopNavigationMovement();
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
            StopNavigationMovement();
            return;
        }

        Vector3 destination = route[_waypointIndex % route.Count];
        Vector3 directOffset = destination - _mover.GlobalPosition;
        directOffset.Y = 0;
        if (directOffset.LengthSquared() <= ArrivalDistance * ArrivalDistance)
        {
            AdvanceWaypoint();
            return;
        }

        if (_navigationAgent is null || !GodotObject.IsInstanceValid(_navigationAgent) ||
            !_navigationAgent.IsInsideTree())
        {
            // Fail closed rather than walking through walls without a nav agent.
            StopNavigationMovement();
            return;
        }

        Rid map = _navigationAgent.GetNavigationMap();
        if (!map.IsValid || NavigationServer3D.MapGetIterationId(map) == 0 ||
            NavigationServer3D.MapGetRegions(map).Count == 0)
        {
            StopNavigationMovement();
            return;
        }

        if (!_hasNavigationTarget ||
            _navigationTarget.DistanceTo(destination) > .12f)
        {
            Vector3 nearestStart = NavigationServer3D.MapGetClosestPoint(
                map, _mover.GlobalPosition);
            Vector3 nearestTarget = NavigationServer3D.MapGetClosestPoint(map, destination);
            // All authored route points are local to home. Reject a point if it
            // is not close to this region's walkable surface instead of teleporting.
            if (nearestStart.DistanceTo(_mover.GlobalPosition) > 1.4f ||
                nearestTarget.DistanceTo(destination) > 1.8f)
            {
                AdvanceWaypoint();
                return;
            }

            _navigationTarget = destination;
            _navigationAgent.TargetPosition = nearestTarget;
            _hasNavigationTarget = true;
            _navigationPathWait = 0;
        }

        // NavigationAgent3D must be advanced exactly once per physics frame
        // while following a live path. Empty paths can occur for one frame while
        // the map refreshes; after a bounded wait the next local goal is tried.
        // This call is what advances NavigationAgent's internal path state.
        // It must happen once per physics frame after setting TargetPosition;
        // reading GetCurrentNavigationPath alone does not request/recalculate it.
        Vector3 nextPathPosition = _navigationAgent.GetNextPathPosition();
        Vector3[] currentPath = _navigationAgent.GetCurrentNavigationPath();
        if (currentPath.Length < 2)
        {
            if (_navigationPathWait < .35d)
            {
                _navigationPathWait += delta;
                StopNavigationVelocityOnly();
                return;
            }

            AdvanceWaypoint();
            return;
        }

        if (_navigationAgent.IsNavigationFinished())
        {
            AdvanceWaypoint();
            return;
        }
        Vector3 direction = nextPathPosition - _mover.GlobalPosition;
        direction.Y = 0;
        if (direction.LengthSquared() <= .0004f)
        {
            StopNavigationMovement();
            return;
        }

        Vector3 facing = direction.Normalized();
        float turnWeight = Mathf.Clamp(
            (float)(TurnSpeedDegrees * Mathf.Pi / 180.0 * delta), 0, 1);
        Basis targetBasis = Basis.LookingAt(facing, Vector3.Up);
        _mover.GlobalBasis =
            _mover.GlobalBasis.Slerp(targetBasis, turnWeight).Orthonormalized();

        _pendingAvoidanceDelta = delta;
        _awaitingAvoidanceVelocity = true;
        _navigationAgent.MaxSpeed = Math.Max(.25f, MoveSpeed);
        _navigationAgent.Velocity = facing * Math.Max(.05f, MoveSpeed);
        SetMoving(true);
    }

    private void StopNavigationVelocityOnly()
    {
        if (_navigationAgent is not null && GodotObject.IsInstanceValid(_navigationAgent))
            _navigationAgent.Velocity = Vector3.Zero;
        _awaitingAvoidanceVelocity = false;
        SetMoving(false);
    }

    private void StopNavigationMovement()
    {
        _hasNavigationTarget = false;
        _navigationPathWait = 0;
        StopNavigationVelocityOnly();
    }

    private void AdvanceWaypoint()
    {
        _waypointIndex++;
        _pauseRemaining = Math.Max(.25d, PauseAtWaypointSeconds);
        StopNavigationMovement();
    }

    private void OnNavigationVelocityComputed(Vector3 safeVelocity)
    {
        if (!_awaitingAvoidanceVelocity || _mover is null ||
            !GodotObject.IsInstanceValid(_mover) || !_mover.IsInsideTree())
            return;

        _awaitingAvoidanceVelocity = false;
        Vector3 horizontalVelocity = new(safeVelocity.X, 0f, safeVelocity.Z);
        Vector3 displacement = horizontalVelocity * (float)_pendingAvoidanceDelta;
        Vector3 next = _mover.GlobalPosition + displacement;
        next.Y = _mover.GlobalPosition.Y;
        _mover.GlobalPosition = next;
        SetMoving(displacement.LengthSquared() > .00001f);
    }

    public static AmbientRoutinePhase ResolvePhaseForHour(float worldHour) =>
        ResolveSchedulePeriod(worldHour) switch
        {
            NpcRoutinePeriod.Dawn => AmbientRoutinePhase.Morning,
            NpcRoutinePeriod.Day => AmbientRoutinePhase.Work,
            NpcRoutinePeriod.Evening => AmbientRoutinePhase.Evening,
            NpcRoutinePeriod.Night => AmbientRoutinePhase.Night,
            _ => AmbientRoutinePhase.Work
        };

    public static NpcRoutinePeriod ResolveSchedulePeriod(float worldHour)
    {
        if (!float.IsFinite(worldHour))
            return NpcRoutinePeriod.Day;

        float hour = ((worldHour % 24f) + 24f) % 24f;
        if (hour >= NightStartHour || hour < NightEndHour)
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
        StopNavigationMovement();
    }

    private void SetWorking(bool working)
    {
        _npc?.SetAmbientWorkAnimation(working);
    }

    private void SetMoving(bool moving)
    {
        _isMoving = moving;
        if (_npc is null)
            return;

        if (moving)
        {
            SetWorking(false);
            _npc.SetAmbientMovementAnimation(walking: true);
            return;
        }

        string clip = _routineProfile is null
            ? "Idle"
            : NpcRoutineCatalog.GetAmbientAnimation(_routineProfile, _schedulePeriod);
        bool workClip = string.Equals(clip, "Work", StringComparison.Ordinal);
        if (workClip)
            SetWorking(true);
        else
        {
            SetWorking(false);
            _npc.SetAmbientRoutineAnimation(clip);
        }
    }

    public void Configure(
        IEnumerable<Vector3> workRoute,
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

        Waypoints = ToGodotRoute(workRoute);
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
