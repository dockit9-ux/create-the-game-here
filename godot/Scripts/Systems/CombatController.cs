using Godot;
using EchoesOfTheRift.Combat;
using EchoesOfTheRift.Core;
using EchoesOfTheRift.Actors;
using EchoesOfTheRift.World;

namespace EchoesOfTheRift.Systems;

public partial class CombatController : Node
{
    private enum AttackPhase { Idle, Windup, Active, Recovery }
    private AttackPhase _phase;
    private double _phaseTimer;
    private double _activeRemaining;
    private double _scanClock;
    private bool _dualBladeSecondStrikePending;
    private double _dualBladeSecondStrikeDelayRemaining;
    private double _dualBladeStrikeWindow;
    private float _attackRadius;
    private float _attackHeightOffset;
    private bool _wideGreatswordSweep;
    private bool _spearThrust;
    private bool _energyRadialPulse;
    private bool _attackIsCritical;

    public bool AttackWasCritical => _attackIsCritical;
    public event Action? CriticalStrikeLanded;
    private readonly HashSet<ulong> _hitTargets = new();
    private float _attackDamage;
    private float _attackRange;
    private ulong _blockStarted;
    private bool _heavyAttack;
    private bool _queuedAttack;
    private bool _queuedHeavy;
    private bool _chargingHeavy;
    private double _chargeSeconds;
    private double _comboResetTimer;
    private int _comboStep;
    private bool _perfectParryWindow;
    private bool _perfectParryConsumed;
    private bool _bowProjectileFired;
    private readonly Dictionary<string, double> _cooldowns = new();
    private PlayerCharacter _owner = null!;
    private float _weaponEnhancementMultiplier = 1f;
    private double _weaponEnhancementRemaining;
    private static readonly string[] SecondaryAbilityOrder =
        ["spiral_core", "rift_blast", "shadow_flash", "earthbreaker",
         "astral_edge", "nova_burst", "celestial_spear", "void_impact"];
    private int _secondaryAbilityIndex = 3;

    public string CurrentSecondaryAbilityId =>
        SecondaryAbilityOrder[_secondaryAbilityIndex];
    public string PrimaryAbilityId =>
        GameCatalog.Forms.TryGetValue(GameState.Instance.ActiveForm, out FormDefinition? form) &&
        GameCatalog.Abilities.ContainsKey(form.UniqueAbilityId)
            ? form.UniqueAbilityId
            : "spiral_core";

    public bool IsBlocking { get; private set; }
    public bool IsAttackWindowActive => _phase == AttackPhase.Active;
    public bool IsAttackIdle => _phase == AttackPhase.Idle;
    public float LastAttackDamage => _attackDamage;

    public override void _Ready() => _owner = GetParent<PlayerCharacter>();

