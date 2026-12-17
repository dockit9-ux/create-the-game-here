using Godot;
using EchoesOfTheRift.Actors;

namespace EchoesOfTheRift.World;

/// <summary>
/// Godot C# port of Unity PlayerInteractor. Owns target selection, prompt changes
/// and interaction dispatch. The player motor only forwards input to this component.
/// </summary>
public partial class PlayerInteractor : Node
{
    [Export(PropertyHint.Range, "0.1,8,0.1")]
    public float InteractionRadius { get; set; } = 2.4f;

    [Export(PropertyHint.Range, "0.05,1,0.05")]
    public float ScanInterval { get; set; } = .15f;

    [Export] public NodePath InteractionOriginPath { get; set; } = new();

    private PlayerCharacter _owner = null!;
    private Node3D? _interactionOrigin;
    private Node? _activeNode;
    private IWorldInteractable? _activeTarget;
    private string _currentPrompt = "";
    private float _scanClock;
    private SphereShape3D? _interactionSphere;
    private PhysicsShapeQueryParameters3D? _interactionQuery;
    private readonly HashSet<ulong> _seenInteractables = [];

    public event Action<string>? PromptChanged;
    public event Action? Interacted;

    public string CurrentPrompt => _currentPrompt;
    public bool HasTarget => _activeTarget is not null;

    public override void _Ready()
    {
        _owner = GetParent<PlayerCharacter>();
        _interactionOrigin = string.IsNullOrWhiteSpace(InteractionOriginPath.ToString())
            ? _owner
            : GetNodeOrNull<Node3D>(InteractionOriginPath) ?? _owner;
        _interactionSphere = new SphereShape3D
        {
            Radius = Math.Max(.1f, InteractionRadius)
        };
        _interactionQuery = new PhysicsShapeQueryParameters3D
        {
            Shape = _interactionSphere,
            CollisionMask = WorldInteractionLayers.Interactable,
            CollideWithAreas = true,
            CollideWithBodies = true
        };
        var excludedRids = new Godot.Collections.Array<Rid>();
        excludedRids.Add(_owner.GetRid());
        _interactionQuery.Exclude = excludedRids;
    }

    /// <summary>
    /// Godot counterpart of Unity Configure(InputActionAsset, MobileTouchInput, origin).
    /// InputMap and MobileControls dispatch into PlayerCharacter; this method keeps
    /// the authored origin and scan budget configurable without a Unity Input package.
    /// </summary>
    public void Configure(Node3D? origin, float radius = 2.4f, float scanInterval = .15f)
    {
        _interactionOrigin = origin is not null && GodotObject.IsInstanceValid(origin)
            ? origin
            : _owner;
        InteractionRadius = float.IsFinite(radius) ? Math.Max(.1f, radius) : 2.4f;
        ScanInterval = float.IsFinite(scanInterval) ? Math.Max(.05f, scanInterval) : .15f;
        if (_interactionSphere is not null)
            _interactionSphere.Radius = InteractionRadius;
        _scanClock = ScanInterval;
        RefreshTarget(ScanInterval, force: true);
    }

    public void ClearTarget()
    {
        if (_activeNode is null && _activeTarget is null && _currentPrompt.Length == 0)
            return;
        _activeNode = null;
        _activeTarget = null;
        _currentPrompt = "";
        PromptChanged?.Invoke(_currentPrompt);
    }

    public void RefreshTarget(float delta, bool force = false)
    {
        _scanClock += Math.Max(0, delta);
        if (!force && _scanClock < Math.Max(.05f, ScanInterval))
            return;
        _scanClock = 0;

        Node? closestNode = null;
        IWorldInteractable? closestTarget = null;
        string closestPrompt = "";
        float bestDistanceSquared = Math.Max(.1f, InteractionRadius);
        bestDistanceSquared *= bestDistanceSquared;
        Vector3 origin = _interactionOrigin is not null &&
            GodotObject.IsInstanceValid(_interactionOrigin)
                ? _interactionOrigin.GlobalPosition
                : _owner.GlobalPosition;

        if (_interactionSphere is null || _interactionQuery is null)
            return;

        _interactionSphere.Radius = Math.Max(.1f, InteractionRadius);
        _interactionQuery.Transform = new Transform3D(Basis.Identity, origin);
        _interactionQuery.CollisionMask = WorldInteractionLayers.Interactable;

        PhysicsDirectSpaceState3D space = _owner.GetWorld3D().DirectSpaceState;
        Godot.Collections.Array<Godot.Collections.Dictionary> overlaps =
            space.IntersectShape(_interactionQuery, 24);

        _seenInteractables.Clear();
        foreach (Godot.Collections.Dictionary result in overlaps)
        {
            if (!result.TryGetValue("collider", out Variant colliderValue))
                continue;

            Node? colliderNode = colliderValue.AsGodotObject() as Node;
            Node? candidateNode = colliderNode;
            IWorldInteractable? interactable = null;
            Node3D? interactableNode = null;

            // Area3D and StaticBody3D colliders may sit below their interaction
            // script. Walk parents just as Unity GetComponentInParent did.
            while (candidateNode is not null && candidateNode != _owner.GetTree().Root)
            {
                if (candidateNode is IWorldInteractable found &&
                    candidateNode is Node3D node3D)
                {
                    interactable = found;
                    interactableNode = node3D;
                    break;
                }
                candidateNode = candidateNode.GetParent();
            }

            if (interactable is null || interactableNode is null ||
                !GodotObject.IsInstanceValid(interactableNode))
                continue;

            ulong instanceId = interactableNode.GetInstanceId();
            if (!_seenInteractables.Add(instanceId))
                continue;

            // Match the Unity prompt policy: a disabled interaction may still
            // present an explanatory prompt (locked gates, full inventory, etc.).
            bool canInteract = interactable.CanInteract(_owner);
            string prompt = interactable.GetPrompt(_owner);
            if (!canInteract && string.IsNullOrWhiteSpace(prompt))
                continue;

            float distanceSquared = origin.DistanceSquaredTo(colliderNode is Node3D collider3D
                ? collider3D.GlobalPosition
                : interactableNode.GlobalPosition);
            if (distanceSquared >= bestDistanceSquared)
                continue;

            bestDistanceSquared = distanceSquared;
            closestNode = interactableNode;
            closestTarget = interactable;
            closestPrompt = prompt;
        }

        if (_activeNode == closestNode && ReferenceEquals(_activeTarget, closestTarget) &&
            string.Equals(_currentPrompt, closestPrompt, StringComparison.Ordinal))
            return;

        _activeNode = closestNode;
        _activeTarget = closestTarget;
        _currentPrompt = closestPrompt;
        PromptChanged?.Invoke(_currentPrompt);
    }

    public bool TryInteract()
    {
        if (_activeTarget is null || _activeNode is null ||
            !GodotObject.IsInstanceValid(_activeNode) ||
            !_activeTarget.CanInteract(_owner))
            return false;

        if (!_activeTarget.Interact(_owner))
            return false;

        Interacted?.Invoke();
        RefreshTarget(ScanInterval, force: true);
        return true;
    }

    public override void _ExitTree()
    {
        ClearTarget();
        _interactionQuery = null;
        _interactionSphere = null;
        _seenInteractables.Clear();
    }
}
