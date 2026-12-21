using Godot;

namespace EchoesOfTheRift.Systems;

/// <summary>
/// Optional Android sensor bridge for device acceptance. It reads Android's
/// battery broadcast and PowerManager thermal status through Godot's built-in
/// AndroidRuntime and JavaClassWrapper singletons. Unsupported sensors return
/// explicit sentinel values; no readings are estimated or simulated.
/// </summary>
public partial class AndroidDeviceTelemetry : Node
{
    private GodotObject? _runtime;
    private GodotObject? _javaClassWrapper;
    private GodotObject? _context;
    private GodotObject? _powerManager;
    private GodotObject? _batteryFilter;
    private GodotObject? _intentClass;
    private int _sdkInt;
    private bool _available;
    private string _lastError = "";

    public override void _Ready()
    {
        if (OS.GetName() != "Android")
            return;

        _runtime = Engine.GetSingleton("AndroidRuntime");
        _javaClassWrapper = Engine.GetSingleton("JavaClassWrapper");
        if (_runtime is null || _javaClassWrapper is null)
        {
            _lastError = "AndroidRuntime or JavaClassWrapper singleton is unavailable.";
            return;
        }

        try
        {
            _context = _runtime.Call("getApplicationContext").AsGodotObject();
            if (_context is null)
                _context = _runtime.Call("getActivity").AsGodotObject();
            if (_context is null)
            {
                _lastError = "Android application context is unavailable.";
                return;
            }

            GodotObject? versionClass = WrapJavaClass("android.os.Build$VERSION");
            _sdkInt = versionClass?.Get("SDK_INT").AsInt32() ?? 0;
            _powerManager = _context.Call("getSystemService", "power").AsGodotObject();

            _intentClass = WrapJavaClass("android.content.Intent");
            GodotObject? intentFilterClass = WrapJavaClass("android.content.IntentFilter");
            if (_intentClass is null || intentFilterClass is null)
            {
                _lastError = "Android Intent classes could not be wrapped.";
                return;
            }

            Variant actionValue = _intentClass.Get("ACTION_BATTERY_CHANGED");
            _batteryFilter = intentFilterClass
                .Call("IntentFilter", actionValue).AsGodotObject();
            _available = _batteryFilter is not null;

            CaptureJavaException();
        }
        catch (Exception exception)
        {
            _lastError = exception.Message;
            _available = false;
        }
    }

    public Godot.Collections.Dictionary GetSnapshot()
    {
        var snapshot = new Godot.Collections.Dictionary
        {
            ["device_model"] = OS.GetModelName(),
            ["platform"] = OS.GetName(),
            ["sdk_int"] = _sdkInt,
            ["battery_percent"] = -1.0,
            ["battery_temp_c"] = -1.0,
            ["battery_voltage_mv"] = -1,
            ["battery_status"] = -1,
            ["is_charging"] = false,
            ["thermal_status"] = -1,
            ["thermal_status_label"] = "unavailable",
            ["android_api_error"] = _lastError
        };

        if (!_available || _context is null || _batteryFilter is null)
            return snapshot;

        try
        {
            GodotObject? batteryIntent = _context
                .Call("registerReceiver", default(Variant), _batteryFilter)
                .AsGodotObject();

            if (batteryIntent is not null)
            {
                int level = GetIntExtra(batteryIntent, "level", -1);
                int scale = GetIntExtra(batteryIntent, "scale", -1);
                if (level >= 0 && scale > 0)
                    snapshot["battery_percent"] = 100.0 * level / scale;

                int temperatureTenths = GetIntExtra(batteryIntent, "temperature", -1);
                if (temperatureTenths >= 0)
                    snapshot["battery_temp_c"] = temperatureTenths / 10.0;

                snapshot["battery_voltage_mv"] = GetIntExtra(batteryIntent, "voltage", -1);
                int status = GetIntExtra(batteryIntent, "status", -1);
                int plugged = GetIntExtra(batteryIntent, "plugged", 0);
                snapshot["battery_status"] = status;
                snapshot["is_charging"] = status == 2 || status == 5 || plugged != 0;
            }

            if (_sdkInt >= 29 && _powerManager is not null)
            {
                int thermalStatus = _powerManager.Call("getCurrentThermalStatus").AsInt32();
                snapshot["thermal_status"] = thermalStatus;
                snapshot["thermal_status_label"] = GetThermalStatusLabel(thermalStatus);
            }

            CaptureJavaException();
        }
        catch (Exception exception)
        {
            _lastError = exception.Message;
        }

        snapshot["android_api_error"] = _lastError;
        return snapshot;
    }

    public static string GetThermalStatusLabel(int status) => status switch
    {
        0 => "none",
        1 => "light",
        2 => "moderate",
        3 => "severe",
        4 => "critical",
        5 => "emergency",
        6 => "shutdown",
        _ => "unavailable"
    };

    private GodotObject? WrapJavaClass(string className)
    {
        if (_javaClassWrapper is null)
            return null;
        return _javaClassWrapper.Call("wrap", className).AsGodotObject();
    }

    private static int GetIntExtra(GodotObject intent, string name, int fallback) =>
        intent.Call("getIntExtra", name, fallback).AsInt32();

    private void CaptureJavaException()
    {
        if (_javaClassWrapper is null)
            return;
        Variant javaException = _javaClassWrapper.Call("get_exception");
        if (javaException.VariantType != Variant.Type.Nil)
            _lastError = javaException.ToString();
    }
}
