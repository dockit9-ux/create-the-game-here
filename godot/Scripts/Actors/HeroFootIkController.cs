using Godot;

namespace EchoesOfTheRift.Actors;

/// <summary>
/// Terrain-aware two-bone foot IK for the preserved hero skeleton.
/// The modifier runs after AnimationMixer playback; ray targets are sampled on
/// the physics tick so foot placement follows Jolt collision geometry.
/// </summary>
public partial class HeroFootIkController : Node3D
{
    [Export] public uint GroundCollisionMask { get; set; } = 1;
    [Export] public float FootHeight { get; set; } = .13f;
    [Export] public float RayStartHeight { get; set; } = .32f;
    [Export] public float RayDepth { get; set; } = .72f;
    [Export] public float MaximumStepHeight { get; set; } = .58f;
    [Export] public float MinimumGroundNormalDot { get; set; } = .48f;
    [Export] public float MaximumInfluence { get; set; } = .82f;
    [Export] public float BlendSpeed { get; set; } = 15f;

    private CharacterBody3D? _body;
    private Skeleton3D? _skeleton;
    private Marker3D? _leftTarget;
    private Marker3D? _rightTarget;
    private TwoBoneIK3D? _leftIk;
    private TwoBoneIK3D? _rightIk;
    private int _leftFootBone = -1;
    private int _rightFootBone = -1;

    public bool IsBound => _skeleton is not null &&
        GodotObject.IsInstanceValid(_skeleton) &&
        _leftIk is not null && _rightIk is not null;

    public static bool HasRequiredLegBones(Skeleton3D skeleton)
    {
        ArgumentNullException.ThrowIfNull(skeleton);
        IEnumerable<string> names = Enumerable.Range(0, skeleton.GetBoneCount())
            .Select(index => skeleton.GetBoneName(index).ToString());
        return HasRequiredLegBones(names);
    }

    public static bool HasRequiredLegBones(IEnumerable<string> boneNames)
    {
        ArgumentNullException.ThrowIfNull(boneNames);
        var available = new HashSet<string>(boneNames, StringComparer.Ordinal);
        string[] required =
        [
            "LeftUpperLeg", "LeftLowerLeg", "LeftFoot",
            "RightUpperLeg", "RightLowerLeg", "RightFoot"
        ];
        return required.All(available.Contains);
    }

    public bool BindModel(Node3D model, CharacterBody3D body)
    {
        ArgumentNullException.ThrowIfNull(model);
        ArgumentNullException.ThrowIfNull(body);
        Unbind();

        Skeleton3D? skeleton = FindSkeleton(model);
        if (skeleton is null || !HasRequiredLegBones(skeleton))
        {
            GD.PushWarning("[EOTR][IK] Hero model has no compatible two-leg skeleton; keeping authored animation without foot IK.");
            return false;
        }

        _body = body;
        _skeleton = skeleton;
        _leftFootBone = skeleton.FindBone("LeftFoot");
        _rightFootBone = skeleton.FindBone("RightFoot");

        var targets = new Node3D { Name = "FootIKTargets" };
        skeleton.AddChild(targets);

        _leftTarget = CreateTarget(targets, "LeftFootTarget", skeleton, _leftFootBone);
        _rightTarget = CreateTarget(targets, "RightFootTarget", skeleton, _rightFootBone);

        _leftIk = CreateLegModifier(
            skeleton, "LeftLegTwoBoneIK",
            "LeftUpperLeg", "LeftLowerLeg", "LeftFoot",
            "../FootIKTargets/LeftFootTarget");
        _rightIk = CreateLegModifier(
            skeleton, "RightLegTwoBoneIK",
            "RightUpperLeg", "RightLowerLeg", "RightFoot",
            "../FootIKTargets/RightFootTarget");

        SetPhysicsProcess(true);
        GD.Print("[EOTR][IK] Terrain foot IK bound: left and right two-bone chains.");
        return true;
    }

    private static Skeleton3D? FindSkeleton(Node node)
    {
        if (node is Skeleton3D skeleton)
            return skeleton;

        foreach (Node child in node.GetChildren())
        {
            Skeleton3D? found = FindSkeleton(child);
            if (found is not null)
                return found;
        }

        return null;
    }

    private static Marker3D CreateTarget(
        Node3D parent, string name, Skeleton3D skeleton, int footBone)
    {
        var marker = new Marker3D { Name = name };
        marker.Position = skeleton.GetBoneGlobalPose(footBone).Origin;
        parent.AddChild(marker);
        return marker;
    }

