using UnityEngine;
using EchoesOfTheRift.Combat;
using EchoesOfTheRift.Pooling;
using EchoesOfTheRift.Abilities;
using EchoesOfTheRift.Progression;
using EchoesOfTheRift.Quests;
using EchoesOfTheRift.Player;

namespace EchoesOfTheRift.AI
{
    public enum EnemyState
    {
        Idle,
        Roaming,
        Chasing,
        Attacking,
        Dead
    }

    /// <summary>
    /// Behaviour profile for the ten original enemy families in the master prompt.
    /// Production rigs, attack animations, authored VFX and sound remain separate art tasks.
    /// </summary>
    public enum EnemyArchetype
    {
        BasicMelee,
        FastAttacker,
        Heavy,
        Ranged,
        Flying,
        Magical,
        Ambush,
        Elite,
        RoamingCreature,
        RiftCorrupted
    }

    [DisallowMultipleComponent]
    public sealed class EnemyBrain : MonoBehaviour
    {
        [Header("Archetype")]
        [SerializeField] private EnemyArchetype archetype = EnemyArchetype.BasicMelee;
        [SerializeField] private LayerMask targetLayers = Physics.DefaultRaycastLayers;
        [SerializeField] private LayerMask lineOfSightLayers = Physics.DefaultRaycastLayers;
        [SerializeField] private LayerMask obstacleLayers = Physics.DefaultRaycastLayers;
        [SerializeField] private GameObject projectileVisualPrefab;

        [Header("Target")]
        [SerializeField] private Transform target;
        [SerializeField, Min(0f)] private float aggroRange = 12f;
        [SerializeField, Min(0.1f)] private float disengageRange = 18f;

        [Header("Movement")]
        [SerializeField, Min(0f)] private float moveSpeed = 2.8f;
        [SerializeField, Min(0f)] private float turnSpeed = 540f;
        [SerializeField, Min(0.1f)] private float attackRange = 1.8f;
        [SerializeField] private float gravity = -24f;
        [SerializeField, Min(0f)] private float obstacleProbeDistance = 1.6f;
        [SerializeField, Range(0.08f, 0.65f)] private float obstacleProbeRadius = 0.32f;

        [Header("Combat")]
        [SerializeField, Min(0f)] private float attackDamage = 9f;
        [SerializeField, Range(30f, 180f)] private float meleeAttackArcDegrees = 150f;
        [SerializeField, Min(0.1f)] private float attackCooldown = 1.6f;
        [SerializeField, Min(0.01f)] private float thinkInterval = 0.2f;
        [SerializeField, Min(0f)] private float mediumThinkDistance = 24f;
        [SerializeField, Min(0f)] private float farThinkDistance = 45f;
        [SerializeField, Min(0.05f)] private float mediumThinkInterval = 0.4f;
        [SerializeField, Min(0.05f)] private float farThinkInterval = 0.8f;
        [SerializeField, Min(0.1f)] private float lostTargetRetryInterval = 1f;
        [SerializeField] private Transform attackOrigin;
        [SerializeField, Min(0f)] private float attackTelegraphSeconds = 0.62f;

        [Header("Ranged / magic")]
        [SerializeField, Min(0.1f)] private float projectileSpeed = 13.5f;
        [SerializeField, Min(0.1f)] private float projectileLifetime = 3f;
        [SerializeField, Min(0.01f)] private float projectileRadius = 0.18f;
        [SerializeField, Min(0f)] private float projectileGravity = 0.8f;
        [SerializeField] private Color projectileColor = new Color(0.55f, 0.16f, 0.88f);
        [SerializeField, Min(0f)] private float preferredRangedDistance = 6.5f;

