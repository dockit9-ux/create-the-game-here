using Godot;
using EchoesOfTheRift.Combat;
using EchoesOfTheRift.Core;
using EchoesOfTheRift.Systems;
using EchoesOfTheRift.World;

namespace EchoesOfTheRift.Actors;

public enum EnemyState { Idle, Roaming, Chasing, Attacking, Dead }

/// <summary>
/// Godot C# adaptation of the preserved Unity EnemyBrain.
/// The ten original enemy families keep distinct movement, aggro, range, telegraph,
/// projectile, roaming, flying, ambush, elite and corrupted-regeneration behaviors.
/// </summary>
public partial class EnemyCharacter : CharacterBody3D, IDamageable, IRegionStreamable
{
    private static readonly float[] AvoidanceAngles = [0, 25, -25, 50, -50, 75, -75, 105, -105, 145, -145, 180];

    [Export] public string ArchetypeId { get; set; } = "riftling";
    [Export] public int XpReward { get; set; } = 20;
    [Export] public int CurrencyReward { get; set; } = 0;
    [Export] public bool IsBoss { get; set; }
    [Export] public string BossId { get; set; } = "";
    [Export] public string DisplayName { get; set; } = "";
    [Export] public uint TargetCollisionMask { get; set; } = uint.MaxValue;
    [Export] public Godot.Collections.Array<Vector3> PatrolWaypoints { get; set; } = new();

    public float MaxHealth { get; protected set; } = 55;
    public float Health { get; protected set; } = 55;
    public float AttackDamage { get; protected set; } = 9;
    public float MoveSpeed { get; protected set; } = 2.8f;
    public float AttackRange { get; protected set; } = 1.8f;
    public float AggroRange { get; protected set; } = 12f;
    public float DisengageRange { get; protected set; } = 18f;
    public float AttackCooldownDuration { get; private set; } = 1.6f;
    public float ThinkInterval { get; protected set; } = .2f;
    public float ProjectileSpeed { get; private set; } = 13.5f;
    public float ProjectileGravity { get; private set; } = .8f;
    public float PreferredRangedDistance { get; private set; } = 6.5f;
    public float AttackTelegraphSeconds => _attackTelegraphSeconds;
    public bool IsFlying { get; private set; }
    public bool IsRanged { get; private set; }
    public bool UsesHeavyTelegraph => _heavyTelegraph;
    public bool IsRoamingCreature => _isRoamingCreature;
    public bool IsCorrupted => _isCorrupted;
    public bool IsAmbushArchetype => ArchetypeId == "stalker";
    public float CorruptedRegenerationPerSecond => _corruptedRegenerationPerSecond;
    public EnemyState State { get; private set; } = EnemyState.Idle;

    protected PlayerCharacter? Target;
    protected double AttackCooldown;
    protected double RecoveryRemaining;
    protected double _telegraphClock;
    protected Vector3 _warnedPosition;

    private double _thinkClock;
    private double _staggerRemaining;
    private double _pendingAttackTimer;
    private double _nextRegeneration;
    private double _nextRoam;
    private double _ambushStartedAt = -1;
    private double _avoidanceSideUntil;
    private float _projectileLifetime = 3f;
    private float _projectileRadius = .18f;
    private float _meleeAttackArcDegrees = 150f;
    private float _attackTelegraphSeconds = .62f;
    private float _mediumThinkDistance = 24f;
    private float _farThinkDistance = 45f;
    private float _mediumThinkInterval = .4f;
    private float _farThinkInterval = .8f;
    private float _lostTargetRetryInterval = 1f;
    private float _obstacleProbeDistance = 1.6f;
    private float _obstacleProbeRadius = .32f;
    private float _flyingAltitude = 2.4f;
    private float _flyingBobSpeed = 1.7f;
    private float _flyingBobHeight = .28f;
    private float _ambushTriggerRange = 4.8f;
    private float _ambushBurstSeconds = 1.35f;
    private float _ambushBurstSpeed = 6.1f;
    private float _roamRadius = 8f;
    private float _roamPauseSeconds = 1.8f;
    private float _corruptedRegenerationPerSecond = 2.2f;
    private float _damageTakenMultiplier = 1f;
    private float _gravity = 24f;
    private Vector3 _homePosition;
    private Vector3 _roamDestination;
    private Vector3 _desiredMoveDirection;
    private Vector3 _desiredFacingDirection;
    private Vector3 _lastAvoidanceDirection;
    private Vector3 _pendingAttackPoint;
    private PlayerCharacter? _pendingAttackTarget;
    private int _patrolWaypointIndex;
    private double _nextPatrolMoveTime;
    private bool _pendingTelegraphedAttack;
    private bool _heavyTelegraph;
    private bool _ambushActivated;
    private bool _isRoamingCreature;
    private bool _isCorrupted;
    private bool _isElite;
    private bool _dead;
    private bool _rangedAttack;
    private NavigationAgent3D? _navigation;
    private bool _hasNavigationDestination;
    private Vector3 _lastNavigationDestination;
    private MeshInstance3D? _visual;
    private OriginalActorVisual? _actorVisual;
    private uint _streamCollisionLayer;
    private uint _streamCollisionMask;

