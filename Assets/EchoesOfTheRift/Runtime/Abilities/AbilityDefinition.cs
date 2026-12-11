using UnityEngine;
using EchoesOfTheRift.Localization;

namespace EchoesOfTheRift.Abilities
{
    public enum AbilityBehavior
    {
        ForwardBlast,
        Projectile,
        DashStrike,
        WeaponEnhancement,
        GroundShockwave,
        RadialBurst,
        PiercingProjectile,
        DelayedImpact
    }

    [CreateAssetMenu(menuName = "Echoes of the Rift/Abilities/Ability", fileName = "Ability_")]
    public sealed class AbilityDefinition : ScriptableObject
    {
        [SerializeField] private string abilityId = "ability.rift_blast";
        [SerializeField] private string displayNameArabic = "انفجار الصدع";
        [SerializeField] private string displayNameEnglish = "Rift Blast";
        [SerializeField] private AbilityBehavior behavior = AbilityBehavior.ForwardBlast;
        [SerializeField, Min(0f)] private float energyCost = 24f;
        [SerializeField, Min(0.1f)] private float cooldownSeconds = 5f;
        [SerializeField, Min(0f)] private float forwardOffset = 2.4f;
        [SerializeField, Min(0.1f)] private float radius = 2.2f;
        [SerializeField, Min(0f)] private float damage = 35f;
        [SerializeField, Min(0f)] private float knockback = 3f;
        [SerializeField, Min(0.1f)] private float effectLifetime = 3f;
        [SerializeField, Min(0.1f)] private float projectileSpeed = 14f;
        [SerializeField, Min(0f)] private float dashDistance = 5f;
        [SerializeField, Min(1f)] private float weaponDamageMultiplier = 1.5f;
        [SerializeField, Min(0f)] private float buffDuration = 8f;
        [SerializeField, Min(0f)] private float impactDelay = 1f;
        [SerializeField, Range(0, 8)] private int pierceCount;
        [SerializeField] private Color effectColor = new Color(0.1f, 0.8f, 1f, 1f);
        [SerializeField] private GameObject effectPrefab;
        [SerializeField] private AudioClip castAudio;

        public string AbilityId => abilityId;
        public string DisplayNameArabic => displayNameArabic;
        public string DisplayNameEnglish => displayNameEnglish;
        public string DisplayName => GameLocale.Text(displayNameArabic, displayNameEnglish);
        public AbilityBehavior Behavior => behavior;
        public float EnergyCost => energyCost;
        public float CooldownSeconds => cooldownSeconds;
        public float ForwardOffset => forwardOffset;
        public float Radius => radius;
        public float Damage => damage;
        public float Knockback => knockback;
        public float EffectLifetime => effectLifetime;
        public float ProjectileSpeed => projectileSpeed;
        public float DashDistance => dashDistance;
        public float WeaponDamageMultiplier => weaponDamageMultiplier;
        public float BuffDuration => buffDuration;
        public float ImpactDelay => impactDelay;
        public int PierceCount => pierceCount;
        public Color EffectColor => effectColor;
        public GameObject EffectPrefab => effectPrefab;
        public AudioClip CastAudio => castAudio;

        public void Configure(string id, string arabicName, float cost, float cooldown,
            float offset, float areaRadius, float baseDamage)
        {
            abilityId = id;
            displayNameArabic = arabicName;
            energyCost = Mathf.Max(0f, cost);
            cooldownSeconds = Mathf.Max(0.1f, cooldown);
            forwardOffset = Mathf.Max(0f, offset);
            radius = Mathf.Max(0.1f, areaRadius);
            damage = Mathf.Max(0f, baseDamage);
        }

        public void SetEnglishName(string englishName)
        {
            displayNameEnglish = string.IsNullOrWhiteSpace(englishName) ? displayNameArabic : englishName.Trim();
        }

        public void ConfigureBehavior(AbilityBehavior abilityBehavior, float speed,
            float dash, float force, float damageMultiplier, float duration,
            float delay, int piercing, Color tint)
        {
            behavior = abilityBehavior;
            projectileSpeed = Mathf.Max(0.1f, speed);
            dashDistance = Mathf.Max(0f, dash);
            knockback = Mathf.Max(0f, force);
            weaponDamageMultiplier = Mathf.Max(1f, damageMultiplier);
            buffDuration = Mathf.Max(0f, duration);
            impactDelay = Mathf.Max(0f, delay);
            pierceCount = Mathf.Clamp(piercing, 0, 8);
            effectColor = tint;
        }
    }
}