using Godot;
using EchoesOfTheRift.Core;

namespace EchoesOfTheRift.Systems;

public partial class ProgressionService : Node
{
    public static ProgressionService Instance { get; private set; } = null!;
    public int SkillPoints { get; set; }
    public HashSet<string> UnlockedSkills { get; set; } = new();

    public override void _EnterTree() => Instance = this;

    public long ExperienceForNextLevel(int? level = null)
    {
        int current = level ?? GameState.Instance.Level;
        return 100L + Math.Max(0, current - 1) * 50L;
    }

    public void AddExperience(int amount)
    {
        if (amount <= 0) return;
        GameState state = GameState.Instance;
        state.Experience += amount;
        while (state.Level < 99 && state.Experience >= ExperienceForNextLevel())
        {
            state.Experience -= ExperienceForNextLevel();
            state.Level++;
            SkillPoints++;
        }
        state.RecalculateResourceMaximums();
        SaveService.Instance.RequestAutosave();
    }

    public bool UnlockSkill(string skillId)
    {
        if (!GameCatalog.Skills.TryGetValue(skillId, out SkillDefinition? skill) ||
            UnlockedSkills.Contains(skillId) ||
            GameState.Instance.Level < skill.RequiredLevel ||
            SkillPoints < skill.SkillPointCost)
            return false;
        if (!string.IsNullOrEmpty(skill.PrerequisiteSkillId) &&
            !UnlockedSkills.Contains(skill.PrerequisiteSkillId))
            return false;

        SkillPoints -= skill.SkillPointCost;
        UnlockedSkills.Add(skillId);
        GameState.Instance.RecalculateResourceMaximums();
        SaveService.Instance.RequestAutosave();
        return true;
    }

    public bool UpgradeAttribute(string attribute)
    {
        if (SkillPoints <= 0) return false;
        GameState state = GameState.Instance;
        switch (attribute)
        {
            case "vitality" when state.Vitality < 20: state.Vitality++; break;
            case "strength" when state.Strength < 20: state.Strength++; break;
            case "agility" when state.Agility < 20: state.Agility++; break;
            case "spirit" when state.Spirit < 20: state.Spirit++; break;
            default: return false;
        }
        SkillPoints--;
        state.RecalculateResourceMaximums();
        SaveService.Instance.RequestAutosave();
        return true;
    }

    public ProgressionSnapshot Capture() => new()
    {
        SkillPoints = SkillPoints,
        UnlockedSkills = UnlockedSkills.ToArray()
    };

    public void Restore(ProgressionSnapshot snapshot)
    {
        SkillPoints = Math.Max(0, snapshot.SkillPoints);
        UnlockedSkills = (snapshot.UnlockedSkills ?? []).Where(GameCatalog.Skills.ContainsKey).ToHashSet();
        GameState.Instance.RecalculateResourceMaximums();
    }

    public void RestoreLegacy(int skillPoints, string[] unlockedSkills)
    {
        SkillPoints = Math.Max(0, skillPoints);
        UnlockedSkills = (unlockedSkills ?? []).Where(GameCatalog.Skills.ContainsKey).ToHashSet();
    }
}

public sealed class ProgressionSnapshot
{
    public int SkillPoints { get; set; }
    public string[]? UnlockedSkills { get; set; } = [];
}