    public bool HasOriginalActorVisual => _actorVisual?.IsLoaded == true;
    public bool HasFacialExpressionAnimations =>
        _actorVisual is not null && _actorVisual.HasCompleteFacialPresentation;
    public bool HasPatrolRoute => PatrolWaypoints is not null && PatrolWaypoints.Count >= 2;

    public override void _Ready()
    {
        _streamCollisionLayer = CollisionLayer;
        _streamCollisionMask = CollisionMask;
        AddToGroup("enemies");
        _homePosition = GlobalPosition;
        _roamDestination = _homePosition;
        Configure(ArchetypeId);
        _navigation = GetNodeOrNull<NavigationAgent3D>("NavigationAgent3D");
        if (_navigation is not null)
        {
            _navigation.Radius = .45f;
            _navigation.PathDesiredDistance = .62f;
            _navigation.TargetDesiredDistance = Math.Clamp(AttackRange * .42f, .72f, 1.25f);
            _navigation.NavigationLayers = 1;
        }
        _visual = GetNodeOrNull<MeshInstance3D>("Visual");
        if (_visual is not null)
            _visual.Visible = false; // production actor meshes are loaded from the original Blender rig
        if (!AttachOriginalActorVisual())
        {
            GD.PushError($"Enemy '{ArchetypeId}' cannot spawn without its original rigged model.");
            QueueFree();
            return;
        }
        Target = PlayerTargetResolver.Resolve(GetTree());
        RefreshMaterial();
        PlayActorAnimation("Idle", restart: true);
    }

    public Vector3 StreamWorldPosition => GlobalPosition;
    public bool KeepStreamActive => IsBoss;

    public void SetStreamingState(bool visible, bool simulationEnabled)
    {
        if (_dead || !GodotObject.IsInstanceValid(this))
            return;

        if (IsBoss)
        {
            visible = true;
            simulationEnabled = true;
        }

        Visible = visible;
        CollisionLayer = simulationEnabled ? _streamCollisionLayer : 0u;
        CollisionMask = simulationEnabled ? _streamCollisionMask : 0u;
        ProcessMode = simulationEnabled
            ? ProcessModeEnum.Inherit
            : ProcessModeEnum.Disabled;
        // Preserve normal parent-controlled animation; a dormant actor must not
        // keep its imported AnimationPlayer running independently.
        _actorVisual?.SetAlwaysProcess(false);
    }

    private bool AttachOriginalActorVisual()
    {
        string sourcePath = IsBoss && !string.IsNullOrWhiteSpace(BossId)
            ? World.ActorSceneCatalog.BossScenePath(BossId)
            : World.ActorSceneCatalog.EnemyScenePath(ArchetypeId);

        if (!ResourceLoader.Exists(sourcePath, "PackedScene"))
            return false;

        var visual = new OriginalActorVisual
        {
            Name = "OriginalActorVisual",
            Position = Vector3.Zero
        };
        AddChild(visual);
        float scale = IsBoss ? 1f : .78f;
        if (!visual.LoadOriginalScene(sourcePath, scale))
        {
            visual.QueueFree();
            return false;
        }

        _actorVisual = visual;
        return true;
    }

    protected bool PlayActorAnimation(string clip, bool restart = false, float speed = 1f) =>
        _actorVisual?.Play(clip, restart, speed) ?? false;

    public bool HasAnimatedBoneTrack(string clip, string boneName) =>
        _actorVisual?.HasAnimatedBoneTrack(clip, boneName) == true;

    private void UpdateActorLocomotionAnimation()
    {
        if (_actorVisual is null || _telegraphClock > 0 || RecoveryRemaining > 0)
            return;

        string clip = State switch
        {
            EnemyState.Chasing => "Run",
            EnemyState.Roaming => "Walk",
            EnemyState.Attacking => "Idle",
            EnemyState.Dead => "Defeat",
            _ => "Idle"
        };
        _actorVisual.Play(clip);
    }

