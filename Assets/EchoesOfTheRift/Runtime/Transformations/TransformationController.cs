using System.Collections;
using UnityEngine;
using UnityEngine.InputSystem;
using EchoesOfTheRift.Abilities;
using EchoesOfTheRift.CameraSystem;
using EchoesOfTheRift.Combat;
using EchoesOfTheRift.Input;
using EchoesOfTheRift.Save;
using EchoesOfTheRift.Bosses;

namespace EchoesOfTheRift.Transformations
{
    [DisallowMultipleComponent]
    public sealed class TransformationController : MonoBehaviour
    {
        private const string TransformActionName = "Gameplay/Transform";
        private const int TransformationFormCount = 4;

        [Header("Forms")]
        [SerializeField] private TransformationDefinition[] forms;
        [SerializeField] private TransformationVisualSet visualSet;
        [SerializeField] private bool[] unlockedForms = { true, false, false, false };
        [SerializeField] private Renderer[] auraRenderers;
        [SerializeField] private BossProgression bossProgression;

        [Header("Resources and input")]
        [SerializeField] private EnergyResource energy;
        [SerializeField] private CombatHealth health;
        [SerializeField] private InputActionAsset inputActions;
        [SerializeField] private MobileTouchInput mobileInput;

        [Header("Presentation")]
        [SerializeField] private Animator presentationAnimator;
        [SerializeField] private Camera presentationCamera;
        [SerializeField] private OrbitCameraRig cameraRig;
        [SerializeField] private AudioSource presentationAudioSource;
        [SerializeField] private string activationTrigger = "Transform";
        [SerializeField] private string deactivationTrigger = "TransformEnd";
        [SerializeField, Range(0f, 18f)] private float cameraPulseFieldOfView = 8f;
        [SerializeField, Min(0.05f)] private float cameraPulseDuration = 0.72f;
        [SerializeField, Range(0f, 0.35f)] private float activationCameraShake = 0.11f;
        [SerializeField, Min(0.1f)] private float fallbackExitAnimationDuration = 0.5f;

        private InputAction transformAction;
        private Coroutine activeRoutine;
        private Coroutine presentationRoutine;
        private Coroutine exitRoutine;
        private bool isExiting;
        private Camera cameraDuringPulse;
        private float cameraBeforePulse;
        private bool restoreCameraAfterPulse;
        private float nextActivationTime;
        private MaterialPropertyBlock propertyBlock;
        private TransformationDefinition currentForm;
        private BossProgression subscribedBossProgression;
        private int selectedIndex = -1;

        public TransformationDefinition CurrentForm => currentForm;
        public AbilityDefinition ActiveAbility => currentForm != null ? currentForm.UniqueAbility : null;
        public bool IsActive => currentForm != null || isExiting;
        public float DamageMultiplier => currentForm != null ? currentForm.DamageMultiplier : 1f;
        public float MovementMultiplier => currentForm != null ? currentForm.MovementMultiplier : 1f;

        public event System.Action<TransformationDefinition> FormUnlocked;

        public bool IsFormUnlocked(TransformationForm form)
        {
            EnsureUnlockedFormStorage();
            return TryGetFormIndex(form, out int formIndex) && unlockedForms[formIndex];
        }

        private void Awake()
        {
            if (energy == null) energy = GetComponent<EnergyResource>();
            if (health == null) health = GetComponent<CombatHealth>();
            if (bossProgression == null) bossProgression = GetComponent<BossProgression>();
            if (visualSet == null) visualSet = GetComponent<TransformationVisualSet>();
            propertyBlock = new MaterialPropertyBlock();
            EnsureUnlockedFormStorage();
            ResolvePresentationReferences();
        }

        private void OnEnable()
        {
            BindBossProgression();
            CacheAction();
            transformAction?.Enable();
        }

        private void OnDisable()
        {
            UnbindBossProgression();
            transformAction?.Disable();
            if (activeRoutine != null) StopCoroutine(activeRoutine);
            if (presentationRoutine != null) StopCoroutine(presentationRoutine);
            if (exitRoutine != null) StopCoroutine(exitRoutine);
            activeRoutine = null;
            presentationRoutine = null;
            exitRoutine = null;
            isExiting = false;
            RestorePresentationCamera();
            ClearActiveForm();
        }

