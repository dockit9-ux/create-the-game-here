using Godot;
using EchoesOfTheRift.Core;

namespace EchoesOfTheRift.Actors;

public partial class BossCharacter : EnemyCharacter
{
    [Export] public int BossPhaseCount { get; set; } = 3;
    public int CurrentPhase { get; private set; } = 1;

    public override void _Ready()
    {
        IsBoss = true;
        base._Ready();
        AddToGroup("bosses");
        BossDefinition? definition = GameCatalog.Bosses.FirstOrDefault(b => b.RegionId == GameState.Instance.CurrentRegion);
        if (definition is null) return;
        BossId = definition.Id;
        DisplayName = definition.NameEn;
        MaxHealth = Health = definition.Health;
        AttackDamage = Math.Max(AttackDamage, 18f);
        MoveSpeed = definition.Speed;
        AttackRange = definition.Range;
        XpReward = definition.ExperienceReward;
        BossPhaseCount = definition.PhaseCount;
        RefreshMaterial();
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
