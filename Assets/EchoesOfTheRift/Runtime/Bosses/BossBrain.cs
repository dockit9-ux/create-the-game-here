using System;
using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using EchoesOfTheRift.Combat;
using EchoesOfTheRift.Pooling;
using EchoesOfTheRift.Quests;
using EchoesOfTheRift.Player;

namespace EchoesOfTheRift.Bosses
{
    public enum BossCombatPhase { Awakening, Enraged, Desperate, Defeated }

    [DisallowMultipleComponent]
    public sealed class BossBrain : MonoBehaviour
    {
        [SerializeField] private BossDefinition definition;
        [SerializeField] private Transform target;
        [SerializeField] private Transform attackOrigin;
        [SerializeField, Min(0.05f)] private float decisionInterval = 0.18f;

        private CombatHealth health;
        private CombatHealth targetHealth;
        private CharacterController controller;
        private BossProgression playerBossLedger;
        private Coroutine attackRoutine;
        private float nextDecisionTime;
        private float nextAttackTime;
        private bool attacking;
        private int phaseIndex;
        private string lastAttackId;
        private readonly Collider[] overlapBuffer = new Collider[48];
        private readonly HashSet<CombatHealth> shockwaveTargets = new HashSet<CombatHealth>();
        private readonly MaterialPropertyBlock telegraphPropertyBlock = new MaterialPropertyBlock();
        private bool announcedReady;
        private float staggeredUntil;
        private GameObject activeTelegraph;

        public static event Action<BossBrain> BossReady;
        public static event Action<BossBrain> BossRemoved;

        public BossCombatPhase CurrentPhase => (BossCombatPhase)Mathf.Clamp(phaseIndex, 0, 3);
        public BossDefinition Definition => definition;
        public float HealthFraction => health != null && health.MaximumHealth > 0f
            ? health.CurrentHealth / health.MaximumHealth : 0f;
        public bool IsDefeated => phaseIndex >= 3 || (health != null && !health.IsAlive);

        private void Awake()
        {
            health = GetComponent<CombatHealth>();
            controller = GetComponent<CharacterController>();
            if (attackOrigin == null) attackOrigin = transform;
        }

        private void OnEnable()
        {
            AnnounceReady();
        }

        private void Start()
        {
            ResolveTarget();
            if (definition != null && health != null)
                health.SetMaximumHealth(definition.MaximumHealth);
            if (health != null)
            {
                health.HealthChanged += HandleHealthChanged;
                health.Died += HandleDeath;
            }
            AnnounceReady();

            if (definition != null && health != null && playerBossLedger != null &&
                playerBossLedger.IsBossDefeated(definition.BossId))
            {
                phaseIndex = 3;
                health.SetCurrentHealth(0f);
                enabled = false;
            }
        }

        private void AnnounceReady()
        {
            if (!isActiveAndEnabled || definition == null || announcedReady) return;
            announcedReady = true;
            BossReady?.Invoke(this);
        }

        private void OnDisable()
        {
            if (announcedReady)
            {
                announcedReady = false;
                BossRemoved?.Invoke(this);
            }
            if (health != null)
            {
                health.HealthChanged -= HandleHealthChanged;
                health.Died -= HandleDeath;
            }
            if (attackRoutine != null) StopCoroutine(attackRoutine);
            attackRoutine = null;
            if (activeTelegraph != null) RuntimeObjectPool.Release(activeTelegraph);
            activeTelegraph = null;
            attacking = false;
        }

        public void ApplyStagger(float duration)
        {
            if (IsDefeated || duration <= 0f) return;
            staggeredUntil = Mathf.Max(staggeredUntil, Time.time + duration);
            if (activeTelegraph != null)
            {
                RuntimeObjectPool.Release(activeTelegraph);
                activeTelegraph = null;
            }
            if (attackRoutine != null)
            {
                StopCoroutine(attackRoutine);
                attackRoutine = null;
            }
            attacking = false;
            nextDecisionTime = staggeredUntil;
            nextAttackTime = Mathf.Max(nextAttackTime, staggeredUntil);
        }

        public void Configure(BossDefinition bossDefinition, Transform bossTarget = null)
        {
            definition = bossDefinition;
            target = bossTarget;
            ResolveTarget();
            AnnounceReady();
        }

        private void ResolveTarget()
        {
            if (target == null)
                target = PlayerTargetResolver.Resolve();

            if (target == null)
            {
                targetHealth = null;
                return;
            }

            targetHealth = target.GetComponentInParent<CombatHealth>();
            if (!target.gameObject.activeInHierarchy ||
                targetHealth == null || !targetHealth.IsAlive)
            {
                Transform staleTarget = target;
                target = null;
                targetHealth = null;
                PlayerTargetResolver.Invalidate(staleTarget);
                return;
            }

            playerBossLedger = target.GetComponentInParent<BossProgression>();
        }

