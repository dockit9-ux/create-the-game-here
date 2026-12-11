using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.InputSystem;
using EchoesOfTheRift.Combat;
using EchoesOfTheRift.Abilities;
using EchoesOfTheRift.Input;
using EchoesOfTheRift.Progression;
using EchoesOfTheRift.Transformations;
using EchoesOfTheRift.CameraSystem;
using EchoesOfTheRift.Pooling;

namespace EchoesOfTheRift.Player
{
    [DisallowMultipleComponent]
    public sealed class PlayerCombatController : MonoBehaviour
    {
        private const string LightActionName = "Gameplay/LightAttack";
        private const string HeavyActionName = "Gameplay/HeavyAttack";
        private const string DodgeActionName = "Gameplay/Dodge";
        private const string BlockActionName = "Gameplay/Block";

        [Header("Loadout")]
        [SerializeField] private WeaponDefinition equippedWeapon;
        [SerializeField] private Transform attackOrigin;
        [SerializeField] private LayerMask targetLayers = Physics.DefaultRaycastLayers;

        [Header("Actor")]
        [SerializeField] private CombatHealth ownHealth;
        [SerializeField] private EnergyResource energy;
        [SerializeField] private ThirdPersonPlayerMotor motor;
        [SerializeField] private StaminaResource stamina;
        [SerializeField, Min(0f)] private float heavyAttackStaminaCost = 18f;
        [SerializeField, Min(0f)] private float dodgeStaminaCost = 24f;
        [SerializeField, Min(0f)] private float blockStaminaPerSecond = 7f;
        [SerializeField] private TransformationController transformations;
        [SerializeField] private PlayerProgression progression;

        [Header("Ranged Combat")]
        [SerializeField] private GameObject bowProjectileVisualPrefab;
        [SerializeField, Min(0.1f)] private float bowProjectileSpeed = 34f;
        [SerializeField, Min(0.1f)] private float bowProjectileLifetime = 3.2f;
        [SerializeField, Min(0.01f)] private float bowProjectileCollisionRadius = 0.09f;
        [SerializeField, Min(0f)] private float bowProjectileKnockback = 1.2f;
        [SerializeField, Min(0f)] private float bowProjectileGravity = 9.81f;
        [SerializeField, Min(0.1f)] private float bowProjectileMuzzleOffset = 0.65f;
        [SerializeField, Min(0f)] private float bowAimHeightOffset = 0.65f;

        [Header("Weapon-specific combat")]
        [SerializeField, Min(0.02f)] private float dualBladeSecondStrikeDelay = 0.12f;
        [SerializeField, Range(0.1f, 0.9f)] private float dualBladeStrikeDamageMultiplier = 0.52f;
        [SerializeField, Min(0f)] private float dualBladeLateralOffset = 0.18f;
        [SerializeField, Min(1f)] private float greatswordSweepRadiusMultiplier = 1.45f;
        [SerializeField, Min(0f)] private float spearThrustReachBonus = 1.35f;
        [SerializeField, Range(0.1f, 1f)] private float spearThrustRadiusMultiplier = 0.58f;
        [SerializeField, Min(1f)] private float energyPulseRadiusMultiplier = 1.65f;
        [SerializeField, Min(0f)] private float energyPulseCenterHeight = 0.9f;

        [Header("Timing")]
        [SerializeField, Min(0.05f)] private float dodgeDuration = 0.2f;
        [SerializeField, Min(0.05f)] private float dodgeCooldown = 0.7f;
        [SerializeField, Min(0f)] private float dodgeSpeed = 8f;
        [SerializeField, Min(0f)] private float comboResetSeconds = 1.1f;
        [SerializeField, Min(0.05f)] private float comboBufferSeconds = 0.95f;

        [Header("Charged, sprint and aerial attacks")]
        [SerializeField, Min(0.05f)] private float minimumHeavyChargeSeconds = 0.22f;
        [SerializeField, Min(0.1f)] private float maximumHeavyChargeSeconds = 1.15f;
        [SerializeField, Min(1f)] private float maximumHeavyChargeDamageMultiplier = 1.8f;
        [SerializeField, Min(0f)] private float chargedHeavyAdditionalStaminaCost = 8f;
        [SerializeField, Min(1f)] private float sprintAttackDamageMultiplier = 1.16f;
        [SerializeField, Min(1f)] private float airborneAttackDamageMultiplier = 1.12f;
        [SerializeField, Min(1f)] private float sprintAttackReachMultiplier = 1.2f;
        [SerializeField, Min(0f)] private float aerialAttackHeightOffset = 0.38f;

