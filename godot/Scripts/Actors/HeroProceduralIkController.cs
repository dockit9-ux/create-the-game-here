using Godot;

namespace EchoesOfTheRift.Actors;

/// <summary>
/// Unified runtime two-bone IK for the preserved Blender humanoid skeleton.
/// Both feet conform to walkable Jolt collision surfaces; the support hand
/// follows the grip for two-handed weapons. All modifiers belong to one rig
/// controller so two solvers can never fight over the same leg bones.
/// </summary>
public partial class HeroProceduralIkController : Node
{
    private const uint GroundCollisionMask = 1;
    private const float FootClearance = .055f;
    private const float RayStartHeight = .45f;
    private const float RayDepth = .90f;
    private const float MaximumFootHeightCorrection = .62f;
    private const float MinimumWalkableNormalDot = .48f;
    private const float FootInfluence = .68f;
    private const float FootBlendSpeed = 5.2f;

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
        (IsUsable(_offHandIk) ? 1 : 0);

    public static bool HasRequiredHumanoidBones(IEnumerable<string> boneNames)
    {
        ArgumentNullException.ThrowIfNull(boneNames);
        var available = new HashSet<string>(boneNames, StringComparer.Ordinal);
        return new[]
        {
            "LeftUpperLeg", "LeftLowerLeg", "LeftFoot",
            "RightUpperLeg", "RightLowerLeg", "RightFoot",
            "LeftUpperArm", "LeftLowerArm", "LeftHand", "RightHand"
        }.All(available.Contains);
    }

