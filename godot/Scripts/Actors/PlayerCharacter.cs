using Godot;
using EchoesOfTheRift.Combat;
using EchoesOfTheRift.Core;
using EchoesOfTheRift.Systems;
using EchoesOfTheRift.World;

namespace EchoesOfTheRift.Actors;

public partial class PlayerCharacter : CharacterBody3D, IDamageable
{
    [Export] public float WalkSpeed { get; set; } = 5.2f;
    [Export] public float SprintSpeed { get; set; } = 8.5f;
    [Export] public float Acceleration { get; set; } = 22f;
    [Export] public float RotationSpeed { get; set; } = 12f;
    [Export] public float JumpVelocity { get; set; } = 8f;
    [Export] public float DodgeSpeed { get; set; } = 8f;
    [Export] public float DodgeDuration { get; set; } = .2f;
    [Export] public float CameraSensitivity { get; set; } = .0032f;

    private Node3D _cameraPivot = null!;
    private Camera3D _camera = null!;
    private SpringArm3D _cameraArm = null!;
    private float _baseCameraFov = 70f;
    private TransformationCinematicDirector _transformationDirector = null!;
    private Tween? _cameraImpactTween;
    private CombatController _combat = null!;
    private TransformationController _transformation = null!;
    private HeroAnimationDriver _animationDriver = null!;
    private TargetLockController _targetLock = null!;
    private Vector2 _mobileMove;
    private Vector2 _mobileCameraInertia;
    private Vector2 _gamepadLook;
    private int _gamepadDevice = -1;
    private bool _mobileSprint;
    private float _dodgeRemaining;
    private float _dodgeCooldownRemaining;
    private Vector3 _dodgeDirection;
    private double _abilityDashRemaining;
    private float _abilityDashSpeed;
    private Vector3 _abilityDashDirection;
    private double _abilityInvulnerabilityRemaining;
    private float _footstepClock;
    private int _footstepSequence;

    public bool IsSprinting => Input.IsActionPressed("sprint") || _mobileSprint;
    public bool IsGrounded => IsOnFloor();
    private bool _mouseCameraDrag;
    private bool _transformationLocked;
    private System.Action? _finishTransformation;
    private int _transformationSequence;

    public string LastTransformationExitClip { get; private set; } = "";
    public bool LastTransformationExitClipPlayed { get; private set; }
    private PlayerInteractor _playerInteractor = null!;
    private readonly Dictionary<string, float> _environmentalSlows = new(StringComparer.Ordinal);

    public float EnvironmentalSpeedMultiplier =>
        _environmentalSlows.Count == 0 ? 1f : _environmentalSlows.Values.Min();

    public event Action<string>? InteractionPromptChanged;
    public event Action? Interacted;
    public string CurrentInteractionPrompt => _playerInteractor?.CurrentPrompt ?? "";
    public string ActiveHeroFormId =>
        GodotObject.IsInstanceValid(_animationDriver)
            ? _animationDriver.ActiveHeroFormId
            : "rift_awakening";

    public override void _Ready()
    {
        AddToGroup("player");
        _cameraPivot = GetNode<Node3D>("CameraPivot");
        _cameraArm = GetNode<SpringArm3D>("CameraPivot/SpringArm3D");
        _camera = GetNode<Camera3D>("CameraPivot/SpringArm3D/Camera3D");
        _baseCameraFov = _camera.Fov;
        _transformationDirector = new TransformationCinematicDirector
        {
            Name = "TransformationCinematicDirector"
        };
        AddChild(_transformationDirector);
        _combat = GetNode<CombatController>("CombatController");
        _transformation = GetNode<TransformationController>("TransformationController");
        _animationDriver = GetNode<HeroAnimationDriver>("HeroAnimationDriver");
        EquipmentService.Instance.EquipmentChanged += OnEquippedWeaponChanged;
        _targetLock = GetNode<TargetLockController>("TargetLockController");
        _playerInteractor = GetNode<PlayerInteractor>("PlayerInteractor");
        _playerInteractor.PromptChanged += OnInteractionPromptChanged;
        _playerInteractor.Interacted += OnWorldInteractionCompleted;
        _cameraPivot.Rotation = new Vector3(-.22f, 0, 0);
        GameState.Instance.PlayerPosition = GlobalPosition;
        if (GameState.Instance.PlayerRotation != Quaternion.Identity)
            GlobalRotation = GameState.Instance.PlayerRotation.GetEuler();
        ApplyFormVisual(string.IsNullOrEmpty(GameState.Instance.ActiveForm)
            ? "rift_awakening" : GameState.Instance.ActiveForm);
    }

    public static float ComputeDynamicCameraFov(
        float baseFov, float horizontalSpeed, float maximumSpeed,
        bool sprinting, bool dodging)
    {
        float safeBase = float.IsFinite(baseFov) ? Mathf.Clamp(baseFov, 45f, 100f) : 70f;
        float safeMaximum = float.IsFinite(maximumSpeed)
            ? Math.Max(.1f, maximumSpeed)
            : 8.5f;
        float safeSpeed = float.IsFinite(horizontalSpeed)
            ? Math.Max(0f, horizontalSpeed)
            : 0f;
        float movement = Mathf.Clamp(safeSpeed / safeMaximum, 0f, 1f);
        float sprintExpansion = sprinting ? 5.0f : 1.35f;
        float dodgeExpansion = dodging ? 2.1f : 0f;
        return Mathf.Clamp(safeBase + movement * sprintExpansion + dodgeExpansion,
            safeBase, safeBase + 7.2f);
    }