    public void Configure(string archetype)
    {
        ArchetypeId = archetype;
        EnemyDefinition definition = GameCatalog.Enemies.GetValueOrDefault(
            archetype, GameCatalog.Enemies["riftling"]);

        MaxHealth = Health = definition.Health;
        AttackDamage = definition.Damage;
        MoveSpeed = definition.Speed;
        AttackRange = definition.Range;
        DisplayName = definition.Id;
        XpReward = definition.Role == "elite" ? 55 : 20;

        AggroRange = 12f;
        DisengageRange = 18f;
        AttackCooldownDuration = 1.6f;
        ThinkInterval = .2f;
        _rangedAttack = false;
        IsFlying = false;
        _isRoamingCreature = false;
        _isCorrupted = false;
        _isElite = false;
        _heavyTelegraph = false;
        _ambushActivated = false;
        _ambushStartedAt = -1;
        _damageTakenMultiplier = 1f;
        _attackTelegraphSeconds = .62f;
        ProjectileSpeed = 13.5f;
        ProjectileGravity = .8f;
        _projectileLifetime = 3f;
        _projectileRadius = .18f;
        PreferredRangedDistance = 6.5f;
        _flyingAltitude = 2.4f;
        _flyingBobSpeed = 1.7f;
        _flyingBobHeight = .28f;
        _ambushTriggerRange = 4.8f;
        _ambushBurstSeconds = 1.35f;
        _ambushBurstSpeed = 6.1f;
        _roamRadius = 8f;
        _roamPauseSeconds = 1.8f;
        _corruptedRegenerationPerSecond = 2.2f;

        // Role IDs are the migrated catalogue's semantic bridge to Unity EnemyArchetype.
        switch (definition.Role)
        {
            case "flanker": // FastAttacker
                SetProfile(4.7f, 1.45f, 7f, .78f, 16f, 22f);
                break;
            case "heavy":
                SetProfile(1.85f, 2.25f, 20f, 2.45f, 13f, 20f);
                _attackTelegraphSeconds = .78f;
                _heavyTelegraph = true;
                break;
            case "ranged":
                SetProfile(2.7f, 10.5f, 8f, 1.65f, 17f, 24f);
                _rangedAttack = true;
                PreferredRangedDistance = 6.8f;
                ProjectileSpeed = 15f;
                ProjectileGravity = .45f;
                break;
            case "flying":
                SetProfile(3.5f, 2.8f, 9f, 1.25f, 17f, 24f);
                IsFlying = true;
                _flyingAltitude = 2.7f;
                break;
            case "magic":
                SetProfile(2.45f, 11.5f, 12f, 2.15f, 18f, 26f);
                _rangedAttack = true;
                PreferredRangedDistance = 8f;
                ProjectileSpeed = 11.5f;
                ProjectileGravity = 0f;
                _projectileRadius = .24f;
                break;
            case "ambush":
                SetProfile(4.25f, 1.55f, 14f, 1.1f, 4.8f, 18f);
                _ambushBurstSpeed = 6.2f;
                break;
            case "burrow": // RoamingCreature
                SetProfile(2.35f, 1.75f, 8f, 1.45f, 10f, 17f);
                _isRoamingCreature = true;
                _roamRadius = 9f;
                _roamPauseSeconds = 1.8f;
                break;
            case "elite":
                SetProfile(2.75f, 2.15f, 16f, 1.55f, 18f, 26f);
                _attackTelegraphSeconds = .52f;
                _heavyTelegraph = true;
                _isElite = true;
                MaxHealth *= 1.65f;
                Health = MaxHealth;
                _damageTakenMultiplier = .58f;
                XpReward = 55;
                break;
            case "hunter": // RiftCorrupted
                SetProfile(3.05f, 1.95f, 12f, 1.35f, 15f, 22f);
                _isCorrupted = true;
                _corruptedRegenerationPerSecond = 2.6f;
                MaxHealth *= 1.18f;
                Health = MaxHealth;
                _damageTakenMultiplier = .82f;
                break;
            default: // BasicMelee
                SetProfile(2.8f, 1.8f, 9f, 1.6f, 12f, 18f);
                break;
        }

        IsRanged = _rangedAttack;

        if (IsInsideTree())
        {
            _homePosition = GlobalPosition;
            _roamDestination = _homePosition;
        }
        _thinkClock = 0;
        AttackCooldown = 0;
        _nextRegeneration = 0;
        _patrolWaypointIndex = 0;
        _nextPatrolMoveTime = 0;
        RefreshMaterial();
    }

    private void SetProfile(float speed, float range, float damage,
        float cooldown, float aggro, float disengage)
    {
        MoveSpeed = speed;
        AttackRange = range;
        AttackDamage = damage;
        AttackCooldownDuration = cooldown;
        AggroRange = aggro;
        DisengageRange = Math.Max(aggro + .5f, disengage);
    }

    public void SetTarget(PlayerCharacter? newTarget)
    {
        Target = newTarget;
        _pendingTelegraphedAttack = false;
        _pendingAttackTarget = null;
        _pendingAttackPoint = Vector3.Zero;
        _telegraphClock = 0;
        State = EnemyState.Idle;
        _desiredMoveDirection = Vector3.Zero;
        _desiredFacingDirection = Vector3.Zero;
        _thinkClock = 0;
    }

    /// <summary>
    /// Applies biome and encounter pressure after the actor has initialized its
    /// authored archetype. Clamping prevents imported content from producing
    /// unbounded stats or breaking attack readability.
    /// </summary>
    public void ApplyEncounterScaling(
        float healthMultiplier,
        float damageMultiplier,
        float movementMultiplier = 1f)
    {
        if (!IsAlive)
            return;

        static float SafeScale(float value) =>
            float.IsFinite(value) ? Mathf.Clamp(value, .5f, 2.5f) : 1f;

        float healthRatio = MaxHealth > .01f
            ? Mathf.Clamp(Health / MaxHealth, .05f, 1f)
            : 1f;
        MaxHealth = Mathf.Clamp(
            MaxHealth * SafeScale(healthMultiplier), 1f, 50_000f);
        Health = Mathf.Clamp(MaxHealth * healthRatio, 1f, MaxHealth);
        AttackDamage = Mathf.Clamp(
            AttackDamage * SafeScale(damageMultiplier), 1f, 5_000f);
        MoveSpeed = Mathf.Clamp(
            MoveSpeed * SafeScale(movementMultiplier), .5f, 20f);
    }

    public void ConfigurePatrol(IEnumerable<Vector3> route)
    {
        PatrolWaypoints.Clear();
        foreach (Vector3 point in route)
            PatrolWaypoints.Add(point);
        _patrolWaypointIndex = 0;
        _nextPatrolMoveTime = 0;
    }

