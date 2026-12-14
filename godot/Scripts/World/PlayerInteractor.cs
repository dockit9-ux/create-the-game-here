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

    private PlayerCharacter _owner = null!;
    private Node? _activeNode;
    private IWorldInteractable? _activeTarget;
    private string _currentPrompt = "";
    private float _scanClock;

    public event Action<string>? PromptChanged;
    public event Action? Interacted;

    public string CurrentPrompt => _currentPrompt;
    public bool HasTarget => _activeTarget is not null;

    public override void _Ready()
    {
        _owner = GetParent<PlayerCharacter>();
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
        Vector3 origin = _owner.GlobalPosition;

        foreach (Node node in _owner.GetTree().GetNodesInGroup("interactables"))
        {
            if (node is not Node3D targetNode ||
                !GodotObject.IsInstanceValid(targetNode) ||
                node is not IWorldInteractable interactable)
                continue;

            // Keep explanatory prompts for unavailable interactions (locked door,
            // full inventory, recovering resource), matching the Unity controller.
            string prompt = interactable.GetPrompt(_owner);
            if (string.IsNullOrWhiteSpace(prompt))
                continue;

            float distanceSquared = origin.DistanceSquaredTo(targetNode.GlobalPosition);
            if (distanceSquared >= bestDistanceSquared)
                continue;

            bestDistanceSquared = distanceSquared;
            closestNode = node;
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
        _activeNode = null;
        _activeTarget = null;
        _currentPrompt = "";
    }
}
