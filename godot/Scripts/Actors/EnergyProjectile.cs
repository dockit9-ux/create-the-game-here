using Godot;
using EchoesOfTheRift.Systems;
using EchoesOfTheRift.World;

namespace EchoesOfTheRift.Actors;

public partial class EnergyProjectile : Area3D
{
    private Vector3 _direction;
    private float _speed;
    private float _damage;
    private float _remainingRange;
    private int _piercesRemaining;
    private bool _hostile;
    private readonly HashSet<ulong> _hitTargets = new();
    private bool _resolved;

    public static void Spawn(Node? parent, Vector3 origin, Vector3 direction, float damage,
        float speed, float radius, float range = 24f, int pierceCount = 0,
        bool hostile = false)
    {
        if (parent is null) return;
        var projectile = new EnergyProjectile
        {
            Position = origin,
            _direction = direction.Normalized(),
            _damage = damage,
            _speed = Math.Max(1f, speed),
            _remainingRange = Math.Max(1f, range),
            _piercesRemaining = Math.Max(0, pierceCount),
            _hostile = hostile
        };
        parent.AddChild(projectile);
        var sphere = new SphereMesh { Radius = radius, Height = radius * 2 };
        projectile.AddChild(new MeshInstance3D
        {
            Mesh = sphere,
            MaterialOverride = new StandardMaterial3D
            {
                AlbedoColor = new Color(.05f,.45f,1,.8f),
                EmissionEnabled = true,
                Emission = new Color(.03f,.26f,1),
                EmissionEnergyMultiplier = 2.4f
            }
        });
        projectile.AddChild(new CollisionShape3D { Shape = new SphereShape3D { Radius = radius } });
        projectile.CollisionLayer = 0;
        projectile.CollisionMask = hostile ? 1u : 5u;
        projectile.BodyEntered += projectile.OnBodyEntered;
        projectile.AreaEntered += projectile.OnAreaEntered;
    }

    public override void _PhysicsProcess(double delta)
    {
        if (_resolved) return;
        float travel = _speed * (float)delta;
        GlobalPosition += _direction * travel;
        _remainingRange -= travel;
        if (_remainingRange <= 0) QueueFree();
    }

    private void OnBodyEntered(Node3D body)
    {
        if (_resolved || !_hitTargets.Add(body.GetInstanceId())) return;
        if (_hostile && body is PlayerCharacter player)
        {
            player.TakeDamage(_damage, GlobalPosition);
            _resolved = true;
            QueueFree();
        }
        else if (!_hostile && body is EnemyCharacter enemy)
        {
            enemy.TakeDamage(_damage, GlobalPosition);
            if (_piercesRemaining > 0) { _piercesRemaining--; return; }
            _resolved = true;
            QueueFree();
        }
        else if (!_hostile && body is WorldDestructible destructible)
        {
            destructible.ApplyDamage(_damage);
            _resolved = true;
            QueueFree();
        }
        else if (body is StaticBody3D)
        {
            _resolved = true;
            QueueFree();
        }
    }

    private void OnAreaEntered(Area3D area)
    {
        if (area.GetParent() is Node3D parent) OnBodyEntered(parent);
    }
}