    public override void _PhysicsProcess(double deltaValue)
    {
        if (_dead || Health <= 0) return;
        float delta = (float)deltaValue;

        AttackCooldown = Math.Max(0, AttackCooldown - delta);
        RecoveryRemaining = Math.Max(0, RecoveryRemaining - delta);
        if (!IsFlying && !IsOnFloor())
            Velocity += Vector3.Down * _gravity * delta;
        else if (IsOnFloor() && Velocity.Y < 0)
            Velocity = new Vector3(Velocity.X, -2f, Velocity.Z);

        if (_isCorrupted && Time.GetTicksMsec() / 1000.0 >= _nextRegeneration)
        {
            _nextRegeneration = Time.GetTicksMsec() / 1000.0 + 1.0;
            Health = Math.Min(MaxHealth, Health + _corruptedRegenerationPerSecond);
        }

        if (_staggerRemaining > 0)
        {
            _staggerRemaining = Math.Max(0, _staggerRemaining - delta);
            _telegraphClock = 0;
            _pendingTelegraphedAttack = false;
            _desiredMoveDirection = Vector3.Zero;
            ApplyMovement(delta);
            return;
        }

        if (_telegraphClock > 0)
        {
            _telegraphClock = Math.Max(0, _telegraphClock - delta);
            Velocity = new Vector3(
                Mathf.MoveToward(Velocity.X, 0, 18 * delta),
                Velocity.Y,
                Mathf.MoveToward(Velocity.Z, 0, 18 * delta));
            if (_telegraphClock <= 0)
                ResolveAttack();
            MoveAndSlide();
            return;
        }

        if (RecoveryRemaining > 0)
        {
            _desiredMoveDirection = Vector3.Zero;
            Velocity = new Vector3(
                Mathf.MoveToward(Velocity.X, 0, 16 * delta),
                Velocity.Y,
                Mathf.MoveToward(Velocity.Z, 0, 16 * delta));
            MoveAndSlide();
            return;
        }

        _thinkClock -= delta;
        if (_thinkClock <= 0)
            Think();

        if (_desiredFacingDirection.LengthSquared() > .0001f)
        {
            float desiredYaw = Mathf.Atan2(-_desiredFacingDirection.X, -_desiredFacingDirection.Z);
            Rotation = new Vector3(Rotation.X,
                Mathf.RotateToward(Rotation.Y, desiredYaw, Mathf.DegToRad(540f) * delta),
                Rotation.Z);
        }

        ApplyMovement(delta);
        UpdateActorLocomotionAnimation();
    }

    private void Think()
    {
        float nearInterval = Math.Max(.05f, ThinkInterval);
        _thinkClock = nearInterval;

        if (Target is null || !GodotObject.IsInstanceValid(Target) ||
            !Target.IsInsideTree() || GameState.Instance.Health <= 0)
        {
            PlayerTargetResolver.Invalidate(Target);
            Target = PlayerTargetResolver.Resolve(GetTree());
        }

        if (Target is null)
        {
            ClearNavigationDestination();
            UpdateIdleBehaviour();
            _thinkClock = Math.Max(nearInterval, 1f);
            return;
        }

        Vector3 toTarget = Target.GlobalPosition - GlobalPosition;
        if (!IsFlying) toTarget.Y = 0;
        float distanceSquared = toTarget.LengthSquared();
        float mediumSquared = 24f * 24f;
        float farSquared = 45f * 45f;
        _thinkClock = distanceSquared > farSquared ? Math.Max(nearInterval, .8f) :
            distanceSquared > mediumSquared ? Math.Max(nearInterval, .4f) : nearInterval;

        if (ArchetypeId == "stalker" && !_ambushActivated)
        {
            if (distanceSquared > _ambushTriggerRange * _ambushTriggerRange)
            {
                ClearNavigationDestination();
                State = EnemyState.Idle;
                _desiredMoveDirection = Vector3.Zero;
                _desiredFacingDirection = Vector3.Zero;
                return;
            }
            _ambushActivated = true;
            _ambushStartedAt = Time.GetTicksMsec() / 1000.0;
        }

        float distance = Mathf.Sqrt(distanceSquared);
        if (distance > DisengageRange)
        {
            UpdateIdleBehaviour();
            return;
        }
        if (distance > AggroRange && State is not EnemyState.Chasing and not EnemyState.Attacking)
        {
            UpdateIdleBehaviour();
            return;
        }

        Vector3 direction = distanceSquared > .0025f ? toTarget.Normalized() : -GlobalBasis.Z;
        Vector3 flatDirection = direction;
        flatDirection.Y = 0;
        if (flatDirection.LengthSquared() > .001f)
            _desiredFacingDirection = flatDirection.Normalized();

        if (_rangedAttack)
        {
            ThinkRanged(direction, distance);
            return;
        }

        if (distance > AttackRange || !HasClearLineOfSight(Target))
        {
            State = EnemyState.Chasing;
            Vector3 moveDirection = direction;
            if (!IsFlying)
            {
                moveDirection.Y = 0;
                SetNavigationDestination(Target.GlobalPosition);
            }
            _desiredMoveDirection = ApplyObstacleAvoidance(moveDirection.Normalized());
            return;
        }

        if (IsBoss && AttackCooldown > 0 && distance > AttackRange * .8f)
        {
            State = EnemyState.Chasing;
            SetNavigationDestination(Target.GlobalPosition);
            _desiredMoveDirection = ApplyObstacleAvoidance(direction.Normalized());
            return;
        }

        State = EnemyState.Attacking;
        _desiredMoveDirection = Vector3.Zero;
        if (AttackCooldown <= 0)
        {
            if (_heavyTelegraph || IsBoss)
            {
                _pendingTelegraphedAttack = !IsBoss;
                _pendingAttackTarget = Target;
                _pendingAttackPoint = Target.GlobalPosition;
                BeginTelegraph();
            }
            else
            {
                AttackCooldown = AttackCooldownDuration;
                RecoveryRemaining = Math.Max(RecoveryRemaining, .34);
                PlayActorAnimation("Attack_Light", restart: true);
                DealMeleeDamage(Target, direction);
            }
        }
    }