        [Header("Input")]
        [SerializeField] private InputActionAsset inputActions;
        [SerializeField] private MobileTouchInput mobileInput;
        [SerializeField] private Animator animator;
        [SerializeField] private string lightAttackTrigger = "AttackLight";
        [SerializeField] private string heavyAttackTrigger = "AttackHeavy";

        private InputAction lightAction;
        private InputAction heavyAction;
        private InputAction dodgeAction;
        private InputAction blockAction;
        private const int MaxAttackOverlapColliders = 64;
        private readonly Collider[] overlapBuffer = new Collider[MaxAttackOverlapColliders];
        private readonly HashSet<CombatHealth> hitTargets = new HashSet<CombatHealth>();
        private bool overlapBufferSaturationReported;
        private bool attacking;
        private float nextDodgeTime;
        private float lastAttackTime;
        private int comboStep;
        private bool bufferedLightAttack;
        private bool bufferedHeavyAttack;
        private float bufferedHeavyChargeProgress;
        private float bufferedAttackExpires;
        private float heavyChargeStartedAt = -1f;
        private Coroutine dodgeRoutine;
        private Coroutine attackRoutine;
        private float temporaryDamageMultiplier = 1f;
        private float weaponUpgradeMultiplier = 1f;
        private float temporaryDamageUntil;
        private Transform lockedTarget;
        private bool hasBlockingVisualState;
        private bool lastBlockingVisualState;
        private Animator animationStateAnimator;
        private CombatHealth subscribedHealth;
        [SerializeField] private OrbitCameraRig feedbackCamera;

        public bool IsAttacking => attacking;
        public int ComboStep => comboStep;
        public WeaponDefinition EquippedWeapon => equippedWeapon;
        public bool IsHeavyCharging => heavyChargeStartedAt >= 0f;
        public float HeavyChargeProgress
        {
            get
            {
                if (!IsHeavyCharging) return 0f;
                float minimum = Mathf.Max(0.01f, minimumHeavyChargeSeconds);
                float maximum = Mathf.Max(minimum + 0.01f, maximumHeavyChargeSeconds);
                return Mathf.Clamp01((Time.time - heavyChargeStartedAt - minimum) / (maximum - minimum));
            }
        }

        private void Awake()
        {
            if (ownHealth == null) ownHealth = GetComponent<CombatHealth>();
            if (motor == null) motor = GetComponent<ThirdPersonPlayerMotor>();
            if (energy == null) energy = GetComponent<EnergyResource>();
            stamina = GetComponent<StaminaResource>();
            if (transformations == null) transformations = GetComponent<TransformationController>();
            if (progression == null) progression = GetComponent<PlayerProgression>();
            if (feedbackCamera == null && Camera.main != null)
                feedbackCamera = Camera.main.GetComponent<OrbitCameraRig>();
        }

        private void OnEnable()
        {
            CacheActions();
            BindHealthEvents();
            lightAction?.Enable();
            heavyAction?.Enable();
            dodgeAction?.Enable();
            blockAction?.Enable();
        }

        private void OnDisable()
        {
            lightAction?.Disable();
            heavyAction?.Disable();
            dodgeAction?.Disable();
            blockAction?.Disable();

            if (attackRoutine != null) StopCoroutine(attackRoutine);
            if (dodgeRoutine != null) StopCoroutine(dodgeRoutine);
            attackRoutine = null;
            dodgeRoutine = null;
            attacking = false;
            ClearBufferedAttacks();
            CancelHeavyCharge();
            if (ownHealth != null)
                ownHealth.SetGuarding(false);
            UnbindHealthEvents();
            hasBlockingVisualState = false;
        }

        public void Configure(InputActionAsset actions, WeaponDefinition weapon,
            CombatHealth health, EnergyResource energyResource, MobileTouchInput touchInput,
            TransformationController transformationController, OrbitCameraRig cameraRig = null)
        {
            inputActions = actions;
            equippedWeapon = weapon;
            ownHealth = health;
            energy = energyResource;
            mobileInput = touchInput;
            transformations = transformationController;
            if (cameraRig != null) feedbackCamera = cameraRig;
            if (!isActiveAndEnabled) return;

            OnDisable();
            CacheActions();
            BindHealthEvents();
            lightAction?.Enable();
            heavyAction?.Enable();
            dodgeAction?.Enable();
            blockAction?.Enable();
        }

        public void SetLockedTarget(Transform value) { lockedTarget = value; }

        private void BindHealthEvents()
        {
            if (subscribedHealth == ownHealth)
                return;

            UnbindHealthEvents();
            subscribedHealth = ownHealth;
            if (subscribedHealth == null)
                return;

            subscribedHealth.PerfectParried += HandlePerfectParry;
            subscribedHealth.Damaged += HandlePlayerDamaged;
            subscribedHealth.Died += HandlePlayerDied;
        }

