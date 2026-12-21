using Godot;

namespace EchoesOfTheRift.Actors;

/// <summary>
/// Builds a per-hero AnimationTree from the original imported FBX clips.
/// AnimationPlayer remains the immutable clip library; all runtime playback is
/// routed through AnimationTree whenever the required source clips are present.
/// </summary>
public partial class HeroAnimationDriver : Node
{
    private const string GroundSpaceNode = "GroundLocomotion";
    private const string AirSpaceNode = "AirLocomotion";
    private const string GroundAirNode = "GroundAir";
    private const string ActionClipNode = "ActionClip";
    private const string ActionNode = "Action";
    private const float ActionFadeOutSeconds = .12f;
    private const string ActionRequestPath = "parameters/Action/request";
    private const string ActionClipPath = "parameters/ActionClip/animation";

    // AnimationNodeOneShot request enum values documented by Godot.
    private const int OneShotRequestFire = 1;
    private const int OneShotRequestAbort = 2;

    private AnimationPlayer? _animationPlayer;
    private HeroInverseKinematics? _inverseKinematics;
    private AnimationTree? _animationTree;
    private readonly HashSet<string> _available = new(StringComparer.Ordinal);
    private bool _actionLocked;
    private string _locomotion = "";
    private float _actionRemaining;
    private HeroProceduralIkController? _ikController;

    public IReadOnlyCollection<string> AvailableClips => _available;
    public bool HasProceduralFootIk => _ikController?.HasFootPlacementIk == true;
    public bool HasProceduralOffHandIk => _ikController?.HasOffHandIk == true;
    public int ProceduralIkModifierCount => _ikController?.ActiveModifierCount ?? 0;
    public bool HasOriginalAnimationRig => _animationPlayer is not null && _available.Count > 0;
    public bool HasGroundedFootIk => _inverseKinematics is not null &&
        GodotObject.IsInstanceValid(_inverseKinematics) && _inverseKinematics.HasBothFootIk;
    public bool HasAnimationTree => _animationTree is not null &&
        GodotObject.IsInstanceValid(_animationTree) && _animationTree.Active;

    public override void _Process(double delta)
    {
        if (!_actionLocked || _actionRemaining <= 0f)
            return;

        _actionRemaining = Math.Max(0f, _actionRemaining - (float)delta);
        if (_actionRemaining <= 0f)
        {
            _actionLocked = false;
            _locomotion = "";
        }
    }

    public void BindOriginalHero(Node3D originalModel, CharacterBody3D? owner = null)
    {
        if (_animationPlayer is not null && GodotObject.IsInstanceValid(_animationPlayer))
            _animationPlayer.AnimationFinished -= OnAnimationFinished;

        if (_animationTree is not null && GodotObject.IsInstanceValid(_animationTree))
        {
            _animationTree.Active = false;
            _animationTree.QueueFree();
            _animationTree = null;
        }

        if (_inverseKinematics is not null && GodotObject.IsInstanceValid(_inverseKinematics))
            _inverseKinematics.QueueFree();
        _inverseKinematics = new HeroInverseKinematics
        {
            Name = "HeroGroundedFootIK"
        };
        originalModel.AddChild(_inverseKinematics);
        _inverseKinematics.Bind(originalModel, owner);

        _ikController ??= new HeroProceduralIkController { Name = "HeroProceduralIK" };
        if (_ikController.GetParent() is null)
            AddChild(_ikController);

        _animationPlayer = FindAnimationPlayer(originalModel);
        _available.Clear();
        _locomotion = "";
        _actionLocked = false;
        _actionRemaining = 0f;

        if (_animationPlayer is null)
        {
            GD.PushWarning($"Original FBX hero '{originalModel.Name}' has no imported AnimationPlayer.");
            return;
        }

        foreach (StringName name in _animationPlayer.GetAnimationList())
            _available.Add(name.ToString());
        _animationPlayer.AnimationFinished += OnAnimationFinished;

        _ikController.Bind(originalModel, GetParent() as CharacterBody3D);

        if (!BuildAnimationTree())
            PlayLocomotionClip("Idle", "idle", "RESET");

        GD.Print(
            $"[EOTR] Original hero rig bound: {_available.Count} animation clips; " +
            $"AnimationTree={HasAnimationTree}.");
    }