    public override void _Process(double delta)
    {
        foreach (string key in _cooldowns.Keys.ToArray())
            _cooldowns[key] = Math.Max(0, _cooldowns[key] - delta);
        _comboResetTimer = Math.Max(0, _comboResetTimer - delta);
        if (_chargingHeavy) _chargeSeconds = Math.Min(CombatTuning.MaximumHeavyChargeSeconds, _chargeSeconds + delta);
        if (IsBlocking && !GameState.Instance.SpendStamina(CombatTuning.BlockStaminaPerSecond * (float)delta))
            SetBlocking(false);
        if (_weaponEnhancementRemaining > 0)
        {
            _weaponEnhancementRemaining = Math.Max(0, _weaponEnhancementRemaining - delta);
            if (_weaponEnhancementRemaining <= 0) _weaponEnhancementMultiplier = 1f;
        }
        if (_phase == AttackPhase.Idle) return;

        _phaseTimer = Math.Max(0, _phaseTimer - delta);
        if (_phase == AttackPhase.Windup && _phaseTimer <= 0)
        {
            _phase = AttackPhase.Active;
            float attackSpeed = GameState.Instance.ProgressionAttackSpeedMultiplier;
            _activeRemaining = (_dualBladeSecondStrikePending
                ? _dualBladeStrikeWindow
                : _heavyAttack ? CurrentWeapon.HeavyActive : CurrentWeapon.LightActive) / attackSpeed;
            _scanClock = 0;
        }
        else if (_phase == AttackPhase.Active)
        {
            if (_dualBladeSecondStrikeDelayRemaining > 0)
            {
                _dualBladeSecondStrikeDelayRemaining = Math.Max(
                    0, _dualBladeSecondStrikeDelayRemaining - delta);
                if (_dualBladeSecondStrikeDelayRemaining <= 0)
                {
                    _activeRemaining = _dualBladeStrikeWindow;
                    _hitTargets.Clear();
                    _scanClock = 0;
                }
                return;
            }

            _activeRemaining -= delta;
            _scanClock -= delta;
            if (_scanClock <= 0)
            {
                _scanClock = .055 / GameState.Instance.ProgressionAttackSpeedMultiplier;
                ScanAttackTargets();
            }
            if (_activeRemaining <= 0)
            {
                if (_dualBladeSecondStrikePending)
                {
                    _dualBladeSecondStrikePending = false;
                    _dualBladeSecondStrikeDelayRemaining =
                        CombatTuning.DualBladeSecondStrikeDelaySeconds /
                        GameState.Instance.ProgressionAttackSpeedMultiplier;
                    _activeRemaining = 0;
                }
                else
                {
                    _phase = AttackPhase.Recovery;
                    _phaseTimer = (_heavyAttack ? CurrentWeapon.HeavyRecovery : CurrentWeapon.LightRecovery) /
                        GameState.Instance.ProgressionAttackSpeedMultiplier;
                }
            }
        }
        else if (_phase == AttackPhase.Recovery && _phaseTimer <= 0)
        {
            _phase = AttackPhase.Idle;
            // Preserve the combo continuity window while starting a buffered follow-up.
            _comboResetTimer = CombatTuning.ComboResetSeconds;
            if (_queuedAttack)
            {
                bool queuedHeavy = _queuedHeavy;
                _queuedAttack = false;
                StartAttackInternal(queuedHeavy, 0);
            }
        }
    }

    private WeaponDefinition CurrentWeapon => GameCatalog.GetWeapon(GameState.Instance.EquippedWeapon);

    public bool StartAttack(bool heavy)
    {
        if (IsBlocking || _chargingHeavy) return false;
        if (_phase != AttackPhase.Idle)
        {
            if ((_phase == AttackPhase.Active || _phase == AttackPhase.Recovery) && !_queuedAttack)
            {
                _queuedAttack = true;
                _queuedHeavy = heavy;
                return true;
            }
            return false;
        }
        return StartAttackInternal(heavy, 0);
    }

    public void BeginHeavyCharge()
    {
        if (IsBlocking || _phase != AttackPhase.Idle || _chargingHeavy) return;
        _chargingHeavy = true;
        _chargeSeconds = 0;
    }

    public bool ReleaseHeavyCharge()
    {
        if (!_chargingHeavy) return false;
        _chargingHeavy = false;
        float chargedSeconds = (float)_chargeSeconds;
        _chargeSeconds = 0;
        if (_phase != AttackPhase.Idle || IsBlocking) return false;
        float minimumCharge = CombatTuning.MinimumHeavyChargeSeconds;
        float maximumCharge = CombatTuning.MaximumHeavyChargeSeconds;
        float chargeRatio = Math.Clamp(
            (chargedSeconds - minimumCharge) / (maximumCharge - minimumCharge), 0, 1);
        return StartAttackInternal(true, chargeRatio);
    }

