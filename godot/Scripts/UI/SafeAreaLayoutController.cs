using Godot;

namespace EchoesOfTheRift.UI;

/// <summary>
/// Re-applies physical Android display cutouts/insets whenever the viewport or
/// window changes size and when the app regains focus. This keeps every canvas
/// created by PremiumCanvasUIFactory aligned after rotation, split-screen or
/// system-bar visibility changes without polling every frame.
/// </summary>
public partial class SafeAreaLayoutController : Control
{
    private Control? _target;
    private Viewport? _viewport;
    private Window? _window;
    private int _refreshCount;

    public bool IsConfigured =>
        _target is not null && GodotObject.IsInstanceValid(_target);

    public bool IsMonitoringDisplayChanges =>
        _viewport is not null && GodotObject.IsInstanceValid(_viewport);

    public int RefreshCount => _refreshCount;

    public void Configure(Control safeAreaTarget)
    {
        ArgumentNullException.ThrowIfNull(safeAreaTarget);
        _target = safeAreaTarget;
    }

    public override void _Ready()
    {
        MouseFilter = MouseFilterEnum.Ignore;
        SetAnchorsAndOffsetsPreset(LayoutPreset.FullRect);

        _viewport = GetViewport();
        if (GodotObject.IsInstanceValid(_viewport))
            _viewport.SizeChanged += OnDisplayMetricsChanged;

        _window = GetWindow();
        if (GodotObject.IsInstanceValid(_window) &&
            !ReferenceEquals(_window, _viewport))
            _window.SizeChanged += OnDisplayMetricsChanged;

        RefreshNow();
    }

    private void OnDisplayMetricsChanged() => RefreshNow();

    /// <summary>Public so runtime acceptance can deterministically refresh insets.</summary>
    public void RefreshNow()
    {
        if (_target is null ||
            !GodotObject.IsInstanceValid(_target) ||
            !_target.IsInsideTree())
            return;

        PremiumCanvasUIFactory.ApplySafeArea(_target);
        _refreshCount++;
    }

    public override void _Notification(int what)
    {
        // Godot 4.8: application focus-in, including returning from Android system UI.
        if (what == 2016)
            RefreshNow();
    }

    public override void _ExitTree()
    {
        if (_viewport is not null && GodotObject.IsInstanceValid(_viewport))
            _viewport.SizeChanged -= OnDisplayMetricsChanged;

        if (_window is not null && GodotObject.IsInstanceValid(_window) &&
            !ReferenceEquals(_window, _viewport))
            _window.SizeChanged -= OnDisplayMetricsChanged;

        _target = null;
        _viewport = null;
        _window = null;
    }
}
