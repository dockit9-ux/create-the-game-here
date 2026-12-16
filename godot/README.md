# ECHOES OF THE RIFT — Godot 4.8 .NET port

The Godot engine port lives in `godot/`. The original Unity C# project/source remains intact at the repository root as the migration source of truth. Current work is on `feature/full-source-parity-no-apk`, based on the preserved `feature/godot-mobile-rendering-foundation` implementation. Historical draft PR #2 remains on the previous branch and is not merged. No duplicate repository is created.

## Engine and language

- **Engine:** Godot 4.8 Stable Mono editor.
- **Gameplay language:** C# / .NET 10. GDScript is not used as the game runtime core.
- **Native layer:** Godot's C++ engine runtime; C++ GDExtension only after profiling proves a hot path requires native code.
- **3D physics:** Godot 4.8 built-in Jolt Physics, explicitly selected; fixed 60 Hz physics with interpolation enabled. Runtime behavior still requires regression tests.
- **Android rendering:** Godot Mobile renderer (Vulkan path), PBR-capable materials and mobile-compatible fog/post-processing. LightmapGI bakes and ReflectionProbe placement are production tasks to be validated per authored region, not yet claimed as completed.
- **Rendering:** Godot Mobile renderer; landscape Android ARM64.
- **Reference device:** Realme X2 Pro / Android 11; not yet installed or tested.
- **Build toolchain:** checksum-pinned official Mono editor/templates, .NET 10, JDK 17, Android platform 36, Build Tools 36.1.0, NDK 29.0.14206865 and CMake 3.22.1.

Godot 4.8 C# Android export is documented as experimental. The project enables ETC2/ASTC mobile texture import compression. A Visual Studio solution is required by Godot's C# export integration and is checked before import/export. The source-only Blender directory is excluded from Godot resource import through .gdignore, while all files remain tracked byte-for-byte in Git. The build workflow imports the Godot project, compiles the solution, runs C# smoke tests, exports an ARM64 APK and fails on C# export-plugin errors even when the exporter process returns zero. The pipeline is an acceptance gate, not proof of device compatibility in advance.

## Original art preservation — no generation

The existing four original skinned hero FBX forms, Verdant Reach environment LOD0/1/2 and separate terrain-collision FBX are copied byte-for-byte into `godot/art/`. Original Blender source, generator source and art manifest are preserved in Git. An empty .gdignore keeps that source-only folder out of Godot's runtime import/export scan; it does not delete or modify any original source file. The Blender generator is not executed.

The checked original art tree currently contains no production enemy/boss/NPC models or environment batches for Ember Scar, Frostveil, Drowned Mire and Hollow Citadel. The Godot runtime does not create substitute art or spawn placeholder characters; missing content stays gated until matching original assets are added.

## Current C# implementation

The source foundation includes:
- Catalogues for five regions, six weapon types, five armour sets, eight techniques, four forms, ten enemy archetypes, five boss records, six original starter skills, multi-objective quests, thirteen NPC dialogue records and regional map-location metadata.
- C# services for player resources/attributes, progression, inventory/crafting, equipment/upgrades, quest journal/rewards, discovery, persistent world flags, audio buses, three-slot saves and a Unity schema-v1–v8 import path.
- A shared `DamageInfo` / `IDamageable` receiver pipeline is integrated into player, enemy, boss, projectile and destructible damage paths.
- `WorldRegionLoader`, `RegionSceneCatalog` and `IWorldRegionScene` provide threaded scene/resource loading, candidate readiness checks, safe region promotion and rollback on failed transitions. The existing Verdant Reach scene wrapper loads its four original FBX resources asynchronously. Only Verdant Reach has an authored scene and original environment assets; four other regions remain locked.
- C# components for third-person movement/camera, touch controls and two-finger zoom, target lock, timed/charged/queued combat, a shared sanitized `DamageInfo` / `IDamageable` pipeline for player/enemy/boss/projectile/destructible hits, guard/perfect parry, projectiles, original-clip animation binding, transformation sequences, enemy/boss AI foundations, world interactions, hazards, destructibles, pause-safe sequential NPC dialogue with explicit quest acceptance/decline and completed-quest dialogue, and map/journal/inventory/equipment/skills/menu UI.
- Runtime Android quality controls for 3D resolution scale, frame cap, shadow mode/distance and environment LOD scale.
- Lease-safe C# scene pooling for repeated projectiles/effects, with bounded retention, collision/process deactivation and reuse regression coverage.
- Opt-in Arabic/English diagnostics overlay for averaged frame time, CPU/physics time, draw calls, memory, active enemies/bosses, pool counts and Godot pipeline-compilation counters (Canvas/Mesh/Surface/Draw/Specialization).
- Main-menu warm-up instantiates the pooled energy projectile for one frame before storing it inactive, so Godot can observe its first surface pipeline before combat.

This is an in-progress engine migration, not an accepted complete AAA game. Production enemies/bosses/NPCs and four regional environments are blocked by missing original assets in the checked repository art tree. Imported-rig animation QA, unique weapon/form movesets, populated quest/NPC scenes, full audio, final Arabic typography and device profiling remain outstanding.

## Build and verification