    private bool StartAttackInternal(bool heavy, float chargeRatio)
    {
        WeaponDefinition weapon = CurrentWeapon;
        float safeCharge = heavy ? Mathf.Clamp(chargeRatio, 0f, 1f) : 0f;
        float staminaCost = heavy
            ? CombatTuning.HeavyAttackStaminaCost + safeCharge * CombatTuning.ChargedHeavyAdditionalStaminaCost
            : 0f;
        if (staminaCost > 0 && !GameState.Instance.SpendStamina(staminaCost))
            return false;

        _hitTargets.Clear();
        _bowProjectileFired = false;
        _heavyAttack = heavy;
        if (!heavy)
            _comboStep = _comboResetTimer > 0 ? _comboStep + 1 : 1;
        else
            _comboStep = 1;
        _comboResetTimer = 0;

        int comboLength = CombatTuning.GetMaximumComboSteps(weapon.Style);
        if (_comboStep > comboLength) _comboStep = 1;

        float formMultiplier = 1f;
        if (GameCatalog.Forms.TryGetValue(GameState.Instance.ActiveForm, out FormDefinition? form))
            formMultiplier = form.DamageMultiplier;

        float comboMultiplier = heavy ? CombatTuning.HeavyAttackDamageMultiplier :
            CombatTuning.GetLightComboMultiplier(weapon.Style, _comboStep);
        float chargeMultiplier = heavy ? Mathf.Lerp(1f, CombatTuning.MaximumHeavyChargeDamageMultiplier, safeCharge) : 1f;
        float contextMultiplier = 1f;
        bool sprintAttack = _owner.IsSprinting;
        bool aerialAttack = !_owner.IsGrounded;
        if (sprintAttack) contextMultiplier *= CombatTuning.SprintAttackDamageMultiplier;
        if (aerialAttack) contextMultiplier *= CombatTuning.AirborneAttackDamageMultiplier;

        float baseDamage = heavy ? weapon.HeavyDamage : weapon.LightDamage;
        float transformationSkillMultiplier = string.IsNullOrEmpty(GameState.Instance.ActiveForm)
            ? 1f : GameState.Instance.ProgressionTransformationDamageMultiplier;
        float criticalChance = GameState.Instance.ProgressionCriticalChanceBonus;
        _attackIsCritical = criticalChance > 0 && GD.Randf() < criticalChance;
        _attackDamage = baseDamage * comboMultiplier * chargeMultiplier * contextMultiplier *
            formMultiplier * GameState.Instance.ProgressionDamageMultiplier *
            transformationSkillMultiplier *
            EquipmentService.Instance.WeaponDamageMultiplier(weapon.Id) *
            _weaponEnhancementMultiplier * (_attackIsCritical ? 1.5f : 1f);

        _attackRange = weapon.AttackReach * (sprintAttack ? CombatTuning.SprintAttackReachMultiplier : 1f);
        _attackHeightOffset = aerialAttack ? CombatTuning.AerialAttackHeightOffset : 0f;
        _attackRadius = weapon.AttackRadius;
        _wideGreatswordSweep = weapon.Style == "greatsword";
        _spearThrust = weapon.Style == "spear";
        _energyRadialPulse = weapon.Style == "energy_weapon" && heavy;
        if (_wideGreatswordSweep) _attackRadius *= CombatTuning.GreatswordSweepRadiusMultiplier;
        if (_spearThrust)
        {
            _attackRadius *= CombatTuning.SpearThrustRadiusMultiplier;
            _attackRange += CombatTuning.SpearThrustReachBonus;
        }
        if (_energyRadialPulse) _attackRadius *= CombatTuning.EnergyPulseRadiusMultiplier;

        _dualBladeSecondStrikePending = weapon.Style == "dual_blades" && !heavy;
        _dualBladeSecondStrikeDelayRemaining = 0;
        float attackSpeed = GameState.Instance.ProgressionAttackSpeedMultiplier;
        _dualBladeStrikeWindow = weapon.LightActive * .5f / attackSpeed;
        if (_dualBladeSecondStrikePending)
            _attackDamage *= CombatTuning.DualBladeStrikeDamageMultiplier;

        _phase = AttackPhase.Windup;
        _phaseTimer = (heavy
            ? weapon.HeavyWindup * (1f + safeCharge * .55f)
            : weapon.LightWindup) / attackSpeed;
        float visualStrikeWindow = (heavy ? weapon.HeavyActive : weapon.LightActive) /
            attackSpeed;
        _owner.PlayCombatAction(
            weapon.Style, heavy, _comboStep, (float)_phaseTimer, visualStrikeWindow);
        AudioManager.Instance.RaiseCombatAlert();
        AudioManager.Instance.PlaySpatialCue(
            weapon.Style == "bow" ? "ability" : heavy ? "sword_heavy" : "sword_light",
            _owner.GlobalPosition + Vector3.Up * 1.1f,
            heavy ? 1f : .68f,
            maxDistance: 44f,
            pitchScale: heavy ? .94f : 1f + (_comboStep - 2) * .035f);
        return true;
    }

