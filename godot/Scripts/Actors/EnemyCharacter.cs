using Godot;
using EchoesOfTheRift.Core;
using EchoesOfTheRift.Systems;

namespace EchoesOfTheRift.Actors;

public partial class EnemyCharacter : CharacterBody3D
{
    [Export] public string ArchetypeId { get; set; } = "riftling";
    [Export] public int XpReward { get; set; } = 22;
    [Export] public int CurrencyReward { get; set; } = 8;
    [Export] public bool IsBoss { get; set; }
    [Export] public string BossId { get; set; } = "";
    [Export] public string DisplayName { get; set; } = "";

    public float MaxHealth { get; protected set; } = 55;
    public float Health { get; protected set; } = 55;
    public float AttackDamage { get; protected set; } = 8;
    public float MoveSpeed { get; protected set; } = 3.3f;
    public float AttackRange { get; protected set; } = 1.8f;

    protected PlayerCharacter? Target;
    protected double AttackCooldown;
    private double _thinkClock;
    protected double _telegraphClock;
    protected Vector3 _warnedPosition;
    protected double RecoveryRemaining;
    private Vector3 _desiredDirection;
    private NavigationAgent3D? _navigation;
    private MeshInstance3D? _visual;
    private bool _dead;
    private bool _rangedAttack;
    private double _staggerRemaining;

    public override void _Ready()
    {
        AddToGroup("enemies");
        Configure(ArchetypeId);
        _navigation = GetNodeOrNull<NavigationAgent3D>("NavigationAgent3D");
        _visual = GetNodeOrNull<MeshInstance3D>("Visual");
        Target = PlayerTargetResolver.Resolve(GetTree());
        RefreshMaterial();
    }

    public void Configure(string archetype)
    {
        ArchetypeId = archetype;
        if (!GameCatalog.Enemies.TryGetValue(archetype, out EnemyDefinition? definition))
            definition = GameCatalog.Enemies["riftling"];
        MaxHealth = Health = definition.Health;
        AttackDamage = definition.Damage;
        MoveSpeed = definition.Speed;
        AttackRange = definition.Range;
        DisplayName = archetype;
        _rangedAttack = definition.Role is "ranged" or "magic";
        if (_rangedAttack && AttackRange < 7f) AttackRange = 8f;
    }

    public override void _PhysicsProcess(double deltaValue)
    {
        if (_dead) return;
        float delta = (float)deltaValue;
        AttackCooldown = Math.Max(0, AttackCooldown - delta);
        RecoveryRemaining = Math.Max(0, RecoveryRemaining - delta);
        if (!IsOnFloor()) Velocity += GetGravity() * delta;
        else if (Velocity.Y < 0) Velocity = new Vector3(Velocity.X, -.5f, Velocity.Z);

        if (_staggerRemaining > 0)
        {
            _staggerRemaining = Math.Max(0, _staggerRemaining - delta);
            _telegraphClock = 0;
            Velocity = new Vector3(
                Mathf.MoveToward(Velocity.X, 0, 18 * delta),
                Velocity.Y,
                Mathf.MoveToward(Velocity.Z, 0, 18 * delta));
            MoveAndSlide();
            return;
        }

        if (Target is null || !GodotObject.IsInstanceValid(Target) || !Target.IsInsideTree())
        {
            PlayerTargetResolver.Invalidate(Target);
            Target = PlayerTargetResolver.Resolve(GetTree());
        }
        if (Target is null)
        {
            MoveAndSlide();
            return;
        }

        float distance = GlobalPosition.DistanceTo(Target.GlobalPosition);
        _thinkClock -= delta;
        if (_thinkClock <= 0)
        {
            _thinkClock = distance < 14 ? .18 : distance < 35 ? .65 : 1.2;
            _desiredDirection = (Target.GlobalPosition - GlobalPosition);
            _desiredDirection.Y = 0;
            _desiredDirection = _desiredDirection.Normalized();
            if (_navigation is not null) _navigation.TargetPosition = Target.GlobalPosition;
        }

        if (_telegraphClock > 0)
        {
            _telegraphClock -= delta;
            Velocity = new Vector3(Mathf.MoveToward(Velocity.X, 0, 18 * delta), Velocity.Y,
                Mathf.MoveToward(Velocity.Z, 0, 18 * delta));
            if (_telegraphClock <= 0) ResolveAttack();
        }
        else if (RecoveryRemaining > 0)
        {
            Velocity = new Vector3(
                Mathf.MoveToward(Velocity.X, 0, 16 * delta),
                Velocity.Y,
                Mathf.MoveToward(Velocity.Z, 0, 16 * delta));
        }
        else if (distance > AttackRange * (_rangedAttack ? .62f : .88f) && distance < 48)
        {
            Vector3 direction = _desiredDirection;
            if (_navigation is not null && !_navigation.IsNavigationFinished())
            {
                Vector3 next = _navigation.GetNextPathPosition() - GlobalPosition;
                next.Y = 0;
                if (next.LengthSquared() > .01f) direction = next.Normalized();
            }
            float stopFactor = _rangedAttack && distance < AttackRange * .82f ? 0f : distance < 4.5f ? .55f : 1f;
            Velocity = new Vector3(
                Mathf.MoveToward(Velocity.X, direction.X * MoveSpeed * stopFactor, 10 * delta),
                Velocity.Y,
                Mathf.MoveToward(Velocity.Z, direction.Z * MoveSpeed * stopFactor, 10 * delta));
            if (_desiredDirection.LengthSquared() > .1f)
                Rotation = new Vector3(Rotation.X, Mathf.LerpAngle(Rotation.Y,
                    Mathf.Atan2(-_desiredDirection.X, -_desiredDirection.Z), 6 * delta), Rotation.Z);
            if (_rangedAttack && distance <= AttackRange * .9f && AttackCooldown <= 0)
                BeginTelegraph();
        }
        else
        {
            Velocity = new Vector3(Mathf.MoveToward(Velocity.X, 0, 16 * delta), Velocity.Y,
                Mathf.MoveToward(Velocity.Z, 0, 16 * delta));
            if (AttackCooldown <= 0) BeginTelegraph();
        }
        MoveAndSlide();
    }

