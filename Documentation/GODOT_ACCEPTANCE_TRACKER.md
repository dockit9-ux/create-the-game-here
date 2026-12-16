# ECHOES OF THE RIFT — Godot acceptance tracker

Updated: 2026-12-16. Active work branch: `feature/full-source-parity-no-apk`, based on the preserved Godot feature branch. Historical draft PR #2 remains open on the earlier migration branch and is not merged.

## Verified CI evidence

| Gate | Latest evidence | Status |
|---|---|---|
| Godot 4.8 Mono / .NET 10 toolchain | Official editor and Mono template checksums verified in Actions | Passed |
| Android SDK / JDK / NDK setup | Android platform 36, Build Tools 36.1.0, JDK 17 and NDK 29 installed in CI | Passed |
| Source and original asset integrity | Python validator confirms original hero/environment FBX and Blender source hashes | Passed |
| C# solution build | Godot 4.8 Mono / .NET 10 solution compiled in source-validation run #95 | Passed |
| Godot resource import | Godot 4.8 headless import and automatic five-region art-scene generation passed in run #95 | Passed |
| C# smoke suite | **161 passed, 0 failed** in source-validation run #95 | Passed |
| Android ARM64 debug export | Historical run #94 only; current source-validation workflow intentionally exports no APK | Historical evidence only |
| APK package checks | Historical run #94 ZIP/manifest/ABI checks; no new package has been created under the owner’s no-APK instruction | Historical evidence only |
| Managed C# runtime assembly | `EchoesOfTheRift.dll` found in historical run #94 payload | Historical evidence only |
| Realme X2 Pro installation | No physical installation evidence | Pending |
| Device stability and performance | No sustained FPS/frame-time, memory, thermal, battery or crash report | Pending |

Run #94 APK SHA-256: `6b5552d36250c50542d2dca7fc7a5fe68da510e358ddc92ecc056776528268fe`.

## Source and art preservation

- Original Unity project source remains preserved under `Assets/EchoesOfTheRift/`; it is the migration reference and is not disposable.
- Snapshot on 2026-12-16: 86 original Unity runtime C# scripts, 9 Unity Editor C# tools, and 57 Godot C# scripts. The Godot count is a file count only; it does not imply all 86 Unity runtime behaviors have full parity.
- The Godot tree now contains 24 FBX resources: four hero forms, Verdant Reach LOD0/1/2/collision and four added region kits (LOD0/1/2/collision each). The original four hero/Verdant batch remains byte-preserved; new regions were added from a separate derived Blender scene.
- Original Blender source scene, generator and manifest remain tracked unchanged. The generator is not executed during migration.
- Not all 86 Unity runtime scripts have been ported. Port work is tracked module-by-module in `GODOT_SOURCE_PORT_LEDGER.md`.
- The five base environment kits and source-derived Godot region scenes are now present and import-validated. Production enemy/boss/NPC models, shrine/merchant/quest-giver models, dungeon/cave interiors, complete prop sets and game audio remain blockers; no capsule or procedural blockout is accepted as production art.

## Latest fully completed no-APK source validation (2026-12-16)

- [Godot Actions run #95](https://github.com/dockit9-ux/create-the-game-here/actions/runs/49898649499) on commit `81d7120c` passed.
- Python repository suite: **240 passed**.
- Godot 4.8 Mono / .NET 10 C# solution build: passed.
- Godot resource import and automatic editor art pipeline: passed. Four hero FBXs passed the 20-bone / 19-clip checks; the plugin generated four hero scenes and five regional art scenes.
- All four added-region art scenes serialized 4 geometry nodes, 1 StaticBody3D, 1 CollisionShape3D and LOD0/1/2; the all-five-region source/scene availability assertion passed.
- Gate-entry spawn-marker and shrine-fast-travel coordinate transaction tests passed.
- Godot gameplay/save suite: **161 passed / 0 failed**.
- Final workflow assertion confirmed no APK was packaged.

- Blender 5.2.5 read-only source verification passed in [Blender run #1](https://github.com/dockit9-ux/create-the-game-here/actions/runs/49896339033); original `.blend` hashes remained unchanged. The additive four-region source expansion passed in [region expansion run #1](https://github.com/dockit9-ux/create-the-game-here/actions/runs/49896252807).

## Owner's mandatory delivery lock

- `Documentation/GODOT_RELEASE_ACCEPTANCE.json` lists 16 full-game release gates. All remain `passed: false` with no evidence until each requirement is actually completed and accepted.
- `.github/workflows/godot-android.yml` has no automatic push or pull-request build trigger. A manual run also requires final-acceptance confirmation and a passing fail-closed validator before Android tooling is installed.
- Historical APKs are evidence of engine export only. No APK is permitted as a deliverable until content, source parity, full gameplay, art, localization, performance, device tests and QA are complete.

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
| Five regions | Detailed caves and dungeon interiors, village/merchant/NPC placement, landmarks and visible shrine props, secrets, wildlife, connected traversal, navigation, region-specific enemies/bosses and full playthrough |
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
- Keep the original Unity source and master Blender scene unchanged. New regional assets were added in a separate derived Blender scene; never rerun the destructive legacy hero generator as part of migration.
- Keep PR #2 draft until code review and acceptance evidence justify integration. Do not merge unverified content into the migration base branch.


Run #31 is retained as historical evidence for the NPC dialogue-session port. Run #94 is the latest verified build. The dialogue code still does not imply that NPC models or populated world scenes are present.


## Latest gameplay ports (run #94 verified)

- Enemy AI port contains all ten archetype profiles and distinct movement/attack behavior; boss AI has source-matched attack patterns, telegraph indicators, phase scaling, stagger cancellation and defeat signals.
- Combat tuning centralizes per-weapon combo/hit geometry, stamina/dodge/parry timing and bow projectile ballistics.
- Eight energy-ability execution branches now include transformation/progression damage multipliers, dash invulnerability, piercing/knockback, forward arc, ground/radial area centers and visible delayed-impact telegraph.
- Actions run #94 completed source validation, .NET C# build, Godot import, **131 passed / 0 failed**, Android ARM64 export and APK integrity verification. Run #94 also fixes player-scene component references, adds the shared PlayerInteractor contract, region gate/spawn point ports, and World shrine map behavior. The 131 checks are smoke/save/contract tests, not a full playable QA run.

## Actual art/content state from run #94 package audit

- Exactly eight imported original FBX art resources are packaged: four hero transformation rigs and four Verdant Reach environment/collision resources.
- No production base-form hero asset, enemy, boss or NPC model batch is packaged.
- No final region environments for Ember Scar, Frostveil, Drowned Mire or Hollow Citadel are packaged.
- No game music or sound-effect files were found in the APK.
- `WorldRegionLoader`, `RegionSceneCatalog` and `IWorldRegionScene` now provide asynchronous region-scene loading, candidate validation and safe promotion only after original assets/collision are ready. Verdant Reach is the only registered scene with source art; the other four are deliberately locked until their original scenes and asset batches exist.
- `WorldBuilder` requests the four original Verdant FBX resources through threaded `ResourceLoader` loading before creating LODs and terrain collision. This is a source-validated streaming foundation, not a completed five-region world or a measured device performance result.
- Only one authored Forest Shrine interaction and one bridge discovery trigger are connected. Enemy and boss encounters remain disabled until original models exist.
- Debug APK size must not be interpreted as a completed AAA content package. See APK_CONTENT_AUDIT_RUN94.md.