        [Header("Special behaviour")]
        [SerializeField, Min(0f)] private float flyingAltitude = 2.4f;
        [SerializeField, Min(0.1f)] private float flyingBobSpeed = 1.7f;
        [SerializeField, Min(0f)] private float flyingBobHeight = 0.28f;
        [SerializeField, Min(0f)] private float ambushTriggerRange = 4.8f;
        [SerializeField, Min(0f)] private float ambushBurstSeconds = 1.35f;
        [SerializeField, Min(0f)] private float ambushBurstSpeed = 6.1f;
        [SerializeField, Min(0f)] private float roamRadius = 8f;
        [SerializeField, Min(0f)] private float patrolPauseSeconds = 1.4f;
        [SerializeField, Min(0.1f)] private float roamPauseSeconds = 1.8f;
        [SerializeField, Min(0f)] private float corruptedRegenerationPerSecond = 2.2f;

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
        private Vector3 homePosition;
        private Vector3 roamDestination;
        private Vector3[] patrolWaypoints = new Vector3[0];
        private int patrolWaypointIndex;
        private float nextPatrolMoveTime;
        private float nextRoamTime;
        private float ambushActivatedAt = float.NegativeInfinity;
        private float nextCorruptedRegenerationTime;
        private float pendingAttackTime;
        private CombatHealth pendingAttackTarget;
        private Vector3 pendingAttackPoint;
        private bool pendingTelegraphedAttack;
        private bool defensiveProfileApplied;
        private Vector3 lastAvoidanceDirection;
        private float avoidanceDirectionUntil;

        private static readonly float[] AvoidanceAngles =
            { 0f, 25f, -25f, 50f, -50f, 75f, -75f, 105f, -105f, 145f, -145f, 180f };

        public EnemyState State { get; private set; } = EnemyState.Idle;
        public EnemyArchetype Archetype => archetype;
        public bool IsFlying => archetype == EnemyArchetype.Flying;
        public bool HasPatrolRoute => patrolWaypoints != null && patrolWaypoints.Length >= 2;

        private bool IsRanged => archetype == EnemyArchetype.Ranged ||
                                 archetype == EnemyArchetype.Magical;
        private bool IsRoaming => archetype == EnemyArchetype.RoamingCreature;
        private bool UsesAmbushBurst => archetype == EnemyArchetype.Ambush &&
            !float.IsNegativeInfinity(ambushActivatedAt) &&
            Time.time - ambushActivatedAt < ambushBurstSeconds;
        private bool UsesHeavyTelegraph => archetype == EnemyArchetype.Heavy ||
                                           archetype == EnemyArchetype.Elite;

        private void Awake()
        {
            health = GetComponent<CombatHealth>();
            controller = GetComponent<CharacterController>();
            if (attackOrigin == null) attackOrigin = transform;
        }

        private void Start()
        {
            homePosition = transform.position;
            roamDestination = homePosition;
            ApplyDefensiveProfile();
        }

        private void OnEnable()
        {
            if (health == null) health = GetComponent<CombatHealth>();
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
            pendingTelegraphedAttack = false;
            pendingAttackTarget = null;
            pendingAttackPoint = Vector3.zero;
        }

        /// <summary>Assigns a complete gameplay identity; call from scene/data bootstrapping before play.</summary>
        public void ConfigureArchetype(EnemyArchetype value)
        {
            archetype = value;
            switch (value)
            {
                case EnemyArchetype.FastAttacker:
                    SetProfile(4.7f, 1.45f, 7f, 0.78f, 16f, 22f);
                    break;
                case EnemyArchetype.Heavy:
                    SetProfile(1.85f, 2.25f, 20f, 2.45f, 13f, 20f);
                    attackTelegraphSeconds = 0.78f;
                    break;
                case EnemyArchetype.Ranged:
                    SetProfile(2.7f, 10.5f, 8f, 1.65f, 17f, 24f);
                    preferredRangedDistance = 6.8f;
                    projectileSpeed = 15f;
                    projectileGravity = 0.45f;
                    projectileColor = new Color(0.24f, 0.78f, 0.46f);
                    break;
                case EnemyArchetype.Flying:
                    SetProfile(3.5f, 2.8f, 9f, 1.25f, 17f, 24f);
                    flyingAltitude = 2.7f;
                    break;
                case EnemyArchetype.Magical:
                    SetProfile(2.45f, 11.5f, 12f, 2.15f, 18f, 26f);
                    preferredRangedDistance = 8f;
                    projectileSpeed = 11.5f;
                    projectileGravity = 0f;
                    projectileRadius = 0.24f;
                    projectileColor = new Color(0.62f, 0.22f, 1f);
                    break;
                case EnemyArchetype.Ambush:
                    SetProfile(4.25f, 1.55f, 14f, 1.1f, ambushTriggerRange, 18f);
                    ambushBurstSpeed = 6.2f;
                    break;
                case EnemyArchetype.Elite:
                    SetProfile(2.75f, 2.15f, 16f, 1.55f, 18f, 26f);
                    attackTelegraphSeconds = 0.52f;
                    break;
                case EnemyArchetype.RoamingCreature:
                    SetProfile(2.35f, 1.75f, 8f, 1.45f, 10f, 17f);
                    roamRadius = 9f;
                    break;
                case EnemyArchetype.RiftCorrupted:
                    SetProfile(3.05f, 1.95f, 12f, 1.35f, 15f, 22f);
                    corruptedRegenerationPerSecond = 2.6f;
                    break;
                default:
                    SetProfile(2.8f, 1.8f, 9f, 1.6f, 12f, 18f);
                    break;
            }

            homePosition = transform.position;
            roamDestination = homePosition;
            nextThinkTime = 0f;
            ambushActivatedAt = float.NegativeInfinity;
            defensiveProfileApplied = false;
            if (Application.isPlaying)
                ApplyDefensiveProfile();
        }

