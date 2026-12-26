using Godot;

namespace EchoesOfTheRift.Actors;

/// <summary>
/// Runtime adapter for the Blender-authored rigged FBX scenes.
/// It owns the imported skeleton/mesh/AnimationPlayer and resolves clip names
/// without assuming Godot's import library prefix.
/// </summary>
public partial class OriginalActorVisual : Node3D
{
    public static int TeardownRootFreeAttempts { get; private set; }
    public static int TeardownRootsAlreadyQueued { get; private set; }
    public static int TeardownRootsStillValidAfterFree { get; private set; }
    public static int TeardownAnimationPlayersStillValidAfterFree { get; private set; }
    public static int TeardownBoneAttachmentsObserved { get; private set; }
    public static int TeardownBoneAttachmentsUnbound { get; private set; }
    public static int TeardownBoneAttachmentsStillValidAfterFree { get; private set; }
    public static int TeardownImportedNodesFreed { get; private set; }
    public static int TeardownImportedNodesStillValidAfterFree { get; private set; }

    public static void ResetTeardownDiagnostics()
    {
        TeardownRootFreeAttempts = 0;
        TeardownRootsAlreadyQueued = 0;
        TeardownRootsStillValidAfterFree = 0;
        TeardownAnimationPlayersStillValidAfterFree = 0;
        TeardownBoneAttachmentsObserved = 0;
        TeardownBoneAttachmentsUnbound = 0;
        TeardownBoneAttachmentsStillValidAfterFree = 0;
        TeardownImportedNodesFreed = 0;
        TeardownImportedNodesStillValidAfterFree = 0;
    }

    private readonly Dictionary<string, StringName> _clips =
        new(StringComparer.OrdinalIgnoreCase);
    private AnimationPlayer? _animationPlayer;
    private Node3D? _importedRoot;
    private MeshInstance3D[] _meshes = [];
    private Skeleton3D? _facialSkeleton;
    private int _jawBoneIndex = -1;
    private Quaternion _jawRestRotation = Quaternion.Identity;
    private bool _talking;
    private double _talkClock;

    public string SourceScenePath { get; private set; } = "";
    public string CurrentClip { get; private set; } = "";
    public bool IsLoaded => _importedRoot is not null &&
        GodotObject.IsInstanceValid(_importedRoot);
    public int MeshCount => _meshes.Length;
    public int SkinCount => _meshes.Count(mesh => mesh.Skin is not null);
    public int AnimationCount => _clips.Count;
    public AnimationPlayer? AnimationPlayer => _animationPlayer;
    public MeshInstance3D? PrimaryMesh => _meshes.FirstOrDefault();

    private static readonly string[] RequiredFacialBones =
    [
        "Jaw", "Eye_L", "Eye_R", "Brow_L", "Brow_R", "Eyelid_L", "Eyelid_R"
    ];

    private static readonly string[] RequiredFacialClips =
    [
        "Facial_Blink", "Facial_Anger", "Facial_Concerned", "Facial_Surprise"
    ];

    public bool HasCompleteFacialRig =>
        _importedRoot is not null &&
        FindDescendants<Skeleton3D>(_importedRoot).Any(skeleton =>
            RequiredFacialBones.All(bone => skeleton.FindBone(bone) >= 0));

    public bool HasCompleteFacialAnimationSet =>
        RequiredFacialClips.All(HasClip);

    public bool HasCompleteFacialPresentation =>
        IsLoaded && HasCompleteFacialRig && HasCompleteFacialAnimationSet;

