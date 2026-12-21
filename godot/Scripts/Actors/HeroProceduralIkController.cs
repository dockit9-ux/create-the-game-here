using Godot;

namespace EchoesOfTheRift.Actors;

/// <summary>
/// Single owner for procedural humanoid IK on the imported hero skeleton.
/// It solves both feet against Jolt ground contacts and the support hand for
/// two-handed weapon stances. Authored attack/transform clips always take priority.
/// </summary>
public partial class HeroProceduralIkController : Node
{
    [Export] public uint GroundCollisionMask { get; set; } = 1;
    [Export] public float FootHeight { get; set; } = .055f;
    [Export] public float RayStartHeight { get; set; } = .45f;
    [Export] public float RayDepth { get; set; } = .90f;
    [Export] public float MaximumFootHeightCorrection { get; set; } = .58f;
    [Export] public float MinimumWalkableNormalDot { get; set; } = .48f;
    [Export] public float MaximumFootInfluence { get; set; } = .68f;
    [Export] public float FootBlendSpeed { get; set; } = 12f;

    private Skeleton3D? _skeleton;
    private CharacterBody3D? _owner;
    private Node3D? _targetRoot;
    private Node3D? _leftFootTarget;
    private Node3D? _rightFootTarget;
    private Node3D? _offHandTarget;
    private TwoBoneIK3D? _leftFootIk;
    private TwoBoneIK3D? _rightFootIk;
    private TwoBoneIK3D? _offHandIk;
    private int _leftFootBone = -1;
    private int _rightFootBone = -1;
    private int _leftHandBone = -1;
    private int _rightHandBone = -1;
    private string _weaponStyle = "single_sword";
    private bool _actionLocked;

    public bool HasFootPlacementIk =>
        IsUsable(_leftFootIk) && IsUsable(_rightFootIk);

    public bool HasOffHandIk => IsUsable(_offHandIk);

    public int ActiveModifierCount =>
        (IsUsable(_leftFootIk) ? 1 : 0) +
        (IsUsable(_rightFootIk) ? 1 : 0) +
        (HasOffHandIk ? 1 : 0);

    public static bool HasRequiredLegBones(IEnumerable<string> boneNames)
    {
        ArgumentNullException.ThrowIfNull(boneNames);
        var available = new HashSet<string>(boneNames, StringComparer.Ordinal);
        return new[]
        {
            "LeftUpperLeg", "LeftLowerLeg", "LeftFoot",
            "RightUpperLeg", "RightLowerLeg", "RightFoot"
        }.All(available.Contains);
    }

    public static bool HasRequiredSupportBones(IEnumerable<string> boneNames)
    {
        ArgumentNullException.ThrowIfNull(boneNames);
        var available = new HashSet<string>(boneNames, StringComparer.Ordinal);
        return new[]
        {
            "LeftUpperArm", "LeftLowerArm", "LeftHand", "RightHand"
        }.All(available.Contains);
    }

    public static bool HasRequiredHumanoidBones(IEnumerable<string> boneNames)
    {
        ArgumentNullException.ThrowIfNull(boneNames);
        string[] names = boneNames.ToArray();
        return HasRequiredLegBones(names) && HasRequiredSupportBones(names);
    }

    public static bool ShouldUseSupportHandIk(string? weaponStyle, bool actionLocked)
    {
        if (actionLocked)
            return false;
        string style = (weaponStyle ?? "").Trim().ToLowerInvariant();
        return style is "greatsword" or "spear" or "bow" or "energy_weapon";
    }

    public void Bind(Node3D originalModel, CharacterBody3D? owner)
    {
        ArgumentNullException.ThrowIfNull(originalModel);
        DisableRig();

        _owner = owner;
        _skeleton = FindSkeleton(originalModel);
        if (_skeleton is null)
        {
            GD.PushWarning($"Hero procedural IK was not bound: '{originalModel.Name}' contains no Skeleton3D.");
            return;
        }

        string[] boneNames = Enumerable.Range(0, _skeleton.GetBoneCount())
            .Select(index => _skeleton.GetBoneName(index).ToString())
            .ToArray();

        bool hasLegs = HasRequiredLegBones(boneNames);
        bool hasSupportArm = HasRequiredSupportBones(boneNames);
        if (!hasLegs && !hasSupportArm)
        {
            GD.PushWarning($"Hero procedural IK was not bound: '{originalModel.Name}' has no complete leg or support-arm chain.");
            _skeleton = null;
            return;
        }

        // Keep targets under the Skeleton3D so relative NodePaths are valid
        // even during EditorScenePostImport, before the imported root enters
        // a SceneTree. Both modifiers and targets are siblings in the rig.
        _targetRoot = new Node3D { Name = "HeroProceduralIKTargets" };
        _skeleton.AddChild(_targetRoot);

        if (hasLegs)
        {
            _leftFootBone = _skeleton.FindBone("LeftFoot");
            _rightFootBone = _skeleton.FindBone("RightFoot");
            _leftFootTarget = CreateTarget("LeftFootGroundTarget", _leftFootBone);
            _rightFootTarget = CreateTarget("RightFootGroundTarget", _rightFootBone);
            _leftFootIk = CreateModifier(
                "LeftFootTwoBoneIK", "LeftUpperLeg", "LeftLowerLeg", "LeftFoot",
                _leftFootTarget);
            _rightFootIk = CreateModifier(
                "RightFootTwoBoneIK", "RightUpperLeg", "RightLowerLeg", "RightFoot",
                _rightFootTarget);
        }

        if (hasSupportArm)
        {
            _leftHandBone = _skeleton.FindBone("LeftHand");
            _rightHandBone = _skeleton.FindBone("RightHand");
            _offHandTarget = CreateTarget("OffHandWeaponGripTarget", _leftHandBone);
            _offHandIk = CreateModifier(
                "SupportHandTwoBoneIK", "LeftUpperArm", "LeftLowerArm", "LeftHand",
                _offHandTarget);
        }

        GD.Print($"[EOTR][IK] Bound unified hero IK: bones={_skeleton.GetBoneCount()}, " +
            $"footModifiers={(HasFootPlacementIk ? 2 : 0)}, supportHand={HasOffHandIk}.");
    }

