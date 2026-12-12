using Godot;

namespace EchoesOfTheRift.Actors;

/// <summary>
/// Drives the animation clips already embedded in the original FBX hero rigs.
/// No animation or character assets are generated at runtime.
/// </summary>
public partial class HeroAnimationDriver : Node
{
    private AnimationPlayer? _animationPlayer;
    private readonly HashSet<string> _available = new(StringComparer.Ordinal);
    private bool _actionLocked;
    private string _locomotion = "";

    public IReadOnlyCollection<string> AvailableClips => _available;
    public bool HasOriginalAnimationRig => _animationPlayer is not null && _available.Count > 0;

    public void BindOriginalHero(Node3D originalModel)
    {
        if (_animationPlayer is not null && GodotObject.IsInstanceValid(_animationPlayer))
            _animationPlayer.AnimationFinished -= OnAnimationFinished;
        _animationPlayer = FindAnimationPlayer(originalModel);
        _available.Clear();
        _locomotion = "";
        _actionLocked = false;

        if (_animationPlayer is null)
        {
            GD.PushWarning($"Original FBX hero '{originalModel.Name}' has no imported AnimationPlayer.");
            return;
        }

        foreach (StringName name in _animationPlayer.GetAnimationList())
            _available.Add(name.ToString());
        _animationPlayer.AnimationFinished += OnAnimationFinished;
        PlayLocomotionClip("Idle", "idle", "RESET");
        GD.Print($"[EOTR] Original hero rig bound: {_available.Count} animation clips.");
    }

    private void OnAnimationFinished(StringName _animationName)
    {
        _actionLocked = false;
        _locomotion = "";
    }

    private static AnimationPlayer? FindAnimationPlayer(Node root)
    {
        if (root is AnimationPlayer player) return player;
        foreach (Node child in root.GetChildren())
        {
            AnimationPlayer? found = FindAnimationPlayer(child);
            if (found is not null) return found;
        }
        return null;
    }

    public bool PlayAction(params string[] preferredClipNames)
    {
        if (_animationPlayer is null || preferredClipNames.Length == 0) return false;
        string? clip = preferredClipNames.FirstOrDefault(_available.Contains);
        if (clip is null) return false;
        _actionLocked = true;
        _locomotion = "";
        _animationPlayer.Play(clip, customBlend: .08);
        return true;
    }

    public void UpdateLocomotion(bool grounded, float horizontalSpeed, float verticalSpeed)
    {
        if (_animationPlayer is null || _actionLocked) return;
        string desired;
        if (!grounded)
            desired = verticalSpeed > .15f ? "Jump" : "Fall";
        else if (horizontalSpeed > 6.2f)
            desired = "Run";
        else if (horizontalSpeed > .3f)
            desired = "Walk";
        else
            desired = "Idle";

        if (desired == _locomotion) return;
        PlayLocomotionClip(desired);
        _locomotion = desired;
    }

    public void PlayLocomotionClip(params string[] names)
    {
        if (_animationPlayer is null) return;
        string? clip = names.FirstOrDefault(_available.Contains);
        if (clip is null) return;
        _animationPlayer.Play(clip, customBlend: .16);
        _actionLocked = false;
        _locomotion = clip;
    }

    public float GetClipLength(string clipName, float fallbackSeconds = 1f)
    {
        if (_animationPlayer is null || !_available.Contains(clipName)) return fallbackSeconds;
        return (float)Math.Clamp(_animationPlayer.GetAnimation(clipName).Length, .1, 5.0);
    }

    public void ReleaseActionLock()
    {
        _actionLocked = false;
        _locomotion = "";
    }

    public bool HasClip(string clipName) => _available.Contains(clipName);
}
