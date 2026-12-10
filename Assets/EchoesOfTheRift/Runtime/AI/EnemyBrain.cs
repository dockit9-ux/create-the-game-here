using UnityEngine;
using EchoesOfTheRift.Combat;
using EchoesOfTheRift.Progression;
using EchoesOfTheRift.Quests;

namespace EchoesOfTheRift.AI
{
    public enum EnemyState
    {
        Idle,
        Chasing,
        Attacking,
        Dead
    }

    [DisallowMultipleComponent]
    public sealed class EnemyBrain : MonoBehaviour
    {
        [Header("Target")]
        [SerializeField] private Transform target;
        [SerializeField, Min(0f)] private float aggroRange = 12f;
        [SerializeField, Min(0.1f)] private float disengageRange = 18f;

        [Header("Movement")]
        [SerializeField, Min(0f)] private float moveSpeed = 2.8f;
        [SerializeField, Min(0f)] private float turnSpeed = 540f;
        [SerializeField, Min(0.1f)] private float attackRange = 1.8f;

        [Header("Combat")]
        [SerializeField, Min(0f)] private float attackDamage = 9f;
        [SerializeField, Min(0.1f)] private float attackCooldown = 1.6f;
        [SerializeField, Min(0.01f)] private float thinkInterval = 0.2f;
        [SerializeField] private Transform attackOrigin;

        private CombatHealth health;
        private CombatHealth targetHealth;
        private CharacterController controller;
        private float nextThinkTime;
        private float nextAttackTime;
        private bool subscribedToDeath;
        private float staggeredUntil;

        public EnemyState State { get; private set; } = EnemyState.Idle;

        private void Awake()
        {
            health = GetComponent<CombatHealth>();
            controller = GetComponent<CharacterController>();
            if (attackOrigin == null) attackOrigin = transform;
        }

        private void OnEnable()
        {
            if (health != null)
            {
                health.Died += HandleDeath;
                subscribedToDeath = true;
            }
        }

        private void OnDisable()
        {
            if (subscribedToDeath && health != null)
                health.Died -= HandleDeath;
            subscribedToDeath = false;
        }

        private void Update()
        {
            if (State == EnemyState.Dead || (health != null && !health.IsAlive)) return;
            if (Time.time < staggeredUntil)
            {
                State = EnemyState.Idle;
                return;
            }
            if (Time.time < nextThinkTime) return;
            nextThinkTime = Time.time + Mathf.Max(0.05f, thinkInterval);

            if (target == null)
            {
                GameObject player = GameObject.FindGameObjectWithTag("Player");
                if (player != null) target = player.transform;
            }

            if (target == null)
            {
                State = EnemyState.Idle;
                return;
            }

            if (targetHealth == null) targetHealth = target.GetComponentInParent<CombatHealth>();
            if (targetHealth == null || !targetHealth.IsAlive)
            {
                State = EnemyState.Idle;
                return;
            }

            Vector3 flatToTarget = target.position - transform.position;
            flatToTarget.y = 0f;
            float distance = flatToTarget.magnitude;

            if (distance > disengageRange)
            {
                State = EnemyState.Idle;
                return;
            }

            if (distance > aggroRange && State == EnemyState.Idle) return;

            if (distance > 0.05f)
            {
                Quaternion desired = Quaternion.LookRotation(flatToTarget.normalized, Vector3.up);
                transform.rotation = Quaternion.RotateTowards(transform.rotation, desired,
                    turnSpeed * Time.deltaTime);
            }

            if (distance > attackRange)
            {
                State = EnemyState.Chasing;
                MoveTowards(flatToTarget.normalized);
                return;
            }

            State = EnemyState.Attacking;
            if (Time.time >= nextAttackTime)
            {
                nextAttackTime = Time.time + attackCooldown;
                Vector3 point = attackOrigin != null ? attackOrigin.position : transform.position;
                targetHealth.ReceiveDamage(new DamageInfo(attackDamage, point,
                    flatToTarget.normalized, gameObject));
            }
        }

        private void MoveTowards(Vector3 direction)
        {
            Vector3 velocity = direction * moveSpeed * Time.deltaTime;
            if (controller != null && controller.enabled)
                controller.Move(velocity);
            else
                transform.position += velocity;
        }

        private void HandleDeath()
        {
            if (State == EnemyState.Dead) return;
            State = EnemyState.Dead;
            GameObject instigator = health != null ? health.LastDamageInstigator : null;
            PlayerProgression playerProgression = instigator != null
                ? instigator.GetComponentInParent<PlayerProgression>() : null;
            playerProgression?.AddExperience(20);
            QuestSignalBus.Publish("combat.enemy_defeated", 1);
            enabled = false;
        }

        public void ApplyStagger(float duration)
        {
            if (State == EnemyState.Dead || duration <= 0f) return;
            staggeredUntil = Mathf.Max(staggeredUntil, Time.time + duration);
            State = EnemyState.Idle;
        }

        public void SetTarget(Transform newTarget)
        {
            target = newTarget;
            targetHealth = target != null ? target.GetComponentInParent<CombatHealth>() : null;
            State = EnemyState.Idle;
        }
    }
}