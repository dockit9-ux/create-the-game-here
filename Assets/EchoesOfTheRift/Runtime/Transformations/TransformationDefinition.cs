using UnityEngine;
using EchoesOfTheRift.Abilities;
using EchoesOfTheRift.Localization;

namespace EchoesOfTheRift.Transformations
{
    public enum TransformationForm
    {
        RiftAwakening,
        WildheartAscension,
        AstralAscendant,
        RiftSovereign
    }

    [CreateAssetMenu(menuName = "Echoes of the Rift/Transformations/Form Definition",
        fileName = "Transformation_")]
    public sealed class TransformationDefinition : ScriptableObject
    {
        [SerializeField] private TransformationForm form;
        [SerializeField] private string formId = "form.rift_awakening";
        [SerializeField] private string displayNameArabic = "يقظة الصدع";
        [SerializeField] private string displayNameEnglish = "Rift Awakening";
        [SerializeField, Min(1f)] private float durationSeconds = 25f;
        [SerializeField, Min(0f)] private float energyCost = 35f;
        [SerializeField, Min(0f)] private float cooldownSeconds = 8f;
        [SerializeField, Min(1f)] private float damageMultiplier = 1.3f;
        [SerializeField, Min(1f)] private float movementMultiplier = 1.12f;
        [SerializeField, Range(0f, 1f)] private float damageTakenMultiplier = 0.8f;
        [SerializeField] private Color auraColor = new Color(0.15f, 0.9f, 0.7f, 1f);
        [SerializeField] private AbilityDefinition uniqueAbility;
        [Header("Transformation presentation")]
        [SerializeField] private ParticleSystem transitionEffectPrefab;
        [SerializeField] private AudioClip activationAudio;
        [SerializeField] private AudioClip deactivationAudio;

        public TransformationForm Form => form;
        public string FormId => formId;
        public string DisplayNameArabic => displayNameArabic;
        public string DisplayNameEnglish => displayNameEnglish;
        public string DisplayName => GameLocale.Text(displayNameArabic, displayNameEnglish);
        public float DurationSeconds => durationSeconds;
        public float EnergyCost => energyCost;
        public float CooldownSeconds => cooldownSeconds;
        public float DamageMultiplier => damageMultiplier;
        public float MovementMultiplier => movementMultiplier;
        public float DamageTakenMultiplier => damageTakenMultiplier;
        public Color AuraColor => auraColor;
        public AbilityDefinition UniqueAbility => uniqueAbility;
        public ParticleSystem TransitionEffectPrefab => transitionEffectPrefab;
        public AudioClip ActivationAudio => activationAudio;
        public AudioClip DeactivationAudio => deactivationAudio;

        public void SetEnglishName(string englishName)
        {
            displayNameEnglish = string.IsNullOrWhiteSpace(englishName) ? displayNameArabic : englishName.Trim();
        }

        public void SetUniqueAbility(AbilityDefinition ability)
        {
            uniqueAbility = ability;
        }

        public void Configure(TransformationForm transformation, string id, string arabicName,
            float duration, float cost, float damage, float movement, float defense, Color aura)
        {
            form = transformation;
            formId = id;
            displayNameArabic = arabicName;
            durationSeconds = Mathf.Max(1f, duration);
            energyCost = Mathf.Max(0f, cost);
            damageMultiplier = Mathf.Max(1f, damage);
            movementMultiplier = Mathf.Max(1f, movement);
            damageTakenMultiplier = Mathf.Clamp01(defense);
            auraColor = aura;
        }
    }
}