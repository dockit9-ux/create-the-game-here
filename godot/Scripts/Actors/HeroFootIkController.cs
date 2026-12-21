using Godot;

namespace EchoesOfTheRift.Actors;

/// <summary>
/// Ground-aware two-bone foot placement for the original humanoid hero rig.
/// Each foot samples the active physics world independently so slopes and uneven
/// terrain can raise/lower the ankle target without moving the character body.
/// Weapon support-hand IK is deliberately owned by HeroProceduralIkController.
/// </summary>
public partial class HeroFootIkController : Node
{
    private sealed class FootRig
    {
        public string Side = "";
        public int UpperLegBone = -1;
        public int LowerLegBone = -1;
        public int FootBone = -1;
        public TwoBoneIK3D? Modifier;
        public Node3D? Target;
        public Vector3 SmoothedPosition;
        public bool HasPosition;
    }

    private const float RayStartHeight = .48f;
    private const float RayLength = 1.08f;
    private const float GroundClearance = .065f;
    private const float MaximumFootAdjustment = .34f;
    private const float InfluenceOnGround = .72f;
    private const float PositionSharpness = 16f;
    private const float InfluenceSharpness = 7.5f;

    private readonly FootRig[] _feet =
    [
        new FootRig { Side = "Left" },
        new FootRig { Side = "Right" }
    ];

    private Skeleton3D? _skeleton;
    private CharacterBody3D? _owner;
    private Node3D? _targetRoot;
    private bool _bound;

    public bool IsBound => _bound &&
        _skeleton is not null && GodotObject.IsInstanceValid(_skeleton);
    public int ActiveModifierCount => _feet.Count(foot =>
        foot.Modifier is not null && GodotObject.IsInstanceValid(foot.Modifier));

    public static bool HasRequiredLegBones(IEnumerable<string> boneNames)
    {
        ArgumentNullException.ThrowIfNull(boneNames);
        var available = new HashSet<string>(boneNames, StringComparer.Ordinal);
        return new[] { "LeftUpperLeg", "LeftLowerLeg", "LeftFoot",
            "RightUpperLeg", "RightLowerLeg", "RightFoot" }.All(available.Contains);
    }

    public void BindModel(Node3D originalModel, CharacterBody3D owner)
    {
        ArgumentNullException.ThrowIfNull(originalModel);
        ArgumentNullException.ThrowIfNull(owner);
        Unbind();

        _owner = owner;
        _skeleton = FindSkeleton(originalModel);
        if (_skeleton is null)
        {
            GD.PushWarning($"Hero foot IK was not bound: '{originalModel.Name}' contains no Skeleton3D.");
            return;
        }

        string[] boneNames = Enumerable.Range(0, _skeleton.GetBoneCount())
            .Select(index => _skeleton.GetBoneName(index).ToString()).ToArray();
        if (!HasRequiredLegBones(boneNames))
        {
            GD.PushWarning($"Hero foot IK was not bound: '{originalModel.Name}' lacks both upper/lower leg and foot bones.");
            _skeleton = null;
            return;
        }

        _targetRoot = new Node3D { Name = "HeroFootIKTargets" };
        originalModel.AddChild(_targetRoot);

        foreach (FootRig foot in _feet)
        {
            string upper = foot.Side + "UpperLeg";
            string lower = foot.Side + "LowerLeg";
            string end = foot.Side + "Foot";
            foot.UpperLegBone = _skeleton.FindBone(upper);
            foot.LowerLegBone = _skeleton.FindBone(lower);
            foot.FootBone = _skeleton.FindBone(end);
            if (foot.UpperLegBone < 0 || foot.LowerLegBone < 0 || foot.FootBone < 0)
            {
                GD.PushWarning($"Hero foot IK could not resolve the {foot.Side.ToLowerInvariant()} leg bone chain.");
                Unbind();
                return;
            }

            foot.Target = new Node3D { Name = foot.Side + "FootGroundTarget" };
            _targetRoot.AddChild(foot.Target);
            foot.SmoothedPosition = GetBoneWorldPosition(foot.FootBone);
            foot.Target.GlobalPosition = foot.SmoothedPosition;
            foot.HasPosition = true;
            foot.Modifier = CreateModifier(foot);
        }

        _bound = true;
        GD.Print($"[EOTR][IK] Bound independent ground-aware foot IK: bones={_skeleton.GetBoneCount()}, modifiers={ActiveModifierCount}.");
    }

