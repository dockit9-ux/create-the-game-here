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
        private static readonly Color DefaultAuraColor = new Color(0.15f, 0.9f, 0.7f, 1f);

        [SerializeField] private TransformationForm form;
        [SerializeField] private string formId = "form.rift_awakening";
        [SerializeField] private string unlockBossId = string.Empty;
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
        public string UnlockBossId => unlockBossId ?? string.Empty;
        public string DisplayNameArabic => displayNameArabic;
        public string DisplayNameEnglish => displayNameEnglish;
        public string DisplayName => GameLocale.Text(displayNameArabic, displayNameEnglish);
        public float DurationSeconds => ClampFinite(durationSeconds, 25f, 1f, 600f);
        public float EnergyCost => ClampFinite(energyCost, 35f, 0f, 1000f);
        public float CooldownSeconds => ClampFinite(cooldownSeconds, 8f, 0f, 600f);
        public float DamageMultiplier => ClampFinite(damageMultiplier, 1f, 1f, 10f);
        public float MovementMultiplier => ClampFinite(movementMultiplier, 1f, 1f, 5f);
        public float DamageTakenMultiplier => ClampFinite(damageTakenMultiplier, 1f, 0f, 1f);
        public Color AuraColor => SanitizeAuraColor(auraColor);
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

        public void SetUnlockBossId(string bossId)
        {
            unlockBossId = string.IsNullOrWhiteSpace(bossId) ? string.Empty : bossId.Trim();
        }

        public void Configure(TransformationForm transformation, string id, string arabicName,
            float duration, float cost, float damage, float movement, float defense, Color aura)
        {
            form = transformation;
            formId = id;
            displayNameArabic = arabicName;
            durationSeconds = ClampFinite(duration, 25f, 1f, 600f);
            energyCost = ClampFinite(cost, 35f, 0f, 1000f);
            damageMultiplier = ClampFinite(damage, 1f, 1f, 10f);
            movementMultiplier = ClampFinite(movement, 1f, 1f, 5f);
            damageTakenMultiplier = ClampFinite(defense, 1f, 0f, 1f);
            auraColor = SanitizeAuraColor(aura);
        }

        private void OnValidate()
        {
            durationSeconds = DurationSeconds;
            energyCost = EnergyCost;
            cooldownSeconds = CooldownSeconds;
            damageMultiplier = DamageMultiplier;
            movementMultiplier = MovementMultiplier;
            damageTakenMultiplier = DamageTakenMultiplier;
            auraColor = AuraColor;
        }

        private static float ClampFinite(float value, float fallback, float minimum, float maximum)
        {
            if (float.IsNaN(value) || float.IsInfinity(value))
                value = fallback;
            return Mathf.Clamp(value, minimum, maximum);
        }

        private static Color SanitizeAuraColor(Color value)
        {
            return new Color(
                ClampFinite(value.r, DefaultAuraColor.r, 0f, 1f),
                ClampFinite(value.g, DefaultAuraColor.g, 0f, 1f),
                ClampFinite(value.b, DefaultAuraColor.b, 0f, 1f),
                ClampFinite(value.a, DefaultAuraColor.a, 0f, 1f));
        }
    }
}