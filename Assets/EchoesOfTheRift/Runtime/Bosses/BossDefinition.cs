using System;
using UnityEngine;

namespace EchoesOfTheRift.Bosses
{
    public enum BossAttackStyle { MeleeSweep, GroundShockwave, RiftProjectile }

    [Serializable]
    public sealed class BossAttackPatternDefinition
    {
        [SerializeField] private string attackId = "boss.attack";
        [SerializeField] private BossAttackStyle style;
        [SerializeField, Min(0f)] private float minimumRange;
        [SerializeField, Min(0.1f)] private float maximumRange = 4f;
        [SerializeField, Min(0f)] private float damage = 20f;
        [SerializeField, Min(0.2f)] private float radius = 2f;
        [SerializeField, Min(0f)] private float telegraphSeconds = 0.8f;
        [SerializeField, Min(0f)] private float recoverySeconds = 0.7f;
        [SerializeField, Min(0.1f)] private float cooldownSeconds = 3f;
        [SerializeField, Min(0.1f)] private float projectileSpeed = 10f;

        public string AttackId => attackId;
        public BossAttackStyle Style => style;
        public float MinimumRange => minimumRange;
        public float MaximumRange => maximumRange;
        public float Damage => damage;
        public float Radius => radius;
        public float TelegraphSeconds => telegraphSeconds;
        public float RecoverySeconds => recoverySeconds;
        public float CooldownSeconds => cooldownSeconds;
        public float ProjectileSpeed => projectileSpeed;

        public void Configure(string id, BossAttackStyle attackStyle, float minRange,
            float maxRange, float baseDamage, float attackRadius, float telegraph,
            float recovery, float cooldown, float projectileVelocity)
        {
            attackId = id;
            style = attackStyle;
            minimumRange = Mathf.Max(0f, minRange);
            maximumRange = Mathf.Max(minimumRange + 0.1f, maxRange);
            damage = Mathf.Max(0f, baseDamage);
            radius = Mathf.Max(0.2f, attackRadius);
            telegraphSeconds = Mathf.Max(0f, telegraph);
            recoverySeconds = Mathf.Max(0f, recovery);
            cooldownSeconds = Mathf.Max(0.1f, cooldown);
            projectileSpeed = Mathf.Max(0.1f, projectileVelocity);
        }
    }

    [CreateAssetMenu(menuName = "Echoes of the Rift/Boss/Boss Definition", fileName = "Boss_")]
    public sealed class BossDefinition : ScriptableObject
    {
        [SerializeField] private string bossId = "boss.new";
        [SerializeField] private string regionId = "VerdantReach";
        [SerializeField] private string displayNameArabic = "حارس الصدع";
        [SerializeField] private string displayNameEnglish = "Rift Guardian";
        [SerializeField, Min(100f)] private float maximumHealth = 850f;
        [SerializeField, Min(0f)] private float moveSpeed = 2.4f;
        [SerializeField, Min(0.1f)] private float attackRange = 2.8f;
        [SerializeField, Min(1)] private int experienceReward = 250;
        [SerializeField, Range(0.1f, 0.9f)] private float secondPhaseThreshold = 0.65f;
        [SerializeField, Range(0.05f, 0.8f)] private float finalPhaseThreshold = 0.30f;
        [SerializeField] private BossAttackPatternDefinition[] attacks;

        public string BossId => bossId;
        public string RegionId => regionId;
        public string DisplayNameArabic => displayNameArabic;
        public string DisplayNameEnglish => displayNameEnglish;
        public float MaximumHealth => maximumHealth;
        public float MoveSpeed => moveSpeed;
        public float AttackRange => attackRange;
        public int ExperienceReward => experienceReward;
        public float SecondPhaseThreshold => secondPhaseThreshold;
        public float FinalPhaseThreshold => finalPhaseThreshold;
        public BossAttackPatternDefinition[] Attacks => attacks;

        public void Configure(string id, string region, string arabicName, string englishName,
            float health, float speed, float range, int experience,
            float phaseTwo, float phaseThree, BossAttackPatternDefinition[] patterns)
        {
            bossId = id;
            regionId = region;
            displayNameArabic = arabicName;
            displayNameEnglish = englishName;
            maximumHealth = Mathf.Max(100f, health);
            moveSpeed = Mathf.Max(0f, speed);
            attackRange = Mathf.Max(0.1f, range);
            experienceReward = Mathf.Max(1, experience);
            secondPhaseThreshold = Mathf.Clamp(phaseTwo, 0.1f, 0.9f);
            finalPhaseThreshold = Mathf.Clamp(phaseThree, 0.05f, secondPhaseThreshold - 0.05f);
            attacks = patterns ?? Array.Empty<BossAttackPatternDefinition>();
        }
    }

    public static class BossPatternFactory
    {
        public static BossAttackPatternDefinition Create(string id, BossAttackStyle style,
            float minRange, float maxRange, float damage, float radius,
            float telegraph, float recovery, float cooldown, float projectileSpeed)
        {
            var pattern = new BossAttackPatternDefinition();
            pattern.Configure(id, style, minRange, maxRange, damage, radius,
                telegraph, recovery, cooldown, projectileSpeed);
            return pattern;
        }
    }
}