        public void Configure(TransformationDefinition[] definitions, EnergyResource resource,
            CombatHealth actorHealth, Renderer[] renderers, InputActionAsset actions, MobileTouchInput touchInput)
        {
            forms = definitions;
            ResolveBossProgression();
            if (visualSet == null) visualSet = GetComponent<TransformationVisualSet>();
            energy = resource;
            health = actorHealth;
            auraRenderers = renderers;
            inputActions = actions;
            mobileInput = touchInput;
            EnsureUnlockedFormStorage();
            BindBossProgression();
            ResolveBossUnlocks();
            if (visualSet != null)
                auraRenderers = visualSet.RestoreBaseVisual();
            ResolvePresentationReferences();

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
            if (data == null) return;
            EnsureUnlockedFormStorage();

            var unlocked = new System.Collections.Generic.List<string>();
            if (forms != null)
            {
                for (int index = 0; index < forms.Length; index++)
                {
                    TransformationDefinition definition = forms[index];
                    if (definition == null ||
                        !TryGetFormIndex(definition.Form, out int formIndex) ||
                        !unlockedForms[formIndex] ||
                        string.IsNullOrWhiteSpace(definition.FormId) ||
                        unlocked.Contains(definition.FormId))
                        continue;

                    unlocked.Add(definition.FormId);
                }
            }

            data.unlockedTransformationIds = unlocked.ToArray();
        }

        public void Restore(GameSaveData data)
        {
            EnsureUnlockedFormStorage();
            for (int index = 0; index < unlockedForms.Length; index++)
                unlockedForms[index] = index == 0;

            if (data != null && data.unlockedTransformationIds != null && forms != null)
            {
                for (int index = 0; index < forms.Length; index++)
                {
                    TransformationDefinition definition = forms[index];
                    if (definition == null || !TryGetFormIndex(definition.Form, out int formIndex))
                        continue;

                    for (int savedIndex = 0; savedIndex < data.unlockedTransformationIds.Length; savedIndex++)
                    {
                        if (data.unlockedTransformationIds[savedIndex] != definition.FormId)
                            continue;

                        unlockedForms[formIndex] = true;
                        break;
                    }
                }
            }

            // Boss completion is authoritative too, so older saves can safely reconcile unlocks.
            ResolveBossUnlocks();
        }

        private void ResolveBossProgression()
        {
            if (bossProgression == null)
                bossProgression = GetComponent<BossProgression>();
        }

        private void BindBossProgression()
        {
            ResolveBossProgression();
            if (subscribedBossProgression == bossProgression)
                return;

            UnbindBossProgression();
            subscribedBossProgression = bossProgression;
            if (isActiveAndEnabled && subscribedBossProgression != null)
                subscribedBossProgression.BossDefeated += HandleBossDefeated;
        }

        private void UnbindBossProgression()
        {
            if (subscribedBossProgression != null)
                subscribedBossProgression.BossDefeated -= HandleBossDefeated;
            subscribedBossProgression = null;
        }

        private void HandleBossDefeated(string bossId)
        {
            if (string.IsNullOrWhiteSpace(bossId))
                return;

            ResolvePresentationReferences();
            SetAnimatorTriggerIfPresent(presentationAnimator, "Victory");

            if (forms == null)
                return;

            for (int index = 0; index < forms.Length; index++)
            {
                TransformationDefinition definition = forms[index];
                if (definition == null || definition.UnlockBossId != bossId ||
                    !TryGetFormIndex(definition.Form, out _))
                    continue;

                UnlockForm(definition.Form);
            }
        }

        private void ResolveBossUnlocks()
        {
            ResolveBossProgression();
            if (bossProgression == null || forms == null)
                return;

            for (int index = 0; index < forms.Length; index++)
            {
                TransformationDefinition definition = forms[index];
                if (definition == null || string.IsNullOrWhiteSpace(definition.UnlockBossId) ||
                    !bossProgression.IsBossDefeated(definition.UnlockBossId))
                    continue;

                if (TryGetFormIndex(definition.Form, out int formIndex))
                    unlockedForms[formIndex] = true;
            }
        }

