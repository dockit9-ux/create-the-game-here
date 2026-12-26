using Godot;
using EchoesOfTheRift.Core;
using EchoesOfTheRift.Systems;

namespace EchoesOfTheRift.World;

/// <summary>
/// Small, navigation-safe shopkeeper movement around the authored stall.
/// Merchants restock at dawn, present goods/work during the day, greet locals
/// in the evening and remain at their stall at night. Trading, pause and region
/// streaming take precedence over every ambient routine.
/// </summary>
public partial class AmbientMerchantRoutineBehaviour : Node3D
{
    [Export(PropertyHint.Range, "0.05,2,0.01")]
    public float ArrivalDistance { get; set; } = .22f;

    private ShopkeeperInteractable? _merchant;
    private MerchantRoutineProfile? _profile;
    private NavigationAgent3D? _navigationAgent;
    private Vector3 _homePosition;
    private int _waypointIndex;
    private double _pauseRemaining;
    private double _navigationPathWait;
    private double _pendingAvoidanceDelta;
    private Vector3 _navigationTarget;
    private bool _hasNavigationTarget;
    private bool _awaitingAvoidanceVelocity;
    private bool _isMoving;
    private NpcRoutinePeriod _schedulePeriod = NpcRoutinePeriod.Day;
    private bool _routeReady;

    public string MerchantId => _merchant?.MerchantId ?? _profile?.MerchantId ?? "";
    public bool HasNavigationAgent => _navigationAgent is not null &&
        GodotObject.IsInstanceValid(_navigationAgent);
    public bool UsesDynamicAvoidance => HasNavigationAgent && _navigationAgent!.AvoidanceEnabled;
    public bool HasFourPeriodRoutes => _profile is not null &&
        _profile.DawnOffsets.Length >= 2 && _profile.DayOffsets.Length >= 2 &&
        _profile.EveningOffsets.Length >= 2 && _profile.NightOffsets.Length >= 2;
    public bool IsMoving => _isMoving;
    public NpcRoutinePeriod CurrentSchedulePeriod => _schedulePeriod;

    private bool IsActiveRegion
    {
        get
        {
            if (_merchant is null)
                return false;
            if (_merchant.GetParent() is not WorldBuilder builder ||
                WorldService.Instance is null ||
                !GodotObject.IsInstanceValid(WorldService.Instance))
                return false;

            return GameCatalog.NormalizeRegionId(builder.ActiveRegionId) ==
                GameCatalog.NormalizeRegionId(WorldService.Instance.CurrentRegion.Id);
        }
    }

    public override void _Ready()
    {
        _merchant = GetParent() as ShopkeeperInteractable;
        if (_merchant is null)
        {
            GD.PushError("[EOTR][MERCHANT_ROUTINE] Routine must be a child of ShopkeeperInteractable.");
            return;
        }

        if (_profile is null &&
            !MerchantRoutineCatalog.TryGet(_merchant.MerchantId, out _profile))
        {
            GD.PushError("[EOTR][MERCHANT_ROUTINE] Missing authored four-period schedule: " + _merchant.MerchantId);
            return;
        }

        _merchant.SetNavigationRoutineManaged(true);
        _homePosition = _merchant.GlobalPosition;
        _navigationAgent = new NavigationAgent3D
        {
            Name = "ShopkeeperNavigationAgent",
            NavigationLayers = 1,
            Radius = .28f,
            Height = 1.62f,
            PathDesiredDistance = .25f,
            TargetDesiredDistance = .34f,
            PathMaxDistance = 1.05f,
            MaxSpeed = _profile!.MoveSpeed,
            NeighborDistance = 2.4f,
            MaxNeighbors = 5,
            TimeHorizonAgents = 1.0f,
            AvoidanceEnabled = true
        };
        _navigationAgent.VelocityComputed += OnNavigationVelocityComputed;
        AddChild(_navigationAgent);
        _navigationAgent.SetNavigationMap(GetWorld3D().NavigationMap);
        _routeReady = HasFourPeriodRoutes;
        RefreshSchedule(force: true);
    }

    public void Configure(MerchantRoutineProfile profile)
    {
        ArgumentNullException.ThrowIfNull(profile);
        _profile = profile;
        if (_merchant is not null && GodotObject.IsInstanceValid(_merchant))
        {
            _homePosition = _merchant.GlobalPosition;
            _routeReady = HasFourPeriodRoutes;
            RefreshSchedule(force: true);
        }
    }

    public override void _ExitTree()
    {
        if (_merchant is not null && GodotObject.IsInstanceValid(_merchant))
            _merchant.SetNavigationRoutineManaged(false);
        _awaitingAvoidanceVelocity = false;
        if (_navigationAgent is not null && GodotObject.IsInstanceValid(_navigationAgent))
        {
            _navigationAgent.VelocityComputed -= OnNavigationVelocityComputed;
            _navigationAgent.Velocity = Vector3.Zero;
        }
    }

