using System;
using UnityEngine;
using EchoesOfTheRift.Player;

namespace EchoesOfTheRift.Transformations
{
    [Serializable]
    public sealed class TransformationVisualEntry
    {
        public TransformationForm Form;
        public GameObject VisualRoot;
    }

    /// <summary>
    /// Owns the currently visible character mesh set. Keeps the original blockout as a safe
    /// base fallback and swaps complete imported, rigged form prefabs without touching gameplay
    /// root motion, CharacterController, weapon hitboxes or save ownership.
    /// </summary>
    [DisallowMultipleComponent]
    public sealed class TransformationVisualSet : MonoBehaviour
    {
        [SerializeField] private GameObject baseVisualRoot;
        [SerializeField] private TransformationVisualEntry[] forms =
            Array.Empty<TransformationVisualEntry>();
        [SerializeField] private ThirdPersonPlayerMotor motor;

        private Renderer[] baseRenderers = Array.Empty<Renderer>();
        private TransformationVisualEntry activeEntry;
        private Renderer[] activeRenderers = Array.Empty<Renderer>();
        private Animator activeAnimator;
        private bool hasMoveSpeedParameter;

        public Animator ActiveAnimator => activeAnimator;
        public Renderer[] ActiveRenderers => activeRenderers;
        public TransformationForm? ActiveForm =>
            activeEntry != null ? activeEntry.Form : (TransformationForm?)null;

        private void Awake()
        {
            if (motor == null) motor = GetComponent<ThirdPersonPlayerMotor>();
            CacheVisuals();
            RestoreBaseVisual();
        }

        public void Configure(
            GameObject defaultVisual,
            TransformationVisualEntry[] visualEntries,
            ThirdPersonPlayerMotor playerMotor)
        {
            baseVisualRoot = defaultVisual;
            forms = visualEntries ?? Array.Empty<TransformationVisualEntry>();
            motor = playerMotor;
            CacheVisuals();
            RestoreBaseVisual();
        }

        public bool HasForm(TransformationForm form)
        {
            TransformationVisualEntry entry = FindEntry(form);
            return entry != null &&
                   entry.VisualRoot.GetComponentsInChildren<Renderer>(true).Length > 0;
        }

        public Renderer[] ActivateForm(TransformationForm form)
        {
            TransformationVisualEntry entry = FindEntry(form);
            if (entry == null || entry.VisualRoot == null)
                return Array.Empty<Renderer>();

            if (activeEntry != null && activeEntry.VisualRoot != null)
                activeEntry.VisualRoot.SetActive(false);
            if (baseVisualRoot != null)
                baseVisualRoot.SetActive(false);

            for (int index = 0; index < forms.Length; index++)
            {
                TransformationVisualEntry candidate = forms[index];
                if (candidate == null || candidate.VisualRoot == null ||
                    candidate == entry)
                    continue;
                candidate.VisualRoot.SetActive(false);
            }

            activeEntry = entry;
            activeEntry.VisualRoot.SetActive(true);
            activeRenderers = activeEntry.VisualRoot.GetComponentsInChildren<Renderer>(true);
            activeAnimator = activeEntry.VisualRoot.GetComponentInChildren<Animator>(true);
            CacheMoveSpeedParameter();
            return activeRenderers;
        }

        public Renderer[] RestoreBaseVisual()
        {
            if (forms != null)
            {
                for (int index = 0; index < forms.Length; index++)
                {
                    TransformationVisualEntry entry = forms[index];
                    if (entry != null && entry.VisualRoot != null)
                        entry.VisualRoot.SetActive(false);
                }
            }

            if (baseVisualRoot != null)
                baseVisualRoot.SetActive(true);

            activeEntry = null;
            activeAnimator = null;
            hasMoveSpeedParameter = false;
            activeRenderers = baseRenderers;
            return activeRenderers;
        }

        private void CacheVisuals()
        {
            if (baseVisualRoot != null)
                baseRenderers = baseVisualRoot.GetComponentsInChildren<Renderer>(true);
            else
                baseRenderers = Array.Empty<Renderer>();

            if (forms == null)
                forms = Array.Empty<TransformationVisualEntry>();

            for (int index = 0; index < forms.Length; index++)
            {
                TransformationVisualEntry entry = forms[index];
                if (entry == null || entry.VisualRoot == null)
                    continue;

                entry.VisualRoot.SetActive(false);
                entry.VisualRoot.transform.SetParent(transform, false);
            }
        }

        private TransformationVisualEntry FindEntry(TransformationForm form)
        {
            if (forms == null)
                return null;

            for (int index = 0; index < forms.Length; index++)
            {
                TransformationVisualEntry entry = forms[index];
                if (entry != null && entry.Form == form && entry.VisualRoot != null)
                    return entry;
            }

            return null;
        }

        private void CacheMoveSpeedParameter()
        {
            hasMoveSpeedParameter = false;
            if (activeAnimator == null)
                return;

            AnimatorControllerParameter[] parameters = activeAnimator.parameters;
            for (int index = 0; index < parameters.Length; index++)
            {
                AnimatorControllerParameter parameter = parameters[index];
                if (parameter.name != "MoveSpeed" ||
                    parameter.type != AnimatorControllerParameterType.Float)
                    continue;

                hasMoveSpeedParameter = true;
                return;
            }
        }

        private void LateUpdate()
        {
            if (!hasMoveSpeedParameter || activeAnimator == null || motor == null)
                return;

            float movement = motor.DesiredMoveDirection.sqrMagnitude;
            float blend = movement <= 0.001f ? 0f : motor.IsSprinting ? 1f : 0.45f;
            activeAnimator.SetFloat("MoveSpeed", blend, 0.12f, Time.deltaTime);
        }
    }
}
