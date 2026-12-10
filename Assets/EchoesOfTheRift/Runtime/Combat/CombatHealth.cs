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
        public event Action Died;

        public float MaximumHealth => maximumHealth;
        public float CurrentHealth { get; private set; }
        public bool IsAlive => CurrentHealth > 0f;
        public bool IsInvulnerable => Time.time < invulnerableUntil;

        private float invulnerableUntil;
        private float guardDamageMultiplier = 1f;
        private float transformationDamageMultiplier = 1f;

        private void Awake()
        {
            maximumHealth = Mathf.Max(1f, maximumHealth);
            CurrentHealth = Mathf.Clamp(startingHealth, 0f, maximumHealth);
        }

        public void ReceiveDamage(DamageInfo damage)
        {
            if (!IsAlive || IsInvulnerable || damage.Amount <= 0f) return;

            float previous = CurrentHealth;
            float reduction = guardDamageMultiplier * transformationDamageMultiplier;
            CurrentHealth = Mathf.Max(0f, CurrentHealth - damage.Amount * reduction);
            Damaged?.Invoke(damage);
            HealthChanged?.Invoke(CurrentHealth, maximumHealth);

            if (previous > 0f && CurrentHealth <= 0f)
                Died?.Invoke();
        }

        public void Restore(float amount)
        {
            if (!IsAlive || amount <= 0f) return;
            CurrentHealth = Mathf.Min(maximumHealth, CurrentHealth + amount);
            HealthChanged?.Invoke(CurrentHealth, maximumHealth);
        }

        public void SetCurrentHealth(float value)
        {
            float previous = CurrentHealth;
            CurrentHealth = Mathf.Clamp(value, 0f, maximumHealth);
            HealthChanged?.Invoke(CurrentHealth, maximumHealth);
            if (previous > 0f && CurrentHealth <= 0f) Died?.Invoke();
        }

        public void SetInvulnerableFor(float seconds)
        {
            if (seconds > 0f)
                invulnerableUntil = Mathf.Max(invulnerableUntil, Time.time + seconds);
        }

        public void SetGuarding(bool guarding)
        {
            guardDamageMultiplier = guarding ? 0.35f : 1f;
        }

        public void SetTransformationDamageMultiplier(float multiplier)
        {
            transformationDamageMultiplier = Mathf.Clamp(multiplier, 0f, 1f);
        }
    }
}