        /// <summary>Assigns a cyclic patrol route in world space. Call before enabling the enemy.</summary>
        public void ConfigurePatrol(Vector3[] route)
        {
            if (route == null || route.Length < 2)
            {
                patrolWaypoints = new Vector3[0];
                patrolWaypointIndex = 0;
                nextPatrolMoveTime = 0f;
                return;
            }

            patrolWaypoints = new Vector3[route.Length];
            for (int index = 0; index < route.Length; index++)
                patrolWaypoints[index] = route[index];

            patrolWaypointIndex = 0;
            nextPatrolMoveTime = 0f;
            homePosition = transform.position;
        }

        private void SetProfile(float speed, float range, float damage,
            float cooldown, float aggro, float disengage)
        {
            moveSpeed = speed;
            attackRange = range;
            attackDamage = damage;
            attackCooldown = cooldown;
            aggroRange = aggro;
            disengageRange = Mathf.Max(aggro + 0.5f, disengage);
        }

        private void ApplyDefensiveProfile()
        {
            if (defensiveProfileApplied || health == null) return;

            if (archetype == EnemyArchetype.Elite)
            {
                health.SetMaximumHealth(health.MaximumHealth * 1.65f);
                health.SetCurrentHealth(health.MaximumHealth);
                health.SetEquipmentDamageMultiplier(0.58f);
            }
            else if (archetype == EnemyArchetype.RiftCorrupted)
            {
                health.SetMaximumHealth(health.MaximumHealth * 1.18f);
                health.SetCurrentHealth(health.MaximumHealth);
                health.SetEquipmentDamageMultiplier(0.82f);
            }

            defensiveProfileApplied = true;
        }

