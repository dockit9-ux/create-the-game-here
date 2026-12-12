# Godot 4.8 C# migration build history

| Date | Branch / commit | Change | CI evidence | APK/device |
|---|---|---|---|---|
| 2026-12-12 | migration/godot-4.8-csharp / d9525b3 | Created the separate Godot 4.8 Mono project, first C# gameplay/service foundation, Android ARM64 export preset and original art copy. | First workflow stopped before source compile because an obsolete Android setup action requested a removed SDK `tools` package. | No APK. |
| 2026-12-12 | migration/godot-4.8-csharp / c920f29 | Replaced Android setup with direct sdkmanager package installation; added combat/movement, mobile input, catalogues, save-import foundation and original asset contracts. | Second workflow stopped at SDK licence acceptance because the shell treated the `yes` producer's early pipe close as a failure. | No APK. |
| 2026-12-12 | migration/godot-4.8-csharp / ca0dcf7 | Fixed SDK licence handling and expanded C# UI, inventory/equipment/skills, map/journal, touch zoom, runtime quality profile and save slot selection. | SDK install, official Godot Mono checksum, template download, Android path configuration and Python original-asset validation all passed. First actual .NET compile then found one missing closing class brace in WorldBuilder.cs. | No APK; Godot import/test/export not reached. |
| 2026-12-12 | pending next patch | Add WorldBuilder's final class brace and Systems namespace import; fix projectile collision/faction behavior. | Awaiting next CI run. | No APK; device not tested. |

A successful C# compile does not equal successful Godot import. An exported APK does not equal device acceptance until installed and exercised on the Realme X2 Pro / Android 11 reference phone.