        private void Update()
        {
            if (definition == null || health == null || !health.IsAlive || IsDefeated)
                return;
            if (Time.time < staggeredUntil) return;
            if (target == null || targetHealth == null || !targetHealth.IsAlive ||
                !target.gameObject.activeInHierarchy)
                ResolveTarget();
            if (target == null || targetHealth == null || !targetHealth.IsAlive ||
                attacking || Time.time < nextDecisionTime) return;

            nextDecisionTime = Time.time + Mathf.Max(0.05f, decisionInterval);
            Vector3 toTarget = target.position - transform.position;
            toTarget.y = 0f;
            float distance = toTarget.magnitude;

            if (distance > 0.05f)
            {
                Quaternion desired = Quaternion.LookRotation(toTarget.normalized, Vector3.up);
                transform.rotation = Quaternion.RotateTowards(transform.rotation, desired,
                    (definition.MoveSpeed * 150f + 120f) * Time.deltaTime);
            }

            BossAttackPatternDefinition attack = ChooseAttack(distance);
            if (attack != null && Time.time >= nextAttackTime)
            {
                lastAttackId = attack.AttackId;
                attackRoutine = StartCoroutine(PerformAttack(attack));
                return;
            }
            if (distance > definition.AttackRange * 0.8f)
                MoveTowards(toTarget.normalized);
        }

        private BossAttackPatternDefinition ChooseAttack(float distance)
        {
            BossAttackPatternDefinition[] attacks = definition.Attacks;
            if (attacks == null || attacks.Length == 0) return null;
            int start = UnityEngine.Random.Range(0, attacks.Length);
            BossAttackPatternDefinition repeatedFallback = null;
            for (int offset = 0; offset < attacks.Length; offset++)
            {
                BossAttackPatternDefinition candidate = attacks[(start + offset) % attacks.Length];
                if (candidate == null || distance < candidate.MinimumRange ||
                    distance > candidate.MaximumRange)
                    continue;
                if (phaseIndex == 0 && candidate.Style == BossAttackStyle.RiftProjectile &&
                    distance < definition.AttackRange)
                    continue;

                if (candidate.AttackId != lastAttackId)
                    return candidate;

                // If only one pattern is valid at this distance, allow it rather than idling.
                if (repeatedFallback == null)
                    repeatedFallback = candidate;
            }
            return repeatedFallback;
        }

        private IEnumerator PerformAttack(BossAttackPatternDefinition attack)
        {
            attacking = true;
            nextAttackTime = Time.time + attack.CooldownSeconds *
                (phaseIndex == 2 ? 0.72f : phaseIndex == 1 ? 0.86f : 1f);

            Vector3 targetPoint = target != null ? target.position : transform.position + transform.forward * 3f;
            Vector3 telegraphPosition = attack.Style == BossAttackStyle.GroundShockwave
                ? transform.position : targetPoint;
            PrimitiveType telegraphType = attack.Style == BossAttackStyle.RiftProjectile
                ? PrimitiveType.Sphere : PrimitiveType.Cylinder;
            Vector3 telegraphScale = attack.Style == BossAttackStyle.RiftProjectile
                ? Vector3.one * 0.65f
                : new Vector3(attack.Radius * 2f, 0.025f, attack.Radius * 2f);
            GameObject telegraph = RuntimeObjectPool.SpawnPrimitive(
                telegraphType, telegraphPosition + Vector3.up * 0.04f, Quaternion.identity, telegraphScale);
            telegraph.name = "Boss Attack Telegraph - " + attack.AttackId;
            activeTelegraph = telegraph;
            Collider warningCollider = telegraph.GetComponent<Collider>();
            if (warningCollider != null) warningCollider.enabled = false;
            Renderer warningRenderer = telegraph.GetComponent<Renderer>();
            if (warningRenderer != null)
            {
                Color warningColor = attack.Style == BossAttackStyle.GroundShockwave
                    ? new Color(1f, 0.24f, 0.06f, 0.65f)
                    : new Color(0.65f, 0.12f, 0.95f, 0.65f);
                warningRenderer.GetPropertyBlock(telegraphPropertyBlock);
                telegraphPropertyBlock.SetColor("_BaseColor", warningColor);
                telegraphPropertyBlock.SetColor("_Color", warningColor);
                warningRenderer.SetPropertyBlock(telegraphPropertyBlock);
            }

            yield return new WaitForSeconds(attack.TelegraphSeconds);
            if (telegraph != null) RuntimeObjectPool.Release(telegraph);
            if (activeTelegraph == telegraph) activeTelegraph = null;
            if (health == null || !health.IsAlive || target == null ||
                targetHealth == null || !targetHealth.IsAlive)
            {
                attacking = false;
                attackRoutine = null;
                yield break;
            }

            float multiplier = phaseIndex == 2 ? 1.55f : phaseIndex == 1 ? 1.22f : 1f;
            if (attack.Style == BossAttackStyle.MeleeSweep)
                ExecuteMelee(attack, multiplier, targetPoint);
            else if (attack.Style == BossAttackStyle.GroundShockwave)
                ExecuteShockwave(attack, multiplier);
            else
                ExecuteProjectile(attack, multiplier, targetPoint);

            yield return new WaitForSeconds(attack.RecoverySeconds);
            attacking = false;
            attackRoutine = null;
        }