        private void UnbindHealthEvents()
        {
            if (subscribedHealth == null)
                return;

            subscribedHealth.PerfectParried -= HandlePerfectParry;
            subscribedHealth.Damaged -= HandlePlayerDamaged;
            subscribedHealth.Died -= HandlePlayerDied;
            subscribedHealth = null;
        }

        private void HandlePlayerDamaged(DamageInfo damage)
        {
            if (ownHealth != null && ownHealth.IsAlive)
                TriggerAnimation("HitReact");
        }

        private void HandlePlayerDied()
        {
            SetBooleanAnimationParameter("Block", false);
            TriggerAnimation("Defeat");
        }

        private void HandlePerfectParry(GameObject attacker)
        {
            TriggerAnimation("Parry");
            if (attacker != null)
            {
                attacker.GetComponentInParent<EchoesOfTheRift.AI.EnemyBrain>()?.ApplyStagger(0.9f);
                attacker.GetComponentInParent<EchoesOfTheRift.Bosses.BossBrain>()?.ApplyStagger(0.65f);
            }
            energy?.Restore(12f);
            feedbackCamera?.AddCameraShake(0.08f, 0.11f);
        }

        public bool EquipWeapon(WeaponDefinition weapon)
        {
            if (weapon == null || attacking) return false;
            equippedWeapon = weapon;
            return true;
        }

        public void SetWeaponUpgradeMultiplier(float multiplier)
        {
            weaponUpgradeMultiplier = Mathf.Clamp(multiplier, 1f, 2f);
        }

        private void CacheActions()
        {
            lightAction = inputActions != null ? inputActions.FindAction(LightActionName, false) : null;
            heavyAction = inputActions != null ? inputActions.FindAction(HeavyActionName, false) : null;
            dodgeAction = inputActions != null ? inputActions.FindAction(DodgeActionName, false) : null;
            blockAction = inputActions != null ? inputActions.FindAction(BlockActionName, false) : null;
        }

        public void ApplyTemporaryDamageMultiplier(float multiplier, float duration)
        {
            if (duration <= 0f) return;
            temporaryDamageMultiplier = Mathf.Max(temporaryDamageMultiplier, Mathf.Max(1f, multiplier));
            temporaryDamageUntil = Mathf.Max(temporaryDamageUntil, Time.time + duration);
        }

        private void Update()
        {
            if (Time.time >= temporaryDamageUntil) temporaryDamageMultiplier = 1f;
            if (Time.timeScale <= 0f || ownHealth == null || !ownHealth.IsAlive)
            {
                CancelHeavyCharge();
                ClearBufferedAttacks();
                if (mobileInput != null)
                {
                    mobileInput.ConsumeHeavyPressed();
                    mobileInput.ConsumeHeavyReleased();
                    mobileInput.ConsumeHeavyCancelled();
                }
                return;
            }

            bool blocking = blockAction != null && blockAction.IsPressed();
            if (mobileInput != null) blocking |= mobileInput.IsBlockHeld;
            if (blocking && stamina != null &&
                !stamina.TrySpend(blockStaminaPerSecond * Time.deltaTime))
                blocking = false;
            ownHealth.SetGuarding(blocking);
            SetBooleanAnimationParameter("Block", blocking);
            if (lockedTarget != null)
            {
                CombatHealth targetHealth = lockedTarget.GetComponentInParent<CombatHealth>();
                if (targetHealth == null || !targetHealth.IsAlive)
                    SetLockedTarget(null);
                else
                {
                    Vector3 direction = lockedTarget.position - transform.position;
                    direction.y = 0f;
                    if (direction.sqrMagnitude > 0.01f)
                    {
                        Quaternion facing = Quaternion.LookRotation(direction.normalized, Vector3.up);
                        transform.rotation = Quaternion.RotateTowards(transform.rotation, facing, 900f * Time.deltaTime);
                    }
                }
            }

            bool lightPressed = lightAction != null && lightAction.WasPressedThisFrame();
            bool heavyPressed = heavyAction != null && heavyAction.WasPressedThisFrame();
            bool heavyReleased = heavyAction != null && heavyAction.WasReleasedThisFrame();
            bool heavyCancelled = false;
            bool dodgePressed = dodgeAction != null && dodgeAction.WasPressedThisFrame();

            if (mobileInput != null)
            {
                lightPressed |= mobileInput.ConsumeLightPressed();
                heavyPressed |= mobileInput.ConsumeHeavyPressed();
                heavyReleased |= mobileInput.ConsumeHeavyReleased();
                heavyCancelled = mobileInput.ConsumeHeavyCancelled();
                dodgePressed |= mobileInput.ConsumeDodgePressed();
            }

            if (heavyPressed && !IsHeavyCharging)
                heavyChargeStartedAt = Time.time;
            if (heavyCancelled)
            {
                CancelHeavyCharge();
                ClearBufferedAttacks();
            }
            else if (lightPressed && IsHeavyCharging)
            {
                CancelHeavyCharge();
            }

            bool heavyAttackRequested = false;
            float heavyChargeProgress = 0f;
            if (!heavyCancelled && heavyReleased && IsHeavyCharging)
            {
                heavyChargeProgress = FinishHeavyCharge();
                heavyAttackRequested = true;
            }

            if (dodgePressed)
            {
                TryDodge();
                if (IsHeavyCharging) CancelHeavyCharge();
                ClearBufferedAttacks();
                heavyAttackRequested = false;
            }

            if (attacking)
            {
                if (heavyAttackRequested) BufferAttack(true, heavyChargeProgress);
                else if (lightPressed) BufferAttack(false);
                return;
            }

            if (TryStartBufferedAttack()) return;
            if (heavyAttackRequested) TryAttack(true, heavyChargeProgress);
            else if (lightPressed) TryAttack(false);
        }