    public override void _Process(double deltaValue)
    {
        if (_camera is null || !GodotObject.IsInstanceValid(_camera) ||
            !_camera.IsInsideTree() || deltaValue <= 0)
            return;

        if (_transformationLocked)
        {
            _mobileCameraInertia = Vector2.Zero;
            return;
        }

        float delta = (float)deltaValue;
        if (_mobileCameraInertia.LengthSquared() > .0025f)
        {
            RotateCamera(_mobileCameraInertia * delta);
            _mobileCameraInertia *= Mathf.Exp(-10.5f * delta);
            if (_mobileCameraInertia.LengthSquared() <= .0025f)
                _mobileCameraInertia = Vector2.Zero;
        }

        float horizontalSpeed = new Vector2(Velocity.X, Velocity.Z).Length();
        bool dodging = _dodgeRemaining > 0 || _abilityDashRemaining > 0;
        float targetFov = ComputeDynamicCameraFov(
            _baseCameraFov,
            horizontalSpeed,
            SprintSpeed,
            IsSprinting,
            dodging);

        // Exponential smoothing is stable across 30/60/90/120 FPS mobile caps.
        float blend = 1f - Mathf.Exp(-8.5f * (float)deltaValue);
        _camera.Fov = Mathf.Lerp(_camera.Fov, targetFov, blend);

        if (_gamepadDevice >= 0 && !Input.GetConnectedJoypads().Contains(_gamepadDevice))
        {
            _gamepadDevice = -1;
            _gamepadLook = Vector2.Zero;
        }
        if (!_transformationLocked && _gamepadLook.LengthSquared() > .008f)
            RotateCamera(_gamepadLook * ((float)deltaValue * 780f));
    }

    public override void _UnhandledInput(InputEvent inputEvent)
    {
        if (inputEvent is InputEventMouseButton mouse && mouse.ButtonIndex == MouseButton.Right)
            _mouseCameraDrag = mouse.Pressed;
        else if (inputEvent is InputEventMouseMotion motion && _mouseCameraDrag)
            RotateCamera(motion.Relative);
        else if (inputEvent is InputEventJoypadMotion joypadMotion)
        {
            _gamepadDevice = joypadMotion.Device;
            float axis = ApplyGamepadDeadZone(joypadMotion.AxisValue);
            if (joypadMotion.Axis == JoyAxis.RightX)
                _gamepadLook.X = axis;
            else if (joypadMotion.Axis == JoyAxis.RightY)
                _gamepadLook.Y = axis;
        }
    }

    public override void _PhysicsProcess(double deltaValue)
    {
        float delta = (float)deltaValue;
        _dodgeCooldownRemaining = Math.Max(0, _dodgeCooldownRemaining - delta);
        _abilityInvulnerabilityRemaining = Math.Max(0, _abilityInvulnerabilityRemaining - delta);
        RefreshInteractionTarget(delta);
        if (!IsOnFloor()) Velocity += GetGravity() * delta;
        if (_transformationLocked)
        {
            if (Input.IsActionJustPressed("jump") || Input.IsActionJustPressed("interact"))
                SkipTransformationCinematic();
            Velocity = new Vector3(0, Velocity.Y, 0);
            MoveAndSlide();
            return;
        }
        else
        {
            if (Velocity.Y < 0) Velocity = new Vector3(Velocity.X, -.5f, Velocity.Z);
            if (Input.IsActionJustPressed("jump")) Jump();
        }

        // Ability dashes are physics-swept rather than teleporting the character,
        // preserving the source dash distance while respecting Godot collision.
        if (_abilityDashRemaining > 0)
        {
            Velocity = new Vector3(
                _abilityDashDirection.X * _abilityDashSpeed,
                Velocity.Y,
                _abilityDashDirection.Z * _abilityDashSpeed);
            MoveAndSlide();
            _abilityDashRemaining = Math.Max(0, _abilityDashRemaining - delta);
            if (_abilityDashRemaining <= 0)
                Velocity = new Vector3(0, Velocity.Y, 0);
            _footstepClock = 0f;
            _animationDriver.UpdateLocomotion(IsOnFloor(),
                new Vector2(Velocity.X, Velocity.Z).Length(), Velocity.Y);
            GameState.Instance.PlayerPosition = GlobalPosition;
            GameState.Instance.PlayerRotation = GlobalBasis.GetRotationQuaternion();
            return;
        }

        Vector2 input = _mobileMove.Length() > .06f
            ? _mobileMove
            : Input.GetVector("move_left", "move_right", "move_forward", "move_back");
        Vector3 forward = -_cameraPivot.GlobalBasis.Z;
        Vector3 right = _cameraPivot.GlobalBasis.X;
        forward.Y = 0;
        right.Y = 0;
        forward = forward.Normalized();
        right = right.Normalized();
        Vector3 direction = right * input.X + forward * -input.Y;
        if (direction.LengthSquared() > 1) direction = direction.Normalized();

        if (_dodgeRemaining > 0)
        {
            _dodgeRemaining = Math.Max(0, _dodgeRemaining - delta);
            Velocity = new Vector3(_dodgeDirection.X * DodgeSpeed, Velocity.Y, _dodgeDirection.Z * DodgeSpeed);
        }
        else
        {
            float speed = (Input.IsActionPressed("sprint") || _mobileSprint) ? SprintSpeed : WalkSpeed;
            speed *= GameState.Instance.ProgressionMovementMultiplier * EnvironmentalSpeedMultiplier;
            if (GameCatalog.Forms.TryGetValue(GameState.Instance.ActiveForm, out FormDefinition? form))
                speed *= form.SpeedMultiplier;
            Vector3 target = direction * speed;
            Velocity = new Vector3(
                Mathf.MoveToward(Velocity.X, target.X, Acceleration * delta),
                Velocity.Y,
                Mathf.MoveToward(Velocity.Z, target.Z, Acceleration * delta));
            if (direction.LengthSquared() > .01f)
            {
                float targetYaw = Mathf.Atan2(-direction.X, -direction.Z);
                Rotation = new Vector3(Rotation.X, Mathf.LerpAngle(Rotation.Y, targetYaw, RotationSpeed * delta), Rotation.Z);
            }
        }

        if (Input.IsActionJustPressed("dodge")) Dodge(direction);
        if (Input.IsActionJustPressed("attack_light"))
        {
            ApplyAimAssist();
            _combat.StartAttack(false);
        }
        if (Input.IsActionJustPressed("attack_heavy"))
        {
            ApplyAimAssist();
            _combat.BeginHeavyCharge();
        }
        if (Input.IsActionJustReleased("attack_heavy")) _combat.ReleaseHeavyCharge();
        if (Input.IsActionJustPressed("lock_on")) _targetLock.Toggle();
        _combat.SetBlocking(Input.IsActionPressed("block"));
        if (Input.IsActionJustPressed("transform")) _transformation.ActivateNextAvailable();
        if (Input.IsActionJustPressed("ability_primary")) _combat.CastPrimaryAbility();
        if (Input.IsActionJustPressed("ability_secondary")) _combat.CastSecondaryAbility();
        if (Input.IsActionJustPressed("ability_cycle")) _combat.CycleSecondaryAbility();
        if (Input.IsActionJustPressed("interact")) InteractNearest();

        MoveAndSlide();
        UpdateFootstepAudio(delta);
        _animationDriver.UpdateLocomotion(IsOnFloor(),
            new Vector2(Velocity.X, Velocity.Z).Length(), Velocity.Y);
        GameState.Instance.PlayerPosition = GlobalPosition;
        GameState.Instance.PlayerRotation = GlobalBasis.GetRotationQuaternion();
    }


