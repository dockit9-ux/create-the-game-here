using UnityEngine;
using UnityEngine.InputSystem;
using EchoesOfTheRift.Input;
using EchoesOfTheRift.Combat;
using EchoesOfTheRift.Progression;
using EchoesOfTheRift.Transformations;

namespace EchoesOfTheRift.Player
{
    [DisallowMultipleComponent]
    [RequireComponent(typeof(CharacterController))]
    public sealed class ThirdPersonPlayerMotor : MonoBehaviour
    {
        private const string MoveName = "Gameplay/Move";
        private const string JumpName = "Gameplay/Jump";
        private const string SprintName = "Gameplay/Sprint";

        [Header("Input")]
        [SerializeField] private InputActionAsset inputActions;
        [SerializeField] private Transform cameraTransform;
        [SerializeField] private MobileTouchInput mobileInput;

        [Header("Movement")]
        [SerializeField, Min(0f)] private float walkSpeed = 4.2f;
        [SerializeField, Min(0f)] private float sprintSpeed = 6.2f;
        [SerializeField, Min(0f)] private float jumpHeight = 1.35f;
        [SerializeField] private float gravity = -24f;
        [SerializeField, Min(0f)] private float rotationDegreesPerSecond = 720f;
        [SerializeField] private TransformationController transformations;
        [SerializeField] private PlayerProgression progression;
        [SerializeField, Min(0f)] private float sprintStaminaPerSecond = 18f;
        [SerializeField, Min(0f)] private float jumpStaminaCost = 8f;

        private StaminaResource stamina;
        private CharacterController controller;
        private InputAction moveAction;
        private InputAction jumpAction;
        private InputAction sprintAction;
        private Vector3 verticalVelocity;
        private bool wasGrounded;
        private bool hasFallingAnimationState;
        private bool lastFallingAnimationState;
        private Animator cachedVisualAnimator;

        public bool IsGrounded => controller != null && controller.isGrounded;
        public bool IsSprinting { get; private set; }
        public Vector3 DesiredMoveDirection { get; private set; }
        public CharacterController Controller => controller;

        private void Awake()
        {
            controller = GetComponent<CharacterController>();
            if (transformations == null) transformations = GetComponent<TransformationController>();
            if (progression == null) progression = GetComponent<PlayerProgression>();
            stamina = GetComponent<StaminaResource>();
            if (controller != null)
                wasGrounded = controller.isGrounded;
            if (controller == null)
            {
                Debug.LogError("ThirdPersonPlayerMotor requires a CharacterController.", this);
                enabled = false;
            }
        }

        private void OnEnable()
        {
            CacheActions();
            moveAction?.Enable();
            jumpAction?.Enable();
            sprintAction?.Enable();
        }

        private void OnDisable()
        {
            moveAction?.Disable();
            jumpAction?.Disable();
            sprintAction?.Disable();
            DesiredMoveDirection = Vector3.zero;
            IsSprinting = false;
            SetAnimationBool("Falling", false);
            hasFallingAnimationState = false;
        }

        public void Configure(InputActionAsset actions, Transform cameraReference,
            MobileTouchInput touchInput = null, TransformationController transformationController = null)
        {
            inputActions = actions;
            cameraTransform = cameraReference;
            mobileInput = touchInput;
            transformations = transformationController;

            if (!isActiveAndEnabled) return;
            OnDisable();
            CacheActions();
            moveAction?.Enable();
            jumpAction?.Enable();
            sprintAction?.Enable();
        }

        private void CacheActions()
        {
            moveAction = inputActions != null ? inputActions.FindAction(MoveName, false) : null;
            jumpAction = inputActions != null ? inputActions.FindAction(JumpName, false) : null;
            sprintAction = inputActions != null ? inputActions.FindAction(SprintName, false) : null;
        }

