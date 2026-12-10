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
        [SerializeField] private float gravity = -24f;

        [Header("Combat")]
        [SerializeField, Min(0f)] private float attackDamage = 9f;
        [SerializeField, Min(0.1f)] private float attackCooldown = 1.6f;
        [SerializeField, Min(0.01f)] private float thinkInterval = 0.2f;
        [SerializeField, Min(0f)] private float mediumThinkDistance = 24f;
        [SerializeField, Min(0f)] private float farThinkDistance = 45f;
        [SerializeField, Min(0.05f)] private float mediumThinkInterval = 0.4f;
        [SerializeField, Min(0.05f)] private float farThinkInterval = 0.8f;
        [SerializeField, Min(0.1f)] private float lostTargetRetryInterval = 1f;
        [SerializeField] private Transform attackOrigin;

        private CombatHealth health;
        private CombatHealth targetHealth;
        private CharacterController controller;
        private float nextThinkTime;
        private float nextAttackTime;
        private bool subscribedToDeath;
        private float staggeredUntil;
        private float verticalVelocity;
        private Vector3 desiredMoveDirection;
        private Vector3 desiredFacingDirection;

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
            nextThinkTime = 0f;
        }

        private void OnDisable()
        {
            if (subscribedToDeath && health != null)
                health.Died -= HandleDeath;
            subscribedToDeath = false;
            desiredMoveDirection = Vector3.zero;
        }

        private void Update()
        {
            if (State == EnemyState.Dead || (health != null && !health.IsAlive)) return;

            if (Time.time < staggeredUntil)
            {
                State = EnemyState.Idle;
                desiredMoveDirection = Vector3.zero;
                ApplyMovement();
                return;
            }

            // Expensive target/state decisions are throttled. Movement and facing
            // are deliberately updated every frame so thinkInterval cannot reduce
            // the configured movement speed or make pursuit visibly stutter.
            if (Time.time >= nextThinkTime)
                Think();

            if (desiredFacingDirection.sqrMagnitude > 0.0001f)
            {
                Quaternion desired = Quaternion.LookRotation(desiredFacingDirection, Vector3.up);
                transform.rotation = Quaternion.RotateTowards(transform.rotation, desired,
                    turnSpeed * Time.deltaTime);
            }

            ApplyMovement();
        }

        private void Think()
        {
            float nearInterval = Mathf.Max(0.05f, thinkInterval);
            nextThinkTime = Time.time + nearInterval;

            if (target == null)
            {
                GameObject player = GameObject.FindGameObjectWithTag("Player");
                if (player != null) target = player.transform;
            }

            if (target == null)
            {
                nextThinkTime = Time.time + Mathf.Max(nearInterval, lostTargetRetryInterval);
                StopPursuit();
                return;
            }

            if (targetHealth == null)
                targetHealth = target.GetComponentInParent<CombatHealth>();

            if (targetHealth == null || !targetHealth.IsAlive)
            {
                targetHealth = null;
                nextThinkTime = Time.time + Mathf.Max(nearInterval, lostTargetRetryInterval);
                StopPursuit();
                return;
            }

            Vector3 flatToTarget = target.position - transform.position;
            flatToTarget.y = 0f;
            float distanceSquared = flatToTarget.sqrMagnitude;
            nextThinkTime = Time.time + GetThinkInterval(distanceSquared);
            float disengageRangeSquared = disengageRange * disengageRange;
            float aggroRangeSquared = aggroRange * aggroRange;
            float attackRangeSquared = attackRange * attackRange;

            if (distanceSquared > disengageRangeSquared)
            {
                StopPursuit();
                return;
            }

            if (distanceSquared > aggroRangeSquared && State == EnemyState.Idle)
            {
                desiredMoveDirection = Vector3.zero;
                desiredFacingDirection = Vector3.zero;
                return;
            }

            if (distanceSquared > 0.0025f)
                desiredFacingDirection = flatToTarget.normalized;

            if (distanceSquared > attackRangeSquared)
            {
                State = EnemyState.Chasing;
                desiredMoveDirection = flatToTarget.normalized;
                return;
            }

            State = EnemyState.Attacking;
            desiredMoveDirection = Vector3.zero;
            if (Time.time >= nextAttackTime)
            {
                nextAttackTime = Time.time + attackCooldown;
                Vector3 point = attackOrigin != null ? attackOrigin.position : transform.position;
                Vector3 attackDirection = distanceSquared > 0.0025f
                    ? flatToTarget.normalized
                    : transform.forward;
                targetHealth.ReceiveDamage(new DamageInfo(attackDamage, point,
                    attackDirection, gameObject));
            }
        }

        private float GetThinkInterval(float distanceSquared)
        {
            float mediumSquared = mediumThinkDistance * mediumThinkDistance;
            float farDistance = Mathf.Max(mediumThinkDistance, farThinkDistance);
            float farSquared = farDistance * farDistance;

            if (distanceSquared > farSquared)
                return Mathf.Max(thinkInterval, farThinkInterval);
            if (distanceSquared > mediumSquared)
                return Mathf.Max(thinkInterval, mediumThinkInterval);
            return Mathf.Max(0.05f, thinkInterval);
        }

        private void ApplyMovement()
        {
            Vector3 planarVelocity = State == EnemyState.Chasing
                ? desiredMoveDirection * moveSpeed
                : Vector3.zero;

            if (controller != null && controller.enabled)
            {
                if (controller.isGrounded && verticalVelocity < 0f)
                    verticalVelocity = -2f;

                verticalVelocity += gravity * Time.deltaTime;
                Vector3 velocity = planarVelocity + Vector3.up * verticalVelocity;
                controller.Move(velocity * Time.deltaTime);
                return;
            }

            if (State == EnemyState.Chasing)
                transform.position += planarVelocity * Time.deltaTime;
        }

        private void StopPursuit()
        {
            State = EnemyState.Idle;
            desiredMoveDirection = Vector3.zero;
            desiredFacingDirection = Vector3.zero;
        }

        private void HandleDeath()
        {
            if (State == EnemyState.Dead) return;
            State = EnemyState.Dead;
            desiredMoveDirection = Vector3.zero;
            desiredFacingDirection = Vector3.zero;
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
            desiredMoveDirection = Vector3.zero;
        }

        public void SetTarget(Transform newTarget)
        {
            target = newTarget;
            targetHealth = target != null ? target.GetComponentInParent<CombatHealth>() : null;
            State = EnemyState.Idle;
            desiredMoveDirection = Vector3.zero;
            desiredFacingDirection = Vector3.zero;
            nextThinkTime = 0f;
        }
    }
}