        private void Update()
        {
            if (State == EnemyState.Dead || (health != null && !health.IsAlive)) return;

            if (archetype == EnemyArchetype.RiftCorrupted &&
                Time.time >= nextCorruptedRegenerationTime)
            {
                nextCorruptedRegenerationTime = Time.time + 1f;
                health?.Restore(corruptedRegenerationPerSecond);
            }

            ResolveTelegraphedAttack();

            if (Time.time < staggeredUntil)
            {
                State = EnemyState.Idle;
                desiredMoveDirection = Vector3.zero;
                ApplyMovement();
                return;
            }

            // State decisions and obstacle checks are throttled. Character movement remains frame-based.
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

            if (target != null && !target.gameObject.activeInHierarchy)
            {
                Transform staleTarget = target;
                target = null;
                targetHealth = null;
                PlayerTargetResolver.Invalidate(staleTarget);
            }

            if (target == null)
                target = PlayerTargetResolver.Resolve();

            if (target == null)
            {
                targetHealth = null;
                UpdateIdleBehaviour();
                nextThinkTime = Time.time + Mathf.Max(nearInterval, lostTargetRetryInterval);
                return;
            }

            if (targetHealth == null)
                targetHealth = target.GetComponentInParent<CombatHealth>();

            if (targetHealth == null || !targetHealth.IsAlive)
            {
                Transform staleTarget = target;
                target = null;
                targetHealth = null;
                PlayerTargetResolver.Invalidate(staleTarget);
                UpdateIdleBehaviour();
                nextThinkTime = Time.time + Mathf.Max(nearInterval, lostTargetRetryInterval);
                return;
            }

            Vector3 toTarget = target.position - transform.position;
            if (!IsFlying) toTarget.y = 0f;
            float distanceSquared = toTarget.sqrMagnitude;
            nextThinkTime = Time.time + GetThinkInterval(distanceSquared);

            if (archetype == EnemyArchetype.Ambush &&
                float.IsNegativeInfinity(ambushActivatedAt))
            {
                float triggerSquared = ambushTriggerRange * ambushTriggerRange;
                if (distanceSquared > triggerSquared)
                {
                    State = EnemyState.Idle;
                    desiredMoveDirection = Vector3.zero;
                    desiredFacingDirection = Vector3.zero;
                    return;
                }
                ambushActivatedAt = Time.time;
            }

            float disengageSquared = disengageRange * disengageRange;
            float aggroSquared = aggroRange * aggroRange;
            if (distanceSquared > disengageSquared)
            {
                UpdateIdleBehaviour();
                return;
            }

            if (distanceSquared > aggroSquared && State != EnemyState.Chasing &&
                State != EnemyState.Attacking)
            {
                UpdateIdleBehaviour();
                return;
            }

            Vector3 direction = distanceSquared > 0.0025f
                ? toTarget.normalized : transform.forward;
            Vector3 flatDirection = direction;
            flatDirection.y = 0f;
            if (flatDirection.sqrMagnitude > 0.001f)
                desiredFacingDirection = flatDirection.normalized;

            if (IsRanged)
            {
                ThinkRanged(direction, distanceSquared);
                return;
            }

            float attackSquared = attackRange * attackRange;
            if (distanceSquared > attackSquared || !HasClearLineOfSight(targetHealth))
            {
                State = EnemyState.Chasing;
                Vector3 moveDirection = direction;
                if (!IsFlying) moveDirection.y = 0f;
                moveDirection = moveDirection.sqrMagnitude > 0.001f ? moveDirection.normalized : Vector3.zero;
                desiredMoveDirection = ApplyObstacleAvoidance(moveDirection);
                return;
            }

            State = EnemyState.Attacking;
            desiredMoveDirection = Vector3.zero;
            if (Time.time >= nextAttackTime)
            {
                nextAttackTime = Time.time + attackCooldown;
                if (UsesHeavyTelegraph)
                {
                    pendingTelegraphedAttack = true;
                    pendingAttackTime = Time.time + attackTelegraphSeconds;
                    pendingAttackTarget = targetHealth;
                    pendingAttackPoint = targetHealth.transform.position;
                }
                else
                {
                    DealMeleeDamage(targetHealth, direction);
                }
            }
        }

        private void ThinkRanged(Vector3 direction, float distanceSquared)
        {
            float distance = Mathf.Sqrt(distanceSquared);
            float preferred = Mathf.Max(1f, preferredRangedDistance);

            if (distance > attackRange)
            {
                State = EnemyState.Chasing;
                Vector3 moveDirection = direction;
                moveDirection.y = 0f;
                desiredMoveDirection = ApplyObstacleAvoidance(moveDirection.normalized);
                return;
            }

            if (!HasClearLineOfSight(targetHealth))
            {
                State = EnemyState.Chasing;
                Vector3 seekDirection = direction;
                seekDirection.y = 0f;
                desiredMoveDirection = seekDirection.sqrMagnitude > 0.001f
                    ? ApplyObstacleAvoidance(seekDirection.normalized)
                    : Vector3.zero;
                return;
            }

            if (distance < preferred * 0.72f)
            {
                State = EnemyState.Chasing;
                Vector3 retreat = -direction;
                retreat.y = 0f;
                desiredMoveDirection = retreat.sqrMagnitude > 0.001f
                    ? ApplyObstacleAvoidance(retreat.normalized)
                    : ApplyObstacleAvoidance(-transform.forward);
                return;
            }

            State = EnemyState.Attacking;
            Vector3 horizontal = direction;
            horizontal.y = 0f;
            Vector3 strafe = horizontal.sqrMagnitude > 0.001f
                ? Vector3.Cross(Vector3.up, horizontal.normalized) * Mathf.Sin(Time.time * 0.8f) * 0.22f
                : Vector3.zero;
            desiredMoveDirection = strafe.sqrMagnitude > 0.001f
                ? ApplyObstacleAvoidance(strafe.normalized) * strafe.magnitude
                : Vector3.zero;
            if (Time.time >= nextAttackTime)
            {
                nextAttackTime = Time.time + attackCooldown;
                LaunchRangedProjectile(targetHealth);
            }
        }

