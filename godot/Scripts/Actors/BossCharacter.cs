using Godot;
using EchoesOfTheRift.Core;
using EchoesOfTheRift.Systems;

namespace EchoesOfTheRift.Actors;

public partial class BossCharacter : EnemyCharacter
{
    private BossDefinition? _definition;
    private BossAttackPatternDefinition? _pendingPattern;
    private string _lastAttackId = "";
    private int _phaseIndex;

    [Export] public int BossPhaseCount { get; set; } = 3;
    public int CurrentPhase => _phaseIndex + 1;

    public override void _Ready()
    {
        IsBoss = true;
        base._Ready();
        AddToGroup("bosses");

        _definition = GameCatalog.Bosses.FirstOrDefault(b => b.RegionId == GameState.Instance.CurrentRegion);
        if (_definition is null)
        {
            GD.PushWarning($"No original boss data for region '{GameState.Instance.CurrentRegion}'.");
            return;
        }

        BossId = _definition.Id;
        DisplayName = LocaleService.Instance.IsRtl ? _definition.NameAr : _definition.NameEn;
        MaxHealth = Health = _definition.Health;
        MoveSpeed = _definition.Speed;
        AttackDamage = Math.Max(AttackDamage, 18f);
        // Keep the player within the authored 0–20m pattern-selection envelope.
        AttackRange = 20f;
        XpReward = _definition.ExperienceReward;
        BossPhaseCount = _definition.PhaseCount;
        RefreshMaterial();
    }

    protected override void BeginTelegraph()
    {
        if (_definition is null || Target is null || !GodotObject.IsInstanceValid(Target))
        {
            base.BeginTelegraph();
            return;
        }

        float distance = GlobalPosition.DistanceTo(Target.GlobalPosition);
        BossAttackPatternDefinition? pattern = ChoosePattern(distance);
        if (pattern is null)
        {
            AttackCooldown = Math.Max(AttackCooldown, .35);
            return;
        }

        _pendingPattern = pattern;
        _warnedPosition = Target.GlobalPosition;
        float phaseCooldown = _phaseIndex == 2 ? .72f : _phaseIndex == 1 ? .86f : 1f;
        _telegraphClock = pattern.TelegraphSeconds;
        AttackCooldown = pattern.CooldownSeconds * phaseCooldown;
        _lastAttackId = pattern.AttackId;
        RefreshMaterial(true);
    }

    protected override void ResolveAttack()
    {
        BossAttackPatternDefinition? pattern = _pendingPattern;
        _pendingPattern = null;
        if (pattern is null)
        {
            base.ResolveAttack();
            return;
        }

        RecoveryRemaining = pattern.RecoverySeconds;
        if (Target is null || !GodotObject.IsInstanceValid(Target) || !Target.IsInsideTree())
        {
            RefreshMaterial();
            return;
        }

        Vector3 playerPosition = Target.GlobalPosition;
        Vector3 offset = playerPosition - GlobalPosition;
        offset.Y = 0;
        float distance = offset.Length();
        float phaseDamage = _phaseIndex == 2 ? 1.55f : _phaseIndex == 1 ? 1.22f : 1f;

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
                    Target.TakeDamage(pattern.Damage * phaseDamage, GlobalPosition, this);
                break;
            }
            case BossAttackStyle.GroundShockwave:
                if (distance <= pattern.Radius)
                    Target.TakeDamage(pattern.Damage * phaseDamage, GlobalPosition);
                break;
            case BossAttackStyle.RiftProjectile:
            {
                Vector3 origin = GlobalPosition + Vector3.Up * 1.65f;
                Vector3 aim = (_warnedPosition + Vector3.Up - origin).Normalized();
                EnergyProjectile.Spawn(GetTree().CurrentScene, origin + aim * 1.3f,
                    aim, pattern.Damage * phaseDamage, pattern.ProjectileSpeed,
                    .275f, pattern.MaximumRange + 6f, hostile: true, source: this);
                break;
            }
        }
        RefreshMaterial();
    }

    private BossAttackPatternDefinition? ChoosePattern(float distance)
    {
        if (_definition is null) return null;
        BossAttackPatternDefinition[] valid = _definition.AttackPatterns
            .Where(pattern => distance >= pattern.MinimumRange && distance <= pattern.MaximumRange)
            .Where(pattern => !(_phaseIndex == 0 &&
                pattern.Style == BossAttackStyle.RiftProjectile &&
                distance < _definition.Range))
            .ToArray();
        if (valid.Length == 0) return null;

        BossAttackPatternDefinition? alternative =
            valid.FirstOrDefault(pattern => pattern.AttackId != _lastAttackId);
        return alternative ?? valid[GD.RandRange(0, valid.Length - 1)];
    }

    public override void TakeDamage(float amount, Vector3 sourcePosition)
    {
        base.TakeDamage(amount, sourcePosition);
        if (Health <= 0 || _definition is null) return;

        float fraction = Health / Math.Max(1f, MaxHealth);
        int phase = fraction <= _definition.FinalPhaseThreshold ? 2 :
            fraction <= _definition.SecondPhaseThreshold ? 1 : 0;
        if (phase <= _phaseIndex) return;

        _phaseIndex = phase;
        AttackCooldown = Math.Min(AttackCooldown, .5);
        RecoveryRemaining = Math.Min(RecoveryRemaining, .35);
        MoveSpeed *= 1.08f;
        RefreshMaterial(true);
        GD.Print($"[EOTR] {_definition.NameEn} entered phase {CurrentPhase}/3.");
    }
}