    private void ThinkRanged(Vector3 direction, float distance)
    {
        float preferred = Math.Max(1f, PreferredRangedDistance);
        if (distance > AttackRange)
        {
            State = EnemyState.Chasing;
            direction.Y = 0;
            SetNavigationDestination(Target!.GlobalPosition);
            _desiredMoveDirection = ApplyObstacleAvoidance(direction.Normalized());
            return;
        }

        if (!HasClearLineOfSight(Target!))
        {
            State = EnemyState.Chasing;
            direction.Y = 0;
            SetNavigationDestination(Target!.GlobalPosition);
            _desiredMoveDirection = ApplyObstacleAvoidance(direction.Normalized());
            return;
        }

        if (distance < preferred * .72f)
        {
            State = EnemyState.Chasing;
            Vector3 retreat = -direction;
            retreat.Y = 0;
            SetNavigationDestination(
                GlobalPosition + retreat.Normalized() * Math.Max(4f, preferred * .9f));
            _desiredMoveDirection = ApplyObstacleAvoidance(retreat.Normalized());
            return;
        }

        State = EnemyState.Attacking;
        ClearNavigationDestination();
        Vector3 horizontal = direction;
        horizontal.Y = 0;
        Vector3 strafe = horizontal.LengthSquared() > .001f
            ? Vector3.Up.Cross(horizontal.Normalized()) * Mathf.Sin((float)(Time.GetTicksMsec() / 1000.0 * .8)) * .22f
            : Vector3.Zero;
        _desiredMoveDirection = strafe.LengthSquared() > .001f
            ? ApplyObstacleAvoidance(strafe.Normalized()) * strafe.Length()
            : Vector3.Zero;

        if (AttackCooldown <= 0)
        {
            AttackCooldown = AttackCooldownDuration;
            RecoveryRemaining = Math.Max(RecoveryRemaining, .34);
            PlayActorAnimation("Cast", restart: true);
            AudioManager.Instance.PlaySpatialCue(
                IsBoss ? "boss_telegraph" : "ability",
                GlobalPosition + Vector3.Up * 1.25f,
                IsBoss ? .86f : .45f,
                maxDistance: IsBoss ? 64f : 42f);
            AudioManager.Instance.RaiseCombatAlert(IsBoss, IsBoss ? 24f : 14f);
            LaunchRangedProjectile(Target!);
        }
    }

    protected virtual void BeginTelegraph()
    {
        if (Target is null || !GodotObject.IsInstanceValid(Target)) return;
        _warnedPosition = Target.GlobalPosition;
        _telegraphClock = _attackTelegraphSeconds;
        AttackCooldown = AttackCooldownDuration;
        PlayActorAnimation(_heavyTelegraph ? "Attack_Heavy" : "Attack_Light", restart: true);
        AudioManager.Instance.PlaySpatialCue(
            IsBoss ? "boss_telegraph" : "sword_heavy",
            GlobalPosition + Vector3.Up * 1.2f,
            IsBoss ? 1f : .58f,
            maxDistance: IsBoss ? 72f : 44f);
        AudioManager.Instance.RaiseCombatAlert(IsBoss, IsBoss ? 24f : 14f);
        RefreshMaterial(true);
    }

    protected virtual void ResolveAttack()
    {
        if (!_pendingTelegraphedAttack)
        {
            RefreshMaterial();
            return;
        }

        RecoveryRemaining = Math.Max(RecoveryRemaining, .34);
        PlayerCharacter? victim = _pendingAttackTarget;
        Vector3 telegraphedPoint = _pendingAttackPoint;
        _pendingTelegraphedAttack = false;
        _pendingAttackTarget = null;
        _pendingAttackPoint = Vector3.Zero;
        if (victim is null || !GodotObject.IsInstanceValid(victim) ||
            !victim.IsInsideTree() || GameState.Instance.Health <= 0)
        {
            RefreshMaterial();
            return;
        }

        Vector3 warnedOffset = victim.GlobalPosition - telegraphedPoint;
        warnedOffset.Y = 0;
        float warnedRadius = Math.Max(.75f, AttackRange * .55f);
        if (warnedOffset.LengthSquared() > warnedRadius * warnedRadius)
        {
            RefreshMaterial();
            return;
        }

        Vector3 toVictim = victim.GlobalPosition - GlobalPosition;
        if (!IsFlying) toVictim.Y = 0;
        if (toVictim.LengthSquared() <= (AttackRange * 1.25f) * (AttackRange * 1.25f))
            DealMeleeDamage(victim, toVictim.LengthSquared() > .001f
                ? toVictim.Normalized() : -GlobalBasis.Z);
        RefreshMaterial();
    }

