using Godot;

namespace EchoesOfTheRift.World;

/// <summary>
/// Port of Unity AmbientVillagerWanderBehaviour. Waypoints are authored in world
/// coordinates, the route loops, and processing pauses with the game tree.
/// </summary>
public partial class AmbientVillagerWanderBehaviour : Node3D
{
    [Export] public Godot.Collections.Array<Vector3> Waypoints { get; set; } = new();
    [Export(PropertyHint.Range, "0.05,5.0,0.05")] public float MoveSpeed { get; set; } = 0.75f;
    [Export(PropertyHint.Range, "1,720,1")] public float TurnSpeedDegrees { get; set; } = 300f;
    [Export(PropertyHint.Range, "0,10,0.1")] public float PauseAtWaypointSeconds { get; set; } = 1.1f;
    [Export(PropertyHint.Range, "0.05,2,0.01")] public float ArrivalDistance { get; set; } = 0.22f;

    private int _waypointIndex;
    private double _pauseRemaining;
    private bool _routeReady;

    public bool HasRoute => Waypoints is not null && Waypoints.Count >= 2;

    public override void _Ready()
    {
        _routeReady = HasRoute;
        _waypointIndex = 0;
        _pauseRemaining = Math.Max(0, PauseAtWaypointSeconds);
    }

    public override void _PhysicsProcess(double delta)
    {
        if (!_routeReady || !HasRoute || delta <= 0)
            return;

        if (_pauseRemaining > 0)
        {
            _pauseRemaining = Math.Max(0, _pauseRemaining - delta);
            return;
        }

        Vector3 destination = Waypoints[_waypointIndex];
        Vector3 direction = destination - GlobalPosition;
        direction.Y = 0;

        if (direction.LengthSquared() <= ArrivalDistance * ArrivalDistance)
        {
            _waypointIndex = (_waypointIndex + 1) % Waypoints.Count;
            _pauseRemaining = Math.Max(0, PauseAtWaypointSeconds);
            return;
        }

        Vector3 facing = direction.Normalized();
        float turnWeight = Mathf.Clamp((float)(TurnSpeedDegrees * Mathf.Pi / 180.0 * delta), 0, 1);
        Basis targetBasis = Basis.LookingAt(facing, Vector3.Up);
        GlobalBasis = GlobalBasis.Slerp(targetBasis, turnWeight).Orthonormalized();

        Vector3 next = GlobalPosition.MoveToward(destination, Math.Max(0.05f, MoveSpeed) * (float)delta);
        next.Y = GlobalPosition.Y;
        GlobalPosition = next;
    }

    public void Configure(IEnumerable<Vector3> route, float speed = 0.75f,
        float rotationSpeed = 300f, float pauseSeconds = 1.1f)
    {
        var points = new Godot.Collections.Array<Vector3>();
        foreach (Vector3 point in route)
            points.Add(point);
        Waypoints = points;
        MoveSpeed = Math.Max(0.05f, speed);
        TurnSpeedDegrees = Math.Max(1f, rotationSpeed);
        PauseAtWaypointSeconds = Math.Max(0, pauseSeconds);
        _waypointIndex = 0;
        _pauseRemaining = PauseAtWaypointSeconds;
        _routeReady = HasRoute;
    }
}