    public override void _PhysicsProcess(double delta)
    {
        if (!IsBound || _owner is null || !GodotObject.IsInstanceValid(_owner) ||
            !IsInsideTree())
            return;

        bool grounded = _owner.IsOnFloor();
        float influenceTarget = grounded ? InfluenceOnGround : 0f;
        float influenceWeight = 1f - Mathf.Exp(-InfluenceSharpness * (float)delta);

        foreach (FootRig foot in _feet)
        {
            if (foot.Modifier is null || foot.Target is null ||
                !GodotObject.IsInstanceValid(foot.Modifier) ||
                !GodotObject.IsInstanceValid(foot.Target))
                continue;

            foot.Modifier.Influence = Mathf.Lerp(
                foot.Modifier.Influence, influenceTarget, influenceWeight);
            if (!grounded)
                continue;

            Vector3 animatedFoot = GetBoneWorldPosition(foot.FootBone);
            Vector3 desired = ResolveGroundTarget(foot, animatedFoot);
            float positionWeight = 1f - Mathf.Exp(-PositionSharpness * (float)delta);
            if (!foot.HasPosition)
            {
                foot.SmoothedPosition = desired;
                foot.HasPosition = true;
            }
            else
            {
                foot.SmoothedPosition = foot.SmoothedPosition.Lerp(desired, positionWeight);
            }

            foot.Target.GlobalPosition = foot.SmoothedPosition;
        }
    }

    private Vector3 ResolveGroundTarget(FootRig foot, Vector3 animatedFoot)
    {
        if (_owner is null || !GodotObject.IsInstanceValid(_owner) ||
            _owner.GetWorld3D() is null)
            return animatedFoot;

        Vector3 up = _owner.UpDirection.LengthSquared() > .001f
            ? _owner.UpDirection.Normalized()
            : Vector3.Up;
        Vector3 origin = animatedFoot + up * RayStartHeight;
        Vector3 destination = animatedFoot - up * (RayLength - RayStartHeight);

        PhysicsRayQueryParameters3D query =
            PhysicsRayQueryParameters3D.Create(origin, destination);
        query.CollisionMask = _owner.CollisionMask;
        query.CollideWithAreas = false;
        query.CollideWithBodies = true;
        var excluded = new Godot.Collections.Array<Rid> { _owner.GetRid() };
        query.Exclude = excluded;

        Godot.Collections.Dictionary hit =
            _owner.GetWorld3D().DirectSpaceState.IntersectRay(query);
        if (!hit.ContainsKey("position"))
            return animatedFoot;

        Vector3 contact = hit["position"].AsVector3();
        Vector3 normal = hit.ContainsKey("normal") ? hit["normal"].AsVector3() : up;
        if (normal.LengthSquared() < .001f)
            normal = up;
        normal = normal.Normalized();

        float adjustment = Mathf.Clamp(
            (contact - animatedFoot).Dot(up) + GroundClearance,
            -MaximumFootAdjustment, MaximumFootAdjustment);
        Vector3 adjusted = animatedFoot + up * adjustment;

        // Reject steep walls/overhangs; the normal check avoids pinning a foot to a
        // vertical collider when the character moves beside cliffs or architecture.
        if (normal.Dot(up) < .42f)
            return animatedFoot;
        return adjusted;
    }

    private TwoBoneIK3D CreateModifier(FootRig foot)
    {
        var modifier = new TwoBoneIK3D
        {
            Name = foot.Side + "LegTwoBoneIK",
            Active = true,
            Influence = 0f
        };
        _skeleton!.AddChild(modifier);
        modifier.SetSettingCount(1);
        modifier.SetRootBoneName(0, foot.Side + "UpperLeg");
        modifier.SetMiddleBoneName(0, foot.Side + "LowerLeg");
        modifier.SetEndBoneName(0, foot.Side + "Foot");
        modifier.SetTargetNode(0, modifier.GetPathTo(foot.Target!));
        Vector3 pole = foot.Side == "Left"
            ? new Vector3(-.12f, 0f, 1f)
            : new Vector3(.12f, 0f, 1f);
        modifier.SetPoleDirectionVector(0, pole);
        return modifier;
    }

    private Vector3 GetBoneWorldPosition(int boneIndex)
    {
        if (_skeleton is null || !GodotObject.IsInstanceValid(_skeleton) || boneIndex < 0)
            return Vector3.Zero;
        return _skeleton.GlobalTransform * _skeleton.GetBoneGlobalPose(boneIndex).Origin;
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

    public void Unbind()
    {
        foreach (FootRig foot in _feet)
        {
            if (foot.Modifier is not null && GodotObject.IsInstanceValid(foot.Modifier))
            {
                foot.Modifier.Influence = 0f;
                foot.Modifier.Active = false;
                if (foot.Modifier.IsInsideTree())
                    foot.Modifier.QueueFree();
                else
                    foot.Modifier.Free();
            }

            if (foot.Target is not null && GodotObject.IsInstanceValid(foot.Target))
            {
                if (foot.Target.IsInsideTree())
                    foot.Target.QueueFree();
                else
                    foot.Target.Free();
            }

            foot.Modifier = null;
            foot.Target = null;
            foot.UpperLegBone = -1;
            foot.LowerLegBone = -1;
            foot.FootBone = -1;
            foot.HasPosition = false;
            foot.SmoothedPosition = Vector3.Zero;
        }

        if (_targetRoot is not null && GodotObject.IsInstanceValid(_targetRoot))
        {
            if (_targetRoot.IsInsideTree())
                _targetRoot.QueueFree();
            else
                _targetRoot.Free();
        }

        _targetRoot = null;
        _skeleton = null;
        _owner = null;
        _bound = false;
    }

    public override void _ExitTree() => Unbind();
}