    private void ScanAttackTargets()
    {
        Vector3 forward = -_owner.GlobalBasis.Z;
        Vector3 attackOrigin = _owner.GlobalPosition + Vector3.Up * _attackHeightOffset;
        if (CurrentWeapon.Style == "bow")
        {
            if (!_bowProjectileFired)
            {
                _bowProjectileFired = true;
                EnergyProjectile.Spawn(_owner.GetTree().CurrentScene,
                    attackOrigin + Vector3.Up * 1.25f + forward * CombatTuning.BowProjectileMuzzleOffset,
                    forward, _attackDamage, CombatTuning.BowProjectileSpeed,
                    CombatTuning.BowProjectileCollisionRadius, 110f,
                    gravity: CombatTuning.BowProjectileGravity,
                    lifetime: CombatTuning.BowProjectileLifetimeSeconds,
                    knockback: CombatTuning.BowProjectileKnockback,
                    source: _owner,
                    impactStyle: CurrentWeapon.Style,
                    impactFormId: _owner.ActiveHeroFormId);
            }
            return;
        }

        foreach (Node node in _owner.GetTree().GetNodesInGroup("enemies"))
        {
            if (node is not EnemyCharacter enemy || !GodotObject.IsInstanceValid(enemy)) continue;
            if (!IsWithinCurrentAttack(enemy.GlobalPosition, attackOrigin, forward)) continue;
            if (!TryRegisterHitTarget(_hitTargets, enemy.GetInstanceId())) continue;
            AudioManager.Instance.PlaySpatialCue(
                _attackIsCritical ? "critical" : "hit",
                enemy.GlobalPosition + Vector3.Up * .9f,
                _attackIsCritical ? .92f : .52f,
                maxDistance: 48f,
                pitchScale: _attackIsCritical ? 1.08f : 1f);
            _owner.TriggerCombatCameraImpact(_attackIsCritical ? .052f : _heavyAttack ? .034f : .018f);
            Vector3 impactDirection =
                (enemy.GlobalPosition - _owner.GlobalPosition).Normalized();
            enemy.ReceiveDamage(new DamageInfo(_attackDamage, enemy.GlobalPosition,
                impactDirection, _owner, isCritical: _attackIsCritical));
            CombatImpactFeedback.Spawn(
                _owner.GetTree().CurrentScene,
                enemy.GlobalPosition + Vector3.Up * .9f,
                impactDirection, CurrentWeapon.Style, _attackIsCritical,
                formId: _owner.ActiveHeroFormId);
            if (_attackIsCritical)
                CriticalStrikeLanded?.Invoke();
            GameState.Instance.RestoreEnergy(CurrentWeapon.EnergyPerHit);
        }

        foreach (Node node in _owner.GetTree().GetNodesInGroup("destructibles"))
        {
            if (node is not WorldDestructible destructible || !GodotObject.IsInstanceValid(destructible)) continue;
            if (!IsWithinCurrentAttack(destructible.GlobalPosition, attackOrigin, forward)) continue;
            if (!TryRegisterHitTarget(_hitTargets, destructible.GetInstanceId())) continue;
            Vector3 impactDirection =
                (destructible.GlobalPosition - _owner.GlobalPosition).Normalized();
            destructible.ReceiveDamage(new DamageInfo(_attackDamage, destructible.GlobalPosition,
                impactDirection, _owner, isCritical: _attackIsCritical));
            CombatImpactFeedback.Spawn(
                _owner.GetTree().CurrentScene,
                destructible.GlobalPosition + Vector3.Up * .55f,
                impactDirection, CurrentWeapon.Style, _attackIsCritical,
                formId: _owner.ActiveHeroFormId);
        }
    }

