using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.InputSystem.Controls;

namespace EchoesOfTheRift.Input
{
    /// <summary>
    /// Multi-touch router for landscape gameplay. Left-bottom is the analogue stick,
    /// left-top is sprint, upper-right is camera drag, and lower-right zones are actions.
    /// </summary>
    [DisallowMultipleComponent]
    public sealed class MobileTouchInput : MonoBehaviour
    {
        private const int NoFinger = -1;
        [SerializeField, Range(0.2f, 0.5f)] private float movementZoneWidth = 0.43f;
        [SerializeField, Range(0.3f, 0.8f)] private float movementZoneHeight = 0.65f;
        [SerializeField, Min(20f)] private float joystickRadiusPixels = 125f;
        [SerializeField, Min(0f)] private float joystickDeadZonePixels = 8f;
        [SerializeField, Range(0.7f, 1.35f)] private float controlScale = 1f;
        [SerializeField] private bool leftHandedLayout;
        [SerializeField] private bool vibrationEnabled = true;
        [SerializeField, Range(0.3f, 0.8f)] private float cameraZoneStartX = 0.43f;
        [SerializeField, Range(0.3f, 0.9f)] private float cameraZoneStartY = 0.40f;
        [SerializeField, Range(0.04f, 0.18f)] private float uiReservedTopBand = 0.11f;

        private int movementFinger = NoFinger;
        private int cameraFinger = NoFinger;
        private int pinchFinger = NoFinger;
        private Vector2 cameraTouchPosition;
        private Vector2 pinchTouchPosition;
        private float previousPinchDistance;
        private int sprintFinger = NoFinger;
        private int lightFinger = NoFinger;
        private int heavyFinger = NoFinger;
        private int jumpFinger = NoFinger;
        private int dodgeFinger = NoFinger;
        private int blockFinger = NoFinger;
        private int transformFinger = NoFinger;
        private int abilityFinger = NoFinger;
        private int secondaryAbilityFinger = NoFinger;
        private int cycleAbilityFinger = NoFinger;
        private int interactFinger = NoFinger;
        private int lockOnFinger = NoFinger;

        private Vector2 movementOrigin;
        private Vector2 movement;
        private Vector2 lookDelta;
        private float zoomDelta;
        private bool jumpPressed;
        private bool lightPressed;
        private bool heavyPressed;
        private bool heavyReleased;
        private bool heavyCancelled;
        private bool dodgePressed;
        private bool transformPressed;
        private bool abilityPressed;
        private bool secondaryAbilityPressed;
        private bool cycleAbilityPressed;
        private bool interactPressed;
        private bool lockOnPressed;
        private bool inputBlocked;

        public bool HasMovementInput => movementFinger != NoFinger;
        public bool HasMovementFinger => movementFinger != NoFinger;
        public Vector2 MovementOriginPixels => movementOrigin;
        public float PinchZoomDelta => zoomDelta;
        public bool IsLightHeld => lightFinger != NoFinger;
        public bool IsHeavyHeld => heavyFinger != NoFinger;
        public bool IsJumpHeld => jumpFinger != NoFinger;
        public bool IsDodgeHeld => dodgeFinger != NoFinger;
        public bool IsTransformHeld => transformFinger != NoFinger;
        public bool IsAbilityHeld => abilityFinger != NoFinger;
        public bool IsSecondaryAbilityHeld => secondaryAbilityFinger != NoFinger;
        public bool IsCycleAbilityHeld => cycleAbilityFinger != NoFinger;
        public bool IsInteractHeld => interactFinger != NoFinger;
        public bool IsLockOnHeld => lockOnFinger != NoFinger;
        public bool IsLeftHandedLayout => leftHandedLayout;
        public float ControlScale => controlScale;

        public void SetControlPreferences(bool useLeftHandedLayout, float sizeScale, bool enableVibration)
        {
            leftHandedLayout = useLeftHandedLayout;
            controlScale = Mathf.Clamp(sizeScale, 0.7f, 1.35f);
            vibrationEnabled = enableVibration;
            joystickRadiusPixels = Mathf.Clamp(125f * controlScale, 80f, 190f);
        }
        public Vector2 Movement => movement;
        public bool IsSprintHeld => sprintFinger != NoFinger;
        public bool IsBlockHeld => blockFinger != NoFinger;

        public void SetInputBlocked(bool blocked)
        {
            inputBlocked = blocked;
            if (blocked) ResetAll();
        }

        private void Update()
        {
            lookDelta = Vector2.zero;
            zoomDelta = 0f;
            if (inputBlocked)
            {
                ResetAll();
                return;
            }
            Touchscreen screen = Touchscreen.current;
            if (screen == null) return;

            var touches = screen.touches;
            for (int index = 0; index < touches.Count; index++)
                ProcessTouch(touches[index]);
        }

