using UnityEngine;

namespace EchoesOfTheRift.Abilities
{
    [CreateAssetMenu(menuName = "Echoes of the Rift/Abilities/Ability", fileName = "Ability_")]
    public sealed class AbilityDefinition : ScriptableObject
    {
        [SerializeField] private string abilityId = "ability.rift_blast";
        [SerializeField] private string displayNameArabic = "انفجار الصدع";
        [SerializeField, Min(0f)] private float energyCost = 24f;
        [SerializeField, Min(0.1f)] private float cooldownSeconds = 5f;
        [SerializeField, Min(0.1f)] private float forwardOffset = 2.4f;
        [SerializeField, Min(0.1f)] private float radius = 2.2f;
        [SerializeField, Min(0f)] private float damage = 35f;
        [SerializeField, Min(0.1f)] private float effectLifetime = 3f;
        [SerializeField] private GameObject effectPrefab;
        [SerializeField] private AudioClip castAudio;

        public string AbilityId => abilityId;
        public string DisplayNameArabic => displayNameArabic;
        public float EnergyCost => energyCost;
        public float CooldownSeconds => cooldownSeconds;
        public float ForwardOffset => forwardOffset;
        public float Radius => radius;
        public float Damage => damage;
        public float EffectLifetime => effectLifetime;
        public GameObject EffectPrefab => effectPrefab;
        public AudioClip CastAudio => castAudio;

        public void Configure(string id, string arabicName, float cost, float cooldown,
            float offset, float areaRadius, float baseDamage)
        {
            abilityId = id;
            displayNameArabic = arabicName;
            energyCost = Mathf.Max(0f, cost);
            cooldownSeconds = Mathf.Max(0.1f, cooldown);
            forwardOffset = Mathf.Max(0.1f, offset);
            radius = Mathf.Max(0.1f, areaRadius);
            damage = Mathf.Max(0f, baseDamage);
        }
    }
}