    public static bool TryRegisterHitTarget(HashSet<ulong> windowTargets, ulong targetInstanceId) =>
        windowTargets is not null && targetInstanceId != 0 && windowTargets.Add(targetInstanceId);

    public static bool IsWithinAttackWindow(
        Vector3 targetPosition,
        Vector3 attackOrigin,
        Vector3 forward,
        float attackRange,
        float attackRadius,
        bool radialPulse,
        bool wideGreatswordSweep,
        bool spearThrust)
    {
        Vector3 offset = targetPosition - attackOrigin;
        float distance = offset.Length();
        if (distance < .05f) return true;
        if (radialPulse)
            return distance <= Math.Max(.05f, attackRadius);
        if (distance > Math.Max(0f, attackRange) + Math.Max(.05f, attackRadius))
            return false;

        float minimumForwardDot = wideGreatswordSweep ? -.18f :
            spearThrust ? .28f : -.08f;
        return forward.Normalized().Dot(offset / distance) >= minimumForwardDot;
    }

    private bool IsWithinCurrentAttack(Vector3 targetPosition, Vector3 attackOrigin, Vector3 forward) =>
        IsWithinAttackWindow(
            targetPosition,
            attackOrigin,
            forward,
            _attackRange,
            _attackRadius,
            _energyRadialPulse,
            _wideGreatswordSweep,
            _spearThrust);
    public void SetBlocking(bool value)
    {
        if (value && !IsBlocking)
        {
            if (GameState.Instance.Stamina <= 0) return;
            _blockStarted = Time.GetTicksMsec();
            _perfectParryWindow = true;
            _perfectParryConsumed = false;
            _owner.PlayGuardAction();
        }
        else if (!value)
        {
            _perfectParryWindow = false;
            _perfectParryConsumed = false;
        }
        IsBlocking = value;
    }

    public float FilterIncomingDamage(float amount)
    {
        if (!IsBlocking) return amount;
        ulong elapsed = Time.GetTicksMsec() - _blockStarted;
        if (!_perfectParryConsumed && _perfectParryWindow &&
            elapsed <= (ulong)((CombatTuning.PerfectParryWindowSeconds +
                GameState.Instance.ProgressionParryWindowBonus) * 1000))
        {
            _perfectParryConsumed = true;
            GameState.Instance.RestoreEnergy(12f);
            _owner.PlayParryAction();
            AudioManager.Instance.PlaySpatialCue(
                "parry", _owner.GlobalPosition + Vector3.Up * 1.1f, .88f, maxDistance: 32f);
            AudioManager.Instance.RaiseCombatAlert();
            return 0;
        }
        return amount * .35f;
    }

    public void ApplyPerfectParryStagger(Node3D? source, Vector3 sourcePosition)
    {
        if (source is EnemyCharacter directEnemy && GodotObject.IsInstanceValid(directEnemy))
        {
            directEnemy.ApplyStagger(directEnemy is BossCharacter ? CombatTuning.PerfectParryBossStaggerSeconds :
                CombatTuning.PerfectParryEnemyStaggerSeconds);
            return;
        }

        EnemyCharacter? nearest = null;
        float bestDistance = 3.5f;
        foreach (Node node in _owner.GetTree().GetNodesInGroup("enemies"))
        {
            if (node is not EnemyCharacter enemy || !GodotObject.IsInstanceValid(enemy)) continue;
            float distance = enemy.GlobalPosition.DistanceTo(sourcePosition);
            if (distance >= bestDistance) continue;
            bestDistance = distance;
            nearest = enemy;
        }
        if (nearest is not null)
            nearest.ApplyStagger(nearest is BossCharacter ? CombatTuning.PerfectParryBossStaggerSeconds :
                CombatTuning.PerfectParryEnemyStaggerSeconds);
    }

