using UnityEngine;
using EchoesOfTheRift.Localization;

namespace EchoesOfTheRift.Inventory
{
    [CreateAssetMenu(menuName = "Echoes of the Rift/Equipment/Armour", fileName = "Armour_")]
    public sealed class ArmourDefinition : ScriptableObject
    {
        [SerializeField] private string armourId = "armour.traveler";
        [SerializeField] private string displayNameArabic = "درع المسافر";
        [SerializeField] private string displayNameEnglish = "Traveler's Garb";
        [SerializeField, Range(0f, 0.65f)] private float damageReduction = 0.08f;
        [SerializeField, Min(0f)] private float maximumHealthBonus = 5f;
        [SerializeField, Min(0)] private int unlockCost;
        [SerializeField, Min(1)] private int upgradeCostBase = 75;
        [SerializeField, Min(0f)] private float healthPerUpgrade = 3f;
        [SerializeField, Range(0f, 0.05f)] private float damageReductionPerUpgrade = 0.02f;
        [SerializeField, Range(1, 5)] private int maximumUpgradeLevel = 5;

        public string ArmourId => armourId;
        public string DisplayName => GameLocale.Text(displayNameArabic, displayNameEnglish);
        public float DamageReduction => damageReduction;
        public float MaximumHealthBonus => maximumHealthBonus;
        public int UnlockCost => unlockCost;
        public int UpgradeCostBase => upgradeCostBase;
        public float HealthPerUpgrade => healthPerUpgrade;
        public float DamageReductionPerUpgrade => damageReductionPerUpgrade;
        public int MaximumUpgradeLevel => maximumUpgradeLevel;

        public void Configure(string id, string arabicName, string englishName,
            float reduction, float healthBonus, int cost, int upgradeBase,
            float healthPerLevel, float mitigationPerLevel, int maxLevel)
        {
            armourId = id;
            displayNameArabic = arabicName;
            displayNameEnglish = englishName;
            damageReduction = Mathf.Clamp(reduction, 0f, 0.65f);
            maximumHealthBonus = Mathf.Max(0f, healthBonus);
            unlockCost = Mathf.Max(0, cost);
            upgradeCostBase = Mathf.Max(1, upgradeBase);
            healthPerUpgrade = Mathf.Max(0f, healthPerLevel);
            damageReductionPerUpgrade = Mathf.Clamp(mitigationPerLevel, 0f, 0.05f);
            maximumUpgradeLevel = Mathf.Clamp(maxLevel, 1, 5);
        }
    }
}