        private void ResolveTelegraphedAttack()
        {
            if (!pendingTelegraphedAttack || Time.time < pendingAttackTime) return;

            CombatHealth victim = pendingAttackTarget;
            Vector3 telegraphedPoint = pendingAttackPoint;
            pendingTelegraphedAttack = false;
            pendingAttackTarget = null;
            pendingAttackPoint = Vector3.zero;
            if (victim == null || !victim.IsAlive) return;

            Vector3 warnedAreaOffset = victim.transform.position - telegraphedPoint;
            warnedAreaOffset.y = 0f;
            float warnedAreaRadius = Mathf.Max(0.75f, attackRange * 0.55f);
            if (warnedAreaOffset.sqrMagnitude > warnedAreaRadius * warnedAreaRadius)
                return;

            Vector3 toVictim = victim.transform.position - transform.position;
            if (!IsFlying) toVictim.y = 0f;
            if (toVictim.sqrMagnitude > (attackRange * 1.25f) * (attackRange * 1.25f))
                return;

            DealMeleeDamage(victim, toVictim.sqrMagnitude > 0.001f
                ? toVictim.normalized : transform.forward);
        }

        private Vector3 GetAttackOriginPosition()
        {
            return attackOrigin != null
                ? attackOrigin.position
                : transform.position + Vector3.up * 1.1f;
        }

        private bool HasClearLineOfSight(CombatHealth victim)
        {
            if (victim == null || !victim.IsAlive) return false;

            Vector3 origin = GetAttackOriginPosition();
            Vector3 aimPoint = victim.transform.position + Vector3.up * 0.55f;
            Vector3 toTarget = aimPoint - origin;
            float distance = toTarget.magnitude;
            if (distance <= 0.05f) return true;

            if (!Physics.Raycast(origin, toTarget / distance, out RaycastHit hit,
                    distance + 0.1f, lineOfSightLayers, QueryTriggerInteraction.Ignore))
                return false;

            return hit.collider != null &&
                   hit.collider.GetComponentInParent<CombatHealth>() == victim;
        }

        private bool IsWithinMeleeArc(CombatHealth victim)
        {
            if (victim == null) return false;

            Vector3 toVictim = victim.transform.position - transform.position;
            toVictim.y = 0f;
            Vector3 facing = transform.forward;
            facing.y = 0f;

            if (toVictim.sqrMagnitude <= 0.0025f || facing.sqrMagnitude <= 0.0025f)
                return true;

            return Vector3.Angle(facing, toVictim) <= meleeAttackArcDegrees * 0.5f;
        }

        private void DealMeleeDamage(CombatHealth victim, Vector3 direction)
        {
            if (victim == null || !victim.IsAlive ||
                !IsWithinMeleeArc(victim) || !HasClearLineOfSight(victim))
                return;

            Vector3 point = GetAttackOriginPosition();
            victim.ReceiveDamage(new DamageInfo(attackDamage, point, direction, gameObject));
        }

        private void LaunchRangedProjectile(CombatHealth victim)
        {
            if (victim == null || !victim.IsAlive || !HasClearLineOfSight(victim)) return;

            Vector3 origin = GetAttackOriginPosition();
            Vector3 aimPoint = victim.transform.position + Vector3.up * 0.55f;
            Vector3 direction = aimPoint - origin;
            if (direction.sqrMagnitude < 0.001f) direction = transform.forward;
            direction.Normalize();

            Quaternion rotation = Quaternion.LookRotation(direction, Vector3.up);
            GameObject projectile = projectileVisualPrefab != null
                ? RuntimeObjectPool.Spawn(projectileVisualPrefab, origin + direction * 0.55f, rotation)
                : CreateProjectilePlaceholder(origin + direction * 0.55f, rotation);
            projectile.name = archetype == EnemyArchetype.Magical
                ? "Enemy Rift Spell - Placeholder"
                : "Enemy Ranged Bolt - Placeholder";
            projectile.layer = 2;

            Collider[] colliders = projectile.GetComponentsInChildren<Collider>(true);
            for (int index = 0; index < colliders.Length; index++)
                if (colliders[index] != null) colliders[index].enabled = false;

            RiftAbilityProjectile flight = projectile.GetComponent<RiftAbilityProjectile>();
            if (flight == null) flight = projectile.AddComponent<RiftAbilityProjectile>();
            flight.Initialize(gameObject, health, direction, projectileSpeed,
                attackDamage, 0f, projectileLifetime, 0, targetLayers,
                null, 0f, projectileRadius, projectileGravity);
        }

