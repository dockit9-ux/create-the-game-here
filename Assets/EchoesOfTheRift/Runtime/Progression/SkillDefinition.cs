using UnityEngine;
using EchoesOfTheRift.Localization;

namespace EchoesOfTheRift.Progression
{
    public enum SkillTreeCategory
    {
        PhysicalCombat,
        WeaponMastery,
        EnergyTechniques,
        TransformationMastery,
        Defence,
        Mobility
    }

    [CreateAssetMenu(menuName = "Echoes of the Rift/Progression/Skill", fileName = "Skill_")]
    public sealed class SkillDefinition : ScriptableObject
    {
        [SerializeField] private string skillId = "skill.new";
        [SerializeField] private string displayNameArabic = "مهارة جديدة";
        [SerializeField] private string displayNameEnglish = "New Skill";
        [SerializeField, TextArea] private string descriptionArabic;
        [SerializeField, TextArea] private string descriptionEnglish;
        [SerializeField] private SkillTreeCategory category;
        [SerializeField, Min(1)] private int requiredLevel = 1;
        [SerializeField, Min(1)] private int skillPointCost = 1;
        [SerializeField] private string prerequisiteSkillId;
        [SerializeField, Min(1f)] private float damageMultiplier = 1f;
        [SerializeField, Min(1f)] private float movementMultiplier = 1f;
        [SerializeField, Min(0f)] private float maximumHealthBonus;
        [SerializeField, Min(0f)] private float maximumEnergyBonus;

        public string SkillId => skillId;
        public string DisplayNameArabic => displayNameArabic;
        public string DisplayName => GameLocale.Text(displayNameArabic, displayNameEnglish);
        public string DisplayDescription => GameLocale.Text(descriptionArabic, descriptionEnglish);
        public SkillTreeCategory Category => category;
        public int RequiredLevel => requiredLevel;
        public int SkillPointCost => skillPointCost;
        public string PrerequisiteSkillId => prerequisiteSkillId;
        public float DamageMultiplier => damageMultiplier;
        public float MovementMultiplier => movementMultiplier;
        public float MaximumHealthBonus => maximumHealthBonus;
        public float MaximumEnergyBonus => maximumEnergyBonus;

        public void Configure(string id, string arabicName, SkillTreeCategory skillCategory,
            int level, int cost, string prerequisite, float damage, float movement,
            float healthBonus, float energyBonus, string englishName = "New Skill",
            string arabicDescription = "", string englishDescription = "")
        {
            skillId = id;
            displayNameArabic = arabicName;
            displayNameEnglish = englishName;
            descriptionArabic = arabicDescription;
            descriptionEnglish = englishDescription;
            category = skillCategory;
            requiredLevel = Mathf.Max(1, level);
            skillPointCost = Mathf.Max(1, cost);
            prerequisiteSkillId = prerequisite;
            damageMultiplier = Mathf.Max(1f, damage);
            movementMultiplier = Mathf.Max(1f, movement);
            maximumHealthBonus = Mathf.Max(0f, healthBonus);
            maximumEnergyBonus = Mathf.Max(0f, energyBonus);
        }
    }
}