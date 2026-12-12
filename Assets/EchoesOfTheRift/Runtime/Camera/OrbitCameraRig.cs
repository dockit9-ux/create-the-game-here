using UnityEngine;
using UnityEngine.InputSystem;
using EchoesOfTheRift.Input;

namespace EchoesOfTheRift.CameraSystem
{
    [DisallowMultipleComponent]
    public sealed class OrbitCameraRig : MonoBehaviour
    {
        private const string LookName = "Gameplay/Look";

        [Header("Target")]
        [SerializeField] private Transform target;
        [SerializeField] private Transform lockedTarget;
        [SerializeField] private Vector3 targetOffset = new Vector3(0f, 1.35f, 0f);

        [Header("Orbit")]
        [SerializeField, Min(0.1f)] private float distance = 5.5f;
        [SerializeField, Min(0.1f)] private float minimumDistance = 2.2f;
        [SerializeField, Min(0.1f)] private float maximumDistance = 8.5f;
        [SerializeField, Min(0f)] private float pinchZoomSensitivity = 0.012f;
        [SerializeField] private float pitch = 18f;
        [SerializeField] private float minimumPitch = -25f;
        [SerializeField] private float maximumPitch = 65f;
        [SerializeField, Min(0f)] private float mouseSensitivity = 0.08f;
        [SerializeField, Min(0f)] private float stickSensitivity = 120f;
        [SerializeField, Min(0f)] private float touchSensitivity = 0.09f;
        [SerializeField, Min(0f)] private float positionSmoothTime = 14f;
        [SerializeField, Min(0f)] private float rotationSmoothTime = 18f;

        [Header("Collision")]
        [SerializeField, Min(0.01f)] private float collisionRadius = 0.2f;
        [SerializeField, Min(0f)] private float collisionPadding = 0.12f;
        [SerializeField] private LayerMask obstructionMask = Physics.DefaultRaycastLayers;

        [Header("Input")]
        [SerializeField] private InputActionAsset inputActions;
        [SerializeField] private MobileTouchInput mobileInput;

        private InputAction lookAction;
        private float yaw;
        private Vector3 smoothedPosition;
        private float shakeMultiplier = 1f;
        private float shakeMagnitude;
        private float shakeDuration;
        private float shakeRemaining;

        private void Awake()
        {
            yaw = transform.eulerAngles.y;
            maximumDistance = Mathf.Max(minimumDistance, maximumDistance);
            distance = Mathf.Clamp(distance, minimumDistance, maximumDistance);
            smoothedPosition = transform.position;
        }

        private void OnEnable()
        {
            CacheLookAction();
            lookAction?.Enable();
        }

        private void OnDisable()
        {
            lookAction?.Disable();
        }

        public void Configure(Transform followTarget, InputActionAsset actions,
            MobileTouchInput touchInput = null)
        {
            target = followTarget;
            inputActions = actions;
            mobileInput = touchInput;

            if (target != null && target.gameObject.layer >= 0 && target.gameObject.layer <= 31)
                obstructionMask &= ~(1 << target.gameObject.layer);

            if (!isActiveAndEnabled) return;
            lookAction?.Disable();
            CacheLookAction();
            lookAction?.Enable();
        }

        public void SetLockTarget(Transform value) { lockedTarget = value; }

        public void SetTouchSensitivity(float value)
        {
            touchSensitivity = Mathf.Clamp(value, 0.02f, 0.25f);
        }

        public void SetReducedCameraShake(bool reduced)
        {
            shakeMultiplier = reduced ? 0.25f : 1f;
        }

        public void AddCameraShake(float magnitude, float duration)
        {
            if (magnitude <= 0f || duration <= 0f || shakeMultiplier <= 0f) return;
            shakeMagnitude = Mathf.Max(shakeMagnitude, Mathf.Clamp(magnitude, 0f, 0.35f));
            shakeDuration = Mathf.Max(shakeDuration, Mathf.Clamp(duration, 0f, 0.5f));
            shakeRemaining = Mathf.Max(shakeRemaining, duration);
        }