        private void TryAttack(bool heavy, float chargeProgress = 0f)
        {
            if (equippedWeapon == null || attacking) return;
            float boundedCharge = heavy ? Mathf.Clamp01(chargeProgress) : 0f;
            float additionalStamina = boundedCharge * Mathf.Max(0f, chargedHeavyAdditionalStaminaCost);
            if (heavy && stamina != null &&
                !stamina.TrySpend(heavyAttackStaminaCost + additionalStamina))
                return;

            if (!heavy && Time.time - lastAttackTime <= comboResetSeconds)
                comboStep = comboStep % GetMaximumComboSteps() + 1;
            else
                comboStep = 1;

            float chargedDamageMultiplier = heavy
                ? Mathf.Lerp(1f, Mathf.Max(1f, maximumHeavyChargeDamageMultiplier), boundedCharge)
                : 1f;
            bool sprintAttack = motor != null && motor.IsSprinting;
            bool aerialAttack = motor != null && !motor.IsGrounded;
            float damageScale = chargedDamageMultiplier;
            if (sprintAttack) damageScale *= Mathf.Max(1f, sprintAttackDamageMultiplier);
            if (aerialAttack) damageScale *= Mathf.Max(1f, airborneAttackDamageMultiplier);
            float reachMultiplier = sprintAttack ? Mathf.Max(1f, sprintAttackReachMultiplier) : 1f;
            float heightOffset = aerialAttack ? Mathf.Max(0f, aerialAttackHeightOffset) : 0f;
            int attackContext = aerialAttack ? (sprintAttack ? 3 : 2) : sprintAttack ? 1 : 0;

            lastAttackTime = Time.time;
            attackRoutine = StartCoroutine(AttackSequence(heavy, comboStep,
                damageScale, reachMultiplier, heightOffset, boundedCharge, attackContext));
        }

        private IEnumerator AttackSequence(bool heavy, int step, float damageScale,
            float reachMultiplier, float heightOffset, float chargeProgress, int attackContext)
        {
            ResolveAnimator();
            attacking = true;
            if (equippedWeapon != null)
            {
                SetIntegerAnimationParameter("WeaponCategory", (int)equippedWeapon.Category);
                SetIntegerAnimationParameter("ComboStep", step);
                SetIntegerAnimationParameter("AttackStyle", GetAttackStyleParameter());
                SetIntegerAnimationParameter("AttackHeavy", heavy ? 1 : 0);
                SetIntegerAnimationParameter("AttackContext", attackContext);
                SetFloatAnimationParameter("AttackCharge", chargeProgress);
            }
            TriggerAnimation(heavy ? heavyAttackTrigger : lightAttackTrigger);

            WeaponCategory category = equippedWeapon.Category;
            float windup = heavy ? equippedWeapon.HeavyWindup : equippedWeapon.LightWindup;
            float recovery = heavy ? equippedWeapon.HeavyRecovery : equippedWeapon.LightRecovery;
            if (windup > 0f) yield return new WaitForSeconds(windup);

            // Dual blades are two independently hittable, fast slashes rather than one generic sphere.
            float activeWindow = Mathf.Max(0.02f,
                heavy ? equippedWeapon.HeavyActiveSeconds : equippedWeapon.LightActiveSeconds);

            if (category == WeaponCategory.DualBlades && !heavy)
            {
                float strikeWindow = activeWindow * 0.5f;
                yield return ApplyAttackWindow(false, step,
                    damageScale * dualBladeStrikeDamageMultiplier,
                    -dualBladeLateralOffset, reachMultiplier, heightOffset, strikeWindow);

                if (dualBladeSecondStrikeDelay > 0f)
                    yield return new WaitForSeconds(dualBladeSecondStrikeDelay);

                if (ownHealth != null && ownHealth.IsAlive)
                    yield return ApplyAttackWindow(false, step,
                        damageScale * dualBladeStrikeDamageMultiplier,
                        dualBladeLateralOffset, reachMultiplier, heightOffset, strikeWindow);
            }
            else if (category == WeaponCategory.Bow)
            {
                // A bow input creates exactly one projectile; it must never repeat per active frame.
                ApplyAttackDamage(heavy, step, damageScale, 0f, reachMultiplier, heightOffset);
            }
            else
            {
                yield return ApplyAttackWindow(heavy, step, damageScale,
                    0f, reachMultiplier, heightOffset, activeWindow);
            }

            if (recovery > 0f) yield return new WaitForSeconds(recovery);
            SetFloatAnimationParameter("AttackCharge", 0f);
            SetIntegerAnimationParameter("AttackContext", 0);
            attacking = false;
            attackRoutine = null;
            TryStartBufferedAttack();
        }

