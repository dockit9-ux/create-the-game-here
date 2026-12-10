using System;
using UnityEngine;

namespace EchoesOfTheRift.Combat
{
    [DisallowMultipleComponent]
    public sealed class EnergyResource : MonoBehaviour
    {
        [SerializeField, Min(1f)] private float maximumEnergy = 100f;
        [SerializeField, Min(0f)] private float startingEnergy = 25f;

        public event Action<float, float> ValueChanged;
        public float Maximum => maximumEnergy;
        public float Current { get; private set; }

        private void Awake()
        {
            maximumEnergy = Mathf.Max(1f, maximumEnergy);
            Current = Mathf.Clamp(startingEnergy, 0f, maximumEnergy);
        }

        public bool TrySpend(float amount)
        {
            if (amount < 0f || Current + 0.0001f < amount) return false;
            Current = Mathf.Max(0f, Current - amount);
            ValueChanged?.Invoke(Current, maximumEnergy);
            return true;
        }

        public void Restore(float amount)
        {
            if (amount <= 0f) return;
            Current = Mathf.Min(maximumEnergy, Current + amount);
            ValueChanged?.Invoke(Current, maximumEnergy);
        }

        public void SetCurrent(float value)
        {
            Current = Mathf.Clamp(value, 0f, maximumEnergy);
            ValueChanged?.Invoke(Current, maximumEnergy);
        }

        public void SetMaximum(float value)
        {
            float ratio = maximumEnergy > 0f ? Current / maximumEnergy : 1f;
            maximumEnergy = Mathf.Max(1f, value);
            Current = Mathf.Clamp(ratio * maximumEnergy, 0f, maximumEnergy);
            ValueChanged?.Invoke(Current, maximumEnergy);
        }
    }
}