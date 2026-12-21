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
    private Node3D? _campaignSealVisual;
    private uint _campaignSealCollisionLayer;
    private uint _campaignSealCollisionMask;
    private bool _isCampaignSealed;
    private bool _subscribedToStoryChoices;
    private float _campaignDamageMultiplier = 1f;
    private float _campaignAttackCooldownMultiplier = 1f;

    public CampaignEndingRoute CampaignRoute { get; private set; } = CampaignEndingRoute.Unresolved;
    public CampaignFinalBossProfile CampaignProfile { get; private set; } =
        CampaignConsequenceCatalog.GetFinalBossProfile(CampaignEndingRoute.Unresolved);

    [Signal] public delegate void BossPhaseChangedEventHandler(int phaseIndex);
    public static event Action<BossCharacter>? BossReady;
    public static event Action<BossCharacter>? BossRemoved;

    [Export] public int BossPhaseCount { get; set; } = 3;
    public int CurrentPhase => _phaseIndex + 1;
    public int PhaseIndex => _phaseIndex;
    public BossDefinition? Definition => _definition;
    public float HealthFraction => MaxHealth > 0 ? Health / MaxHealth : 0;
    public bool IsDefeated => _phaseIndex >= 3 || Health <= 0;
    public bool IsCampaignSealed => _isCampaignSealed;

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
        if (WorldService.Instance.CompletedBosses.Contains(_definition.Id))
        {
            _phaseIndex = 3;
            Health = 0;
            Visible = false;
            RemoveFromGroup("enemies");
            RemoveFromGroup("bosses");
            return;
        }

        if (_definition.Id == "boss.rift_sovereign")
        {
            _campaignSealCollisionLayer = CollisionLayer;
            _campaignSealCollisionMask = CollisionMask;
            QuestService.Instance.StoryChoiceRecorded += OnStoryChoiceRecorded;
            _subscribedToStoryChoices = true;

            CampaignConsequenceOutcome campaign = CampaignConsequenceCatalog.Resolve(
                QuestService.Instance.StoryChoices);
            if (!campaign.HasAllFiveDecisions)
            {
                SealFinalBossUntilFifthDecision();
                return;
            }

            ApplyCampaignConsequenceProfile(preserveHealthFraction: false);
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
        DisplayName = LocaleService.Instance.IsRtl ? definition.NameAr : definition.NameEn;
        MaxHealth = Health = definition.Health;
        MoveSpeed = definition.Speed;
        AttackDamage = Math.Max(AttackDamage, 18f);
        // Source BossBrain accepts authored patterns across a 0-20m selection envelope.
        AttackRange = 20f;
        AggroRange = 45f;
        DisengageRange = 48f;
        XpReward = definition.ExperienceReward;
        CurrencyReward = 0;
        BossPhaseCount = definition.PhaseCount;
        ThinkInterval = .18f;
        ApplyCampaignConsequenceProfile(preserveHealthFraction: false);
        RefreshMaterial();
    }

    public void RefreshCampaignConsequenceProfile() =>
        ApplyCampaignConsequenceProfile(preserveHealthFraction: true);

    private void ApplyCampaignConsequenceProfile(bool preserveHealthFraction)
    {
        if (_definition is null || _definition.Id != "boss.rift_sovereign")
            return;

        float previousHealthFraction = preserveHealthFraction && MaxHealth > 0f
            ? Math.Clamp(Health / MaxHealth, 0f, 1f)
            : 1f;
        IReadOnlyDictionary<string, string> choices =
            QuestService.Instance is not null && GodotObject.IsInstanceValid(QuestService.Instance)
                ? QuestService.Instance.StoryChoices
                : new Dictionary<string, string>(StringComparer.Ordinal);
        CampaignConsequenceOutcome outcome = CampaignConsequenceCatalog.Resolve(choices);
        CampaignRoute = outcome.Route;
        CampaignProfile = CampaignConsequenceCatalog.GetFinalBossProfile(outcome.Route);
        MaxHealth = Math.Max(1f, _definition.Health * CampaignProfile.HealthMultiplier);
        Health = Math.Clamp(MaxHealth * previousHealthFraction, 0f, MaxHealth);
        _campaignDamageMultiplier = CampaignProfile.DamageMultiplier;
        _campaignAttackCooldownMultiplier = CampaignProfile.AttackCooldownMultiplier;
    }

    private void SealFinalBossUntilFifthDecision()
    {
        _isCampaignSealed = true;
        _pendingPattern = null;
        ClearTelegraph();
        CollisionLayer = 0;
        CollisionMask = 0;
        RemoveFromGroup("enemies");
        RemoveFromGroup("bosses");
        SetPhysicsProcess(false);
        PlayActorAnimation("Idle", restart: true);
        CreateCampaignSealVisual();

        GD.Print(
            "[EOTR][CAMPAIGN] Rift Sovereign remains sealed until the fifth regional decision.");
    }

    private void CreateCampaignSealVisual()
    {
        _campaignSealVisual?.QueueFree();
        _campaignSealVisual = new Node3D
        {
            Name = "RiftSovereignCampaignSeal",
            Position = new Vector3(0f, 1.75f, 0f)
        };
        AddChild(_campaignSealVisual);

        Color sealColor = new(.62f, .22f, 1f);
        var sealMaterial = new StandardMaterial3D
        {
            ShadingMode = BaseMaterial3D.ShadingModeEnum.Unshaded,
            AlbedoColor = sealColor,
            EmissionEnabled = true,
            Emission = sealColor,
            EmissionEnergyMultiplier = 2.4f,
            Metallic = .12f,
            Roughness = .3f
        };

        _campaignSealVisual.AddChild(new MeshInstance3D
        {
            Name = "SovereignSealOuterRing",
            Mesh = new TorusMesh
            {
                InnerRadius = 1.55f,
                OuterRadius = 1.68f,
                Rings = 12,
                RingSegments = 48
            },
            MaterialOverride = sealMaterial,
            Rotation = new Vector3(Mathf.Pi * .5f, 0f, 0f),
            Scale = new Vector3(1f, 1.3f, 1f)
        });
        _campaignSealVisual.AddChild(new MeshInstance3D
        {
            Name = "SovereignSealInnerRing",
            Mesh = new TorusMesh
            {
                InnerRadius = 1.05f,
                OuterRadius = 1.14f,
                Rings = 10,
                RingSegments = 36
            },
            MaterialOverride = sealMaterial,
            Rotation = new Vector3(Mathf.Pi * .5f, .52f, 0f),
            Scale = new Vector3(1f, 1.3f, 1f)
        });

        string sealText = LocaleService.Instance.IsRtl
            ? "أعد الأسماء إلى السجل لفتح الصدع"
            : "Restore the erased names to unseal the Rift";
        _campaignSealVisual.AddChild(new Label3D
        {
            Name = "SovereignSealRequirement",
            Text = sealText,
            FontSize = 38,
            PixelSize = .009f,
            Billboard = BaseMaterial3D.BillboardModeEnum.Enabled,
            NoDepthTest = true,
            Shaded = false,
            OutlineSize = 9,
            OutlineModulate = new Color(.025f, .008f, .045f, .96f),
            Modulate = new Color(.88f, .72f, 1f),
            Position = new Vector3(0f, 2.35f, 0f)
        });
        _campaignSealVisual.AddChild(new OmniLight3D
        {
            Name = "SovereignSealLight",
            Position = new Vector3(0f, .2f, .1f),
            LightColor = sealColor,
            LightEnergy = .82f,
            OmniRange = 8f,
            ShadowEnabled = false
        });
    }

    private void OnStoryChoiceRecorded(string choiceId, string optionId)
    {
        if (!_isCampaignSealed ||
            !string.Equals(
                choiceId, "choice.citadel.erased_names", StringComparison.Ordinal))
            return;

        CampaignConsequenceOutcome outcome = CampaignConsequenceCatalog.Resolve(
            QuestService.Instance.StoryChoices);
        if (!outcome.HasAllFiveDecisions ||
            !NarrativeChoiceCatalog.TryResolveOption(
                choiceId, optionId, out _, out NarrativeChoiceOption? option) ||
            option is null)
            return;

        _isCampaignSealed = false;
        ApplyCampaignConsequenceProfile(preserveHealthFraction: false);
        CollisionLayer = _campaignSealCollisionLayer;
        CollisionMask = _campaignSealCollisionMask;
        AddToGroup("enemies");
        AddToGroup("bosses");
        SetPhysicsProcess(true);

        if (_campaignSealVisual is not null &&
            GodotObject.IsInstanceValid(_campaignSealVisual))
            _campaignSealVisual.QueueFree();
        _campaignSealVisual = null;

        PlayActorAnimation("Boss_Sweep", restart: true);
        AudioManager.Instance.PlaySpatialCue(
            "transformation", GlobalPosition + Vector3.Up * 1.5f,
            .92f, maxDistance: 100f, pitchScale: 1.12f);
        AnnounceReady();

        GD.Print(
            $"[EOTR][CAMPAIGN] Rift Sovereign unsealed: route={CampaignRoute}; " +
            $"health={MaxHealth:F0}; damage={_campaignDamageMultiplier:F2}; " +
            $"cooldown={_campaignAttackCooldownMultiplier:F2}.");
    }

    public override void ApplyStagger(float duration)
    {
        if (_isCampaignSealed)
            return;
        base.ApplyStagger(duration);
    }

    public override void TakeDamage(float amount, Vector3 sourcePosition)
    {
        if (_isCampaignSealed)
            return;
        base.TakeDamage(amount, sourcePosition);
    }

    private void AnnounceReady()
    {
        if (_announcedReady || _isCampaignSealed ||
            !IsInsideTree() || _definition is null || IsDefeated)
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
        _telegraphClock = Math.Max(
            .48f, pattern.TelegraphSeconds * BossTuning.TelegraphMultiplier(_phaseIndex));
        AttackCooldown = pattern.CooldownSeconds * phaseCooldown *
            _campaignAttackCooldownMultiplier;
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

        RecoveryRemaining = pattern.RecoverySeconds *
            BossTuning.RecoveryMultiplier(_phaseIndex);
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
            _campaignDamageMultiplier;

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
        if (_definition is null || _definition.AttackPatterns.Count == 0)
            return null;

        List<BossAttackPatternDefinition> eligible = _definition.AttackPatterns
            .Where(candidate =>
                distance >= candidate.MinimumRange &&
                distance <= candidate.MaximumRange &&
                !(_phaseIndex == 0 &&
                    candidate.Style == BossAttackStyle.RiftProjectile &&
                    distance < _definition.Range))
            .ToList();
        if (eligible.Count == 0)
            return null;

        // Keep the no-immediate-repeat rule whenever another authored pattern
        // is valid at this distance. A single valid pattern remains a safe fallback.
        List<BossAttackPatternDefinition> alternatives = eligible
            .Where(candidate => candidate.AttackId != _lastAttackId)
            .ToList();
        if (alternatives.Count > 0)
            eligible = alternatives;

        float totalWeight = eligible.Sum(candidate =>
            BossTuning.AttackPatternWeight(_phaseIndex, candidate.Style));
        if (!float.IsFinite(totalWeight) || totalWeight <= 0f)
            return eligible[0];

        float roll = GD.Randf() * totalWeight;
        foreach (BossAttackPatternDefinition candidate in eligible)
        {
            roll -= BossTuning.AttackPatternWeight(_phaseIndex, candidate.Style);
            if (roll <= 0f)
                return candidate;
        }

        return eligible[^1];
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
        int phase = BossTuning.ResolvePhaseIndex(
            fraction, _definition.SecondPhaseThreshold, _definition.FinalPhaseThreshold);
        if (phase <= _phaseIndex) return;

        _phaseIndex = phase;
        _pendingPattern = null;
        ClearTelegraph();
        PlayActorAnimation(
            phase == 2 ? "Boss_RiftProjectile" : "Boss_Shockwave",
            restart: true);
        AttackCooldown = Math.Min(AttackCooldown, .5);
        RecoveryRemaining = Math.Min(RecoveryRemaining, .35);
        MoveSpeed *= BossTuning.PhaseMovementMultiplier;

        Node presentationRoot = GetTree().CurrentScene ?? GetTree().Root;
        bool transitionShown = BossPhaseTransitionDirector.Spawn(
            presentationRoot, GlobalPosition, CurrentPhase);
        if (Target is not null && GodotObject.IsInstanceValid(Target))
        {
            Target.TriggerCombatCameraImpact(phase == 2 ? .068f : .048f);
            AudioManager.Instance.PlaySpatialCue(
                "boss_telegraph",
                GlobalPosition + Vector3.Up * 1.4f,
                phase == 2 ? 1f : .88f,
                maxDistance: 90f,
                pitchScale: phase == 2 ? 1.14f : .98f);
        }

        EmitSignal(SignalName.BossPhaseChanged, _phaseIndex);
        RefreshMaterial(true);
        GD.Print(
            $"[EOTR] {_definition.NameEn} entered phase {CurrentPhase}/3; " +
            $"transitionVfx={transitionShown}; " +
            $"telegraphScale={BossTuning.TelegraphMultiplier(_phaseIndex):F2}; " +
            $"patternWeights=sweep:{BossTuning.AttackPatternWeight(_phaseIndex, BossAttackStyle.MeleeSweep):F2}," +
            $"shockwave:{BossTuning.AttackPatternWeight(_phaseIndex, BossAttackStyle.GroundShockwave):F2}," +
            $"rift:{BossTuning.AttackPatternWeight(_phaseIndex, BossAttackStyle.RiftProjectile):F2}.");
    }

    protected override void Die()
    {
        if (_phaseIndex >= 3) return;
        _phaseIndex = 3;
        _pendingPattern = null;
        ClearTelegraph();
        base.Die();
        if (_definition is not null)
        {
            QuestService.Instance.AddProgressBySignal("boss." + _definition.RegionId + ".defeated");
            if (_definition.Id == "boss.rift_sovereign")
                QuestService.Instance.NotifyFinalBossDefeated();
        }
    }

    public override void _ExitTree()
    {
        ClearTelegraph();
        if (_subscribedToStoryChoices &&
            QuestService.Instance is not null &&
            GodotObject.IsInstanceValid(QuestService.Instance))
        {
            QuestService.Instance.StoryChoiceRecorded -= OnStoryChoiceRecorded;
            _subscribedToStoryChoices = false;
        }

        if (_campaignSealVisual is not null &&
            GodotObject.IsInstanceValid(_campaignSealVisual))
            _campaignSealVisual.QueueFree();
        _campaignSealVisual = null;

        if (_announcedReady)
        {
            _announcedReady = false;
            BossRemoved?.Invoke(this);
        }
    }
}