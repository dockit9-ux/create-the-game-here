using UnityEngine;

namespace EchoesOfTheRift.Combat
{
    public readonly struct DamageInfo
    {
        public readonly float Amount;
        public readonly Vector3 Point;
        public readonly Vector3 Direction;
        public readonly GameObject Source;
        public readonly bool IsCritical;

        public DamageInfo(float amount, Vector3 point, Vector3 direction, GameObject source, bool isCritical = false)
        {
            Amount = IsFinite(amount) ? Mathf.Max(0f, amount) : 0f;
            Point = IsFinite(point) ? point : Vector3.zero;
            Direction = IsFinite(direction) && direction.sqrMagnitude > 0.0001f
                ? direction.normalized
                : Vector3.zero;
            Source = source;
            IsCritical = isCritical;
        }

        private static bool IsFinite(float value)
        {
            return !float.IsNaN(value) && !float.IsInfinity(value);
        }

        private static bool IsFinite(Vector3 value)
        {
            return IsFinite(value.x) && IsFinite(value.y) && IsFinite(value.z);
        }
    }

    public interface IDamageable
    {
        bool IsAlive { get; }
        void ReceiveDamage(DamageInfo damage);
    }
}