        public bool UnlockForm(TransformationForm form)
        {
            EnsureUnlockedFormStorage();
            if (!TryGetFormIndex(form, out int formIndex) || forms == null)
                return false;

            for (int index = 0; index < forms.Length; index++)
            {
                if (forms[index] == null || forms[index].Form != form)
                    continue;

                bool wasUnlocked = unlockedForms[formIndex];
                unlockedForms[formIndex] = true;
                if (!wasUnlocked)
                    FormUnlocked?.Invoke(forms[index]);
                return true;
            }
            return false;
        }

        private void EnsureUnlockedFormStorage()
        {
            if (unlockedForms == null || unlockedForms.Length != TransformationFormCount)
            {
                bool[] previous = unlockedForms;
                unlockedForms = new bool[TransformationFormCount];
                if (previous != null)
                    System.Array.Copy(previous, unlockedForms,
                        System.Math.Min(previous.Length, unlockedForms.Length));
            }

            // The introductory form is always available, including for migrated/corrupt saves.
            unlockedForms[0] = true;
        }

        private static bool TryGetFormIndex(TransformationForm form, out int index)
        {
            index = (int)form;
            return index >= 0 && index < TransformationFormCount;
        }

        public bool TryActivateNext()
        {
            EnsureUnlockedFormStorage();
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
            EnsureUnlockedFormStorage();
            if (!TryGetFormIndex(form, out int formIndex) || !unlockedForms[formIndex])
                return false;
            return Activate(FindForm(form));
        }

