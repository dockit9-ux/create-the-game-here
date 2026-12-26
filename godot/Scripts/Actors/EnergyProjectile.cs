using Godot;
using EchoesOfTheRift.Combat;
using EchoesOfTheRift.Systems;
using EchoesOfTheRift.World;

namespace EchoesOfTheRift.Actors;

public partial class EnergyProjectile : Area3D, IPooledObject
{
    private const string PoolKey = "res://scenes/effects/energy_projectile.tscn";
    private static PackedScene? _packedScene;
    private static SphereMesh? _sharedMesh;
    private static StandardMaterial3D? _sharedMaterial;
    private static readonly Dictionary<string, StandardMaterial3D> VisualMaterialCache =
        new(StringComparer.OrdinalIgnoreCase);

    private Vector3 _direction;
    private Vector3 _velocity;
    private float _speed;
    private float _gravity;
    private float _remainingLifetime;
    private float _knockback;
    private Node3D? _source;
    private float _damage;
    private float _remainingRange;
    private int _piercesRemaining;
    private bool _hostile;
    private string _impactStyle = "energy_weapon";
    private string _impactFormId = "";
    private bool _resolved;
    private readonly HashSet<ulong> _hitTargets = new();

    private MeshInstance3D _visual = null!;
    private CollisionShape3D _collision = null!;

    public static Color ResolveProjectileColor(
        string weaponStyle, string formId = "", bool hostile = false)
    {
        if (hostile || string.IsNullOrWhiteSpace(formId))
            return new Color(.05f, .45f, 1f, .82f);

        Color accent = HeroPresentationProfiles.ResolveWeaponTrailColor(formId, weaponStyle);
        return new Color(accent.R, accent.G, accent.B, .84f);
    }

    private static StandardMaterial3D ResolveProjectileMaterial(
        string weaponStyle, string formId, bool hostile)
    {
        if (hostile || string.IsNullOrWhiteSpace(formId))
        {
            return _sharedMaterial ??= new StandardMaterial3D
            {
                AlbedoColor = new Color(.05f, .45f, 1f, .82f),
                EmissionEnabled = true,
                Emission = new Color(.03f, .26f, 1f),
                EmissionEnergyMultiplier = 2.4f,
                Transparency = BaseMaterial3D.TransparencyEnum.Alpha
            };
        }

        string canonicalForm = HeroPresentationProfiles.ResolveFormId(formId);
        string style = string.IsNullOrWhiteSpace(weaponStyle)
            ? "single_sword"
            : weaponStyle.Trim().ToLowerInvariant();
        string cacheKey = canonicalForm + "|" + style;
        if (VisualMaterialCache.TryGetValue(cacheKey, out StandardMaterial3D? cached))
            return cached;

        Color color = ResolveProjectileColor(style, canonicalForm);
        var material = new StandardMaterial3D
        {
            ShadingMode = BaseMaterial3D.ShadingModeEnum.Unshaded,
            AlbedoColor = color,
            Transparency = BaseMaterial3D.TransparencyEnum.Alpha,
            EmissionEnabled = true,
            Emission = new Color(color.R, color.G, color.B, 1f),
            EmissionEnergyMultiplier = 2.65f,
            Roughness = .34f
        };
        VisualMaterialCache.Add(cacheKey, material);
        return material;
    }

    public static int CachedVisualMaterialCount => VisualMaterialCache.Count;

    public override void _Ready()
    {
        AddToGroup("projectiles");
        _visual = new MeshInstance3D
        {
            Mesh = _sharedMesh ??= new SphereMesh { Radius = .5f, Height = 1f },
            MaterialOverride = ResolveProjectileMaterial("", "", hostile: true)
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
        bool hostile = false, float gravity = 0, float lifetime = 0,
        float knockback = 0, Node3D? source = null,
        string impactStyle = "energy_weapon", string impactFormId = "")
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

        projectile.Configure(direction, damage, speed, radius, range, pierceCount,
            hostile, gravity, lifetime, knockback, source, impactStyle, impactFormId);
    }

