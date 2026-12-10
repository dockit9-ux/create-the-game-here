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
        [SerializeField, Min(0f)] private float lightRecovery = 0.34f;
        [SerializeField, Min(0f)] private float heavyRecovery = 0.62f;
        [SerializeField, Min(0f)] private float energyPerHit = 6f;

        public string WeaponId => weaponId;
        public WeaponCategory Category => category;
        public float LightDamage => lightDamage;
        public float HeavyDamage => heavyDamage;
        public float AttackRadius => attackRadius;
        public float AttackReach => attackReach;
        public float LightWindup => lightWindup;
        public float HeavyWindup => heavyWindup;
        public float LightRecovery => lightRecovery;
        public float HeavyRecovery => heavyRecovery;
        public float EnergyPerHit => energyPerHit;

        public void Configure(string id, WeaponCategory weaponCategory, float light, float heavy,
            float radius, float reach, float energyGain)
        {
            weaponId = id;
            category = weaponCategory;
            lightDamage = Mathf.Max(0.1f, light);
            heavyDamage = Mathf.Max(0.1f, heavy);
            attackRadius = Mathf.Max(0.2f, radius);
            attackReach = Mathf.Max(0.1f, reach);
            energyPerHit = Mathf.Max(0f, energyGain);
        }
    }
}