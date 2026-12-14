using Godot;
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
    private bool _bowProjectileFired;
    private readonly Dictionary<string, double> _cooldowns = new();
    private PlayerCharacter _owner = null!;
    private float _weaponEnhancementMultiplier = 1f;
    private double _weaponEnhancementRemaining;

    public bool IsBlocking { get; private set; }

    public override void _Ready() => _owner = GetParent<PlayerCharacter>();

    public override void _Process(double delta)
    {
        foreach (string key in _cooldowns.Keys.ToArray())
            _cooldowns[key] = Math.Max(0, _cooldowns[key] - delta);
        _comboResetTimer = Math.Max(0, _comboResetTimer - delta);
        if (_chargingHeavy) _chargeSeconds = Math.Min(1.5, _chargeSeconds + delta);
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
            _activeRemaining = _heavyAttack ? CurrentWeapon.HeavyActive : CurrentWeapon.LightActive;
            _scanClock = 0;
        }
        else if (_phase == AttackPhase.Active)
        {
            _activeRemaining -= delta;
            _scanClock -= delta;
            if (_scanClock <= 0)
            {
                _scanClock = .055;
                ScanAttackTargets();
            }
            if (_activeRemaining <= 0)
            {
                _phase = AttackPhase.Recovery;
                _phaseTimer = _heavyAttack ? CurrentWeapon.HeavyRecovery : CurrentWeapon.LightRecovery;
            }
        }
        else if (_phase == AttackPhase.Recovery && _phaseTimer <= 0)
        {
            _phase = AttackPhase.Idle;
            if (_queuedAttack)
            {
                bool queuedHeavy = _queuedHeavy;
                _queuedAttack = false;
                StartAttackInternal(queuedHeavy, 0);
            }
            else
                _comboResetTimer = .62;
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
        return StartAttackInternal(true, Math.Clamp(chargedSeconds / 1.5f, 0, 1));
    }

    private bool StartAttackInternal(bool heavy, float chargeRatio)
    {
        WeaponDefinition weapon = CurrentWeapon;
        if (!GameState.Instance.SpendStamina(heavy ? 18 : 9)) return false;
        _hitTargets.Clear();
        _bowProjectileFired = false;
        _heavyAttack = heavy;
        _comboStep = _comboResetTimer > 0 ? _comboStep + 1 : 1;
        _comboResetTimer = 0;
        int comboLength = weapon.Style switch
        {
            "dual_blades" => 4,
            "greatsword" => 2,
            "spear" => 3,
            "bow" => 3,
            "energy_weapon" => 4,
            _ => 3
        };
        if (_comboStep > comboLength) _comboStep = 1;

        float formMultiplier = 1f;
        if (GameCatalog.Forms.TryGetValue(GameState.Instance.ActiveForm, out FormDefinition? form))
            formMultiplier = form.DamageMultiplier;
        float comboMultiplier = 1f + (_comboStep - 1) * .075f;
        float chargeMultiplier = 1f + chargeRatio * .85f;
        float baseDamage = heavy ? weapon.HeavyDamage : weapon.LightDamage;
        _attackDamage = baseDamage * comboMultiplier * chargeMultiplier * formMultiplier *
            GameState.Instance.ProgressionDamageMultiplier *
            EquipmentService.Instance.WeaponDamageMultiplier(weapon.Id) * _weaponEnhancementMultiplier;
        _attackRange = weapon.AttackReach;
        _phase = AttackPhase.Windup;
        _phaseTimer = (heavy ? weapon.HeavyWindup : weapon.LightWindup) * (1f + chargeRatio * .55f);
        _owner.PlayCombatAction(heavy);
        return true;
    }

    private void ScanAttackTargets()
    {
        Vector3 forward = -_owner.GlobalBasis.Z;
        if (CurrentWeapon.Style == "bow")
        {
            if (!_bowProjectileFired)
            {
                _bowProjectileFired = true;
                EnergyProjectile.Spawn(_owner.GetTree().CurrentScene,
                    _owner.GlobalPosition + Vector3.Up * 1.25f + forward * .7f,
                    forward, _attackDamage, 24f, .12f, _attackRange + 8f);
            }
            return;
        }

        foreach (Node node in _owner.GetTree().GetNodesInGroup("enemies"))
        {
            if (node is not EnemyCharacter enemy || !GodotObject.IsInstanceValid(enemy)) continue;
            Vector3 offset = enemy.GlobalPosition - _owner.GlobalPosition;
            float distance = offset.Length();
            if (distance > _attackRange || distance < .05f) continue;
            if (forward.Dot(offset.Normalized()) < (CurrentWeapon.Style == "cleave" ? .1f : .48f)) continue;
            if (!_hitTargets.Add(enemy.GetInstanceId())) continue;
            enemy.TakeDamage(_attackDamage, _owner.GlobalPosition);
            GameState.Instance.RestoreEnergy(CurrentWeapon.EnergyPerHit);
        }

        // Unity's destructible world objects take damage from the same player hit
        // window; process them with the same lease-like per-attack hit set.
        foreach (Node node in _owner.GetTree().GetNodesInGroup("destructibles"))
        {
            if (node is not WorldDestructible destructible || !GodotObject.IsInstanceValid(destructible)) continue;
            Vector3 offset = destructible.GlobalPosition - _owner.GlobalPosition;
            float distance = offset.Length();
            if (distance > _attackRange || distance < .05f) continue;
            if (forward.Dot(offset.Normalized()) < (CurrentWeapon.Style == "cleave" ? .1f : .48f)) continue;
            if (!_hitTargets.Add(destructible.GetInstanceId())) continue;
            destructible.ApplyDamage(_attackDamage, _owner.GlobalPosition);
        }
    }

    public void SetBlocking(bool value)
    {
        if (value && !IsBlocking)
        {
            if (!GameState.Instance.SpendStamina(2)) return;
            _blockStarted = Time.GetTicksMsec();
            _perfectParryWindow = true;
            _owner.PlayGuardAction();
        }
        else if (!value)
            _perfectParryWindow = false;
        IsBlocking = value;
    }

    public float FilterIncomingDamage(float amount)
    {
        if (!IsBlocking) return amount;
        if (GameState.Instance.Stamina >= 3)
        {
            GameState.Instance.SpendStamina(3);
            if (_perfectParryWindow && Time.GetTicksMsec() - _blockStarted <= 320)
            {
                _perfectParryWindow = false;
                GameState.Instance.RestoreEnergy(8);
                _owner.PlayParryAction();
                return 0;
            }
            return amount * .28f;
        }
        IsBlocking = false;
        return amount;
    }

    public bool CastAbility(string abilityId)
    {
        if (!GameCatalog.Abilities.TryGetValue(abilityId, out AbilityDefinition? ability) ||
            _cooldowns.GetValueOrDefault(abilityId) > 0 ||
            !GameState.Instance.SpendEnergy(ability.EnergyCost)) return false;
        _cooldowns[abilityId] = ability.Cooldown;
        _owner.PlayAbilityAction(abilityId);
        Vector3 forward = -_owner.GlobalBasis.Z;
        Vector3 origin = _owner.GlobalPosition + Vector3.Up + forward * ability.ForwardOffset;

        switch (ability.Behavior)
        {
            case "DashStrike":
                _owner.Velocity = new Vector3(forward.X * (ability.DashDistance / .45f),
                    _owner.Velocity.Y, forward.Z * (ability.DashDistance / .45f));
                DamageNearby(ability.Damage, ability.Radius, forward);
                return true;
            case "WeaponEnhancement":
                _weaponEnhancementMultiplier = ability.DamageMultiplier;
                _weaponEnhancementRemaining = ability.Duration;
                return true;
            case "Projectile":
            case "ForwardBlast":
            case "PiercingProjectile":
                EnergyProjectile.Spawn(_owner.GetTree().CurrentScene, origin, forward,
                    ability.Damage, ability.ProjectileSpeed, ability.Radius,
                    ability.PierceCount > 0 ? 32f : 22f, ability.PierceCount);
                return true;
            case "DelayedImpact":
                var timer = _owner.GetTree().CreateTimer(ability.Delay);
                timer.Timeout += () => DamageNearby(ability.Damage, ability.Radius, forward);
                return true;
            case "GroundShockwave":
            case "RadialBurst":
                DamageNearby(ability.Damage, ability.Radius, forward);
                return true;
            default:
                DamageNearby(ability.Damage, ability.Radius, forward);
                return true;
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
                enemy.TakeDamage(damage, _owner.GlobalPosition);
        }

        foreach (Node node in _owner.GetTree().GetNodesInGroup("destructibles"))
        {
            if (node is not WorldDestructible destructible) continue;
            Vector3 offset = destructible.GlobalPosition - _owner.GlobalPosition;
            if (offset.Length() <= radius &&
                (offset.LengthSquared() < .01f || forward.Dot(offset.Normalized()) >= -.1f))
                destructible.ApplyDamage(damage, _owner.GlobalPosition);
        }
    }
}