        private void ExecuteMelee(BossAttackPatternDefinition attack, float multiplier,
            Vector3 telegraphedTargetPoint)
        {
            Vector3 targetOffsetFromTelegraph = target.position - telegraphedTargetPoint;
            targetOffsetFromTelegraph.y = 0f;
            float telegraphRadius = attack.Radius + 0.5f;
            if (targetOffsetFromTelegraph.sqrMagnitude > telegraphRadius * telegraphRadius)
                return;

            Vector3 delta = target.position - transform.position;
            delta.y = 0f;
            if (delta.magnitude > attack.MaximumRange + 0.35f ||
                delta.magnitude < Mathf.Max(0f, attack.MinimumRange - 0.35f) ||
                Vector3.Dot(transform.forward, delta.normalized) < 0.15f)
                return;
            if (targetHealth == null || !targetHealth.IsAlive) return;
            Vector3 point = attackOrigin != null ? attackOrigin.position : transform.position;
            targetHealth.ReceiveDamage(new DamageInfo(
                attack.Damage * multiplier, point, transform.forward * 3.5f, gameObject));
        }

        private void ExecuteShockwave(BossAttackPatternDefinition attack, float multiplier)
        {
            Vector3 center = transform.position;
            int count = Physics.OverlapSphereNonAlloc(center, attack.Radius,
                overlapBuffer, Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore);
            shockwaveTargets.Clear();
            for (int index = 0; index < count; index++)
            {
                Collider hit = overlapBuffer[index];
                if (hit == null) continue;
                CombatHealth targetHealth = hit.GetComponentInParent<CombatHealth>();
                if (targetHealth == null || targetHealth == health || !targetHealth.IsAlive ||
                    !shockwaveTargets.Add(targetHealth)) continue;
                Vector3 direction = targetHealth.transform.position - center;
                targetHealth.ReceiveDamage(new DamageInfo(
                    attack.Damage * multiplier, hit.ClosestPoint(center),
                    direction.normalized * 6f, gameObject));
            }
            for (int index = 0; index < count; index++) overlapBuffer[index] = null;
        }

        private void ExecuteProjectile(BossAttackPatternDefinition attack, float multiplier,
            Vector3 telegraphedTargetPoint)
        {
            Transform origin = attackOrigin != null ? attackOrigin : transform;
            Vector3 aimPoint = telegraphedTargetPoint + Vector3.up;
            Vector3 direction = aimPoint - origin.position;
            direction = direction.sqrMagnitude > 0.001f
                ? direction.normalized : origin.forward;
            Vector3 spawnPosition = origin.position + Vector3.up * 1.65f + direction * 1.35f;
            GameObject projectile = RuntimeObjectPool.SpawnPrimitive(
                PrimitiveType.Sphere, spawnPosition, Quaternion.LookRotation(direction, Vector3.up),
                Vector3.one * 0.55f);
            projectile.name = "Rift Boss Projectile";
            Collider collider = projectile.GetComponent<Collider>();
            if (collider != null) collider.enabled = false;
            projectile.layer = 2;
            BossRiftProjectile flight = projectile.GetComponent<BossRiftProjectile>();
            if (flight == null)
                flight = projectile.AddComponent<BossRiftProjectile>();
            flight.Configure(
                gameObject, direction, attack.ProjectileSpeed, attack.Damage * multiplier, 7f);
        }

        private void MoveTowards(Vector3 direction)
        {
            Vector3 movement = direction * definition.MoveSpeed * Time.deltaTime;
            if (controller != null && controller.enabled) controller.Move(movement);
            else transform.position += movement;
        }

        private void HandleHealthChanged(float current, float maximum)
        {
            if (maximum <= 0f || definition == null) return;
            float fraction = current / maximum;
            int nextPhase = fraction <= definition.FinalPhaseThreshold ? 2 :
                fraction <= definition.SecondPhaseThreshold ? 1 : 0;
            if (nextPhase > phaseIndex)
            {
                phaseIndex = nextPhase;
                nextAttackTime = Mathf.Min(nextAttackTime, Time.time + 0.5f);
            }
        }

        private void HandleDeath()
        {
            if (phaseIndex >= 3 || definition == null) return;
            phaseIndex = 3;
            if (attackRoutine != null) StopCoroutine(attackRoutine);
            attackRoutine = null;
            attacking = false;

            if (playerBossLedger != null)
            {
                // A previously completed encounter never awards experience a second time.
                if (playerBossLedger.IsBossDefeated(definition.BossId)) return;
                playerBossLedger.MarkBossDefeated(definition.BossId, definition.ExperienceReward);
            }
            else if (target != null)
            {
                target.GetComponentInParent<EchoesOfTheRift.Progression.PlayerProgression>()
                    ?.AddExperience(definition.ExperienceReward);
            }
            QuestSignalBus.Publish("boss." + definition.RegionId + ".defeated", 1);
            enabled = false;
        }
    }
}