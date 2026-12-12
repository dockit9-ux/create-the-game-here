using Godot;
using EchoesOfTheRift.Core;
using EchoesOfTheRift.Actors;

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
    private readonly Dictionary<string, double> _cooldowns = new();
    private PlayerCharacter _owner = null!;

    public bool IsBlocking { get; private set; }

    public override void _Ready() => _owner = GetParent<PlayerCharacter>();

    public override void _Process(double delta)
    {
        foreach (string key in _cooldowns.Keys.ToArray())
            _cooldowns[key] = Math.Max(0, _cooldowns[key] - delta);
        if (_phase == AttackPhase.Idle) return;

        _phaseTimer = Math.Max(0, _phaseTimer - delta);
        if (_phase == AttackPhase.Windup && _phaseTimer <= 0)
        {
            _phase = AttackPhase.Active;
            _activeRemaining = CurrentWeapon.Active;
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
                _phaseTimer = CurrentWeapon.Recovery;
            }
        }
        else if (_phase == AttackPhase.Recovery && _phaseTimer <= 0)
            _phase = AttackPhase.Idle;
    }

    private WeaponDefinition CurrentWeapon =>
        GameCatalog.Weapons.GetValueOrDefault(GameState.Instance.EquippedWeapon)
        ?? GameCatalog.Weapons["single_sword"];

    public bool StartAttack(bool heavy)
    {
        if (_phase != AttackPhase.Idle || IsBlocking) return false;
        WeaponDefinition weapon = CurrentWeapon;
        if (!GameState.Instance.SpendStamina(heavy ? 18 : 9)) return false;
        _hitTargets.Clear();
        float formMultiplier = 1;
        if (GameCatalog.Forms.TryGetValue(GameState.Instance.ActiveForm, out FormDefinition? form))
            formMultiplier = form.DamageMultiplier;
        _attackDamage = weapon.Damage * (heavy ? 1.65f : 1f) * formMultiplier;
        _attackRange = weapon.Range;
        _phase = AttackPhase.Windup;
        _phaseTimer = weapon.Windup * (heavy ? 1.22 : 1.0);
        return true;
    }

    private void ScanAttackTargets()
    {
        Vector3 forward = -_owner.GlobalBasis.Z;
        foreach (Node node in _owner.GetTree().GetNodesInGroup("enemies"))
        {
            if (node is not EnemyCharacter enemy || !GodotObject.IsInstanceValid(enemy)) continue;
            Vector3 offset = enemy.GlobalPosition - _owner.GlobalPosition;
            float distance = offset.Length();
            if (distance > _attackRange || distance < .05f) continue;
            if (forward.Dot(offset.Normalized()) < (CurrentWeapon.Style == "cleave" ? .1f : .48f)) continue;
            if (!_hitTargets.Add(enemy.GetInstanceId())) continue;
            enemy.TakeDamage(_attackDamage, _owner.GlobalPosition);
        }
    }

    public void SetBlocking(bool value)
    {
        if (value && !IsBlocking)
        {
            if (!GameState.Instance.SpendStamina(2)) return;
            _blockStarted = Time.GetTicksMsec();
        }
        IsBlocking = value;
    }

    public float FilterIncomingDamage(float amount)
    {
        if (!IsBlocking) return amount;
        if (GameState.Instance.Stamina >= 3)
        {
            GameState.Instance.SpendStamina(3);
            if (Time.GetTicksMsec() - _blockStarted <= 320)
            {
                GameState.Instance.RestoreEnergy(8);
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
        Vector3 forward = -_owner.GlobalBasis.Z;

        if (ability.Kind == "dash")
        {
            _owner.Velocity = new Vector3(forward.X * 18, _owner.Velocity.Y, forward.Z * 18);
            return true;
        }

        if (ability.Kind is "projectile" or "wave")
        {
            float speed = ability.Kind == "wave" ? 13 : 18;
            EnergyProjectile.Spawn(_owner.GetTree().CurrentScene,
                _owner.GlobalPosition + Vector3.Up * 1.0f + forward * 1.0f,
                forward, ability.Damage, speed, ability.Kind == "wave" ? 1.2f : .38f);
            return true;
        }

        if (ability.Kind == "delayed")
        {
            var timer = _owner.GetTree().CreateTimer(.7);
            timer.Timeout += () => DamageNearby(ability.Damage, 4.4f);
            return true;
        }

        DamageNearby(ability.Damage, ability.Kind == "area" ? 4.0f : 2.8f);
        return true;
    }

    private void DamageNearby(float damage, float radius)
    {
        Vector3 forward = -_owner.GlobalBasis.Z;
        foreach (Node node in _owner.GetTree().GetNodesInGroup("enemies"))
        {
            if (node is not EnemyCharacter enemy) continue;
            Vector3 offset = enemy.GlobalPosition - _owner.GlobalPosition;
            if (offset.Length() <= radius &&
                (offset.LengthSquared() < .01f || forward.Dot(offset.Normalized()) >= -.1f))
                enemy.TakeDamage(damage, _owner.GlobalPosition);
        }
    }
}