        private bool Activate(TransformationDefinition definition)
        {
            EnsureUnlockedFormStorage();
            if (definition == null ||
                !TryGetFormIndex(definition.Form, out int formIndex) ||
                !unlockedForms[formIndex] ||
                IsActive || energy == null || Time.time < nextActivationTime ||
                (visualSet != null && !visualSet.HasForm(definition.Form)))
                return false;
            if (!energy.TrySpend(definition.EnergyCost))
                return false;

            if (visualSet != null)
            {
                Renderer[] nextRenderers = visualSet.ActivateForm(definition.Form);
                if (nextRenderers == null || nextRenderers.Length == 0)
                {
                    visualSet.RestoreBaseVisual();
                    energy.Restore(definition.EnergyCost);
                    return false;
                }
                auraRenderers = nextRenderers;
            }

            currentForm = definition;
            selectedIndex = (int)definition.Form;
            nextActivationTime = Time.time + definition.CooldownSeconds;
            if (visualSet != null)
                ResolvePresentationReferences();
            if (health != null)
                health.SetTransformationDamageMultiplier(definition.DamageTakenMultiplier);
            ApplyAura(definition.AuraColor);
            PlayFormPresentation(definition, true);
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

        private void ResolvePresentationReferences()
        {
            if (visualSet != null)
            {
                // A null animator means the base procedural hero is active. Never fall back
                // to a hidden transformation rig elsewhere under the player hierarchy.
                presentationAnimator = visualSet.ActiveAnimator;
            }
            else if (presentationAnimator == null)
            {
                presentationAnimator = GetComponentInChildren<Animator>(true);
            }

            if (presentationCamera == null)
                presentationCamera = Camera.main;
            if (cameraRig == null)
                cameraRig = FindFirstObjectByType<OrbitCameraRig>();
            if (presentationAudioSource == null)
                presentationAudioSource = GetComponent<AudioSource>();
        }

        private void PlayFormPresentation(TransformationDefinition definition, bool activating)
        {
            if (definition == null || !isActiveAndEnabled) return;
            ResolvePresentationReferences();

            string trigger = activating ? activationTrigger : deactivationTrigger;
            SetAnimatorTriggerIfPresent(presentationAnimator, trigger);

            AudioClip clip = activating ? definition.ActivationAudio : definition.DeactivationAudio;
            if (clip != null)
            {
                if (presentationAudioSource != null)
                    presentationAudioSource.PlayOneShot(clip);
                else
                    AudioSource.PlayClipAtPoint(clip, transform.position, 0.85f);
            }

            if (!activating) return;

            ParticleSystem prefab = definition.TransitionEffectPrefab;
            if (prefab != null)
            {
                ParticleSystem effect = Instantiate(prefab, transform.position, Quaternion.identity);
                ParticleSystem.MainModule main = effect.main;
                main.startColor = definition.AuraColor;
            }

            if (cameraRig != null && activationCameraShake > 0f)
                cameraRig.AddCameraShake(activationCameraShake, 0.28f);

            if (presentationCamera != null && cameraPulseFieldOfView > 0f)
            {
                if (presentationRoutine != null)
                    StopCoroutine(presentationRoutine);
                RestorePresentationCamera();
                presentationRoutine = StartCoroutine(PulsePresentationCamera());
            }
        }

        private static void SetAnimatorTriggerIfPresent(Animator targetAnimator, string triggerName)
        {
            if (targetAnimator == null || string.IsNullOrWhiteSpace(triggerName)) return;
            AnimatorControllerParameter[] parameters = targetAnimator.parameters;
            for (int index = 0; index < parameters.Length; index++)
            {
                AnimatorControllerParameter parameter = parameters[index];
                if (parameter.name != triggerName ||
                    parameter.type != AnimatorControllerParameterType.Trigger)
                    continue;

                targetAnimator.ResetTrigger(triggerName);
                targetAnimator.SetTrigger(triggerName);
                return;
            }
        }

        private IEnumerator PulsePresentationCamera()
        {
            Camera targetCamera = presentationCamera;
            if (targetCamera == null)
            {
                presentationRoutine = null;
                yield break;
            }

            cameraDuringPulse = targetCamera;
            cameraBeforePulse = targetCamera.fieldOfView;
            restoreCameraAfterPulse = true;
            float elapsed = 0f;
            float duration = Mathf.Max(0.05f, cameraPulseDuration);
            while (elapsed < duration && targetCamera != null)
            {
                elapsed += Time.unscaledDeltaTime;
                float normalized = Mathf.Clamp01(elapsed / duration);
                float pulse = Mathf.Sin(normalized * Mathf.PI);
                targetCamera.fieldOfView = Mathf.Clamp(
                    cameraBeforePulse - cameraPulseFieldOfView * pulse, 25f, 100f);
                yield return null;
            }

            RestorePresentationCamera();
            presentationRoutine = null;
        }

        private void RestorePresentationCamera()
        {
            if (restoreCameraAfterPulse && cameraDuringPulse != null)
                cameraDuringPulse.fieldOfView = cameraBeforePulse;
            cameraDuringPulse = null;
            restoreCameraAfterPulse = false;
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
            TransformationDefinition endedForm = currentForm;
            currentForm = null;
            if (health != null)
                health.SetTransformationDamageMultiplier(1f);
            ApplyAura(Color.black);

            if (endedForm != null && isActiveAndEnabled)
            {
                PlayFormPresentation(endedForm, false);
                if (visualSet != null)
                {
                    if (exitRoutine != null)
                        StopCoroutine(exitRoutine);
                    float duration = GetExitAnimationDuration();
                    isExiting = true;
                    exitRoutine = StartCoroutine(RestoreBaseAfterExit(duration));
                    return;
                }
            }

            if (visualSet != null)
                auraRenderers = visualSet.RestoreBaseVisual();
            isExiting = false;
            exitRoutine = null;
        }

        private float GetExitAnimationDuration()
        {
            RuntimeAnimatorController controller = presentationAnimator != null
                ? presentationAnimator.runtimeAnimatorController
                : null;
            AnimationClip[] clips = controller != null ? controller.animationClips : null;
            if (clips != null)
            {
                for (int index = 0; index < clips.Length; index++)
                {
                    AnimationClip clip = clips[index];
                    if (clip == null ||
                        !(clip.name.EndsWith("Transform_End", System.StringComparison.OrdinalIgnoreCase) ||
                          clip.name.EndsWith("|Transform_End", System.StringComparison.OrdinalIgnoreCase)))
                        continue;

                    return Mathf.Max(0.1f, clip.length + 0.08f);
                }
            }

            return Mathf.Max(0.1f, fallbackExitAnimationDuration);
        }

        private IEnumerator RestoreBaseAfterExit(float duration)
        {
            yield return new WaitForSeconds(duration);
            if (visualSet != null)
                auraRenderers = visualSet.RestoreBaseVisual();
            isExiting = false;
            exitRoutine = null;
            presentationAnimator = null;
        }
    }
}