    public static float ComputeFootstepInterval(
        float horizontalSpeed, float walkSpeed, float sprintSpeed)
    {
        if (!float.IsFinite(horizontalSpeed) || horizontalSpeed < 1.1f)
            return 0f;

        float minimum = Math.Max(1.1f, walkSpeed);
        float maximum = Math.Max(minimum + .1f, sprintSpeed);
        float blend = Mathf.Clamp((horizontalSpeed - minimum) / (maximum - minimum), 0f, 1f);
        return Mathf.Lerp(.50f, .32f, blend);
    }

    public static string ResolveFootstepCue(string regionId, Vector3 worldPosition)
    {
        string region = GameCatalog.NormalizeRegionId(regionId);
        if (region == "drowned_mire" && IsNearDrownedMireWoodSurface(worldPosition))
            return "footstep_wood";

        return region switch
        {
            "verdant_reach" => "footstep_grass",
            "ember_scar" => "footstep_ash",
            "frostveil" => "footstep_snow",
            "drowned_mire" => "footstep_mud",
            "hollow_citadel" => "footstep_stone",
            _ => "footstep_grass"
        };
    }

    private static bool IsNearDrownedMireWoodSurface(Vector3 position)
    {
        // Main village stilt platforms, converted from Blender source Y to Godot -Z.
        if (InsideSurfacePatch(position, -10f, -9f, 2.55f, 2.2f) ||
            InsideSurfacePatch(position, -5f, -13f, 2.55f, 2.2f) ||
            InsideSurfacePatch(position, 5f, -13f, 2.55f, 2.2f) ||
            InsideSurfacePatch(position, 10f, -8f, 2.55f, 2.2f) ||
            InsideSurfacePatch(position, -9f, -17f, 2.55f, 2.2f) ||
            InsideSurfacePatch(position, 9f, -18f, 2.55f, 2.2f))
            return true;

        // Reedwater Landing's four raised hut platforms and the long main dock.
        if (InsideSurfacePatch(position, 33.2f, 29f, 2.9f, 2.5f) ||
            InsideSurfacePatch(position, 39f, 27f, 2.9f, 2.5f) ||
            InsideSurfacePatch(position, 45f, 29.5f, 2.9f, 2.5f) ||
            InsideSurfacePatch(position, 36f, 43f, 2.9f, 2.5f) ||
            InsideSurfacePatch(position, 39f, 36f, 8.8f, 2.9f))
            return true;

        Vector2 point = new(position.X, position.Z);
        Vector2[] boardwalk =
        [
            new(-18f, 17f), new(-12f, 12f), new(-7f, 5f), new(0f, -2f),
            new(16f, 12f), new(27f, 26f), new(39f, 36f),
            new(-16f, -16f), new(-28f, -27f), new(-40f, -36f)
        ];

        for (int index = 0; index < 3; index++)
        {
            if (DistanceToSegment(point, boardwalk[index], boardwalk[index + 1]) <= 1.15f)
                return true;
        }
        for (int index = 3; index < 6; index++)
        {
            if (DistanceToSegment(point, boardwalk[index], boardwalk[index + 1]) <= 1.2f)
                return true;
        }
        for (int index = 7; index < 9; index++)
        {
            if (DistanceToSegment(point, boardwalk[index], boardwalk[index + 1]) <= 1.1f)
                return true;
        }

        return false;
    }

