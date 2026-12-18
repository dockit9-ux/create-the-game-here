using Godot;
using EchoesOfTheRift.Core;
using EchoesOfTheRift.Systems;
using EchoesOfTheRift.World;

namespace EchoesOfTheRift.UI;

/// <summary>
/// Opt-in runtime diagnostics. Reads engine monitors at a low frequency instead
/// of scanning the scene tree every frame; it never claims target-device results.
/// </summary>
public partial class PerformanceDiagnosticsOverlay : Control
{
    private const int SampleCapacity = 90;
    private readonly double[] _frameSamples = new double[SampleCapacity];
    private int _sampleIndex;
    private int _sampleCount;
    private double _sampleSum;
    private double _refreshClock;

    private Button _toggle = null!;
    private PanelContainer _panel = null!;
    private Label _metrics = null!;

    public bool IsDiagnosticsPanelOpen => _panel is not null && GodotObject.IsInstanceValid(_panel) && _panel.Visible;

    public override void _Ready()
    {
        MouseFilter = MouseFilterEnum.Ignore;
        ProcessMode = ProcessModeEnum.Always;
        BuildInterface();
    }

    private void BuildInterface()
    {
        _toggle = new Button
        {
            Text = LocaleService.Instance.IsRtl ? "الأداء" : "PERF",
            FocusMode = FocusModeEnum.None,
            CustomMinimumSize = new Vector2(100, 38),
            MouseFilter = MouseFilterEnum.Stop
        };
        _toggle.SetAnchorsPreset(LayoutPreset.TopRight);
        _toggle.OffsetLeft = -116;
        _toggle.OffsetTop = 18;
        _toggle.OffsetRight = -16;
        _toggle.OffsetBottom = 56;
        _toggle.Pressed += TogglePanel;
        AddChild(_toggle);

        _panel = new PanelContainer
        {
            Visible = false,
            CustomMinimumSize = new Vector2(360, 300),
            MouseFilter = MouseFilterEnum.Stop
        };
        _panel.SetAnchorsPreset(LayoutPreset.TopRight);
        _panel.OffsetLeft = -346;
        _panel.OffsetTop = 62;
        _panel.OffsetRight = -16;
        _panel.OffsetBottom = 362;
        var style = new StyleBoxFlat
        {
            BgColor = new Color(.015f, .025f, .055f, .94f),
            BorderColor = new Color(.22f, .42f, .62f, .9f)
        };
        style.SetBorderWidthAll(1);
        style.SetCornerRadiusAll(8);
        style.ContentMarginLeft = 12;
        style.ContentMarginRight = 12;
        style.ContentMarginTop = 10;
        style.ContentMarginBottom = 10;
        _panel.AddThemeStyleboxOverride("panel", style);
        AddChild(_panel);

        var column = new VBoxContainer();
        column.AddThemeConstantOverride("separation", 6);
        _panel.AddChild(column);

        var title = new Label
        {
            Text = LocaleService.Instance.IsRtl ? "قياس الأداء المباشر" : "LIVE PERFORMANCE",
            HorizontalAlignment = HorizontalAlignment.Center
        };
        title.AddThemeFontSizeOverride("font_size", 17);
        column.AddChild(title);

        _metrics = new Label
        {
            Text = LocaleService.Instance.IsRtl ? "يتم جمع القياسات..." : "Collecting metrics...",
            AutowrapMode = TextServer.AutowrapMode.Word,
            SizeFlagsVertical = SizeFlags.ExpandFill
        };
        _metrics.AddThemeFontSizeOverride("font_size", 13);
        column.AddChild(_metrics);

        var note = new Label
        {
            Text = LocaleService.Instance.IsRtl
                ? "مؤشرات تشغيلية، وليست اختبار قبول للهاتف."
                : "Runtime metrics; not device acceptance results.",
            AutowrapMode = TextServer.AutowrapMode.Word
        };
        note.AddThemeFontSizeOverride("font_size", 10);
        note.AddThemeColorOverride("font_color", new Color(.65f,.72f,.82f));
        column.AddChild(note);
    }

