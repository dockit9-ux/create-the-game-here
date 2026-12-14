# Godot 4.8 .NET / Android toolchain

## Pinned stable release

- Godot Engine: **4.8 Stable**, released 2026-12-10.
- Distribution: official **Mono / .NET editor** and matching **mono export templates**.
- Game code: C# / .NET 10.
- .NET SDK: 10.0.x, x64.
- Android build: ARM64 APK, landscape, immersive, Godot Mobile renderer.
- JDK: OpenJDK 17.
- Android SDK: Platform 36, Build Tools 36.1.0, platform-tools, latest command-line tools.
- Android NDK: 29.0.14206865.
- CMake: 3.22.1.
- Device reference: Realme X2 Pro, Android 11; this does not mean the phone has already been tested.

Godot 4.8 requires .NET 10 or later for C# projects. C# Android export is available but officially marked experimental. This migration intentionally uses C# as the gameplay/runtime language, rather than relying on GDScript alone. The engine is native C++; C++ GDExtension is reserved for measured performance bottlenecks.

## Pinned release assets

- Mono editor archive: `Godot_v4.8-stable_mono_linux_x86_64.zip`
  - SHA-256: `f470bda737ca82c46049b8a94886f56242652b3d65e3dae40606a34a53d60324`
- Mono export templates: `Godot_v4.8-stable_mono_export_templates.tpz`
  - SHA-256: `f2c760514f465d963bd50a213e3f13c8eac1dd225cd2ed1985f854e80ff79cfd`
- .NET project SDK: `Godot.NET.Sdk/4.8.0`
- Project target framework: `net10.0`

The CI worker validates both official Godot release checksums and installs templates under `~/.local/share/godot/export_templates/4.8.stable.mono`.

## C# / Android considerations

The standard Godot executable does not compile C#. This project uses the official .NET/Mono editor. The .NET SDK is required for compilation; Android exports additionally require the official Android toolchain configured in the CI runner. Android export is experimental in Godot 4.8, so the workflow explicitly compiles C#, imports the project, runs tests, exports an APK and checks the resulting archive rather than assuming compatibility.

The initial debug APK uses the official prebuilt mono Android export template, targeting .NET 10 and ARM64. Release signing is not part of the debug-test pipeline; no keystore or signing secret is committed.

## Asset pipeline — preserve and import, do not regenerate

The following original files are copied byte-for-byte from the existing Unity repository into `godot/art/`:

- Four skinned hero transformation FBX files.
- Verdant Reach environment LOD0, LOD1 and LOD2 FBX files.
- Separate Verdant Reach terrain-collision FBX.
- Original Blender `.blend` source, Python generator source and art manifest.

Godot 4.8 imports existing FBX using the built-in ufbx importer. The existing Blender files are preserved as source; no Blender generation step is invoked during engine migration. Existing Unity source remains untouched in the parent repository tree.

## Mobile architecture and performance tools

- Godot Mobile renderer for the Android GPU path.
- C# gameplay systems with data-driven combat and progression.
- `CharacterBody3D` movement, `SpringArm3D` camera collision.
- `NavigationAgent3D` for region navigation when a baked `NavigationRegion3D` is present.
- `AnimationTree` / AnimationPlayer integration for imported animation clips as migration expands.
- `MultiMeshInstance3D` for repeated vegetation/props when existing art scenes require instancing.
- ResourceLoader / threaded resource loading and scene streaming for region memory management.
- Godot Profiler/Monitors and Android frame-time, memory and thermal measurements.
- C++ GDExtension only when profiling identifies a performance-critical path that warrants native code.

60 FPS is a measured target (16.67 ms frame budget), not a promise based on settings.

## Official references

- Godot 4.8 official release: https://github.com/godotengine/godot/releases/tag/4.8-stable
- Godot 4.8 C# / .NET requirements: https://docs.godotengine.org/en/4.8/tutorials/scripting/c_sharp/c_sharp_basics.html
- Godot 4.8 Android export requirements and current SDK/NDK versions: https://docs.godotengine.org/en/4.8/tutorials/export/exporting_for_android.html
- Godot C# Android support status: https://docs.godotengine.org/en/4.8/tutorials/scripting/c_sharp/index.html
- Godot 4.8 Gradle Android build: https://docs.godotengine.org/en/4.8/tutorials/export/android_gradle_build.html
- Godot FBX/glTF scene import: https://docs.godotengine.org/en/4.8/tutorials/assets_pipeline/importing_3d_scenes/index.html
- Godot GDExtension documentation: https://docs.godotengine.org/en/4.8/tutorials/scripting/gdextension/index.html