        private IEnumerator ApplyAttackWindow(bool heavy, int step, float damageScale,
            float lateralOffset, float reachMultiplier, float heightOffset, float activeSeconds)
        {
            // Deduplicate by CombatHealth for the entire swing, not just one frame/query.
            hitTargets.Clear();
            float duration = Mathf.Max(0.02f, activeSeconds);
            float elapsed = 0f;

            while (elapsed < duration)
            {
                if (ownHealth == null || !ownHealth.IsAlive)
                    yield break;

                if (Time.timeScale > 0f)
                {
                    ApplyAttackDamage(heavy, step, damageScale,
                        lateralOffset, reachMultiplier, heightOffset);
                    elapsed += Time.deltaTime;
                }

                // While paused, neither apply hits nor consume the active window.
                yield return null;
            }
        }

        private void ApplyAttackDamage(bool heavy, int step, float damageScale = 1f,
            float lateralOffset = 0f, float reachMultiplier = 1f, float heightOffset = 0f)
        {
            if (equippedWeapon == null) return;

            Transform origin = attackOrigin != null ? attackOrigin : transform;
            WeaponCategory category = equippedWeapon.Category;
            float comboMultiplier = heavy ? 1.35f : GetLightComboMultiplier(step);
            float damage = (heavy ? equippedWeapon.HeavyDamage : equippedWeapon.LightDamage) * comboMultiplier;
            if (transformations != null) damage *= transformations.DamageMultiplier;
            if (progression != null) damage *= progression.DamageMultiplier;
            damage *= weaponUpgradeMultiplier;
            damage *= temporaryDamageMultiplier;
            damage *= Mathf.Max(0f, damageScale);

            // Bow attacks resolve through a separate ballistic projectile and never a melee query.
            if (equippedWeapon.Category == WeaponCategory.Bow)
            {
                Vector3 aimDirection = origin.forward;
                if (lockedTarget != null)
                {
                    float targetDistance = Vector3.Distance(origin.position, lockedTarget.position);
                    float estimatedFlightTime = targetDistance / Mathf.Max(0.1f, bowProjectileSpeed);
                    float gravityCompensation = 0.5f * bowProjectileGravity *
                        estimatedFlightTime * estimatedFlightTime;
                    gravityCompensation = Mathf.Min(gravityCompensation, Mathf.Max(0.25f, targetDistance * 0.35f));
                    Vector3 targetPoint = lockedTarget.position +
                        Vector3.up * (bowAimHeightOffset + gravityCompensation);
                    Vector3 toTarget = targetPoint - origin.position;
                    if (toTarget.sqrMagnitude > 0.01f)
                        aimDirection = toTarget.normalized;
                }

                LaunchBowProjectile(origin.position + Vector3.up * heightOffset +
                    aimDirection * (bowProjectileMuzzleOffset * reachMultiplier), aimDirection, damage);
                return;
            }

            Vector3 attackDirection = transform.forward;
            if (lockedTarget != null)
            {
                Vector3 direction = lockedTarget.position - transform.position;
                direction.y = 0f;
                if (direction.sqrMagnitude > 0.01f)
                    attackDirection = direction.normalized;
            }

            Vector3 lateral = Vector3.Cross(Vector3.up, attackDirection).normalized;
            Vector3 shiftedOrigin = origin.position + lateral * lateralOffset;
            bool wideGreatswordSweep = category == WeaponCategory.Greatsword;
            bool radialEnergyPulse = category == WeaponCategory.EnergyWeapon && heavy;
            bool spearThrust = category == WeaponCategory.Spear;

            Vector3 center;
            int count;
            if (spearThrust)
            {
                // A spear is a long, narrow thrust capsule, not a short circular melee hitbox.
                Vector3 point0 = shiftedOrigin + Vector3.up * heightOffset + attackDirection * (0.2f * reachMultiplier);
                Vector3 point1 = shiftedOrigin + Vector3.up * heightOffset +
                    attackDirection * ((equippedWeapon.AttackReach + spearThrustReachBonus) * reachMultiplier);
                float thrustRadius = equippedWeapon.AttackRadius * spearThrustRadiusMultiplier;
                center = (point0 + point1) * 0.5f;
                count = Physics.OverlapCapsuleNonAlloc(point0, point1, thrustRadius,
                    overlapBuffer, targetLayers, QueryTriggerInteraction.Ignore);
            }
            else
            {
                float reach = equippedWeapon.AttackReach;
                float radius = equippedWeapon.AttackRadius;
                if (wideGreatswordSweep)
                    radius *= greatswordSweepRadiusMultiplier;
                else if (radialEnergyPulse)
                    radius *= energyPulseRadiusMultiplier;

                center = radialEnergyPulse
                    ? transform.position + Vector3.up * (energyPulseCenterHeight + heightOffset)
                    : shiftedOrigin + Vector3.up * heightOffset + attackDirection * (reach * reachMultiplier);

                // Greatswords cover a broad frontal arc; energy heavy attacks pulse around the player.
                count = Physics.OverlapSphereNonAlloc(center, radius,
                    overlapBuffer, targetLayers, QueryTriggerInteraction.Ignore);
            }

            if (count >= overlapBuffer.Length && !overlapBufferSaturationReported)
            {
                overlapBufferSaturationReported = true;
                Debug.LogWarning(
                    "Player attack overlap buffer reached capacity; increase the buffer or review target collider density.",
                    this);
            }

            for (int index = 0; index < count; index++)
            {
                Collider targetCollider = overlapBuffer[index];
                if (targetCollider == null) continue;

                CombatHealth target = targetCollider.GetComponentInParent<CombatHealth>();
                if (target == null || target == ownHealth || !target.IsAlive || hitTargets.Contains(target))
                    continue;

                Vector3 toTarget = target.transform.position - transform.position;
                float forwardDot = toTarget.sqrMagnitude > 0.001f
                    ? Vector3.Dot(attackDirection, toTarget.normalized)
                    : 1f;

                if (!radialEnergyPulse)
                {
                    float minimumForwardDot = wideGreatswordSweep ? -0.18f :
                        spearThrust ? 0.28f : -0.08f;
                    if (forwardDot < minimumForwardDot)
                        continue;
                }

                hitTargets.Add(target);
                Vector3 impactPoint = targetCollider.ClosestPoint(center);
                target.ReceiveDamage(new DamageInfo(damage, impactPoint, attackDirection, gameObject));
                feedbackCamera?.AddCameraShake(0.045f, 0.075f);
                if (energy != null) energy.Restore(equippedWeapon.EnergyPerHit);
            }

            for (int index = 0; index < count; index++)
                overlapBuffer[index] = null;
        }