    public override void _Process(double delta)
    {
        if (!HasOffHandIk || _offHandTarget is null ||
            !GodotObject.IsInstanceValid(_offHandTarget) ||
            _skeleton is null || !GodotObject.IsInstanceValid(_skeleton))
            return;

        bool needsSupport = ShouldUseSupportHandIk(_weaponStyle, _actionLocked);
        float desiredInfluence = needsSupport ? .58f : 0f;
        _offHandIk!.Influence = Mathf.MoveToward(
            _offHandIk.Influence, desiredInfluence, (float)delta * 3.4f);

        if (needsSupport)
            UpdateOffHandTarget();
    }

    /// <summary>
    /// Called after MoveAndSlide. Foot modifiers follow walk/idle locomotion only;
    /// jump, dodge and authored combat/transform actions retain their keyed poses.
    /// </summary>
    public void UpdateFootPlacement(bool grounded, float delta)
    {
        if (!HasFootPlacementIk || _skeleton is null || _owner is null ||
            !GodotObject.IsInstanceValid(_owner) ||
            !GodotObject.IsInstanceValid(_skeleton))
            return;

        if (!grounded || _actionLocked || GroundCollisionMask == 0)
        {
            FadeFootInfluence(0f, delta);
            return;
        }

        World3D? world = _skeleton.GetWorld3D();
        if (world is null)
        {
            FadeFootInfluence(0f, delta);
            return;
        }

        UpdateFoot(world, _leftFootBone, _leftFootTarget!, _leftFootIk!, delta);
        UpdateFoot(world, _rightFootBone, _rightFootTarget!, _rightFootIk!, delta);
    }

    public void SetWeaponStyle(string weaponStyle)
    {
        _weaponStyle = weaponStyle?.Trim().ToLowerInvariant() ?? "single_sword";
        if (!ShouldUseSupportHandIk(_weaponStyle, _actionLocked) && HasOffHandIk)
            _offHandIk!.Influence = 0f;
    }

    public void SetActionLocked(bool locked)
    {
        _actionLocked = locked;
        if (_actionLocked)
        {
            if (HasOffHandIk)
                _offHandIk!.Influence = 0f;
            FadeFootInfluence(0f, 1f / 60f);
        }
    }

    private void UpdateFoot(
        World3D world,
        int footBone,
        Node3D target,
        TwoBoneIK3D modifier,
        float delta)
    {
        if (!TryFindGround(footBone, world, out Vector3 groundPosition))
        {
            modifier.Influence = Mathf.MoveToward(
                modifier.Influence, 0f, FootBlendSpeed * delta);
            return;
        }

        Vector3 currentFoot = GetBoneWorldPosition(footBone);
        if (Math.Abs(groundPosition.Y - currentFoot.Y) > MaximumFootHeightCorrection)
        {
            modifier.Influence = Mathf.MoveToward(
                modifier.Influence, 0f, FootBlendSpeed * delta);
            return;
        }

        // Preserve animated stride on X/Z; solve only the planted vertical offset.
        Vector3 desired = new(
            currentFoot.X,
            groundPosition.Y + FootHeight,
            currentFoot.Z);
        float blend = 1f - Mathf.Exp(-FootBlendSpeed * delta);
        target.GlobalPosition = target.GlobalPosition.Lerp(desired, blend);
        modifier.Influence = Mathf.MoveToward(
            modifier.Influence, MaximumFootInfluence, FootBlendSpeed * delta);
    }

