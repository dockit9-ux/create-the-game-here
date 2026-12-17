using Godot;

namespace EchoesOfTheRift.Actors;

/// <summary>
/// Drives the animation clips embedded in the preserved Blender/FBX hero rigs.
/// Locomotion is blended in a real AnimationTree BlendSpace2D; actions are
/// cross-faded through a state machine. The imported AnimationPlayer remains
/// the clip library and is never played directly after the tree is activated.
/// </summary>
public partial class HeroAnimationDriver : Node
{
    private const string LocomotionState = "Locomotion";
    private static readonly HashSet<string> LocomotionClips = new(StringComparer.OrdinalIgnoreCase)
    {
        "Idle", "Walk", "Run", "Jump", "Fall"
    };

    // These animations are intentionally held until gameplay releases them.
    // One-shot attacks and reactions automatically return to locomotion.
    private static readonly HashSet<string> HeldActionStates = new(StringComparer.OrdinalIgnoreCase)
    {
        "Block", "Victory", "Defeat", "Transform", "Transform_End"
    };

    private AnimationPlayer? _animationPlayer;
    private AnimationTree? _animationTree;
    private AnimationNodeStateMachinePlayback? _playback;
    private readonly Dictionary<string, StringName> _clipNames =
        new(StringComparer.OrdinalIgnoreCase);
    private readonly HashSet<string> _available = new(StringComparer.OrdinalIgnoreCase);
    private bool _actionLocked;
    private string _lockedState = "";
    private string _locomotion = "Idle";
    private Vector2 _blendPosition;

    public IReadOnlyCollection<string> AvailableClips => _available;
    public bool HasOriginalAnimationRig =>
        _animationPlayer is not null &&
        GodotObject.IsInstanceValid(_animationPlayer) &&
        _animationTree is not null &&
        GodotObject.IsInstanceValid(_animationTree) &&
        _animationTree.Active;
    public bool HasAnimationTree => HasOriginalAnimationRig;
    public bool IsActionLocked => _actionLocked;
    public bool HasLocomotionBlendSpace =>
        LocomotionBlendPointCount == 5 && LocomotionNodeType == nameof(AnimationNodeBlendSpace2D);
    public int LocomotionBlendPointCount =>
        _animationTree?.TreeRoot is AnimationNodeStateMachine root &&
        root.GetNode(LocomotionState) is AnimationNodeBlendSpace2D blend
            ? blend.GetBlendPointCount()
            : 0;
    public string AnimationTreeRootType => _animationTree?.TreeRoot?.GetType().Name ?? "";
    public string LocomotionNodeType =>
        _animationTree?.TreeRoot is AnimationNodeStateMachine root
            ? root.GetNode(LocomotionState)?.GetType().Name ?? ""
            : "";
    public int AnimationStateCount =>
        _animationTree?.TreeRoot is AnimationNodeStateMachine machine
            ? machine.GetNodeList().Count
            : 0;
    public string CurrentAnimationState =>
        _playback is not null && GodotObject.IsInstanceValid(_playback)
            ? _playback.GetCurrentNode().ToString()
            : "";

    public void BindOriginalHero(Node3D originalModel)
    {
        ArgumentNullException.ThrowIfNull(originalModel);

        _animationTree?.QueueFree();
        _animationTree = null;
        _playback = null;
        _animationPlayer = FindAnimationPlayer(originalModel);
        _clipNames.Clear();
        _available.Clear();
        _actionLocked = false;
        _lockedState = "";
        _locomotion = "Idle";
        _blendPosition = Vector2.Zero;

        if (_animationPlayer is null)
        {
            GD.PushError($"Original FBX hero '{originalModel.Name}' has no imported AnimationPlayer.");
            return;
        }

        foreach (StringName importedName in _animationPlayer.GetAnimationList())
        {
            string actualName = importedName.ToString();
            string canonical = CanonicalClipName(actualName);
            if (string.IsNullOrWhiteSpace(canonical))
                continue;

            _available.Add(canonical);
            if (!_clipNames.ContainsKey(canonical))
                _clipNames.Add(canonical, importedName);
        }

        if (!BuildAnimationTree(originalModel))
        {
            GD.PushError($"Original FBX hero '{originalModel.Name}' could not build its AnimationTree. " +
                "Required Idle/Walk/Run/Jump/Fall source clips must be present.");
            return;
        }

        _playback!.Start(LocomotionState);
        SetBlendPosition(Vector2.Zero);
        GD.Print($"[EOTR] Original hero rig bound through AnimationTree: " +
            $"{_available.Count} source clips, {AnimationStateCount} states.");
    }

