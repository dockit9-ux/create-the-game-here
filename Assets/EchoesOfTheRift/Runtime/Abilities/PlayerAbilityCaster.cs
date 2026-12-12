using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.InputSystem;
using EchoesOfTheRift.Combat;
using EchoesOfTheRift.Input;
using EchoesOfTheRift.Player;
using EchoesOfTheRift.Progression;
using EchoesOfTheRift.Transformations;
using EchoesOfTheRift.Pooling;

namespace EchoesOfTheRift.Abilities
{
    [DisallowMultipleComponent]
    public sealed class PlayerAbilityCaster : MonoBehaviour
    {
        private const string AbilityActionName = "Gameplay/Ability";
        private const string SecondaryAbilityActionName = "Gameplay/SecondaryAbility";
        private const string CycleAbilityActionName = "Gameplay/CycleAbility";

        [Header("Loadout")]
        [SerializeField] private AbilityDefinition defaultAbility;
        [SerializeField] private AbilityDefinition secondaryAbility;
        [SerializeField] private AbilityDefinition[] techniqueCatalogue;
        [SerializeField] private Transform castOrigin;

        [Header("Actor")]
        [SerializeField] private EnergyResource energy;
        [SerializeField] private CombatHealth ownHealth;
        [SerializeField] private TransformationController transformations;
        [SerializeField] private PlayerProgression progression;
        [SerializeField] private PlayerCombatController combatController;

        [Header("Input and targeting")]
        [SerializeField] private InputActionAsset inputActions;
        [SerializeField] private MobileTouchInput mobileInput;
        [SerializeField] private LayerMask targetLayers = Physics.DefaultRaycastLayers;

        private readonly Collider[] overlapBuffer = new Collider[48];
        private readonly HashSet<CombatHealth> damagedTargets = new HashSet<CombatHealth>();
        private InputAction abilityAction;
        private InputAction secondaryAbilityAction;
        private InputAction cycleAbilityAction;
        private int selectedTechniqueIndex;
        private AudioSource audioSource;
        private float nextPrimaryCastTime;
        private float nextSecondaryCastTime;
        public string CurrentSecondaryAbilityName => secondaryAbility != null ? secondaryAbility.DisplayName : string.Empty;

        private void Awake()
        {
            if (energy == null) energy = GetComponent<EnergyResource>();
            if (ownHealth == null) ownHealth = GetComponent<CombatHealth>();
            if (transformations == null) transformations = GetComponent<TransformationController>();
            if (progression == null) progression = GetComponent<PlayerProgression>();
            if (combatController == null) combatController = GetComponent<PlayerCombatController>();
            if (castOrigin == null) castOrigin = transform;
            audioSource = GetComponent<AudioSource>();
        }

        private void OnEnable()
        {
            CacheActions();
            abilityAction?.Enable();
            secondaryAbilityAction?.Enable();
            cycleAbilityAction?.Enable();
        }

        private void OnDisable()
        {
            abilityAction?.Disable();
            secondaryAbilityAction?.Disable();
            cycleAbilityAction?.Disable();
        }

        public void Configure(AbilityDefinition ability, EnergyResource resource,
            CombatHealth actorHealth, TransformationController formController,
            InputActionAsset actions, MobileTouchInput touchInput, Transform origin = null,
            AbilityDefinition secondary = null, AbilityDefinition[] techniqueCatalogue = null)
        {
            defaultAbility = ability;
            secondaryAbility = secondary;
            this.techniqueCatalogue = techniqueCatalogue;
            selectedTechniqueIndex = FindTechniqueIndex(secondary);
            energy = resource;
            ownHealth = actorHealth;
            transformations = formController;
            inputActions = actions;
            mobileInput = touchInput;
            if (origin != null) castOrigin = origin;

            if (!isActiveAndEnabled) return;
            abilityAction?.Disable();
            secondaryAbilityAction?.Disable();
            cycleAbilityAction?.Disable();
            CacheActions();
            abilityAction?.Enable();
            secondaryAbilityAction?.Enable();
            cycleAbilityAction?.Enable();
        }

        private void CacheActions()
        {
            abilityAction = inputActions != null
                ? inputActions.FindAction(AbilityActionName, false) : null;
            secondaryAbilityAction = inputActions != null
                ? inputActions.FindAction(SecondaryAbilityActionName, false) : null;
            cycleAbilityAction = inputActions != null
                ? inputActions.FindAction(CycleAbilityActionName, false) : null;
        }