    private static bool InsideSurfacePatch(
        Vector3 position, float centerX, float centerZ, float halfWidth, float halfDepth) =>
        Math.Abs(position.X - centerX) <= halfWidth &&
        Math.Abs(position.Z - centerZ) <= halfDepth;

    private static float DistanceToSegment(Vector2 point, Vector2 start, Vector2 end)
    {
        Vector2 segment = end - start;
        float lengthSquared = segment.LengthSquared();
        if (lengthSquared <= .0001f)
            return point.DistanceTo(start);

        float t = Mathf.Clamp((point - start).Dot(segment) / lengthSquared, 0f, 1f);
        return point.DistanceTo(start + segment * t);
    }

    public static float ComputeFootstepHapticIntensity(string cue) =>
        cue switch
        {
            "footstep_stone" => .12f,
            "footstep_wood" => .10f,
            "footstep_mud" => .08f,
            "footstep_ash" => .07f,
            "footstep_grass" => .055f,
            "footstep_snow" => .05f,
            _ => 0f
        };

    private void UpdateFootstepAudio(float delta)
    {
        if (!IsOnFloor() || _transformationLocked ||
            _dodgeRemaining > 0f || _abilityDashRemaining > 0)
        {
            _footstepClock = 0f;
            return;
        }

        float horizontalSpeed = new Vector2(Velocity.X, Velocity.Z).Length();
        float interval = ComputeFootstepInterval(
            horizontalSpeed, WalkSpeed, SprintSpeed);
        if (interval <= 0f)
        {
            _footstepClock = 0f;
            return;
        }

        _footstepClock += delta;
        if (_footstepClock < interval)
            return;

        // Discard excess time rather than emitting bursts after a hitch.
        _footstepClock = Math.Min(_footstepClock - interval, interval * .25f);
        string regionId = WorldService.Instance is not null &&
            GodotObject.IsInstanceValid(WorldService.Instance)
                ? WorldService.Instance.CurrentRegion.Id
                : GameState.Instance.CurrentRegion;
        string cue = ResolveFootstepCue(regionId, GlobalPosition);
        float side = (_footstepSequence & 1) == 0 ? -.17f : .17f;
        float pitch = (_footstepSequence & 1) == 0 ? .97f : 1.035f;
        Vector3 footPosition = GlobalPosition +
            GlobalBasis.X * side + Vector3.Up * .055f;

        if (AudioManager.Instance is not null &&
            GodotObject.IsInstanceValid(AudioManager.Instance))
            AudioManager.Instance.PlaySpatialCue(
                cue, footPosition, .34f, maxDistance: 20f, pitchScale: pitch);

        float hapticIntensity = ComputeFootstepHapticIntensity(cue);
        if (hapticIntensity > 0f)
            TriggerHapticFeedback(hapticIntensity, .02f);

        _footstepSequence++;
    }

    public void SetMobileMove(Vector2 value) => _mobileMove = value.LimitLength(1f);

    public void ApplyEnvironmentalSlow(string effectId, float multiplier)
    {
        if (string.IsNullOrWhiteSpace(effectId)) return;
        _environmentalSlows[effectId] = Mathf.Clamp(multiplier, .1f, 1f);
    }

    public void ClearEnvironmentalSlow(string effectId)
    {
        if (!string.IsNullOrWhiteSpace(effectId))
            _environmentalSlows.Remove(effectId);
    }

    public void TeleportTo(Vector3 destination)
    {
        GlobalPosition = destination;
        Velocity = Vector3.Zero;
        _abilityDashRemaining = 0;
        _abilityInvulnerabilityRemaining = 0;
        GameState.Instance.PlayerPosition = destination;
        GameState.Instance.PlayerRotation = GlobalBasis.GetRotationQuaternion();
        _targetLock.Unlock();
        SaveService.Instance.RequestAutosave();
    }

    public void SetMobileAction(string action, bool pressed)
    {
        if (_transformationLocked)
        {
            if (pressed && action is "jump" or "interact")
                SkipTransformationCinematic();
            return;
        }
        if (!pressed)
        {
            if (action == "block") _combat.SetBlocking(false);
            if (action == "attack_heavy") _combat.ReleaseHeavyCharge();
            if (action == "sprint") _mobileSprint = false;
            return;
        }
        switch (action)
        {
            case "sprint": _mobileSprint = true; break;
            case "attack_light": ApplyAimAssist(); _combat.StartAttack(false); break;
            case "attack_heavy": ApplyAimAssist(); _combat.BeginHeavyCharge(); break;
            case "lock_on": _targetLock.Toggle(); break;
            case "jump": Jump(); break;
            case "dodge": Dodge(MobileWorldDirection()); break;
            case "block": _combat.SetBlocking(true); break;
            case "transform": _transformation.ActivateNextAvailable(); break;
            case "ability_primary": _combat.CastPrimaryAbility(); break;
            case "ability_secondary": _combat.CastSecondaryAbility(); break;
            case "ability_cycle": _combat.CycleSecondaryAbility(); break;
            case "interact": InteractNearest(); break;
        }
    }

