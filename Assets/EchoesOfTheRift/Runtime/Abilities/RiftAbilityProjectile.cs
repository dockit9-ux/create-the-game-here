using System.Collections.Generic;
using UnityEngine;
using EchoesOfTheRift.Combat;
using EchoesOfTheRift.Pooling;

namespace EchoesOfTheRift.Abilities
{
    /// <summary>Lightweight scripted projectile; no per-frame Rigidbody simulation.</summary>
    [DisallowMultipleComponent]
    public sealed class RiftAbilityProjectile : MonoBehaviour
    {
        [SerializeField, Min(0.01f)] private float collisionRadius = 0.16f;

        private readonly HashSet<CombatHealth> hitTargets = new HashSet<CombatHealth>();
        private float prefabCollisionRadius;
        private CombatHealth ownerHealth;
        private GameObject owner;
        private Vector3 direction;
        private LayerMask targetLayers;
        private float speed;
        private float damage;
        private float knockback;
        private float remainingLife;
        private int remainingPierces;
        private Vector3 velocity;
        private float gravityAcceleration;
        private EnergyResource hitRewardResource;
        private float energyRewardOnHit;
        private bool initialized;

        private void Awake()
        {
            prefabCollisionRadius = collisionRadius;
        }

        private void OnDisable()
        {
            initialized = false;
            hitTargets.Clear();
            ownerHealth = null;
            owner = null;
            hitRewardResource = null;
            energyRewardOnHit = 0f;
            remainingPierces = 0;
        }

        public void Initialize(GameObject source, CombatHealth sourceHealth, Vector3 travelDirection,
            float travelSpeed, float damageAmount, float impactForce, float lifetime,
            int pierceCount, LayerMask layers, EnergyResource rewardResource = null,
            float energyReward = 0f, float collisionRadiusOverride = 0f,
            float gravity = 0f)
        {
            hitTargets.Clear();
            collisionRadius = prefabCollisionRadius;
            owner = source;
            ownerHealth = sourceHealth;
            direction = travelDirection.sqrMagnitude > 0.001f
                ? travelDirection.normalized : transform.forward;
            speed = Mathf.Max(0.1f, travelSpeed);
            velocity = direction * speed;
            gravityAcceleration = Mathf.Max(0f, gravity);
            damage = Mathf.Max(0f, damageAmount);
            knockback = Mathf.Max(0f, impactForce);
            remainingLife = Mathf.Max(0.1f, lifetime);
            remainingPierces = Mathf.Max(0, pierceCount);
            targetLayers = layers;
            hitRewardResource = rewardResource;
            energyRewardOnHit = Mathf.Max(0f, energyReward);
            if (collisionRadiusOverride > 0f)
                collisionRadius = Mathf.Max(0.01f, collisionRadiusOverride);
            initialized = true;
            transform.forward = direction;
        }

        private void Update()
        {
            if (!initialized) return;

            float deltaTime = Time.deltaTime;
            Vector3 nextVelocity = velocity + Vector3.down * gravityAcceleration * deltaTime;
            // Sweep the curved flight using its frame-average velocity to avoid tunnelling.
            Vector3 displacement = (velocity + nextVelocity) * (0.5f * deltaTime);
            float step = displacement.magnitude;
            Vector3 travelDirection = step > 0.0001f ? displacement / step : direction;

            if (step > 0.0001f && Physics.SphereCast(transform.position, collisionRadius,
                    travelDirection, out RaycastHit hit, step, targetLayers,
                    QueryTriggerInteraction.Ignore))
            {
                CombatHealth target = hit.collider.GetComponentInParent<CombatHealth>();
                if (target == null || target == ownerHealth)
                {
                    RuntimeObjectPool.Release(gameObject);
                    return;
                }

                if (!target.IsAlive || hitTargets.Contains(target))
                {
                    transform.position += displacement;
                }
                else
                {
                    hitTargets.Add(target);
                    target.ReceiveDamage(new DamageInfo(
                        damage, hit.point, travelDirection * knockback, owner));
                    if (energyRewardOnHit > 0f)
                        hitRewardResource?.Restore(energyRewardOnHit);

                    if (remainingPierces <= 0)
                    {
                        RuntimeObjectPool.Release(gameObject);
                        return;
                    }
                    remainingPierces--;
                    transform.position = hit.point + travelDirection * (collisionRadius + 0.04f);
                }
            }
            else
            {
                transform.position += displacement;
            }

            velocity = nextVelocity;
            if (velocity.sqrMagnitude > 0.0001f)
            {
                direction = velocity.normalized;
                transform.forward = direction;
            }

            transform.Rotate(Vector3.forward, 300f * deltaTime, Space.Self);
            remainingLife -= deltaTime;
            if (remainingLife <= 0f) RuntimeObjectPool.Release(gameObject);
        }
    }
}