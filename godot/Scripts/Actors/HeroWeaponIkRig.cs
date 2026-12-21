using Godot;

namespace EchoesOfTheRift.Actors;

/// <summary>
/// Runtime weapon-grip IK for two-handed weapon stances. The authored attack clips
/// remain untouched; this helper blends the hands into a stable shared grip during
/// non-attack locomotion and yields completely to hand-authored combat animation.
/// Uses Godot 4.8 TwoBoneIK3D modifiers, processed after the AnimationMixer.
/// </summary>
public sealed class HeroWeaponIkRig
{
    private readonly Skeleton3D _skeleton;
    private readonly int _leftHandIndex;
    private readonly int _rightHandIndex;
    private readonly int _leftUpperArmIndex;
    private readonly int _rightUpperArmIndex;
    private readonly Node3D _leftTarget;
    private readonly Node3D _rightTarget;
    private readonly Node3D _leftPole;
    private readonly Node3D _rightPole;
    private readonly TwoBoneIK3D _leftArmIk;
    private readonly TwoBoneIK3D _rightArmIk;
    private string _weaponStyle = "";

    public bool HasBothArmChains =>
        GodotObject.IsInstanceValid(_leftArmIk) &&
        GodotObject.IsInstanceValid(_rightArmIk) &&
        GodotObject.IsInstanceValid(_leftTarget) &&
        GodotObject.IsInstanceValid(_rightTarget);

    private HeroWeaponIkRig(
        Skeleton3D skeleton,
        int leftHand,
        int rightHand,
        int leftUpperArm,
        int rightUpperArm,
        Node3D leftTarget,
        Node3D rightTarget,
        Node3D leftPole,
        Node3D rightPole,
        TwoBoneIK3D leftArmIk,
        TwoBoneIK3D rightArmIk)
    {
        _skeleton = skeleton;
        _leftHandIndex = leftHand;
        _rightHandIndex = rightHand;
        _leftUpperArmIndex = leftUpperArm;
        _rightUpperArmIndex = rightUpperArm;
        _leftTarget = leftTarget;
        _rightTarget = rightTarget;
        _leftPole = leftPole;
        _rightPole = rightPole;
        _leftArmIk = leftArmIk;
        _rightArmIk = rightArmIk;
    }

    public static HeroWeaponIkRig? TryBind(Node originalHero)
    {
        Skeleton3D? skeleton = FindSkeleton(originalHero);
        if (skeleton is null)
            return null;

        if (skeleton.GetNodeOrNull<TwoBoneIK3D>("RightWeaponGripIK") is not null ||
            skeleton.GetNodeOrNull<TwoBoneIK3D>("LeftWeaponGripIK") is not null)
            return null;

        int leftUpper = skeleton.FindBone("LeftUpperArm");
        int leftLower = skeleton.FindBone("LeftLowerArm");
        int leftHand = skeleton.FindBone("LeftHand");
        int rightUpper = skeleton.FindBone("RightUpperArm");
        int rightLower = skeleton.FindBone("RightLowerArm");
        int rightHand = skeleton.FindBone("RightHand");

        if (new[] { leftUpper, leftLower, leftHand, rightUpper, rightLower, rightHand }
            .Any(index => index < 0))
            return null;

        var leftTarget = CreateAnchor(skeleton, "LeftWeaponGripTarget",
            skeleton.GetBoneGlobalPose(leftHand).Origin);
        var rightTarget = CreateAnchor(skeleton, "RightWeaponGripTarget",
            skeleton.GetBoneGlobalPose(rightHand).Origin);
        var leftPole = CreateAnchor(skeleton, "LeftElbowPole",
            skeleton.GetBoneGlobalPose(leftUpper).Origin + new Vector3(0, 0, .36f));
        var rightPole = CreateAnchor(skeleton, "RightElbowPole",
            skeleton.GetBoneGlobalPose(rightUpper).Origin + new Vector3(0, 0, .36f));

        TwoBoneIK3D? leftIk = CreateChain(
            skeleton, "LeftWeaponGripIK",
            "LeftUpperArm", "LeftLowerArm", "LeftHand",
            "../LeftWeaponGripTarget", "../LeftElbowPole");
        TwoBoneIK3D? rightIk = CreateChain(
            skeleton, "RightWeaponGripIK",
            "RightUpperArm", "RightLowerArm", "RightHand",
            "../RightWeaponGripTarget", "../RightElbowPole");

        if (leftIk is null || rightIk is null)
        {
            leftIk?.QueueFree();
            rightIk?.QueueFree();
            leftTarget.QueueFree();
            rightTarget.QueueFree();
            leftPole.QueueFree();
            rightPole.QueueFree();
            return null;
        }

        return new HeroWeaponIkRig(
            skeleton, leftHand, rightHand, leftUpper, rightUpper,
            leftTarget, rightTarget, leftPole, rightPole, leftIk, rightIk);
    }

