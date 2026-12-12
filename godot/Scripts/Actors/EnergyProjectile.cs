using Godot;

namespace EchoesOfTheRift.Actors;

public partial class EnergyProjectile : Area3D
{
    private Vector3 _direction;
    private float _speed;
    private float _damage;
    private double _life = 4.0;
    private bool _resolved;

    public static void Spawn(Node? parent, Vector3 origin, Vector3 direction, float damage, float speed, float radius)
    {
        if (parent is null) return;
        var projectile = new EnergyProjectile
        {
            Position = origin,
            _direction = direction.Normalized(),
            _damage = damage,
            _speed = speed
        };
        parent.AddChild(projectile);
        var sphere = new SphereMesh { Radius = radius, Height = radius * 2 };
        var mesh = new MeshInstance3D { Mesh = sphere };
        var material = new StandardMaterial3D
        {
            AlbedoColor = new Color(.05f, .45f, 1, .8f),
            EmissionEnabled = true,
            Emission = new Color(.03f, .26f, 1),
            EmissionEnergyMultiplier = 2.4f
        };
        mesh.MaterialOverride = material;
        projectile.AddChild(mesh);
        var collision = new CollisionShape3D { Shape = new SphereShape3D { Radius = radius } };
        projectile.AddChild(collision);
        projectile.CollisionLayer = 0;
        projectile.CollisionMask = 4;
        projectile.BodyEntered += projectile.OnBodyEntered;
    }

    public override void _PhysicsProcess(double delta)
    {
        if (_resolved) return;
        GlobalPosition += _direction * _speed * (float)delta;
        _life -= delta;
        if (_life <= 0) QueueFree();
    }

    private void OnBodyEntered(Node3D body)
    {
        if (_resolved || !body.IsInGroup("enemies")) return;
        _resolved = true;
        if (body is EnemyCharacter enemy) enemy.TakeDamage(_damage, GlobalPosition);
        QueueFree();
    }
}