    public void SetMobileCameraDelta(Vector2 relative)
    {
        if (_transformationLocked || !float.IsFinite(relative.X) || !float.IsFinite(relative.Y))
            return;

        Vector2 safeDelta = relative.LimitLength(120f);
        RotateCamera(safeDelta);

        // Give the camera a short, bounded continuation after a swipe ends. The
        // decay is exponential, so the perceived response is consistent at 30/60/120 Hz.
        _mobileCameraInertia = (_mobileCameraInertia + safeDelta * 1.15f)
            .LimitLength(720f);
    }

    public void CancelMobileCameraInertia() => _mobileCameraInertia = Vector2.Zero;

    public void SetMobileZoomDelta(float delta)
    {
        _cameraArm.SpringLength = Mathf.Clamp(_cameraArm.SpringLength + delta, 2.6f, 8.5f);
    }

    public void FaceTarget(Vector3 targetPosition, float delta)
    {
        Vector3 direction = targetPosition - GlobalPosition;
        direction.Y = 0;
        if (direction.LengthSquared() < .01f) return;
        float targetYaw = Mathf.Atan2(-direction.X, -direction.Z);
        Rotation = new Vector3(Rotation.X,
            Mathf.LerpAngle(Rotation.Y, targetYaw, RotationSpeed * delta), Rotation.Z);
    }

    private Vector3 MobileWorldDirection()
    {
        Vector3 forward = -_cameraPivot.GlobalBasis.Z;
        Vector3 right = _cameraPivot.GlobalBasis.X;
        forward.Y = 0;
        right.Y = 0;
        return (right.Normalized() * _mobileMove.X + forward.Normalized() * -_mobileMove.Y).Normalized();
    }

    private static float ApplyGamepadDeadZone(float value, float deadZone = .16f)
    {
        float magnitude = Math.Abs(value);
        if (magnitude <= deadZone) return 0f;
        float rescaled = (magnitude - deadZone) / (1f - deadZone);
        return Math.Sign(value) * Mathf.Clamp(rescaled, 0f, 1f);
    }

    private void ApplyAimAssist()
    {
        if (!GameState.Instance.AimAssistEnabled ||
            _targetLock.CurrentTarget is not null)
            return;

        EnemyCharacter? candidate = _targetLock.FindAimAssistTarget();
        if (candidate is null || !GodotObject.IsInstanceValid(candidate) ||
            !candidate.IsInsideTree())
            return;

        Vector3 offset = candidate.GlobalPosition - GlobalPosition;
        offset.Y = 0;
        if (offset.LengthSquared() < .01f) return;
        float targetYaw = Mathf.Atan2(-offset.X, -offset.Z);
        float assistStrength = Input.GetConnectedJoypads().Count > 0 ? .24f : .12f;
        Rotation = new Vector3(
            Rotation.X,
            Mathf.LerpAngle(Rotation.Y, targetYaw, assistStrength),
            Rotation.Z);
    }

    private void RotateCamera(Vector2 relative)
    {
        float sensitivity = GameState.Instance.CameraSensitivity * CameraSensitivity / .09f;
        float vertical = GameState.Instance.InvertCameraY ? -relative.Y : relative.Y;
        _cameraPivot.Rotation = new Vector3(
            Mathf.Clamp(_cameraPivot.Rotation.X - vertical * sensitivity, -.95f, .36f),
            _cameraPivot.Rotation.Y - relative.X * sensitivity, 0);
    }

    public void TriggerHapticFeedback(float intensity = .24f, float durationSeconds = .055f)
    {
        if (!GameState.Instance.VibrationEnabled) return;
        float safeIntensity = Mathf.Clamp(intensity, .05f, 1f);
        float safeDuration = Mathf.Clamp(durationSeconds, .02f, .18f);
        var joypads = Input.GetConnectedJoypads();
        if (joypads.Count > 0)
        {
            foreach (int device in joypads)
                Input.StartJoyVibration(device, safeIntensity * .55f, safeIntensity, safeDuration);
        }
        else if (OS.HasFeature("android"))
        {
            Input.VibrateHandheld(Math.Max(1, (int)(safeDuration * 1000f)), safeIntensity);
        }
    }

    public void Jump()
    {
        if (!IsOnFloor() || !GameState.Instance.SpendStamina(8)) return;
        Velocity = new Vector3(Velocity.X, JumpVelocity, Velocity.Z);
        _animationDriver.PlayAction("Jump");
    }

    public void PlayCombatAction(
        string weaponStyle, bool heavy, int comboStep,
        float windupSeconds = .12f, float activeSeconds = .18f)
    {
        _animationDriver.PlayWeaponAttack(
            weaponStyle, heavy, comboStep, windupSeconds, activeSeconds);
        TriggerHapticFeedback(heavy ? .52f : .28f, heavy ? .085f : .045f);
    }

    // Kept for scripted/non-weapon combat events that do not have a weapon category.
    public void PlayCombatAction(bool heavy)
    {
        _animationDriver.PlayAction(heavy ? "Attack_Heavy" : "Attack_Light");
        TriggerHapticFeedback(heavy ? .52f : .28f, heavy ? .085f : .045f);
    }