    private void OnAnimationFinished(StringName _animationName)
    {
        _actionLocked = false;
        _actionRemaining = 0f;
        _locomotion = "";
    }

    private bool BuildAnimationTree()
    {
        if (_animationPlayer is null)
            return false;

        string? idle = ResolveClip("Idle");
        string? walk = ResolveClip("Walk");
        string? run = ResolveClip("Run");
        string? jump = ResolveClip("Jump");
        string? fall = ResolveClip("Fall");
        if (idle is null || walk is null || run is null || jump is null || fall is null)
        {
            GD.PushWarning(
                "Hero AnimationTree was not created because the original FBX does not contain " +
                "the complete Idle/Walk/Run/Jump/Fall clip set. Keeping the verified direct-clip path.");
            return false;
        }

        AnimationNodeBlendTree graph =
            CreateAnimationTreeGraph(idle, walk, run, jump, fall);

        var tree = new AnimationTree
        {
            Name = "HeroAnimationTree",
            TreeRoot = graph
        };
        AddChild(tree);
        tree.AnimPlayer = tree.GetPathTo(_animationPlayer);
        tree.Active = true;
        _animationTree = tree;

        tree.Set("parameters/GroundLocomotion/blend_position", 0f);
        tree.Set("parameters/AirLocomotion/blend_position", 0f);
        tree.Set("parameters/GroundAir/blend_amount", 0f);
        return true;
    }

    public static AnimationNodeBlendTree CreateAnimationTreeGraph(
        string idleClip,
        string walkClip,
        string runClip,
        string jumpClip,
        string fallClip)
    {
        var ground = new AnimationNodeBlendSpace1D
        {
            MinSpace = 0f,
            MaxSpace = 1f,
            Snap = .01f
        };
        ground.AddBlendPoint(CreateClipNode(idleClip), 0f);
        ground.AddBlendPoint(CreateClipNode(walkClip), .40f);
        ground.AddBlendPoint(CreateClipNode(runClip), 1f);

        var air = new AnimationNodeBlendSpace1D
        {
            MinSpace = 0f,
            MaxSpace = 1f,
            Snap = .01f
        };
        air.AddBlendPoint(CreateClipNode(jumpClip), 0f);
        air.AddBlendPoint(CreateClipNode(fallClip), 1f);

        var actionClip = CreateClipNode(idleClip);
        var action = new AnimationNodeOneShot();
        action.Set("fadein_time", .075f);
        action.Set("fadeout_time", ActionFadeOutSeconds);
        action.Set("break_loop_at_end", true);

        var graph = new AnimationNodeBlendTree();
        graph.AddNode(new StringName(GroundSpaceNode), ground, new Vector2(-440, -150));
        graph.AddNode(new StringName(AirSpaceNode), air, new Vector2(-440, 120));
        graph.AddNode(new StringName(GroundAirNode), new AnimationNodeBlend2(), new Vector2(-180, -20));
        graph.AddNode(new StringName(ActionClipNode), actionClip, new Vector2(-160, 220));
        graph.AddNode(new StringName(ActionNode), action, new Vector2(100, -10));

        // connect_node(destination, destination_input_port, source).
        // Blend2 port 0 is the grounded base and port 1 is the airborne blend.
        graph.ConnectNode(new StringName(GroundAirNode), 0, new StringName(GroundSpaceNode));
        graph.ConnectNode(new StringName(GroundAirNode), 1, new StringName(AirSpaceNode));

        // OneShot port 0 is its locomotion base; port 1 is the transient action.
        graph.ConnectNode(new StringName(ActionNode), 0, new StringName(GroundAirNode));
        graph.ConnectNode(new StringName(ActionNode), 1, new StringName(ActionClipNode));
        graph.ConnectNode(new StringName("output"), 0, new StringName(ActionNode));
        return graph;
    }

