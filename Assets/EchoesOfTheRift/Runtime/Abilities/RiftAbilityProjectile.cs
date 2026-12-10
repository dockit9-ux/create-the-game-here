using System.Collections.Generic;
using UnityEngine;
using EchoesOfTheRift.Combat;

namespace EchoesOfTheRift.Abilities
{
    /// <summary>Lightweight scripted projectile; no per-frame Rigidbody simulation.</summary>
    [DisallowMultipleComponent]
    public sealed class RiftAbilityProjectile : MonoBehaviour
    {
        [SerializeField, Min(0.01f)] private float collisionRadius = 0.16f;

        private readonly HashSet<CombatHealth> hitTargets = new HashSet<CombatHealth>();
        private CombatHealth ownerHealth;
        private GameObject owner;
        private Vector3 direction;
        private LayerMask targetLayers;
        private float speed;
        private float damage;
        private float knockback;
        private float remainingLife;
        private int remainingPierces;
        private EnergyResource hitRewardResource;
        private float energyRewardOnHit;
        private bool initialized;

        public void Initialize(GameObject source, CombatHealth sourceHealth, Vector3 travelDirection,
            float travelSpeed, float damageAmount, float impactForce, float lifetime,
            int pierceCount, LayerMask layers, EnergyResource rewardResource = null,
            float energyReward = 0f, float collisionRadiusOverride = 0f)
        {
            owner = source;
            ownerHealth = sourceHealth;
            direction = travelDirection.sqrMagnitude > 0.001f
                ? travelDirection.normalized : transform.forward;
            speed = Mathf.Max(0.1f, travelSpeed);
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

            float step = speed * Time.deltaTime;
            if (Physics.SphereCast(transform.position, collisionRadius, direction,
                    out RaycastHit hit, step, targetLayers, QueryTriggerInteraction.Ignore))
            {
                CombatHealth target = hit.collider.GetComponentInParent<CombatHealth>();
                if (target == null || target == ownerHealth)
                {
                    Destroy(gameObject);
                    return;
                }

                if (!target.IsAlive || hitTargets.Contains(target))
                {
                    transform.position += direction * step;
                }
                else
                {
                    hitTargets.Add(target);
                    target.ReceiveDamage(new DamageInfo(
                        damage, hit.point, direction * knockback, owner));
                    if (energyRewardOnHit > 0f)
                        hitRewardResource?.Restore(energyRewardOnHit);

                    if (remainingPierces <= 0)
                    {
                        Destroy(gameObject);
                        return;
                    }
                    remainingPierces--;
                    transform.position = hit.point + direction * (collisionRadius + 0.04f);
                }
            }
            else
            {
                transform.position += direction * step;
            }

            transform.Rotate(Vector3.forward, 300f * Time.deltaTime, Space.Self);
            remainingLife -= Time.deltaTime;
            if (remainingLife <= 0f) Destroy(gameObject);
        }
    }
}