        private int GetAttackStyleParameter()
        {
            if (equippedWeapon == null) return 0;
            switch (equippedWeapon.Category)
            {
                case WeaponCategory.DualBlades: return 1;
                case WeaponCategory.Greatsword: return 2;
                case WeaponCategory.Spear: return 3;
                case WeaponCategory.Bow: return 4;
                case WeaponCategory.EnergyWeapon: return 5;
                default: return 0;
            }
        }

        private void LaunchBowProjectile(Vector3 spawnPosition, Vector3 direction, float damage)
        {
            if (direction.sqrMagnitude < 0.0001f)
                direction = transform.forward;
            direction.Normalize();

            Quaternion rotation = Quaternion.LookRotation(direction, Vector3.up);
            GameObject projectileObject = bowProjectileVisualPrefab != null
                ? RuntimeObjectPool.Spawn(bowProjectileVisualPrefab, spawnPosition, rotation)
                : CreateBowArrowPlaceholder(spawnPosition, rotation);

            projectileObject.name = "Bow Arrow Projectile";
            SetLayerRecursively(projectileObject.transform, 2); // Ignore Raycast; the scripted sweep handles impacts.
            Collider[] visualColliders = projectileObject.GetComponentsInChildren<Collider>(true);
            for (int index = 0; index < visualColliders.Length; index++)
                if (visualColliders[index] != null) visualColliders[index].enabled = false;

            RiftAbilityProjectile flight = projectileObject.GetComponent<RiftAbilityProjectile>();
            if (flight == null)
                flight = projectileObject.AddComponent<RiftAbilityProjectile>();

            flight.Initialize(gameObject, ownHealth, direction,
                bowProjectileSpeed, damage, bowProjectileKnockback,
                bowProjectileLifetime, 0, targetLayers, energy,
                equippedWeapon != null ? equippedWeapon.EnergyPerHit : 0f,
                bowProjectileCollisionRadius, bowProjectileGravity);
        }