        private void ProcessTouch(TouchControl touch)
        {
            int id = touch.touchId.ReadValue();
            UnityEngine.InputSystem.TouchPhase phase = touch.phase.ReadValue();
            Vector2 position = touch.position.ReadValue();

            if (phase == UnityEngine.InputSystem.TouchPhase.Began)
            {
                BeginTouch(id, position);
                return;
            }

            if (id == movementFinger)
            {
                if (phase == UnityEngine.InputSystem.TouchPhase.Ended ||
                    phase == UnityEngine.InputSystem.TouchPhase.Canceled)
                    ReleaseMovement();
                else
                    UpdateMovement(position);
            }

            if (id == cameraFinger)
            {
                if (phase == UnityEngine.InputSystem.TouchPhase.Ended ||
                    phase == UnityEngine.InputSystem.TouchPhase.Canceled)
                {
                    if (pinchFinger != NoFinger)
                    {
                        cameraFinger = pinchFinger;
                        cameraTouchPosition = pinchTouchPosition;
                        pinchFinger = NoFinger;
                        previousPinchDistance = 0f;
                    }
                    else
                    {
                        cameraFinger = NoFinger;
                    }
                }
                else
                {
                    cameraTouchPosition = position;
                    if (pinchFinger != NoFinger)
                        UpdatePinchDistance();
                    else
                        lookDelta += touch.delta.ReadValue();
                }
            }

            if (id == pinchFinger)
            {
                if (phase == UnityEngine.InputSystem.TouchPhase.Ended ||
                    phase == UnityEngine.InputSystem.TouchPhase.Canceled)
                {
                    pinchFinger = NoFinger;
                    previousPinchDistance = 0f;
                }
                else
                {
                    pinchTouchPosition = position;
                    UpdatePinchDistance();
                }
            }

            if (phase == UnityEngine.InputSystem.TouchPhase.Ended ||
                phase == UnityEngine.InputSystem.TouchPhase.Canceled)
                ReleaseActionFinger(id, phase == UnityEngine.InputSystem.TouchPhase.Ended);
        }

        private void BeginTouch(int id, Vector2 position)
        {
            float rawY = Screen.height > 0 ? position.y / Screen.height : 0f;
            // Keep the top safe-area band exclusively for Canvas HUD buttons.
            // These touches are handled by the EventSystem and must not also start camera or sprint input.
            if (rawY >= 1f - uiReservedTopBand) return;

            float x = Screen.width > 0 ? position.x / Screen.width : 0f;
            float y = rawY;
            if (leftHandedLayout) x = 1f - x;
            x = Mathf.Clamp01(0.5f + (x - 0.5f) * controlScale);
            y = Mathf.Clamp01(0.5f + (y - 0.5f) * controlScale);

            // Target lock occupies the open touch zone directly above interaction.
            if (x >= 0.70f && x < 0.86f && y >= 0.64f && y < 0.78f && lockOnFinger == NoFinger)
            {
                lockOnFinger = id;
                lockOnPressed = true;
                return;
            }

            // Upper-right corner hosts ability and interaction, before camera drag is considered.
            if (x >= 0.56f && x < 0.70f && y >= 0.64f && y < 0.78f && cycleAbilityFinger == NoFinger)
            {
                cycleAbilityFinger = id;
                cycleAbilityPressed = true;
                return;
            }
            if (x >= 0.86f && y >= 0.64f && y < 0.78f && secondaryAbilityFinger == NoFinger)
            {
                secondaryAbilityFinger = id;
                secondaryAbilityPressed = true;
                return;
            }
            if (x >= 0.86f && y >= 0.78f && abilityFinger == NoFinger)
            {
                abilityFinger = id;
                abilityPressed = true;
                return;
            }
            if (x >= 0.70f && x < 0.86f && y >= 0.78f && interactFinger == NoFinger)
            {
                interactFinger = id;
                interactPressed = true;
                return;
            }

            // Sprint is deliberately outside the analogue movement area.
            if (x <= 0.28f && y >= 0.78f && sprintFinger == NoFinger)
            {
                sprintFinger = id;
                return;
            }
            if (x >= 0.84f && y <= 0.34f && lightFinger == NoFinger)
            {
                lightFinger = id;
                lightPressed = true;
                return;
            }
            if (x >= 0.70f && x < 0.84f && y <= 0.34f && heavyFinger == NoFinger)
            {
                heavyFinger = id;
                heavyPressed = true;
                return;
            }
            if (x >= 0.86f && y > 0.34f && y <= 0.64f && jumpFinger == NoFinger)
            {
                jumpFinger = id;
                jumpPressed = true;
                return;
            }
            if (x >= 0.72f && x < 0.86f && y > 0.34f && y <= 0.64f && dodgeFinger == NoFinger)
            {
                dodgeFinger = id;
                dodgePressed = true;
                return;
            }
            if (x >= 0.56f && x < 0.70f && y <= 0.34f && blockFinger == NoFinger)
            {
                blockFinger = id;
                return;
            }
            if (x >= 0.56f && x < 0.70f && y > 0.34f && y <= 0.64f && transformFinger == NoFinger)
            {
                transformFinger = id;
                transformPressed = true;
                return;
            }

            if (x <= movementZoneWidth && y <= movementZoneHeight && movementFinger == NoFinger)
            {
                movementFinger = id;
                movementOrigin = position;
                movement = Vector2.zero;
                return;
            }

            if (x >= cameraZoneStartX && y >= cameraZoneStartY)
            {
                if (cameraFinger == NoFinger)
                {
                    cameraFinger = id;
                    cameraTouchPosition = position;
                    return;
                }
                if (pinchFinger == NoFinger && id != cameraFinger)
                {
                    pinchFinger = id;
                    pinchTouchPosition = position;
                    previousPinchDistance = Vector2.Distance(cameraTouchPosition, pinchTouchPosition);
                }
            }
        }

