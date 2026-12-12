# ECHOES OF THE RIFT — Godot 4.8 .NET port

The active engine port lives in `godot/` on branch `migration/godot-4.8-csharp`. The original Unity C# project/source remains intact at the repository root as the migration reference. No duplicate repository is created.

## Engine and language

- **Engine:** Godot 4.8 Stable Mono editor.
- **Gameplay language:** C# / .NET 10. GDScript is not used as the game runtime core.
- **Native layer:** Godot's C++ engine runtime; C++ GDExtension only if profiling proves a hot path requires it.
- **Rendering:** Godot Mobile renderer; landscape Android ARM64.
- **Android target:** Realme X2 Pro / Android 11 reference device; not yet installed/tested.
- **Build:** checksum-pinned official Mono editor and matching Mono export templates, JDK 17, Android SDK platform 36, Build Tools 36.1.0, NDK 29.0.14206865 and CMake 3.22.1.

Godot 4.8 C# Android export is documented as experimental. CI explicitly imports the Godot project, compiles C#, runs a C# test scene, exports ARM64 APK and verifies the archive instead of assuming Android compatibility.

## Original art preservation — no generation

The existing four original skinned hero FBX forms, Verdant Reach environment LOD0/1/2 and its separately authored terrain-collision FBX are copied byte-for-byte into `godot/art/`. The original Blender source scene, generator source and art manifest are preserved beside them. The original Unity source remains untouched.

The checked original art tree currently contains no production enemy/boss/NPC models and no finished environment batches for the other four regions. No generated art or primitive replacement geometry is used to pretend those missing contents exist. The game keeps those encounters/regions gated until original assets are added.

## Current C# systems

The current source foundation includes data-driven catalogues for five regions, six weapon categories, five armour sets, eight techniques, four forms, ten enemy archetypes, five boss records, six original starter skills, quests, thirteen NPC dialogue entries and regional map-location records.

C# services cover player state, progression, inventory/crafting, equipment/upgrades, quests, exploration/discovery, world-persistent flags, audio buses, three save slots and a Unity schema-v1–v8 save import path.

C# gameplay components cover third-person movement/camera, mobile touch controls (joystick, camera, pinch zoom, sprint, lock-on, left-handed mode), timed combat, charged/queued attacks, guard/perfect parry, abilities/projectiles, original-clip animation binding, transformation sequences, enemy/boss AI foundations, interactables, hazards, destructibles, map/journal/inventory/equipment/skills UI and the main menu/opening flow.

This is an in-progress engine migration and source foundation, not an accepted complete AAA game. Full production content, imported-rig animation validation, weapon-specific movesets, populated NPCs, boss/enemy art, all five original worlds, complete audio, final Arabic typography, profiler tuning and phone acceptance are outstanding.

## Build and verify

GitHub Actions workflow: `.github/workflows/godot-android.yml`.

It performs:
1. Python source and original-art integrity validation.
2. Godot Mono editor download with checksum verification.
3. Matching Mono export template download with checksum verification.
4. Android SDK/NDK/JDK setup.
5. .NET restore/build.
6. Headless Godot resource import.
7. C# logic/save smoke tests.
8. Android ARM64 debug export and APK archive/manifest/ABI verification.
9. Artifact upload and a prerelease test APK on success.

Two first CI attempts stopped before C# compilation: the first used an obsolete Android setup action; the second treated the SDK manager's early pipe closure during licence acceptance as an error. The workflow now uses the official SDK manager directly, tolerates that producer pipe closure only, and verifies that all SDK licences are accepted before installing packages. The next run must still prove import, compile, tests and export.

The workflow uses standard GitHub-hosted runners and the included free Actions allowance. It does not use paid runners or add billing. If the free allowance is exhausted, builds remain blocked rather than charged.

## Commands (desktop development only)

    dotnet build EchoesOfTheRift.csproj --configuration Debug
    godot --headless --editor --path . --import --quit
    godot --headless --path . res://scenes/test_runner.tscn

## Device acceptance

No APK is currently claimed as built. A successful CI run must produce and verify the ARM64 debug APK first. The APK must then install and be exercised on the Realme X2 Pro / Android 11; only measured evidence can establish frame rate, memory use, thermals, battery use, stability or touch feel.
