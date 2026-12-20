# ECHOES OF THE RIFT — Godot 4.8 .NET port

The Godot engine port lives in `godot/`. The original Unity C# project/source remains intact at the repository root as the migration source of truth. Current work is on `feature/aaa-android-visual-gameplay-overhaul`, based on the preserved `feature/godot-mobile-rendering-foundation` implementation. Historical draft PR #2 remains on the previous branch and is not merged. No duplicate repository is created.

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

The original four skinned hero FBXs and Verdant Reach LOD0/1/2/collision batch remain byte-preserved. Four additional region environment kits (16 FBXs) were created in a separate derivative Blender source scene and copied into `godot/art/regions/`; the original master `.blend` and original hero/Verdant assets were not rewritten. Blender 5.2.5 read-only validation verifies the original master scene and proves its hashes remain unchanged.

The imported Godot art tree now contains 67 original FBX resources: four hero forms, 20 environment/collision resources across five regions, five landmark kits (36 named points of interest plus 30 collision-ready and interactive settlement buildings), five interior kits (16 furnished walkable rooms, including three vertically connected three-floor dungeons), and 33 rigged actors (10 enemies, 5 bosses, 13 NPCs and 5 merchants). The editor builds four hero scenes, five region scenes and 33 actor scenes. The Ashen Forge, Drowned Chapel and Ashen Archive contain real upper galleries and switchback stairs, nine floor encounters, 18 persistent seals and nine one-time caches. Each final floor now summons the original three-phase regional boss rig as a distinct dungeon echo with increased health and damage, accompanied by two regional guardians. The echo arena remains sealed until both mechanisms are activated; defeating the echo clears the dungeon encounter without consuming the separate outdoor boss completion. Floor progress and completion remain in world saves, and the associated regional NPC quest advances after a full descent. The boss banner, phase alerts, health bar, camera impact and boss-state music resolve against the currently active encounter, so an outdoor boss does not cover the dungeon echo HUD. The thirty settlement buildings now compose into 30 gameplay service points across five villages: seven recovery hearths, four inns with sleep-until-dawn recovery, eleven trader/herbalist/blacksmith shops, three crafting stations and five regional contract boards. The boards offer five region-scoped bounty quests, and enemy defeats are recorded against the active region so contract progress persists.

## Current C# implementation

The source foundation includes:
- Catalogues for five regions, six weapon types, five armour sets, eight techniques, four forms, ten enemy archetypes, five boss records, six original starter skills, multi-objective quests, thirteen NPC dialogue records and regional map-location metadata.
- C# services for player resources/attributes, progression, inventory/crafting, equipment/upgrades, quest journal/rewards, discovery, persistent world flags, audio buses, three-slot saves and a Unity schema-v1–v8 import path.
- A shared `DamageInfo` / `IDamageable` receiver pipeline is integrated into player, enemy, boss, projectile and destructible damage paths.
- `WorldRegionLoader`, `RegionSceneCatalog` and `IWorldRegionScene` provide threaded wrapper/art loading, readiness checks, ready-before-swap promotion and transactional commits for five source-derived region scenes. Initial load preserves the saved player transform; gate entry uses the authored region spawn marker; shrine fast travel preserves the selected shrine destination. This is a verified scene/LOD/collision foundation, not a complete five-region content loop.
- Five region scenes now persist baked outdoor and per-room navigation meshes generated from the original Blender terrain, landmarks, interior floors and stairs. Enemy AI follows `NavigationAgent3D` paths with grounded avoidance; NPC daily routines query the shared baked world map directly once per schedule change, without allocating a per-villager agent RID.
- C# components for third-person movement/camera, touch controls and two-finger zoom, target lock, timed/charged/queued combat, a shared sanitized `DamageInfo` / `IDamageable` pipeline for player/enemy/boss/projectile/destructible hits, guard/perfect parry, projectiles, original-clip animation binding, transformation sequences, enemy/boss AI foundations, world interactions, hazards, destructibles, pause-safe sequential NPC dialogue with explicit quest acceptance/decline and completed-quest dialogue, and map/journal/inventory/equipment/skills/menu UI.
- Runtime Android quality controls for 3D resolution scale, frame cap, shadow mode/distance and environment LOD scale.
- Lease-safe C# scene pooling for repeated projectiles/effects, with bounded retention, collision/process deactivation and reuse regression coverage.
- Opt-in Arabic/English diagnostics overlay for averaged frame time, CPU/physics time, draw calls, memory, active enemies/bosses, pool counts and Godot pipeline-compilation counters (Canvas/Mesh/Surface/Draw/Specialization).
- Main-menu warm-up instantiates the pooled energy projectile for one frame before storing it inactive, so Godot can observe its first surface pipeline before combat.

This is an in-progress engine migration, not an accepted complete AAA game. Five base environments, five regional landmark/interior kits, 30 interactive settlement services, five regional bounty contracts and five live rigged populations are integrated at source level. Remaining major acceptance work includes the base-form hero, full building entry and additional distinct interiors, fuller village NPC schedules and crowds, broader branching quest arcs, original or licensed music/SFX, final Arabic typography, visual QA, performance profiling and physical-device acceptance.

## Build and verification

Current source-only validation: [GitHub Actions run #135](https://github.com/dockit9-ux/create-the-game-here/actions/runs/49903643634) passed **240 Python tests**, .NET 10 build/import, all 28 rigged actor scenes, and **201 Godot C# tests / 0 failures**. All five live region-population tests passed; no APK was exported.

Source validation workflow: `.github/workflows/godot-source-validation.yml`. It verifies preserved source, runs Python regressions, compiles the Godot C# solution, imports original FBX resources, generates 4 hero, 5 region and 28 actor scenes, checks all expected actor outputs, then runs the C# suite **without exporting an APK**. Run #135 passed 240 Python tests and 201 Godot C# tests and exercised live populations in all five regions.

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

Historical run-94 APK content is obsolete as an asset inventory: the 26 regional FBXs (including 36 POI landmarks and 16 interior rooms) and 33 actor FBXs, plus their derived scenes, were added later and verified by source-only runs #95/#135; no new APK was packaged. Deeper multi-floor dungeons, navigation traversal, base-form hero art, original/licensed audio and physical-device tests remain open. See `Documentation/GODOT_MASTER_PROMPT_PARITY.md`; this is source validation evidence, not a finished game.