    private static AnimationNodeAnimation CreateClipNode(string clip) => new()
    {
        Animation = new StringName(clip)
    };

    private static AnimationPlayer? FindAnimationPlayer(Node root)
    {
        if (root is AnimationPlayer player) return player;
        foreach (Node child in root.GetChildren())
        {
            AnimationPlayer? found = FindAnimationPlayer(child);
            if (found is not null) return found;
        }
        return null;
    }

    private static readonly IReadOnlyDictionary<string, string> WeaponStyleTokens =
        new Dictionary<string, string>(StringComparer.Ordinal)
        {
            ["single_sword"] = "SingleSword", ["dual_blades"] = "DualBlades",
            ["greatsword"] = "Greatsword", ["spear"] = "Spear",
            ["bow"] = "Bow", ["energy_weapon"] = "EnergyWeapon"
        };

    public static string BuildWeaponAttackClipName(string weaponStyle, bool heavy, int comboStep)
    {
        if (!WeaponStyleTokens.TryGetValue(weaponStyle, out string? token)) return "";
        return heavy ? $"Weapon_{token}_Heavy" :
            $"Weapon_{token}_Light_{Math.Clamp(comboStep, 1, 3)}";
    }

    public bool PlayWeaponAttack(string weaponStyle, bool heavy, int comboStep)
    {
        _ikController?.SetWeaponStyle(weaponStyle);
        string authoredClip = BuildWeaponAttackClipName(weaponStyle, heavy, comboStep);
        string fallback = heavy ? "Attack_Heavy" : "Attack_Light";
        return string.IsNullOrEmpty(authoredClip)
            ? PlayAction(fallback)
            : PlayAction(authoredClip, fallback);
    }

    public bool PlayAction(params string[] preferredClipNames)
    {
        if (_animationPlayer is null || preferredClipNames.Length == 0) return false;
        string? clip = preferredClipNames.Select(ResolveClip).FirstOrDefault(value => value is not null);
        if (clip is null) return false;

        if (HasAnimationTree)
        {
            _animationTree!.Set(ActionClipPath, new StringName(clip));
            _animationTree.Set(ActionRequestPath, OneShotRequestFire);
            _actionLocked = true;
            _actionRemaining = GetClipLength(clip) + ActionFadeOutSeconds;
            _locomotion = "";
            return true;
        }

        _actionLocked = true;
        _actionRemaining = GetClipLength(clip) + ActionFadeOutSeconds;
        _locomotion = "";
        _animationPlayer.Play(clip, customBlend: .08);
        return true;
    }

    public void UpdateLocomotion(bool grounded, float horizontalSpeed, float verticalSpeed)
    {
        _ikController?.UpdateFootPlacement(grounded);
        if (_animationPlayer is null) return;

        if (HasAnimationTree)
        {
            if (!grounded)
            {
                _animationTree!.Set("parameters/GroundAir/blend_amount", 1f);
                _animationTree.Set("parameters/AirLocomotion/blend_position",
                    verticalSpeed > .15f ? 0f : 1f);
                _locomotion = verticalSpeed > .15f ? "Jump" : "Fall";
                return;
            }

            _animationTree!.Set("parameters/GroundAir/blend_amount", 0f);
            float blendPosition;
            if (horizontalSpeed <= .3f)
                blendPosition = 0f;
            else if (horizontalSpeed >= 6.2f)
                blendPosition = 1f;
            else
                blendPosition = .20f + .55f * horizontalSpeed / 6.2f;

            _animationTree.Set("parameters/GroundLocomotion/blend_position",
                Mathf.Clamp(blendPosition, 0f, 1f));
            _locomotion = horizontalSpeed <= .3f ? "Idle" :
                horizontalSpeed >= 6.2f ? "Run" : "Walk";
            return;
        }

        if (_actionLocked) return;
        string desired;
        if (!grounded)
            desired = verticalSpeed > .15f ? "Jump" : "Fall";
        else if (horizontalSpeed > 6.2f)
            desired = "Run";
        else if (horizontalSpeed > .3f)
            desired = "Walk";
        else
            desired = "Idle";

        if (desired == _locomotion) return;
        PlayLocomotionClip(desired);
        _locomotion = desired;
    }