        private static GameObject CreateBowArrowPlaceholder(Vector3 position, Quaternion rotation)
        {
            var arrowRoot = new GameObject("Bow Arrow Visual - Placeholder");
            arrowRoot.transform.SetPositionAndRotation(position, rotation);

            GameObject shaft = GameObject.CreatePrimitive(PrimitiveType.Capsule);
            shaft.name = "Arrow Shaft - Placeholder";
            shaft.transform.SetParent(arrowRoot.transform, false);
            shaft.transform.localPosition = Vector3.zero;
            // The built-in capsule is Y-aligned; rotate its long axis onto the projectile's Z/forward axis.
            shaft.transform.localRotation = Quaternion.Euler(90f, 0f, 0f);
            shaft.transform.localScale = new Vector3(0.035f, 0.30f, 0.035f);

            GameObject arrowHead = GameObject.CreatePrimitive(PrimitiveType.Sphere);
            arrowHead.name = "Arrow Head - Placeholder";
            arrowHead.transform.SetParent(arrowRoot.transform, false);
            arrowHead.transform.localPosition = new Vector3(0f, 0f, 0.30f);
            arrowHead.transform.localScale = new Vector3(0.075f, 0.075f, 0.11f);

            return arrowRoot;
        }

        private static void SetLayerRecursively(Transform root, int layer)
        {
            root.gameObject.layer = layer;
            for (int index = 0; index < root.childCount; index++)
                SetLayerRecursively(root.GetChild(index), layer);
        }

        private void TryDodge()
        {
            if (Time.time < nextDodgeTime || motor == null || motor.Controller == null) return;
            if (stamina != null && !stamina.TrySpend(dodgeStaminaCost)) return;

            nextDodgeTime = Time.time + dodgeCooldown;
            Vector3 direction = motor.DesiredMoveDirection.sqrMagnitude > 0.05f
                ? motor.DesiredMoveDirection.normalized
                : transform.forward;

            if (ownHealth != null) ownHealth.SetInvulnerableFor(dodgeDuration);
            TriggerAnimation("Dodge");
            if (dodgeRoutine != null) StopCoroutine(dodgeRoutine);
            dodgeRoutine = StartCoroutine(DodgeSequence(direction));
        }

        private IEnumerator DodgeSequence(Vector3 direction)
        {
            float elapsed = 0f;
            while (elapsed < dodgeDuration)
            {
                if (motor == null || motor.Controller == null || !motor.Controller.enabled)
                    break;

                motor.Controller.Move(direction * dodgeSpeed * Time.deltaTime);
                elapsed += Time.deltaTime;
                yield return null;
            }
            dodgeRoutine = null;
        }

        private int GetMaximumComboSteps()
        {
            if (equippedWeapon == null) return 3;
            switch (equippedWeapon.Category)
            {
                case WeaponCategory.DualBlades: return 4;
                case WeaponCategory.Greatsword: return 2;
                case WeaponCategory.Bow: return 1;
                default: return 3;
            }
        }

        private float GetLightComboMultiplier(int step)
        {
            switch (equippedWeapon != null ? equippedWeapon.Category : WeaponCategory.SingleSword)
            {
                case WeaponCategory.DualBlades:
                    return step == 1 ? 0.86f : step == 2 ? 0.94f : step == 3 ? 1.05f : 1.18f;
                case WeaponCategory.Greatsword:
                    return step == 1 ? 1.05f : 1.45f;
                case WeaponCategory.Spear:
                    return 0.95f + (step - 1) * 0.16f;
                case WeaponCategory.EnergyWeapon:
                    return 1f + (step - 1) * 0.18f;
                default:
                    return 1f + (step - 1) * 0.12f;
            }
        }

        // Compatibility: BufferAttack(true) remains an uncharged heavy-buffer entry point.
        private void BufferAttack(bool heavy)
        {
            BufferAttack(heavy, 0f);
        }

        private void BufferAttack(bool heavy, float chargeProgress)
        {
            bufferedHeavyAttack = heavy;
            bufferedLightAttack = !heavy;
            bufferedHeavyChargeProgress = heavy ? Mathf.Clamp01(chargeProgress) : 0f;
            bufferedAttackExpires = Time.time + Mathf.Max(0.05f, comboBufferSeconds);
        }

