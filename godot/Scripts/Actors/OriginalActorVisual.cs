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

        PackedScene? packed = ResourceLoader.Load<PackedScene>(path);
        Node? instance = packed?.Instantiate();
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
    /// Explicitly releases an imported rig when a preview/test host is being torn down.
    /// AnimationPlayer track caches hold NodePath bindings into Skeleton3D and
    /// BoneAttachment3D hierarchies; clear them before freeing the imported root.
    /// </summary>
    public void ReleaseImportedScene()
    {
        if (_animationPlayer is not null && GodotObject.IsInstanceValid(_animationPlayer))
        {
            _animationPlayer.Stop();
            _animationPlayer.ClearCaches();
            _animationPlayer.ProcessMode = ProcessModeEnum.Disabled;
        }

        if (_importedRoot is not null && GodotObject.IsInstanceValid(_importedRoot))
        {
            Node3D importedRoot = _importedRoot;
            Node[] importedNodes = FindDescendants<Node>(importedRoot).Reverse().ToArray();
            int importedNodeCount = importedNodes.Length;
            importedRoot.ProcessMode = ProcessModeEnum.Disabled;

            // Some imported FBX rig nodes retain separate Skeleton3D and
            // BoneAttachment3D instances after the PackedScene root is removed.
            // Release every captured descendant leaf-first while its parent
            // hierarchy is still valid, then destroy the root last.
            foreach (Node importedNode in importedNodes)
            {
                if (!GodotObject.IsInstanceValid(importedNode) ||
                    ReferenceEquals(importedNode, importedRoot))
                    continue;

                importedNode.ProcessMode = ProcessModeEnum.Disabled;
                importedNode.Free();
            }

            if (GodotObject.IsInstanceValid(importedRoot))
                importedRoot.Free();

            Node[] survivingNodeList = importedNodes
                .Where(GodotObject.IsInstanceValid)
                .ToArray();
            int survivingNodes = survivingNodeList.Length;
            string survivors = string.Join(", ", survivingNodeList.Select(node =>
                $"{node.GetType().Name}:{node.Name}"));
            GD.Print($"[EOTR][RIG_RELEASE] {SourceScenePath}: " +
                $"nodes={importedNodeCount}, surviving={survivingNodes}, " +
                $"rootValid={GodotObject.IsInstanceValid(importedRoot)}, " +
                $"survivors=[{survivors}].");
        }

        _importedRoot = null;
        _animationPlayer = null;
        _meshes = [];
        _clips.Clear();
        SourceScenePath = "";
        CurrentClip = "";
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
