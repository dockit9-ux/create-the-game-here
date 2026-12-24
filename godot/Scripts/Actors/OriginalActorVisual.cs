using Godot;

namespace EchoesOfTheRift.Actors;

/// <summary>
/// Runtime adapter for the Blender-authored rigged FBX scenes.
/// It owns the imported skeleton/mesh/AnimationPlayer and resolves clip names
/// without assuming Godot's import library prefix.
/// </summary>
public partial class OriginalActorVisual : Node3D
{
    private readonly Dictionary<string, StringName> _clips =
        new(StringComparer.OrdinalIgnoreCase);
    private AnimationPlayer? _animationPlayer;
    private Node3D? _importedRoot;
    private MeshInstance3D[] _meshes = [];
    private bool _animationTargetsReleased;

    public string SourceScenePath { get; private set; } = "";
    public string CurrentClip { get; private set; } = "";
    public bool IsLoaded => _importedRoot is not null &&
        GodotObject.IsInstanceValid(_importedRoot);
    public int MeshCount => _meshes.Length;
    public int SkinCount => _meshes.Count(mesh => mesh.Skin is not null);
    public int AnimationCount => _clips.Count;
    public AnimationPlayer? AnimationPlayer => _animationPlayer;
    public MeshInstance3D? PrimaryMesh => _meshes.FirstOrDefault();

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

        // Actor FBXs are streamed in and out with regional populations. A deep
        // import cache retains every animation, skin, mesh, material and texture
        // after the visual subtree is released; keep the PackedScene local to this
        // actor lifetime so ReleaseOriginalScene can relinquish the imported graph.
        PackedScene? packed = ResourceLoader.Load<PackedScene>(
            path, "PackedScene", ResourceLoader.CacheMode.IgnoreDeep);
        Node? instance = packed?.Instantiate();
        if (instance is not Node3D root)
        {
            instance?.QueueFree();
            GD.PushError("[EOTR][ACTOR] Original actor scene must have a Node3D root: " + path);
            return false;
        }

        _animationTargetsReleased = false;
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

    public void Stop()
    {
        _animationPlayer?.Stop();
        CurrentClip = "";
    }

    /// <summary>
    /// Release AnimationMixer's cached bone, mesh and property targets before
    /// this imported rig leaves its owning scene. This is deliberately separate
    /// from Stop(): normal combat/animation transitions retain warm track caches.
    /// </summary>
    public void ReleaseAnimationTargets()
    {
        // Stop playback before the owning imported scene is removed. Do not call
        // AnimationPlayer.ClearCaches here: Godot owns those cached BoneAttachment
        // and Skeleton targets and releases them with the AnimationPlayer itself.
        // Mutating the cache while the Skeleton is still alive was leaving detached
        // BoneAttachment3D nodes behind in the native SceneTree on FBX teardown.
        if (_animationTargetsReleased)
        {
            CurrentClip = "";
            return;
        }

        _animationTargetsReleased = true;
        if (_animationPlayer is not null &&
            GodotObject.IsInstanceValid(_animationPlayer))
        {
            _animationPlayer.Stop();
            _animationPlayer.ClearQueue();
        }

        CurrentClip = "";
    }

    /// <summary>
    /// Release the imported FBX instance as one owned subtree. Do not detach or
    /// manually free Skeleton3D/BoneAttachment3D descendants: their Skin,
    /// AnimationLibrary and mesh ownership belongs to the imported root and
    /// Godot's deferred node lifecycle. Clearing the adapter's references here
    /// also prevents a streamed-out actor from retaining 33+ imported resources
    /// through its cached mesh/player arrays.
    /// </summary>
    public void ReleaseOriginalScene(bool immediate = false)
    {
        ReleaseAnimationTargets();

        Node3D? importedRoot = _importedRoot;
        if (importedRoot is not null &&
            GodotObject.IsInstanceValid(importedRoot) &&
            !importedRoot.IsQueuedForDeletion())
        {
            if (importedRoot.GetParent() == this)
            {
                if (immediate)
                {
                    // The caller explicitly owns this imported visual subtree and
                    // has already stopped/cleared its AnimationMixer. Detach first,
                    // then free only the topmost imported root: Godot recursively
                    // destroys its Skeleton3D, BoneAttachment3D, skinned meshes and
                    // AnimationPlayer as one hierarchy. No child is freed manually.
                    RemoveChild(importedRoot);
                    importedRoot.Free();
                }
                else
                {
                    importedRoot.QueueFree();
                }
            }
            else
            {
                GD.PushWarning(
                    $"[EOTR][ACTOR_RELEASE] Imported rig root '{importedRoot.Name}' " +
                    "was no longer parented to its owning OriginalActorVisual.");
            }
        }

        _animationPlayer = null;
        _importedRoot = null;
        _meshes = [];
        _clips.Clear();
        CurrentClip = "";
        SourceScenePath = "";
    }

    public override void _ExitTree()
    {
        // The parent scene owns this node and will free its entire subtree.
        // Stop animation targets but do not synchronously free a child while the
        // engine is already unwinding the parent's exit notifications.
        ReleaseAnimationTargets();
        _animationPlayer = null;
        _importedRoot = null;
        _meshes = [];
        _clips.Clear();
        CurrentClip = "";
        SourceScenePath = "";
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