    public bool LoadOriginalScene(string path, float uniformScale = 1f)
    {
        if (IsLoaded)
            throw new InvalidOperationException("An OriginalActorVisual cannot load two models.");

        if (string.IsNullOrWhiteSpace(path) ||
            !ResourceLoader.Exists(path, "PackedScene"))
        {
            GD.PushError("[EOTR][ACTOR] Original actor scene is missing: " + path);
            return false;
        }

        PackedScene? packed = ResourceLoader.Load<PackedScene>(path);
        Node? instance = null;
        try
        {
            instance = packed?.Instantiate();
        }
        finally
        {
            // Keep only the instantiated rig tree; release the temporary managed
            // PackedScene wrapper immediately so repeated NPC/hero loads do not
            // accumulate one wrapper per character until the editor/runtime GC.
            packed?.Dispose();
        }
        if (instance is not Node3D root)
        {
            instance?.QueueFree();
            GD.PushError("[EOTR][ACTOR] Original actor scene must have a Node3D root: " + path);
            return false;
        }

        root.Name = "ImportedOriginalRig";
        root.Scale = Vector3.One * Math.Clamp(uniformScale, .05f, 5f);
        AddChild(root);
        _importedRoot = root;
        SourceScenePath = path;

        _meshes = FindDescendants<MeshInstance3D>(root)
            .Where(mesh => mesh.Mesh is not null)
            .ToArray();
        _animationPlayer = FindDescendants<AnimationPlayer>(root).FirstOrDefault();
        _clips.Clear();

        if (_animationPlayer is not null)
        {
            foreach (StringName importedName in _animationPlayer.GetAnimationList())
            {
                string canonical = CanonicalClipName(importedName.ToString());
                if (!_clips.ContainsKey(canonical))
                    _clips.Add(canonical, importedName);
            }
        }

        _facialSkeleton = FindDescendants<Skeleton3D>(root)
            .FirstOrDefault(skeleton => skeleton.FindBone("Jaw") >= 0);
        _jawBoneIndex = _facialSkeleton?.FindBone("Jaw") ?? -1;
        if (_facialSkeleton is not null && _jawBoneIndex >= 0)
            _jawRestRotation = _facialSkeleton.GetBonePoseRotation(_jawBoneIndex);
        _talking = false;
        _talkClock = 0;

        bool hasSkinnedGeometry = _meshes.Any(mesh => mesh.Skin is not null);
        if (_meshes.Length == 0 || !hasSkinnedGeometry || _animationPlayer is null ||
            _clips.Count == 0)
        {
            GD.PushError("[EOTR][ACTOR] Original actor failed runtime model validation: " +
                $"path={path}; meshes={_meshes.Length}; skinned={hasSkinnedGeometry}; " +
                $"animationPlayers={(_animationPlayer is null ? 0 : 1)}; clips={_clips.Count}.");
            root.QueueFree();
            _importedRoot = null;
            _animationPlayer = null;
            _meshes = [];
            _clips.Clear();
            return false;
        }

        GD.Print($"[EOTR][ACTOR] Loaded {path}: meshes={_meshes.Length}, " +
            $"skinned={SkinCount}, clips={_clips.Count}.");
        Play("Idle");
        return true;
    }

    public void SetAlwaysProcess(bool always)
    {
        ProcessMode = always ? ProcessModeEnum.Always : ProcessModeEnum.Inherit;
        if (_importedRoot is not null && GodotObject.IsInstanceValid(_importedRoot))
            _importedRoot.ProcessMode = always ? ProcessModeEnum.Always : ProcessModeEnum.Inherit;
        if (_animationPlayer is not null && GodotObject.IsInstanceValid(_animationPlayer))
            _animationPlayer.ProcessMode = always ? ProcessModeEnum.Always : ProcessModeEnum.Inherit;
    }

    public bool HasClip(string canonicalName) =>
        _clips.ContainsKey(canonicalName);

    public bool HasAnimatedBoneTrack(string canonicalClipName, string boneName)
    {
        if (_animationPlayer is null ||
            !_clips.TryGetValue(canonicalClipName, out StringName? importedName) ||
            importedName is null)
            return false;

        Animation? animation = _animationPlayer.GetAnimation(importedName);
        if (animation is null)
            return false;
        for (int track = 0; track < animation.GetTrackCount(); track++)
        {
            if (animation.TrackGetKeyCount(track) <= 0)
                continue;

            string[] pathSegments = animation.TrackGetPath(track)
                .ToString()
                .Split(':', StringSplitOptions.RemoveEmptyEntries);

            foreach (string rawSegment in pathSegments)
            {
                string segment = rawSegment.Trim();
                int slash = segment.LastIndexOf('/');
                int pipe = segment.LastIndexOf('|');
                int separator = Math.Max(slash, pipe);
                string leaf = separator >= 0 ? segment[(separator + 1)..] : segment;
                if (string.Equals(leaf, boneName, StringComparison.OrdinalIgnoreCase))
                    return true;
            }
        }

        return false;
    }