    /// <summary>
    /// Matches Unity PlayerAbilityCaster.TryCast: use the active form's unique
    /// signature technique, or Spiral Core when in the base form.
    /// </summary>
    public bool CastPrimaryAbility() => CastAbility(PrimaryAbilityId);

    /// <summary>Cast the currently equipped secondary energy technique.</summary>
    public bool CastSecondaryAbility() => CastAbility(CurrentSecondaryAbilityId);

    /// <summary>Cycle the secondary technique through all eight original catalogue entries.</summary>
    public bool CycleSecondaryAbility(int direction = 1)
    {
        if (SecondaryAbilityOrder.Length == 0) return false;
        int step = direction >= 0 ? 1 : -1;
        for (int attempt = 0; attempt < SecondaryAbilityOrder.Length; attempt++)
        {
            _secondaryAbilityIndex =
                (_secondaryAbilityIndex + step + SecondaryAbilityOrder.Length) %
                SecondaryAbilityOrder.Length;
            if (GameCatalog.Abilities.ContainsKey(SecondaryAbilityOrder[_secondaryAbilityIndex]))
                return true;
        }
        return false;
    }

    public bool CastAbility(string abilityId)
    {
        if (GameState.Instance.Health <= 0 ||
            !GameCatalog.Abilities.TryGetValue(abilityId, out AbilityDefinition? ability) ||
            _cooldowns.GetValueOrDefault(abilityId) > 0 ||
            !GameState.Instance.SpendEnergy(ability.EnergyCost))
            return false;

        _cooldowns[abilityId] = ability.Cooldown * GameState.Instance.ProgressionAbilityCooldownMultiplier;
        _owner.PlayAbilityAction(abilityId);
        _owner.TriggerCombatCameraImpact(ability.Behavior is "RadialBurst" or "DelayedImpact" ? .036f : .022f);
        AudioManager.Instance.PlayOneShot("ability", 1f);
        AudioManager.Instance.RaiseCombatAlert();

        Vector3 forward = -_owner.GlobalBasis.Z;
        Vector3 forwardCenter = _owner.GlobalPosition + forward * ability.ForwardOffset;
        Vector3 castOrigin = forwardCenter + Vector3.Up;
        float formMultiplier = GameCatalog.Forms.TryGetValue(
            GameState.Instance.ActiveForm, out FormDefinition? form)
                ? form.DamageMultiplier : 1f;
        float transformationSkillMultiplier = string.IsNullOrEmpty(GameState.Instance.ActiveForm)
            ? 1f : GameState.Instance.ProgressionTransformationDamageMultiplier;
        float damageMultiplier = AbilityTuning.CalculateDamageMultiplier(
            formMultiplier,
            GameState.Instance.ProgressionDamageMultiplier * transformationSkillMultiplier);

        switch (ability.Behavior)
        {
            case "DashStrike":
            {
                Vector3 dashDestination = _owner.GlobalPosition + forward * ability.DashDistance;
                _owner.BeginAbilityDash(forward, ability.DashDistance,
                    AbilityTuning.GodotDashTravelSeconds,
                    AbilityTuning.DashInvulnerabilitySeconds);
                DamageAbilityArea(ability,
                    dashDestination + forward * ability.ForwardOffset,
                    damageMultiplier, forward, requireForwardArc: false);
                return true;
            }

            case "WeaponEnhancement":
                _weaponEnhancementMultiplier = Math.Max(1f, ability.DamageMultiplier);
                _weaponEnhancementRemaining = Math.Max(0, ability.Duration);
                return true;

            case "Projectile":
            case "PiercingProjectile":
            {
                Vector3 spawn = castOrigin + forward * AbilityTuning.ProjectileSpawnOffset;
                EnergyProjectile.Spawn(
                    _owner.GetTree().CurrentScene,
                    spawn,
                    forward,
                    ability.Damage * damageMultiplier,
                    Math.Max(.1f, ability.ProjectileSpeed),
                    Math.Max(.05f, ability.Radius),
                    Math.Max(1f, ability.ProjectileSpeed * Math.Max(.1f, ability.EffectLifetime)),
                    pierceCount: ability.Behavior == "PiercingProjectile" ? ability.PierceCount : 0,
                    knockback: ability.Knockback,
                    source: _owner,
                    impactStyle: CurrentWeapon.Style,
                    impactFormId: _owner.ActiveHeroFormId);
                return true;
            }

            case "GroundShockwave":
            {
                Vector3 groundCenter = forwardCenter;
                groundCenter.Y = _owner.GlobalPosition.Y + AbilityTuning.GroundShockwaveHeightOffset;
                DamageAbilityArea(ability, groundCenter, damageMultiplier, forward,
                    requireForwardArc: false);
                return true;
            }

            case "RadialBurst":
                DamageAbilityArea(ability, _owner.GlobalPosition, damageMultiplier, forward,
                    requireForwardArc: false);
                return true;

            case "DelayedImpact":
                BeginDelayedAbilityImpact(ability, forwardCenter, damageMultiplier, forward);
                return true;

            case "ForwardBlast":
            default:
                DamageAbilityArea(ability, forwardCenter, damageMultiplier, forward,
                    requireForwardArc: true);
                return true;
        }
    }