    private void Configure(Vector3 direction, float damage, float speed, float radius,
        float range, int pierceCount, bool hostile, float gravity, float lifetime,
        float knockback, Node3D? source, string impactStyle, string impactFormId)
    {
        _direction = direction.LengthSquared() > .0001f ? direction.Normalized() : -GlobalBasis.Z;
        _damage = Math.Max(0, damage);
        _speed = Math.Max(1f, speed);
        _velocity = _direction * _speed;
        _gravity = Math.Max(0, gravity);
        _remainingLifetime = Math.Max(0, lifetime);
        _knockback = Math.Max(0, knockback);
        _source = source;
        _remainingRange = Math.Max(1f, range);
        _piercesRemaining = Math.Max(0, pierceCount);
        _hostile = hostile;
        _impactStyle = string.IsNullOrWhiteSpace(impactStyle) ? "energy_weapon" : impactStyle.Trim();
        _impactFormId = string.IsNullOrWhiteSpace(impactFormId)
            ? ""
            : HeroPresentationProfiles.ResolveFormId(impactFormId);
        _visual.MaterialOverride = ResolveProjectileMaterial(
            _impactStyle, _impactFormId, _hostile);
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

        float dt = (float)delta;
        if (_gravity > 0)
        {
            _velocity.Y -= _gravity * dt;
            _direction = _velocity.LengthSquared() > .0001f ? _velocity.Normalized() : _direction;
        }

        Vector3 displacement = _velocity * dt;
        GlobalPosition += displacement;
        _remainingRange -= displacement.Length();
        if (_remainingLifetime > 0)
        {
            _remainingLifetime = Math.Max(0, _remainingLifetime - dt);
            if (_remainingLifetime <= 0)
            {
                Despawn();
                return;
            }
        }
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
        _source = null;
        _impactFormId = "";
        _impactStyle = "energy_weapon";
        _gravity = 0;
        _remainingLifetime = 0;
        _knockback = 0;
        _velocity = Vector3.Zero;
        Monitoring = false;
        Monitorable = false;
    }

    private void OnBodyEntered(Node3D body)
    {
        if (_resolved || !_hitTargets.Add(body.GetInstanceId())) return;

        if (_hostile && body is PlayerCharacter player)
        {
            player.ReceiveDamage(new DamageInfo(_damage, GlobalPosition, _direction, _source));
            Despawn();
        }
        else if (!_hostile && body is EnemyCharacter enemy)
        {
            enemy.ReceiveDamage(new DamageInfo(_damage, GlobalPosition, _direction, _source));
            CombatImpactFeedback.Spawn(
                GetTree().CurrentScene, GlobalPosition, _direction, _impactStyle,
                formId: _impactFormId);
            if (_knockback > 0 && _direction.LengthSquared() > .001f)
                enemy.ApplyKnockback(_direction, _knockback);
            if (_piercesRemaining > 0)
            {
                _piercesRemaining--;
                return;
            }
            Despawn();
        }
        else if (!_hostile && body is WorldDestructible destructible)
        {
            destructible.ReceiveDamage(new DamageInfo(_damage, GlobalPosition, _direction, _source));
            CombatImpactFeedback.Spawn(
                GetTree().CurrentScene, GlobalPosition, _direction, _impactStyle,
                formId: _impactFormId);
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

        // Physics signals run while the physics server is flushing callbacks.
        // Do not reparent this Area3D from inside BodyEntered/AreaEntered: doing so
        // can invalidate the scene-tree child table during the physics flush.
        // Disable further contacts immediately, then release the node on the
        // deferred main-thread queue after the signal callback has returned.
        _resolved = true;
        Monitoring = false;
        Monitorable = false;
        CollisionLayer = 0;
        CollisionMask = 0;
        SetPhysicsProcess(false);
        Callable.From(ReturnToPoolDeferred).CallDeferred();
    }

    private void ReturnToPoolDeferred()
    {
        if (!GodotObject.IsInstanceValid(this))
            return;

        RuntimeObjectPool? pool = RuntimeObjectPool.Instance;
        if (pool is null || !GodotObject.IsInstanceValid(pool) || !pool.Return(this))
            QueueFree();
    }
}