    /// <summary>
    /// Keeps the original hero expressive during paused NPC dialogue: face gaze,
    /// a light speaking loop and bounded hand placement. No replacement actor is created.
    /// </summary>
    public void SetDialoguePresentation(bool active, Node3D? interlocutor)
    {
        if (_animationDriver is null || !GodotObject.IsInstanceValid(_animationDriver))
            return;

        _animationDriver.SetLookTarget(active ? interlocutor : null);
        _animationDriver.SetDialogueMode(active);
        if (!active)
        {
            _animationDriver.ClearHandIkTarget("left");
            _animationDriver.ClearHandIkTarget("right");
            return;
        }

        // Gesture space is authored relative to the player's facing basis and therefore
        // remains correct after the player has rotated to face different NPCs.
        Vector3 rightHandGesture = GlobalTransform * new Vector3(.27f, 1.16f, -.12f);
        Vector3 leftHandRest = GlobalTransform * new Vector3(-.31f, .94f, -.12f);
        _animationDriver.SetHandIkTarget("right", rightHandGesture, .24f);
        _animationDriver.SetHandIkTarget("left", leftHandRest, .10f);
    }

    /// <summary>
    /// Short, additive third-person camera impulse for confirmed hits. The impulse is
    /// deliberately local and returns to the authored camera pivot; it never changes
    /// player physics or fights the transformation cinematic's camera ownership.
    /// </summary>
    public static float GetCameraImpactScale(bool reducedCameraShake) =>
        reducedCameraShake ? .42f : 1f;

    public void TriggerCombatCameraImpact(float strength)
    {
        if (_transformationLocked || _cameraPivot is null ||
            !GodotObject.IsInstanceValid(_cameraPivot) || !_cameraPivot.IsInsideTree())
            return;

        float accessibilityScale = GetCameraImpactScale(GameState.Instance.ReducedCameraShake);
        float amount = Mathf.Clamp(strength * accessibilityScale, 0f, .075f);
        if (amount <= .001f)
            return;

        _cameraImpactTween?.Kill();
        Vector3 homePosition = new(0f, 1.52f, 0f);
        Vector3 homeRotation = _cameraPivot.Rotation;
        Vector3 impulse = new(
            (GD.Randf() - .5f) * amount * 1.8f,
            (GD.Randf() - .5f) * amount,
            (GD.Randf() - .5f) * amount * .42f);
        Vector3 kickRotation = homeRotation + new Vector3(
            -amount * 1.25f,
            0f,
            (GD.Randf() - .5f) * amount * 2.2f);

        _cameraImpactTween = CreateTween();
        _cameraImpactTween.SetTrans(Tween.TransitionType.Expo)
            .SetEase(Tween.EaseType.Out);
        _cameraImpactTween.TweenProperty(
            _cameraPivot, new NodePath("position"), homePosition + impulse, .035f);
        _cameraImpactTween.Parallel().TweenProperty(
            _cameraPivot, new NodePath("rotation"), kickRotation, .035f);
        _cameraImpactTween.SetTrans(Tween.TransitionType.Cubic)
            .SetEase(Tween.EaseType.Out);
        _cameraImpactTween.TweenProperty(
            _cameraPivot, new NodePath("position"), homePosition, .18f);
        _cameraImpactTween.Parallel().TweenProperty(
            _cameraPivot, new NodePath("rotation"), homeRotation, .18f);
    }

    public void PlayGuardAction()
    {
        _animationDriver.PlayAction("Block");
        TriggerHapticFeedback(.16f, .035f);
    }

    public void PlayParryAction()
    {
        _animationDriver.PlayAction("Parry");
        TriggerHapticFeedback(.46f, .07f);
    }

    public void PlayHitReaction()
    {
        _animationDriver.PlayAction("HitReact");
        TriggerHapticFeedback(.58f, .09f);
    }
    public void PlayAbilityAction(string abilityId)
    {
        switch (abilityId)
        {
            case "spiral_core": _animationDriver.PlayAction("Cast"); break;
            case "rift_blast": _animationDriver.PlayAction("Technique_RiftBlast", "Cast"); break;
            case "celestial_spear": _animationDriver.PlayAction("Technique_CelestialSpear", "Cast"); break;
            case "void_impact": _animationDriver.PlayAction("Ultimate_VoidImpact", "Cast"); break;
            default: _animationDriver.PlayAction("Cast"); break;
        }
    }

