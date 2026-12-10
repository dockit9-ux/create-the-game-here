using System.Collections.Generic;
using UnityEngine;
using UnityEngine.InputSystem;
using EchoesOfTheRift.Combat;
using EchoesOfTheRift.Input;
using EchoesOfTheRift.Transformations;

namespace EchoesOfTheRift.Abilities
{
    [DisallowMultipleComponent]
    public sealed class PlayerAbilityCaster : MonoBehaviour
    {
        private const string AbilityActionName = "Gameplay/Ability";

        [SerializeField] private AbilityDefinition defaultAbility;
        [SerializeField] private Transform castOrigin;
        [SerializeField] private EnergyResource energy;
        [SerializeField] private CombatHealth ownHealth;
        [SerializeField] private TransformationController transformations;
        [SerializeField] private InputActionAsset inputActions;
        [SerializeField] private MobileTouchInput mobileInput;
        [SerializeField] private LayerMask targetLayers = Physics.DefaultRaycastLayers;

        private readonly Collider[] overlapBuffer = new Collider[48];
        private readonly HashSet<CombatHealth> damagedTargets = new HashSet<CombatHealth>();
        private InputAction abilityAction;
        private AudioSource audioSource;
        private float nextCastTime;

        private void Awake()
        {
            if (energy == null) energy = GetComponent<EnergyResource>();
            if (ownHealth == null) ownHealth = GetComponent<CombatHealth>();
            if (transformations == null) transformations = GetComponent<TransformationController>();
            if (castOrigin == null) castOrigin = transform;
            audioSource = GetComponent<AudioSource>();
        }

        private void OnEnable()
        {
            CacheAction();
            abilityAction?.Enable();
        }

        private void OnDisable()
        {
            abilityAction?.Disable();
        }

        public void Configure(AbilityDefinition ability, EnergyResource resource,
            CombatHealth actorHealth, TransformationController formController,
            InputActionAsset actions, MobileTouchInput touchInput, Transform origin = null)
        {
            defaultAbility = ability;
            energy = resource;
            ownHealth = actorHealth;
            transformations = formController;
            inputActions = actions;
            mobileInput = touchInput;
            if (origin != null) castOrigin = origin;

            if (!isActiveAndEnabled) return;
            abilityAction?.Disable();
            CacheAction();
            abilityAction?.Enable();
        }

        private void CacheAction()
        {
            abilityAction = inputActions != null
                ? inputActions.FindAction(AbilityActionName, false)
                : null;
        }

        private void Update()
        {
            bool pressed = abilityAction != null && abilityAction.WasPressedThisFrame();
            if (mobileInput != null) pressed |= mobileInput.ConsumeAbilityPressed();
            if (pressed) TryCast();
        }

        public bool TryCast()
        {
            AbilityDefinition ability = transformations != null && transformations.ActiveAbility != null
                ? transformations.ActiveAbility
                : defaultAbility;

            if (ability == null || energy == null || Time.time < nextCastTime)
                return false;
            if (ownHealth != null && !ownHealth.IsAlive)
                return false;
            if (!energy.TrySpend(ability.EnergyCost))
                return false;

            nextCastTime = Time.time + ability.CooldownSeconds;
            Transform origin = castOrigin != null ? castOrigin : transform;
            Vector3 center = origin.position + origin.forward * ability.ForwardOffset;

            if (ability.EffectPrefab != null)
            {
                GameObject effect = Instantiate(ability.EffectPrefab, center, origin.rotation);
                Destroy(effect, ability.EffectLifetime);
            }

            if (ability.CastAudio != null)
            {
                if (audioSource != null) audioSource.PlayOneShot(ability.CastAudio);
                else AudioSource.PlayClipAtPoint(ability.CastAudio, center);
            }

            int count = Physics.OverlapSphereNonAlloc(
                center, ability.Radius, overlapBuffer, targetLayers, QueryTriggerInteraction.Ignore);

            damagedTargets.Clear();
            float multiplier = transformations != null ? transformations.DamageMultiplier : 1f;

            for (int index = 0; index < count; index++)
            {
                Collider targetCollider = overlapBuffer[index];
                if (targetCollider == null) continue;

                CombatHealth target = targetCollider.GetComponentInParent<CombatHealth>();
                if (target == null || target == ownHealth || !target.IsAlive ||
                    damagedTargets.Contains(target))
                    continue;

                Vector3 direction = target.transform.position - origin.position;
                if (direction.sqrMagnitude > 0.001f &&
                    Vector3.Dot(origin.forward, direction.normalized) < -0.1f)
                    continue;

                damagedTargets.Add(target);
                target.ReceiveDamage(new DamageInfo(
                    ability.Damage * multiplier,
                    targetCollider.ClosestPoint(center),
                    origin.forward,
                    gameObject));
            }

            for (int index = 0; index < count; index++)
                overlapBuffer[index] = null;
            return true;
        }

        private void OnDrawGizmosSelected()
        {
            if (defaultAbility == null) return;
            Transform origin = castOrigin != null ? castOrigin : transform;
            Gizmos.color = Color.cyan;
            Gizmos.DrawWireSphere(
                origin.position + origin.forward * defaultAbility.ForwardOffset,
                defaultAbility.Radius);
        }
    }
}
