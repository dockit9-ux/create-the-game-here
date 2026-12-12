# Godot 4.8 C# migration build history

| Date | Branch | Change | Validation evidence | APK/device |
|---|---|---|---|---|
| 2026-12-12 | migration/godot-4.8-csharp | Created from existing Unity source head; Godot 4.8 Mono/.NET 10 project, C# runtime services/actors/UI, Android ARM64 preset and standard GitHub Actions workflow. Existing hero/region FBX assets and Blender sources are copied unchanged. | Waiting for first Godot Mono import, dotnet compile and C# test run. | No APK built or device-tested yet. |

A successful C# compile does not equal Android export. An exported APK does not equal device acceptance until installed and exercised on the reference phone.