        private void Update()
        {
            bool primaryPressed = abilityAction != null && abilityAction.WasPressedThisFrame();
            bool secondaryPressed = secondaryAbilityAction != null &&
                                    secondaryAbilityAction.WasPressedThisFrame();

            if (mobileInput != null)
            {
                primaryPressed |= mobileInput.ConsumeAbilityPressed();
                secondaryPressed |= mobileInput.ConsumeSecondaryAbilityPressed();
            }

            bool cyclePressed = cycleAbilityAction != null && cycleAbilityAction.WasPressedThisFrame();
            if (mobileInput != null) cyclePressed |= mobileInput.ConsumeCycleAbilityPressed();
            if (cyclePressed) CycleSecondaryAbility();
            if (primaryPressed) TryCast();
            if (secondaryPressed) TryCastSecondary();
        }

        public bool TryCast()
        {
            AbilityDefinition ability = transformations != null && transformations.ActiveAbility != null
                ? transformations.ActiveAbility : defaultAbility;
            if (!Cast(ability, ref nextPrimaryCastTime))
                return false;

            TriggerVisualAnimation(
                transformations != null && transformations.CurrentForm != null
                    ? "Signature" : "Cast");
            return true;
        }

        public bool TryCastSecondary()
        {
            if (!Cast(secondaryAbility, ref nextSecondaryCastTime))
                return false;

            TriggerVisualAnimation("Cast");
            return true;
        }

        private void TriggerVisualAnimation(string parameterName)
        {
            TransformationVisualSet visualSet = transformations != null
                ? transformations.GetComponent<TransformationVisualSet>()
                : GetComponent<TransformationVisualSet>();
            Animator targetAnimator = visualSet != null ? visualSet.ActiveAnimator : null;
            if (targetAnimator == null)
                return;

            AnimatorControllerParameter[] parameters = targetAnimator.parameters;
            for (int index = 0; index < parameters.Length; index++)
            {
                if (parameters[index].name != parameterName ||
                    parameters[index].type != AnimatorControllerParameterType.Trigger)
                    continue;

                targetAnimator.ResetTrigger(parameterName);
                targetAnimator.SetTrigger(parameterName);
                return;
            }
        }

        public bool CycleSecondaryAbility(int direction = 1)
        {
            if (techniqueCatalogue == null || techniqueCatalogue.Length == 0) return false;
            for (int attempt = 0; attempt < techniqueCatalogue.Length; attempt++)
            {
                selectedTechniqueIndex = (selectedTechniqueIndex + (direction >= 0 ? 1 : -1) +
                    techniqueCatalogue.Length) % techniqueCatalogue.Length;
                AbilityDefinition candidate = techniqueCatalogue[selectedTechniqueIndex];
                if (candidate == null) continue;
                secondaryAbility = candidate;
                return true;
            }
            return false;
        }

        private int FindTechniqueIndex(AbilityDefinition selected)
        {
            if (techniqueCatalogue == null || selected == null) return 0;
            for (int index = 0; index < techniqueCatalogue.Length; index++)
                if (techniqueCatalogue[index] == selected) return index;
            return 0;
        }

        private bool Cast(AbilityDefinition ability, ref float nextCastTime)
        {
            if (ability == null || energy == null || Time.time < nextCastTime) return false;
            if (ownHealth != null && !ownHealth.IsAlive) return false;
            if (!energy.TrySpend(ability.EnergyCost)) return false;

            nextCastTime = Time.time + ability.CooldownSeconds;
            Transform origin = castOrigin != null ? castOrigin : transform;
            Vector3 forwardCenter = origin.position + origin.forward * ability.ForwardOffset;
            float damageMultiplier = transformations != null ? transformations.DamageMultiplier : 1f;
            if (progression != null) damageMultiplier *= progression.DamageMultiplier;

            PlayCastPresentation(ability, forwardCenter, origin.rotation);

            switch (ability.Behavior)
            {
                case AbilityBehavior.Projectile:
                case AbilityBehavior.PiercingProjectile:
                    SpawnProjectile(ability, origin, damageMultiplier);
                    break;

                case AbilityBehavior.DashStrike:
                    CharacterController controller = GetComponent<CharacterController>();
                    if (controller != null && controller.enabled)
                        controller.Move(origin.forward * ability.DashDistance);
                    else
                        transform.position += origin.forward * ability.DashDistance;
                    ownHealth?.SetInvulnerableFor(0.18f);
                    DamageArea(ability, transform.position + origin.forward * ability.ForwardOffset,
                        damageMultiplier, false);
                    break;

                case AbilityBehavior.WeaponEnhancement:
                    if (combatController == null) return false;
                    combatController.ApplyTemporaryDamageMultiplier(
                        ability.WeaponDamageMultiplier, ability.BuffDuration);
                    break;

                case AbilityBehavior.GroundShockwave:
                    Vector3 groundCenter = forwardCenter;
                    groundCenter.y = transform.position.y + 0.25f;
                    DamageArea(ability, groundCenter, damageMultiplier, false);
                    break;

                case AbilityBehavior.RadialBurst:
                    DamageArea(ability, transform.position, damageMultiplier, false);
                    break;

                case AbilityBehavior.DelayedImpact:
                    StartCoroutine(ResolveDelayedImpact(ability, forwardCenter, damageMultiplier));
                    break;

                default:
                    DamageArea(ability, forwardCenter, damageMultiplier, true);
                    break;
            }

            return true;
        }

