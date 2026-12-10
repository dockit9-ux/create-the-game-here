using System.Collections;
using UnityEngine;
using UnityEngine.InputSystem;
using EchoesOfTheRift.Abilities;
using EchoesOfTheRift.Combat;
using EchoesOfTheRift.Input;
using EchoesOfTheRift.Save;

namespace EchoesOfTheRift.Transformations
{
    [DisallowMultipleComponent]
    public sealed class TransformationController : MonoBehaviour
    {
        private const string TransformActionName = "Gameplay/Transform";

        [Header("Forms")]
        [SerializeField] private TransformationDefinition[] forms;
        [SerializeField] private bool[] unlockedForms = { true, false, false, false };
        [SerializeField] private Renderer[] auraRenderers;

        [Header("Resources and input")]
        [SerializeField] private EnergyResource energy;
        [SerializeField] private CombatHealth health;
        [SerializeField] private InputActionAsset inputActions;
        [SerializeField] private MobileTouchInput mobileInput;

        private InputAction transformAction;
        private Coroutine activeRoutine;
        private float nextActivationTime;
        private MaterialPropertyBlock propertyBlock;
        private TransformationDefinition currentForm;
        private int selectedIndex = -1;

        public TransformationDefinition CurrentForm => currentForm;
        public AbilityDefinition ActiveAbility => currentForm != null ? currentForm.UniqueAbility : null;
        public bool IsActive => currentForm != null;
        public float DamageMultiplier => currentForm != null ? currentForm.DamageMultiplier : 1f;
        public float MovementMultiplier => currentForm != null ? currentForm.MovementMultiplier : 1f;

        private void Awake()
        {
            if (energy == null) energy = GetComponent<EnergyResource>();
            if (health == null) health = GetComponent<CombatHealth>();
            propertyBlock = new MaterialPropertyBlock();
            if (unlockedForms == null || unlockedForms.Length != 4)
                unlockedForms = new[] { true, false, false, false };
        }

        private void OnEnable()
        {
            CacheAction();
            transformAction?.Enable();
        }

        private void OnDisable()
        {
            transformAction?.Disable();
            if (activeRoutine != null) StopCoroutine(activeRoutine);
            activeRoutine = null;
            ClearActiveForm();
        }

        public void Configure(TransformationDefinition[] definitions, EnergyResource resource,
            CombatHealth actorHealth, Renderer[] renderers, InputActionAsset actions, MobileTouchInput touchInput)
        {
            forms = definitions;
            energy = resource;
            health = actorHealth;
            auraRenderers = renderers;
            inputActions = actions;
            mobileInput = touchInput;

            if (!isActiveAndEnabled) return;
            transformAction?.Disable();
            CacheAction();
            transformAction?.Enable();
        }

        private void CacheAction()
        {
            transformAction = inputActions != null
                ? inputActions.FindAction(TransformActionName, false)
                : null;
        }

        private void Update()
        {
            bool pressed = transformAction != null && transformAction.WasPressedThisFrame();
            if (mobileInput != null) pressed |= mobileInput.ConsumeTransformPressed();
            if (pressed) TryActivateNext();
        }

        public void Capture(GameSaveData data)
        {
            if (data == null || forms == null) return;
            var unlocked = new System.Collections.Generic.List<string>();
            for (int index = 0; index < forms.Length; index++)
                if (forms[index] != null && index < unlockedForms.Length && unlockedForms[index])
                    unlocked.Add(forms[index].FormId);
            data.unlockedTransformationIds = unlocked.ToArray();
        }

        public void Restore(GameSaveData data)
        {
            if (unlockedForms == null || unlockedForms.Length != 4)
                unlockedForms = new[] { true, false, false, false };
            for (int index = 0; index < unlockedForms.Length; index++) unlockedForms[index] = index == 0;
            if (data == null || data.unlockedTransformationIds == null || forms == null) return;
            for (int index = 0; index < forms.Length; index++)
            {
                if (forms[index] == null) continue;
                for (int savedIndex = 0; savedIndex < data.unlockedTransformationIds.Length; savedIndex++)
                    if (data.unlockedTransformationIds[savedIndex] == forms[index].FormId)
                        unlockedForms[(int)forms[index].Form] = true;
            }
        }

        public bool UnlockForm(TransformationForm form)
        {
            if (forms == null) return false;
            for (int index = 0; index < forms.Length; index++)
            {
                if (forms[index] != null && forms[index].Form == form)
                {
                    unlockedForms[(int)form] = true;
                    return true;
                }
            }
            return false;
        }

        public bool TryActivateNext()
        {
            if (IsActive || forms == null || forms.Length == 0 || Time.time < nextActivationTime)
                return false;

            for (int offset = 1; offset <= 4; offset++)
            {
                int candidate = (selectedIndex + offset) % 4;
                if (!unlockedForms[candidate]) continue;

                TransformationDefinition definition = FindForm((TransformationForm)candidate);
                if (definition != null) return Activate(definition);
            }
            return false;
        }

        public bool Activate(TransformationForm form)
        {
            return Activate(FindForm(form));
        }

        private bool Activate(TransformationDefinition definition)
        {
            if (IsActive || definition == null || energy == null || Time.time < nextActivationTime)
                return false;
            if (!energy.TrySpend(definition.EnergyCost))
                return false;

            currentForm = definition;
            selectedIndex = (int)definition.Form;
            nextActivationTime = Time.time + definition.CooldownSeconds;
            if (health != null)
                health.SetTransformationDamageMultiplier(definition.DamageTakenMultiplier);
            ApplyAura(definition.AuraColor);
            activeRoutine = StartCoroutine(ExpireAfterDuration(definition.DurationSeconds));
            return true;
        }

        private IEnumerator ExpireAfterDuration(float duration)
        {
            yield return new WaitForSeconds(duration);
            activeRoutine = null;
            ClearActiveForm();
        }

        private TransformationDefinition FindForm(TransformationForm form)
        {
            if (forms == null) return null;
            for (int index = 0; index < forms.Length; index++)
            {
                if (forms[index] != null && forms[index].Form == form)
                    return forms[index];
            }
            return null;
        }

        private void ApplyAura(Color color)
        {
            if (auraRenderers == null || auraRenderers.Length == 0)
                auraRenderers = GetComponentsInChildren<Renderer>(true);
            if (propertyBlock == null) propertyBlock = new MaterialPropertyBlock();

            for (int index = 0; index < auraRenderers.Length; index++)
            {
                Renderer renderer = auraRenderers[index];
                if (renderer == null) continue;
                renderer.GetPropertyBlock(propertyBlock);
                propertyBlock.SetColor("_EmissionColor", color);
                renderer.SetPropertyBlock(propertyBlock);
            }
        }

        private void ClearActiveForm()
        {
            currentForm = null;
            if (health != null) health.SetTransformationDamageMultiplier(1f);
            ApplyAura(Color.black);
        }
    }
}