using Godot;

namespace EchoesOfTheRift.Systems;

/// <summary>
/// Very short, overlapping combat hit-stop for single-player impact feedback.
/// The deadline uses the monotonic real-time clock rather than scaled delta, so
/// the effect always restores the previous Engine.TimeScale even at a low FPS cap.
/// Processing remains enabled while the tree is paused to prevent a stuck scale.
/// </summary>
public partial class CombatHitStopController : Node
{
    public static CombatHitStopController Instance { get; private set; } = null!;

    private bool _active;
    private float _previousTimeScale = 1f;
    private ulong _restoreAtMicroseconds;

    public bool IsActive => _active;
    public ulong RestoreDeadlineMicroseconds => _restoreAtMicroseconds;

    public override void _EnterTree()
    {
        Instance = this;
        ProcessMode = ProcessModeEnum.Always;
    }

    public override void _Process(double _delta)
    {
        if (!_active || Time.GetTicksUsec() < _restoreAtMicroseconds)
            return;

        RestoreTimeScale();
    }

    public bool RequestHitStop(double durationSeconds, float targetTimeScale = .11f)
    {
        if (!IsInsideTree())
            return false;

        double duration = SanitizeDuration(durationSeconds);
        float requestedScale = SanitizeTimeScale(targetTimeScale);
        ulong now = Time.GetTicksUsec();
        ulong requestedDeadline = now + (ulong)Math.Round(duration * 1_000_000.0);

        if (!_active)
        {
            _previousTimeScale = (float)Engine.TimeScale;
            _active = true;
        }

        _restoreAtMicroseconds = Math.Max(_restoreAtMicroseconds, requestedDeadline);
        Engine.TimeScale = Math.Min(_previousTimeScale, requestedScale);
        return true;
    }

    public static double SanitizeDuration(double seconds) =>
        double.IsFinite(seconds) ? Math.Clamp(seconds, .012, .095) : .035;

    public static float SanitizeTimeScale(float scale) =>
        float.IsFinite(scale) ? Mathf.Clamp(scale, .055f, .32f) : .11f;

    private void RestoreTimeScale()
    {
        Engine.TimeScale = _previousTimeScale;
        _active = false;
        _restoreAtMicroseconds = 0;
    }

    public override void _ExitTree()
    {
        if (_active)
            RestoreTimeScale();
        if (Instance == this)
            Instance = null!;
    }
}