Current source-only validation: [GitHub Actions run #14](https://github.com/dockit9-ux/create-the-game-here/actions/runs/49888594695) passed **240 Python tests**, the .NET 10 solution build, Godot resource import and **141 C# tests / 0 failures**. The final workflow step confirmed no Android APK was packaged.

Source validation workflow: `.github/workflows/godot-source-validation.yml`. It verifies the preserved source, runs Python regressions, compiles the Godot C# solution, imports resources and runs the C# smoke suite **without exporting an APK**.

Android export workflow: `.github/workflows/godot-android.yml`. It has no automatic push or pull-request trigger. Manual execution requires an explicit final-acceptance confirmation and then runs `godot/tools/validate_release_gate.py` against `Documentation/GODOT_RELEASE_ACCEPTANCE.json` before installing the Android toolchain. Every required full-game gate must be passed with traceable evidence. The manifest is intentionally marked incomplete during migration, so APK export remains locked.

Earlier CI attempts exposed and corrected Android SDK setup/licence handling, C# syntax and Godot API binding errors. Run #10 produced an APK archive but its log contained C# export-plugin errors because the Visual Studio solution was missing; that artifact was rejected. The solution and fatal export-log checks were then added. Run #11 passed the solution build, resource import, 47/0 smoke tests and ARM64 export with the managed assembly included. After adding lease-safe pooling, diagnostics and the pause-safe sequential NPC dialogue/explicit quest-choice port, run #31 passed the .NET solution build, Godot resource import, **48 tests passed / 0 failed**, Android ARM64 export, archive/manifest/ABI checks and confirmed the published C# assembly inside the APK. SHA-256: `6b5552d36250c50542d2dca7fc7a5fe68da510e358ddc92ecc056776528268fe`; APK size: 47,058,093 bytes. Run #31 is a pull-request workflow artifact, not a signed production release.

Only standard GitHub-hosted Actions are used. No paid runner, paid build service, card, billing or overage is enabled. If included free Actions allowance is exhausted, builds remain blocked rather than charged. Historical debug APKs are CI evidence only; no new APK is to be generated or delivered before all production gates are accepted.

## Device acceptance

A verified ARM64 debug APK was produced in historical run #20 and its managed C# assembly was confirmed inside the package. It has **not** yet been installed or exercised on Realme X2 Pro / Android 11. Current migration work uses the separate no-APK validation workflow; the Android export workflow remains locked by the full-game acceptance manifest. Only physical-device measurement can establish FPS, memory, heat, battery, stability, touch feel and actual graphics-driver compatibility. The export log still reports a missing project-icon setting and an EditorSettings warning; neither caused the export to fail, but both remain tracked.

## Rendering and native technology policy

The Android build intentionally stays on the **Mobile renderer**. Godot 4.8 documents that SDFGI, VoxelGI, SSR and volumetric fog are Forward+-only; Forward+ is not the mobile-optimized choice. The Android scene therefore uses mobile-supported PBR, LightmapGI for authored static environments, ReflectionProbe where measured, depth/height fog, glow and custom mobile shaders. Advanced Forward+-only effects are reserved for a separately validated non-Android target, not silently enabled in the phone build.

Jolt Physics is selected as the built-in 3D physics engine. The default gameplay implementation remains C#; the native engine is C++. A C++ GDExtension is not added speculatively: it must solve a measured bottleneck and pass Android ABI, memory and lifecycle checks.

Godot 4.4+ automatically precompiles many Mobile/Forward+ rendering pipelines as meshes and scenes are loaded. The main menu deliberately loads the preserved hero and Verdant Reach assets early. Future region loads must warm representative materials/effects behind a loading screen and be checked with Godot's pipeline-compilation monitors; renderer features must not be switched during active combat.

See Documentation/GODOT_RENDERING_AND_TECH_STACK.md for the feature matrix, mobile fallbacks and profiling gates, and Documentation/GODOT_SOURCE_PORT_LEDGER.md for the Unity-to-Godot source/asset preservation audit.


## Historical Android debug build (run #94; not a finished-game delivery)

- C# solution build and Godot resource import passed.
- C# smoke tests: **131 passed, 0 failed**.
- Android ARM64 debug APK archive, manifest, ABI and managed C# assembly checks passed.
- The APK includes the current C# gameplay/services and imported art payload. It is a CI debug artifact, not a finished game release.
- APK bytes: `47,074,829`; SHA-256: `06e2dc61e52df3d9cc949400ec62086d892d6cf1fcd6480dd944777ffb6ad050`.
- Realme X2 Pro installation and performance profiling remain untested.


The 16-gate release manifest remains incomplete. The Android workflow is manually gated and must not export an APK until all full-game acceptance gates pass with traceable evidence. The original 31-section requirement coverage is tracked in [GODOT_MASTER_PROMPT_PARITY.md](../Documentation/GODOT_MASTER_PROMPT_PARITY.md). The older Unity-era matrix is retained as historical context. The current run-75 APK is debug/test only; Realme X2 Pro installation and profiling have not been completed.

Important content limitation: the historical run-94 APK packages eight original imported art resources only (four hero forms and Verdant Reach environment LOD/collision). Production enemy, boss and NPC models, the remaining four environment batches and game audio are not present. WorldBuilder currently builds Verdant Reach only and deliberately skips unmodelled combat encounters. See APK_CONTENT_AUDIT_RUN94.md and GODOT_MASTER_PROMPT_PARITY.md. This package is only CI evidence; it is not being presented as the completed game.