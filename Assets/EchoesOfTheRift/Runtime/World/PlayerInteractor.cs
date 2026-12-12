using System;
using UnityEngine;
using UnityEngine.InputSystem;
using EchoesOfTheRift.Input;
using EchoesOfTheRift.Transformations;

namespace EchoesOfTheRift.World
{
    [DisallowMultipleComponent]
    public sealed class PlayerInteractor : MonoBehaviour
    {
        private const string InteractActionName = "Gameplay/Interact";

        [SerializeField] private InputActionAsset inputActions;
        [SerializeField] private MobileTouchInput mobileInput;
        [SerializeField, Min(0.1f)] private float interactionRadius = 2.4f;
        [SerializeField, Min(0.05f)] private float scanInterval = 0.15f;
        [SerializeField] private Transform interactionOrigin;
        [SerializeField] private LayerMask interactionLayers = Physics.DefaultRaycastLayers;

        private readonly Collider[] overlapBuffer = new Collider[24];
        private InputAction interactAction;
        private MonoBehaviour activeBehaviour;
        private IWorldInteractable activeTarget;
        private string currentPrompt;
        private float nextScanTime;

        public event Action<string> PromptChanged;
        public event Action Interacted;
        public string CurrentPrompt => currentPrompt;
        public bool HasTarget => activeTarget != null;

        private void Awake()
        {
            if (interactionOrigin == null) interactionOrigin = transform;
        }

        private void OnEnable()
        {
            CacheAction();
            interactAction?.Enable();
        }

        private void OnDisable()
        {
            interactAction?.Disable();
            SetTarget(null, null);
        }

        public void Configure(InputActionAsset actions, MobileTouchInput touchInput, Transform origin = null)
        {
            inputActions = actions;
            mobileInput = touchInput;
            if (origin != null) interactionOrigin = origin;
            if (!isActiveAndEnabled) return;
            interactAction?.Disable();
            CacheAction();
            interactAction?.Enable();
        }

        private void CacheAction()
        {
            interactAction = inputActions != null
                ? inputActions.FindAction(InteractActionName, false)
                : null;
        }

        private void Update()
        {
            if (Time.time >= nextScanTime)
            {
                nextScanTime = Time.time + scanInterval;
                RefreshTarget();
            }

            bool pressed = interactAction != null && interactAction.WasPressedThisFrame();
            if (mobileInput != null) pressed |= mobileInput.ConsumeInteractPressed();
            if (pressed) TryInteract();
        }

        public bool TryInteract()
        {
            if (activeTarget == null || activeBehaviour == null ||
                !activeTarget.CanInteract(gameObject))
                return false;

            activeTarget.Interact(gameObject);
            TriggerInteractionAnimation();
            Interacted?.Invoke();
            RefreshTarget();
            return true;
        }

        private void TriggerInteractionAnimation()
        {
            TransformationVisualSet visualSet = GetComponent<TransformationVisualSet>();
            Animator targetAnimator = visualSet != null ? visualSet.ActiveAnimator : null;
            if (targetAnimator == null)
                return;

            AnimatorControllerParameter[] parameters = targetAnimator.parameters;
            for (int index = 0; index < parameters.Length; index++)
            {
                if (parameters[index].name != "Interact" ||
                    parameters[index].type != AnimatorControllerParameterType.Trigger)
                    continue;

                targetAnimator.ResetTrigger("Interact");
                targetAnimator.SetTrigger("Interact");
                return;
            }
        }

        private void RefreshTarget()
        {
            Vector3 origin = interactionOrigin != null ? interactionOrigin.position : transform.position;
            int count = Physics.OverlapSphereNonAlloc(
                origin, interactionRadius, overlapBuffer, interactionLayers,
                QueryTriggerInteraction.Collide);

            float nearestDistance = float.PositiveInfinity;
            MonoBehaviour nearestBehaviour = null;
            IWorldInteractable nearestTarget = null;
            string nearestPrompt = null;

            for (int index = 0; index < count; index++)
            {
                Collider candidateCollider = overlapBuffer[index];
                if (candidateCollider == null) continue;

                MonoBehaviour[] behaviours = candidateCollider.GetComponentsInParent<MonoBehaviour>();
                for (int componentIndex = 0; componentIndex < behaviours.Length; componentIndex++)
                {
                    MonoBehaviour behaviour = behaviours[componentIndex];
                    if (!(behaviour is IWorldInteractable interactable)) continue;
                    bool canInteract = interactable.CanInteract(gameObject);
                    string prompt = interactable.GetPrompt(gameObject);
                    // Keep locked-region explanations visible even though the gate cannot yet be used.
                    if (!canInteract && string.IsNullOrEmpty(prompt)) continue;

                    Vector3 closestPoint = candidateCollider.ClosestPoint(origin);
                    float distance = (closestPoint - origin).sqrMagnitude;
                    if (distance >= nearestDistance) continue;

                    nearestDistance = distance;
                    nearestBehaviour = behaviour;
                    nearestTarget = interactable;
                    nearestPrompt = prompt;
                }
            }

            for (int index = 0; index < count; index++)
                overlapBuffer[index] = null;

            SetTarget(nearestBehaviour, nearestTarget, nearestPrompt);
        }

        private void SetTarget(
            MonoBehaviour behaviour,
            IWorldInteractable target,
            string prompt = null)
        {
            if (activeBehaviour == behaviour && activeTarget == target &&
                string.Equals(currentPrompt, prompt, StringComparison.Ordinal))
                return;

            activeBehaviour = behaviour;
            activeTarget = target;
            currentPrompt = target != null ? prompt : null;
            PromptChanged?.Invoke(currentPrompt);
        }
    }
}