        private void PlayCastPresentation(AbilityDefinition ability, Vector3 position, Quaternion rotation)
        {
            if (ability.EffectPrefab != null)
            {
                GameObject effect = RuntimeObjectPool.Spawn(ability.EffectPrefab, position, rotation);
                RuntimeObjectPool.ReleaseAfter(effect, ability.EffectLifetime);
            }

            if (ability.CastAudio != null)
            {
                if (audioSource != null) audioSource.PlayOneShot(ability.CastAudio);
                else AudioSource.PlayClipAtPoint(ability.CastAudio, position);
            }
        }

        private void SpawnProjectile(AbilityDefinition ability, Transform origin, float multiplier)
        {
            GameObject projectileObject;
            if (ability.EffectPrefab != null)
            {
                projectileObject = RuntimeObjectPool.Spawn(ability.EffectPrefab,
                    origin.position + origin.forward * 0.7f, origin.rotation);
            }
            else
            {
                projectileObject = RuntimeObjectPool.SpawnPrimitive(
                    PrimitiveType.Sphere, origin.position + origin.forward * 0.7f,
                    origin.rotation, Vector3.one * 0.38f);
                Renderer renderer = projectileObject.GetComponent<Renderer>();
                if (renderer != null) renderer.material.color = ability.EffectColor;
                Collider collider = projectileObject.GetComponent<Collider>();
                if (collider != null) collider.enabled = false;
            }

            projectileObject.name = ability.DisplayName + " • Projectile";
            projectileObject.layer = 2;
            RiftAbilityProjectile flight = projectileObject.GetComponent<RiftAbilityProjectile>();
            if (flight == null) flight = projectileObject.AddComponent<RiftAbilityProjectile>();
            flight.Initialize(gameObject, ownHealth, origin.forward, ability.ProjectileSpeed,
                ability.Damage * multiplier, ability.Knockback, ability.EffectLifetime,
                ability.Behavior == AbilityBehavior.PiercingProjectile ? ability.PierceCount : 0,
                targetLayers);
        }

        private IEnumerator ResolveDelayedImpact(
            AbilityDefinition ability, Vector3 center, float multiplier)
        {
            GameObject telegraph = GameObject.CreatePrimitive(PrimitiveType.Cylinder);
            telegraph.name = "Temporary Ability Impact Warning";
            telegraph.transform.position = center;
            telegraph.transform.localScale = new Vector3(
                ability.Radius * 2f, 0.025f, ability.Radius * 2f);

            Collider warningCollider = telegraph.GetComponent<Collider>();
            if (warningCollider != null) warningCollider.enabled = false;
            Renderer warningRenderer = telegraph.GetComponent<Renderer>();
            if (warningRenderer != null)
                warningRenderer.material.color = ability.EffectColor;

            yield return new WaitForSeconds(ability.ImpactDelay);
            DamageArea(ability, center, multiplier, false);
            Destroy(telegraph);
        }

        private void DamageArea(AbilityDefinition ability, Vector3 center,
            float multiplier, bool requireForwardArc)
        {
            int count = Physics.OverlapSphereNonAlloc(
                center, ability.Radius, overlapBuffer, targetLayers,
                QueryTriggerInteraction.Ignore);

            damagedTargets.Clear();
            for (int index = 0; index < count; index++)
            {
                Collider targetCollider = overlapBuffer[index];
                if (targetCollider == null) continue;

                CombatHealth target = targetCollider.GetComponentInParent<CombatHealth>();
                if (target == null || target == ownHealth || !target.IsAlive ||
                    damagedTargets.Contains(target))
                    continue;

                Vector3 direction = target.transform.position - transform.position;
                if (requireForwardArc && direction.sqrMagnitude > 0.001f &&
                    Vector3.Dot(transform.forward, direction.normalized) < -0.1f)
                    continue;

                damagedTargets.Add(target);
                Vector3 knockback = direction.sqrMagnitude > 0.001f
                    ? direction.normalized * ability.Knockback : transform.forward * ability.Knockback;

                target.ReceiveDamage(new DamageInfo(
                    ability.Damage * multiplier,
                    targetCollider.ClosestPoint(center),
                    knockback,
                    gameObject));
            }

            for (int index = 0; index < count; index++)
                overlapBuffer[index] = null;
        }
    }
}