    public bool Play(string canonicalName, bool restart = false, float speed = 1f)
    {
        if (_animationPlayer is null ||
            !_clips.TryGetValue(canonicalName, out var importedName))
            return false;

        if (!restart && string.Equals(CurrentClip, canonicalName, StringComparison.OrdinalIgnoreCase) &&
            _animationPlayer.IsPlaying())
            return true;

        _animationPlayer.Play(importedName, customSpeed: speed);
        CurrentClip = canonicalName;
        return true;
    }

    public void SetTalking(bool talking)
    {
        if (_talking == talking)
            return;
        _talking = talking;
        if (!talking)
            RestoreJawPose();
    }

    public override void _Process(double delta)
    {
        if (!_talking || _facialSkeleton is null ||
            !GodotObject.IsInstanceValid(_facialSkeleton) ||
            _jawBoneIndex < 0 || !IsLoaded)
            return;

        _talkClock += Math.Max(0d, delta);
        float syllable = .5f + .5f * Mathf.Sin((float)_talkClock * 11.5f);
        float angle = Mathf.DegToRad(1.8f + syllable * 4.2f);
        Quaternion articulation = new(Vector3.Right, angle);
        _facialSkeleton.SetBonePoseRotation(_jawBoneIndex, _jawRestRotation * articulation);
    }

    private void RestoreJawPose()
    {
        if (_facialSkeleton is not null &&
            GodotObject.IsInstanceValid(_facialSkeleton) &&
            _jawBoneIndex >= 0)
            _facialSkeleton.SetBonePoseRotation(_jawBoneIndex, _jawRestRotation);
    }

    public void Stop()
    {
        if (_animationPlayer is not null &&
            GodotObject.IsInstanceValid(_animationPlayer))
        {
            _animationPlayer.Stop();
            _animationPlayer.ClearQueue();
        }
        CurrentClip = "";
    }

