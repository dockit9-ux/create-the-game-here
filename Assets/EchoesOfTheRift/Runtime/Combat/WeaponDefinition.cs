using UnityEngine;

namespace EchoesOfTheRift.Combat
{
    public enum WeaponCategory
    {
        SingleSword,
        DualBlades,
        Greatsword,
        Spear,
        Bow,
        EnergyWeapon
    }

    [CreateAssetMenu(menuName = "Echoes of the Rift/Combat/Weapon Definition", fileName = "Weapon_")]
    public sealed class WeaponDefinition : ScriptableObject
    {
        [SerializeField] private string weaponId = "weapon.training_sword";
        [SerializeField] private WeaponCategory category = WeaponCategory.SingleSword;
        [SerializeField, Min(0.1f)] private float lightDamage = 12f;
        [SerializeField, Min(0.1f)] private float heavyDamage = 25f;
        [SerializeField, Min(0.2f)] private float attackRadius = 1.25f;
        [SerializeField, Min(0.1f)] private float attackReach = 1.45f;
        [SerializeField, Min(0f)] private float lightWindup = 0.12f;
        [SerializeField, Min(0f)] private float heavyWindup = 0.28f;
        [SerializeField, Min(0.02f)] private float lightActiveSeconds = 0.13f;
        [SerializeField, Min(0.02f)] private float heavyActiveSeconds = 0.18f;
        [SerializeField, Min(0f)] private float lightRecovery = 0.34f;
        [SerializeField, Min(0f)] private float heavyRecovery = 0.62f;
        [SerializeField, Min(0f)] private float energyPerHit = 6f;
        [SerializeField, Min(0)] private int unlockCost = 150;
        [SerializeField, Min(1)] private int upgradeCostBase = 60;

        public string WeaponId => weaponId;
        public WeaponCategory Category => category;
        public float LightDamage => lightDamage;
        public float HeavyDamage => heavyDamage;
        public float AttackRadius => attackRadius;
        public float AttackReach => attackReach;
        public float LightWindup => lightWindup;
        public float HeavyWindup => heavyWindup;
        public float LightActiveSeconds => lightActiveSeconds;
        public float HeavyActiveSeconds => heavyActiveSeconds;
        public float LightRecovery => lightRecovery;
        public float HeavyRecovery => heavyRecovery;
        public float EnergyPerHit => energyPerHit;
        public int UnlockCost => unlockCost;
        public int UpgradeCostBase => upgradeCostBase;

        public void Configure(string id, WeaponCategory weaponCategory, float light, float heavy,
            float radius, float reach, float energyGain, int unlockPrice = 150, int upgradePriceBase = 60)
        {
            weaponId = id;
            category = weaponCategory;
            lightDamage = Mathf.Max(0.1f, light);
            heavyDamage = Mathf.Max(0.1f, heavy);
            attackRadius = Mathf.Max(0.2f, radius);
            attackReach = Mathf.Max(0.1f, reach);
            energyPerHit = Mathf.Max(0f, energyGain);
            unlockCost = Mathf.Max(0, unlockPrice);
            upgradeCostBase = Mathf.Max(1, upgradePriceBase);
        }

        public void ConfigureAttackTiming(float lightWindupSeconds, float heavyWindupSeconds,
            float lightActiveDuration, float heavyActiveDuration,
            float lightRecoverySeconds, float heavyRecoverySeconds)
        {
            lightWindup = ClampFinite(lightWindupSeconds, 0.12f, 0f, 2f);
            heavyWindup = ClampFinite(heavyWindupSeconds, 0.28f, 0f, 2f);
            lightActiveSeconds = ClampFinite(lightActiveDuration, 0.13f, 0.02f, 0.75f);
            heavyActiveSeconds = ClampFinite(heavyActiveDuration, 0.18f, 0.02f, 0.75f);
            lightRecovery = ClampFinite(lightRecoverySeconds, 0.34f, 0f, 5f);
            heavyRecovery = ClampFinite(heavyRecoverySeconds, 0.62f, 0f, 5f);
        }

        private static float ClampFinite(float value, float fallback, float minimum, float maximum)
        {
            if (float.IsNaN(value) || float.IsInfinity(value))
                value = fallback;
            return Mathf.Clamp(value, minimum, maximum);
        }
    }
}