        private GameObject CreateProjectilePlaceholder(Vector3 position, Quaternion rotation)
        {
            GameObject projectile = RuntimeObjectPool.SpawnPrimitive(
                PrimitiveType.Sphere, position, rotation, Vector3.one * projectileRadius * 2f);
            Renderer renderer = projectile.GetComponent<Renderer>();
            if (renderer != null) renderer.material.color = projectileColor;
            Collider collider = projectile.GetComponent<Collider>();
            if (collider != null) collider.enabled = false;
            return projectile;
        }

        private Vector3 ApplyObstacleAvoidance(Vector3 direction)
        {
            if (direction.sqrMagnitude < 0.001f || obstacleProbeDistance <= 0f)
                return direction;

            direction.Normalize();
            Vector3 origin = transform.position + Vector3.up * 0.9f;
            if (!Physics.SphereCast(origin, obstacleProbeRadius, direction, out RaycastHit directHit,
                    obstacleProbeDistance, obstacleLayers, QueryTriggerInteraction.Ignore) ||
                !IsBlockingObstacle(directHit.collider))
            {
                lastAvoidanceDirection = Vector3.zero;
                avoidanceDirectionUntil = 0f;
                return direction;
            }

            Vector3 bestClearDirection = Vector3.zero;
            float bestClearScore = float.NegativeInfinity;
            Vector3 bestFallbackDirection = Vector3.zero;
            float bestFallbackClearance = -1f;
            bool keepPreviousSide = Time.time < avoidanceDirectionUntil &&
                                    lastAvoidanceDirection.sqrMagnitude > 0.001f;

            // Probe a fixed set of yaw offsets. The static angle table avoids per-think allocations.
            for (int index = 1; index < AvoidanceAngles.Length; index++)
            {
                Vector3 candidate = Quaternion.AngleAxis(AvoidanceAngles[index], Vector3.up) * direction;
                bool blocked = Physics.SphereCast(origin, obstacleProbeRadius, candidate,
                    out RaycastHit candidateHit, obstacleProbeDistance,
                    obstacleLayers, QueryTriggerInteraction.Ignore) &&
                    IsBlockingObstacle(candidateHit.collider);

                if (!blocked)
                {
                    float forwardProgress = Vector3.Dot(candidate, direction);
                    float continuity = keepPreviousSide
                        ? Vector3.Dot(candidate, lastAvoidanceDirection) * 0.35f
                        : 0f;
                    float score = forwardProgress * 2f + continuity;
                    if (score > bestClearScore)
                    {
                        bestClearScore = score;
                        bestClearDirection = candidate;
                    }
                    continue;
                }

                float clearance = Mathf.Clamp01(candidateHit.distance / obstacleProbeDistance);
                if (clearance > bestFallbackClearance)
                {
                    bestFallbackClearance = clearance;
                    bestFallbackDirection = candidate;
                }
            }

            Vector3 selected = bestClearDirection.sqrMagnitude > 0.001f
                ? bestClearDirection
                : bestFallbackDirection.sqrMagnitude > 0.001f
                    ? bestFallbackDirection
                    : direction;

            lastAvoidanceDirection = selected;
            avoidanceDirectionUntil = Time.time + 0.75f;
            return selected.normalized;
        }

        private bool IsBlockingObstacle(Collider candidate)
        {
            if (candidate == null) return false;

            Transform candidateTransform = candidate.transform;
            if (candidateTransform == transform ||
                candidateTransform.IsChildOf(transform) ||
                transform.IsChildOf(candidateTransform))
                return false;

            // Characters are targets, not static navigation obstacles.
            return candidate.GetComponentInParent<CombatHealth>() == null;
        }

        private void UpdateIdleBehaviour()
        {
            if (HasPatrolRoute)
            {
                UpdatePatrol();
                return;
            }

            if (IsRoaming)
            {
                UpdateRoaming();
                return;
            }

            StopPursuit();
        }