    private void BeginDelayedAbilityImpact(
        AbilityDefinition ability, Vector3 center, float damageMultiplier, Vector3 forward)
    {
        HeroPresentationProfile formIdentity =
            HeroPresentationProfiles.Get(_owner.ActiveHeroFormId);
        Color telegraphAccent = formIdentity.PrimaryAccent;
        var warning = new MeshInstance3D
        {
            Name = "AbilityImpactTelegraph_" + ability.Id,
            Mesh = new CylinderMesh
            {
                TopRadius = ability.Radius,
                BottomRadius = ability.Radius,
                Height = .025f,
                RadialSegments = 32
            },
            MaterialOverride = new StandardMaterial3D
            {
                AlbedoColor = new Color(
                    telegraphAccent.R, telegraphAccent.G, telegraphAccent.B, .66f),
                Transparency = BaseMaterial3D.TransparencyEnum.Alpha,
                EmissionEnabled = true,
                Emission = formIdentity.SecondaryAccent,
                EmissionEnergyMultiplier = .6f,
                Roughness = .85f
            }
        };

        Node parent = _owner.GetTree().CurrentScene ?? _owner.GetTree().Root;
        parent.AddChild(warning);
        warning.GlobalPosition = center;

        Tween pulse = warning.CreateTween();
        pulse.SetLoops();
        pulse.TweenProperty(warning, "scale", Vector3.One * 1.07f, .2)
            .SetTrans(Tween.TransitionType.Sine)
            .SetEase(Tween.EaseType.InOut);
        pulse.TweenProperty(warning, "scale", Vector3.One, .2)
            .SetTrans(Tween.TransitionType.Sine)
            .SetEase(Tween.EaseType.InOut);

        // Match Unity WaitForSeconds: this impact pauses with the game and resolves
        // only after its visible warning period has elapsed.
        SceneTreeTimer timer = _owner.GetTree().CreateTimer(Math.Max(0, ability.Delay), false);
        timer.Timeout += () =>
        {
            if (GodotObject.IsInstanceValid(warning))
                warning.QueueFree();
            if (!GodotObject.IsInstanceValid(_owner) || !_owner.IsInsideTree() ||
                GameState.Instance.Health <= 0)
                return;

            DamageAbilityArea(ability, center, damageMultiplier, forward,
                requireForwardArc: false);
        };
    }