    /// <summary>
    /// Releases node-path caches and managed references before an imported actor
    /// leaves the SceneTree. Shared AnimationLibrary resources are not mutated.
    /// </summary>
    public void ReleaseForSceneTeardown()
    {
        _talking = false;
        RestoreJawPose();
        Node3D? importedRoot = _importedRoot;
        AnimationPlayer[] animationPlayers = importedRoot is not null &&
            GodotObject.IsInstanceValid(importedRoot)
            ? FindDescendants<AnimationPlayer>(importedRoot).ToArray()
            : _animationPlayer is not null && GodotObject.IsInstanceValid(_animationPlayer)
                ? new[] { _animationPlayer }
                : Array.Empty<AnimationPlayer>();

        // Imported FBX rigs can contain BoneAttachment3D nodes which subscribe to
        // Skeleton3D.skeleton_updated. Explicitly unbind every attachment while the
        // imported hierarchy is still inside the SceneTree. Letting NOTIFICATION_EXIT_TREE
        // discover an external skeleton after detachment can lose the relative NodePath,
        // leaving the attachment/skeleton signal pair alive after the scene is freed.
        if (importedRoot is not null && GodotObject.IsInstanceValid(importedRoot) &&
            importedRoot.IsInsideTree())
        {
            BoneAttachment3D[] attachments =
                FindDescendants<BoneAttachment3D>(importedRoot).ToArray();
            foreach (BoneAttachment3D attachment in attachments)
            {
                if (!GodotObject.IsInstanceValid(attachment) || !attachment.IsInsideTree())
                    continue;

                TeardownBoneAttachmentsObserved++;

                // BoneAttachment3D.set_bone_idx() calls _check_bind() again.
                // If BoneName remains populated, setting BoneIdx=-1 immediately
                // resolves that old name and reconnects skeleton_updated. Clear
                // the name first so the setter has no bone to rediscover, which
                // lets _check_unbind() disconnect the original skeleton signal.
                attachment.BoneName = "";
                attachment.BoneIdx = -1;
                if (attachment.UseExternalSkeleton)
                    attachment.UseExternalSkeleton = false;
                attachment.ExternalSkeleton = new NodePath();

                if (attachment.BoneIdx < 0 && string.IsNullOrEmpty(attachment.BoneName))
                    TeardownBoneAttachmentsUnbound++;
            }

            // Some FBX hair/accessory BoneAttachment subtrees are referenced by
            // importer-generated skeleton callbacks. Release the attachments
            // explicitly while their parents and target Skeleton3D nodes are
            // still alive, after disconnecting each signal. Their attached hair,
            // cloth and decorative mesh descendants are freed with the attachment.
            foreach (BoneAttachment3D attachment in attachments)
            {
                if (!GodotObject.IsInstanceValid(attachment))
                    continue;

                Node? attachmentParent = attachment.GetParent();
                if (attachmentParent is not null)
                    attachmentParent.RemoveChild(attachment);
                attachment.Free();
                if (GodotObject.IsInstanceValid(attachment))
                    TeardownBoneAttachmentsStillValidAfterFree++;
            }
        }

        // Free every AnimationPlayer explicitly before releasing its imported
        // hierarchy. FBX rigs may have nested players; stopping only the first
        // player is insufficient when separate players retain animation caches.
        foreach (AnimationPlayer player in animationPlayers)
        {
            if (!GodotObject.IsInstanceValid(player))
                continue;

            player.Stop();
            player.ClearQueue();
            player.ClearCaches();
            Node? animationParent = player.GetParent();
            if (animationParent is not null)
                animationParent.RemoveChild(player);
            player.Free();

            if (GodotObject.IsInstanceValid(player))
                TeardownAnimationPlayersStillValidAfterFree++;
        }

        // Explicitly destroy the imported hierarchy from leaves to root. The
        // FBX importer can create scene-owned rig, mesh and skeleton nodes that
        // retain independent owner references. Removing each node from its parent
        // before Free makes every lifetime boundary synchronous and measurable,
        // instead of relying on a bulk root destructor to release the entire rig.
        if (importedRoot is not null && GodotObject.IsInstanceValid(importedRoot))
        {
            if (importedRoot.IsQueuedForDeletion())
            {
                TeardownRootsAlreadyQueued++;
            }
            else
            {
                Node[] importedNodes = FindDescendants<Node>(importedRoot)
                    .Reverse()
                    .ToArray();
                foreach (Node node in importedNodes)
                {
                    if (!GodotObject.IsInstanceValid(node))
                        continue;

                    bool isRoot = node.GetInstanceId() == importedRoot.GetInstanceId();
                    if (isRoot)
                        TeardownRootFreeAttempts++;

                    Node? parent = node.GetParent();
                    if (parent is not null)
                        parent.RemoveChild(node);
                    node.Free();

                    if (GodotObject.IsInstanceValid(node))
                    {
                        TeardownImportedNodesStillValidAfterFree++;
                        if (isRoot)
                            TeardownRootsStillValidAfterFree++;
                    }
                    else
                    {
                        TeardownImportedNodesFreed++;
                    }
                }
            }
        }

        _clips.Clear();
        _meshes = [];
        _animationPlayer = null;
        _importedRoot = null;
        _facialSkeleton = null;
        _jawBoneIndex = -1;
        _talking = false;
        _talkClock = 0;
        CurrentClip = "";
        SourceScenePath = "";
    }

    public override void _ExitTree()
    {
        ReleaseForSceneTeardown();
    }

    private static string CanonicalClipName(string source)
    {
        string result = source;
        int pipe = result.LastIndexOf('|');
        if (pipe >= 0 && pipe + 1 < result.Length)
            result = result[(pipe + 1)..];

        int slash = result.LastIndexOf('/');
        if (slash >= 0 && slash + 1 < result.Length)
            result = result[(slash + 1)..];

        int colon = result.LastIndexOf(':');
        if (colon >= 0 && colon + 1 < result.Length)
            result = result[(colon + 1)..];

        return result.Trim();
    }

    private static IEnumerable<T> FindDescendants<T>(Node root) where T : Node
    {
        if (root is T match)
            yield return match;

        foreach (Node child in root.GetChildren())
        {
            foreach (T nested in FindDescendants<T>(child))
                yield return nested;
        }
    }
}
