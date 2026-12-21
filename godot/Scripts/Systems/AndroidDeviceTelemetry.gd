extends Node

## Optional Android sensor bridge. On desktop and unsupported Android versions
## the snapshot returns explicit sentinel values instead of inventing readings.
var _context: Variant
var _power_manager: Variant
var _battery_filter: Variant
var _sdk_int: int = 0
var _available: bool = false
var _last_error: String = ""

func _ready() -> void:
    if OS.get_name() != "Android":
        return
    if not Engine.has_singleton("AndroidRuntime") or not Engine.has_singleton("JavaClassWrapper"):
        _last_error = "AndroidRuntime or JavaClassWrapper is unavailable"
        return

    var runtime = Engine.get_singleton("AndroidRuntime")
    _context = runtime.getApplicationContext()
    if _context == null:
        _context = runtime.getActivity()
    if _context == null:
        _last_error = "Android application context is unavailable"
        return

    var version_class = JavaClassWrapper.wrap("android.os.Build$VERSION")
    _sdk_int = int(version_class.SDK_INT)
    _power_manager = _context.getSystemService("power")

    var intent_class = JavaClassWrapper.wrap("android.content.Intent")
    var intent_filter_class = JavaClassWrapper.wrap("android.content.IntentFilter")
    _battery_filter = intent_filter_class.IntentFilter(intent_class.ACTION_BATTERY_CHANGED)
    _available = _battery_filter != null

    var java_exception = JavaClassWrapper.get_exception()
    if java_exception != null:
        _last_error = str(java_exception)
        _available = false


func get_snapshot() -> Dictionary:
    var snapshot := {
        "device_model": OS.get_model_name(),
        "platform": OS.get_name(),
        "sdk_int": _sdk_int,
        "battery_percent": -1.0,
        "battery_temp_c": -1.0,
        "battery_voltage_mv": -1,
        "battery_status": -1,
        "is_charging": false,
        "thermal_status": -1,
        "thermal_status_label": "unavailable",
        "android_api_error": _last_error
    }

    if not _available or _context == null or _battery_filter == null:
        return snapshot

    var battery_intent = _context.registerReceiver(null, _battery_filter)
    if battery_intent != null:
        var level := int(battery_intent.getIntExtra("level", -1))
        var scale := int(battery_intent.getIntExtra("scale", -1))
        if level >= 0 and scale > 0:
            snapshot["battery_percent"] = 100.0 * float(level) / float(scale)

        var temperature_tenths := int(battery_intent.getIntExtra("temperature", -1))
        if temperature_tenths >= 0:
            snapshot["battery_temp_c"] = float(temperature_tenths) / 10.0

        snapshot["battery_voltage_mv"] = int(battery_intent.getIntExtra("voltage", -1))
        var status := int(battery_intent.getIntExtra("status", -1))
        var plugged := int(battery_intent.getIntExtra("plugged", 0))
        snapshot["battery_status"] = status
        snapshot["is_charging"] = status == 2 or status == 5 or plugged != 0

    if _sdk_int >= 29 and _power_manager != null:
        var thermal := int(_power_manager.getCurrentThermalStatus())
        snapshot["thermal_status"] = thermal
        snapshot["thermal_status_label"] = _thermal_label(thermal)

    var java_exception = JavaClassWrapper.get_exception()
    if java_exception != null:
        snapshot["android_api_error"] = str(java_exception)
    return snapshot


func _thermal_label(status: int) -> String:
    match status:
        0:
            return "none"
        1:
            return "light"
        2:
            return "moderate"
        3:
            return "severe"
        4:
            return "critical"
        5:
            return "emergency"
        6:
            return "shutdown"
        _:
            return "unavailable"
