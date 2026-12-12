using Godot;
using EchoesOfTheRift.Core;

namespace EchoesOfTheRift.Actors;

public partial class BossCharacter : EnemyCharacter
{
    [Export] public int BossPhaseCount { get; set; } = 3;
    public int CurrentPhase { get; private set; } = 1;
    public override int PhaseCount => BossPhaseCount;

    public override void _Ready()
    {
        IsBoss = true;
        base._Ready();
        BossDefinition? definition = GameCatalog.Bosses.FirstOrDefault(b => b.Region == GameState.Instance.CurrentRegion);
        if (definition is null) return;
        BossId = definition.Id;
        MaxHealth = Health = definition.Health;
        BossPhaseCount = definition.Phases;
        AttackDamage = Math.Max(AttackDamage, 18);
        MoveSpeed = Math.Max(MoveSpeed, 2.4f);
    }

    public override void TakeDamage(float amount, Vector3 sourcePosition)
    {
        int previousPhase = CurrentPhase;
        base.TakeDamage(amount, sourcePosition);
        if (Health <= 0) return;
        float fraction = Health / Math.Max(1, MaxHealth);
        int reached = Math.Clamp((int)Math.Ceiling((1 - fraction) * BossPhaseCount) + 1, 1, BossPhaseCount);
        if (reached <= previousPhase) return;
        CurrentPhase = reached;
        AttackDamage *= 1.18f;
        MoveSpeed *= 1.08f;
        AttackCooldown = .5;
        RefreshMaterial(true);
    }
}