    private bool BuildAnimationTree(Node3D originalModel)
    {
        if (_animationPlayer is null)
            return false;

        foreach (string required in LocomotionClips)
        {
            if (!_clipNames.ContainsKey(required))
                return false;
        }

        var locomotion = new AnimationNodeBlendSpace2D
        {
            MinSpace = Vector2.Zero,
            MaxSpace = Vector2.One,
            AutoTriangles = true,
            XLabel = "Horizontal speed",
            YLabel = "Airborne phase"
        };

        AddBlendPoint(locomotion, "Idle", new Vector2(0f, 0f));
        AddBlendPoint(locomotion, "Walk", new Vector2(.48f, 0f));
        AddBlendPoint(locomotion, "Run", new Vector2(1f, 0f));
        AddBlendPoint(locomotion, "Jump", new Vector2(0f, 1f));
        AddBlendPoint(locomotion, "Fall", new Vector2(1f, 1f));

        var machine = new AnimationNodeStateMachine();
        machine.AddNode(LocomotionState, locomotion, Vector2.Zero);
        machine.AddTransition("Start", LocomotionState, CreateTransition(.12f));

        var actionNodes = _clipNames.Keys
            .Where(name => !LocomotionClips.Contains(name) &&
                !string.Equals(name, "RESET", StringComparison.OrdinalIgnoreCase))
            .OrderBy(name => name, StringComparer.OrdinalIgnoreCase)
            .ToArray();

        int actionIndex = 0;
        foreach (string actionName in actionNodes)
        {
            StringName importedName = _clipNames[actionName];
            machine.AddNode(actionName,
                new AnimationNodeAnimation { Animation = importedName },
                new Vector2(320f + (actionIndex % 4) * 240f, (actionIndex / 4) * 140f));
            machine.AddTransition(LocomotionState, actionName, CreateTransition(.10f));

            if (HeldActionStates.Contains(actionName))
            {
                // Held clips (guard, victory, defeat, transformation) have an
                // explicit manual exit so release/skip always restores locomotion.
                machine.AddTransition(actionName, LocomotionState,
                    CreateTransition(.14f, advanceMode: 1, switchMode: 0));
            }
            else
            {
                // AtEnd plus break_loop_at_end guarantees a one-shot can leave
                // even when an imported source clip was accidentally marked looping.
                machine.AddTransition(actionName, LocomotionState,
                    CreateTransition(.14f, advanceMode: 1, switchMode: 2, breakLoop: true));
            }
            actionIndex++;
        }

        var tree = new AnimationTree
        {
            Name = "HeroAnimationTree",
            TreeRoot = machine,
            Active = false
        };
        originalModel.AddChild(tree);
        tree.AnimPlayer = tree.GetPathTo(_animationPlayer);
        tree.Set("callback_mode_process", 0); // AnimationMixer physics callback.
        tree.Active = true;

        var playback = (AnimationNodeStateMachinePlayback)tree.Get("parameters/playback");
        if (playback is null)
        {
            tree.QueueFree();
            return false;
        }

        _animationTree = tree;
        _playback = playback;
        return true;
    }

    private void AddBlendPoint(AnimationNodeBlendSpace2D blend, string canonicalName, Vector2 point)
    {
        if (_clipNames.TryGetValue(canonicalName, out StringName importedName))
        {
            blend.AddBlendPoint(
                new AnimationNodeAnimation { Animation = importedName },
                point,
                name: canonicalName);
        }
    }

    private static AnimationNodeStateMachineTransition CreateTransition(
        float crossFadeSeconds,
        int advanceMode = 1,
        int switchMode = 0,
        bool breakLoop = false)
    {
        var transition = new AnimationNodeStateMachineTransition
        {
            XfadeTime = crossFadeSeconds
        };
        transition.Set("advance_mode", advanceMode);
        transition.Set("switch_mode", switchMode);
        transition.Set("break_loop_at_end", breakLoop);
        return transition;
    }

    private static AnimationPlayer? FindAnimationPlayer(Node root)
    {
        if (root is AnimationPlayer player)
            return player;

        foreach (Node child in root.GetChildren())
        {
            AnimationPlayer? found = FindAnimationPlayer(child);
            if (found is not null)
                return found;
        }
        return null;
    }