        private void CacheLookAction()
        {
            lookAction = inputActions != null ? inputActions.FindAction(LookName, false) : null;
        }

        private void LateUpdate()
        {
            if (target == null) return;

            if (lookAction != null)
            {
                Vector2 look = lookAction.ReadValue<Vector2>();
                bool mouseInput = lookAction.activeControl != null &&
                                  lookAction.activeControl.device is Mouse;
                float sensitivity = mouseInput ? mouseSensitivity : stickSensitivity * Time.deltaTime;
                yaw += look.x * sensitivity;
                pitch = Mathf.Clamp(pitch - look.y * sensitivity, minimumPitch, maximumPitch);
            }

            if (mobileInput != null)
            {
                Vector2 touchDelta = mobileInput.ConsumeLookDelta();
                yaw += touchDelta.x * touchSensitivity;
                pitch = Mathf.Clamp(pitch - touchDelta.y * touchSensitivity,
                    minimumPitch, maximumPitch);
                float pinchDelta = mobileInput.ConsumeZoomDelta();
                if (Mathf.Abs(pinchDelta) > 0.01f)
                    distance = Mathf.Clamp(distance - pinchDelta * pinchZoomSensitivity,
                        minimumDistance, maximumDistance);
            }

            if (lockedTarget != null)
            {
                Vector3 lockDirection = lockedTarget.position - target.position;
                Vector3 flatDirection = new Vector3(lockDirection.x, 0f, lockDirection.z);
                if (flatDirection.sqrMagnitude > 0.01f)
                {
                    float lockYaw = Mathf.Atan2(flatDirection.x, flatDirection.z) * Mathf.Rad2Deg;
                    float factor = 1f - Mathf.Exp(-rotationSmoothTime * 0.55f * Time.deltaTime);
                    yaw = Mathf.LerpAngle(yaw, lockYaw, factor);
                    float elevation = Mathf.Atan2(lockDirection.y, flatDirection.magnitude) * Mathf.Rad2Deg;
                    pitch = Mathf.Lerp(pitch, Mathf.Clamp(16f - elevation * 0.45f,
                        minimumPitch, maximumPitch), factor);
                }
            }

            Quaternion orbit = Quaternion.Euler(pitch, yaw, 0f);
            Vector3 focus = target.position + targetOffset;
            if (lockedTarget != null)
                focus = Vector3.Lerp(focus, lockedTarget.position + Vector3.up * 0.8f, 0.32f);
            Vector3 offset = orbit * new Vector3(0f, 0f, -distance);
            Vector3 desired = focus + offset;
            Vector3 ray = desired - focus;
            float rayLength = ray.magnitude;

            if (rayLength > 0.001f &&
                Physics.SphereCast(focus, collisionRadius, ray / rayLength,
                    out RaycastHit hit, rayLength, obstructionMask, QueryTriggerInteraction.Ignore))
            {
                float safeDistance = Mathf.Max(0.25f, hit.distance - collisionPadding);
                desired = focus + ray / rayLength * safeDistance;
            }

            float positionFactor = 1f - Mathf.Exp(-positionSmoothTime * Time.deltaTime);
            float rotationFactor = 1f - Mathf.Exp(-rotationSmoothTime * Time.deltaTime);
            smoothedPosition = Vector3.Lerp(smoothedPosition, desired, positionFactor);
            Vector3 shakeOffset = Vector3.zero;
            if (shakeRemaining > 0f && shakeDuration > 0f)
            {
                float envelope = Mathf.Clamp01(shakeRemaining / shakeDuration);
                shakeOffset = Random.insideUnitSphere * (shakeMagnitude * shakeMultiplier * envelope);
                shakeRemaining = Mathf.Max(0f, shakeRemaining - Time.deltaTime);
                if (shakeRemaining <= 0f) shakeMagnitude = 0f;
            }
            transform.position = smoothedPosition + shakeOffset;
            transform.rotation = Quaternion.Slerp(transform.rotation, orbit, rotationFactor);
        }
    }
}