    private bool HasClearLineOfSight(PlayerCharacter victim)
    {
        if (!GodotObject.IsInstanceValid(victim) || !victim.IsInsideTree() || GameState.Instance.Health <= 0)
            return false;
        Vector3 origin = GlobalPosition + Vector3.Up * 1.1f;
        Vector3 aim = victim.GlobalPosition + Vector3.Up * .55f;
        Vector3 difference = aim - origin;
        float distance = difference.Length();
        if (distance <= .05f) return true;

        var query = PhysicsRayQueryParameters3D.Create(origin, aim);
        query.CollisionMask = TargetCollisionMask;
        query.CollideWithAreas = false;
        query.Exclude = new Godot.Collections.Array<Rid> { GetRid() };
        Godot.Collections.Dictionary hit = GetWorld3D().DirectSpaceState.IntersectRay(query);
        if (hit.Count == 0 || !hit.ContainsKey("collider")) return false;
        Node? collider = hit["collider"].AsGodotObject() as Node;
        return collider is not null &&
            (collider == victim || collider.IsAncestorOf(victim) || victim.IsAncestorOf(collider));
    }

    private bool IsWithinMeleeArc(PlayerCharacter victim)
    {
        Vector3 toTarget = victim.GlobalPosition - GlobalPosition;
        toTarget.Y = 0;
        Vector3 facing = -GlobalBasis.Z;
        facing.Y = 0;
        if (toTarget.LengthSquared() <= .0025f || facing.LengthSquared() <= .0025f) return true;
        float minimumDot = Mathf.Cos(Mathf.DegToRad(_meleeAttackArcDegrees * .5f));
        return facing.Normalized().Dot(toTarget.Normalized()) >= minimumDot;
    }

    private void DealMeleeDamage(PlayerCharacter victim, Vector3 direction)
    {
        if (!IsWithinMeleeArc(victim) || !HasClearLineOfSight(victim)) return;
        AudioManager.Instance.PlaySpatialCue(
            "hit", victim.GlobalPosition + Vector3.Up * .9f,
            IsBoss ? .82f : .48f, maxDistance: 42f);
        victim.ReceiveDamage(new DamageInfo(AttackDamage, victim.GlobalPosition, direction, this));
    }

    private void LaunchRangedProjectile(PlayerCharacter victim)
    {
        if (!HasClearLineOfSight(victim)) return;
        Vector3 origin = GlobalPosition + Vector3.Up * 1.1f;
        Vector3 aim = victim.GlobalPosition + Vector3.Up * .55f - origin;
        if (aim.LengthSquared() < .001f) aim = -GlobalBasis.Z;
        EnergyProjectile.Spawn(GetTree().CurrentScene, origin + aim.Normalized() * .55f,
            aim.Normalized(), AttackDamage, ProjectileSpeed, _projectileRadius,
            AttackRange + 6f, hostile: true, gravity: ProjectileGravity,
            lifetime: _projectileLifetime, source: this);
    }

    private Vector3 ApplyObstacleAvoidance(Vector3 direction)
    {
        if (direction.LengthSquared() < .001f) return Vector3.Zero;
        direction = direction.Normalized();
        if (!IsDirectionBlocked(direction))
        {
            _lastAvoidanceDirection = Vector3.Zero;
            return direction;
        }

        Vector3 best = Vector3.Zero;
        float bestScore = float.NegativeInfinity;
        Vector3 bestFallback = direction;
        float bestClearance = -1;
        for (int i = 1; i < AvoidanceAngles.Length; i++)
        {
            Vector3 candidate = direction.Rotated(Vector3.Up, Mathf.DegToRad(AvoidanceAngles[i])).Normalized();
            float clearance = GetObstacleClearance(candidate);
            if (clearance > .98f)
            {
                float score = candidate.Dot(direction) * 2f +
                    (_lastAvoidanceDirection.LengthSquared() > .001f &&
                     Time.GetTicksMsec() / 1000.0 < _avoidanceSideUntil
                        ? candidate.Dot(_lastAvoidanceDirection) * .35f : 0);
                if (score > bestScore) { bestScore = score; best = candidate; }
            }
            else if (clearance > bestClearance)
            {
                bestClearance = clearance;
                bestFallback = candidate;
            }
        }

        Vector3 selected = best.LengthSquared() > .001f ? best : bestFallback;
        _lastAvoidanceDirection = selected;
        _avoidanceSideUntil = Time.GetTicksMsec() / 1000.0 + .75;
        return selected;
    }

    private bool IsDirectionBlocked(Vector3 direction) => GetObstacleClearance(direction) < .98f;

    private float GetObstacleClearance(Vector3 direction)
    {
        Vector3 origin = GlobalPosition + Vector3.Up * .9f;
        Vector3 end = origin + direction * 1.6f;
        var query = PhysicsRayQueryParameters3D.Create(origin, end);
        query.CollisionMask = TargetCollisionMask;
        query.CollideWithAreas = false;
        query.Exclude = new Godot.Collections.Array<Rid> { GetRid() };
        Godot.Collections.Dictionary hit = GetWorld3D().DirectSpaceState.IntersectRay(query);
        if (hit.Count == 0 || !hit.ContainsKey("collider")) return 1f;
        Node? collider = hit["collider"].AsGodotObject() as Node;
        if (collider is CharacterBody3D) return 1f;
        return hit.ContainsKey("position")
            ? Mathf.Clamp(GlobalPosition.DistanceTo(hit["position"].AsVector3()) / 1.6f, 0, 1)
            : 0f;
    }

