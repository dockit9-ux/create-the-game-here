using UnityEngine;
using UnityEngine.InputSystem;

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

        [Header("Movement")]
        [SerializeField, Min(0f)] private float walkSpeed = 4.2f;
        [SerializeField, Min(0f)] private float sprintSpeed = 6.2f;
        [SerializeField, Min(0f)] private float jumpHeight = 1.35f;
        [SerializeField] private float gravity = -24f;
        [SerializeField, Min(0f)] private float rotationDegreesPerSecond = 720f;

        private CharacterController controller;
        private InputAction moveAction;
        private InputAction jumpAction;
        private InputAction sprintAction;
        private Vector3 verticalVelocity;

        public bool IsGrounded => controller != null && controller.isGrounded;

        private void Awake()
        {
            controller = GetComponent<CharacterController>();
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
        }

        public void Configure(InputActionAsset actions, Transform cameraReference)
        {
            inputActions = actions;
            cameraTransform = cameraReference;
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

            if (inputActions == null)
            {
                Debug.LogWarning("Player input actions are not assigned; movement input is unavailable.", this);
            }
        }

        private void Update()
        {
            if (controller == null || !controller.enabled) return;

            Vector2 input = moveAction != null ? moveAction.ReadValue<Vector2>() : Vector2.zero;
            Vector3 forward = cameraTransform != null
                ? Vector3.ProjectOnPlane(cameraTransform.forward, Vector3.up).normalized
                : Vector3.forward;

            if (forward.sqrMagnitude < 0.0001f) forward = Vector3.forward;

            Vector3 right = Vector3.Cross(Vector3.up, forward).normalized;
            Vector3 direction = Vector3.ClampMagnitude(forward * input.y + right * input.x, 1f);

            if (controller.isGrounded && verticalVelocity.y < 0f) verticalVelocity.y = -2f;
            if (controller.isGrounded && jumpAction != null && jumpAction.WasPressedThisFrame())
            {
                verticalVelocity.y = Mathf.Sqrt(jumpHeight * -2f * gravity);
            }

            verticalVelocity.y += gravity * Time.deltaTime;
            bool sprinting = sprintAction != null && sprintAction.IsPressed();
            float speed = sprinting ? sprintSpeed : walkSpeed;
            controller.Move((direction * speed + verticalVelocity) * Time.deltaTime);

            if (direction.sqrMagnitude > 0.001f)
            {
                Quaternion desiredRotation = Quaternion.LookRotation(direction, Vector3.up);
                transform.rotation = Quaternion.RotateTowards(
                    transform.rotation, desiredRotation,
                    rotationDegreesPerSecond * Time.deltaTime);
            }
        }
    }
}
