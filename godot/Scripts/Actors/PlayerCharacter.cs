using Godot;
using EchoesOfTheRift.Core;
using EchoesOfTheRift.Systems;

namespace EchoesOfTheRift.Actors;

public partial class PlayerCharacter : CharacterBody3D
{
    [Export] public float WalkSpeed { get; set; } = 5.2f;
    [Export] public float SprintSpeed { get; set; } = 8.5f;
    [Export] public float Acceleration { get; set; } = 22f;
    [Export] public float RotationSpeed { get; set; } = 12f;
    [Export] public float JumpVelocity { get; set; } = 8f;
    [Export] public float DodgeSpeed { get; set; } = 12.5f;
    [Export] public float DodgeDuration { get; set; } = .28f;
    [Export] public float CameraSensitivity { get; set; } = .0032f;

    private Node3D _cameraPivot = null!;
    private CombatController _combat = null!;
    private TransformationController _transformation = null!;
    private Vector2 _mobileMove;
    private float _cameraPitch = -.22f;
    private float _dodgeRemaining;
    private Vector3 _dodgeDirection;
    private bool _mouseCameraDrag;

    public override void _Ready()
    {
        AddToGroup("player");
        _cameraPivot = GetNode<Node3D>("CameraPivot");
        _combat = GetNode<CombatController>("CombatController");
        _transformation = GetNode<TransformationController>("TransformationController");
        _cameraPivot.Rotation = new Vector3(_cameraPitch, 0, 0);
        GameState.Instance.PlayerPosition = GlobalPosition;
        ApplyFormVisual(GameState.Instance.ActiveForm);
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
        if (!IsOnFloor())
            Velocity += GetGravity() * delta;
        else
        {
            if (Velocity.Y < 0) Velocity = new Vector3(Velocity.X, -.5f, Velocity.Z);
            if (Input.IsActionJustPressed("jump")) Jump();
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
            float speed = Input.IsActionPressed("sprint") ? SprintSpeed : WalkSpeed;
            if (!string.IsNullOrEmpty(GameState.Instance.ActiveForm) &&
                GameCatalog.Forms.TryGetValue(GameState.Instance.ActiveForm, out FormDefinition? form))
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
        if (Input.IsActionJustPressed("attack_heavy")) _combat.StartAttack(true);
        _combat.SetBlocking(Input.IsActionPressed("block"));
        if (Input.IsActionJustPressed("transform")) _transformation.ActivateNextAvailable();
        if (Input.IsActionJustPressed("ability_primary")) _combat.CastAbility("spiral_core");
        if (Input.IsActionJustPressed("ability_secondary")) _combat.CastAbility("earthbreaker");
        if (Input.IsActionJustPressed("interact")) InteractNearest();

        MoveAndSlide();
        GameState.Instance.PlayerPosition = GlobalPosition;
    }

    public void SetMobileMove(Vector2 value) => _mobileMove = value.LimitLength(1f);

    public void SetMobileAction(string action, bool pressed)
    {
        if (!pressed) { if (action == "block") _combat.SetBlocking(false); return; }
        switch (action)
        {
            case "attack_light": _combat.StartAttack(false); break;
            case "attack_heavy": _combat.StartAttack(true); break;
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
        _cameraPivot.Rotation = new Vector3(
            Mathf.Clamp(_cameraPivot.Rotation.X - relative.Y * CameraSensitivity, -.95f, .36f),
            _cameraPivot.Rotation.Y - relative.X * CameraSensitivity,
            0);
    }

    public void Jump()
    {
        if (IsOnFloor() && GameState.Instance.SpendStamina(8))
            Velocity = new Vector3(Velocity.X, JumpVelocity, Velocity.Z);
    }

    public void Dodge(Vector3 direction)
    {
        if (_dodgeRemaining > 0 || !GameState.Instance.SpendStamina(22)) return;
        if (direction.LengthSquared() < .01f) direction = -GlobalBasis.Z;
        _dodgeDirection = new Vector3(direction.X, 0, direction.Z).Normalized();
        _dodgeRemaining = DodgeDuration;
    }

    public void TakeDamage(float amount, Vector3 sourcePosition)
    {
        float damage = _combat.FilterIncomingDamage(amount);
        if (damage > 0 && _dodgeRemaining <= 0)
            GameState.Instance.ApplyDamage(damage);
    }

    private void InteractNearest()
    {
        WorldInteractable? closest = null;
        float bestDistance = 3.2f;
        foreach (Node node in GetTree().GetNodesInGroup("interactables"))
        {
            if (node is not WorldInteractable interactable) continue;
            float distance = GlobalPosition.DistanceTo(interactable.GlobalPosition);
            if (distance >= bestDistance) continue;
            bestDistance = distance;
            closest = interactable;
        }
        closest?.Interact(this);
    }

    public void ApplyFormVisual(string formId)
    {
        Node3D visual = GetNode<Node3D>("Visual");
        foreach (Node child in visual.GetChildren())
            if (child.Name.ToString().StartsWith("ImportedForm", StringComparison.Ordinal))
                child.QueueFree();

        string suffix = formId switch
        {
            "rift_awakening" => "RiftAwakening",
            "wildheart_ascension" => "WildheartAscension",
            "astral_ascendant" => "AstralAscendant",
            "rift_sovereign" => "RiftSovereign",
            _ => ""
        };
        if (suffix.Length == 0) return;
        string resourcePath = $"res://art/characters/EOTR_Hero_{suffix}.fbx";
        if (!ResourceLoader.Exists(resourcePath)) return;
        PackedScene? packed = GD.Load<PackedScene>(resourcePath);
        if (packed is null) return;
        Node3D model = packed.Instantiate<Node3D>();
        model.Name = "ImportedForm_" + suffix;
        visual.AddChild(model);
    }
}
