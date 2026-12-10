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
            Amount = Mathf.Max(0f, amount);
            Point = point;
            Direction = direction.sqrMagnitude > 0.0001f ? direction.normalized : Vector3.zero;
            Source = source;
            IsCritical = isCritical;
        }
    }

    public interface IDamageable
    {
        bool IsAlive { get; }
        void ReceiveDamage(DamageInfo damage);
    }
}