    public void BeginTransformationSequence(string targetFormId)
    {
        if (_transformationLocked) return;

        _transformationLocked = true;
        _cameraImpactTween?.Kill();
        _cameraPivot.Position = new Vector3(0f, 1.52f, 0f);
        _combat.SetBlocking(false);
        string target = GameCatalog.NormalizeFormId(targetFormId);
        if (string.IsNullOrEmpty(target))
            target = "rift_awakening";

        AudioManager.Instance.BeginTransformationCinematic(target, 6f);
        LastTransformationExitClip = "";
        LastTransformationExitClipPlayed = false;

        int sequence = ++_transformationSequence;
        _finishTransformation = () => FinishTransformationCinematic(sequence);
        TransformationCinematicDirector.FormCinematicProfile profile =
            TransformationCinematicDirector.GetProfile(target);

        // The imported animation library is tried with a form-specific clip first.
        // Existing Blender clips remain the guaranteed fallback and are never replaced.
        _animationDriver.PlayAction(profile.EntryClip, "Transform", "Awaken");

        _transformationDirector.Play(
            _cameraPivot,
            _camera,
            target,
            revealForm: () =>
            {
                if (sequence != _transformationSequence ||
                    !GodotObject.IsInstanceValid(this) || !IsInsideTree())
                    return;

                AudioManager.Instance.PlayTransformationCue(target, reveal: true);
                ApplyFormVisual(target);
                _animationDriver.PlayAction(profile.RevealClip, "Transform_End", "Idle");
            },
            finish: () =>
            {
                if (sequence == _transformationSequence)
                    FinishTransformationCinematic(sequence);
            },
            beginExit: () =>
            {
                if (sequence != _transformationSequence ||
                    !GodotObject.IsInstanceValid(this) || !IsInsideTree())
                    return;

                LastTransformationExitClip = profile.ExitClip;
                LastTransformationExitClipPlayed =
                    _animationDriver.PlayAction(profile.ExitClip, "Transform_End");
                if (!LastTransformationExitClipPlayed)
                    _animationDriver.PlayLocomotionClip("Idle");
            },
            exitDurationSeconds: _animationDriver.GetClipLength(
                profile.ExitClip, fallbackSeconds: .78f),
            playFacialExpression: expression =>
                _animationDriver.ApplyCinematicFacialExpression(expression));
    }

    public void SkipTransformationCinematic()
    {
        if (!_transformationLocked) return;

        // Skip must still commit the unlocked form, then restore the camera and input.
        string targetForm = GameCatalog.NormalizeFormId(GameState.Instance.ActiveForm);
        ApplyFormVisual(string.IsNullOrEmpty(targetForm) ? "rift_awakening" : targetForm);
        _animationDriver.ReleaseActionLock();
        _animationDriver.ClearCinematicFacialExpression();

        if (_transformationDirector is not null && _transformationDirector.IsRunning)
            _transformationDirector.Skip();
        else if (_finishTransformation is not null)
            _finishTransformation.Invoke();
    }

    private void FinishTransformationCinematic(int sequence)
    {
        if (sequence != _transformationSequence || !_transformationLocked) return;
        _transformationSequence++;
        _transformationLocked = false;
        _finishTransformation = null;
        _animationDriver.ClearCinematicFacialExpression();
        _animationDriver.ReleaseActionLock();
        _animationDriver.PlayLocomotionClip("Idle");
        _cameraPivot.Position = new Vector3(0, 1.52f, 0);
        AudioManager.Instance.EndTransformationCinematic();
    }

    public void Dodge(Vector3 direction)
    {
        if (_dodgeRemaining > 0 || _dodgeCooldownRemaining > 0 ||
            !GameState.Instance.SpendStamina(24)) return;
        if (direction.LengthSquared() < .01f) direction = -GlobalBasis.Z;
        _dodgeDirection = new Vector3(direction.X, 0, direction.Z).Normalized();
        _dodgeRemaining = DodgeDuration * GameState.Instance.ProgressionDodgeDistanceMultiplier;
        _dodgeCooldownRemaining = .7f * GameState.Instance.ProgressionDodgeCooldownMultiplier;
        _animationDriver.PlayAction("Dodge");
        AudioManager.Instance.PlaySpatialCue(
            "dodge", GlobalPosition + Vector3.Up * .7f, .74f, maxDistance: 28f);
    }

    public bool IsAlive => GameState.Instance is not null && GameState.Instance.Health > 0;

    public void ReceiveDamage(DamageInfo damage)
    {
        if (!IsAlive || damage.Amount <= 0) return;
        TakeDamage(damage.Amount, damage.ResolveSourcePosition(this), damage.Source);
    }

    public void TakeDamage(float amount, Vector3 sourcePosition) =>
        TakeDamage(amount, sourcePosition, null);

    public void BeginAbilityDash(Vector3 direction, float distance,
        float travelSeconds, float invulnerabilitySeconds)
    {
        direction.Y = 0;
        if (direction.LengthSquared() < .001f || distance <= 0) return;
        _abilityDashDirection = direction.Normalized();
        float duration = Math.Max(.05f, travelSeconds);
        _abilityDashSpeed = Math.Max(0, distance) / duration;
        _abilityDashRemaining = duration;
        _abilityInvulnerabilityRemaining = Math.Max(
            _abilityInvulnerabilityRemaining, Math.Max(0, invulnerabilitySeconds));
        _dodgeRemaining = 0;
    }

    public void TakeDamage(float amount, Vector3 sourcePosition, Node3D? source)
    {
        if (_dodgeRemaining > 0 || _abilityInvulnerabilityRemaining > 0) return;
        float filteredDamage = _combat.FilterIncomingDamage(amount);
        if (filteredDamage <= 0)
        {
            _combat.ApplyPerfectParryStagger(source, sourcePosition);
            return;
        }

        float skillDamageMultiplier = 1f -
            GameState.Instance.ProgressionDamageReductionBonus;
        float damage = filteredDamage *
            EquipmentService.Instance.DamageTakenMultiplier *
            Math.Clamp(skillDamageMultiplier, .5f, 1f);
        if (damage > 0)
        {
            CombatHitStopController.Instance?.RequestHitStop(.046, .095f);
            GameState.Instance.ApplyDamage(damage);
            PlayHitReaction();
            TriggerCombatCameraImpact(.042f);
        }
    }

    private void InteractNearest()
    {
        if (_playerInteractor.TryInteract())
            _animationDriver.PlayAction("Interact");
    }

