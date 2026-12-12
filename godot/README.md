# ECHOES OF THE RIFT — Godot 4.8 .NET port

This is the active engine project on branch `migration/godot-4.8-csharp`. The existing repository is reused; no duplicate repository is created. Unity source and history are preserved at the repository root as the migration reference.

## Toolchain

- **Engine:** Godot 4.8 Stable, .NET / Mono editor build.
- **Main gameplay language:** C# on .NET 10, compiled and type-checked.
- **Engine core:** Godot's native C++ runtime and rendering/physics/navigation servers.
- **Optional native extensions:** C++ GDExtension only for profiler-proven hot paths; no arbitrary native dependency.
- **Pipeline:** existing Blender source and existing FBX models, plus Python for validation/build automation. Original asset-generation scripts are retained but are not executed during migration.
- **Android:** ARM64 debug APK, landscape, mobile renderer, Android 11 target device.

Godot 4.8's official C# Android export is available but currently documented as experimental. The project therefore pins the current stable Mono editor, matching mono export templates and .NET 10, and makes the Android export/import test an explicit early acceptance gate. The C# source is the runtime core; no GDScript-only game implementation is used.

## Preserved original art — no regeneration

The four already-committed hero transformation FBX assets, original Verdant Reach environment LOD0/1/2, separate terrain collision FBX, Blender source scene, generator source and art manifest are copied byte-for-byte from their existing Unity paths into `godot/art/`. Their SHA-256 provenance remains in the manifest. The migration does not invoke Blender, run the asset generator, create replacement models, or generate images.

## Build / verify locally or in CI

    dotnet build EchoesOfTheRift.csproj --configuration Debug
    godot --headless --editor --path . --import --quit
    godot --headless --path . res://scenes/test_runner.tscn

The Android pipeline is `.github/workflows/godot-android.yml`. It downloads checksum-pinned Godot 4.8 Mono and its exact mono export templates, sets up .NET 10, JDK 17 and the Godot 4.8 Android SDK/NDK versions, compiles the C# project, runs the C# logic test scene, exports ARM64 APK, checks APK integrity and uploads/releases the verified artifact.

The workflow uses only standard GitHub-hosted runners and included GitHub Actions allowance. Do not add a card, enable billing or use paid runners. If the free allowance is exhausted, the build remains blocked rather than charging.

## Honest current state

The port now has C# implementations for catalogues, player resources, progression, inventory/crafting, quests, exploration state, save slots, audio buses, third-person movement/camera, combat timing, guard/parry, dodging, abilities/projectiles, transformation switching, enemy/boss behaviour, world interactions, mobile controls, HUD and menu/opening flow. This is a port foundation, not an accepted complete AAA game. Complex weapon movesets, lock-on, full NPC/dialogue and shops, region streaming, all four production regions, unique transformation cinematics, complete production enemy/boss art, final audio, Arabic font QA, and physical-device profiling remain in the migration matrix. A real Godot compile and Android APK export must pass before claiming they work.
