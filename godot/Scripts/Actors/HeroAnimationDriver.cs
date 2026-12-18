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
    private Skeleton3D? _boundSkeleton;
    private TwoBoneIK3D? _footPlacementModifier;
    private Node3D? _footTargetsRoot;
    private PlayerCharacter? _ikPlayer;

    private sealed class FootIkChain
    {
        public required Node3D Target { get; init; }
        public required Node3D Pole { get; init; }
        public required RayCast3D GroundProbe { get; init; }
        public required int KneeBoneIndex { get; init; }
        public required int FootBoneIndex { get; init; }
    }

    private readonly List<FootIkChain> _footIkChains = [];

    public IReadOnlyCollection<string> AvailableClips => _available;
    public bool HasOriginalAnimationRig =>
        _animationPlayer is not null &&
        GodotObject.IsInstanceValid(_animationPlayer) &&
        _animationTree is not null &&
        GodotObject.IsInstanceValid(_animationTree) &&
        _animationTree.Active;
    public bool HasAnimationTree => HasOriginalAnimationRig;
    public bool IsActionLocked => _actionLocked;
    public bool HasFootPlacementIK =>
        _footPlacementModifier is not null &&
        GodotObject.IsInstanceValid(_footPlacementModifier) &&
        _footPlacementModifier.Active &&
        _footIkChains.Count == 2;
    public int FootIkChainCount => _footIkChains.Count;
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
        _footPlacementModifier = null;
        _footTargetsRoot = null;
        _boundSkeleton = null;
        _ikPlayer = null;
        _footIkChains.Clear();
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

        SetupFootPlacementIK(originalModel);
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

            // All action exits are explicitly travel-enabled and immediate.
            // A one-shot action is returned by _Process only after its imported
            // clip reaches the real end; held states wait for ReleaseActionLock.
            machine.AddTransition(actionName, LocomotionState,
                CreateTransition(.14f, advanceMode: 1, switchMode: 0));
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

    private void SetupFootPlacementIK(Node3D originalModel)
    {
        _footIkChains.Clear();
        _footPlacementModifier = null;
        _boundSkeleton = FindDescendants<Skeleton3D>(originalModel)
            .OrderByDescending(item => item.GetBoneCount())
            .FirstOrDefault();
        _ikPlayer = GetParent() as PlayerCharacter;

        if (_boundSkeleton is null)
            return;

        string[,] boneNames =
        {
            { "LeftUpperLeg", "LeftLowerLeg", "LeftFoot" },
            { "RightUpperLeg", "RightLowerLeg", "RightFoot" }
        };

        int[,] boneIndices = new int[2, 3];
        for (int leg = 0; leg < 2; leg++)
        {
            for (int joint = 0; joint < 3; joint++)
            {
                boneIndices[leg, joint] = _boundSkeleton.FindBone(boneNames[leg, joint]);
                if (boneIndices[leg, joint] < 0)
                {
                    GD.PushWarning($"[EOTR][IK] Original hero is missing bone '{boneNames[leg, joint]}'.");
                    _boundSkeleton = null;
                    return;
                }
            }
        }

        _footTargetsRoot = new Node3D { Name = "FootPlacementIKTargets" };
        originalModel.AddChild(_footTargetsRoot);

        var modifier = new TwoBoneIK3D
        {
            Name = "OriginalHeroTwoBoneFootIK",
            SettingCount = 2,
            Active = true,
            Influence = .62f
        };
        _boundSkeleton.AddChild(modifier);
        _boundSkeleton.Set("modifier_callback_mode_process", 0);

        for (int leg = 0; leg < 2; leg++)
        {
            string side = leg == 0 ? "Left" : "Right";
            var target = new Node3D { Name = side + "FootTarget" };
            var pole = new Node3D { Name = side + "KneePole" };
            _footTargetsRoot.AddChild(target);
            _footTargetsRoot.AddChild(pole);

            var groundProbe = new RayCast3D
            {
                Name = side + "FootGroundProbe",
                TargetPosition = Vector3.Down * .78f,
                CollisionMask = 1,
                Enabled = true,
                HitFromInside = true
            };
            target.AddChild(groundProbe);
            if (_ikPlayer is not null && GodotObject.IsInstanceValid(_ikPlayer))
                groundProbe.AddException(_ikPlayer);

            modifier.SetRootBoneName(leg, boneNames[leg, 0]);
            modifier.SetMiddleBoneName(leg, boneNames[leg, 1]);
            modifier.SetEndBoneName(leg, boneNames[leg, 2]);
            modifier.SetTargetNode(leg, modifier.GetPathTo(target));
            modifier.SetPoleNode(leg, modifier.GetPathTo(pole));
            modifier.SetUseVirtualEnd(leg, false);

            _footIkChains.Add(new FootIkChain
            {
                Target = target,
                Pole = pole,
                GroundProbe = groundProbe,
                KneeBoneIndex = boneIndices[leg, 1],
                FootBoneIndex = boneIndices[leg, 2]
            });
        }

        _footPlacementModifier = modifier;
        GD.Print($"[EOTR][IK] Original hero foot placement configured: " +
            $"{_footIkChains.Count} two-bone leg chains, source bones preserved.");
    }

    private void AddBlendPoint(AnimationNodeBlendSpace2D blend, string canonicalName, Vector2 point)
    {
        if (_clipNames.TryGetValue(canonicalName, out StringName? importedName) &&
            importedName is not null)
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

    public override void _PhysicsProcess(double delta)
    {
        if (!HasFootPlacementIK || _boundSkeleton is null ||
            _footPlacementModifier is null || _playback is null)
            return;

        string state = _playback.GetCurrentNode().ToString();
        bool airborne = _blendPosition.Y > .15f ||
            state is "Jump" or "Fall" or "Dodge" or "Transform" or "Transform_End";
        if (_actionLocked || airborne)
        {
            _footPlacementModifier.Influence = 0f;
            return;
        }

        _footPlacementModifier.Influence =
            _blendPosition.X > .72f ? .28f : .62f;

        Vector3 forward = _ikPlayer is not null && GodotObject.IsInstanceValid(_ikPlayer)
            ? -_ikPlayer.GlobalBasis.Z
            : -_boundSkeleton.GlobalBasis.Z;
        forward.Y = 0;
        if (forward.LengthSquared() < .001f)
            forward = Vector3.Forward;
        forward = forward.Normalized();

        foreach (FootIkChain chain in _footIkChains)
        {
            Transform3D footPose = _boundSkeleton.GlobalTransform *
                _boundSkeleton.GetBoneGlobalPose(chain.FootBoneIndex);
            Transform3D kneePose = _boundSkeleton.GlobalTransform *
                _boundSkeleton.GetBoneGlobalPose(chain.KneeBoneIndex);

            chain.Target.GlobalPosition = footPose.Origin;
            chain.GroundProbe.ForceRaycastUpdate();
            if (chain.GroundProbe.IsColliding())
            {
                Vector3 groundPoint = chain.GroundProbe.GetCollisionPoint();
                chain.Target.GlobalPosition = new Vector3(
                    footPose.Origin.X,
                    groundPoint.Y + .045f,
                    footPose.Origin.Z);
            }

            chain.Pole.GlobalPosition = kneePose.Origin + forward * .34f;
        }
    }

    public override void _Process(double delta)
    {
        if (!_actionLocked || _playback is null ||
            !GodotObject.IsInstanceValid(_playback))
            return;

        if (string.IsNullOrEmpty(_lockedState) ||
            HeldActionStates.Contains(_lockedState) ||
            _playback.GetCurrentNode().ToString() != _lockedState)
            return;

        // Imported Blender clips are allowed to keep their authored loop flags.
        // A non-held action returns only when its actual animation playhead reaches
        // the end; the outgoing state-machine transition is immediate and explicit.
        float clipLength = _playback.GetCurrentLength();
        float playPosition = _playback.GetCurrentPlayPosition();
        if (clipLength <= 0f || playPosition < clipLength - .025f)
            return;

        _playback.Travel(LocomotionState);
        _actionLocked = false;
        _lockedState = "";
        _locomotion = "";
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
            !_clipNames.TryGetValue(canonical, out StringName? importedName) ||
            importedName is null)
            return fallbackSeconds;
        return (float)Math.Clamp(_animationPlayer.GetAnimation(importedName).Length, .1, 5.0);
    }

    public void ReleaseActionLock()
    {
        _actionLocked = false;
        _lockedState = "";
        _locomotion = "";
        if (_playback is not null && GodotObject.IsInstanceValid(_playback))
            _playback.Start(LocomotionState, reset: true);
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

    private static IEnumerable<T> FindDescendants<T>(Node root) where T : Node
    {
        if (root is T match)
            yield return match;

        foreach (Node child in root.GetChildren())
        {
            foreach (T descendant in FindDescendants<T>(child))
                yield return descendant;
        }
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