    public override void _Process(double delta)
    {
        if (!_actionLocked || _playback is null ||
            !GodotObject.IsInstanceValid(_playback))
            return;

        // One-shot action states are wired to return to Locomotion at clip end.
        // Clear the gameplay lock only after that state-machine transition occurs.
        if (_playback.GetCurrentNode() == LocomotionState &&
            !string.IsNullOrEmpty(_lockedState) &&
            !HeldActionStates.Contains(_lockedState))
        {
            _actionLocked = false;
            _lockedState = "";
            _locomotion = "";
        }
    }

    public bool PlayAction(params string[] preferredClipNames)
    {
        if (!HasOriginalAnimationRig || _playback is null || preferredClipNames.Length == 0)
            return false;

        string? stateName = preferredClipNames
            .Select(ResolveClip)
            .FirstOrDefault(value => value is not null);
        if (stateName is null || !_clipNames.ContainsKey(stateName) ||
            LocomotionClips.Contains(stateName))
            return false;

        _actionLocked = true;
        _lockedState = stateName;
        _locomotion = "";
        if (CurrentAnimationState == stateName)
            _playback.Start(stateName, reset: true);
        else
            _playback.Travel(stateName);
        return true;
    }

    public void UpdateLocomotion(bool grounded, float horizontalSpeed, float verticalSpeed)
    {
        if (!HasOriginalAnimationRig || _actionLocked)
            return;

        Vector2 target;
        if (!grounded)
        {
            target = verticalSpeed > .15f
                ? new Vector2(0f, 1f)
                : new Vector2(1f, 1f);
        }
        else
        {
            float normalizedSpeed = Mathf.Clamp(horizontalSpeed / 8.5f, 0f, 1f);
            target = new Vector2(normalizedSpeed, 0f);
        }

        _locomotion = !grounded
            ? (verticalSpeed > .15f ? "Jump" : "Fall")
            : horizontalSpeed > 6.2f
                ? "Run"
                : horizontalSpeed > .3f ? "Walk" : "Idle";

        SetBlendPosition(target);
        if (_playback!.GetCurrentNode() != LocomotionState)
            _playback.Travel(LocomotionState);
    }

    private void SetBlendPosition(Vector2 position)
    {
        _blendPosition = position.Clamp(Vector2.Zero, Vector2.One);
        if (_animationTree is not null && GodotObject.IsInstanceValid(_animationTree))
            _animationTree.Set("parameters/Locomotion/blend_position", _blendPosition);
    }

    public void PlayLocomotionClip(params string[] names)
    {
        if (!HasOriginalAnimationRig || _playback is null)
            return;

        string? requested = names.Select(ResolveClip).FirstOrDefault(value => value is not null);
        Vector2 blend = requested switch
        {
            "Walk" => new Vector2(.48f, 0f),
            "Run" => new Vector2(1f, 0f),
            "Jump" => new Vector2(0f, 1f),
            "Fall" => new Vector2(1f, 1f),
            _ => Vector2.Zero
        };

        _actionLocked = false;
        _lockedState = "";
        _locomotion = requested ?? "Idle";
        SetBlendPosition(blend);
        _playback.Travel(LocomotionState);
    }

    public float GetClipLength(string clipName, float fallbackSeconds = 1f)
    {
        string? canonical = ResolveClip(clipName);
        if (_animationPlayer is null || canonical is null ||
            !_clipNames.TryGetValue(canonical, out StringName importedName))
            return fallbackSeconds;
        return (float)Math.Clamp(_animationPlayer.GetAnimation(importedName).Length, .1, 5.0);
    }

    public void ReleaseActionLock()
    {
        _actionLocked = false;
        _lockedState = "";
        _locomotion = "";
        if (_playback is not null && GodotObject.IsInstanceValid(_playback))
            _playback.Travel(LocomotionState);
    }

    public bool HasClip(string clipName) => ResolveClip(clipName) is not null;

    /// <summary>
    /// Godot's FBX importer may namespace clips with their source armature or animation
    /// library (for example "Armature|Idle"). The imported name is preserved for the
    /// AnimationNodeAnimation resource; only the state-machine key is canonicalized.
    /// </summary>
    private string? ResolveClip(string requestedName)
    {
        if (string.IsNullOrWhiteSpace(requestedName))
            return null;

        string canonical = CanonicalClipName(requestedName);
        return _clipNames.ContainsKey(canonical) ? canonical : null;
    }

    private static string CanonicalClipName(string clipName)
    {
        int separator = Math.Max(clipName.LastIndexOf('|'),
            Math.Max(clipName.LastIndexOf('/'), clipName.LastIndexOf(':')));
        return separator >= 0 && separator < clipName.Length - 1
            ? clipName[(separator + 1)..]
            : clipName;
    }
}