        private void Update()
        {
            if (controller == null || !controller.enabled || !controller.gameObject.activeInHierarchy)
                return;

            Vector2 input = mobileInput != null && mobileInput.HasMovementInput
                ? mobileInput.Movement
                : (moveAction != null ? moveAction.ReadValue<Vector2>() : Vector2.zero);

            Vector3 forward = cameraTransform != null
                ? Vector3.ProjectOnPlane(cameraTransform.forward, Vector3.up).normalized
                : Vector3.forward;
            if (forward.sqrMagnitude < 0.0001f) forward = Vector3.forward;

            Vector3 right = Vector3.Cross(Vector3.up, forward).normalized;
            DesiredMoveDirection = Vector3.ClampMagnitude(forward * input.y + right * input.x, 1f);

            if (controller.isGrounded && verticalVelocity.y < 0f)
                verticalVelocity.y = -2f;

            bool jumpPressed = jumpAction != null && jumpAction.WasPressedThisFrame();
            if (mobileInput != null) jumpPressed |= mobileInput.ConsumeJumpPressed();

            bool jumpStarted = controller.isGrounded && jumpPressed &&
                (stamina == null || stamina.TrySpend(jumpStaminaCost));
            if (jumpStarted)
            {
                verticalVelocity.y = Mathf.Sqrt(jumpHeight * -2f * gravity);
                TriggerAnimation("Jump");
            }

            verticalVelocity.y += gravity * Time.deltaTime;

            bool sprinting = sprintAction != null && sprintAction.IsPressed();
            if (mobileInput != null) sprinting |= mobileInput.IsSprintHeld;
            bool moving = DesiredMoveDirection.sqrMagnitude > 0.01f;
            if (sprinting && moving && stamina != null &&
                !stamina.TrySpend(sprintStaminaPerSecond * Time.deltaTime))
                sprinting = false;

            IsSprinting = sprinting && moving;
            float speed = sprinting ? sprintSpeed : walkSpeed;
            if (transformations != null) speed *= transformations.MovementMultiplier;
            if (progression != null) speed *= progression.MovementMultiplier;

            controller.Move((DesiredMoveDirection * speed + verticalVelocity) * Time.deltaTime);

            bool groundedAfterMove = controller.isGrounded;
            bool falling = !groundedAfterMove && verticalVelocity.y < -0.55f;
            SetAnimationBool("Falling", falling);
            if (groundedAfterMove && !wasGrounded)
                TriggerAnimation("Land");
            wasGrounded = groundedAfterMove;

            if (DesiredMoveDirection.sqrMagnitude > 0.001f)
            {
                Quaternion desiredRotation = Quaternion.LookRotation(DesiredMoveDirection, Vector3.up);
                transform.rotation = Quaternion.RotateTowards(transform.rotation, desiredRotation,
                    rotationDegreesPerSecond * Time.deltaTime);
            }
        }

        private Animator GetActiveVisualAnimator()
        {
            if (transformations == null)
                transformations = GetComponent<TransformationController>();
            TransformationVisualSet visualSet = transformations != null
                ? transformations.GetComponent<TransformationVisualSet>()
                : GetComponent<TransformationVisualSet>();
            Animator activeAnimator = visualSet != null ? visualSet.ActiveAnimator : null;
            if (cachedVisualAnimator != activeAnimator)
            {
                cachedVisualAnimator = activeAnimator;
                hasFallingAnimationState = false;
            }
            return activeAnimator;
        }

        private void SetAnimationBool(string parameterName, bool value)
        {
            Animator animator = GetActiveVisualAnimator();
            if (animator == null)
                return;

            if (parameterName == "Falling")
            {
                if (hasFallingAnimationState && lastFallingAnimationState == value)
                    return;
                hasFallingAnimationState = true;
                lastFallingAnimationState = value;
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

        private void TriggerAnimation(string parameterName)
        {
            Animator animator = GetActiveVisualAnimator();
            if (animator == null)
                return;

            AnimatorControllerParameter[] parameters = animator.parameters;
            for (int index = 0; index < parameters.Length; index++)
            {
                if (parameters[index].name == parameterName &&
                    parameters[index].type == AnimatorControllerParameterType.Trigger)
                {
                    animator.ResetTrigger(parameterName);
                    animator.SetTrigger(parameterName);
                    return;
                }
            }
        }
    }
}