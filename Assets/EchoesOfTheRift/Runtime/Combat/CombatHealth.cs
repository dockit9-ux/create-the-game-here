using System;
using UnityEngine;

namespace EchoesOfTheRift.Combat
{
    [DisallowMultipleComponent]
    public sealed class CombatHealth : MonoBehaviour, IDamageable
    {
        [SerializeField, Min(1f)] private float maximumHealth = 100f;
        [SerializeField, Min(0f)] private float startingHealth = 100f;

        public event Action<float, float> HealthChanged;
        public event Action<DamageInfo> Damaged;
        public event Action<GameObject> PerfectParried;
        public event Action Died;
        public float MaximumHealth => maximumHealth;
        public float CurrentHealth { get; private set; }
        public bool IsAlive => CurrentHealth > 0f;
        public bool IsInvulnerable => Time.time < invulnerableUntil;
        public GameObject LastDamageInstigator { get; private set; }

        private float invulnerableUntil;
        private float guardDamageMultiplier = 1f;
        private float transformationDamageMultiplier = 1f;
        private float equipmentDamageMultiplier = 1f;
        private float baseMaximumHealth = 100f;
        private float equipmentHealthBonus;
        [SerializeField, Min(0.05f)] private float perfectParryWindow = 0.22f;
        private bool guarding;
        private float guardStartedAt = float.NegativeInfinity;

        private void Awake()
        {
            maximumHealth = IsFinite(maximumHealth) ? Mathf.Max(1f, maximumHealth) : 100f;
            baseMaximumHealth = maximumHealth;
            startingHealth = IsFinite(startingHealth) ? startingHealth : maximumHealth;
            perfectParryWindow = IsFinite(perfectParryWindow)
                ? Mathf.Max(0.05f, perfectParryWindow)
                : 0.22f;
            CurrentHealth = Mathf.Clamp(startingHealth, 0f, maximumHealth);
        }

        public void ReceiveDamage(DamageInfo damage)
        {
            if (!IsAlive || IsInvulnerable || damage.Amount <= 0f) return;
            if (guarding && Time.time - guardStartedAt <= perfectParryWindow)
            {
                PerfectParried?.Invoke(damage.Source);
                return;
            }

            float previous = CurrentHealth;
            float appliedDamage = damage.Amount * guardDamageMultiplier *
                transformationDamageMultiplier * equipmentDamageMultiplier;
            if (!IsFinite(appliedDamage) || appliedDamage <= 0f) return;

            LastDamageInstigator = damage.Source;
            CurrentHealth = Mathf.Max(0f, CurrentHealth - appliedDamage);
            Damaged?.Invoke(damage);
            HealthChanged?.Invoke(CurrentHealth, maximumHealth);
            if (previous > 0f && CurrentHealth <= 0f) Died?.Invoke();
        }

        public void Restore(float amount)
        {
            if (!IsFinite(amount) || amount <= 0f) return;
            if (!IsAlive) return;
            CurrentHealth = Mathf.Min(maximumHealth, CurrentHealth + amount);
            HealthChanged?.Invoke(CurrentHealth, maximumHealth);
        }

        public void SetCurrentHealth(float value)
        {
            if (!IsFinite(value)) return;

            float previous = CurrentHealth;
            CurrentHealth = Mathf.Clamp(value, 0f, maximumHealth);
            HealthChanged?.Invoke(CurrentHealth, maximumHealth);
            if (previous > 0f && CurrentHealth <= 0f) Died?.Invoke();
        }

        public void SetMaximumHealth(float value)
        {
            if (!IsFinite(value)) return;

            float ratio = maximumHealth > 0f ? CurrentHealth / maximumHealth : 1f;
            baseMaximumHealth = Mathf.Max(1f, value);
            RecalculateMaximumHealth(ratio);
        }

        public void SetEquipmentHealthBonus(float bonus)
        {
            if (!IsFinite(bonus)) return;

            float ratio = maximumHealth > 0f ? CurrentHealth / maximumHealth : 1f;
            equipmentHealthBonus = Mathf.Max(0f, bonus);
            RecalculateMaximumHealth(ratio);
        }

        public void SetEquipmentDamageMultiplier(float multiplier)
        {
            if (!IsFinite(multiplier)) return;
            equipmentDamageMultiplier = Mathf.Clamp(multiplier, 0.2f, 1f);
        }

        private void RecalculateMaximumHealth(float preservedHealthRatio)
        {
            double combinedMaximum = (double)baseMaximumHealth + equipmentHealthBonus;
            maximumHealth = (float)Math.Min(float.MaxValue, Math.Max(1d, combinedMaximum));
            CurrentHealth = Mathf.Clamp(preservedHealthRatio * maximumHealth, 0f, maximumHealth);
            HealthChanged?.Invoke(CurrentHealth, maximumHealth);
        }

        public void SetInvulnerableFor(float seconds)
        {
            if (!IsFinite(seconds) || seconds <= 0f) return;
            float safeDuration = Mathf.Min(seconds, 3600f);
            invulnerableUntil = Mathf.Max(invulnerableUntil, Time.time + safeDuration);
        }

        public void SetGuarding(bool value)
        {
            if (value && !guarding) guardStartedAt = Time.time;
            guarding = value;
            guardDamageMultiplier = value ? 0.35f : 1f;
        }

        public void SetTransformationDamageMultiplier(float multiplier)
        {
            if (!IsFinite(multiplier)) return;
            transformationDamageMultiplier = Mathf.Clamp(multiplier, 0f, 1f);
        }

        private static bool IsFinite(float value)
        {
            return !float.IsNaN(value) && !float.IsInfinity(value);
        }
    }
}