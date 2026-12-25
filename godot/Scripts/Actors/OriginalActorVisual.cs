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
    private Skeleton3D? _faceSkeleton;
    private readonly Dictionary<int, Quaternion> _facialExpressionRestRotations = [];
    private readonly Dictionary<int, Quaternion> _eyelidRestRotations = [];
    private string _activeFacialExpression = "";
    private float _facialExpressionElapsed;
    private float _facialExpressionDuration = .96f;
    private bool _isTalking;
    private float _talkElapsed;
    private float _blinkTimer = 2.8f;
    private float _blinkElapsed;
    private bool _blinkActive;
    private const float AutomaticBlinkDuration = .16f;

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
        CacheFacialRig(root);
        ProcessPriority = 100;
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

    private void CacheFacialRig(Node3D root)
    {
        _faceSkeleton = FindDescendants<Skeleton3D>(root).FirstOrDefault();
        _facialExpressionRestRotations.Clear();
        _eyelidRestRotations.Clear();
        _activeFacialExpression = "";
        _isTalking = false;
        _talkElapsed = 0f;
        _blinkTimer = 2.8f + GD.Randf() * 1.8f;
        _blinkElapsed = 0f;
        _blinkActive = false;

        if (_faceSkeleton is null)
            return;

        foreach (string name in new[] { "Brow_L", "Brow_R", "Jaw" })
        {
            int index = _faceSkeleton.FindBone(name);
            if (index >= 0)
                _facialExpressionRestRotations[index] =
                    _faceSkeleton.GetBonePoseRotation(index);
        }

        foreach (string name in new[] { "Eyelid_L", "Eyelid_R" })
        {
            int index = _faceSkeleton.FindBone(name);
            if (index >= 0)
                _eyelidRestRotations[index] = _faceSkeleton.GetBonePoseRotation(index);
        }
    }

    /// <summary>
    /// Keeps mouth performance independent from the body AnimationPlayer. This
    /// lets daily Talk routines and quest dialogue move the jaw while locomotion
    /// and hand gestures continue playing on their original clips.
    /// </summary>
    public void SetTalking(bool talking)
    {
        _isTalking = talking;
        if (!talking)
            _talkElapsed = 0f;
    }

    /// <summary>Apply a short procedural brow/jaw reaction over the active body clip.</summary>
    public bool SetFacialExpression(string expression, float duration = .96f)
    {
        if (!IsSupportedFacialExpression(expression))
            return false;
        if (_faceSkeleton is null ||
            !GodotObject.IsInstanceValid(_faceSkeleton) ||
            _facialExpressionRestRotations.Count != 3)
            return false;

        _activeFacialExpression = expression;
        _facialExpressionElapsed = 0f;
        _facialExpressionDuration = Math.Clamp(duration, .25f, 2.4f);
        UpdateFacialPerformance(0f);
        return true;
    }

    public void ClearFacialExpression()
    {
        _activeFacialExpression = "";
        _facialExpressionElapsed = 0f;
        if (_faceSkeleton is null || !GodotObject.IsInstanceValid(_faceSkeleton))
            return;

        foreach ((int bone, Quaternion rest) in _facialExpressionRestRotations)
            _faceSkeleton.SetBonePoseRotation(bone, rest);
    }

    public string ActiveFacialExpression => _activeFacialExpression;
    public bool IsTalking => _isTalking;

    public override void _Process(double delta)
    {
        UpdateFacialPerformance((float)Math.Max(0d, delta));
    }

    private void UpdateFacialPerformance(float delta)
    {
        Skeleton3D? skeleton = _faceSkeleton;
        if (skeleton is null || !GodotObject.IsInstanceValid(skeleton) ||
            !skeleton.IsInsideTree() || delta < 0f)
            return;

        UpdateAutomaticBlink(skeleton, delta);

        if (_isTalking)
            _talkElapsed += delta;

        string expression = _activeFacialExpression;
        bool anger = expression.Equals("Facial_Anger", StringComparison.OrdinalIgnoreCase);
        bool surprise = expression.Equals("Facial_Surprise", StringComparison.OrdinalIgnoreCase);
        bool happy = expression.Equals("Facial_Happy", StringComparison.OrdinalIgnoreCase);
        bool sad = expression.Equals("Facial_Sad", StringComparison.OrdinalIgnoreCase);
        bool fear = expression.Equals("Facial_Fear", StringComparison.OrdinalIgnoreCase);
        bool concern = expression.Equals("Facial_Concern", StringComparison.OrdinalIgnoreCase);
        float expressionWeight = 0f;
        if (!string.IsNullOrEmpty(_activeFacialExpression))
        {
            _facialExpressionElapsed += delta;
            float fadeIn = Mathf.Clamp(_facialExpressionElapsed / .12f, 0f, 1f);
            float fadeOut = Mathf.Clamp(
                (_facialExpressionDuration - _facialExpressionElapsed) / .20f, 0f, 1f);
            float fade = Math.Min(fadeIn, fadeOut);
            expressionWeight = fade * fade * (3f - 2f * fade);
        }

        if (_facialExpressionRestRotations.Count == 3)
        {
            foreach ((int boneIndex, Quaternion rest) in _facialExpressionRestRotations)
            {
                string name = skeleton.GetBoneName(boneIndex).ToString();
                Quaternion offset;
                if (name.StartsWith("Brow_", StringComparison.OrdinalIgnoreCase))
                {
                    bool left = name.EndsWith("_L", StringComparison.OrdinalIgnoreCase);
                    offset = anger
                        ? new Quaternion(Vector3.Forward, left ? .15f : -.15f) *
                          new Quaternion(Vector3.Right, .035f)
                        : happy
                            ? new Quaternion(Vector3.Forward, left ? -.045f : .045f) *
                              new Quaternion(Vector3.Right, -.055f)
                            : sad
                                ? new Quaternion(Vector3.Forward, left ? -.12f : .12f) *
                                  new Quaternion(Vector3.Right, .075f)
                                : fear
                                    ? new Quaternion(Vector3.Right, -.19f) *
                                      new Quaternion(Vector3.Forward, left ? .06f : -.06f)
                                    : concern
                                        ? new Quaternion(Vector3.Forward, left ? .075f : -.075f) *
                                          new Quaternion(Vector3.Right, .055f)
                                        : new Quaternion(Vector3.Right, surprise ? -.14f : 0f);
                }
                else
                {
                    float reaction = anger ? .035f
                        : surprise ? .15f
                        : happy ? .055f
                        : sad ? .022f
                        : fear ? .125f
                        : concern ? .065f
                        : 0f;
                    offset = new Quaternion(Vector3.Right, reaction);
                }

                Quaternion applied = rest.Slerp(rest * offset, expressionWeight);
                // Speech is deliberately layered after the emotional pose blend.
                // Talk remains visible even when no transient emotion is active.
                if (name.Equals("Jaw", StringComparison.OrdinalIgnoreCase) && _isTalking)
                {
                    float speech = (.5f + .5f * MathF.Sin(_talkElapsed * 13.2f)) * .105f;
                    applied *= new Quaternion(Vector3.Right, speech);
                }
                skeleton.SetBonePoseRotation(boneIndex, applied);
            }
        }

        if (!string.IsNullOrEmpty(_activeFacialExpression) &&
            _facialExpressionElapsed >= _facialExpressionDuration)
            ClearFacialExpression();
    }

    private void UpdateAutomaticBlink(Skeleton3D skeleton, float delta)
    {
        if (_eyelidRestRotations.Count != 2 || delta <= 0f)
            return;

        if (!_blinkActive)
        {
            _blinkTimer -= delta;
            if (_blinkTimer > 0f)
                return;
            _blinkActive = true;
            _blinkElapsed = 0f;
        }

        _blinkElapsed += delta;
        float normalized = Mathf.Clamp(
            _blinkElapsed / AutomaticBlinkDuration, 0f, 1f);
        float curve = normalized < .5f
            ? SmoothFaceCurve(normalized * 2f)
            : 1f - SmoothFaceCurve((normalized - .5f) * 2f);
        Quaternion close = new(Vector3.Right, Mathf.DegToRad(26f));
        foreach ((int bone, Quaternion rest) in _eyelidRestRotations)
            skeleton.SetBonePoseRotation(bone, rest.Slerp(rest * close, curve));

        if (normalized >= 1f)
        {
            _blinkActive = false;
            _blinkElapsed = 0f;
            _blinkTimer = 3.4f + GD.Randf() * 2.6f;
            foreach ((int bone, Quaternion rest) in _eyelidRestRotations)
                skeleton.SetBonePoseRotation(bone, rest);
        }
    }

    private static bool IsSupportedFacialExpression(string? value) =>
        !string.IsNullOrWhiteSpace(value) &&
        (value.Equals("Facial_Anger", StringComparison.OrdinalIgnoreCase) ||
         value.Equals("Facial_Surprise", StringComparison.OrdinalIgnoreCase) ||
         value.Equals("Facial_Happy", StringComparison.OrdinalIgnoreCase) ||
         value.Equals("Facial_Sad", StringComparison.OrdinalIgnoreCase) ||
         value.Equals("Facial_Fear", StringComparison.OrdinalIgnoreCase) ||
         value.Equals("Facial_Concern", StringComparison.OrdinalIgnoreCase));

    private static float SmoothFaceCurve(float value)
    {
        float safe = Mathf.Clamp(value, 0f, 1f);
        return safe * safe * (3f - 2f * safe);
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
        _faceSkeleton = null;
        _facialExpressionRestRotations.Clear();
        _eyelidRestRotations.Clear();
        _activeFacialExpression = "";
        _isTalking = false;
        _talkElapsed = 0f;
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
