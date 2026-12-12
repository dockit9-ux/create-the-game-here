using Godot;

namespace EchoesOfTheRift.Systems;

public partial class ProgressionService : Node
{
    public static ProgressionService Instance { get; private set; } = null!;
    public int SkillPoints { get; set; }
    public Dictionary<string, string> UnlockedSkills { get; set; } = new();
    public Dictionary<string, int> Attributes { get; set; } = new()
    {
        ["power"] = 1, ["vitality"] = 1, ["agility"] = 1, ["focus"] = 1
    };

    public override void _EnterTree() => Instance = this;

    public int XpToNextLevel(int? level = null)
    {
        int current = level ?? GameState.Instance.Level;
        int n = Math.Max(0, current - 1);
        return 100 + n * 65 + n * n * 8;
    }

    public void AddExperience(int amount)
    {
        if (amount <= 0) return;
        GameState state = GameState.Instance;
        state.Experience += amount;
        while (state.Experience >= XpToNextLevel())
        {
            state.Experience -= XpToNextLevel();
            state.Level++;
            SkillPoints++;
            state.MaxHealth += 8;
            state.MaxStamina += 4;
            state.MaxEnergy += 5;
            state.Health = state.MaxHealth;
            state.Stamina = state.MaxStamina;
            state.Energy = state.MaxEnergy;
        }
        state.EmitSignal(GameState.SignalName.StateChanged);
        SaveService.Instance.RequestAutosave();
    }

    public bool UnlockSkill(string skillId, string tree, int cost = 1)
    {
        if (!GameCatalog.SkillTrees.Contains(tree) || string.IsNullOrWhiteSpace(skillId) ||
            cost <= 0 || SkillPoints < cost || UnlockedSkills.ContainsKey(skillId))
            return false;
        SkillPoints -= cost;
        UnlockedSkills[skillId] = tree;
        SaveService.Instance.RequestAutosave();
        return true;
    }

    public bool UpgradeAttribute(string attribute)
    {
        if (!Attributes.ContainsKey(attribute) || SkillPoints <= 0) return false;
        Attributes[attribute]++;
        SkillPoints--;
        GameState state = GameState.Instance;
        if (attribute == "vitality")
        {
            state.MaxHealth += 12;
            state.Health += 12;
        }
        else if (attribute == "focus")
        {
            state.MaxEnergy += 10;
            state.Energy += 10;
        }
        state.EmitSignal(GameState.SignalName.StateChanged);
        SaveService.Instance.RequestAutosave();
        return true;
    }

    public ProgressionSnapshot Capture() => new()
    {
        SkillPoints = SkillPoints,
        UnlockedSkills = new(UnlockedSkills),
        Attributes = new(Attributes)
    };

    public void Restore(ProgressionSnapshot snapshot)
    {
        SkillPoints = Math.Max(0, snapshot.SkillPoints);
        UnlockedSkills = new(snapshot.UnlockedSkills ?? new());
        Attributes = new(snapshot.Attributes ?? new()
        {
            ["power"] = 1, ["vitality"] = 1, ["agility"] = 1, ["focus"] = 1
        });
    }
}

public sealed class ProgressionSnapshot
{
    public int SkillPoints { get; set; }
    public Dictionary<string, string>? UnlockedSkills { get; set; } = new();
    public Dictionary<string, int>? Attributes { get; set; } = new();
}
