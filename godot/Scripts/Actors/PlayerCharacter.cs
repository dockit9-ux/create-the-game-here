using Godot;
using EchoesOfTheRift.Core;
using EchoesOfTheRift.Systems;
using EchoesOfTheRift.World;

namespace EchoesOfTheRift.Actors;

public partial class PlayerCharacter : CharacterBody3D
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
    private SpringArm3D _cameraArm = null!;
    private CombatController _combat = null!;
    private TransformationController _transformation = null!;
    private HeroAnimationDriver _animationDriver = null!;
    private TargetLockController _targetLock = null!;
    private Vector2 _mobileMove;
    private bool _mobileSprint;
    private float _dodgeRemaining;
    private float _dodgeCooldownRemaining;
    private Vector3 _dodgeDirection;
    private double _abilityDashRemaining;
    private float _abilityDashSpeed;
    private Vector3 _abilityDashDirection;
    private double _abilityInvulnerabilityRemaining;

    public bool IsSprinting => Input.IsActionPressed("sprint") || _mobileSprint;
    public bool IsGrounded => IsOnFloor();
    private bool _mouseCameraDrag;
    private bool _transformationLocked;
    private System.Action? _finishTransformation;
    private int _transformationSequence;
    private Node? _nearestInteractable;
    private string _interactionPrompt = "";
    private float _interactionScanClock;
    private readonly Dictionary<string, float> _environmentalSlows = new(StringComparer.Ordinal);

    public float EnvironmentalSpeedMultiplier =>
        _environmentalSlows.Count == 0 ? 1f : _environmentalSlows.Values.Min();

    public event Action<string>? InteractionPromptChanged;
    public event Action? Interacted;
    public string CurrentInteractionPrompt => _interactionPrompt;

    public override void _Ready()
    {
        AddToGroup("player");
        _cameraPivot = GetNode<Node3D>("CameraPivot");
        _cameraArm = GetNode<SpringArm3D>("CameraPivot/SpringArm3D");
        _combat = GetNode<CombatController>("CombatController");
        _transformation = GetNode<TransformationController>("TransformationController");
        _animationDriver = GetNode<HeroAnimationDriver>("HeroAnimationDriver");
        _targetLock = GetNode<TargetLockController>("TargetLockController");
        _cameraPivot.Rotation = new Vector3(-.22f, 0, 0);
        GameState.Instance.PlayerPosition = GlobalPosition;
        if (GameState.Instance.PlayerRotation != Quaternion.Identity)
            GlobalRotation = GameState.Instance.PlayerRotation.GetEuler();
        ApplyFormVisual(string.IsNullOrEmpty(GameState.Instance.ActiveForm)
            ? "rift_awakening" : GameState.Instance.ActiveForm);
    }

    public override void _UnhandledInput(InputEvent inputEvent)
    {
        if (inputEvent is InputEventMouseButton mouse && mouse.ButtonIndex == MouseButton.Right)
            _mouseCameraDrag = mouse.Pressed;
        else if (inputEvent is InputEventMouseMotion motion && _mouseCameraDrag)
            RotateCamera(motion.Relative);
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
        if (Input.IsActionJustPressed("attack_light")) _combat.StartAttack(false);
        if (Input.IsActionJustPressed("attack_heavy")) _combat.BeginHeavyCharge();
        if (Input.IsActionJustReleased("attack_heavy")) _combat.ReleaseHeavyCharge();
        if (Input.IsActionJustPressed("lock_on")) _targetLock.Toggle();
        _combat.SetBlocking(Input.IsActionPressed("block"));
        if (Input.IsActionJustPressed("transform")) _transformation.ActivateNextAvailable();
        if (Input.IsActionJustPressed("ability_primary")) _combat.CastAbility("spiral_core");
        if (Input.IsActionJustPressed("ability_secondary")) _combat.CastAbility("earthbreaker");
        if (Input.IsActionJustPressed("interact")) InteractNearest();

        MoveAndSlide();
        _animationDriver.UpdateLocomotion(IsOnFloor(),
            new Vector2(Velocity.X, Velocity.Z).Length(), Velocity.Y);
        GameState.Instance.PlayerPosition = GlobalPosition;
        GameState.Instance.PlayerRotation = GlobalBasis.GetRotationQuaternion();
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
            case "attack_light": _combat.StartAttack(false); break;
            case "attack_heavy": _combat.BeginHeavyCharge(); break;
            case "lock_on": _targetLock.Toggle(); break;
            case "jump": Jump(); break;
            case "dodge": Dodge(MobileWorldDirection()); break;
            case "block": _combat.SetBlocking(true); break;
            case "transform": _transformation.ActivateNextAvailable(); break;
            case "ability_primary": _combat.CastAbility("spiral_core"); break;
            case "ability_secondary": _combat.CastAbility("earthbreaker"); break;
            case "interact": InteractNearest(); break;
        }
    }

    public void SetMobileCameraDelta(Vector2 relative) => RotateCamera(relative);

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

    private void RotateCamera(Vector2 relative)
    {
        float sensitivity = GameState.Instance.CameraSensitivity * CameraSensitivity / .09f;
        _cameraPivot.Rotation = new Vector3(
            Mathf.Clamp(_cameraPivot.Rotation.X - relative.Y * sensitivity, -.95f, .36f),
            _cameraPivot.Rotation.Y - relative.X * sensitivity, 0);
    }

    public void Jump()
    {
        if (!IsOnFloor() || !GameState.Instance.SpendStamina(8)) return;
        Velocity = new Vector3(Velocity.X, JumpVelocity, Velocity.Z);
        _animationDriver.PlayAction("Jump");
    }

    public void PlayCombatAction(bool heavy) =>
        _animationDriver.PlayAction(heavy ? "Attack_Heavy" : "Attack_Light");

    public void PlayGuardAction() => _animationDriver.PlayAction("Block");
    public void PlayParryAction() => _animationDriver.PlayAction("Parry");
    public void PlayHitReaction() => _animationDriver.PlayAction("HitReact");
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
        _combat.SetBlocking(false);
        _animationDriver.PlayAction("Transform");
        float entryDuration = _animationDriver.GetClipLength("Transform", 1.25f);
        int sequence = ++_transformationSequence;
        _finishTransformation = () => FinishTransformationCinematic(sequence);
        var entryTimer = GetTree().CreateTimer(entryDuration);
        entryTimer.Timeout += () =>
        {
            if (sequence != _transformationSequence ||
                !GodotObject.IsInstanceValid(this) || !IsInsideTree()) return;
            string target = GameCatalog.NormalizeFormId(targetFormId);
            ApplyFormVisual(string.IsNullOrEmpty(target) ? "rift_awakening" : target);
            _animationDriver.PlayAction("Transform_End", "Idle");
            float exitDuration = _animationDriver.GetClipLength("Transform_End", .85f);
            var exitTimer = GetTree().CreateTimer(exitDuration);
            exitTimer.Timeout += () =>
            {
                if (sequence == _transformationSequence)
                    FinishTransformationCinematic(sequence);
            };
        };
    }

    public void SkipTransformationCinematic()
    {
        if (!_transformationLocked) return;
        // Skipping cancels the remaining choreography, not the form change itself.
        string targetForm = GameCatalog.NormalizeFormId(GameState.Instance.ActiveForm);
        ApplyFormVisual(string.IsNullOrEmpty(targetForm) ? "rift_awakening" : targetForm);
        if (_finishTransformation is not null)
            _finishTransformation.Invoke();
    }

    private void FinishTransformationCinematic(int sequence)
    {
        if (sequence != _transformationSequence || !_transformationLocked) return;
        _transformationSequence++;
        _transformationLocked = false;
        _finishTransformation = null;
        _animationDriver.ReleaseActionLock();
        _animationDriver.PlayLocomotionClip("Idle");
        _cameraPivot.Position = new Vector3(0, 1.52f, 0);
    }

    public void Dodge(Vector3 direction)
    {
        if (_dodgeRemaining > 0 || _dodgeCooldownRemaining > 0 ||
            !GameState.Instance.SpendStamina(24)) return;
        if (direction.LengthSquared() < .01f) direction = -GlobalBasis.Z;
        _dodgeDirection = new Vector3(direction.X, 0, direction.Z).Normalized();
        _dodgeRemaining = DodgeDuration;
        _dodgeCooldownRemaining = .7f;
        _animationDriver.PlayAction("Dodge");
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

        float damage = filteredDamage * EquipmentService.Instance.DamageTakenMultiplier;
        if (damage > 0)
        {
            GameState.Instance.ApplyDamage(damage);
            PlayHitReaction();
        }
    }

    private void InteractNearest()
    {
        RefreshInteractionTarget(0.2f, true);
        bool interacted = _nearestInteractable switch
        {
            WorldInteractable world => world.Interact(this),
            NpcDialogueController npc => npc.Interact(this),
            _ => false
        };
        if (!interacted) return;
        _animationDriver.PlayAction("Interact");
        Interacted?.Invoke();
    }

    private void RefreshInteractionTarget(float delta, bool force = false)
    {
        _interactionScanClock += delta;
        if (!force && _interactionScanClock < 0.15f) return;
        _interactionScanClock = 0;

        Node? closest = null;
        string closestPrompt = "";
        float bestDistance = 2.4f;
        foreach (Node node in GetTree().GetNodesInGroup("interactables"))
        {
            if (node is not Node3D target || !GodotObject.IsInstanceValid(target)) continue;
            string prompt = node switch
            {
                WorldInteractable world => world.GetPrompt(),
                NpcDialogueController npc => npc.GetPrompt(),
                _ => ""
            };
            if (string.IsNullOrWhiteSpace(prompt)) continue;

            float distance = GlobalPosition.DistanceTo(target.GlobalPosition);
            if (distance >= bestDistance) continue;
            bestDistance = distance;
            closest = node;
            closestPrompt = prompt;
        }

        if (_nearestInteractable == closest &&
            string.Equals(_interactionPrompt, closestPrompt, StringComparison.Ordinal))
            return;

        _nearestInteractable = closest;
        _interactionPrompt = closestPrompt;
        InteractionPromptChanged?.Invoke(_interactionPrompt);
    }

    public void ApplyFormVisual(string formId)
    {
        Node3D visual = GetNode<Node3D>("Visual");
        foreach (Node child in visual.GetChildren())
            if (child.Name.ToString().StartsWith("ImportedForm", StringComparison.Ordinal))
                child.QueueFree();
        string suffix = formId switch
        {
            "wildheart_ascension" => "WildheartAscension",
            "astral_ascendant" => "AstralAscendant",
            "rift_sovereign" => "RiftSovereign",
            _ => "RiftAwakening"
        };
        string resourcePath = $"res://art/characters/EOTR_Hero_{suffix}.fbx";
        if (!ResourceLoader.Exists(resourcePath)) return;
        PackedScene? packed = GD.Load<PackedScene>(resourcePath);
        if (packed is null) return;
        Node3D model = packed.Instantiate<Node3D>();
        model.Name = "ImportedForm_" + suffix;
        visual.AddChild(model);

        // The CapsuleMesh/SphereMesh in the scene are editor fallback geometry only.
        // Hide them once the preserved Blender hero FBX is loaded so they never stack
        // on top of or masquerade as the original authored protagonist.
        if (visual.GetNodeOrNull<MeshInstance3D>("BodyMesh") is { } fallbackBody)
            fallbackBody.Visible = false;
        if (visual.GetNodeOrNull<MeshInstance3D>("Head") is { } fallbackHead)
            fallbackHead.Visible = false;

        _animationDriver.BindOriginalHero(model);
    }
}
