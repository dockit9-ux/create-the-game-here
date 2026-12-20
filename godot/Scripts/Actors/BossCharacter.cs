using Godot;
using EchoesOfTheRift.Combat;
using EchoesOfTheRift.Core;
using EchoesOfTheRift.Systems;

namespace EchoesOfTheRift.Actors;

public partial class BossCharacter : EnemyCharacter
{
    private BossDefinition? _definition;
    private BossAttackPatternDefinition? _pendingPattern;
    private string _lastAttackId = "";
    private int _phaseIndex;
    private bool _announcedReady;
    private MeshInstance3D? _activeTelegraph;

    [Signal] public delegate void BossPhaseChangedEventHandler(int phaseIndex);
    public static event Action<BossCharacter>? BossReady;
    public static event Action<BossCharacter>? BossRemoved;

    [Export] public int BossPhaseCount { get; set; } = 3;
    [Export] public bool IsDungeonEchoBoss { get; set; }
    [Export(PropertyHint.Range, "1,2.5,0.05")] public float DungeonEchoHealthMultiplier { get; set; } = 1.3f;
    [Export(PropertyHint.Range, "1,1.5,0.05")] public float DungeonEchoDamageMultiplier { get; set; } = 1.12f;
    public int CurrentPhase => _phaseIndex + 1;
    public int PhaseIndex => _phaseIndex;
    public BossDefinition? Definition => _definition;
    public float HealthFraction => MaxHealth > 0 ? Health / MaxHealth : 0;
    public bool IsDefeated => _phaseIndex >= 3 || Health <= 0;

    public override void _Ready()
    {
        IsBoss = true;
        _definition = GameCatalog.Bosses.FirstOrDefault(b => b.Id == BossId) ??
            GameCatalog.Bosses.FirstOrDefault(b => b.RegionId == GameState.Instance.CurrentRegion);
        if (_definition is not null)
            BossId = _definition.Id;

        base._Ready();
        AddToGroup("bosses");

        if (_definition is null)
        {
            GD.PushWarning($"No original boss data for region '{GameState.Instance.CurrentRegion}'.");
            return;
        }

        ApplyDefinition(_definition);
        if (!IsDungeonEchoBoss && WorldService.Instance.CompletedBosses.Contains(_definition.Id))
        {
            _phaseIndex = 3;
            Health = 0;
            Visible = false;
            RemoveFromGroup("enemies");
            RemoveFromGroup("bosses");
            return;
        }

        AnnounceReady();
    }

    public void Configure(BossDefinition definition, PlayerCharacter? bossTarget = null)
    {
        _definition = definition;
        ApplyDefinition(definition);
        if (bossTarget is not null)
            SetTarget(bossTarget);
        AnnounceReady();
    }

    private void ApplyDefinition(BossDefinition definition)
    {
        BossId = definition.Id;
        DisplayName = IsDungeonEchoBoss
            ? (LocaleService.Instance.IsRtl ? "صدى " + definition.NameAr : "Echo of " + definition.NameEn)
            : (LocaleService.Instance.IsRtl ? definition.NameAr : definition.NameEn);
        float echoHealth = IsDungeonEchoBoss ? Math.Max(1f, DungeonEchoHealthMultiplier) : 1f;
        MaxHealth = Health = definition.Health * echoHealth;
        MoveSpeed = definition.Speed * (IsDungeonEchoBoss ? 1.04f : 1f);
        AttackDamage = Math.Max(AttackDamage, 18f) * (IsDungeonEchoBoss ? DungeonEchoDamageMultiplier : 1f);
        // Source BossBrain accepts authored patterns across a 0-20m selection envelope.
        AttackRange = 20f;
        AggroRange = 45f;
        DisengageRange = 48f;
        XpReward = (int)MathF.Round(definition.ExperienceReward * (IsDungeonEchoBoss ? 1.15f : 1f));
        CurrencyReward = IsDungeonEchoBoss ? 120 : 0;
        BossPhaseCount = definition.PhaseCount;
        ThinkInterval = .18f;
        RefreshMaterial();
    }

    private void AnnounceReady()
    {
        if (_announcedReady || !IsInsideTree() || _definition is null || IsDefeated)
            return;
        _announcedReady = true;
        BossReady?.Invoke(this);
    }

    protected override void BeginTelegraph()
    {
        ClearTelegraph();
        if (_definition is null || Target is null || !GodotObject.IsInstanceValid(Target))
        {
            base.BeginTelegraph();
            return;
        }

        float distance = GlobalPosition.DistanceTo(Target.GlobalPosition);
        BossAttackPatternDefinition? pattern = ChoosePattern(distance);
        if (pattern is null)
        {
            _pendingPattern = null;
            AttackCooldown = Math.Max(AttackCooldown, .35);
            return;
        }

        _pendingPattern = pattern;
        _warnedPosition = Target.GlobalPosition;
        string animation = pattern.Style switch
        {
            BossAttackStyle.MeleeSweep => "Boss_Sweep",
            BossAttackStyle.GroundShockwave => "Boss_Shockwave",
            BossAttackStyle.RiftProjectile => "Boss_RiftProjectile",
            _ => "Attack_Heavy"
        };
        PlayActorAnimation(animation, restart: true);
        float phaseCooldown = BossTuning.CooldownMultiplier(_phaseIndex);
        _telegraphClock = pattern.TelegraphSeconds;
        AttackCooldown = pattern.CooldownSeconds * phaseCooldown;
        _lastAttackId = pattern.AttackId;
        CreateTelegraph(pattern, _warnedPosition);
        RefreshMaterial(true);
    }

