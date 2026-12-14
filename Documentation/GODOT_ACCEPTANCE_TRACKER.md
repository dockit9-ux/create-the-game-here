# ECHOES OF THE RIFT — Godot acceptance tracker

Updated: 2026-12-14. Active work branch: `feature/godot-mobile-rendering-foundation`. Draft PR #2 targets `migration/godot-4.8-csharp`.

## Verified CI evidence

| Gate | Latest evidence | Status |
|---|---|---|
| Godot 4.8 Mono / .NET 10 toolchain | Official editor and Mono template checksums verified in Actions | Passed |
| Android SDK / JDK / NDK setup | Android platform 36, Build Tools 36.1.0, JDK 17 and NDK 29 installed in CI | Passed |
| Source and original asset integrity | Python validator confirms original hero/environment FBX and Blender source hashes | Passed |
| C# solution build | Godot .NET solution restore/build succeeded in run #31 | Passed |
| Godot resource import | Headless Godot import completed in run #31 | Passed |
| C# smoke suite | 112 passed, 0 failed in run #31 | Passed |
| Android ARM64 debug export | Run #31 generated a 47,053,912-byte APK | Passed |
| APK package checks | ZIP integrity, AndroidManifest and arm64-v8a ABI verified | Passed |
| Managed C# runtime assembly | `EchoesOfTheRift.dll` found in Mono publish/arm64 payload | Passed |
| Realme X2 Pro installation | No physical installation evidence | Pending |
| Device stability and performance | No sustained FPS/frame-time, memory, thermal, battery or crash report | Pending |

Run #73 APK SHA-256: `1fb548c9e089ccb7b039f15c0a3b4a533b75bfed64ddfb35e302af9c3d3ea748`.

## Source and art preservation

- Original Unity project source remains preserved under `Assets/EchoesOfTheRift/`; it is the migration reference and is not disposable.
- Snapshot: 86 original Unity runtime C# scripts, 9 Unity Editor C# tools, and 43 Godot C# scripts.
- Eight original FBX art files are preserved in the Godot tree: four hero forms, Verdant Reach LOD0/1/2 and separate terrain collision.
- Original Blender source scene, generator and manifest remain tracked unchanged. The generator is not executed during migration.
- Not all 86 Unity runtime scripts have been ported. Port work is tracked module-by-module in `GODOT_SOURCE_PORT_LEDGER.md`.
- Verified original art currently lacks production enemy/boss/NPC models and the four other region environments. These remain blockers; no capsule or procedural placeholder is accepted as production art.

## Gameplay acceptance still pending

| Area | Required evidence |
|---|---|
| Hero rig and animation | Verify all four original FBX skeletons, skinning, imported clips, materials, scale and animation transitions in Godot; validate playback in runtime |
| Movement and camera | Test all directions, slopes, ledges, orbit/zoom/camera collision, dodge, jump and pause/resume |
| Jolt physics | Regress character floor/slope movement, terrain collision, SpringArm collision, projectile contacts, enemy knockback and save/restore |
| Combat and weapons | End-to-end weapon-specific movesets, combo buffering, attack windows, ranged hits, perfect parry, hit reactions and finishers |
| Transformations | Four unique visual identities, bespoke animation/camera/effects/audio, skip-safe restoration and distinct form gameplay |
| Enemies and bosses | Original models, rigged animations, navigation, archetype-specific AI, phase attacks, arenas, telegraphs and rewards |
| Quests and NPCs | Pause-safe sequential dialogue, completed-quest dialogue and explicit quest accept/decline now implemented; original NPC assets/scenes, quest chains, merchant buy/sell and trainer flows remain |
| Five regions | Four missing authored environments, connected world streaming, landmarks, caves, villages/dungeons, secrets, wildlife and region-specific encounters |
| World interaction | Real chests, doors, levers, bridges, moving platforms, destructibles, resources, shrines, campfires, traps and secret rooms, each wired to original scene assets |
| Weather and atmosphere | Original regional effects, weather particles/audio/surface response, time-of-day quality and budget |
| Arabic and English | Verified Arabic shaping/glyphs/RTL mixed content, subtitles, menus and safe-area review on phone |
| Audio and VFX | Original/licensed music, SFX, ambient layers, per-skill visuals, weapon trails, transformations and boss feedback |
| Saving and migration | Three-slot restart/pause lifecycle, corrupted-save recovery, Unity v1-v8 real data fixture import, no-progress-loss test |
| Mobile quality | Measure CPU and GPU frame time, frame pacing, resolution scale, shadow/LOD presets, memory, heat, battery and 20–30-minute stability |
| Release delivery | Installable signed release only after complete content and acceptance gates; current APK is debug/test only |

## Graphics and technology acceptance

- Android uses Godot Mobile renderer; do not enable Forward+-only SDFGI, VoxelGI, SSR or volumetric fog in the phone preset.
- Use PBR material features where source maps exist; add LightmapGI only after production meshes and UV2/bake validation; ReflectionProbe only where a measured scene benefits.
- Built-in Jolt is selected; gameplay/terrain/camera/projectile regressions under Jolt remain a separate acceptance gate.
- Shader pipeline precompilation/scene warm-up must be checked for first-use hitches during scene load, combat, transformations and boss encounters.
- C++ GDExtension is not a blanket optimization requirement; add only for a measured native bottleneck with Android ABI/lifecycle validation.
- 60 FPS is a goal, not a result. No 60-FPS or stutter-free claim is permitted without sustained physical-device measurements.

## Cost and repository policy

- Use free standard GitHub-hosted Actions and open-source engine/tooling only.
- Do not activate billing, paid runners, paid asset services, cards or overages.
- Keep the Unity source and Blender files; do not regenerate or overwrite original art as part of migration.
- Keep PR #2 draft until code review and acceptance evidence justify integration. Do not merge unverified content into the migration base branch.


Latest run #31 additionally compiles and packages the pause-safe NPC dialogue-session port. This does not imply that NPC models or populated world scenes are present.


## Updated gameplay ports and pending build (run #75)

- Enemy AI port now contains all ten archetype profiles and distinct movement/attack behavior; boss AI now has source-matched attack patterns, telegraph indicators, phase scaling, stagger cancellation and defeat signals.
- Combat tuning centralizes per-weapon combo/hit geometry, stamina/dodge/parry timing and bow projectile ballistics.
- Eight energy-ability execution branches were just brought closer to the Unity source: transformation/progression damage multipliers, dash invulnerability, piercing/knockback, forward arc, ground/radial area centers and visible delayed-impact telegraph.
- Actions run #75 has passed source validation, .NET C# solution build, Godot import and the C# test step; Android ARM64 export/package integrity is still running. Do not call the post-ability APK accepted until the final step completes.