    private void UpdateIdleBehaviour()
    {
        if (HasPatrolRoute)
        {
            UpdatePatrol();
            return;
        }
        if (_isRoamingCreature)
        {
            UpdateRoaming();
            return;
        }
        ClearNavigationDestination();
        State = EnemyState.Idle;
        _desiredMoveDirection = Vector3.Zero;
        _desiredFacingDirection = Vector3.Zero;
    }

    private void UpdatePatrol()
    {
        if (!HasPatrolRoute) return;
        if (Time.GetTicksMsec() / 1000.0 < _nextPatrolMoveTime)
        {
            _desiredMoveDirection = Vector3.Zero;
            State = EnemyState.Idle;
            return;
        }
        Vector3 destination = PatrolWaypoints[_patrolWaypointIndex];
        SetNavigationDestination(destination);
        Vector3 direction = destination - GlobalPosition;
        direction.Y = 0;
        if (direction.LengthSquared() <= .64f)
        {
            _patrolWaypointIndex = (_patrolWaypointIndex + 1) % PatrolWaypoints.Count;
            _nextPatrolMoveTime = Time.GetTicksMsec() / 1000.0 + 1.4;
            _desiredMoveDirection = Vector3.Zero;
            State = EnemyState.Idle;
            return;
        }
        _desiredMoveDirection = ApplyObstacleAvoidance(direction.Normalized());
        _desiredFacingDirection = _desiredMoveDirection;
        State = EnemyState.Roaming;
    }

    private void UpdateRoaming()
    {
        double now = Time.GetTicksMsec() / 1000.0;
        if (now >= _nextRoam || _roamDestination.DistanceSquaredTo(GlobalPosition) < 1.44f)
        {
            _roamDestination = _homePosition + new Vector3(
                (float)GD.RandRange(-_roamRadius, _roamRadius), 0,
                (float)GD.RandRange(-_roamRadius, _roamRadius));
            SetNavigationDestination(_roamDestination);
            _nextRoam = now + _roamPauseSeconds + GD.RandRange(0, 1.2);
        }
        Vector3 direction = _roamDestination - GlobalPosition;
        direction.Y = 0;
        if (direction.LengthSquared() < .05f)
        {
            _desiredMoveDirection = Vector3.Zero;
            State = EnemyState.Idle;
            return;
        }
        _desiredMoveDirection = ApplyObstacleAvoidance(direction.Normalized()) * .55f;
        _desiredFacingDirection = _desiredMoveDirection.Normalized();
        State = EnemyState.Roaming;
    }

    private void ApplyMovement(float delta)
    {
        bool moving = State is EnemyState.Chasing or EnemyState.Roaming;
        float speed = _ambushActivated && _ambushStartedAt >= 0 &&
            Time.GetTicksMsec() / 1000.0 - _ambushStartedAt < _ambushBurstSeconds
                ? Math.Max(MoveSpeed, _ambushBurstSpeed) : MoveSpeed;
        Vector3 movementDirection = moving ? _desiredMoveDirection : Vector3.Zero;
        if (moving && !IsFlying)
            movementDirection = ResolveNavigationDirection(movementDirection);
        Vector3 planar = movementDirection * speed;

        if (IsFlying)
        {
            double now = Time.GetTicksMsec() / 1000.0;
            float bob = Mathf.Sin((float)(now * _flyingBobSpeed)) * _flyingBobHeight;
            float wantedHeight = _homePosition.Y + _flyingAltitude + bob;
            float verticalSpeed = Mathf.Clamp((wantedHeight - GlobalPosition.Y) * 2.2f, -3, 3);
            Velocity = planar + Vector3.Up * verticalSpeed;
        }
        else
        {
            Velocity = new Vector3(planar.X, Velocity.Y, planar.Z);
            if (IsOnFloor() && Velocity.Y < 0) Velocity = new Vector3(Velocity.X, -2, Velocity.Z);
        }
        MoveAndSlide();
    }

    private void SetNavigationDestination(Vector3 destination)
    {
        if (IsFlying || _navigation is null ||
            !GodotObject.IsInstanceValid(_navigation) || !_navigation.IsInsideTree())
        {
            _hasNavigationDestination = false;
            return;
        }

        // Avoid rebuilding the A* path for tiny target jitter. The moving
        // player is sampled by the existing staggered AI think cadence.
        if (!_hasNavigationDestination ||
            _lastNavigationDestination.DistanceSquaredTo(destination) >= .64f)
        {
            _navigation.TargetPosition = destination;
            _lastNavigationDestination = destination;
            _hasNavigationDestination = true;
        }
    }

    private void ClearNavigationDestination()
    {
        _hasNavigationDestination = false;
    }