    protected override void ResolveAttack()
    {
        BossAttackPatternDefinition? pattern = _pendingPattern;
        _pendingPattern = null;
        ClearTelegraph();
        if (pattern is null)
        {
            base.ResolveAttack();
            return;
        }

        RecoveryRemaining = pattern.RecoverySeconds;
        if (IsDefeated || Target is null || !GodotObject.IsInstanceValid(Target) ||
            !Target.IsInsideTree() || GameState.Instance.Health <= 0)
        {
            RefreshMaterial();
            return;
        }

        Vector3 playerPosition = Target.GlobalPosition;
        Vector3 offset = playerPosition - GlobalPosition;
        offset.Y = 0;
        float distance = offset.Length();
        float phaseDamage = BossTuning.DamageMultiplier(_phaseIndex) *
            (IsDungeonEchoBoss ? DungeonEchoDamageMultiplier : 1f);

        switch (pattern.Style)
        {
            case BossAttackStyle.MeleeSweep:
            {
                Vector3 escape = playerPosition - _warnedPosition;
                escape.Y = 0;
                bool remainedInTelegraph = escape.Length() <= pattern.Radius + .5f;
                bool inArc = distance >= pattern.MinimumRange - .35f &&
                    distance <= pattern.MaximumRange + .35f &&
                    (distance < .05f || (-GlobalBasis.Z).Dot(offset.Normalized()) >= .15f);
                if (remainedInTelegraph && inArc)
                    Target.ReceiveDamage(new DamageInfo(pattern.Damage * phaseDamage, Target.GlobalPosition, (Target.GlobalPosition - GlobalPosition).Normalized(), this));
                break;
            }
            case BossAttackStyle.GroundShockwave:
                ExecuteShockwave(pattern, phaseDamage);
                break;
            case BossAttackStyle.RiftProjectile:
                ExecuteProjectile(pattern, phaseDamage, _warnedPosition);
                break;
        }

        RefreshMaterial();
    }

    private void ExecuteShockwave(BossAttackPatternDefinition attack, float multiplier)
    {
        // Unity uses a non-alloc overlap sphere and damages every living combat target
        // inside it, not just the current lock-on target.
        if (Target is not null && GodotObject.IsInstanceValid(Target) &&
            Target.GlobalPosition.DistanceTo(GlobalPosition) <= attack.Radius)
            Target.ReceiveDamage(new DamageInfo(attack.Damage * multiplier, Target.GlobalPosition, (Target.GlobalPosition - GlobalPosition).Normalized(), this));

        foreach (Node node in GetTree().GetNodesInGroup("enemies"))
        {
            if (node is not EnemyCharacter enemy || enemy == this ||
                !GodotObject.IsInstanceValid(enemy) || enemy.Health <= 0)
                continue;
            if (enemy.GlobalPosition.DistanceTo(GlobalPosition) <= attack.Radius)
                enemy.ReceiveDamage(new DamageInfo(attack.Damage * multiplier, enemy.GlobalPosition, (enemy.GlobalPosition - GlobalPosition).Normalized(), this));
        }

        foreach (Node node in GetTree().GetNodesInGroup("destructibles"))
        {
            if (node is not World.WorldDestructible destructible ||
                !GodotObject.IsInstanceValid(destructible))
                continue;
            if (destructible.GlobalPosition.DistanceTo(GlobalPosition) <= attack.Radius)
                destructible.ReceiveDamage(new DamageInfo(attack.Damage * multiplier, destructible.GlobalPosition, (destructible.GlobalPosition - GlobalPosition).Normalized(), this));
        }
    }

    private void ExecuteProjectile(BossAttackPatternDefinition attack, float multiplier,
        Vector3 telegraphedTargetPoint)
    {
        Vector3 origin = GlobalPosition + Vector3.Up * BossTuning.ProjectileOriginHeight;
        Vector3 aimPoint = telegraphedTargetPoint + Vector3.Up;
        Vector3 direction = aimPoint - origin;
        direction = direction.LengthSquared() > .001f ? direction.Normalized() : -GlobalBasis.Z;
        const float projectileLifetime = BossTuning.ProjectileLifetimeSeconds;
        EnergyProjectile.Spawn(GetTree().CurrentScene, origin + direction * BossTuning.ProjectileSpawnForwardOffset,
            direction, attack.Damage * multiplier, attack.ProjectileSpeed,
            BossTuning.ProjectileCollisionRadius, attack.ProjectileSpeed * projectileLifetime,
            hostile: true, lifetime: projectileLifetime, source: this);
    }