    public override void _PhysicsProcess(double delta)
    {
        if (!_routeReady || _profile is null || _merchant is null ||
            !GodotObject.IsInstanceValid(_merchant) || !_merchant.IsInsideTree() || delta <= 0)
            return;

        if (!IsActiveRegion)
        {
            StopMovement(updateAnimation: false);
            return;
        }

        if (_merchant.IsAmbientRoutinePaused)
        {
            StopMovement(updateAnimation: false);
            return;
        }

        RefreshSchedule(force: false);
        Vector3[] route = GetRoute(_schedulePeriod);
        if (route.Length < 2)
        {
            StopMovement();
            return;
        }

        if (_pauseRemaining > 0)
        {
            _pauseRemaining = Math.Max(0, _pauseRemaining - delta);
            StopMovement();
            return;
        }

        Vector3 destination = route[_waypointIndex % route.Length];
        Vector3 directOffset = destination - _merchant.GlobalPosition;
        directOffset.Y = 0;
        if (directOffset.LengthSquared() <= ArrivalDistance * ArrivalDistance)
        {
            AdvanceWaypoint();
            return;
        }

        if (_navigationAgent is null || !GodotObject.IsInstanceValid(_navigationAgent) ||
            !_navigationAgent.IsInsideTree())
        {
            StopMovement(updateAnimation: false);
            return;
        }

        Rid map = _navigationAgent.GetNavigationMap();
        if (!map.IsValid || NavigationServer3D.MapGetIterationId(map) == 0 ||
            NavigationServer3D.MapGetRegions(map).Count == 0)
        {
            StopMovement(updateAnimation: false);
            return;
        }

        if (!_hasNavigationTarget || _navigationTarget.DistanceTo(destination) > .12f)
        {
            Vector3 nearestStart = NavigationServer3D.MapGetClosestPoint(map, _merchant.GlobalPosition);
            Vector3 nearestTarget = NavigationServer3D.MapGetClosestPoint(map, destination);
            // Shopkeeper paths are intentionally tiny. Reject any point that is
            // not close to the stall's navigation surface instead of teleporting.
            if (nearestStart.DistanceTo(_merchant.GlobalPosition) > 1.1f ||
                nearestTarget.DistanceTo(destination) > 1.45f)
            {
                AdvanceWaypoint();
                return;
            }

            _navigationTarget = destination;
            _navigationAgent.TargetPosition = nearestTarget;
            _hasNavigationTarget = true;
            _navigationPathWait = 0;
        }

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

        Vector3 direction = nextPathPosition - _merchant.GlobalPosition;
        direction.Y = 0;
        if (direction.LengthSquared() <= .0004f)
        {
            StopNavigationVelocityOnly();
            return;
        }

        Vector3 facing = direction.Normalized();
        float turnWeight = Mathf.Clamp(
            (float)(_profile.TurnSpeedDegrees * Mathf.Pi / 180.0 * delta), 0, 1);
        Basis targetBasis = Basis.LookingAt(facing, Vector3.Up);
        _merchant.GlobalBasis =
            _merchant.GlobalBasis.Slerp(targetBasis, turnWeight).Orthonormalized();

        _pendingAvoidanceDelta = delta;
        _awaitingAvoidanceVelocity = true;
        _navigationAgent.MaxSpeed = Math.Max(.2f, _profile.MoveSpeed);
        _navigationAgent.Velocity = facing * _profile.MoveSpeed;
        SetMoving(true);
    }

    private Vector3[] GetRoute(NpcRoutinePeriod period)
    {
        if (_profile is null)
            return [];
        Vector3[] offsets = period switch
        {
            NpcRoutinePeriod.Dawn => _profile.DawnOffsets,
            NpcRoutinePeriod.Day => _profile.DayOffsets,
            NpcRoutinePeriod.Evening => _profile.EveningOffsets,
            NpcRoutinePeriod.Night => _profile.NightOffsets,
            _ => _profile.DayOffsets
        };
        return offsets.Select(offset => _homePosition + offset).ToArray();
    }

    private void RefreshSchedule(bool force)
    {
        float hour = WorldService.Instance is not null &&
            GodotObject.IsInstanceValid(WorldService.Instance)
                ? WorldService.Instance.WorldTimeHours
                : 9f;
        NpcRoutinePeriod nextPeriod = AmbientVillagerWanderBehaviour.ResolveSchedulePeriod(hour);
        if (!force && nextPeriod == _schedulePeriod)
            return;

        _schedulePeriod = nextPeriod;
        _waypointIndex = 0;
        _pauseRemaining = .3f;
        StopMovement();
    }

    private void AdvanceWaypoint()
    {
        Vector3[] route = GetRoute(_schedulePeriod);
        if (route.Length == 0)
            return;
        _waypointIndex = (_waypointIndex + 1) % route.Length;
        _pauseRemaining = Math.Max(.6d, _profile?.PauseAtWaypointSeconds ?? 1.8f);
        StopMovement();
    }

    private void SetMoving(bool moving)
    {
        _isMoving = moving;
        if (_merchant is null || _profile is null)
            return;
        string clip = moving
            ? "Walk"
            : MerchantRoutineCatalog.GetAmbientAnimation(_profile, _schedulePeriod);
        _merchant.SetAmbientRoutineAnimation(clip);
    }

    private void StopMovement(bool updateAnimation = true)
    {
        _hasNavigationTarget = false;
        _navigationPathWait = 0;
        StopNavigationVelocityOnly();
        if (updateAnimation)
            SetMoving(false);
    }

    private void StopNavigationVelocityOnly()
    {
        if (_navigationAgent is not null && GodotObject.IsInstanceValid(_navigationAgent))
            _navigationAgent.Velocity = Vector3.Zero;
        _awaitingAvoidanceVelocity = false;
        _isMoving = false;
    }

    private void OnNavigationVelocityComputed(Vector3 safeVelocity)
    {
        if (!_awaitingAvoidanceVelocity || _merchant is null ||
            !GodotObject.IsInstanceValid(_merchant) || !_merchant.IsInsideTree() ||
            _merchant.IsAmbientRoutinePaused)
            return;

        _awaitingAvoidanceVelocity = false;
        Vector3 horizontalVelocity = new(safeVelocity.X, 0f, safeVelocity.Z);
        Vector3 displacement = horizontalVelocity * (float)_pendingAvoidanceDelta;
        Vector3 next = _merchant.GlobalPosition + displacement;
        next.Y = _merchant.GlobalPosition.Y;
        _merchant.GlobalPosition = next;
        SetMoving(displacement.LengthSquared() > .00001f);
    }
}