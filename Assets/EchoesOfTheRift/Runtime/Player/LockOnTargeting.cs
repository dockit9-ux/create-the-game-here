using UnityEngine;
using UnityEngine.InputSystem;
using EchoesOfTheRift.CameraSystem;
using EchoesOfTheRift.Combat;
using EchoesOfTheRift.Input;

namespace EchoesOfTheRift.Player
{
    [DisallowMultipleComponent]
    public sealed class LockOnTargeting : MonoBehaviour
    {
        private const string LockOnActionName = "Gameplay/LockOn";

        [SerializeField] private InputActionAsset inputActions;
        [SerializeField] private MobileTouchInput mobileInput;
        [SerializeField] private OrbitCameraRig cameraRig;
        [SerializeField] private PlayerCombatController combatController;
        [SerializeField, Min(2f)] private float maximumLockDistance = 22f;
        [SerializeField] private LayerMask targetLayers = Physics.DefaultRaycastLayers;

        private readonly Collider[] overlapBuffer = new Collider[40];
        private InputAction lockOnAction;
        private CombatHealth ownHealth;
        private CombatHealth lockedHealth;

        public CombatHealth LockedHealth => lockedHealth;
        public Transform LockedTarget => lockedHealth != null ? lockedHealth.transform : null;
        public bool IsLocked => lockedHealth != null && lockedHealth.IsAlive;

        private void Awake()
        {
            ownHealth = GetComponent<CombatHealth>();
            if (mobileInput == null) mobileInput = GetComponent<MobileTouchInput>();
            if (combatController == null) combatController = GetComponent<PlayerCombatController>();
        }

        private void OnEnable()
        {
            CacheAction();
            lockOnAction?.Enable();
        }

        private void OnDisable()
        {
            lockOnAction?.Disable();
            SetTarget(null);
        }

        public void Configure(InputActionAsset actions, MobileTouchInput touch,
            OrbitCameraRig camera, PlayerCombatController combat)
        {
            inputActions = actions;
            mobileInput = touch;
            cameraRig = camera;
            combatController = combat;
            if (!isActiveAndEnabled) return;
            lockOnAction?.Disable();
            CacheAction();
            lockOnAction?.Enable();
        }

        private void CacheAction()
        {
            lockOnAction = inputActions != null
                ? inputActions.FindAction(LockOnActionName, false)
                : null;
        }

        private void Update()
        {
            bool pressed = lockOnAction != null && lockOnAction.WasPressedThisFrame();
            if (mobileInput != null) pressed |= mobileInput.ConsumeLockOnPressed();

            if (lockedHealth != null &&
                (!lockedHealth.IsAlive || !lockedHealth.gameObject.activeInHierarchy))
                SetTarget(null);

            if (pressed)
            {
                if (IsLocked) SetTarget(null);
                else AcquireTarget();
            }
        }

        private void AcquireTarget()
        {
            int count = Physics.OverlapSphereNonAlloc(
                transform.position, maximumLockDistance, overlapBuffer,
                targetLayers, QueryTriggerInteraction.Ignore);

            float bestScore = float.PositiveInfinity;
            CombatHealth best = null;
            Vector3 forward = transform.forward;
            forward.y = 0f;
            if (forward.sqrMagnitude > 0.001f) forward.Normalize();

            for (int index = 0; index < count; index++)
            {
                Collider candidate = overlapBuffer[index];
                if (candidate == null) continue;
                CombatHealth health = candidate.GetComponentInParent<CombatHealth>();
                if (health == null || health == ownHealth || !health.IsAlive) continue;

                Vector3 toTarget = health.transform.position - transform.position;
                toTarget.y = 0f;
                float sqrDistance = toTarget.sqrMagnitude;
                if (sqrDistance < 0.01f) continue;
                float distance = Mathf.Sqrt(sqrDistance);
                if (distance > maximumLockDistance) continue;

                float facing = Vector3.Dot(forward, toTarget / distance);
                if (facing < -0.25f) continue;

                float score = distance + (1f - facing) * 5f;
                if (score >= bestScore) continue;
                bestScore = score;
                best = health;
            }

            for (int index = 0; index < count; index++)
                overlapBuffer[index] = null;
            SetTarget(best);
        }

        private void SetTarget(CombatHealth target)
        {
            lockedHealth = target != null && target.IsAlive ? target : null;
            Transform targetTransform = LockedTarget;
            cameraRig?.SetLockTarget(targetTransform);
            combatController?.SetLockedTarget(targetTransform);
        }
    }
}