    private void CreateTelegraph(BossAttackPatternDefinition attack, Vector3 targetPoint)
    {
        Color color = attack.Style == BossAttackStyle.GroundShockwave
            ? new Color(1f, .24f, .06f, .65f)
            : new Color(.65f, .12f, .95f, .65f);

        Mesh mesh;
        Vector3 position;
        if (attack.Style == BossAttackStyle.RiftProjectile)
        {
            mesh = new SphereMesh { Radius = .325f, Height = .65f };
            position = targetPoint + Vector3.Up * BossTuning.ProjectileTelegraphHeight;
        }
        else
        {
            mesh = new CylinderMesh
            {
                TopRadius = attack.Radius,
                BottomRadius = attack.Radius,
                Height = .025f,
                RadialSegments = 32
            };
            position = attack.Style == BossAttackStyle.GroundShockwave
                ? GlobalPosition + Vector3.Up * BossTuning.TelegraphSurfaceOffset
                : targetPoint + Vector3.Up * BossTuning.TelegraphSurfaceOffset;
        }

        var material = new StandardMaterial3D
        {
            AlbedoColor = color,
            Transparency = BaseMaterial3D.TransparencyEnum.Alpha,
            EmissionEnabled = true,
            Emission = new Color(color.R, color.G, color.B),
            EmissionEnergyMultiplier = .55f,
            Roughness = .85f
        };
        var warning = new MeshInstance3D
        {
            Name = "BossAttackTelegraph_" + attack.AttackId.Replace('.', '_'),
            Mesh = mesh,
            MaterialOverride = material
        };
        Node parent = GetTree().CurrentScene ?? GetTree().Root;
        parent.AddChild(warning);
        warning.GlobalPosition = position;
        _activeTelegraph = warning;

        Tween pulse = warning.CreateTween();
        pulse.SetLoops();
        pulse.TweenProperty(warning, "scale", Vector3.One * 1.08f, .22)
            .SetTrans(Tween.TransitionType.Sine)
            .SetEase(Tween.EaseType.InOut);
        pulse.TweenProperty(warning, "scale", Vector3.One, .22)
            .SetTrans(Tween.TransitionType.Sine)
            .SetEase(Tween.EaseType.InOut);
    }

    private void ClearTelegraph()
    {
        if (_activeTelegraph is not null && GodotObject.IsInstanceValid(_activeTelegraph))
            _activeTelegraph.QueueFree();
        _activeTelegraph = null;
    }

    private BossAttackPatternDefinition? ChoosePattern(float distance)
    {
        if (_definition is null || _definition.AttackPatterns.Count == 0) return null;
        IReadOnlyList<BossAttackPatternDefinition> attacks = _definition.AttackPatterns;
        int start = (int)GD.RandRange(0, attacks.Count - 1);
        BossAttackPatternDefinition? repeatedFallback = null;
        for (int offset = 0; offset < attacks.Count; offset++)
        {
            BossAttackPatternDefinition candidate = attacks[(start + offset) % attacks.Count];
            if (distance < candidate.MinimumRange || distance > candidate.MaximumRange)
                continue;
            if (_phaseIndex == 0 && candidate.Style == BossAttackStyle.RiftProjectile &&
                distance < _definition.Range)
                continue;

            if (candidate.AttackId != _lastAttackId)
                return candidate;
            repeatedFallback ??= candidate;
        }
        return repeatedFallback;
    }

    public override void ApplyStagger(float duration)
    {
        if (IsDefeated || duration <= 0) return;
        _pendingPattern = null;
        ClearTelegraph();
        base.ApplyStagger(duration);
    }

    public override void TakeDamage(float amount, Vector3 sourcePosition)
    {
        if (IsDefeated) return;
        base.TakeDamage(amount, sourcePosition);
        if (Health <= 0 || _definition is null) return;

        float fraction = Health / Math.Max(1f, MaxHealth);
        int phase = fraction <= _definition.FinalPhaseThreshold ? 2 :
            fraction <= _definition.SecondPhaseThreshold ? 1 : 0;
        if (phase <= _phaseIndex) return;

        _phaseIndex = phase;
        PlayActorAnimation("Boss_Shockwave", restart: true);
        AttackCooldown = Math.Min(AttackCooldown, .5);
        RecoveryRemaining = Math.Min(RecoveryRemaining, .35);
        MoveSpeed *= BossTuning.PhaseMovementMultiplier;
        EmitSignal(SignalName.BossPhaseChanged, _phaseIndex);
        RefreshMaterial(true);
        GD.Print($"[EOTR] {_definition.NameEn} entered phase {CurrentPhase}/3.");
    }

    protected override void Die()
    {
        if (_phaseIndex >= 3) return;
        _phaseIndex = 3;
        _pendingPattern = null;
        ClearTelegraph();
        base.Die();
        if (_definition is not null && !IsDungeonEchoBoss)
            QuestService.Instance.AddProgressBySignal("boss." + _definition.RegionId + ".defeated");
    }

    public override void _ExitTree()
    {
        ClearTelegraph();
        if (_announcedReady)
        {
            _announcedReady = false;
            BossRemoved?.Invoke(this);
        }
    }
}