    private void RefreshInteractionTarget(float delta, bool force = false) =>
        _playerInteractor.RefreshTarget(delta, force);

    private void OnInteractionPromptChanged(string prompt) =>
        InteractionPromptChanged?.Invoke(prompt);

    private void OnWorldInteractionCompleted() =>
        Interacted?.Invoke();

    public override void _ExitTree()
    {
        if (_playerInteractor is not null && GodotObject.IsInstanceValid(_playerInteractor))
        {
            _playerInteractor.PromptChanged -= OnInteractionPromptChanged;
            _playerInteractor.Interacted -= OnWorldInteractionCompleted;
        }
        if (EquipmentService.Instance is not null &&
            GodotObject.IsInstanceValid(EquipmentService.Instance))
            EquipmentService.Instance.EquipmentChanged -= OnEquippedWeaponChanged;
        _cameraImpactTween?.Kill();
    }

    /// <summary>
    /// Commits a newly loaded original form only after it exists. The current rig
    /// remains visible when the requested scene cannot be loaded. Capsule/head
    /// primitives are temporary Unity-era blockouts and are never shown beside
    /// the imported hero rig.
    /// </summary>
    public static bool CommitExclusiveImportedForm(Node3D visualRoot, Node3D? nextModel)
    {
        if (!GodotObject.IsInstanceValid(visualRoot) || !visualRoot.IsInsideTree() ||
            nextModel is null || !GodotObject.IsInstanceValid(nextModel))
            return false;

        if (nextModel.GetParent() is not null)
            return false;

        foreach (Node child in visualRoot.GetChildren())
        {
            string childName = child.Name.ToString();
            if (childName.StartsWith("ImportedForm", StringComparison.Ordinal))
            {
                if (child is CanvasItem canvas)
                    canvas.Visible = false;
                if (child is Node3D spatial)
                    spatial.Visible = false;
                child.QueueFree();
                continue;
            }

            // These are the temporary low-poly player blockout primitives.
            if (childName is "BodyMesh" or "Head")
            {
                if (child is CanvasItem canvas)
                    canvas.Visible = false;
                if (child is Node3D spatial)
                    spatial.Visible = false;
            }
        }

        nextModel.Name = "ImportedForm_" +
            nextModel.Name.ToString().Replace("ImportedForm_", "", StringComparison.Ordinal);
        visualRoot.AddChild(nextModel);
        nextModel.Visible = true;
        return true;
    }

    public static int CountVisibleImportedForms(Node3D visualRoot)
    {
        if (!GodotObject.IsInstanceValid(visualRoot) || !visualRoot.IsInsideTree())
            return 0;

        return visualRoot.GetChildren()
            .OfType<Node3D>()
            .Count(child =>
                child.Name.ToString().StartsWith("ImportedForm", StringComparison.Ordinal) &&
                child.Visible);
    }

    public void ApplyFormVisual(string formId)
    {
        string canonicalForm = GameCatalog.NormalizeFormId(formId);
        if (!GameCatalog.Forms.ContainsKey(canonicalForm))
        {
            GD.PushWarning($"[EOTR] Ignoring unknown transformation visual ID '{formId}'.");
            return;
        }

        string suffix = canonicalForm switch
        {
            "wildheart_ascension" => "WildheartAscension",
            "astral_ascendant" => "AstralAscendant",
            "rift_sovereign" => "RiftSovereign",
            "rift_awakening" => "RiftAwakening",
            _ => throw new InvalidOperationException($"No visual mapping for validated form '{canonicalForm}'.")
        };
        string resourcePath = $"res://art/characters/EOTR_Hero_{suffix}.fbx";
        if (!ResourceLoader.Exists(resourcePath))
        {
            GD.PushWarning($"[EOTR][FORM] Original hero form asset is missing; current visual is preserved: {resourcePath}");
            return;
        }

        PackedScene? packed = ResourceLoader.Load<PackedScene>(
            resourcePath, "PackedScene", ResourceLoader.CacheMode.IgnoreDeep);
        Node3D? model = packed?.Instantiate<Node3D>();
        if (model is null)
        {
            GD.PushWarning($"[EOTR][FORM] Original hero form scene failed to instantiate; current visual is preserved: {resourcePath}");
            return;
        }

        model.Name = "ImportedForm_" + suffix;
        Node3D visual = GetNode<Node3D>("Visual");
        if (!CommitExclusiveImportedForm(visual, model))
        {
            model.QueueFree();
            GD.PushError($"[EOTR][FORM] Could not atomically replace the current hero visual with '{suffix}'.");
            return;
        }

        _animationDriver.BindOriginalHero(model);
        ApplyEquippedWeaponVisual();
    }

    private void OnEquippedWeaponChanged() => ApplyEquippedWeaponVisual();

    private void ApplyEquippedWeaponVisual()
    {
        if (_animationDriver is null || !GodotObject.IsInstanceValid(_animationDriver))
            return;

        WeaponDefinition weapon = GameCatalog.GetWeapon(GameState.Instance.EquippedWeapon);
        if (!_animationDriver.ApplyWeaponVisual(weapon.Style))
            GD.PushWarning($"[EOTR][WEAPON_VISUAL] Original hero FBX has no visible weapon mesh for style '{weapon.Style}'.");
    }

    /// <summary>The introductory Rift Awakening FBX is the preserved base-form hero rig.</summary>
    public void RestoreBaseVisual() => ApplyFormVisual("rift_awakening");
}
