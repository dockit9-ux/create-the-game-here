using Godot;

namespace EchoesOfTheRift.Actors;

/// <summary>
/// Runtime two-bone foot IK for the original Blender hero skeleton.
/// Foot goals are sampled from the animated ankle positions and projected onto
/// world geometry. The modifier blends out while airborne so jump/fall clips remain authored.
/// </summary>
public partial class HeroInverseKinematics : Node
{
    private const uint WorldCollisionMask = 1;
    private const float RayStartHeight = .32f;
    private const float RayLength = 1.35f;
    private const float FootClearance = .085f;
    private const float KneeForwardOffset = .42f;
    private const float InfluenceResponse = 8f;

    private Node3D? _modelRoot;
    private Skeleton3D? _skeleton;
    private CharacterBody3D? _body;
    private FootChain? _left;
    private FootChain? _right;

    private sealed class FootChain(
        string side,
        int footBone,
        int kneeBone,
        TwoBoneIK3D modifier,
        Node3D target,
        Node3D pole,
        RayCast3D ray)
    {
        public string Side { get; } = side;
        public int FootBone { get; } = footBone;
        public int KneeBone { get; } = kneeBone;
        public TwoBoneIK3D Modifier { get; } = modifier;
        public Node3D Target { get; } = target;
        public Node3D Pole { get; } = pole;
        public RayCast3D Ray { get; } = ray;
    }

    public bool HasLeftFootIk => _left is not null &&
        GodotObject.IsInstanceValid(_left.Modifier);
    public bool HasRightFootIk => _right is not null &&
        GodotObject.IsInstanceValid(_right.Modifier);
    public bool HasBothFootIk => HasLeftFootIk && HasRightFootIk;

    public static bool HasRequiredFootChains(IEnumerable<string> boneNames)
    {
        ArgumentNullException.ThrowIfNull(boneNames);
        var names = new HashSet<string>(boneNames, StringComparer.Ordinal);
        return RequiredBones.All(names.Contains);
    }

    private static readonly string[] RequiredBones =
    [
        "LeftUpperLeg", "LeftLowerLeg", "LeftFoot",
        "RightUpperLeg", "RightLowerLeg", "RightFoot"
    ];

    public void Bind(Node3D modelRoot, CharacterBody3D? body)
    {
        ArgumentNullException.ThrowIfNull(modelRoot);
        _modelRoot = modelRoot;
        _body = body;
        _skeleton = FindSkeleton(modelRoot);

        if (_skeleton is null)
        {
            GD.PushWarning($"[EOTR][IK] Hero '{modelRoot.Name}' has no imported Skeleton3D.");
            return;
        }

        string[] boneNames = Enumerable.Range(0, _skeleton.GetBoneCount())
            .Select(index => _skeleton.GetBoneName(index).ToString())
            .ToArray();
        if (!HasRequiredFootChains(boneNames))
        {
            GD.PushWarning(
                $"[EOTR][IK] Hero '{modelRoot.Name}' is missing the authored left/right leg chain.");
            return;
        }

        _left = CreateFootChain("Left", "LeftUpperLeg", "LeftLowerLeg", "LeftFoot");
        _right = CreateFootChain("Right", "RightUpperLeg", "RightLowerLeg", "RightFoot");
        SetProcess(HasBothFootIk);

        GD.Print(
            $"[EOTR][IK] TwoBoneIK3D bound to '{modelRoot.Name}': " +
            $"left={HasLeftFootIk}, right={HasRightFootIk}, " +
            $"worldMask={WorldCollisionMask}.");
    }

