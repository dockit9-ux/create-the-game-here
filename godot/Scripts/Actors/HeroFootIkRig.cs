using Godot;

namespace EchoesOfTheRift.Actors;

/// <summary>
/// Runtime two-bone grounding IK for the hero's feet.
/// The animation remains the source of gait; IK only conforms stance feet to
/// the actual ground surface and fades out for swing/airborne phases.
/// </summary>
public partial class HeroFootIkRig : Node
{
    private const float SoleOffset = .105f;
    private const float RayStartOffset = .30f;
    private const float RayLength = 1.05f;
    private const float IdleInfluence = .68f;
    private const float StanceInfluence = .90f;
    private const float SwingInfluence = .035f;

    public static readonly string[] RequiredBoneNames =
    [
        "LeftUpperLeg", "LeftLowerLeg", "LeftFoot",
        "RightUpperLeg", "RightLowerLeg", "RightFoot"
    ];

    private PlayerCharacter? _owner;
    private Skeleton3D? _skeleton;
    private FootChain? _left;
    private FootChain? _right;
    private float _stridePhase;

    private sealed record FootChain(
        string Side,
        int FootBone,
        Node3D Target,
        Node3D Pole,
        TwoBoneIK3D Solver);

    public static bool HasRequiredBoneNames(IEnumerable<string> boneNames)
    {
        ArgumentNullException.ThrowIfNull(boneNames);
        HashSet<string> available = new(boneNames, StringComparer.Ordinal);
        return RequiredBoneNames.All(available.Contains);
    }

    /// <summary>
    /// Pure stance weighting helper: opposite legs exchange support as the gait phase advances.
    /// </summary>
    public static float GetFootInfluence(
        bool grounded,
        bool moving,
        float stridePhase,
        bool leftFoot)
    {
        if (!grounded || !float.IsFinite(stridePhase))
            return SwingInfluence;

        if (!moving)
            return IdleInfluence;

        float wave = MathF.Sin(stridePhase);
        float support = leftFoot ? .5f - wave * .55f : .5f + wave * .55f;
        support = Math.Clamp(support, 0f, 1f);
        support = support * support * (3f - 2f * support);
        return Mathf.Lerp(SwingInfluence, StanceInfluence, support);
    }

    public bool IsBound => _owner is not null &&
        GodotObject.IsInstanceValid(_owner) &&
        _skeleton is not null && GodotObject.IsInstanceValid(_skeleton) &&
        _left is not null && _right is not null;

    public void Bind(PlayerCharacter owner, Node3D heroModel)
    {
        ArgumentNullException.ThrowIfNull(owner);
        ArgumentNullException.ThrowIfNull(heroModel);

        _owner = owner;
        _skeleton = FindSkeleton(heroModel);
        _left = null;
        _right = null;
        _stridePhase = 0f;

        if (_skeleton is null)
        {
            GD.PushWarning("[EOTR][IK] Hero FBX has no Skeleton3D; foot grounding IK is disabled.");
            return;
        }

        string[] boneNames = Enumerable.Range(0, _skeleton.GetBoneCount())
            .Select(index => _skeleton.GetBoneName(index).ToString())
            .ToArray();
        if (!HasRequiredBoneNames(boneNames))
        {
            GD.PushWarning("[EOTR][IK] Hero skeleton is missing one or more leg bones; foot grounding IK is disabled.");
            return;
        }

        _left = CreateFootChain("Left", "LeftUpperLeg", "LeftLowerLeg", "LeftFoot", -1f);
        _right = CreateFootChain("Right", "RightUpperLeg", "RightLowerLeg", "RightFoot", 1f);

        GD.Print("[EOTR][IK] Two-bone foot grounding is active for both hero legs.");
    }

    private FootChain CreateFootChain(
        string side,
        string rootBone,
        string middleBone,
        string endBone,
        float lateralSign)
    {
        Skeleton3D skeleton = _skeleton!;
        int footIndex = skeleton.FindBone(endBone);
        int rootIndex = skeleton.FindBone(rootBone);
        Vector3 rootPose = skeleton.GetBoneGlobalPose(rootIndex).Origin;
        Vector3 footPose = skeleton.GetBoneGlobalPose(footIndex).Origin;

        var target = new Node3D { Name = side + "FootIKTarget" };
        skeleton.AddChild(target);
        target.Position = footPose;

        var pole = new Node3D { Name = side + "KneePole" };
        skeleton.AddChild(pole);
        pole.Position = rootPose + new Vector3(lateralSign * .20f, -.32f, -.48f);

        var solver = new TwoBoneIK3D { Name = side + "LegTwoBoneIK" };
        skeleton.AddChild(solver);
        solver.SetSettingCount(1);
        solver.SetRootBoneName(0, rootBone);
        solver.SetMiddleBoneName(0, middleBone);
        solver.SetEndBoneName(0, endBone);
        solver.SetTargetNode(0, solver.GetPathTo(target));
        solver.SetPoleNode(0, solver.GetPathTo(pole));
        solver.Influence = 0f;

        return new FootChain(side, footIndex, target, pole, solver);
    }

    public override void _PhysicsProcess(double deltaValue)
    {
        if (!IsBound)
            return;

        float delta = (float)deltaValue;
        PlayerCharacter owner = _owner!;
        Skeleton3D skeleton = _skeleton!;
        bool grounded = owner.IsOnFloor();
        float speed = new Vector2(owner.Velocity.X, owner.Velocity.Z).Length();
        bool moving = grounded && speed > .45f;

        if (moving)
            _stridePhase = Mathf.Wrap(_stridePhase + speed * delta * 1.55f, 0f, Mathf.Tau);

        bool leftHit = UpdateTarget(_left!, delta);
        bool rightHit = UpdateTarget(_right!, delta);

        float leftGoal = leftHit
            ? GetFootInfluence(grounded, moving, _stridePhase, leftFoot: true) : SwingInfluence;
        float rightGoal = rightHit
            ? GetFootInfluence(grounded, moving, _stridePhase, leftFoot: false) : SwingInfluence;

        _left!.Solver.Influence = Mathf.MoveToward(_left.Solver.Influence, leftGoal, delta * 4.5f);
        _right!.Solver.Influence = Mathf.MoveToward(_right.Solver.Influence, rightGoal, delta * 4.5f);
    }

    private bool UpdateTarget(FootChain chain, float delta)
    {
        PlayerCharacter owner = _owner!;
        Skeleton3D skeleton = _skeleton!;
        Transform3D footPose = skeleton.GetBoneGlobalPose(chain.FootBone);
        Vector3 footWorld = skeleton.GlobalTransform * footPose.Origin;
        Vector3 rayFrom = footWorld + Vector3.Up * RayStartOffset;
        Vector3 rayTo = footWorld - Vector3.Up * RayLength;

        PhysicsRayQueryParameters3D query =
            PhysicsRayQueryParameters3D.Create(rayFrom, rayTo);
        query.CollisionMask = owner.CollisionMask;
        query.Exclude = new Godot.Collections.Array<Rid> { owner.GetRid() };

        Godot.Collections.Dictionary hit =
            owner.GetWorld3D().DirectSpaceState.IntersectRay(query);
        if (hit.Count == 0)
            return false;

        Vector3 ground = hit["position"].AsVector3();
        Vector3 desiredLocal = skeleton.ToLocal(ground + Vector3.Up * SoleOffset);
        float blend = 1f - Mathf.Exp(-delta * 18f);
        chain.Target.Position = chain.Target.Position.Lerp(desiredLocal, blend);
        return true;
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
}