    private void TogglePanel() => _panel.Visible = !_panel.Visible;

    public override void _Process(double delta)
    {
        if (delta > 0 && double.IsFinite(delta))
        {
            if (_sampleCount == SampleCapacity)
                _sampleSum -= _frameSamples[_sampleIndex];
            else
                _sampleCount++;

            _frameSamples[_sampleIndex] = delta;
            _sampleSum += delta;
            _sampleIndex = (_sampleIndex + 1) % SampleCapacity;
        }

        if (!IsDiagnosticsPanelOpen) return;
        _refreshClock += delta;
        if (_refreshClock < .5) return;
        _refreshClock = 0;
        RefreshMetrics();
    }

    private void RefreshMetrics()
    {
        double averageFrameSeconds = _sampleCount > 0 ? _sampleSum / _sampleCount : 0;
        double fps = averageFrameSeconds > 0 ? 1.0 / averageFrameSeconds : Engine.GetFramesPerSecond();
        double processMs = Performance.GetMonitor(Performance.Monitor.TimeProcess) * 1000.0;
        double physicsMs = Performance.GetMonitor(Performance.Monitor.TimePhysicsProcess) * 1000.0;
        double memoryBytes = Math.Max(0, Performance.GetMonitor(Performance.Monitor.MemoryStatic));
        double videoBytes = Math.Max(0, Performance.GetMonitor(Performance.Monitor.RenderVideoMemUsed));
        double drawCalls = Performance.GetMonitor(Performance.Monitor.RenderTotalDrawCallsInFrame);
        double physicsObjects = Performance.GetMonitor(Performance.Monitor.Physics3DActiveObjects);
        double pipelineCanvas = Performance.GetMonitor(Performance.Monitor.PipelineCompilationsCanvas);
        double pipelineMesh = Performance.GetMonitor(Performance.Monitor.PipelineCompilationsMesh);
        double pipelineSurface = Performance.GetMonitor(Performance.Monitor.PipelineCompilationsSurface);
        double pipelineDraw = Performance.GetMonitor(Performance.Monitor.PipelineCompilationsDraw);
        double pipelineSpecialization = Performance.GetMonitor(Performance.Monitor.PipelineCompilationsSpecialization);

        bool english = LocaleService.Instance.CurrentLocale == "en";
        string currentRegion = GameState.Instance.CurrentRegion;
        int enemies = GetTree().GetNodeCountInGroup("enemies");
        int bosses = GetTree().GetNodeCountInGroup("bosses");
        int poolActive = RuntimeObjectPool.Instance?.ActiveCount ?? 0;
        int poolRetained = RuntimeObjectPool.Instance?.RetainedCount ?? 0;
        RegionActorStreamingManager? streamer = GetTree()
            .GetNodesInGroup("region_actor_streamers")
            .OfType<RegionActorStreamingManager>()
            .FirstOrDefault(manager => GodotObject.IsInstanceValid(manager));
        int actorsTracked = streamer?.LastTrackedActorCount ?? 0;
        int actorsVisible = streamer?.LastVisibleActorCount ?? 0;
        int actorsSimulated = streamer?.LastSimulatedActorCount ?? 0;
        int soundVoices = AudioManager.Instance?.ActiveSoundVoices ?? 0;
        int dialogueVoices = AudioManager.Instance?.ActiveDialogueVoices ?? 0;
        int audioUnderruns = (AudioManager.Instance?.MusicUnderruns ?? 0) +
            (AudioManager.Instance?.AmbienceUnderruns ?? 0) +
            (AudioManager.Instance?.SfxUnderruns ?? 0) +
            (AudioManager.Instance?.DialogueUnderruns ?? 0);
        bool hitStopActive = CombatHitStopController.Instance?.IsActive ?? false;
        float managedMemoryMb = GC.GetTotalMemory(false) / (1024f * 1024f);
        string qualityPreset = GameState.Instance.QualityPreset;
        int targetFps = GameState.Instance.TargetFrameRate;
        float dynamicResolution = MobilePerformanceProfile.Instance?.DynamicResolutionScale ??
            GameState.Instance.RenderScale;
        float missedFrameRatio = MobilePerformanceProfile.Instance?.MissedFrameRatio ?? 0f;

        _metrics.Text = english
            ? $"FPS: {fps:0.0}  |  Frame: {averageFrameSeconds * 1000:0.00} ms\n" +
              $"CPU process: {processMs:0.00} ms  |  Physics: {physicsMs:0.00} ms\n" +
              $"Draw calls: {drawCalls:0}  |  3D bodies: {physicsObjects:0}\n" +
              $"Pipelines C/M/S/D: {pipelineCanvas:0}/{pipelineMesh:0}/{pipelineSurface:0}/{pipelineDraw:0}\n" +
              $"Pipeline specialization: {pipelineSpecialization:0}\n" +
              $"Static memory: {ToMegabytes(memoryBytes)}  |  Video memory: {ToMegabytes(videoBytes)}\n" +
              $"Enemies: {enemies}  |  Bosses: {bosses}\n" +
              $"Actors tracked/visible/simulated: {actorsTracked}/{actorsVisible}/{actorsSimulated}\n" +
              $"Audio voices SFX/Dialog: {soundVoices}/{dialogueVoices}  |  underruns: {audioUnderruns}\n" +
              $"Hit-stop: {(hitStopActive ? "ACTIVE" : "off")}  |  GC: {managedMemoryMb:0.0} MB\n" +
              $"Quality: {qualityPreset}  |  Target FPS: {targetFps}\n" +
              $"Dynamic 3D scale: {dynamicResolution:0.00}  |  missed frames: {missedFrameRatio:P0}\n" +
              $"Pool active: {poolActive}  |  retained: {poolRetained}\n" +
              $"Region: {currentRegion}"
            : $"الإطارات: {fps:0.0}  |  زمن الإطار: {averageFrameSeconds * 1000:0.00} ms\n" +
              $"المعالج: {processMs:0.00} ms  |  الفيزياء: {physicsMs:0.00} ms\n" +
              $"استدعاءات الرسم: {drawCalls:0}  |  أجسام فيزيائية: {physicsObjects:0}\n" +
              $"Pipelines C/M/S/D: {pipelineCanvas:0}/{pipelineMesh:0}/{pipelineSurface:0}/{pipelineDraw:0}\n" +
              $"تحسين خطوط الرسم: {pipelineSpecialization:0}\n" +
              $"الذاكرة: {ToMegabytes(memoryBytes)}  |  ذاكرة الفيديو: {ToMegabytes(videoBytes)}\n" +
              $"الأعداء: {enemies}  |  الزعماء: {bosses}\n" +
              $"الكائنات المتتبعة/المرئية/النشطة: {actorsTracked}/{actorsVisible}/{actorsSimulated}\n" +
              $"قنوات الصوت مؤثرات/حوار: {soundVoices}/{dialogueVoices}  |  انقطاعات: {audioUnderruns}\n" +
              $"Hit-stop: {(hitStopActive ? "نشط" : "متوقف")}  |  GC: {managedMemoryMb:0.0} MB\n" +
              $"الجودة: {qualityPreset}  |  FPS المستهدف: {targetFps}\n" +
              $"دقة العرض الديناميكية: {dynamicResolution:0.00}  |  الإطارات المتأخرة: {missedFrameRatio:P0}\n" +
              $"Pool active: {poolActive}  |  retained: {poolRetained}\n" +
              $"المنطقة: {currentRegion}";
    }

    private static string ToMegabytes(double bytes) =>
        $"{bytes / (1024.0 * 1024.0):0.0} MB";
}
