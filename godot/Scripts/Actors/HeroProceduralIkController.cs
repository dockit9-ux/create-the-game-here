using Godot;

namespace EchoesOfTheRift.Actors;

/// <summary>
/// Runtime inverse-kinematics layer for the Blender-authored humanoid rig.
/// TwoBoneIK3D modifiers are evaluated after the imported animation mixer:
/// feet conform to collision ground and the support hand follows two-handed weapons.
/// </summary>
public partial class HeroProceduralIkController : Node
{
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
        string[] required =
        [
            "LeftUpperLeg", "LeftLowerLeg", "LeftFoot",
            "RightUpperLeg", "RightLowerLeg", "RightFoot",
            "LeftUpperArm", "LeftLowerArm", "LeftHand", "RightHand"
        ];
        return required.All(available.Contains);
    }

    public override void _Process(double delta)
    {
        if (!IsUsable(_offHandIk) || _offHandTarget is null ||
            !GodotObject.IsInstanceValid(_offHandTarget) ||
            _skeleton is null || !GodotObject.IsInstanceValid(_skeleton))
            return;

        bool needsSupport = _weaponStyle is "greatsword" or "spear" or "bow" or "energy_weapon";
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

        _leftFootBone = _skeleton.FindBone("LeftFoot");
        _rightFootBone = _skeleton.FindBone("RightFoot");
        _leftHandBone = _skeleton.FindBone("LeftHand");
        _rightHandBone = _skeleton.FindBone("RightHand");

        string[] availableBones = Enumerable.Range(0, _skeleton.GetBoneCount())
            .Select(index => _skeleton.GetBoneName(index).ToString())
            .ToArray();
        string[] requiredBones =
        [
            "LeftUpperLeg", "LeftLowerLeg", "LeftFoot",
            "RightUpperLeg", "RightLowerLeg", "RightFoot",
            "LeftUpperArm", "LeftLowerArm", "LeftHand", "RightHand"
        ];
        string[] missing = requiredBones
            .Where(name => !availableBones.Contains(name, StringComparer.Ordinal))
            .ToArray();
        if (missing.Length > 0 || !HasRequiredHumanoidBones(availableBones))
        {
            GD.PushWarning("Hero IK was not bound; imported humanoid rig lacks: " +
                string.Join(", ", missing));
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

        GD.Print($"[EOTR][IK] Bound humanoid IK: bones={_skeleton.GetBoneCount()}, " +
            $"footModifiers={(HasFootPlacementIk ? 2 : 0)}, supportHand={HasOffHandIk}.");
    }

    public void SetWeaponStyle(string weaponStyle)
    {
        _weaponStyle = weaponStyle?.Trim().ToLowerInvariant() ?? "single_sword";
        if (!(_weaponStyle is "greatsword" or "spear" or "bow" or "energy_weapon") &&
            IsUsable(_offHandIk))
            _offHandIk!.Influence = 0f;
    }

    /// <summary>
    /// Called after CharacterBody3D.MoveAndSlide during the physics tick.
    /// Only the vertical component is corrected, preserving animated foot travel.
    /// </summary>
    public void UpdateFootPlacement(bool grounded)
    {
        if (!HasFootPlacementIk || _skeleton is null || _owner is null ||
            !GodotObject.IsInstanceValid(_owner) ||
            !GodotObject.IsInstanceValid(_skeleton))
            return;

        if (!grounded)
        {
            FadeFootInfluence(0f);
            return;
        }

        World3D? world = _skeleton.GetWorld3D();
        if (world is null)
        {
            FadeFootInfluence(0f);
            return;
        }

        bool leftHit = TryFindGround(_leftFootBone, world, out Vector3 leftGround);
        bool rightHit = TryFindGround(_rightFootBone, world, out Vector3 rightGround);

        if (leftHit && _leftFootTarget is not null && GodotObject.IsInstanceValid(_leftFootTarget))
        {
            Vector3 current = GetBoneWorldPosition(_leftFootBone);
            _leftFootTarget.GlobalPosition = new Vector3(
                current.X, leftGround.Y + .055f, current.Z);
            _leftFootIk!.Influence = Mathf.MoveToward(_leftFootIk.Influence, .68f, .08f);
        }
        else
        {
            _leftFootIk!.Influence = Mathf.MoveToward(_leftFootIk.Influence, 0f, .14f);
        }

        if (rightHit && _rightFootTarget is not null && GodotObject.IsInstanceValid(_rightFootTarget))
        {
            Vector3 current = GetBoneWorldPosition(_rightFootBone);
            _rightFootTarget.GlobalPosition = new Vector3(
                current.X, rightGround.Y + .055f, current.Z);
            _rightFootIk!.Influence = Mathf.MoveToward(_rightFootIk.Influence, .68f, .08f);
        }
        else
        {
            _rightFootIk!.Influence = Mathf.MoveToward(_rightFootIk.Influence, 0f, .14f);
        }
    }

    public void DisableRig()
    {
        DisableModifier(_leftFootIk);
        DisableModifier(_rightFootIk);
        DisableModifier(_offHandIk);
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

    private bool TryFindGround(int boneIndex, World3D world, out Vector3 position)
    {
        position = Vector3.Zero;
        if (boneIndex < 0 || _owner is null)
            return false;

        Vector3 foot = GetBoneWorldPosition(boneIndex);
        Vector3 from = foot + Vector3.Up * .45f;
        Vector3 to = foot - Vector3.Up * .9f;
        PhysicsRayQueryParameters3D query =
            PhysicsRayQueryParameters3D.Create(from, to);
        query.CollisionMask = uint.MaxValue;
        query.CollideWithAreas = false;
        query.CollideWithBodies = true;
        var excluded = new Godot.Collections.Array<Rid>();
        excluded.Add(_owner.GetRid());
        query.Exclude = excluded;

        Godot.Collections.Dictionary hit = world.DirectSpaceState.IntersectRay(query);
        if (hit.Count == 0 || !hit.ContainsKey("position"))
            return false;

        position = (Vector3)hit["position"];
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
        Basis basis = _owner is not null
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

    private Vector3 GetBoneWorldPosition(int boneIndex)
    {
        if (_skeleton is null || boneIndex < 0)
            return Vector3.Zero;
        return _skeleton.GlobalTransform * _skeleton.GetBoneGlobalPose(boneIndex).Origin;
    }

    private void FadeFootInfluence(float target)
    {
        if (IsUsable(_leftFootIk))
            _leftFootIk!.Influence = Mathf.MoveToward(_leftFootIk.Influence, target, .14f);
        if (IsUsable(_rightFootIk))
            _rightFootIk!.Influence = Mathf.MoveToward(_rightFootIk.Influence, target, .14f);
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
    }
}