        private void UpdatePatrol()
        {
            if (!HasPatrolRoute)
            {
                StopPursuit();
                return;
            }

            if (Time.time < nextPatrolMoveTime)
            {
                desiredMoveDirection = Vector3.zero;
                State = EnemyState.Idle;
                return;
            }

            Vector3 destination = patrolWaypoints[patrolWaypointIndex];
            Vector3 direction = destination - transform.position;
            direction.y = 0f;

            if (direction.sqrMagnitude <= 0.8f * 0.8f)
            {
                patrolWaypointIndex = (patrolWaypointIndex + 1) % patrolWaypoints.Length;
                nextPatrolMoveTime = Time.time + patrolPauseSeconds;
                desiredMoveDirection = Vector3.zero;
                State = EnemyState.Idle;
                return;
            }

            desiredMoveDirection = ApplyObstacleAvoidance(direction.normalized);
            desiredFacingDirection = desiredMoveDirection;
            State = EnemyState.Roaming;
        }

        private void UpdateRoaming()
        {
            if (Time.time >= nextRoamTime ||
                (roamDestination - transform.position).sqrMagnitude < 1.2f * 1.2f)
            {
                Vector2 offset = Random.insideUnitCircle * roamRadius;
                roamDestination = homePosition + new Vector3(offset.x, 0f, offset.y);
                nextRoamTime = Time.time + roamPauseSeconds + Random.Range(0f, 1.2f);
            }

            Vector3 direction = roamDestination - transform.position;
            direction.y = 0f;
            if (direction.sqrMagnitude < 0.05f)
            {
                desiredMoveDirection = Vector3.zero;
                State = EnemyState.Idle;
                return;
            }

            desiredMoveDirection = ApplyObstacleAvoidance(direction.normalized) * 0.55f;
            desiredFacingDirection = desiredMoveDirection.normalized;
            State = EnemyState.Roaming;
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
            bool moving = State == EnemyState.Chasing || State == EnemyState.Roaming;
            float currentMoveSpeed = UsesAmbushBurst
                ? Mathf.Max(moveSpeed, ambushBurstSpeed)
                : moveSpeed;
            Vector3 planarVelocity = moving ? desiredMoveDirection * currentMoveSpeed : Vector3.zero;

            if (IsFlying)
            {
                float bob = Mathf.Sin(Time.time * flyingBobSpeed) * flyingBobHeight;
                float wantedHeight = homePosition.y + flyingAltitude + bob;
                float verticalSpeed = Mathf.Clamp((wantedHeight - transform.position.y) * 2.2f, -3f, 3f);
                Vector3 velocity = planarVelocity + Vector3.up * verticalSpeed;
                if (controller != null && controller.enabled)
                    controller.Move(velocity * Time.deltaTime);
                else
                    transform.position += velocity * Time.deltaTime;
                return;
            }

            if (controller != null && controller.enabled)
            {
                if (controller.isGrounded && verticalVelocity < 0f)
                    verticalVelocity = -2f;
                verticalVelocity += gravity * Time.deltaTime;
                Vector3 velocity = planarVelocity + Vector3.up * verticalVelocity;
                controller.Move(velocity * Time.deltaTime);
                return;
            }

            if (moving)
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
            pendingTelegraphedAttack = false;
            GameObject instigator = health != null ? health.LastDamageInstigator : null;
            PlayerProgression playerProgression = instigator != null
                ? instigator.GetComponentInParent<PlayerProgression>() : null;
            playerProgression?.AddExperience(archetype == EnemyArchetype.Elite ? 55 : 20);
            QuestSignalBus.Publish("combat.enemy_defeated", 1);
            enabled = false;
        }

        public void ApplyStagger(float duration)
        {
            if (State == EnemyState.Dead || duration <= 0f) return;
            staggeredUntil = Mathf.Max(staggeredUntil, Time.time + duration);
            State = EnemyState.Idle;
            desiredMoveDirection = Vector3.zero;
            pendingTelegraphedAttack = false;
            pendingAttackTarget = null;
            pendingAttackPoint = Vector3.zero;
        }

        public void SetTarget(Transform newTarget)
        {
            target = newTarget;
            targetHealth = target != null ? target.GetComponentInParent<CombatHealth>() : null;
            pendingTelegraphedAttack = false;
            pendingAttackTarget = null;
            pendingAttackPoint = Vector3.zero;
            State = EnemyState.Idle;
            desiredMoveDirection = Vector3.zero;
            desiredFacingDirection = Vector3.zero;
            nextThinkTime = 0f;
        }
    }
}