    private bool TryFindGround(int boneIndex, World3D world, out Vector3 position)
    {
        position = Vector3.Zero;
        if (boneIndex < 0 || _owner is null ||
            !GodotObject.IsInstanceValid(_owner))
            return false;

        Vector3 foot = GetBoneWorldPosition(boneIndex);
        Vector3 from = foot + Vector3.Up * RayStartHeight;
        Vector3 to = foot - Vector3.Up * RayDepth;
        PhysicsRayQueryParameters3D query =
            PhysicsRayQueryParameters3D.Create(from, to, GroundCollisionMask);
        query.CollideWithAreas = false;
        query.CollideWithBodies = true;

        var excluded = new Godot.Collections.Array<Rid>();
        excluded.Add(_owner.GetRid());
        query.Exclude = excluded;

        Godot.Collections.Dictionary hit = world.DirectSpaceState.IntersectRay(query);
        if (hit.Count == 0 ||
            !hit.ContainsKey("position") ||
            !hit.ContainsKey("normal"))
            return false;

        Vector3 normal = hit["normal"].AsVector3();
        if (normal.Dot(Vector3.Up) < MinimumWalkableNormalDot)
            return false;

        position = hit["position"].AsVector3();
        return true;
    }

    private void UpdateOffHandTarget()
    {
        if (_skeleton is null || _offHandTarget is null ||
            !GodotObject.IsInstanceValid(_offHandTarget) ||
            _leftHandBone < 0 || _rightHandBone < 0)
            return;

        Vector3 rightHand = GetBoneWorldPosition(_rightHandBone);
        Vector3 leftHand = GetBoneWorldPosition(_leftHandBone);
        Basis basis = _owner is not null && GodotObject.IsInstanceValid(_owner)
            ? _owner.GlobalBasis
            : _skeleton.GlobalTransform.Basis;
        Vector3 forward = -basis.Z.Normalized();
        Vector3 right = basis.X.Normalized();

        Vector3 target = _weaponStyle switch
        {
            "bow" => leftHand + forward * .28f + Vector3.Up * .025f,
            "spear" => rightHand - right * .40f + Vector3.Up * .075f + forward * .04f,
            "greatsword" => rightHand - right * .32f + Vector3.Up * .055f,
            "energy_weapon" => rightHand - right * .29f + Vector3.Up * .10f + forward * .05f,
            _ => leftHand
        };
        _offHandTarget!.GlobalPosition = target;
    }

    private void FadeFootInfluence(float target, float delta)
    {
        float step = Math.Max(.001f, FootBlendSpeed * Math.Max(0f, delta));
        if (IsUsable(_leftFootIk))
            _leftFootIk!.Influence = Mathf.MoveToward(_leftFootIk.Influence, target, step);
        if (IsUsable(_rightFootIk))
            _rightFootIk!.Influence = Mathf.MoveToward(_rightFootIk.Influence, target, step);
    }

    private Node3D CreateTarget(string name, int boneIndex)
    {
        var target = new Node3D { Name = name };
        _targetRoot!.AddChild(target);
        target.GlobalPosition = GetBoneWorldPosition(boneIndex);
        return target;
    }

    private TwoBoneIK3D CreateModifier(
        string nodeName,
        string rootBone,
        string middleBone,
        string endBone,
        Node3D target)
    {
        var modifier = new TwoBoneIK3D
        {
            Name = nodeName,
            Active = true,
            Influence = 0f
        };
        _skeleton!.AddChild(modifier);
        modifier.SetSettingCount(1);
        modifier.SetRootBoneName(0, rootBone);
        modifier.SetMiddleBoneName(0, middleBone);
        modifier.SetEndBoneName(0, endBone);
        modifier.SetTargetNode(0,
            new NodePath("../HeroProceduralIKTargets/" + target.Name));
        modifier.SetPoleDirectionVector(0, new Vector3(0f, 0f, -1f));
        return modifier;
    }

    private Vector3 GetBoneWorldPosition(int boneIndex)
    {
        if (_skeleton is null || boneIndex < 0)
            return Vector3.Zero;
        return _skeleton.GlobalTransform * _skeleton.GetBoneGlobalPose(boneIndex).Origin;
    }

    public void DisableRig()
    {
        DisableModifier(_leftFootIk);
        DisableModifier(_rightFootIk);
        DisableModifier(_offHandIk);
        RemoveNode(_targetRoot);

        _skeleton = null;
        _owner = null;
        _targetRoot = null;
        _leftFootTarget = null;
        _rightFootTarget = null;
        _offHandTarget = null;
        _leftFootIk = null;
        _rightFootIk = null;
        _offHandIk = null;
        _leftFootBone = -1;
        _rightFootBone = -1;
        _leftHandBone = -1;
        _rightHandBone = -1;
        _actionLocked = false;
    }

    private static void DisableModifier(TwoBoneIK3D? modifier)
    {
        if (!IsUsable(modifier))
            return;
        modifier!.Influence = 0f;
        modifier.Active = false;
        RemoveNode(modifier);
    }

    private static void RemoveNode(Node? node)
    {
        if (!IsUsable(node))
            return;
        if (node!.IsInsideTree())
            node.QueueFree();
        else
            node.Free();
    }

    private static bool IsUsable(GodotObject? value) =>
        value is not null && GodotObject.IsInstanceValid(value);

    private static Skeleton3D? FindSkeleton(Node root)
    {
        if (root is Skeleton3D skeleton)
            return skeleton;
        foreach (Node child in root.GetChildren())
        {
            Skeleton3D? result = FindSkeleton(child);
            if (result is not null)
                return result;
        }
        return null;
    }

    public override void _ExitTree()
    {
        DisableRig();
    }
}
