using System.Collections.Generic;
using UnityEngine;
using EchoesOfTheRift.Combat;

namespace EchoesOfTheRift.World
{
    [DisallowMultipleComponent]
    [RequireComponent(typeof(Collider))]
    public sealed class EnvironmentalHazard : MonoBehaviour
    {
        [SerializeField, Min(0f)] private float damagePerTick = 8f;
        [SerializeField, Min(0.1f)] private float damageInterval = 0.75f;
        private readonly Dictionary<CombatHealth, float> nextDamageTimes =
            new Dictionary<CombatHealth, float>();

        public void Configure(float damage, float interval)
        {
            damagePerTick = Mathf.Max(0f, damage);
            damageInterval = Mathf.Max(0.1f, interval);
            Collider trigger = GetComponent<Collider>();
            if (trigger != null) trigger.isTrigger = true;
        }

        private void Reset()
        {
            Collider trigger = GetComponent<Collider>();
            if (trigger != null) trigger.isTrigger = true;
        }

        private void OnTriggerStay(Collider other)
        {
            CombatHealth health = other.GetComponentInParent<CombatHealth>();
            if (health == null || !health.IsAlive || !health.CompareTag("Player")) return;
            if (nextDamageTimes.TryGetValue(health, out float nextDamageTime) &&
                Time.time < nextDamageTime) return;

            Vector3 direction = health.transform.position - transform.position;
            direction.y = 0f;
            health.ReceiveDamage(new DamageInfo(damagePerTick, transform.position, direction, gameObject));
            nextDamageTimes[health] = Time.time + damageInterval;
        }

        private void OnTriggerExit(Collider other)
        {
            CombatHealth health = other.GetComponentInParent<CombatHealth>();
            if (health != null) nextDamageTimes.Remove(health);
        }

        private void OnDisable() => nextDamageTimes.Clear();
    }
}