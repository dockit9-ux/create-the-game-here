using Godot;
using EchoesOfTheRift.Systems;
using EchoesOfTheRift.World;

namespace EchoesOfTheRift.Actors;

public partial class EnergyProjectile : Area3D, IPooledObject
{
    private const string PoolKey = "res://scenes/effects/energy_projectile.tscn";
    private static PackedScene? _packedScene;
    private static SphereMesh? _sharedMesh;
    private static StandardMaterial3D? _sharedMaterial;

    private Vector3 _direction;
    private float _speed;
    private float _damage;
    private float _remainingRange;
    private int _piercesRemaining;
    private bool _hostile;
    private bool _resolved;
    private readonly HashSet<ulong> _hitTargets = new();

    private MeshInstance3D _visual = null!;
    private CollisionShape3D _collision = null!;

    public override void _Ready()
    {
        AddToGroup("projectiles");
        _visual = new MeshInstance3D
        {
            Mesh = _sharedMesh ??= new SphereMesh { Radius = .5f, Height = 1f },
            MaterialOverride = _sharedMaterial ??= new StandardMaterial3D
            {
                AlbedoColor = new Color(.05f,.45f,1,.8f),
                EmissionEnabled = true,
                Emission = new Color(.03f,.26f,1),
                EmissionEnergyMultiplier = 2.4f
            }
        };
        AddChild(_visual);

        _collision = new CollisionShape3D { Shape = new SphereShape3D() };
        AddChild(_collision);
        Monitoring = false;
        Monitorable = false;
        CollisionLayer = 0;
        CollisionMask = 0;

        BodyEntered += OnBodyEntered;
        AreaEntered += OnAreaEntered;
    }

    public static void Spawn(Node? parent, Vector3 origin, Vector3 direction, float damage,
        float speed, float radius, float range = 24f, int pierceCount = 0,
        bool hostile = false)
    {
        if (parent is null || !GodotObject.IsInstanceValid(parent)) return;

        _packedScene ??= GD.Load<PackedScene>(PoolKey);
        EnergyProjectile? projectile = _packedScene is not null && RuntimeObjectPool.Instance is not null
            ? RuntimeObjectPool.Instance.Rent<EnergyProjectile>(
                PoolKey, _packedScene, parent, new Transform3D(Basis.Identity, origin))
            : null;

        if (projectile is null)
        {
            projectile = new EnergyProjectile();
            parent.AddChild(projectile);
            projectile.GlobalPosition = origin;
        }

        projectile.Configure(direction, damage, speed, radius, range, pierceCount, hostile);
    }

    private void Configure(Vector3 direction, float damage, float speed, float radius,
        float range, int pierceCount, bool hostile)
    {
        _direction = direction.LengthSquared() > .0001f ? direction.Normalized() : -GlobalBasis.Z;
        _damage = Math.Max(0, damage);
        _speed = Math.Max(1f, speed);
        _remainingRange = Math.Max(1f, range);
        _piercesRemaining = Math.Max(0, pierceCount);
        _hostile = hostile;
        _resolved = false;
        _hitTargets.Clear();

        float safeRadius = Math.Max(.05f, radius);
        _visual.Scale = Vector3.One * (safeRadius * 2f);
        if (_collision.Shape is SphereShape3D sphere)
            sphere.Radius = safeRadius;

        CollisionLayer = 0;
        CollisionMask = hostile ? 1u : 5u;
        Monitorable = true;
        Monitoring = true;
        SetPhysicsProcess(true);
    }

    public override void _PhysicsProcess(double delta)
    {
        if (_resolved) return;

        float travel = _speed * (float)delta;
        GlobalPosition += _direction * travel;
        _remainingRange -= travel;
        if (_remainingRange <= 0)
            Despawn();
    }

    public void OnPoolRent()
    {
        _resolved = false;
        _hitTargets.Clear();
    }

    public void OnPoolReturn()
    {
        _resolved = true;
        _hitTargets.Clear();
        Monitoring = false;
        Monitorable = false;
    }

    private void OnBodyEntered(Node3D body)
    {
        if (_resolved || !_hitTargets.Add(body.GetInstanceId())) return;

        if (_hostile && body is PlayerCharacter player)
        {
            player.TakeDamage(_damage, GlobalPosition);
            Despawn();
        }
        else if (!_hostile && body is EnemyCharacter enemy)
        {
            enemy.TakeDamage(_damage, GlobalPosition);
            if (_piercesRemaining > 0)
            {
                _piercesRemaining--;
                return;
            }
            Despawn();
        }
        else if (!_hostile && body is WorldDestructible destructible)
        {
            destructible.ApplyDamage(_damage);
            Despawn();
        }
        else if (body is StaticBody3D)
            Despawn();
    }

    private void OnAreaEntered(Area3D area)
    {
        if (area.GetParent() is Node3D parent)
            OnBodyEntered(parent);
    }

    private void Despawn()
    {
        if (_resolved) return;
        _resolved = true;
        if (RuntimeObjectPool.Instance is null || !RuntimeObjectPool.Instance.Return(this))
            QueueFree();
    }
}