    protected virtual void BeginTelegraph()
    {
        _warnedPosition = Target?.GlobalPosition ?? GlobalPosition;
        _telegraphClock = AttackDamage > 18 ? .72 : _rangedAttack ? .82 : .48;
        AttackCooldown = AttackDamage > 18 ? 1.55 : _rangedAttack ? 1.8 : 1.08;
        RefreshMaterial(true);
    }

    protected virtual void ResolveAttack()
    {
        if (Target is null || !GodotObject.IsInstanceValid(Target)) return;
        float warnedDistance = Target.GlobalPosition.DistanceTo(_warnedPosition);
        float currentDistance = Target.GlobalPosition.DistanceTo(GlobalPosition);
        if (warnedDistance > AttackRange + .55f) { RefreshMaterial(); return; }
        if (_rangedAttack)
        {
            Vector3 origin = GlobalPosition + Vector3.Up * 1.25f;
            Vector3 aim = (_warnedPosition + Vector3.Up * .9f - origin).Normalized();
            EnergyProjectile.Spawn(GetTree().CurrentScene, origin, aim, AttackDamage,
                11f, .20f, AttackRange + 6f, hostile: true, source: this);
        }
        else if (currentDistance <= AttackRange + 1.1f)
            Target.TakeDamage(AttackDamage, GlobalPosition, this);
        RefreshMaterial();
    }

    public void ApplyKnockback(Vector3 direction, float force)
    {
        if (_dead || force <= 0 || direction.LengthSquared() < .001f) return;
        Vector3 impulse = direction.Normalized() * Math.Min(force, 20f);
        Velocity += impulse;
    }

    public virtual void ApplyStagger(float duration)
    {
        if (_dead || duration <= 0) return;
        _staggerRemaining = Math.Max(_staggerRemaining, duration);
        _telegraphClock = 0;
        RecoveryRemaining = Math.Max(RecoveryRemaining, duration);
        AttackCooldown = Math.Max(AttackCooldown, duration);
        RefreshMaterial(true);
    }

    public virtual void TakeDamage(float amount, Vector3 sourcePosition)
    {
        if (_dead || amount <= 0) return;
        Health = Math.Max(0, Health - amount);
        if (sourcePosition != Vector3.Zero)
        {
            Vector3 knockback = (GlobalPosition - sourcePosition).Normalized();
            Velocity += new Vector3(knockback.X * 2, 0, knockback.Z * 2);
        }
        if (Health <= 0) Die();
        else RefreshMaterial(true);
    }

    protected virtual void Die()
    {
        if (_dead) return;
        _dead = true;
        RemoveFromGroup("enemies");
        ProgressionService.Instance.AddExperience(XpReward);
        InventoryService.Instance.AddCurrency(CurrencyReward);
        QuestService.Instance.AddProgressBySignal("combat.enemy_defeated");
        if (IsBoss && !string.IsNullOrEmpty(BossId))
            WorldService.Instance.MarkBossDefeated(BossId);
        var tween = CreateTween();
        tween.TweenProperty(this, "scale", Vector3.One * .01f, .35);
        tween.TweenCallback(Callable.From(QueueFree));
    }

    protected void RefreshMaterial(bool alert = false)
    {
        if (_visual is null) return;
        _visual.MaterialOverride = new StandardMaterial3D
        {
            AlbedoColor = alert ? new Color(.95f, .28f, .16f) :
                IsBoss ? new Color(.36f, .16f, .24f) : new Color(.28f, .42f, .33f),
            Roughness = .74f
        };
    }
}