    private void DamageAbilityArea(
        AbilityDefinition ability, Vector3 center, float multiplier,
        Vector3 forward, bool requireForwardArc)
    {
        float damage = Math.Max(0, ability.Damage * multiplier);
        float radius = Math.Max(.05f, ability.Radius);

        foreach (Node node in _owner.GetTree().GetNodesInGroup("enemies"))
        {
            if (node is not EnemyCharacter enemy ||
                !GodotObject.IsInstanceValid(enemy) || enemy.Health <= 0)
                continue;

            Vector3 fromPlayer = enemy.GlobalPosition - _owner.GlobalPosition;
            if (requireForwardArc && !AbilityTuning.PassesForwardArc(fromPlayer, forward))
                continue;

            Vector3 fromCenter = enemy.GlobalPosition - center;
            if (fromCenter.LengthSquared() > radius * radius)
                continue;

            Vector3 impactDirection = fromPlayer.LengthSquared() > .001f
                ? fromPlayer.Normalized()
                : forward;
            enemy.ReceiveDamage(new DamageInfo(
                damage, enemy.GlobalPosition, impactDirection, _owner));
            CombatImpactFeedback.Spawn(
                _owner.GetTree().CurrentScene,
                enemy.GlobalPosition + Vector3.Up * .9f,
                impactDirection, CurrentWeapon.Style,
                formId: _owner.ActiveHeroFormId);
            Vector3 knockback = enemy.GlobalPosition - _owner.GlobalPosition;
            if (knockback.LengthSquared() < .001f)
                knockback = forward;
            enemy.ApplyKnockback(knockback, ability.Knockback);
        }

        foreach (Node node in _owner.GetTree().GetNodesInGroup("destructibles"))
        {
            if (node is not WorldDestructible destructible ||
                !GodotObject.IsInstanceValid(destructible) || destructible.IsBroken)
                continue;

            Vector3 fromPlayer = destructible.GlobalPosition - _owner.GlobalPosition;
            if (requireForwardArc && !AbilityTuning.PassesForwardArc(fromPlayer, forward))
                continue;

            if (destructible.GlobalPosition.DistanceSquaredTo(center) <= radius * radius)
            {
                Vector3 impactDirection = fromPlayer.LengthSquared() > .001f
                    ? fromPlayer.Normalized()
                    : forward;
                destructible.ReceiveDamage(new DamageInfo(
                    damage, destructible.GlobalPosition, impactDirection, _owner));
                CombatImpactFeedback.Spawn(
                    _owner.GetTree().CurrentScene,
                    destructible.GlobalPosition + Vector3.Up * .55f,
                    impactDirection, CurrentWeapon.Style,
                    formId: _owner.ActiveHeroFormId);
            }
        }
    }

    public float GetAbilityCooldownRemaining(string abilityId) =>
        (float)_cooldowns.GetValueOrDefault(abilityId);

    public float GetAbilityCooldownDuration(string abilityId) =>
        GameCatalog.Abilities.TryGetValue(abilityId, out AbilityDefinition? ability)
            ? ability.Cooldown : 0f;

    public float GetAbilityEnergyCost(string abilityId) =>
        GameCatalog.Abilities.TryGetValue(abilityId, out AbilityDefinition? ability)
            ? ability.EnergyCost : 0f;

    private void DamageNearby(float damage, float radius, Vector3 forward)
    {
        foreach (Node node in _owner.GetTree().GetNodesInGroup("enemies"))
        {
            if (node is not EnemyCharacter enemy) continue;
            Vector3 offset = enemy.GlobalPosition - _owner.GlobalPosition;
            if (offset.Length() <= radius &&
                (offset.LengthSquared() < .01f || forward.Dot(offset.Normalized()) >= -.1f))
                enemy.ReceiveDamage(new DamageInfo(damage, enemy.GlobalPosition, (enemy.GlobalPosition - _owner.GlobalPosition).Normalized(), _owner));
        }

        foreach (Node node in _owner.GetTree().GetNodesInGroup("destructibles"))
        {
            if (node is not WorldDestructible destructible) continue;
            Vector3 offset = destructible.GlobalPosition - _owner.GlobalPosition;
            if (offset.Length() <= radius &&
                (offset.LengthSquared() < .01f || forward.Dot(offset.Normalized()) >= -.1f))
                destructible.ReceiveDamage(new DamageInfo(damage, destructible.GlobalPosition, (destructible.GlobalPosition - _owner.GlobalPosition).Normalized(), _owner));
        }
    }
}