    private FootChain? CreateFootChain(
        string side,
        string rootBoneName,
        string middleBoneName,
        string endBoneName)
    {
        if (_skeleton is null || _modelRoot is null)
            return null;

        int rootBone = _skeleton.FindBone(rootBoneName);
        int middleBone = _skeleton.FindBone(middleBoneName);
        int endBone = _skeleton.FindBone(endBoneName);
        if (rootBone < 0 || middleBone < 0 || endBone < 0 ||
            _skeleton.GetBoneParent(middleBone) != rootBone ||
            _skeleton.GetBoneParent(endBone) != middleBone)
        {
            GD.PushWarning($"[EOTR][IK] Invalid {side.ToLowerInvariant()} leg hierarchy.");
            return null;
        }

        var target = new Node3D { Name = side + "FootIkTarget" };
        var pole = new Node3D { Name = side + "KneeIkPole" };
        _modelRoot.AddChild(target);
        _modelRoot.AddChild(pole);

        var ray = new RayCast3D
        {
            Name = side + "FootGroundProbe",
            CollisionMask = WorldCollisionMask,
            TargetPosition = Vector3.Down * RayLength,
            Enabled = true,
            ExcludeParent = true
        };
        if (_body is not null && GodotObject.IsInstanceValid(_body))
            ray.AddException(_body);
        _modelRoot.AddChild(ray);

        var modifier = new TwoBoneIK3D
        {
            Name = side + "LegTwoBoneIK",
            Influence = 0f,
            Active = true
        };
        modifier.SetSettingCount(1);
        modifier.SetRootBoneName(0, rootBoneName);
        modifier.SetMiddleBoneName(0, middleBoneName);
        modifier.SetEndBoneName(0, endBoneName);
        modifier.SetTargetNode(0, _skeleton.GetPathTo(target));
        modifier.SetPoleNode(0, _skeleton.GetPathTo(pole));
        _skeleton.AddChild(modifier);

        var chain = new FootChain(side, endBone, middleBone, modifier, target, pole, ray);
        UpdateFootGoal(chain);
        return chain;
    }

    public override void _Process(double delta)
    {
        if (_body is null || !GodotObject.IsInstanceValid(_body) ||
            _skeleton is null || !GodotObject.IsInstanceValid(_skeleton))
            return;

        float targetInfluence = _body.IsOnFloor() ? 1f : 0f;
        float step = Math.Max(0f, (float)delta) * InfluenceResponse;
        UpdateChain(_left, targetInfluence, step);
        UpdateChain(_right, targetInfluence, step);
    }

    private void UpdateChain(FootChain? chain, float targetInfluence, float step)
    {
        if (chain is null || !GodotObject.IsInstanceValid(chain.Modifier))
            return;

        chain.Modifier.Influence = Mathf.MoveToward(
            chain.Modifier.Influence, targetInfluence, step);
        UpdateFootGoal(chain);
    }

    private void UpdateFootGoal(FootChain chain)
    {
        if (_modelRoot is null || _skeleton is null ||
            !GodotObject.IsInstanceValid(_modelRoot) ||
            !GodotObject.IsInstanceValid(_skeleton))
            return;

        Transform3D skeletonTransform = _skeleton.GlobalTransform;
        Vector3 animatedFoot = (
            skeletonTransform * _skeleton.GetBoneGlobalPose(chain.FootBone)).Origin;
        Vector3 animatedKnee = (
            skeletonTransform * _skeleton.GetBoneGlobalPose(chain.KneeBone)).Origin;

        chain.Ray.GlobalPosition = animatedFoot + Vector3.Up * RayStartHeight;
        chain.Ray.GlobalRotation = Vector3.Zero;
        chain.Ray.ForceRaycastUpdate();

        if (chain.Ray.IsColliding())
        {
            Vector3 normal = chain.Ray.GetCollisionNormal().Normalized();
            chain.Target.GlobalPosition =
                chain.Ray.GetCollisionPoint() + normal * FootClearance;
        }
        else
        {
            chain.Target.GlobalPosition = animatedFoot;
        }

        Vector3 forward = -_modelRoot.GlobalBasis.Z.Normalized();
        chain.Pole.GlobalPosition = animatedKnee + forward * KneeForwardOffset;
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
