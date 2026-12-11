using UnityEngine;
using EchoesOfTheRift.Combat;
using EchoesOfTheRift.Pooling;

namespace EchoesOfTheRift.Bosses
{
    [DisallowMultipleComponent]
    public sealed class BossRiftProjectile : MonoBehaviour
    {
        [SerializeField, Min(0.01f)] private float collisionRadius = 0.22f;
        private GameObject source;
        private Vector3 direction;
        private float speed;
        private float damage;
        private float lifetime;
        private bool initialized;

        private void OnDisable()
        {
            initialized = false;
            source = null;
            direction = Vector3.zero;
            speed = 0f;
            damage = 0f;
            lifetime = 0f;
        }

        public void Configure(GameObject owner, Vector3 forward, float velocity,
            float damageAmount, float lifeSeconds)
        {
            source = owner;
            direction = forward.sqrMagnitude > 0.001f ? forward.normalized : Vector3.forward;
            speed = Mathf.Max(0.1f, velocity);
            damage = Mathf.Max(0f, damageAmount);
            lifetime = Mathf.Max(0.1f, lifeSeconds);
            initialized = true;
            transform.forward = direction;
        }

        private void Update()
        {
            if (!initialized) return;
            float step = speed * Time.deltaTime;
            if (Physics.SphereCast(transform.position, collisionRadius, direction,
                out RaycastHit hit, step, Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore))
            {
                CombatHealth target = hit.collider.GetComponentInParent<CombatHealth>();
                if (target != null && source != null && target.gameObject != source)
                    target.ReceiveDamage(new DamageInfo(damage, hit.point, direction, source));
                RuntimeObjectPool.Release(gameObject);
                return;
            }
            transform.position += direction * step;
            lifetime -= Time.deltaTime;
            if (lifetime <= 0f) RuntimeObjectPool.Release(gameObject);
        }
    }
}