        private bool TryStartBufferedAttack()
        {
            if (!bufferedLightAttack && !bufferedHeavyAttack) return false;
            if (Time.time > bufferedAttackExpires)
            {
                ClearBufferedAttacks();
                return false;
            }

            bool heavy = bufferedHeavyAttack;
            float chargeProgress = bufferedHeavyChargeProgress;
            ClearBufferedAttacks();
            TryAttack(heavy, chargeProgress);
            return attacking;
        }

        private void ClearBufferedAttacks()
        {
            bufferedLightAttack = false;
            bufferedHeavyAttack = false;
            bufferedHeavyChargeProgress = 0f;
            bufferedAttackExpires = 0f;
        }

        private void SetIntegerAnimationParameter(string parameterName, int value)
        {
            ResolveAnimator();
            if (animator == null || string.IsNullOrEmpty(parameterName)) return;
            AnimatorControllerParameter[] parameters = animator.parameters;
            for (int index = 0; index < parameters.Length; index++)
            {
                if (parameters[index].name == parameterName &&
                    parameters[index].type == AnimatorControllerParameterType.Int)
                {
                    animator.SetInteger(parameterName, value);
                    return;
                }
            }
        }

        private float FinishHeavyCharge()
        {
            if (!IsHeavyCharging) return 0f;
            float minimum = Mathf.Max(0.01f, minimumHeavyChargeSeconds);
            float maximum = Mathf.Max(minimum + 0.01f, maximumHeavyChargeSeconds);
            float heldSeconds = Mathf.Clamp(Time.time - heavyChargeStartedAt, 0f, maximum);
            heavyChargeStartedAt = -1f;
            return Mathf.Clamp01((heldSeconds - minimum) / (maximum - minimum));
        }

        private void CancelHeavyCharge()
        {
            heavyChargeStartedAt = -1f;
        }

        private void OnApplicationFocus(bool hasFocus)
        {
            if (!hasFocus)
            {
                CancelHeavyCharge();
                ClearBufferedAttacks();
            }
        }

        private void OnApplicationPause(bool paused)
        {
            if (paused)
            {
                CancelHeavyCharge();
                ClearBufferedAttacks();
            }
        }

        private void SetBooleanAnimationParameter(string parameterName, bool value)
        {
            ResolveAnimator();
            if (animator == null || string.IsNullOrEmpty(parameterName)) return;
            if (animationStateAnimator != animator)
            {
                animationStateAnimator = animator;
                hasBlockingVisualState = false;
            }

            if (parameterName == "Block")
            {
                if (hasBlockingVisualState && lastBlockingVisualState == value)
                    return;
                hasBlockingVisualState = true;
                lastBlockingVisualState = value;
            }
            AnimatorControllerParameter[] parameters = animator.parameters;
            for (int index = 0; index < parameters.Length; index++)
            {
                if (parameters[index].name == parameterName &&
                    parameters[index].type == AnimatorControllerParameterType.Bool)
                {
                    animator.SetBool(parameterName, value);
                    return;
                }
            }
        }

        private void SetFloatAnimationParameter(string parameterName, float value)
        {
            ResolveAnimator();
            if (animator == null || string.IsNullOrEmpty(parameterName)) return;
            AnimatorControllerParameter[] parameters = animator.parameters;
            for (int index = 0; index < parameters.Length; index++)
            {
                if (parameters[index].name == parameterName &&
                    parameters[index].type == AnimatorControllerParameterType.Float)
                {
                    animator.SetFloat(parameterName, value);
                    return;
                }
            }
        }

        private void TriggerAnimation(string parameterName)
        {
            ResolveAnimator();
            if (animator == null || string.IsNullOrEmpty(parameterName)) return;
            AnimatorControllerParameter[] parameters = animator.parameters;
            for (int index = 0; index < parameters.Length; index++)
            {
                if (parameters[index].name == parameterName &&
                    parameters[index].type == AnimatorControllerParameterType.Trigger)
                {
                    animator.SetTrigger(parameterName);
                    return;
                }
            }
        }

        private void ResolveAnimator()
        {
            if (transformations != null)
            {
                TransformationVisualSet visualSet = transformations.GetComponent<TransformationVisualSet>();
                if (visualSet != null)
                {
                    // A null Animator means the procedural base hero is active; do not accidentally
                    // drive one of the four intentionally hidden transformation rigs.
                    animator = visualSet.ActiveAnimator;
                    return;
                }
            }

            if (animator == null)
                animator = GetComponentInChildren<Animator>(true);
        }

        private void OnDrawGizmosSelected()
        {
            if (equippedWeapon == null) return;
            Transform origin = attackOrigin != null ? attackOrigin : transform;
            Gizmos.color = new Color(1f, 0.35f, 0.12f, 0.45f);
            Gizmos.DrawWireSphere(origin.position + transform.forward * equippedWeapon.AttackReach,
                equippedWeapon.AttackRadius);
        }
    }
}