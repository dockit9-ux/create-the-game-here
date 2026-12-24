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
    private const string UpperIdleState = "UpperIdle";
    private static readonly HashSet<string> LocomotionClips = new(StringComparer.OrdinalIgnoreCase)
    {
        "Idle", "Walk", "Run", "Jump", "Fall"
    };

    // These animations are intentionally held until gameplay releases them.
    // One-shot attacks and reactions automatically return to locomotion.
    private static readonly HashSet<string> HeldActionStates = new(StringComparer.OrdinalIgnoreCase)
    {
        "Block", "Victory", "Defeat", "Transform", "Transform_End", "Dialogue_Talk"
    };

    private static readonly HashSet<string> FullBodyActionStates = new(StringComparer.OrdinalIgnoreCase)
    {
        "Dodge", "Victory", "Defeat", "Transform", "Transform_End",
        "Cinematic_RiftAwakening"
    };

    private AnimationPlayer? _animationPlayer;
    private AnimationTree? _animationTree;
    private AnimationNodeStateMachinePlayback? _playback;
    private AnimationNodeStateMachinePlayback? _upperPlayback;
    private bool _upperActionLocked;
    private string _upperLockedState = "";
    private int _upperBodyFilterTrackCount;
    private int _visualDetailPieceCount;
    private int _visualArmorPieceCount;
    private readonly HashSet<string> _upperBodyMatchedBoneNames =
        new(StringComparer.OrdinalIgnoreCase);
    private static readonly string[] RequiredUpperBodyTrackBones =
    [
        "Spine", "Chest", "Neck", "Head",
        "LeftShoulder", "LeftUpperArm", "LeftLowerArm", "LeftHand",
        "RightShoulder", "RightUpperArm", "RightLowerArm", "RightHand"
    ];
    private readonly Dictionary<string, StringName> _clipNames =
        new(StringComparer.OrdinalIgnoreCase);
    private readonly HashSet<string> _available = new(StringComparer.OrdinalIgnoreCase);
    private bool _actionLocked;
    private string _lockedState = "";
    private string _locomotion = "Idle";
    private Vector2 _blendPosition;
    private Skeleton3D? _boundSkeleton;
    private SpringBoneSimulator3D? _hairSpringSimulator;
    private TwoBoneIK3D? _footPlacementModifier;
    private Node3D? _footTargetsRoot;
    private PlayerCharacter? _ikPlayer;
    private Node3D? _facialLookTarget;
    private float _facialGazeWeight;
    private const float FacialGazeResponse = 8.5f;
    private readonly Dictionary<int, Quaternion> _eyeRestRotations = new();
    private readonly Dictionary<int, Quaternion> _eyelidRestRotations = new();
    private readonly Dictionary<int, Quaternion> _facialExpressionRestRotations = new();
    private string _activeCinematicFacialExpression = "";
    private float _cinematicFacialExpressionElapsed;
    private const float CinematicFacialExpressionDuration = .92f;
    private float _blinkTimer = 3.8f;
    private float _blinkElapsed;
    private float _blinkDurationSeconds = BlinkDurationSeconds;
    private bool _blinkActive;
    private const float BlinkDurationSeconds = .18f;
    private readonly Dictionary<string, TwoBoneIK3D> _handIkModifiers =
        new(StringComparer.OrdinalIgnoreCase);
    private readonly Dictionary<string, Node3D> _handIkTargets =
        new(StringComparer.OrdinalIgnoreCase);
    private readonly Dictionary<string, Node3D> _handIkPoles =
        new(StringComparer.OrdinalIgnoreCase);
    // Cache each arm's authored elbow bend from the unmodified imported rig.
    // Recomputing it from the already-IK-modified elbow creates a feedback loop.
    private readonly Dictionary<string, Vector3> _handIkRestBendDirections =
        new(StringComparer.OrdinalIgnoreCase);
    private readonly Dictionary<string, float> _handIkElbowAxisFractions =
        new(StringComparer.OrdinalIgnoreCase);
    // Select the pole hemisphere from the first real solver result for this target.
    // Mirrored/imported arm rigs can use opposite bend hemispheres even when the
    // hierarchy and bone names are identical.
    private readonly Dictionary<string, float> _handIkPoleSigns =
        new(StringComparer.OrdinalIgnoreCase);
    private readonly Dictionary<string, float> _handIkPreviousTargetErrors =
        new(StringComparer.OrdinalIgnoreCase);
    private readonly HashSet<string> _handIkPoleCalibrationPending =
        new(StringComparer.OrdinalIgnoreCase);
    private readonly Dictionary<string, Callable> _handIkModifierCallbacks =
        new(StringComparer.OrdinalIgnoreCase);
    private readonly Dictionary<string, MeshInstance3D> _weaponVisuals =
        new(StringComparer.OrdinalIgnoreCase);
    private readonly Dictionary<string, BoneAttachment3D> _weaponTrailAttachments =
        new(StringComparer.OrdinalIgnoreCase);
    private readonly Dictionary<string, Trail3D> _weaponTrails =
        new(StringComparer.OrdinalIgnoreCase);
    private float _weaponTrailStartDelayRemaining;
    private float _weaponTrailEmitRemaining;
    private float _weaponTrailActiveDuration;
    private string _pendingWeaponTrailStyle = "";
    private bool _pendingWeaponTrailHeavy;
    private bool _weaponTrailPending;
    private static readonly string[] RequiredWeaponVisualStyles =
    [
        "single_sword", "dual_blades", "greatsword", "spear", "bow", "energy_weapon"
    ];
    private string _activeWeaponVisualStyle = "";
    private string _activeHeroFormId = "rift_awakening";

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
    public bool HasHandPlacementIK => _handIkModifiers.Count == 2 &&
        _handIkModifiers.Values.All(modifier =>
            GodotObject.IsInstanceValid(modifier) && modifier.Active);
    public int HandIkChainCount => _handIkModifiers.Count;
    public int AvailableWeaponVisualCount => _weaponVisuals.Count;
    public int VisibleWeaponVisualCount => _weaponVisuals.Values.Count(mesh =>
        GodotObject.IsInstanceValid(mesh) && mesh.Visible);
    public string ActiveWeaponVisualStyle => _activeWeaponVisualStyle;
    public string ActiveHeroFormId => _activeHeroFormId;
    public bool HasCompleteWeaponVisualSet =>
        RequiredWeaponVisualStyles.All(_weaponVisuals.ContainsKey);
    public int WeaponTrailCount => _weaponTrails.Count;
    public bool IsWeaponTrailPending => _weaponTrailPending;
    public bool HasCompleteWeaponTrailSet =>
        _weaponTrails.ContainsKey("LeftHand") && _weaponTrails.ContainsKey("RightHand");
    public bool IsRightWeaponTrailEmitting =>
        _weaponTrails.TryGetValue("RightHand", out Trail3D? right) &&
        GodotObject.IsInstanceValid(right) && right.Emitting;
    public bool IsLeftWeaponTrailEmitting =>
        _weaponTrails.TryGetValue("LeftHand", out Trail3D? left) &&
        GodotObject.IsInstanceValid(left) && left.Emitting;
    public float RightWeaponTrailLength =>
        _weaponTrails.TryGetValue("RightHand", out Trail3D? right) &&
        GodotObject.IsInstanceValid(right) ? right.GetCurrentLength() : 0f;
    public float LeftWeaponTrailLength =>
        _weaponTrails.TryGetValue("LeftHand", out Trail3D? left) &&
        GodotObject.IsInstanceValid(left) ? left.GetCurrentLength() : 0f;

    public bool HasFacialEyeRig =>
        _eyeRestRotations.Count == 2 && _eyelidRestRotations.Count == 2;
    public bool IsBlinking => _blinkActive;
    public float FacialGazeWeight => _facialGazeWeight;

    public bool IsDialoguePresentationActive { get; private set; }

    public bool HasOriginalAnimationRig =>
        _animationPlayer is not null &&
        GodotObject.IsInstanceValid(_animationPlayer) &&
        _animationTree is not null &&
        GodotObject.IsInstanceValid(_animationTree) &&
        _animationTree.Active;
    public bool HasAnimationTree => HasOriginalAnimationRig;
    public bool IsActionLocked => _actionLocked || _upperActionLocked;
    public bool IsUpperBodyActionActive => _upperActionLocked;
    public int UpperBodyFilterTrackCount => _upperBodyFilterTrackCount;
    public int VisualDetailPieceCount => _visualDetailPieceCount;
    public int VisualArmorPieceCount => _visualArmorPieceCount;
    public bool HasHairSecondaryMotion =>
        _hairSpringSimulator is not null &&
        GodotObject.IsInstanceValid(_hairSpringSimulator) &&
        _hairSpringSimulator.Active &&
        _hairSpringSimulator.SettingCount == 2 &&
        _hairSpringSimulator.GetRootBoneName(0) == "Hair_Back_L_01" &&
        _hairSpringSimulator.GetEndBoneName(0) == "Hair_Back_L_03" &&
        _hairSpringSimulator.GetRootBoneName(1) == "Hair_Back_R_01" &&
        _hairSpringSimulator.GetEndBoneName(1) == "Hair_Back_R_03" &&
        _hairSpringSimulator.GetJointCount(0) >= 2 &&
        _hairSpringSimulator.GetJointCount(1) >= 2;
    public IReadOnlyCollection<string> UpperBodyMatchedBoneNames =>
        _upperBodyMatchedBoneNames;
    public string MatchedUpperBodyBoneNames =>
        string.Join(",", _upperBodyMatchedBoneNames.OrderBy(value => value, StringComparer.OrdinalIgnoreCase));
    public bool HasRequiredUpperBodyTrackCoverage =>
        RequiredUpperBodyTrackBones.All(_upperBodyMatchedBoneNames.Contains);
    public Vector2 CurrentLocomotionBlendPosition => _blendPosition;
    public bool HasUpperBodyLayer =>
        _upperPlayback is not null &&
        GodotObject.IsInstanceValid(_upperPlayback) &&
        _animationTree?.TreeRoot is AnimationNodeBlendTree blendTree &&
        blendTree.GetNode("UpperBodyLayer") is AnimationNodeBlend2 layer &&
        layer.FilterEnabled &&
        _upperBodyFilterTrackCount > 0;
    public bool HasFootPlacementIK =>
        _footPlacementModifier is not null &&
        GodotObject.IsInstanceValid(_footPlacementModifier) &&
        _footPlacementModifier.Active &&
        _footIkChains.Count == 2;
    public int FootIkChainCount => _footIkChains.Count;
    public bool HasLocomotionBlendSpace =>
        LocomotionBlendPointCount == 5 && LocomotionNodeType == nameof(AnimationNodeBlendSpace2D);
    public int LocomotionBlendPointCount =>
        _animationTree?.TreeRoot is AnimationNodeBlendTree graph &&
        graph.GetNode("Base") is AnimationNodeStateMachine root &&
        root.GetNode(LocomotionState) is AnimationNodeBlendSpace2D blend
            ? blend.GetBlendPointCount()
            : 0;
    public string AnimationTreeRootType => _animationTree?.TreeRoot?.GetType().Name ?? "";
    public string LocomotionNodeType =>
        _animationTree?.TreeRoot is AnimationNodeBlendTree graph &&
        graph.GetNode("Base") is AnimationNodeStateMachine root
            ? root.GetNode(LocomotionState)?.GetType().Name ?? ""
            : "";
    public int AnimationStateCount =>
        _animationTree?.TreeRoot is AnimationNodeBlendTree graph &&
        graph.GetNode("Base") is AnimationNodeStateMachine baseMachine &&
        graph.GetNode("UpperActions") is AnimationNodeStateMachine upperMachine
            ? baseMachine.GetNodeList().Count + upperMachine.GetNodeList().Count
            : 0;
    public string CurrentAnimationState
    {
        get
        {
            if (_actionLocked && _playback is not null && GodotObject.IsInstanceValid(_playback))
                return _playback.GetCurrentNode().ToString();
            if (_upperActionLocked && _upperPlayback is not null && GodotObject.IsInstanceValid(_upperPlayback))
                return _upperPlayback.GetCurrentNode().ToString();
            return _playback is not null && GodotObject.IsInstanceValid(_playback)
                ? _playback.GetCurrentNode().ToString()
                : "";
        }
    }

    public override void _ExitTree()
    {
        // The imported FBX hierarchy is owned by the parent model. Release every
        // driver-held reference before that hierarchy destroys its Skeleton3D,
        // AnimationPlayer, skinned meshes, bone attachments and render resources.
        ReleaseBoundHeroResources();
    }

    /// <summary>
    /// Stops the imported animation graph and clears all driver-owned references to
    /// the currently bound FBX rig. The parent model remains the sole owner of the
    /// imported hierarchy and is responsible for freeing its nodes.
    /// </summary>
    public void ReleaseBoundHeroResources()
    {
        StopWeaponTrails();
        ReleaseAnimationTree();
        ReleaseHandIkModifierCallbacks();

        AnimationPlayer? player = _animationPlayer;
        _animationPlayer = null;
        if (player is not null && GodotObject.IsInstanceValid(player))
        {
            player.Stop();
            player.ClearQueue();
            player.ClearCaches();

            // The AnimationPlayer owns imported AnimationLibrary resources.
            // ClearCaches() only releases animated-node bindings; removing each
            // library also drops its Animation resources after the AnimationTree
            // graph has been detached above.
            int releasedLibraries = 0;
            foreach (StringName libraryName in player.GetAnimationLibraryList())
            {
                if (!player.HasAnimationLibrary(libraryName))
                    continue;
                player.RemoveAnimationLibrary(libraryName);
                releasedLibraries++;
            }
            GD.Print(
                $"[EOTR][HERO_ANIMATION_LIBRARIES_RELEASED] form={_activeHeroFormId}; " +
                $"libraries={releasedLibraries}; remaining={player.GetAnimationLibraryList().Count}.");
        }

        _playback = null;
        _upperPlayback = null;
        _boundSkeleton = null;
        _hairSpringSimulator = null;
        _footPlacementModifier = null;
        _footTargetsRoot = null;
        _ikPlayer = null;
        _facialLookTarget = null;

        _footIkChains.Clear();
        _upperBodyMatchedBoneNames.Clear();
        _clipNames.Clear();
        _available.Clear();
        _eyeRestRotations.Clear();
        _eyelidRestRotations.Clear();
        _facialExpressionRestRotations.Clear();
        _handIkModifiers.Clear();
        _handIkTargets.Clear();
        _handIkPoles.Clear();
        _handIkRestBendDirections.Clear();
        _handIkElbowAxisFractions.Clear();
        _handIkPoleSigns.Clear();
        _handIkPreviousTargetErrors.Clear();
        _handIkPoleCalibrationPending.Clear();
        _handIkModifierCallbacks.Clear();
        _weaponVisuals.Clear();
        _weaponTrailAttachments.Clear();
        _weaponTrails.Clear();

        _activeCinematicFacialExpression = "";
        _cinematicFacialExpressionElapsed = 0f;
        _facialGazeWeight = 0f;
        _blinkActive = false;
        _blinkElapsed = 0f;
        _weaponTrailStartDelayRemaining = 0f;
        _weaponTrailEmitRemaining = 0f;
        _weaponTrailActiveDuration = 0f;
        _pendingWeaponTrailStyle = "";
        _pendingWeaponTrailHeavy = false;
        _weaponTrailPending = false;
        _activeWeaponVisualStyle = "";
        _actionLocked = false;
        _lockedState = "";
        _upperActionLocked = false;
        _upperLockedState = "";
        _locomotion = "Idle";
        _blendPosition = Vector2.Zero;
        IsDialoguePresentationActive = false;
    }

    private void ReleaseAnimationTree()
    {
        AnimationTree? tree = _animationTree;
        _animationTree = null;
        _playback = null;
        _upperPlayback = null;

        if (tree is null || !GodotObject.IsInstanceValid(tree))
            return;

        tree.Active = false;
        if (tree.TreeRoot is not null)
            tree.TreeRoot = null!;
        if (tree.IsInsideTree() && !tree.IsQueuedForDeletion())
            tree.QueueFree();
    }

    private void ReleaseHandIkModifierCallbacks()
    {
        foreach ((string side, TwoBoneIK3D modifier) in _handIkModifiers)
        {
            if (GodotObject.IsInstanceValid(modifier) &&
                _handIkModifierCallbacks.TryGetValue(side, out Callable callback) &&
                modifier.IsConnected(SkeletonModifier3D.SignalName.ModificationProcessed, callback))
                modifier.Disconnect(SkeletonModifier3D.SignalName.ModificationProcessed, callback);
        }
        _handIkModifierCallbacks.Clear();
    }

    public void BindOriginalHero(Node3D originalModel)
    {
        ArgumentNullException.ThrowIfNull(originalModel);
        _activeHeroFormId = HeroPresentationProfiles.ResolveFormId(originalModel.Name.ToString());

        // A form switch may replace an imported FBX while this driver survives.
        // Release the old AnimationPlayer and all rig-bound references before binding
        // the new form so stale animation libraries cannot outlive the previous rig.
        ReleaseBoundHeroResources();
        _upperActionLocked = false;
        _upperLockedState = "";
        _upperBodyFilterTrackCount = 0;
        _visualDetailPieceCount = 0;
        _upperBodyMatchedBoneNames.Clear();
        _footPlacementModifier = null;
        _footTargetsRoot = null;
        _boundSkeleton = null;
        _hairSpringSimulator = null;
        _ikPlayer = null;
        _footIkChains.Clear();
        _facialLookTarget = null;
        _facialGazeWeight = 0f;
        _eyeRestRotations.Clear();
        _eyelidRestRotations.Clear();
        _facialExpressionRestRotations.Clear();
        _activeCinematicFacialExpression = "";
        _cinematicFacialExpressionElapsed = 0f;
        _blinkTimer = 3.8f;
        _blinkElapsed = 0f;
        _blinkDurationSeconds = BlinkDurationSeconds;
        _blinkActive = false;
        _handIkModifiers.Clear();
        _handIkTargets.Clear();
        _handIkPoles.Clear();
        _handIkRestBendDirections.Clear();
        _handIkElbowAxisFractions.Clear();
        _weaponVisuals.Clear();
        _weaponTrailAttachments.Clear();
        _weaponTrails.Clear();
        _weaponTrailStartDelayRemaining = 0f;
        _weaponTrailEmitRemaining = 0f;
        _weaponTrailActiveDuration = 0f;
        _pendingWeaponTrailStyle = "";
        _pendingWeaponTrailHeavy = false;
        _weaponTrailPending = false;
        _activeWeaponVisualStyle = "";
        IsDialoguePresentationActive = false;
        _animationPlayer = FindAnimationPlayer(originalModel);
        _clipNames.Clear();
        _available.Clear();
        _actionLocked = false;
        _lockedState = "";
        _upperActionLocked = false;
        _upperLockedState = "";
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

        _boundSkeleton = FindDescendants<Skeleton3D>(originalModel)
            .OrderByDescending(item => item.GetBoneCount())
            .FirstOrDefault();

        if (!BuildAnimationTree(originalModel))
        {
            GD.PushError($"Original FBX hero '{originalModel.Name}' could not build its layered AnimationTree. " +
                "Required Idle/Walk/Run/Jump/Fall clips and upper-body source tracks must be present.");
            return;
        }

        if (_boundSkeleton is not { } boundSkeleton ||
            !GodotObject.IsInstanceValid(boundSkeleton))
        {
            GD.PushError($"Original FBX hero '{originalModel.Name}' has no valid Skeleton3D for visual detail binding.");
            return;
        }

        _visualArmorPieceCount = 0;
        _visualDetailPieceCount = HeroVisualDetailLayer.Apply(
            boundSkeleton, originalModel.Name.ToString(), originalModel,
            out _visualArmorPieceCount);
        CacheFacialEyeRig();
        SetupFootPlacementIK(originalModel);
        SetupHandPlacementIK(originalModel);
        SetupHairSecondaryMotion();
        CacheWeaponVisuals(originalModel);
        SetupWeaponTrails();
        _playback!.Start(LocomotionState);
        _upperPlayback!.Start(UpperIdleState);
        SetBlendPosition(Vector2.Zero);
        SetUpperBodyBlend(0f);
        GD.Print($"[EOTR] Original hero rig bound through AnimationTree: " +
            $"{_available.Count} source clips, {AnimationStateCount} states.");
    }

    private bool BuildAnimationTree(Node3D originalModel)
    {
        if (_animationPlayer is null || _boundSkeleton is null || _boundSkeleton.GetBoneCount() == 0)
            return false;
        foreach (string required in LocomotionClips)
            if (!_clipNames.ContainsKey(required))
                return false;

        var locomotion = new AnimationNodeBlendSpace2D
        {
            MinSpace = Vector2.Zero, MaxSpace = Vector2.One, AutoTriangles = true,
            XLabel = "Horizontal speed", YLabel = "Airborne phase"
        };
        AddBlendPoint(locomotion, "Idle", new Vector2(0f, 0f));
        AddBlendPoint(locomotion, "Walk", new Vector2(.48f, 0f));
        AddBlendPoint(locomotion, "Run", new Vector2(1f, 0f));
        AddBlendPoint(locomotion, "Jump", new Vector2(0f, 1f));
        AddBlendPoint(locomotion, "Fall", new Vector2(1f, 1f));

        var baseMachine = new AnimationNodeStateMachine();
        baseMachine.AddNode(LocomotionState, locomotion, Vector2.Zero);
        baseMachine.AddTransition("Start", LocomotionState, CreateTransition(.12f));
        string[] actionNodes = _clipNames.Keys
            .Where(name => !LocomotionClips.Contains(name) &&
                !string.Equals(name, "RESET", StringComparison.OrdinalIgnoreCase))
            .OrderBy(name => name, StringComparer.OrdinalIgnoreCase)
            .ToArray();

        int baseIndex = 0;
        foreach (string action in actionNodes)
        {
            baseMachine.AddNode(action,
                new AnimationNodeAnimation { Animation = _clipNames[action] },
                new Vector2(320f + (baseIndex % 4) * 240f, (baseIndex / 4) * 140f));
            baseMachine.AddTransition(LocomotionState, action, CreateTransition(.10f));
            baseMachine.AddTransition(action, LocomotionState,
                CreateTransition(.14f, advanceMode: 1, switchMode: 0));
            baseIndex++;
        }

        var upperMachine = new AnimationNodeStateMachine();
        upperMachine.AddNode(UpperIdleState,
            new AnimationNodeAnimation { Animation = _clipNames["Idle"] }, Vector2.Zero);
        upperMachine.AddTransition("Start", UpperIdleState, CreateTransition(.12f));
        int upperIndex = 0;
        foreach (string action in actionNodes.Where(name => !IsFullBodyAction(name)))
        {
            upperMachine.AddNode(action,
                new AnimationNodeAnimation { Animation = _clipNames[action] },
                new Vector2(300f + (upperIndex % 4) * 230f, (upperIndex / 4) * 135f));
            upperMachine.AddTransition(UpperIdleState, action, CreateTransition(.085f));
            upperMachine.AddTransition(action, UpperIdleState,
                CreateTransition(.13f, advanceMode: 1, switchMode: 0));
            upperIndex++;
        }
        if (upperIndex == 0)
            return false;

        var upperLayer = new AnimationNodeBlend2 { FilterEnabled = true };
        _upperBodyFilterTrackCount = ConfigureUpperBodyTrackFilter(upperLayer);
        if (_upperBodyFilterTrackCount == 0)
        {
            GD.PushError($"[EOTR][ANIMATION] No upper-body tracks matched source skeleton '{_boundSkeleton.Name}'.");
            return false;
        }

        var graph = new AnimationNodeBlendTree();
        graph.AddNode("Base", baseMachine, Vector2.Zero);
        graph.AddNode("UpperActions", upperMachine, new Vector2(0f, 230f));
        graph.AddNode("UpperBodyLayer", upperLayer, new Vector2(340f, 100f));
        // Godot's API is receiver-first: connect each destination port to its source.
        graph.ConnectNode("UpperBodyLayer", 0, "Base");
        graph.ConnectNode("UpperBodyLayer", 1, "UpperActions");
        graph.ConnectNode("output", 0, "UpperBodyLayer");

        var tree = new AnimationTree
        {
            Name = "HeroAnimationTree", TreeRoot = graph, Active = false
        };
        originalModel.AddChild(tree);
        tree.AnimPlayer = tree.GetPathTo(_animationPlayer);
        tree.Set("callback_mode_process", 0);
        tree.Active = true;

        var basePlayback = (AnimationNodeStateMachinePlayback)tree.Get("parameters/Base/playback");
        var upperPlayback = (AnimationNodeStateMachinePlayback)tree.Get("parameters/UpperActions/playback");
        if (basePlayback is null || upperPlayback is null)
        {
            tree.QueueFree();
            return false;
        }
        _animationTree = tree;
        _playback = basePlayback;
        _upperPlayback = upperPlayback;
        tree.Set("parameters/UpperBodyLayer/blend_amount", 0f);
        GD.Print($"[EOTR][ANIMATION] Layered rig: base={baseMachine.GetNodeList().Count}, " +
            $"upper={upperMachine.GetNodeList().Count}, filtered tracks={_upperBodyFilterTrackCount}.");
        return true;
    }

    private int ConfigureUpperBodyTrackFilter(AnimationNodeBlend2 layer)
    {
        if (_animationPlayer is null || _boundSkeleton is null)
            return 0;
        int spineRoot = _boundSkeleton.FindBone("Spine");
        if (spineRoot < 0) spineRoot = _boundSkeleton.FindBone("Chest");
        if (spineRoot < 0) spineRoot = _boundSkeleton.FindBone("UpperChest");
        if (spineRoot < 0)
            return 0;

        var paths = new HashSet<string>(StringComparer.Ordinal);
        var allTrackPaths = new HashSet<string>(StringComparer.Ordinal);
        var requiredUpperBones = new HashSet<string>(
            RequiredUpperBodyTrackBones, StringComparer.OrdinalIgnoreCase);
        _upperBodyMatchedBoneNames.Clear();
        foreach (StringName clipName in _animationPlayer.GetAnimationList())
        {
            Animation animation = _animationPlayer.GetAnimation(clipName);
            for (int track = 0; track < animation.GetTrackCount(); track++)
            {
                NodePath path = animation.TrackGetPath(track);
                string trackText = path.ToString();
                allTrackPaths.Add(trackText);
                bool matchedBone = false;

                // Imported FBX bone paths may be reparented or flattened by the
                // importer. Use explicit authored upper-body bone names rather than
                // requiring Godot's imported parent indices to mirror Blender.
                string[] subnames = trackText.Split(':', StringSplitOptions.RemoveEmptyEntries);
                for (int segment = 1; segment < subnames.Length; segment++)
                {
                    int boneIndex = _boundSkeleton.FindBone(subnames[segment]);
                    if (boneIndex < 0)
                        continue;

                    string boneName = _boundSkeleton.GetBoneName(boneIndex).ToString();
                    if (!requiredUpperBones.Contains(boneName))
                        continue;

                    _upperBodyMatchedBoneNames.Add(boneName);
                    if (paths.Add(trackText))
                        layer.SetFilterPath(path, true);
                    matchedBone = true;
                    break;
                }

                if (!matchedBone && IsFacialAnimationTrack(trackText) && paths.Add(trackText))
                    layer.SetFilterPath(path, true);
            }
        }

        if (_upperBodyMatchedBoneNames.Count < RequiredUpperBodyTrackBones.Length)
        {
            string bones = string.Join(" | ",
                Enumerable.Range(0, _boundSkeleton.GetBoneCount())
                    .Select(index => $"{_boundSkeleton.GetBoneName(index)}<-{_boundSkeleton.GetBoneParent(index)}"));
            string samples = string.Join(" | ", allTrackPaths.OrderBy(value => value).Take(64));
            GD.PushWarning($"[EOTR][ANIMATION][FILTER_DIAGNOSTIC] skeleton={_boundSkeleton.Name}; " +
                $"spineRoot={spineRoot}; bones=[{bones}]; matched=[{string.Join(",", _upperBodyMatchedBoneNames.OrderBy(value => value))}]; " +
                $"uniqueTrackPaths={allTrackPaths.Count}; samples=[{samples}]");
        }

        return paths.Count;
    }

    private bool IsBoneWithinBranch(int boneIndex, int rootBoneIndex)
    {
        if (_boundSkeleton is null || boneIndex < 0 || rootBoneIndex < 0)
            return false;
        for (int current = boneIndex; current >= 0; current = _boundSkeleton.GetBoneParent(current))
            if (current == rootBoneIndex)
                return true;
        return false;
    }

    private static bool IsFacialAnimationTrack(string path)
    {
        string text = path.ToLowerInvariant();
        return text.Contains("face", StringComparison.Ordinal) ||
            text.Contains("eye", StringComparison.Ordinal) ||
            text.Contains("jaw", StringComparison.Ordinal) ||
            text.Contains("mouth", StringComparison.Ordinal) ||
            text.Contains("brow", StringComparison.Ordinal) ||
            text.Contains("blend_shape", StringComparison.Ordinal) ||
            text.Contains("blendshape", StringComparison.Ordinal);
    }

    /// <summary>
    /// Transformation entry clips are owned by the cinematic timeline, not by
    /// the imported clip length. They remain locked after the source animation
    /// reaches its final frame until PlayerCharacter commits the form reveal,
    /// restores the camera and explicitly releases the action.
    /// </summary>
    public static bool IsHeldActionState(string actionName)
    {
        if (string.IsNullOrWhiteSpace(actionName))
            return false;
        return HeldActionStates.Contains(actionName) ||
            actionName.StartsWith("Cinematic_Transform_", StringComparison.OrdinalIgnoreCase);
    }

    private static bool IsFullBodyAction(string actionName)
    {
        if (FullBodyActionStates.Contains(actionName))
            return true;
        string text = actionName.ToLowerInvariant();
        return text.Contains("transform", StringComparison.Ordinal) ||
            text.Contains("awaken", StringComparison.Ordinal) ||
            text.Contains("reveal", StringComparison.Ordinal) ||
            text.StartsWith("dodge", StringComparison.Ordinal);
    }

    private void SetupHairSecondaryMotion()
    {
        _hairSpringSimulator = null;
        if (_boundSkeleton is null || !GodotObject.IsInstanceValid(_boundSkeleton))
            return;

        string[,] chains =
        {
            { "Hair_Back_L_01", "Hair_Back_L_03" },
            { "Hair_Back_R_01", "Hair_Back_R_03" }
        };
        for (int chain = 0; chain < 2; chain++)
        {
            if (_boundSkeleton.FindBone(chains[chain, 0]) < 0 ||
                _boundSkeleton.FindBone(chains[chain, 1]) < 0)
            {
                GD.PushWarning("[EOTR][HAIR_SPRING] Imported rig is missing a nape spring-bone chain.");
                return;
            }
        }

        var simulator = new SpringBoneSimulator3D
        {
            Name = "EOTR_AAA_HairSpringSimulator",
            SettingCount = 2,
            Active = false,
            ExternalForce = Vector3.Zero
        };
        _boundSkeleton.AddChild(simulator);
        // Match the arm/foot modifiers' deterministic physics callback phase.
        _boundSkeleton.Set("modifier_callback_mode_process", 0);

        for (int index = 0; index < 2; index++)
        {
            simulator.SetRootBoneName(index, chains[index, 0]);
            simulator.SetEndBoneName(index, chains[index, 1]);
            simulator.SetExtendEndBone(index, true);
            simulator.SetEndBoneLength(index, .095f);
            simulator.Set("settings/" + index + "/center_from", 2);
            simulator.SetCenterBoneName(index, "Head");
            // The nape chains should follow acceleration while resisting large
            // overshoot; higher stiffness and drag keep motion cinematic but tidy.
            simulator.SetStiffness(index, 1.10f);
            simulator.SetDrag(index, .62f);
            simulator.SetGravity(index, 0f);
            simulator.SetGravityDirection(index, Vector3.Down);
            simulator.SetRadius(index, .018f);
            simulator.SetEnableAllChildCollisions(index, false);
        }

        simulator.Active = true;
        simulator.Reset();
        _hairSpringSimulator = simulator;
        GD.Print("[EOTR][HAIR_SPRING] Native Godot spring simulation bound to both original nape chains.");
    }

    private void SetupHandPlacementIK(Node3D originalModel)
    {
        _handIkModifiers.Clear();
        _handIkTargets.Clear();
        _handIkPoles.Clear();
        _handIkRestBendDirections.Clear();
        _handIkElbowAxisFractions.Clear();
        _handIkPoleSigns.Clear();
        _handIkPreviousTargetErrors.Clear();
        _handIkPoleCalibrationPending.Clear();
        if (_boundSkeleton is null)
            return;

        string[,] chains =
        {
            { "LeftUpperArm", "LeftLowerArm", "LeftHand" },
            { "RightUpperArm", "RightLowerArm", "RightHand" }
        };
        var targetRoot = new Node3D { Name = "HandPlacementIKTargets" };
        originalModel.AddChild(targetRoot);

        for (int index = 0; index < 2; index++)
        {
            string side = index == 0 ? "left" : "right";
            string rootBone = chains[index, 0];
            string middleBone = chains[index, 1];
            string endBone = chains[index, 2];
            if (_boundSkeleton.FindBone(rootBone) < 0 ||
                _boundSkeleton.FindBone(middleBone) < 0 ||
                _boundSkeleton.FindBone(endBone) < 0)
            {
                GD.PushWarning($"[EOTR][IK] Original hero is missing the {side} arm chain.");
                continue;
            }

            var target = new Node3D { Name = side + "HandTarget" };
            var pole = new Node3D { Name = side + "ElbowPole" };
            targetRoot.AddChild(target);
            targetRoot.AddChild(pole);

            int rootIndex = _boundSkeleton.FindBone(rootBone);
            int middleIndex = _boundSkeleton.FindBone(middleBone);
            int endIndex = _boundSkeleton.FindBone(endBone);
            Transform3D shoulderPose = _boundSkeleton.GlobalTransform *
                _boundSkeleton.GetBoneGlobalPose(rootIndex);
            Transform3D elbowPose = _boundSkeleton.GlobalTransform *
                _boundSkeleton.GetBoneGlobalPose(middleIndex);
            Transform3D handPose = _boundSkeleton.GlobalTransform *
                _boundSkeleton.GetBoneGlobalPose(endIndex);
            target.GlobalPosition = handPose.Origin;

            Vector3 shoulderToHand = handPose.Origin - shoulderPose.Origin;
            float armTargetLength = shoulderToHand.Length();
            Vector3 armAxis = armTargetLength > .001f
                ? shoulderToHand / armTargetLength
                : -_boundSkeleton.GlobalBasis.Z.Normalized();
            float elbowAlongAxis = Mathf.Clamp(
                (elbowPose.Origin - shoulderPose.Origin).Dot(armAxis),
                armTargetLength * .20f,
                armTargetLength * .80f);
            Vector3 projectedRestElbow =
                shoulderPose.Origin + armAxis * elbowAlongAxis;
            Vector3 authoredBend = elbowPose.Origin - projectedRestElbow;
            if (authoredBend.LengthSquared() < .0004f)
            {
                Vector3 fallback = -_boundSkeleton.GlobalBasis.Z;
                authoredBend = fallback - armAxis * fallback.Dot(armAxis);
            }
            if (authoredBend.LengthSquared() < .0004f)
            {
                Vector3 fallback = Vector3.Up;
                authoredBend = fallback - armAxis * fallback.Dot(armAxis);
            }

            Basis skeletonBasis = _boundSkeleton.GlobalBasis.Orthonormalized();
            // Godot's TwoBoneIK3D pole plane is mirrored for the imported
            // left arm. Keep the authored bend vector, but invert only its pole
            // direction on the left so both arms converge to their targets.
            float polePolarity = side == "left" ? -1f : 1f;
            _handIkRestBendDirections[side] =
                skeletonBasis.Inverse() * authoredBend.Normalized() * polePolarity;
            _handIkElbowAxisFractions[side] = armTargetLength > .001f
                ? Mathf.Clamp(elbowAlongAxis / armTargetLength, .20f, .80f)
                : .5f;
            _handIkPoleSigns[side] = 1f;
            _handIkPreviousTargetErrors[side] = float.PositiveInfinity;

            var modifier = new TwoBoneIK3D
            {
                Name = side + "HandTwoBoneIK",
                SettingCount = 1,
                Active = true,
                Influence = 0f
            };
            _boundSkeleton.AddChild(modifier);
            _boundSkeleton.Set("modifier_callback_mode_process", 0);
            modifier.SetRootBoneName(0, rootBone);
            modifier.SetMiddleBoneName(0, middleBone);
            modifier.SetEndBoneName(0, endBone);
            modifier.SetTargetNode(0, modifier.GetPathTo(target));
            modifier.SetPoleNode(0, modifier.GetPathTo(pole));
            modifier.SetUseVirtualEnd(0, false);

            _handIkModifiers.Add(side, modifier);
            _handIkTargets.Add(side, target);
            _handIkPoles.Add(side, pole);
            Callable calibrationCallback = Callable.From(() => CalibrateHandIkPole(side));
            _handIkModifierCallbacks.Add(side, calibrationCallback);
            modifier.Connect(
                SkeletonModifier3D.SignalName.ModificationProcessed, calibrationCallback);
        }

        GD.Print($"[EOTR][IK] Original hero hand placement configured: {_handIkModifiers.Count}/2 arm chains.");
    }

    private void CacheFacialEyeRig()
    {
        _eyeRestRotations.Clear();
        if (_boundSkeleton is null)
            return;

        foreach (string boneName in new[] { "Eye_L", "Eye_R" })
        {
            int index = _boundSkeleton.FindBone(boneName);
            if (index >= 0)
                _eyeRestRotations[index] = _boundSkeleton.GetBonePoseRotation(index);
        }

        foreach (string boneName in new[] { "Eyelid_L", "Eyelid_R" })
        {
            int index = _boundSkeleton.FindBone(boneName);
            if (index >= 0)
                _eyelidRestRotations[index] = _boundSkeleton.GetBonePoseRotation(index);
        }
        foreach (string boneName in new[] { "Brow_L", "Brow_R", "Jaw" })
        {
            int index = _boundSkeleton.FindBone(boneName);
            if (index >= 0)
                _facialExpressionRestRotations[index] = _boundSkeleton.GetBonePoseRotation(index);
        }

        if (!HasFacialEyeRig)
            GD.PushWarning("[EOTR][FACE] Original hero eye-gaze/eyelid rig is incomplete; authored facial clips remain available.");
    }

    public void SetLookTarget(Node3D? target)
    {
        _facialLookTarget = target is not null &&
            GodotObject.IsInstanceValid(target) &&
            target.IsInsideTree()
                ? target
                : null;
    }

    /// <summary>
    /// Starts a controlled eyelid blink for a dialogue or cinematic beat.
    /// Automatic idle blinking continues independently.
    /// </summary>
    public bool TriggerBlink(float durationSeconds = BlinkDurationSeconds)
    {
        if (_boundSkeleton is null ||
            !GodotObject.IsInstanceValid(_boundSkeleton) ||
            _eyelidRestRotations.Count != 2 ||
            !float.IsFinite(durationSeconds))
            return false;

        _blinkDurationSeconds = Mathf.Clamp(durationSeconds, .08f, .45f);
        _blinkElapsed = 0f;
        _blinkActive = true;
        return true;
    }

    public bool SetHandIkTarget(string side, Vector3 worldPosition, float influence = .32f)
    {
        if (string.IsNullOrWhiteSpace(side) ||
            !_handIkModifiers.TryGetValue(side, out TwoBoneIK3D? modifier) ||
            !_handIkTargets.TryGetValue(side, out Node3D? target) ||
            !GodotObject.IsInstanceValid(modifier) ||
            !GodotObject.IsInstanceValid(target) ||
            !worldPosition.IsFinite())
            return false;

        target.GlobalPosition = worldPosition;
        modifier.Influence = Mathf.Clamp(influence, 0f, .65f);
        _handIkPoleSigns[side] = 1f;

        float beforeError = float.PositiveInfinity;
        if (_boundSkeleton is not null && GodotObject.IsInstanceValid(_boundSkeleton))
        {
            string handBone = side.Equals("left", StringComparison.OrdinalIgnoreCase)
                ? "LeftHand" : "RightHand";
            int handIndex = _boundSkeleton.FindBone(handBone);
            if (handIndex >= 0)
            {
                Vector3 handPosition = (_boundSkeleton.GlobalTransform *
                    _boundSkeleton.GetBoneGlobalPose(handIndex)).Origin;
                beforeError = handPosition.DistanceTo(worldPosition);
                CaptureHandIkBendPlane(side, worldPosition);
                UpdateHandIkPole(side);
            }
        }

        _handIkPreviousTargetErrors[side] = beforeError;
        if (modifier.Influence >= .30f && float.IsFinite(beforeError))
            _handIkPoleCalibrationPending.Add(side);
        else
            _handIkPoleCalibrationPending.Remove(side);
        return true;
    }

    public void ClearHandIkTarget(string side)
    {
        if (string.IsNullOrWhiteSpace(side) ||
            !_handIkModifiers.TryGetValue(side, out TwoBoneIK3D? modifier) ||
            !_handIkTargets.TryGetValue(side, out Node3D? target) ||
            _boundSkeleton is null ||
            !GodotObject.IsInstanceValid(modifier))
            return;

        string boneName = side.Equals("left", StringComparison.OrdinalIgnoreCase)
            ? "LeftHand" : "RightHand";
        int boneIndex = _boundSkeleton.FindBone(boneName);
        if (boneIndex >= 0 && GodotObject.IsInstanceValid(target))
        {
            Transform3D pose = _boundSkeleton.GlobalTransform *
                _boundSkeleton.GetBoneGlobalPose(boneIndex);
            target.GlobalPosition = pose.Origin;
        }
        modifier.Influence = 0f;
        _handIkPoleCalibrationPending.Remove(side);
        _handIkPreviousTargetErrors[side] = float.PositiveInfinity;
        _handIkPoleSigns[side] = 1f;
    }

    public float GetHandIkPoleSign(string side) =>
        _handIkPoleSigns.GetValueOrDefault(side, 1f);

    private void CalibrateHandIkPole(string side)
    {
        if (!_handIkPoleCalibrationPending.Contains(side) ||
            _boundSkeleton is null ||
            !GodotObject.IsInstanceValid(_boundSkeleton) ||
            !_handIkTargets.TryGetValue(side, out Node3D? target) ||
            !GodotObject.IsInstanceValid(target))
            return;

        string handBone = side.Equals("left", StringComparison.OrdinalIgnoreCase)
            ? "LeftHand" : "RightHand";
        int handIndex = _boundSkeleton.FindBone(handBone);
        if (handIndex < 0)
            return;

        Vector3 handPosition = (_boundSkeleton.GlobalTransform *
            _boundSkeleton.GetBoneGlobalPose(handIndex)).Origin;
        float afterError = handPosition.DistanceTo(target.GlobalPosition);
        float beforeError = _handIkPreviousTargetErrors.GetValueOrDefault(
            side, float.PositiveInfinity);
        if (!float.IsFinite(beforeError))
            return;

        bool movedAway = afterError > beforeError + .0015f;
        if (movedAway)
        {
            _handIkPoleSigns[side] = -_handIkPoleSigns.GetValueOrDefault(side, 1f);
        }
        else
        {
            // The first successful solve is the most reliable articulation sample.
            // Persist its actual elbow plane so the next physics update cannot snap
            // the pole back toward an obsolete pre-IK bend vector.
            CaptureHandIkBendPlane(side, target.GlobalPosition);
        }

        _handIkPoleCalibrationPending.Remove(side);
        UpdateHandIkPole(side);

        GD.Print($"[EOTR][IK_POLE] {side}: before={beforeError:F4}, " +
            $"after={afterError:F4}, movedAway={movedAway}, " +
            $"capturedSolvedPlane={!movedAway}, " +
            $"selectedSign={_handIkPoleSigns.GetValueOrDefault(side, 1f):F0}.");
    }

    public void SetDialogueMode(bool active)
    {
        IsDialoguePresentationActive = active;
        ProcessMode = active ? ProcessModeEnum.Always : ProcessModeEnum.Inherit;
        if (_animationTree is not null && GodotObject.IsInstanceValid(_animationTree))
            _animationTree.ProcessMode = active ? ProcessModeEnum.Always : ProcessModeEnum.Inherit;
        if (_animationPlayer is not null && GodotObject.IsInstanceValid(_animationPlayer))
            _animationPlayer.ProcessMode = active ? ProcessModeEnum.Always : ProcessModeEnum.Inherit;

        foreach (TwoBoneIK3D modifier in _handIkModifiers.Values)
        {
            if (GodotObject.IsInstanceValid(modifier))
                modifier.ProcessMode = active ? ProcessModeEnum.Always : ProcessModeEnum.Inherit;
        }

        if (active)
        {
            TriggerBlink();
            PlayAction("Dialogue_Talk", "Talk");
            return;
        }

        _facialLookTarget = null;
        ClearHandIkTarget("left");
        ClearHandIkTarget("right");
        _upperActionLocked = false;
        _upperLockedState = "";
        if (_upperPlayback is not null && GodotObject.IsInstanceValid(_upperPlayback))
            _upperPlayback.Start(UpperIdleState, reset: true);
        SetUpperBodyBlend(0f);
        RestoreFacialEyeRestPose();
    }

    private void RestoreFacialEyeRestPose()
    {
        if (_boundSkeleton is null || !GodotObject.IsInstanceValid(_boundSkeleton))
            return;
        foreach ((int boneIndex, Quaternion rotation) in _eyeRestRotations)
            _boundSkeleton.SetBonePoseRotation(boneIndex, rotation);
        foreach ((int boneIndex, Quaternion rotation) in _eyelidRestRotations)
            _boundSkeleton.SetBonePoseRotation(boneIndex, rotation);
    }

    private static float SmoothBlinkCurve(float value)
    {
        float safe = Mathf.Clamp(value, 0f, 1f);
        return safe * safe * (3f - 2f * safe);
    }

    private void UpdateAutomaticBlink(float delta)
    {
        if (_boundSkeleton is null || !GodotObject.IsInstanceValid(_boundSkeleton) ||
            _eyelidRestRotations.Count != 2 || delta <= 0f)
            return;

        if (!_blinkActive)
        {
            _blinkTimer -= delta;
            if (_blinkTimer > 0f)
                return;
            _blinkActive = true;
            _blinkElapsed = 0f;
        }

        _blinkElapsed += delta;
        float normalized = Mathf.Clamp(_blinkElapsed / Math.Max(.01f, _blinkDurationSeconds), 0f, 1f);
        float closedWeight = normalized < .5f
            ? SmoothBlinkCurve(normalized * 2f)
            : 1f - SmoothBlinkCurve((normalized - .5f) * 2f);
        Quaternion closeRotation = new Quaternion(
            Vector3.Right, Mathf.DegToRad(26f));

        foreach ((int boneIndex, Quaternion rest) in _eyelidRestRotations)
            _boundSkeleton.SetBonePoseRotation(
                boneIndex, rest.Slerp(rest * closeRotation, closedWeight));

        if (normalized >= 1f)
        {
            _blinkActive = false;
            _blinkElapsed = 0f;
            _blinkDurationSeconds = BlinkDurationSeconds;
            _blinkTimer = 3.4f + GD.Randf() * 2.6f;
            foreach ((int boneIndex, Quaternion rest) in _eyelidRestRotations)
                _boundSkeleton.SetBonePoseRotation(boneIndex, rest);
        }
    }

    /// <summary>Play a brief authored brow/jaw expression without replacing the hero rig.</summary>
    public bool PlayFacialExpression(string expression)
    {
        if (!string.Equals(expression, "Facial_Anger", StringComparison.OrdinalIgnoreCase) &&
            !string.Equals(expression, "Facial_Surprise", StringComparison.OrdinalIgnoreCase))
            return false;
        return PlayAction(expression);
    }

    /// <summary>
    /// Applies a short brow/jaw performance over the active body animation.
    /// It is deliberately independent of the AnimationTree action lock so
    /// transformation dialogue can emote without interrupting the hero's cinematic pose.
    /// </summary>
    public bool ApplyCinematicFacialExpression(string expression)
    {
        if (!string.Equals(expression, "Facial_Anger", StringComparison.OrdinalIgnoreCase) &&
            !string.Equals(expression, "Facial_Surprise", StringComparison.OrdinalIgnoreCase))
            return false;
        if (_boundSkeleton is null ||
            !GodotObject.IsInstanceValid(_boundSkeleton) ||
            _facialExpressionRestRotations.Count != 3)
            return false;

        _activeCinematicFacialExpression = expression;
        _cinematicFacialExpressionElapsed = 0f;
        UpdateCinematicFacialExpression(0f);
        return true;
    }

    public void ClearCinematicFacialExpression()
    {
        _activeCinematicFacialExpression = "";
        _cinematicFacialExpressionElapsed = 0f;
        if (_boundSkeleton is null || !GodotObject.IsInstanceValid(_boundSkeleton))
            return;
        foreach ((int boneIndex, Quaternion rotation) in _facialExpressionRestRotations)
            _boundSkeleton.SetBonePoseRotation(boneIndex, rotation);
    }

    public string ActiveCinematicFacialExpression => _activeCinematicFacialExpression;
    public bool IsCinematicFacialExpressionActive =>
        !string.IsNullOrEmpty(_activeCinematicFacialExpression);

    private void UpdateCinematicFacialExpression(float delta)
    {
        if (string.IsNullOrEmpty(_activeCinematicFacialExpression) ||
            _boundSkeleton is null ||
            !GodotObject.IsInstanceValid(_boundSkeleton))
            return;

        _cinematicFacialExpressionElapsed += Math.Max(0f, delta);
        float fadeIn = Mathf.Clamp(_cinematicFacialExpressionElapsed / .14f, 0f, 1f);
        float fadeOut = Mathf.Clamp(
            (CinematicFacialExpressionDuration - _cinematicFacialExpressionElapsed) / .22f,
            0f, 1f);
        float weight = SmoothBlinkCurve(Math.Min(fadeIn, fadeOut));
        bool anger = string.Equals(
            _activeCinematicFacialExpression, "Facial_Anger", StringComparison.OrdinalIgnoreCase);

        foreach ((int boneIndex, Quaternion rest) in _facialExpressionRestRotations)
        {
            string boneName = _boundSkeleton.GetBoneName(boneIndex).ToString();
            Quaternion offset;
            if (boneName.StartsWith("Brow_", StringComparison.OrdinalIgnoreCase))
            {
                bool left = boneName.EndsWith("_L", StringComparison.OrdinalIgnoreCase);
                offset = anger
                    ? new Quaternion(Vector3.Forward, left ? .15f : -.15f) *
                      new Quaternion(Vector3.Right, .035f)
                    : new Quaternion(Vector3.Right, -.14f);
            }
            else
            {
                offset = anger
                    ? new Quaternion(Vector3.Right, .035f)
                    : new Quaternion(Vector3.Right, .15f);
            }

            _boundSkeleton.SetBonePoseRotation(
                boneIndex, rest.Slerp(rest * offset, weight));
        }

        if (_cinematicFacialExpressionElapsed >= CinematicFacialExpressionDuration)
            ClearCinematicFacialExpression();
    }

    private void UpdateFacialEyeGaze(float delta)
    {
        if (_boundSkeleton is null || !GodotObject.IsInstanceValid(_boundSkeleton) ||
            _eyeRestRotations.Count != 2)
            return;

        bool hasTarget = _facialLookTarget is not null &&
            GodotObject.IsInstanceValid(_facialLookTarget) &&
            _facialLookTarget.IsInsideTree();
        if (!hasTarget)
            _facialLookTarget = null;

        // Blend the gaze in and out; target removal no longer snaps the eyes
        // directly to the rest pose.
        float desiredWeight = hasTarget ? 1f : 0f;
        float response = 1f - MathF.Exp(-FacialGazeResponse * Math.Max(0f, delta));
        _facialGazeWeight = Mathf.Lerp(_facialGazeWeight, desiredWeight, response);
        if (_facialGazeWeight < .001f)
            _facialGazeWeight = 0f;

        Quaternion gaze = Quaternion.Identity;
        if (hasTarget && _facialLookTarget is not null)
        {
            int headIndex = _boundSkeleton.FindBone("Head");
            if (headIndex >= 0)
            {
                Vector3 headOrigin = _boundSkeleton.GetBoneGlobalPose(headIndex).Origin;
                Vector3 targetInSkeleton = _boundSkeleton.GlobalTransform.AffineInverse() *
                    (_facialLookTarget.GlobalPosition + Vector3.Up * 1.1f);
                Vector3 direction = (targetInSkeleton - headOrigin).Normalized();
                if (direction.LengthSquared() > .001f)
                {
                    float yaw = Mathf.Clamp(Mathf.Atan2(direction.X, -direction.Z), -.34f, .34f);
                    float pitch = Mathf.Clamp(Mathf.Asin(Mathf.Clamp(direction.Y, -1f, 1f)), -.20f, .20f);
                    gaze = new Quaternion(Vector3.Up, yaw) *
                        new Quaternion(Vector3.Right, -pitch);
                }
            }
        }

        float eyeWeight = _facialGazeWeight * .82f;
        foreach ((int boneIndex, Quaternion rest) in _eyeRestRotations)
            _boundSkeleton.SetBonePoseRotation(
                boneIndex, rest.Slerp(rest * gaze, eyeWeight));
    }

    private bool CaptureHandIkBendPlane(string side, Vector3 targetPosition)
    {
        if (_boundSkeleton is null || !GodotObject.IsInstanceValid(_boundSkeleton))
            return false;

        string shoulderBone = side.Equals("left", StringComparison.OrdinalIgnoreCase)
            ? "LeftUpperArm" : "RightUpperArm";
        string elbowBone = side.Equals("left", StringComparison.OrdinalIgnoreCase)
            ? "LeftLowerArm" : "RightLowerArm";
        int shoulderIndex = _boundSkeleton.FindBone(shoulderBone);
        int elbowIndex = _boundSkeleton.FindBone(elbowBone);
        if (shoulderIndex < 0 || elbowIndex < 0)
            return false;

        Transform3D skeletonTransform = _boundSkeleton.GlobalTransform;
        Vector3 shoulder = (skeletonTransform *
            _boundSkeleton.GetBoneGlobalPose(shoulderIndex)).Origin;
        Vector3 elbow = (skeletonTransform *
            _boundSkeleton.GetBoneGlobalPose(elbowIndex)).Origin;
        Vector3 shoulderToTarget = targetPosition - shoulder;
        float distance = shoulderToTarget.Length();
        if (distance < .001f)
            return false;

        Vector3 axis = shoulderToTarget / distance;
        float elbowAlongAxis = Mathf.Clamp(
            (elbow - shoulder).Dot(axis), distance * .20f, distance * .80f);
        Vector3 projectedElbow = shoulder + axis * elbowAlongAxis;
        Vector3 bend = elbow - projectedElbow;
        if (bend.LengthSquared() < .0004f)
            return false;

        Basis skeletonBasis = _boundSkeleton.GlobalBasis.Orthonormalized();
        _handIkRestBendDirections[side] = skeletonBasis.Inverse() * bend.Normalized();
        _handIkElbowAxisFractions[side] =
            Mathf.Clamp(elbowAlongAxis / distance, .20f, .80f);
        return true;
    }

    private void UpdateHandIkPoles()
    {
        if (_boundSkeleton is null || !GodotObject.IsInstanceValid(_boundSkeleton))
            return;

        foreach (string side in _handIkPoles.Keys.ToArray())
            UpdateHandIkPole(side);
    }

    private bool UpdateHandIkPole(string side)
    {
        if (_boundSkeleton is null || !GodotObject.IsInstanceValid(_boundSkeleton) ||
            !_handIkPoles.TryGetValue(side, out Node3D? pole) ||
            !GodotObject.IsInstanceValid(pole) ||
            !_handIkTargets.TryGetValue(side, out Node3D? target) ||
            !GodotObject.IsInstanceValid(target) ||
            !_handIkRestBendDirections.TryGetValue(side, out Vector3 localRestBend) ||
            !_handIkElbowAxisFractions.TryGetValue(side, out float elbowAxisFraction))
            return false;

        string shoulderBone = side.Equals("left", StringComparison.OrdinalIgnoreCase)
            ? "LeftUpperArm" : "RightUpperArm";
        int shoulderIndex = _boundSkeleton.FindBone(shoulderBone);
        if (shoulderIndex < 0)
            return false;

        Basis skeletonBasis = _boundSkeleton.GlobalBasis.Orthonormalized();
        Vector3 shoulder = (_boundSkeleton.GlobalTransform *
            _boundSkeleton.GetBoneGlobalPose(shoulderIndex)).Origin;
        Vector3 shoulderToTarget = target.GlobalPosition - shoulder;
        float distance = shoulderToTarget.Length();
        if (distance < .001f)
            return false;

        Vector3 axis = shoulderToTarget / distance;
        Vector3 bendDirection = skeletonBasis * localRestBend;
        bendDirection -= axis * bendDirection.Dot(axis);
        if (bendDirection.LengthSquared() < .0004f)
        {
            Vector3 fallback = skeletonBasis * Vector3.Up;
            bendDirection = fallback - axis * fallback.Dot(axis);
        }
        if (bendDirection.LengthSquared() < .0004f)
            return false;

        float poleSign = _handIkPoleSigns.GetValueOrDefault(side, 1f);
        pole.GlobalPosition = shoulder +
            axis * (distance * elbowAxisFraction) +
            bendDirection.Normalized() * (.30f * poleSign);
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
        if (_boundSkeleton is null || !GodotObject.IsInstanceValid(_boundSkeleton))
            return;

        UpdateHandIkPoles();
        if (!HasFootPlacementIK || _footPlacementModifier is null || _playback is null)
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
        UpdateFacialEyeGaze((float)delta);
        UpdateAutomaticBlink((float)delta);
        UpdateCinematicFacialExpression((float)delta);
        float trailDelta = (float)Math.Max(0d, delta);
        if (_weaponTrailPending)
        {
            _weaponTrailStartDelayRemaining = Math.Max(
                0f, _weaponTrailStartDelayRemaining - trailDelta);
            if (_weaponTrailStartDelayRemaining <= 0f)
            {
                _weaponTrailPending = false;
                BeginWeaponTrailEmission();
            }
        }
        if (_weaponTrailEmitRemaining > 0f)
        {
            _weaponTrailEmitRemaining = Math.Max(0f,
                _weaponTrailEmitRemaining - trailDelta);
            if (_weaponTrailEmitRemaining <= 0f)
                StopWeaponTrails();
        }
        if (_actionLocked && _playback is not null &&
            GodotObject.IsInstanceValid(_playback) &&
            !string.IsNullOrEmpty(_lockedState) &&
            !IsHeldActionState(_lockedState) &&
            _playback.GetCurrentNode().ToString() == _lockedState)
        {
            float length = _playback.GetCurrentLength();
            float position = _playback.GetCurrentPlayPosition();
            if (length > 0f && position >= length - .025f)
            {
                _playback.Travel(LocomotionState);
                _actionLocked = false;
                _lockedState = "";
                _locomotion = "";
            }
        }

        if (_upperActionLocked && _upperPlayback is not null &&
            GodotObject.IsInstanceValid(_upperPlayback) &&
            !string.IsNullOrEmpty(_upperLockedState) &&
            !IsHeldActionState(_upperLockedState) &&
            _upperPlayback.GetCurrentNode().ToString() == _upperLockedState)
        {
            float length = _upperPlayback.GetCurrentLength();
            float position = _upperPlayback.GetCurrentPlayPosition();
            if (length > 0f && position >= length - .025f)
            {
                _upperPlayback.Travel(UpperIdleState);
                _upperActionLocked = false;
                _upperLockedState = "";
                SetUpperBodyBlend(0f);
            }
        }
    }

    private void CacheWeaponVisuals(Node3D originalModel)
    {
        _weaponVisuals.Clear();
        _activeWeaponVisualStyle = "";
        foreach (MeshInstance3D mesh in FindDescendants<MeshInstance3D>(originalModel))
        {
            if (mesh.Mesh is null)
                continue;
            string name = mesh.Name.ToString();
            int marker = name.LastIndexOf(
                "_WeaponVisual_", StringComparison.OrdinalIgnoreCase);
            if (marker < 0)
                continue;

            string style = name[(marker + "_WeaponVisual_".Length)..]
                .Trim()
                .ToLowerInvariant();
            if (!RequiredWeaponVisualStyles.Contains(style, StringComparer.OrdinalIgnoreCase))
                continue;

            mesh.Visible = false;
            _weaponVisuals[style] = mesh;
        }

        GD.Print($"[EOTR][WEAPON_VISUAL] imported={_weaponVisuals.Count}/" +
            $"{RequiredWeaponVisualStyles.Length}; styles={string.Join(",", _weaponVisuals.Keys.OrderBy(x => x))}.");
    }

    private void SetupWeaponTrails()
    {
        _weaponTrailAttachments.Clear();
        _weaponTrails.Clear();
        _weaponTrailEmitRemaining = 0f;

        if (_boundSkeleton is null || !GodotObject.IsInstanceValid(_boundSkeleton))
            return;

        foreach (string handName in new[] { "LeftHand", "RightHand" })
        {
            int boneIndex = _boundSkeleton.FindBone(handName);
            if (boneIndex < 0)
                continue;

            // The attachment follows the imported humanoid hand bone. It does not
            // override the pose, so the AnimationTree remains the owner of animation.
            var attachment = new BoneAttachment3D
            {
                Name = "EOTR_WeaponTrailSocket_" + handName,
                BoneName = handName,
                OverridePose = false
            };
            _boundSkeleton.AddChild(attachment);

            var trail = new Trail3D
            {
                Name = "EOTR_WeaponSlashTrail_" + handName,
                Lifetime = .18f,
                Width = .105f,
                MinSectionLength = .085f,
                Emitting = false
            };
            // Godot 4.8 Trail3D enums: lifetime limit, local alignment and additive
            // blend. Local alignment keeps the ribbon attached to the hand's swing plane.
            trail.Set("limit_mode", 0);
            trail.Set("mesh_alignment", 0);
            trail.Set("material_mode", 1);
            trail.MinSectionLength = .075f;
            var widthCurve = new Curve();
            widthCurve.AddPoint(new Vector2(0f, .04f));
            widthCurve.AddPoint(new Vector2(.18f, .72f));
            widthCurve.AddPoint(new Vector2(.52f, 1f));
            widthCurve.AddPoint(new Vector2(.88f, .58f));
            widthCurve.AddPoint(new Vector2(1f, .025f));
            trail.Set("width_curve", widthCurve);
            trail.Position = ResolveWeaponTrailLocalOffset("single_sword", handName);
            attachment.AddChild(trail);

            _weaponTrailAttachments[handName] = attachment;
            _weaponTrails[handName] = trail;
        }

        GD.Print($"[EOTR][WEAPON_TRAIL] handAttachments={_weaponTrailAttachments.Count}/2; " +
            $"trails={_weaponTrails.Count}/2; local=true; additive=true; lifetime=.18s.");
    }

    private static Color ResolveWeaponTrailColor(string weaponStyle) =>
        (weaponStyle ?? "").Trim().ToLowerInvariant() switch
        {
            "dual_blades" => new Color(.34f, .88f, 1f, .88f),
            "greatsword" => new Color(1f, .54f, .24f, .92f),
            "spear" => new Color(.72f, .9f, 1f, .86f),
            "bow" => new Color(.4f, 1f, .66f, .78f),
            "energy_weapon" => new Color(.78f, .42f, 1f, .9f),
            _ => new Color(.52f, .9f, 1f, .86f)
        };

    public static Color ResolveWeaponTrailColor(string weaponStyle, string formId) =>
        HeroPresentationProfiles.ResolveWeaponTrailColor(formId, weaponStyle);

    private static Vector3 ResolveWeaponTrailLocalOffset(string weaponStyle, string hand)
    {
        bool left = string.Equals(hand, "LeftHand", StringComparison.OrdinalIgnoreCase);
        return (weaponStyle ?? "").Trim().ToLowerInvariant() switch
        {
            "greatsword" => new Vector3(0f, left ? .66f : .86f, 0f),
            "spear" => new Vector3(0f, 1.28f, 0f),
            "dual_blades" => new Vector3(0f, .43f, 0f),
            "bow" => left
                ? new Vector3(0f, .54f, 0f)
                : new Vector3(.12f, .16f, 0f),
            "energy_weapon" => new Vector3(0f, .52f, 0f),
            _ => new Vector3(0f, .48f, 0f)
        };
    }

    private void ScheduleWeaponTrails(
        string weaponStyle, bool heavy, float windupSeconds, float activeSeconds)
    {
        StopWeaponTrails();
        _pendingWeaponTrailStyle = (weaponStyle ?? "").Trim().ToLowerInvariant();
        _pendingWeaponTrailHeavy = heavy;
        _weaponTrailActiveDuration = Mathf.Clamp(
            float.IsFinite(activeSeconds) ? activeSeconds : .16f, .035f, .72f);
        _weaponTrailStartDelayRemaining = Mathf.Clamp(
            float.IsFinite(windupSeconds) ? windupSeconds : .12f, 0f, 1.8f);
        _weaponTrailPending = true;

        if (_weaponTrailStartDelayRemaining <= .001f)
        {
            _weaponTrailPending = false;
            BeginWeaponTrailEmission();
        }
    }

    private void BeginWeaponTrailEmission()
    {
        string style = _pendingWeaponTrailStyle;
        bool heavy = _pendingWeaponTrailHeavy;
        bool emitLeft = style is "dual_blades" or "greatsword" or "bow" or "energy_weapon";
        float width = style switch
        {
            "greatsword" => heavy ? .19f : .15f,
            "dual_blades" => .09f,
            "bow" => .075f,
            "energy_weapon" => .12f,
            "spear" => heavy ? .13f : .095f,
            _ => heavy ? .15f : .11f
        };
        Color color = ResolveWeaponTrailColor(style, _activeHeroFormId);

        foreach ((string hand, Trail3D trail) in _weaponTrails)
        {
            if (!GodotObject.IsInstanceValid(trail))
                continue;

            bool shouldEmit = hand == "RightHand" ||
                (hand == "LeftHand" && emitLeft);
            if (!shouldEmit)
            {
                trail.Emitting = false;
                continue;
            }

            trail.Emitting = false;
            trail.Clear();
            trail.Position = ResolveWeaponTrailLocalOffset(style, hand);
            trail.Color = color;
            trail.Width = width;
            trail.Lifetime = Mathf.Clamp(_weaponTrailActiveDuration + .055f, .12f, .42f);
            trail.MinSectionLength = style == "spear" ? .052f : .075f;
            trail.Emitting = true;
        }

        _weaponTrailEmitRemaining = _weaponTrailActiveDuration;
    }

    private void StopWeaponTrails()
    {
        _weaponTrailPending = false;
        _weaponTrailStartDelayRemaining = 0f;
        foreach (Trail3D trail in _weaponTrails.Values)
        {
            if (GodotObject.IsInstanceValid(trail))
                trail.Emitting = false;
        }
        _weaponTrailEmitRemaining = 0f;
        _weaponTrailActiveDuration = 0f;
    }

    /// <summary>
    /// Displays exactly one Blender-authored skinned weapon on the original hero rig.
    /// All weapon meshes remain bound to their respective hand bones; this only swaps visibility.
    /// </summary>
    public bool ApplyWeaponVisual(string weaponStyle)
    {
        string style = (weaponStyle ?? "").Trim().ToLowerInvariant();
        if (!_weaponVisuals.TryGetValue(style, out MeshInstance3D? selected) ||
            !GodotObject.IsInstanceValid(selected) ||
            selected.Mesh is null)
            return false;

        foreach ((string key, MeshInstance3D mesh) in _weaponVisuals)
        {
            if (GodotObject.IsInstanceValid(mesh))
                mesh.Visible = string.Equals(key, style, StringComparison.OrdinalIgnoreCase);
        }

        _activeWeaponVisualStyle = style;
        return VisibleWeaponVisualCount == 1;
    }

    public static string ResolveWeaponAttackClip(
        string weaponStyle, bool heavy, int comboStep)
    {
        int step = Mathf.Clamp(comboStep, 1, 3);
        return (weaponStyle ?? "").Trim().ToLowerInvariant() switch
        {
            "single_sword" => heavy ? "Attack_Sword_Heavy" : $"Attack_Sword_Light_{step}",
            "dual_blades" => heavy ? "Attack_Dual_Heavy" : $"Attack_Dual_Light_{step}",
            "greatsword" => heavy ? "Attack_Greatsword_Heavy" : "Attack_Greatsword_Light",
            "spear" => heavy ? "Attack_Spear_Heavy" : "Attack_Spear_Light",
            "bow" => heavy ? "Attack_Bow_Heavy" : "Attack_Bow_Light",
            "energy_weapon" => heavy ? "Attack_Energy_Heavy" : "Attack_Energy_Light",
            _ => heavy ? "Attack_Heavy" : "Attack_Light"
        };
    }

    public bool PlayWeaponAttack(
        string weaponStyle, bool heavy, int comboStep,
        float windupSeconds = .12f, float activeSeconds = .18f)
    {
        string specific = ResolveWeaponAttackClip(weaponStyle, heavy, comboStep);
        string fallback = heavy ? "Attack_Heavy" : "Attack_Light";
        bool started = string.Equals(specific, fallback, StringComparison.OrdinalIgnoreCase)
            ? PlayAction(specific)
            : PlayAction(specific, fallback);
        if (started)
            ScheduleWeaponTrails(weaponStyle, heavy, windupSeconds, activeSeconds);
        return started;
    }

    public bool PlayAction(params string[] preferredClipNames)
    {
        if (!HasOriginalAnimationRig || _playback is null ||
            _upperPlayback is null || preferredClipNames.Length == 0)
            return false;

        string? stateName = preferredClipNames.Select(ResolveClip)
            .FirstOrDefault(value => value is not null);
        if (stateName is null || !_clipNames.ContainsKey(stateName))
            return false;

        if (string.Equals(stateName, "Jump", StringComparison.OrdinalIgnoreCase) ||
            string.Equals(stateName, "Fall", StringComparison.OrdinalIgnoreCase))
        {
            PlayLocomotionClip(stateName);
            return true;
        }
        if (LocomotionClips.Contains(stateName))
            return false;

        if (IsFullBodyAction(stateName))
        {
            if (CurrentAnimationState == stateName && _actionLocked)
                _playback.Start(stateName, reset: true);
            else
                _playback.Travel(stateName);

            _actionLocked = true;
            _lockedState = stateName;
            _upperActionLocked = false;
            _upperLockedState = "";
            SetUpperBodyBlend(0f);
            _locomotion = "";
            return true;
        }

        if (_actionLocked)
            return false;

        if (_upperActionLocked && _upperPlayback.GetCurrentNode().ToString() == stateName)
            _upperPlayback.Start(stateName, reset: true);
        else
            _upperPlayback.Travel(stateName);

        _upperActionLocked = true;
        _upperLockedState = stateName;
        SetUpperBodyBlend(1f);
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
            _animationTree.Set("parameters/Base/Locomotion/blend_position", _blendPosition);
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
        _upperActionLocked = false;
        _upperLockedState = "";
        _locomotion = requested ?? "Idle";
        _upperPlayback?.Start(UpperIdleState, reset: true);
        SetUpperBodyBlend(0f);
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
        _upperActionLocked = false;
        _upperLockedState = "";
        _locomotion = "";
        if (_upperPlayback is not null && GodotObject.IsInstanceValid(_upperPlayback))
            _upperPlayback.Start(UpperIdleState, reset: true);
        SetUpperBodyBlend(0f);
        if (_playback is not null && GodotObject.IsInstanceValid(_playback))
            _playback.Start(LocomotionState, reset: true);
    }

    private void SetUpperBodyBlend(float amount)
    {
        if (_animationTree is not null && GodotObject.IsInstanceValid(_animationTree))
            _animationTree.Set("parameters/UpperBodyLayer/blend_amount",
                Mathf.Clamp(amount, 0f, 1f));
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