        private void UpdatePinchDistance()
        {
            float currentDistance = Vector2.Distance(cameraTouchPosition, pinchTouchPosition);
            if (previousPinchDistance > 0.01f && currentDistance > 0.01f)
                zoomDelta += currentDistance - previousPinchDistance;
            previousPinchDistance = currentDistance;
        }

        private void UpdateMovement(Vector2 position)
        {
            Vector2 displacement = (position - movementOrigin) / Mathf.Max(joystickRadiusPixels, 1f);
            float deadZone = joystickDeadZonePixels / Mathf.Max(joystickRadiusPixels, 1f);
            movement = displacement.magnitude < deadZone
                ? Vector2.zero
                : Vector2.ClampMagnitude(displacement, 1f);
        }

        private void ReleaseMovement()
        {
            movementFinger = NoFinger;
            movement = Vector2.zero;
        }

        private void ReleaseActionFinger(int id, bool completedNormally)
        {
            if (id == sprintFinger) sprintFinger = NoFinger;
            if (id == lightFinger) lightFinger = NoFinger;
            if (id == heavyFinger)
            {
                heavyFinger = NoFinger;
                if (completedNormally) heavyReleased = true;
                else heavyCancelled = true;
            }
            if (id == jumpFinger) jumpFinger = NoFinger;
            if (id == dodgeFinger) dodgeFinger = NoFinger;
            if (id == blockFinger) blockFinger = NoFinger;
            if (id == transformFinger) transformFinger = NoFinger;
            if (id == abilityFinger) abilityFinger = NoFinger;
            if (id == secondaryAbilityFinger) secondaryAbilityFinger = NoFinger;
            if (id == cycleAbilityFinger) cycleAbilityFinger = NoFinger;
            if (id == interactFinger) interactFinger = NoFinger;
            if (id == lockOnFinger) lockOnFinger = NoFinger;
        }

        public Vector2 ConsumeLookDelta()
        {
            Vector2 result = lookDelta;
            lookDelta = Vector2.zero;
            return result;
        }

        public float ConsumeZoomDelta()
        {
            float result = zoomDelta;
            zoomDelta = 0f;
            return result;
        }

        public bool ConsumeJumpPressed() => Consume(ref jumpPressed);
        public bool ConsumeLightPressed() => Consume(ref lightPressed);
        public bool ConsumeHeavyPressed() => Consume(ref heavyPressed);
        public bool ConsumeHeavyReleased() => Consume(ref heavyReleased);
        public bool ConsumeHeavyCancelled() => Consume(ref heavyCancelled);
        public bool ConsumeDodgePressed() => Consume(ref dodgePressed);
        public bool ConsumeTransformPressed() => Consume(ref transformPressed);
        public bool ConsumeAbilityPressed() => Consume(ref abilityPressed);
        public bool ConsumeSecondaryAbilityPressed() => Consume(ref secondaryAbilityPressed);
        public bool ConsumeCycleAbilityPressed() => Consume(ref cycleAbilityPressed);
        public bool ConsumeInteractPressed() => Consume(ref interactPressed);
        public bool ConsumeLockOnPressed() => Consume(ref lockOnPressed);

        private bool Consume(ref bool state)
        {
            bool result = state;
            state = false;
            if (result && vibrationEnabled && Application.isMobilePlatform)
                Handheld.Vibrate();
            return result;
        }

        private void OnDisable() => ResetAll();

        private void OnApplicationFocus(bool hasFocus)
        {
            if (!hasFocus) ResetAll();
        }

        private void OnApplicationPause(bool paused)
        {
            if (paused) ResetAll();
        }

        private void ResetAll()
        {
            // Interruptions cancel a heavy hold; only a normal finger lift releases it.
            if (heavyFinger != NoFinger) heavyCancelled = true;
            heavyReleased = false;
            movementFinger = cameraFinger = pinchFinger = sprintFinger = lightFinger = heavyFinger =
                jumpFinger = dodgeFinger = blockFinger = transformFinger = abilityFinger =
                secondaryAbilityFinger = cycleAbilityFinger = interactFinger = lockOnFinger = NoFinger;
            movement = Vector2.zero;
            cameraTouchPosition = Vector2.zero;
            pinchTouchPosition = Vector2.zero;
            previousPinchDistance = 0f;
            lookDelta = Vector2.zero;
            zoomDelta = 0f;
            jumpPressed = lightPressed = heavyPressed = dodgePressed = transformPressed =
                abilityPressed = secondaryAbilityPressed = cycleAbilityPressed = interactPressed = lockOnPressed = false;
        }
    }
}