    public void PlayLocomotionClip(params string[] names)
    {
        if (_animationPlayer is null) return;
        string? clip = names.Select(ResolveClip).FirstOrDefault(value => value is not null);
        if (clip is null) return;

        if (HasAnimationTree)
        {
            _animationTree!.Set(ActionRequestPath, OneShotRequestAbort);
            _actionLocked = false;
            _actionRemaining = 0f;
            string canonical = CanonicalClipName(clip);

            if (string.Equals(canonical, "Jump", StringComparison.OrdinalIgnoreCase))
            {
                _animationTree.Set("parameters/GroundAir/blend_amount", 1f);
                _animationTree.Set("parameters/AirLocomotion/blend_position", 0f);
            }
            else if (string.Equals(canonical, "Fall", StringComparison.OrdinalIgnoreCase))
            {
                _animationTree.Set("parameters/GroundAir/blend_amount", 1f);
                _animationTree.Set("parameters/AirLocomotion/blend_position", 1f);
            }
            else
            {
                _animationTree.Set("parameters/GroundAir/blend_amount", 0f);
                float position = string.Equals(canonical, "Run", StringComparison.OrdinalIgnoreCase)
                    ? 1f
                    : string.Equals(canonical, "Walk", StringComparison.OrdinalIgnoreCase) ? .40f : 0f;
                _animationTree.Set("parameters/GroundLocomotion/blend_position", position);
            }

            _locomotion = canonical;
            return;
        }

        _animationPlayer.Play(clip, customBlend: .16);
        _actionLocked = false;
        _actionRemaining = 0f;
        _locomotion = clip;
    }

    public float GetClipLength(string clipName, float fallbackSeconds = 1f)
    {
        string? resolved = ResolveClip(clipName);
        if (_animationPlayer is null || resolved is null) return fallbackSeconds;
        return (float)Math.Clamp(_animationPlayer.GetAnimation(resolved).Length, .1, 5.0);
    }

    public void ReleaseBoundRig()
    {
        if (_animationPlayer is not null && GodotObject.IsInstanceValid(_animationPlayer))
        {
            _animationPlayer.AnimationFinished -= OnAnimationFinished;
            _animationPlayer.Stop();
        }

        if (_animationTree is not null && GodotObject.IsInstanceValid(_animationTree))
        {
            _animationTree.Active = false;
            _animationTree.QueueFree();
            _animationTree = null;
        }

        _ikController?.DisableRig();
        _actionLocked = false;
        _actionRemaining = 0f;
    }

    public void ReleaseActionLock()
    {
        if (HasAnimationTree)
            _animationTree!.Set(ActionRequestPath, OneShotRequestAbort);
        _actionLocked = false;
        _actionRemaining = 0f;
        _locomotion = "";
    }

    public bool HasClip(string clipName) => ResolveClip(clipName) is not null;

    /// <summary>
    /// Godot's FBX importer may namespace clips with their source armature or animation
    /// library (for example "Armature|Idle"). Resolve by the authored clip suffix so
    /// the original Blender names remain usable without renaming or rewriting the FBX.
    /// </summary>
    private string? ResolveClip(string requestedName)
    {
        if (_available.Contains(requestedName)) return requestedName;
        return _available.FirstOrDefault(available =>
            string.Equals(CanonicalClipName(available), requestedName, StringComparison.OrdinalIgnoreCase));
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