    private static TwoBoneIK3D CreateLegModifier(
        Skeleton3D skeleton,
        string name,
        string rootBone,
        string middleBone,
        string endBone,
        string targetPath)
    {
        var modifier = new TwoBoneIK3D
        {
            Name = name,
            SettingCount = 1,
            Influence = 0f,
            MutableBoneAxes = true
        };
        modifier.SetRootBoneName(0, rootBone);
        modifier.SetMiddleBoneName(0, middleBone);
        modifier.SetEndBoneName(0, endBone);
        modifier.SetTargetNode(0, new NodePath(targetPath));
        // The original skeleton bends in the character's forward plane.
        // A side/up pole keeps the knee bend deterministic and avoids a straight-line flip.
        modifier.SetPoleDirectionVector(0, new Vector3(0f, 0f, 1f));
        skeleton.AddChild(modifier);
        return modifier;
    }

    public override void _PhysicsProcess(double delta)
    {
        if (!IsBound || _body is null || !GodotObject.IsInstanceValid(_body) ||
            _skeleton is null || !GodotObject.IsInstanceValid(_skeleton))
            return;

        if (!IsInsideTree() || !_body.IsInsideTree() || !_skeleton.IsInsideTree())
            return;

        World3D? world = GetWorld3D();
        if (world is null)
            return;

        PhysicsDirectSpaceState3D space = world.DirectSpaceState;
        float step = (float)delta;
        bool grounded = _body.IsOnFloor();
        UpdateFoot(space, grounded, step, _leftFootBone, _leftTarget!, _leftIk!);
        UpdateFoot(space, grounded, step, _rightFootBone, _rightTarget!, _rightIk!);
    }

    private void UpdateFoot(
        PhysicsDirectSpaceState3D space,
        bool grounded,
        float delta,
        int footBone,
        Marker3D target,
        TwoBoneIK3D modifier)
    {
        bool valid = false;
        if (grounded && GroundCollisionMask != 0)
        {
            Transform3D footPose = _skeleton!.GlobalTransform *
                _skeleton.GetBoneGlobalPose(footBone);
            Vector3 footWorld = footPose.Origin;
            Vector3 from = footWorld + Vector3.Up * RayStartHeight;
            Vector3 to = footWorld - Vector3.Up * RayDepth;

            var query = PhysicsRayQueryParameters3D.Create(
                from, to, GroundCollisionMask);
            query.CollideWithAreas = false;
            var excluded = new Godot.Collections.Array<Rid>();
            excluded.Add(_body!.GetRid());
            query.Exclude = excluded;

            Godot.Collections.Dictionary hit = space.IntersectRay(query);
            if (hit.Count > 0 && hit.ContainsKey("position") && hit.ContainsKey("normal"))
            {
                Vector3 normal = hit["normal"].AsVector3();
                Vector3 surface = hit["position"].AsVector3();
                float heightDifference = Math.Abs(surface.Y - footWorld.Y);
                if (normal.Dot(Vector3.Up) >= MinimumGroundNormalDot &&
                    heightDifference <= MaximumStepHeight)
                {
                    Vector3 targetWorld = surface + Vector3.Up * FootHeight;
                    Vector3 targetLocal = _skeleton.GlobalTransform.AffineInverse() * targetWorld;
                    float smoothing = 1f - Mathf.Exp(-BlendSpeed * delta);
                    target.Position = target.Position.Lerp(targetLocal, smoothing);
                    valid = true;
                }
            }
        }

        float desiredInfluence = valid ? MaximumInfluence : 0f;
        modifier.Influence = Mathf.MoveToward(
            modifier.Influence, desiredInfluence, BlendSpeed * delta);
    }

    public void Unbind()
    {
        RemoveNode(_leftIk);
        RemoveNode(_rightIk);
        RemoveNode(_leftTarget?.GetParent());
        _leftTarget = null;
        _rightTarget = null;
        _leftIk = null;
        _rightIk = null;
        _skeleton = null;
        _body = null;
        _leftFootBone = -1;
        _rightFootBone = -1;
    }

    private static void RemoveNode(Node? node)
    {
        if (node is null || !GodotObject.IsInstanceValid(node))
            return;
        if (node.IsInsideTree())
            node.QueueFree();
        else
            node.Free();
    }

    public override void _ExitTree()
    {
        Unbind();
    }
}