    public static bool ShouldUseSupportHandIk(string? weaponStyle, bool actionLocked)
    {
        if (actionLocked)
            return false;
        string style = (weaponStyle ?? "").Trim().ToLowerInvariant();
        return style is "greatsword" or "spear" or "bow" or "energy_weapon";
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

    public void Bind(Node3D originalModel, CharacterBody3D? owner)
    {
        ArgumentNullException.ThrowIfNull(originalModel);
        DisableRig();
        _owner = owner;
        _skeleton = FindSkeleton(originalModel);
        if (_skeleton is null)
        {
            GD.PushWarning($"Hero IK was not bound: '{originalModel.Name}' contains no Skeleton3D.");
            return;
        }

        string[] boneNames = Enumerable.Range(0, _skeleton.GetBoneCount())
            .Select(index => _skeleton.GetBoneName(index).ToString())
            .ToArray();
        if (!HasRequiredHumanoidBones(boneNames))
        {
            GD.PushWarning($"Hero IK was not bound: '{originalModel.Name}' lacks a complete leg or support-arm chain.");
            _skeleton = null;
            return;
        }

        _leftFootBone = _skeleton.FindBone("LeftFoot");
        _rightFootBone = _skeleton.FindBone("RightFoot");
        _leftHandBone = _skeleton.FindBone("LeftHand");
        _rightHandBone = _skeleton.FindBone("RightHand");

        if (!HasBoneHierarchy("LeftUpperLeg", "LeftLowerLeg", "LeftFoot") ||
            !HasBoneHierarchy("RightUpperLeg", "RightLowerLeg", "RightFoot") ||
            !HasBoneHierarchy("LeftUpperArm", "LeftLowerArm", "LeftHand"))
        {
            GD.PushWarning("[EOTR][IK] Imported humanoid skeleton has an invalid two-bone chain hierarchy.");
            _skeleton = null;
            return;
        }

        _targetRoot = new Node3D { Name = "HeroProceduralIKTargets" };
        originalModel.AddChild(_targetRoot);
        _leftFootTarget = CreateTarget("LeftFootGroundTarget", _leftFootBone);
        _rightFootTarget = CreateTarget("RightFootGroundTarget", _rightFootBone);
        _offHandTarget = CreateTarget("OffHandWeaponGripTarget", _leftHandBone);

        _leftFootIk = CreateModifier(
            "LeftFootTwoBoneIK", "LeftUpperLeg", "LeftLowerLeg", "LeftFoot",
            _leftFootTarget);
        _rightFootIk = CreateModifier(
            "RightFootTwoBoneIK", "RightUpperLeg", "RightLowerLeg", "RightFoot",
            _rightFootTarget);
        _offHandIk = CreateModifier(
            "SupportHandTwoBoneIK", "LeftUpperArm", "LeftLowerArm", "LeftHand",
            _offHandTarget);

        GD.Print($"[EOTR][IK] Bound unified humanoid IK: bones={_skeleton.GetBoneCount()}, " +
            $"feet={(HasFootPlacementIk ? 2 : 0)}, supportHand={HasOffHandIk}.");
    }

    /// <summary>
    /// Called after CharacterBody3D.MoveAndSlide during the physics tick.
    /// Only vertical ankle placement is corrected, preserving the authored stride.
    /// </summary>
    public void UpdateFootPlacement(bool grounded, float deltaSeconds = 1f / 60f)
    {
        if (!HasFootPlacementIk || _skeleton is null || _owner is null ||
            !GodotObject.IsInstanceValid(_owner) ||
            !GodotObject.IsInstanceValid(_skeleton))
            return;

        float blendStep = Math.Max(0f, deltaSeconds) * FootBlendSpeed;
        if (!grounded)
        {
            FadeFootInfluence(0f, blendStep);
            return;
        }

        World3D? world = _skeleton.GetWorld3D();
        if (world is null)
        {
            FadeFootInfluence(0f, blendStep);
            return;
        }

        UpdateFootTarget(
            _leftFootBone, _leftFootTarget!, _leftFootIk!, world, blendStep);
        UpdateFootTarget(
            _rightFootBone, _rightFootTarget!, _rightFootIk!, world, blendStep);
    }

    private void UpdateFootTarget(
        int boneIndex, Node3D target, TwoBoneIK3D modifier,
        World3D world, float blendStep)
    {
        bool valid = TryFindGround(boneIndex, world, out Vector3 ground);
        if (valid)
        {
            Vector3 animated = GetBoneWorldPosition(boneIndex);
            target.GlobalPosition = new Vector3(
                animated.X, ground.Y + FootClearance, animated.Z);
            modifier.Influence = Mathf.MoveToward(
                modifier.Influence, FootInfluence, blendStep);
        }
        else
        {
            modifier.Influence = Mathf.MoveToward(
                modifier.Influence, 0f, blendStep);
        }
    }

    private bool TryFindGround(int boneIndex, World3D world, out Vector3 ground)
    {
        ground = Vector3.Zero;
        if (_owner is null || !GodotObject.IsInstanceValid(_owner) || boneIndex < 0)
            return false;

        Vector3 foot = GetBoneWorldPosition(boneIndex);
        PhysicsRayQueryParameters3D query = PhysicsRayQueryParameters3D.Create(
            foot + Vector3.Up * RayStartHeight,
            foot - Vector3.Up * RayDepth,
            GroundCollisionMask);
        query.CollideWithAreas = false;
        query.CollideWithBodies = true;
        var excluded = new Godot.Collections.Array<Rid> { _owner.GetRid() };
        query.Exclude = excluded;

        Godot.Collections.Dictionary hit = world.DirectSpaceState.IntersectRay(query);
        if (hit.Count == 0 ||
            !hit.ContainsKey("position") ||
            !hit.ContainsKey("normal"))
            return false;

        Vector3 normal = ((Vector3)hit["normal"]).Normalized();
        if (normal.Dot(Vector3.Up) < MinimumWalkableNormalDot)
            return false;

        ground = (Vector3)hit["position"];
        return Math.Abs(ground.Y - foot.Y) <= MaximumFootHeightCorrection;
    }

    private void FadeFootInfluence(float target, float step)
    {
        if (IsUsable(_leftFootIk))
            _leftFootIk!.Influence = Mathf.MoveToward(_leftFootIk.Influence, target, step);
        if (IsUsable(_rightFootIk))
            _rightFootIk!.Influence = Mathf.MoveToward(_rightFootIk.Influence, target, step);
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
        if (_actionLocked && HasOffHandIk)
            _offHandIk!.Influence = 0f;
    }

    public void DisableRig()
    {
        DisableModifier(_leftFootIk);
        DisableModifier(_rightFootIk);
        DisableModifier(_offHandIk);

        if (_targetRoot is not null && GodotObject.IsInstanceValid(_targetRoot))
        {
            if (_targetRoot.IsInsideTree())
                _targetRoot.QueueFree();
            else
                _targetRoot.Free();
        }

        _skeleton = null;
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
        modifier.SetTargetNode(0, modifier.GetPathTo(target));
        modifier.SetPoleDirectionVector(0, new Vector3(0f, 0f, -1f));
        return modifier;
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
        _offHandTarget.GlobalPosition = target;
    }

    private bool HasBoneHierarchy(string rootName, string middleName, string endName)
    {
        if (_skeleton is null)
            return false;
        int root = _skeleton.FindBone(rootName);
        int middle = _skeleton.FindBone(middleName);
        int end = _skeleton.FindBone(endName);
        return root >= 0 && middle >= 0 && end >= 0 &&
            _skeleton.GetBoneParent(middle) == root &&
            _skeleton.GetBoneParent(end) == middle;
    }

    private Vector3 GetBoneWorldPosition(int boneIndex)
    {
        if (_skeleton is null || boneIndex < 0)
            return Vector3.Zero;
        return _skeleton.GlobalTransform * _skeleton.GetBoneGlobalPose(boneIndex).Origin;
    }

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

    private static bool IsUsable(GodotObject? value) =>
        value is not null && GodotObject.IsInstanceValid(value);

    private static void DisableModifier(TwoBoneIK3D? modifier)
    {
        if (!IsUsable(modifier))
            return;
        modifier!.Influence = 0f;
        modifier.Active = false;
        if (modifier.IsInsideTree())
            modifier.QueueFree();
        else
            modifier.Free();
    }

    public override void _ExitTree()
    {
        DisableRig();
    }
}
