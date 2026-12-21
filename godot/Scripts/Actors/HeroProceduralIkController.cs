using Godot;

namespace EchoesOfTheRift.Actors;

/// <summary>
/// Support-hand IK only. Terrain foot placement belongs to HeroFootIkController;
/// keeping the responsibilities separate prevents two TwoBoneIK3D modifiers
/// from attempting to solve the same leg bones on the same Skeleton3D.
/// </summary>
public partial class HeroProceduralIkController : Node
{
    private Skeleton3D? _skeleton;
    private CharacterBody3D? _owner;
    private Node3D? _targetRoot;
    private Node3D? _offHandTarget;
    private TwoBoneIK3D? _offHandIk;
    private int _leftHandBone = -1;
    private int _rightHandBone = -1;
    private string _weaponStyle = "single_sword";
    private bool _actionLocked;

    public bool HasOffHandIk =>
        _offHandIk is not null && GodotObject.IsInstanceValid(_offHandIk);

    public int ActiveModifierCount => HasOffHandIk ? 1 : 0;

    public static bool HasRequiredSupportBones(IEnumerable<string> boneNames)
    {
        ArgumentNullException.ThrowIfNull(boneNames);
        var available = new HashSet<string>(boneNames, StringComparer.Ordinal);
        return new[]
        {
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
            GD.PushWarning($"Hero support-hand IK was not bound: '{originalModel.Name}' contains no Skeleton3D.");
            return;
        }

        string[] boneNames = Enumerable.Range(0, _skeleton.GetBoneCount())
            .Select(index => _skeleton.GetBoneName(index).ToString())
            .ToArray();
        if (!HasRequiredSupportBones(boneNames))
        {
            GD.PushWarning($"Hero support-hand IK was not bound: '{originalModel.Name}' lacks the required arm chain.");
            _skeleton = null;
            return;
        }

        _leftHandBone = _skeleton.FindBone("LeftHand");
        _rightHandBone = _skeleton.FindBone("RightHand");

        _targetRoot = new Node3D { Name = "HeroSupportHandIKTargetRoot" };
        originalModel.AddChild(_targetRoot);
        _offHandTarget = CreateTarget("OffHandWeaponGripTarget", _leftHandBone);
        _offHandIk = CreateModifier(
            "SupportHandTwoBoneIK", "LeftUpperArm", "LeftLowerArm", "LeftHand",
            _offHandTarget);

        GD.Print($"[EOTR][IK] Bound support-hand IK: bones={_skeleton.GetBoneCount()}, modifier={HasOffHandIk}.");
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
        if (HasOffHandIk)
        {
            _offHandIk!.Influence = 0f;
            _offHandIk.Active = false;
            if (_offHandIk.IsInsideTree())
                _offHandIk.QueueFree();
            else
                _offHandIk.Free();
        }

        if (_targetRoot is not null && GodotObject.IsInstanceValid(_targetRoot))
        {
            if (_targetRoot.IsInsideTree())
                _targetRoot.QueueFree();
            else
                _targetRoot.Free();
        }

        _skeleton = null;
        _targetRoot = null;
        _offHandTarget = null;
        _offHandIk = null;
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

    public override void _ExitTree()
    {
        DisableRig();
    }
}