    private static Skeleton3D? FindSkeleton(Node root)
    {
        if (root is Skeleton3D skeleton)
            return skeleton;

        foreach (Node child in root.GetChildren())
        {
            Skeleton3D? found = FindSkeleton(child);
            if (found is not null)
                return found;
        }

        return null;
    }

    private static Node3D CreateAnchor(Skeleton3D skeleton, string name, Vector3 position)
    {
        var anchor = new Node3D { Name = name, Position = position };
        skeleton.AddChild(anchor);
        return anchor;
    }

    private static TwoBoneIK3D? CreateChain(
        Skeleton3D skeleton,
        string nodeName,
        string rootBone,
        string middleBone,
        string endBone,
        string targetPath,
        string polePath)
    {
        var modifier = new TwoBoneIK3D
        {
            Name = nodeName,
            Active = true,
            Influence = 0f,
            MutableBoneAxes = true
        };
        modifier.SetSettingCount(1);
        modifier.SetRootBoneName(0, rootBone);
        modifier.SetMiddleBoneName(0, middleBone);
        modifier.SetEndBoneName(0, endBone);
        modifier.SetTargetNode(0, new NodePath(targetPath));
        modifier.SetPoleNode(0, new NodePath(polePath));
        skeleton.AddChild(modifier);
        return modifier;
    }

    public void SetWeaponStyle(string? weaponStyle)
    {
        _weaponStyle = (weaponStyle ?? "").Trim().ToLowerInvariant();
    }

    /// <summary>
    /// Updates grip targets from the current animated wrist positions.
    /// The IK modifiers are blended only for two-handed traversal poses; action clips
    /// always retain their authored hand trajectory and contact timing.
    /// </summary>
    public void UpdateFrame(bool actionLocked)
    {
        if (!HasBothArmChains || !GodotObject.IsInstanceValid(_skeleton) ||
            !_skeleton.IsInsideTree())
            return;

        bool twoHanded = _weaponStyle is "greatsword" or "spear" or "energy_weapon";
        if (!twoHanded || actionLocked)
        {
            _leftArmIk.Influence = 0f;
            _rightArmIk.Influence = 0f;
            return;
        }

        _skeleton.ForceUpdateAllBoneTransforms();
        Vector3 leftHand = _skeleton.GetBoneGlobalPose(_leftHandIndex).Origin;
        Vector3 rightHand = _skeleton.GetBoneGlobalPose(_rightHandIndex).Origin;
        Vector3 axis = rightHand - leftHand;
        if (axis.LengthSquared() < .0001f)
            axis = Vector3.Right;
        axis = axis.Normalized();

        Vector3 midpoint = (leftHand + rightHand) * .5f;
        float gripSeparation = _weaponStyle switch
        {
            "greatsword" => .34f,
            "spear" => .42f,
            _ => .30f
        };

        _leftTarget.Position = midpoint - axis * (gripSeparation * .5f);
        _rightTarget.Position = midpoint + axis * (gripSeparation * .5f);
        _leftPole.Position = _skeleton.GetBoneGlobalPose(_leftUpperArmIndex).Origin +
            new Vector3(0, 0, .36f);
        _rightPole.Position = _skeleton.GetBoneGlobalPose(_rightUpperArmIndex).Origin +
            new Vector3(0, 0, .36f);

        _leftArmIk.Influence = .48f;
        _rightArmIk.Influence = .48f;
    }
}
