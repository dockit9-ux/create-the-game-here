# Realme X2 Pro Android acceptance session

This document defines the actual-device acceptance pass. The telemetry code records only readings returned by the device; desktop CI values are not presented as hardware measurements.

## What the app records

On Android, the optional session recorder writes a CSV file under the app-private `user://` directory every five seconds. It records timestamp, elapsed session time, device model, active region, FPS, frame/process and physics time, static/video memory, draw calls, physics bodies, battery percentage, battery temperature, voltage, charging state, and Android thermal status where the API is available.

Battery temperature is the battery sensor reading in Celsius, not the CPU/SoC temperature or the outside surface temperature. Android thermal status is a platform category (none, light, moderate, severe, critical, emergency, shutdown), not a Celsius reading. On older API levels or devices that do not expose a reading, the CSV records an unavailable sentinel.

## Repeatable test route

1. Use the same display brightness, refresh-rate setting, sound level, network state, and power mode for each run. Record the Android version and available free storage.
2. Start from a cool device, unplugged, with a known starting battery percentage. Launch the game and allow the shaders and region assets to settle.
3. Run the same 30-minute route on each pass: Verdant Reach exploration and combat, Ember Scar combat, Frostveil combat, Drowned Mire water/interior traversal, and Hollow Citadel combat. Do not change the graphics preset during a run.
4. Record a second 30-minute run using the Performance preset and a 60 FPS cap. Compare average/low FPS, process/physics frame time, battery change, battery temperature trend, and thermal status transitions.
5. Repeat with Balanced at 60 FPS. Test 90 and 120 FPS only if the device display exposes those modes and thermal headroom remains.
6. Inspect the CSV after each run. A passing device result requires no sustained thermal status above Moderate, no progressive frame-time collapse, no crash, no missing region/actor assets, and no severe battery drain during the defined route. Review the raw samples rather than relying on one peak reading.

## Acceptance status

**Not yet device-tested.** No Realme X2 Pro readings, session CSV, temperature trend, battery drain result, or full on-device playthrough are claimed by source validation. This procedure becomes evidence only after the APK is installed and the session is performed on the physical phone.
