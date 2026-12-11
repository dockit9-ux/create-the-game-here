using System;
using UnityEngine;

namespace EchoesOfTheRift.Combat
{
    /// <summary>
    /// Shared stamina pool for sprinting, jumping, dodging, heavy attacks and guarding.
    /// Regeneration is delayed after the last successful spend to make combat pacing readable.
    /// </summary>
    [DisallowMultipleComponent]
    public sealed class StaminaResource : MonoBehaviour
    {
        [SerializeField, Min(1f)] private float maximumStamina = 100f;
        [SerializeField, Min(0f)] private float startingStamina = 100f;
        [SerializeField, Min(0f)] private float regenerationPerSecond = 24f;
        [SerializeField, Min(0f)] private float regenerationDelaySeconds = 0.85f;

        public event Action<float, float> ValueChanged;
        public float Maximum => maximumStamina;
        public float Current { get; private set; }
        public float Normalized => maximumStamina > 0f ? Current / maximumStamina : 0f;
        public bool CanSpend(float amount) =>
            IsFinite(amount) && amount >= 0f && Current + 0.0001f >= amount;
        public bool IsExhausted => Current <= 0.0001f;

        private float lastSpendTime = float.NegativeInfinity;

        private void Awake()
        {
            maximumStamina = IsFinite(maximumStamina) ? Mathf.Max(1f, maximumStamina) : 100f;
            startingStamina = IsFinite(startingStamina) ? startingStamina : maximumStamina;
            regenerationPerSecond = IsFinite(regenerationPerSecond)
                ? Mathf.Max(0f, regenerationPerSecond)
                : 0f;
            regenerationDelaySeconds = IsFinite(regenerationDelaySeconds)
                ? Mathf.Max(0f, regenerationDelaySeconds)
                : 0.85f;
            Current = Mathf.Clamp(startingStamina, 0f, maximumStamina);
        }

        private void Update()
        {
            if (Current >= maximumStamina || regenerationPerSecond <= 0f ||
                Time.time - lastSpendTime < regenerationDelaySeconds)
                return;

            float deltaTime = Time.deltaTime;
            if (!IsFinite(deltaTime) || deltaTime <= 0f) return;

            float previous = Current;
            Current = Mathf.Min(maximumStamina, Current + regenerationPerSecond * deltaTime);
            if (!Mathf.Approximately(previous, Current))
                ValueChanged?.Invoke(Current, maximumStamina);
        }

        public bool TrySpend(float amount)
        {
            if (!CanSpend(amount)) return false;
            if (amount <= 0f) return true;

            Current = Mathf.Max(0f, Current - amount);
            lastSpendTime = Time.time;
            ValueChanged?.Invoke(Current, maximumStamina);
            return true;
        }

        public void Restore(float amount)
        {
            if (!IsFinite(amount) || amount <= 0f) return;
            float previous = Current;
            Current = Mathf.Min(maximumStamina, Current + amount);
            if (!Mathf.Approximately(previous, Current))
                ValueChanged?.Invoke(Current, maximumStamina);
        }

        public void SetCurrent(float value)
        {
            if (!IsFinite(value)) return;
            Current = Mathf.Clamp(value, 0f, maximumStamina);
            lastSpendTime = Time.time;
            ValueChanged?.Invoke(Current, maximumStamina);
        }

        public void SetMaximum(float value)
        {
            if (!IsFinite(value)) return;

            float ratio = maximumStamina > 0f ? Current / maximumStamina : 1f;
            maximumStamina = Mathf.Max(1f, value);
            Current = Mathf.Clamp(ratio * maximumStamina, 0f, maximumStamina);
            ValueChanged?.Invoke(Current, maximumStamina);
        }

        private static bool IsFinite(float value)
        {
            return !float.IsNaN(value) && !float.IsInfinity(value);
        }
    }
}