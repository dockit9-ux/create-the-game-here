using System.Globalization;
using Godot;
using EchoesOfTheRift.Core;

namespace EchoesOfTheRift.Systems;

/// <summary>
/// Records on-device Android acceptance data to app-private user:// CSV.
/// It records sensor values supplied by Android and labels unavailable values;
/// it never simulates Realme hardware readings on desktop or CI.
/// </summary>
public partial class DeviceAcceptanceRecorder : Node
{
    private const double SampleIntervalSeconds = 5.0;
    private Node? _telemetry;
    private FileAccess? _file;
    private double _sampleClock;
    private ulong _startTicks;

    public string SessionLogPath { get; private set; } = "unavailable";
    public bool IsRecording => _file is not null;

    public override void _Ready()
    {
        if (OS.GetName() != "Android")
            return;

        _telemetry = GetNodeOrNull<Node>("/root/AndroidDeviceTelemetry");
        string session = Time.GetUnixTimeFromSystem().ToString(CultureInfo.InvariantCulture);
        SessionLogPath = $"user://device_acceptance_{session}.csv";
        _file = FileAccess.Open(SessionLogPath, FileAccess.ModeFlags.Write);
        if (_file is null)
        {
            GD.PushWarning("[EOTR][DEVICE] Could not create the device acceptance CSV.");
            SessionLogPath = "unavailable";
            return;
        }

        _startTicks = Time.GetTicksMsec();
        _file.StoreLine(
            "utc,elapsed_seconds,device_model,region,fps,process_ms,physics_ms," +
            "static_memory_mb,video_memory_mb,draw_calls,physics_bodies," +
            "battery_percent,battery_temp_c,battery_voltage_mv,is_charging," +
            "thermal_status,thermal_status_label");
        _file.Flush();
        GD.Print($"[EOTR][DEVICE] Real Android acceptance logging started: {SessionLogPath}");
    }

    public override void _Process(double delta)
    {
        if (_file is null || _telemetry is null || !double.IsFinite(delta) || delta <= 0)
            return;

        _sampleClock += delta;
        if (_sampleClock < SampleIntervalSeconds)
            return;
        _sampleClock = 0;

        Godot.Collections.Dictionary snapshot = new();
        Variant snapshotValue = _telemetry.Call("get_snapshot");
        if (snapshotValue.VariantType == Variant.Type.Dictionary)
            snapshot = snapshotValue.AsGodotDictionary();

        double elapsed = (Time.GetTicksMsec() - _startTicks) / 1000.0;
        double processMs = Performance.GetMonitor(Performance.Monitor.TimeProcess) * 1000.0;
        double physicsMs = Performance.GetMonitor(Performance.Monitor.TimePhysicsProcess) * 1000.0;
        double memoryMb = Performance.GetMonitor(Performance.Monitor.MemoryStatic) / (1024.0 * 1024.0);
        double videoMemoryMb = Performance.GetMonitor(Performance.Monitor.RenderVideoMemUsed) / (1024.0 * 1024.0);
        double drawCalls = Performance.GetMonitor(Performance.Monitor.RenderTotalDrawCallsInFrame);
        double physicsBodies = Performance.GetMonitor(Performance.Monitor.Physics3DActiveObjects);

        string model = Read(snapshot, "device_model", OS.GetModelName());
        string battery = Read(snapshot, "battery_percent", "-1");
        string batteryTemperature = Read(snapshot, "battery_temp_c", "-1");
        string batteryVoltage = Read(snapshot, "battery_voltage_mv", "-1");
        string charging = Read(snapshot, "is_charging", "false");
        string thermal = Read(snapshot, "thermal_status", "-1");
        string thermalLabel = Read(snapshot, "thermal_status_label", "unavailable");
        string region = GameState.Instance is not null &&
            GodotObject.IsInstanceValid(GameState.Instance)
                ? GameState.Instance.CurrentRegion
                : "unknown";

        string[] values =
        [
            Escape(DateTime.UtcNow.ToString("O", CultureInfo.InvariantCulture)),
            elapsed.ToString("0.0", CultureInfo.InvariantCulture),
            Escape(model),
            Escape(region),
            Engine.GetFramesPerSecond().ToString(CultureInfo.InvariantCulture),
            processMs.ToString("0.000", CultureInfo.InvariantCulture),
            physicsMs.ToString("0.000", CultureInfo.InvariantCulture),
            memoryMb.ToString("0.0", CultureInfo.InvariantCulture),
            videoMemoryMb.ToString("0.0", CultureInfo.InvariantCulture),
            drawCalls.ToString("0", CultureInfo.InvariantCulture),
            physicsBodies.ToString("0", CultureInfo.InvariantCulture),
            battery,
            batteryTemperature,
            batteryVoltage,
            charging,
            thermal,
            Escape(thermalLabel)
        ];

        _file.StoreLine(string.Join(",", values));
        _file.Flush();
    }

    private static string Read(Godot.Collections.Dictionary data, string key, string fallback)
    {
        if (!data.ContainsKey(key))
            return fallback;
        Variant value = data[key];
        return value.ToString();
    }

    private static string Escape(string value) =>
        "\"" + (value ?? "").Replace("\"", "\"\"", StringComparison.Ordinal) + "\"";

    public override void _ExitTree()
    {
        _file?.Flush();
        _file?.Dispose();
        _file = null;
    }
}