    private Vector3 ResolveNavigationDirection(Vector3 fallback)
    {
        if (!_hasNavigationDestination || _navigation is null ||
            !GodotObject.IsInstanceValid(_navigation) || !_navigation.IsInsideTree())
            return fallback;

        Rid map = GetWorld3D().NavigationMap;
        if (NavigationServer3D.MapGetIterationId(map) <= 0)
            return fallback;

        // GetNextPathPosition is queried once during this actor's physics step.
        // If the map has no valid corridor for a temporary position, keep the
        // existing local obstacle-avoidance direction as a safe fallback.
        Vector3 next = _navigation.GetNextPathPosition();
        Vector3 direction = next - GlobalPosition;
        direction.Y = 0;
        if (direction.LengthSquared() <= .04f)
            return fallback;

        return ApplyObstacleAvoidance(direction.Normalized());
    }

    public void ApplyKnockback(Vector3 direction, float force)
    {
        if (_dead || force <= 0 || direction.LengthSquared() < .001f) return;
        Velocity += direction.Normalized() * Math.Min(force, 20f);
    }

    public virtual void ApplyStagger(float duration)
    {
        if (_dead || duration <= 0) return;
        _staggerRemaining = Math.Max(_staggerRemaining, duration);
        _telegraphClock = 0;
        _pendingTelegraphedAttack = false;
        RecoveryRemaining = Math.Max(RecoveryRemaining, duration);
        AttackCooldown = Math.Max(AttackCooldown, duration);
        ClearNavigationDestination();
        State = EnemyState.Idle;
        _desiredMoveDirection = Vector3.Zero;
        RefreshMaterial(true);
    }

    public bool IsAlive => !_dead && Health > 0;

    public void ReceiveDamage(DamageInfo damage)
    {
        if (!IsAlive || damage.Amount <= 0) return;
        SpawnDamageFeedback(damage);
        CombatHitStopController.Instance?.RequestHitStop(
            damage.IsCritical ? .058 : IsBoss ? .052 : .038,
            damage.IsCritical ? .075f : IsBoss ? .085f : .12f);
        TakeDamage(damage.Amount, damage.ResolveSourcePosition(this));
    }

    private void SpawnDamageFeedback(DamageInfo damage)
    {
        Node? presentationRoot = GetTree().CurrentScene;
        if (presentationRoot is null || !GodotObject.IsInstanceValid(presentationRoot))
            return;

        var number = new Label3D
        {
            Name = damage.IsCritical ? "CriticalDamageNumber" : "DamageNumber",
            Text = Mathf.RoundToInt(damage.Amount).ToString(
                System.Globalization.CultureInfo.InvariantCulture),
            FontSize = damage.IsCritical ? 42 : 30,
            Billboard = BaseMaterial3D.BillboardModeEnum.Enabled,
            NoDepthTest = true,
            Shaded = false,
            DoubleSided = true,
            PixelSize = .009f,
            OutlineSize = 10,
            OutlineModulate = new Color(.008f, .015f, .035f, .96f),
            Modulate = damage.IsCritical
                ? new Color(1f, .78f, .20f, 1f)
                : new Color(.92f, .97f, 1f, 1f)
        };

        presentationRoot.AddChild(number);
        Vector3 start = damage.Point == Vector3.Zero
            ? GlobalPosition + Vector3.Up * 2.1f
            : damage.Point + Vector3.Up * 1.45f;
        number.GlobalPosition = start;
        number.Rotation = new Vector3(0f, GD.Randf() * .16f - .08f, 0f);

        float side = (GD.Randf() - .5f) * (damage.IsCritical ? .5f : .3f);
        float height = damage.IsCritical ? 1.05f : .78f;
        Tween rise = number.CreateTween();
        rise.SetTrans(Tween.TransitionType.Cubic)
            .SetEase(Tween.EaseType.Out);
        rise.TweenProperty(number, new NodePath("global_position"),
            start + new Vector3(side, height, 0f), .72f);
        rise.Parallel().TweenProperty(number, new NodePath("modulate:a"),
            0f, .72f).SetDelay(.2f);
        rise.TweenCallback(Callable.From(number.QueueFree));
    }

    public virtual void TakeDamage(float amount, Vector3 sourcePosition)
    {
        if (_dead || amount <= 0) return;
        PlayActorAnimation("HitReact", restart: true);
        AudioManager.Instance.PlaySpatialCue(
            "hit", GlobalPosition + Vector3.Up * .95f, .36f, maxDistance: 32f);
        Health = Math.Max(0, Health - amount * _damageTakenMultiplier);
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
        State = EnemyState.Dead;
        PlayActorAnimation("Defeat", restart: true);
        AudioManager.Instance.PlaySpatialCue(
            IsBoss ? "boss_telegraph" : "enemy_death",
            GlobalPosition + Vector3.Up * 1.15f,
            IsBoss ? 1f : .76f,
            maxDistance: IsBoss ? 80f : 46f);
        RemoveFromGroup("enemies");
        ProgressionService.Instance.AddExperience(XpReward);
        if (CurrencyReward > 0) InventoryService.Instance.AddCurrency(CurrencyReward);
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

    public override void _ExitTree()
    {
        if (_actorVisual is not null && GodotObject.IsInstanceValid(_actorVisual))
        {
            _actorVisual.Stop();
            _actorVisual.ReleaseForSceneTeardown();
        }

        _actorVisual = null;
        _navigation = null;
        _visual = null;
        Target = null;
    }
}
