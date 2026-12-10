using System.Collections;
using UnityEngine;
using EchoesOfTheRift.Combat;
using EchoesOfTheRift.Quests;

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
        private CharacterController controller;
        private BossProgression playerBossLedger;
        private Coroutine attackRoutine;
        private float nextDecisionTime;
        private float nextAttackTime;
        private bool attacking;
        private int phaseIndex;
        private readonly Collider[] overlapBuffer = new Collider[48];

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
        }

        private void OnDisable()
        {
            if (health != null)
            {
                health.HealthChanged -= HandleHealthChanged;
                health.Died -= HandleDeath;
            }
            if (attackRoutine != null) StopCoroutine(attackRoutine);
            attackRoutine = null;
            attacking = false;
        }

        public void Configure(BossDefinition bossDefinition, Transform bossTarget = null)
        {
            definition = bossDefinition;
            target = bossTarget;
            ResolveTarget();
        }

        private void ResolveTarget()
        {
            if (target == null)
            {
                GameObject player = GameObject.FindGameObjectWithTag("Player");
                if (player != null) target = player.transform;
            }
            if (target != null)
                playerBossLedger = target.GetComponentInParent<BossProgression>();
        }

        private void Update()
        {
            if (definition == null || health == null || !health.IsAlive || IsDefeated)
                return;
            if (target == null) ResolveTarget();
            if (target == null || attacking || Time.time < nextDecisionTime) return;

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
            int start = Random.Range(0, attacks.Length);
            for (int offset = 0; offset < attacks.Length; offset++)
            {
                BossAttackPatternDefinition candidate = attacks[(start + offset) % attacks.Length];
                if (candidate == null || distance < candidate.MinimumRange ||
                    distance > candidate.MaximumRange)
                    continue;
                if (phaseIndex == 0 && candidate.Style == BossAttackStyle.RiftProjectile &&
                    distance < definition.AttackRange)
                    continue;
                return candidate;
            }
            return null;
        }

        private IEnumerator PerformAttack(BossAttackPatternDefinition attack)
        {
            attacking = true;
            nextAttackTime = Time.time + attack.CooldownSeconds *
                (phaseIndex == 2 ? 0.72f : phaseIndex == 1 ? 0.86f : 1f);

            Vector3 targetPoint = target != null ? target.position : transform.position + transform.forward * 3f;
            Vector3 telegraphPosition = attack.Style == BossAttackStyle.GroundShockwave
                ? transform.position : targetPoint;
            GameObject telegraph = GameObject.CreatePrimitive(
                attack.Style == BossAttackStyle.RiftProjectile ? PrimitiveType.Sphere : PrimitiveType.Cylinder);
            telegraph.name = "Boss Attack Telegraph - " + attack.AttackId;
            telegraph.transform.position = telegraphPosition + Vector3.up * 0.04f;
            telegraph.transform.localScale = attack.Style == BossAttackStyle.RiftProjectile
                ? Vector3.one * 0.65f
                : new Vector3(attack.Radius * 2f, 0.025f, attack.Radius * 2f);
            Collider warningCollider = telegraph.GetComponent<Collider>();
            if (warningCollider != null) warningCollider.enabled = false;
            Renderer warningRenderer = telegraph.GetComponent<Renderer>();
            if (warningRenderer != null)
                warningRenderer.material.color = attack.Style == BossAttackStyle.GroundShockwave
                    ? new Color(1f, 0.24f, 0.06f, 0.65f)
                    : new Color(0.65f, 0.12f, 0.95f, 0.65f);

            yield return new WaitForSeconds(attack.TelegraphSeconds);
            if (telegraph != null) Destroy(telegraph);
            if (health == null || !health.IsAlive || target == null)
            {
                attacking = false;
                attackRoutine = null;
                yield break;
            }

            float multiplier = phaseIndex == 2 ? 1.55f : phaseIndex == 1 ? 1.22f : 1f;
            if (attack.Style == BossAttackStyle.MeleeSweep) ExecuteMelee(attack, multiplier);
            else if (attack.Style == BossAttackStyle.GroundShockwave) ExecuteShockwave(attack, multiplier);
            else ExecuteProjectile(attack, multiplier);

            yield return new WaitForSeconds(attack.RecoverySeconds);
            attacking = false;
            attackRoutine = null;
        }

        private void ExecuteMelee(BossAttackPatternDefinition attack, float multiplier)
        {
            Vector3 delta = target.position - transform.position;
            delta.y = 0f;
            if (delta.magnitude > attack.MaximumRange + 0.35f ||
                Vector3.Dot(transform.forward, delta.normalized) < 0.15f)
                return;
            CombatHealth targetHealth = target.GetComponentInParent<CombatHealth>();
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
            for (int index = 0; index < count; index++)
            {
                Collider hit = overlapBuffer[index];
                if (hit == null) continue;
                CombatHealth targetHealth = hit.GetComponentInParent<CombatHealth>();
                if (targetHealth == null || targetHealth == health || !targetHealth.IsAlive) continue;
                Vector3 direction = targetHealth.transform.position - center;
                targetHealth.ReceiveDamage(new DamageInfo(
                    attack.Damage * multiplier, hit.ClosestPoint(center),
                    direction.normalized * 6f, gameObject));
            }
            for (int index = 0; index < count; index++) overlapBuffer[index] = null;
        }

        private void ExecuteProjectile(BossAttackPatternDefinition attack, float multiplier)
        {
            Transform origin = attackOrigin != null ? attackOrigin : transform;
            Vector3 direction = target != null
                ? (target.position + Vector3.up - origin.position).normalized : origin.forward;
            GameObject projectile = GameObject.CreatePrimitive(PrimitiveType.Sphere);
            projectile.name = "Rift Boss Projectile";
            projectile.transform.position = origin.position + direction * 1.35f;
            projectile.transform.localScale = Vector3.one * 0.55f;
            Collider collider = projectile.GetComponent<Collider>();
            if (collider != null) collider.enabled = false;
            projectile.layer = 2;
            projectile.AddComponent<BossRiftProjectile>().Configure(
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

            bool rewarded = playerBossLedger != null &&
                playerBossLedger.MarkBossDefeated(definition.BossId, definition.ExperienceReward);
            if (!rewarded && target != null)
                target.GetComponentInParent<EchoesOfTheRift.Progression.PlayerProgression>()
                    ?.AddExperience(definition.ExperienceReward);
            QuestSignalBus.Publish("boss." + definition.RegionId + ".defeated", 1);
            enabled = false;
        }
    }
}