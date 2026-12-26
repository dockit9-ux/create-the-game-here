# ECHOES OF THE RIFT — Godot acceptance tracker

Updated: 2026-12-26. Active production branch: `feature/aaa-interiors-five-region-production`. PR #8 integration is merged into this isolated production branch and is not merged into stable `main`.

## Independent base protagonist asset generated and committed — 26 December 2026

- [Godot Hero Animation Asset Pipeline run #51960777240](https://github.com/dockit9-ux/create-the-game-here/actions/runs/51960777240) succeeded and committed the additive art output at `a8db739c0d17dad17a1f1ecfe46fddb86bbdeeaf`.
- The new independent source asset is `godot/art/characters/EOTR_Hero_Base.fbx` (12,061,900 bytes). Its manifest record is `type=base-character`, `role=base_protagonist`, without a transformation `form` ID.
- Blender 5.2.5 reports 22,006 vertices, 43,368 triangles, 33 bones (32 deforming), 44 named animation clips, a dedicated `Technique_BaseCounter` action, seven facial controls/clips, six skinned weapon visuals across all six weapon categories, 33 unique armor detail parts, five cloth detail parts, and 16 authored hair details with six spring bones.
- The four transformation records remain exactly `RiftAwakening`, `WildheartAscension`, `AstralAscendant`, and `RiftSovereign`; the new base asset is a separate role rather than a fifth unlockable form.
- The pipeline checked the protected original Unity/Blender source hashes before and after generation and passed its validation. This is an asset-generation/import-source milestone, not visual artist approval; the base hero must still pass Godot scene import, in-engine visual review and target-device acceptance.

## Latest successful base-hero import and Godot gameplay validation — 26 December 2026

- [Godot Source Validation run #51962144809](https://github.com/dockit9-ux/create-the-game-here/actions/runs/51962144809) completed successfully on commit `8bf3919265c4178d821fc166676919116f97a118`.
- [Repository Quality Gate run #51962144830](https://github.com/dockit9-ux/create-the-game-here/actions/runs/51962144830) passed **533 Python repository/regression tests / 0 failures**.
- The Godot workflow passed the source inventory audit, release-manifest checks, Godot 4.8 Mono / .NET 10 compilation, all regional FBX checks, full resource import, LightmapGI UV2 configuration/reimport, retained static-lightmap settings, per-mesh diagnostics, and the Godot gameplay/save smoke-test step. The no-APK guard also passed.
- The independent `EOTR_Hero_Base.fbx` imported successfully and the art pipeline generated `res://scenes/generated/characters/EOTR_Hero_Base.tscn` alongside the four separate transformation scenes.
- The gameplay regression starts with an empty active-form state, requires the Base rig and `Technique_BaseCounter`, switches through all four transformations, then calls `RestoreBaseVisual` and requires the independent Base rig again. This step completed successfully.
- The post-import signature policy now maps Base to `Technique_BaseCounter`, Rift Awakening to `Technique_RiftBlast`, and each remaining transformation to its own signature. A regression prevents Base from falling through to the Awakening signature.
- This validates source compilation, editor import and headless gameplay/save behavior; it is **not** final artist approval of the base hero, transformations, enemy/boss models or lighting. UV2 preparation/reimport is not a real `LightmapGIData` bake. There is still no physical Realme X2 Pro performance/thermal/battery test, no full start-to-finish phone playthrough, and no APK was exported.
- `Documentation/GODOT_RELEASE_ACCEPTANCE.json` remains `release_ready: false`; the accepted asset-integrity gate does not imply the remaining artistic, lighting, audio, campaign, parity or device gates have passed.

# Latest verified integration — seven production gaps connected and headless-tested (2026-12-26)

- Integration PR [#8](https://github.com/dockit9-ux/create-the-game-here/pull/8) was merged into `feature/aaa-interiors-five-region-production` at merge commit `0cf8a786e829e6e3078023ae385bece9cd20dbbc` on 2026-12-26. This is **not** a merge to stable `main`.
- The integration connects the newer authored five-region interiors, cache/rune puzzle and navigation-floor work with the campaign decision/ending system, region gates, four hero-form presentation/cinematics, facial/gaze/blink and hand/foot IK, rigged enemy/boss actors, NPC/merchant daily routines, branching dialogue, adaptive procedural score, synthesized original SFX and the static-lightmap UV2 import preparation.
- Latest integration-head source validation [run #51924296970](https://github.com/dockit9-ux/create-the-game-here/actions/runs/51924296970) passed Godot 4.8 Mono/.NET 10 compilation, complete headless resource import and the no-APK guard. Repository Quality Gate [run #51924296948](https://github.com/dockit9-ux/create-the-game-here/actions/runs/51924296948) also passed.
- The source-validation job passed **516 Python repository/regression tests** and built `godot/EchoesOfTheRift.sln` successfully.
- The same run verified **98 additive regional FBX sources**, including the 64 streamed spatial chunks and Willowhaven Elder Hall. Actor import policy accepted 33 rigged actors (10 enemies, 5 bosses, 13 NPCs and 5 merchants); each hero form imported with 33 bones, 44 clips and six skinned weapon meshes.
- Godot runtime suite: **345 gameplay/save assertions passed / 0 failed**. This includes region navigation/path queries, all five region composition checks, NPC daily schedule transitions, campaign decisions/endings, archive key and persistent door restore, facial dialogue, transformation presentation, weapon/boss impact feedback, audio channels and IK modifier checks.
- Static-lighting preparation verified **105 static-environment FBX import sidecars** with `StaticLightmaps`, UV2 generation enabled and retained import settings. All five region scenes reported valid UV2 and zero invalid UV2 arrays. This is strictly **bake preparation**: no editor-generated `LightmapGIData` bake or final baked-light visual approval is claimed. The independent release gate `five_region_lightmap_bakes_and_reflections` remains closed.
- Shutdown diagnostics remain open: the latest headless run emitted detached-node `get_path` errors and reported **1,500 resources still in use at exit**. The gameplay assertions passed, but zero-leak/resource-lifecycle acceptance has not passed.
- The workflow explicitly produced **no APK**. The following remain release blockers: actual LightmapGI bakes and visual review for all five regions; close-up artist approval of hero/enemy/boss art and animation; recorded/licensed Arabic/English voice-over and final authored/licensed soundtrack (the current procedural score and synthesized cues are not those deliverables); complete start-to-finish campaign playthrough; complete Unity runtime/editor/test parity; Arabic shaping on a physical device; Realme X2 Pro / Android 11 FPS, frame-time, memory, thermal, battery and stability measurements; zero-leak cleanup; and final Android packaging.
- `Documentation/GODOT_RELEASE_ACCEPTANCE.json` remains `release_ready: false`. No release gate has been changed to passed merely because source tests are green.


## Owner-required nine-point final production lock — 2026-12-26

The exact nine priorities from the owner's checklist are now a machine-validated production order in `Documentation/GODOT_RELEASE_ACCEPTANCE.json`, with detailed acceptance criteria in `Documentation/FINAL_PRODUCTION_NINE_POINT_LOCK.md`. They map all 19 release gates exactly once, including separate `five_region_lightmap_bakes_and_reflections` and `complete_branching_campaign_and_final_boss` gates prevents the campaign finale from being hidden inside a generic quest gate.

Production focus is the large work in this order: (1) final hero/enemy/boss art, (2) real baked lighting/reflections/visual approval, (3) combat/animation/IK/four cinematics, (4) original audio/music/voices/VFX, (5) five-region settlements/interiors/secrets/interactions, (6) complete branching campaign/final boss, (7) Arabic/English UI and phone controls, (8) behavioral Unity-to-Godot parity, and (9) a full start-to-finish playthrough.

Non-blocking cleanup and small refactors must not displace these production priorities. A fix may interrupt only when it directly blocks the active production work or its verification. CI/import/file counts never mark an artistic, gameplay, audio, lighting or device gate complete. The release gate validator now fails closed when a priority is missing, reordered, mapped incorrectly, duplicated or left without explicit acceptance criteria. All unaccepted gates remain false and APK export remains locked.


## Verified CI evidence

| Gate | Latest evidence | Status |
|---|---|---|
| Godot 4.8 Mono / .NET 10 toolchain | Official editor and Mono template checksums verified in Actions | Passed |
| Android SDK / JDK / NDK setup | Android platform 36, Build Tools 36.1.0, JDK 17 and NDK 29 installed in CI | Passed |
| Source and original asset integrity | Blender run #25 generated and hash-validated 80 additive FBXs (64 streamable LOD0 cells, 12 HLOD meshes, 4 terrain colliders); all 11 protected original Blender/FBX sources remained byte-identical. [Run #25](https://github.com/dockit9-ux/create-the-game-here/actions/runs/50378481831) | Passed |
| C# solution build | Godot 4.8 Mono / .NET 10 solution compiled successfully in [source-validation run #51836873448](https://github.com/dockit9-ux/create-the-game-here/actions/runs/51836873448), commit `26f1e8f2e3f974fb7e70437df70c52c1a5a6867a`. | Passed |
| Godot resource import | [Run #51836873448](https://github.com/dockit9-ux/create-the-game-here/actions/runs/51836873448) imported the 80-FBX additive AAA region batch, all fifteen interiors and both original Blender Void Vault gate FBXs. The gate frame and hinged leaf each retained one joined mesh and six mobile PBR surfaces. Static environment UV2 was generated/reimported, LightmapGI importer settings were retained and per-mesh UV override diagnostics passed. This is bake preparation, not a LightmapGIData bake. | Passed for import/preparation; bake and visual acceptance pending |
| C# smoke suite | [Run #51836873448](https://github.com/dockit9-ux/create-the-game-here/actions/runs/51836873448) passed **345 Godot C# gameplay/save assertions / 0 failures**. The end-to-end gate test verifies original Blender frame/leaf imports, six mobile PBR surfaces per asset, three static frame colliders, the hinged door blocker, Archive Seal Key reward, saved door-open restore, Veyra quest completion and safe legacy quest backfill. The log still reports 1,494 resources and detached-node path diagnostics at shutdown; zero-leak cleanup is not accepted. | Passed in headless CI; cleanup, device and playthrough acceptance pending |
| Arabic font resource | Noto Sans Arabic variable font (`godot/assets/fonts/NotoSansArabic-Variable.ttf`) and its SIL OFL 1.1 licence are bundled; the generated mobile Theme loads it as `DefaultFont`, and run #51830573095 verifies the imported font and Theme reference. | Passed in CI; physical-device shaping/layout review pending |
| Android ARM64 debug export | Historical run #94 only; current source-validation workflow intentionally exports no APK | Historical evidence only |
| APK package checks | Historical run #94 ZIP/manifest/ABI checks; no new package has been created under the owner’s no-APK instruction | Historical evidence only |
| Managed C# runtime assembly | `EchoesOfTheRift.dll` found in historical run #94 payload | Historical evidence only |
| Realme X2 Pro installation | No physical installation evidence | Pending |
| Device stability and performance | No sustained FPS/frame-time, memory, thermal, battery or crash report | Pending |

Run #94 APK SHA-256: `6b5552d36250c50542d2dca7fc7a5fe68da510e358ddc92ecc056776528268fe`.

## Source and art preservation

- Original Unity project source remains preserved under `Assets/EchoesOfTheRift/`; it is the migration reference and is not disposable.
- Snapshot on 2026-12-18: 86 original Unity runtime C# scripts, 9 Unity Editor C# tools, and 72 Godot C# files (68 under godot/Scripts and 4 editor add-on files). The Godot count is a file count only; it does not imply all 86 Unity runtime behaviors have full parity.
- The active Godot tree now contains 137 FBX resources: 4 hero forms, 33 rigged actors (10 enemies, 5 bosses, 13 NPCs, 5 merchants), 20 baseline region LOD/collision resources across five regions, 16 additive AAA HLOD/collision files, and 64 additive spatial LOD0 chunks in godot/art/regions_aaa. The active RegionSceneCatalog uses the additive copies for the four expanded regions.
- Original master Blender source scene, original generator and original manifest remain preserved; new region/actor/quest/weather derivatives are created by separate additive workflows and never overwrite the master source.
- Not all 86 Unity runtime scripts have been ported. Port work is tracked module-by-module in `GODOT_SOURCE_PORT_LEDGER.md`.
- Five base environment kits and all 33 rigged actor models are imported into Godot. Run #173 generated and tested all actor scenes through the runtime adapter and populated all five region roots through the same `WorldBuilder` population path. Base-form hero art, expressive facial/secondary animation, refined materials, authored merchant/quest-giver props, village/cave/dungeon interiors, complete prop sets and game audio remain open; no capsule/primitive stand-in is accepted as production character art.

## Historical source-only validation (2026-12-16)

- [Godot Actions run #135](https://github.com/dockit9-ux/create-the-game-here/actions/runs/49903643634) on commit `6775eb77` passed.
- Python repository suite: **240 passed**.
- Godot 4.8 Mono / .NET 10 C# solution build: passed.
- Godot resource import: passed; the editor generated four hero scenes, five region art scenes and all 33 rigged actor scenes (10 enemies, 5 bosses, 13 NPCs, 5 merchants). The workflow rejected the import unless every actor scene existed.
- Runtime adapter tests loaded every actor's skinned meshes/AnimationPlayer and played the required animation clips.
- The live region population path used by `WorldBuilder` composed all five regions: 30 enemy spawns, 5 bosses, 13 NPCs and 5 merchants. All five population tests passed, including merchant model/animation acceptance.
- Five-region gate-entry/shrine travel transaction tests remain covered; current run passed **201 Godot tests / 0 failures**.
- Final workflow assertion confirmed no APK was packaged.
- Non-fatal shutdown diagnostics remain in headless CI: cached DummyRenderer/Jolt resources/RIDs and an uninitialized EditorSettings ADB-shutdown setting. Test exit code and all assertions passed; cleanup/warning suppression is not yet accepted.

## Owner's mandatory delivery lock

- `Documentation/GODOT_RELEASE_ACCEPTANCE.json` lists 17 full-game release gates. All remain `passed: false` with no evidence until each requirement is actually completed and accepted.
- `.github/workflows/godot-android.yml` has no automatic push or pull-request build trigger. A manual run also requires final-acceptance confirmation and a passing fail-closed validator before Android tooling is installed.
- Historical APKs are evidence of engine export only. No APK is permitted as a deliverable until content, source parity, full gameplay, art, localization, performance, device tests and QA are complete.

## Latest verified no-APK acceptance — expanded regions, mobile PBR, dynamic foliage and async save (2026-12-18)

- Godot source-validation [run #50309194282](https://github.com/dockit9-ux/create-the-game-here/actions/runs/50309194282) passed Godot 4.8 Mono/.NET 10 compilation, source parity inventory audit, all Python repository tests, 16-file regional FBX batch verification, Godot resource import and **260 Godot C# gameplay/save tests / 0 failures**. The final action confirms no APK was packaged.
- Blender Actions [run #50307549795](https://github.com/dockit9-ux/create-the-game-here/actions/runs/50307549795) generated and hash-validated 16 additive FBX exports (LOD0/1/2 plus terrain collider for each of four regions) from Blender 5.2.5. All 11 protected original FBX/Blender files remained byte-identical.
- Four secondary-region terrains now span approximately 112 m × 112 m. The new environment kits contain eight outer destinations and branching paths. The new outer POIs are represented in the bilingual map catalogue and the shared enemy population grew from 30 to 38 placements.
- Import now produces deterministic tileable 256×256 Albedo, tangent Normal and packed ORM maps for five biome palettes and six physical surface families. CI verifies ASTC 6×6 color/ORM, ASTC 4×4 normals, mipmaps and no silent RGBA fallback.
- Runtime foliage integration now proves real MultiMesh cell creation and a Low → Ultra density change through SettingsChanged/WorkerThreadPool generation invalidation. Async autosave integration now proves snapshot capture on the main thread, WorkerThreadPool serialization/checksum/durable file replacement and a subsequent disk roundtrip.
- Headless shutdown still emits ObjectDB/RendererDummy/RID cleanup diagnostics; this source-validation pass does **not** establish zero leaks. Realme X2 Pro installation, Android pause/force-stop recovery, sustained FPS/frame pacing, CPU/GPU time, VRAM, thermals, battery, touch and visual acceptance remain pending. No APK was exported; all 17 final release gates remain closed.

## Android-first animation asset pipeline correction (2026-12-18)

- A Godot 4.8 runtime diagnostic found only two animated bone paths in each imported hero FBX (LeftShoulder and RightShoulder), although the source armature contains 20 bones and the Blender authoring script defines arm, forearm, hand, chest and spine poses.
- Root cause: the derivative Blender generator called set_pose() before scene.frame_set(). Blender frame evaluation could overwrite the requested pose before keyframe_insert(), so FBX clip names existed while most intended bone motion did not reach Godot.
- Corrected the additive Godot generator to evaluate the destination frame first, apply the authored pose, then insert keyframes for every pose bone. The original Unity/Blender generator, original master .blend and original FBX assets are not modified.
- Added a dedicated Blender 5.2.5 checksum-verified workflow to regenerate only Godot derivative hero/environment FBXs and its derivative .blend. It hash-checks protected original Blender/Unity source files before and after generation.
- Godot runtime acceptance requires at least eight upper-body bone/facial tracks per hero, a live attack state while locomotion continues, and successful restoration to locomotion. Blender metadata alone is not proof that the imported FBX contains the tracks.
- The earlier green 260-test run #50311851837 predates the stricter animation threshold. The stricter source-only run #50313523811 correctly failed because imported upper-body tracks were incomplete. This is not marked accepted until regenerated FBXs pass Godot import and runtime tests.

## Gameplay acceptance still pending

| Area | Required evidence |
|---|---|
| Hero rig and animation | Verify all four original FBX skeletons, skinning, imported clips, materials, scale and animation transitions in Godot; validate playback in runtime |
| Movement and camera | Test all directions, slopes, ledges, orbit/zoom/camera collision, dodge, jump and pause/resume |
| Jolt physics | Regress character floor/slope movement, terrain collision, SpringArm collision, projectile contacts, enemy knockback and save/restore |
| Combat and weapons | End-to-end weapon-specific movesets, combo buffering, attack windows, ranged hits, perfect parry, hit reactions and finishers |
| Transformations | Four unique visual identities, bespoke animation/camera/effects/audio, skip-safe restoration and distinct form gameplay |
| Enemies and bosses | Rigged original assets and runtime population across five regions are integrated; detailed navmeshes, AI/play feel, bespoke arenas, signature VFX/audio, phase/reward balancing and device QA remain |
| Quests and NPCs | 13 rigged NPC assets and five-region population are integrated; pause-safe dialogue/accept-decline code exists; complete quest chains, merchant buy/sell/trainer sessions, authored service interiors and touchscreen QA remain |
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


Run #31 and #94 remain historical Android artifacts only. Run #135 is the latest verified source-only build; 28 rigged actor scenes and five live region populations are now covered by headless CI, but those assets have not been packaged into a new APK or tested on device.


## Latest gameplay ports (run #94 verified)

- Enemy AI port contains all ten archetype profiles and distinct movement/attack behavior; boss AI has source-matched attack patterns, telegraph indicators, phase scaling, stagger cancellation and defeat signals.
- Combat tuning centralizes per-weapon combo/hit geometry, stamina/dodge/parry timing and bow projectile ballistics.
- Eight energy-ability execution branches now include transformation/progression damage multipliers, dash invulnerability, piercing/knockback, forward arc, ground/radial area centers and visible delayed-impact telegraph.
- Actions run #94 completed source validation, .NET C# build, Godot import, **131 passed / 0 failed**, Android ARM64 export and APK integrity verification. Run #94 also fixes player-scene component references, adds the shared PlayerInteractor contract, region gate/spawn point ports, and World shrine map behavior. The 131 checks are smoke/save/contract tests, not a full playable QA run.

## Actual art/content state from run #94 package audit

- Historical run #94 packaged exactly eight imported original FBX art resources: four hero transformation rigs and four Verdant Reach environment/collision resources. The later 16 region FBXs and 33 actor FBXs were validated by source-only runs and were not packaged.
- The historical run-94 package has no base-form hero, enemy, boss or NPC art; 33 actor rigs were added later and validated in source-only runs but were not exported.
- The historical run-94 package predates the four additional region environment kits; run #135 verifies them in source-only Godot scenes, not in an Android package.
- No game music or sound-effect files were found in the APK.
- `WorldRegionLoader`, `RegionSceneCatalog`, `IWorldRegionScene` and `RegionPopulationComposer` now stream five region environment scenes and populate each with its rigged enemy/boss/NPC assets; candidate art and actors are validated before readiness/commit. Detailed interiors, navmesh and physical-device streaming tests remain.
- `WorldBuilder` loads original regional LOD/collision assets and calls the same live population composer validated in runs #173/#202. This is a verified base environment and actor population foundation, not a completed open world or measured device performance result.
- Enemy/boss/NPC/merchant models and initial population are integrated; five added bilingual side quests now pass end-to-end event/reward tests. Authored service interiors, chests, doors, moving platforms, traps, secrets, longer regional quest chains and full end-to-end interaction QA remain partial.
- Debug APK size must not be interpreted as a completed AAA content package. See APK_CONTENT_AUDIT_RUN94.md.

## Latest completed no-APK source validation (2026-12-17)

- [Godot Actions run #173](https://github.com/dockit9-ux/create-the-game-here/actions/runs/50006223035) passed on commit `bbaeb3eb`: 240 Python tests, Godot 4.8 Mono/.NET 10 build, resource import, generated-scene assertions and **201 Godot C# tests / 0 failures**.
- Godot generated 4 hero scenes, all 5 region art scenes and 33 actor scenes (10 enemies, 5 bosses, 13 NPCs, 5 merchants). All actor rigs passed skeleton/skinning/clip import checks; each merchant has 11 animations.
- The same WorldBuilder population path passed in five region roots: 30 enemy spawn instances, 5 regional bosses, 13 NPCs and 5 original shopkeepers. The five shopkeeper scenes loaded their skinned rigs and passed the merchant animation contract.
- Every additional region passed LOD0/1/2 and original terrain-collision checks. The final CI guard verified that no APK was packaged.
- These results demonstrate source/import/headless population validation only. Final visual review, complete world/story, device performance and Realme X2 Pro QA remain pending.

## Historical no-APK validation — active weather, five regional quests (2026-12-17)

- [Godot Actions run #202](https://github.com/dockit9-ux/create-the-game-here/actions/runs/50037121420) on commit `d509c5b4` passed: 240 Python tests, Godot 4.8 Mono/.NET 10 solution build, complete resource import, **207 Godot C# tests / 0 failures**, and final no-APK assertion.
- Tests passed for all five bilingual regional side quests using discovery/resource/campfire/mechanism signals; rewards are claimed through the quest service. The Verdant side quest also reconciles an objective location discovered before the quest was accepted.
- Regional GPU particle profiles passed rain/snow/Rift storm/clear switching and bounded budget assertions. Current code also covers blizzard, volcanic ash/embers, fog/toxic mist, wind and heat haze.
- Candidate region atmosphere/particles remain dormant until WorldRegionLoader commits the scene; only the committed region advances shared world time and emits weather.
- Headless shutdown still prints resource/renderer/Jolt RID teardown diagnostics after the 207 assertions. These do not fail this validation job, but cleanup is still tracked and no device performance acceptance is implied.

## Historical no-APK acceptance — run #202 (2026-12-17)

- [Run #202](https://github.com/dockit9-ux/create-the-game-here/actions/runs/50037121420) passed on `d509c5b4`: 240 Python tests, Godot 4.8 Mono/.NET 10 build, resource import and 207 Godot C# tests / 0 failures.
- The five bilingual side quests are tested end-to-end through their actual location/resource/campfire/mechanism signals and their rewards are claimed. Discovery-before-acceptance is explicitly covered.
- Regional GPU weather rain/snow/Rift storm/clear transitions and bounded particle budgets passed. The code also supports blizzard, volcanic ash/embers, fog/toxic mist, wind and heat haze.
- Candidate region atmosphere/particles do not progress or emit until the asynchronous world transition is committed; the committed region becomes the single world clock/weather driver.
- No APK export occurred. Renderer/Jolt teardown diagnostics after test completion remain tracked; no Realme X2 Pro device performance or visual acceptance is implied.

## Latest no-APK acceptance — run #212, durable quest history (2026-12-17)

- [Godot Actions run #212](https://github.com/dockit9-ux/create-the-game-here/actions/runs/50039504459) passed: 240 Python tests, Godot 4.8 Mono/.NET 10 solution build, complete resource import, **209 Godot C# tests / 0 failures**, and no-APK assertion.
- Five regional side quests were completed using actual world events that occurred before and after quest acceptance. Signal-history save/restore and the actual disk `SaveSlot`/`LoadSlot` roundtrip both passed.
- `QuestService.AddProgressBySignal` now persists a capped count per world signal, debounced through `SaveService.RequestAutosave`; accepting a quest reconciles the stored event counts. Legacy one-shot discoveries/mechanisms use world-state backfill where available.
- The two exact known Godot 4.8 headless EditorSettings Android-setting shutdown messages are whitelisted; any other import error remains fatal.
- This does not reconstruct historical resource event counts from old Unity saves that never stored them. Legacy files are retained and migrated, and existing world discovery/mechanism state is backfilled; device lifecycle and long-session persistence tests remain pending.

## Historical no-APK acceptance — run #212 (2026-12-17)

- [Run #212](https://github.com/dockit9-ux/create-the-game-here/actions/runs/50039504459) passed 240 Python tests, the Godot 4.8 Mono/.NET 10 solution build, full resource import, **209 Godot C# tests / 0 failures**, and the final no-APK assertion.
- `QuestService.SignalHistory` now records events even before a quest is active; quest acceptance reconciles objective progress, and changes request the existing debounced autosave.
- Tests passed for all five regional quests with pre-acceptance events, QuestSnapshot capture/restore, and the actual SaveService disk slot save/load roundtrip.
- The two exact headless EditorSettings Android-setting diagnostics are the only import-shutdown errors allowed; any other or duplicate error remains fatal.
- Older Unity save files cannot reconstruct generic historical resource events they did not store; safe world discovery/mechanism backfills are used, source files remain retained, and phone/process-lifecycle tests remain pending.

## Run #225 — real Unity schema-v8 fixture migration (2026-12-17)

- Godot no-APK validation [run #225](https://github.com/dockit9-ux/create-the-game-here/actions/runs/50043075542), commit `e99b968f`: **240 Python tests**, Godot 4.8 Mono/.NET 10 build, resource import, and **211 Godot C# tests / 0 failures**. The no-APK assertion passed.
- Added `godot/tests/fixtures/unity_save_schema_v8_full.json`, a representative Unity `GameSaveData` schema-v8 fixture using the original field names and nested Vector3/Quaternion, inventory-stack, upgrade and quest-objective structures.
- A Godot test now writes the fixture to an isolated legacy slot path, calls the real `SaveService.LoadSlot(3)` migration path, verifies player position/rotation, level/XP/attributes, exact saved Health/Energy/Stamina, weapon/armour upgrades, inventory, 30-node skill IDs, transformation unlocks, active/completed quests, defeated bosses, discovered regions/locations, shrine travel activation, persistent world flags and mobile settings.
- The same test confirms the source legacy file is retained, a new checksummed Godot envelope is written, and the converted slot can be loaded again. It backs up and restores any pre-existing test paths and all live service snapshots after the test.
- The fixture exposed that equipment/skill maximum recalculation could inadvertently heal/refill a legacy player during migration. `ImportUnitySave` now recalculates maximum resources then restores the exact saved absolute Health/Energy/Stamina values, clamped only by the resulting maximums.
- This remains a headless regression test, not proof of Android process-kill, cloud backup or long-session lifecycle acceptance. No APK was exported.

## Latest cinematic presentation and combat feedback — run #281 (2026-12-17)

- [Godot no-APK validation run #281](https://github.com/dockit9-ux/create-the-game-here/actions/runs/50066935406), commit `f113f5c1`: source validator, all 86/9 inventory audit checks, 240 Python repository tests, Godot 4.8 Mono/.NET 10 build, resource import, **218 Godot C# tests / 0 failures**, and the final no-APK assertion all passed.
- The main menu now stages the preserved Verdant Reach LOD0 and original Rift Awakening hero FBX in a 3D scene with a slow camera move, filmic/fog/glow lighting, five ancient-source lights and a bounded GPU mote layer. Decorative meshes/particles are additive presentation only; they do not replace source hero or environment geometry.
- The opening cinematic now uses the original imported hero and Verdant Reach environment in a 3D SubViewport, animated camera movement, five source lights, atmospheric motes and five Arabic/English story captions. Its skip path transitions through a fade to gameplay.
- Four form-specific transformation profiles now drive different aura colours, camera orbit/FOV, ring expansion, lighting and bounded particle bursts. Reveal callbacks use the corresponding original Blender/FBX signature clips; the cinematic restores camera/input state on completion or skip.
- AudioManager now creates original procedural adaptive score, regional/weather ambience and 15 synthesized event cues through separate Music/SFX/Ambience streams. Hooks cover menu/opening/exploration/dialogue/combat/boss/transformation, combat attacks/impacts/critical/parry/dodge/abilities, UI, NPC dialogue, world interactions, discoveries, quest completion, boss phase and boss defeat.
- Confirmed enemy hits now create floating 3D damage numbers with stronger critical presentation. Third-person camera impacts are short, return to their authored rest pose, are reduced by the existing accessibility setting, and are stopped before transformation camera choreography takes ownership.
- BossReady now triggers a localized boss encounter banner and boss score; phase changes reinforce the boss cue, and removing the last boss restores the exploration score.
- These changes are presentation/system foundations, not final AAA content acceptance. The procedural score is not a substitute for final composed/licensed music and recorded SFX/voice; the five base regions still need authored interiors/props/nav, the narrative needs full quest/story arcs and final cinematic content, and all art/audio/touch/performance must be reviewed on the Realme X2 Pro.
- Headless shutdown still reports non-fatal EditorSettings/PhysicsServer/renderer/Jolt teardown diagnostics after the 218 passing assertions. They remain tracked; no claim of zero runtime errors or device stability is made.
- Unity source parity remains **0/86 runtime and 0/9 Editor tools accepted as complete**. The project release manifest still has 16 false gates; no Android APK was exported.


## Latest NPC dialogue presentation — run #290 (2026-12-17)

- [Godot no-APK validation run #290](https://github.com/dockit9-ux/create-the-game-here/actions/runs/50069657082), commit `6d8b0c3a`: source validator, 86/9 source-inventory audit, 240 Python tests, Godot 4.8 Mono/.NET 10 solution build, complete resource import, **220 Godot C# tests / 0 failures**, and final no-APK assertion all passed.
- NPC dialogue now uses a pause-safe typewriter reveal for Arabic and English lines. The first tap completes the current sentence; the next tap advances. Closing the session cancels the reveal tween and restores the original game pause state.
- The dialogue panel now displays the actual Blender-derived, rigged NPC scene in an independent 3D viewport with a dedicated camera, key/rim lights and Talk animation. The portrait is omitted rather than replaced by a placeholder if the original NPC scene is unavailable.
- CI now checks that all catalogue NPCs have their original rigged portrait scenes available. This is resource and code acceptance; the portrait framing, text shaping, touch size and animation appearance still need visual review on the Realme X2 Pro.
- The typewriter/portrait additions do not change NPC dialogue data, quest acceptance/progression or save format. The narrative itself, full voice acting, story branching and final cinematic arcs remain incomplete.
- Headless shutdown renderer/Jolt/ObjectDB resource diagnostics remain tracked. No APK was produced; the 17 final release gates remain false and Unity source parity is still 0/86 runtime + 0/9 editor tools accepted as complete.

## Latest verified no-APK Android-first pipeline — run #50318203387 (2026-12-18)

- [Godot source-validation run #50318203387](https://github.com/dockit9-ux/create-the-game-here/actions/runs/50318203387), commit `caa7f772`, completed successfully. It passed **313 Python repository tests**, Godot 4.8 Mono / .NET 10 C# solution compilation, immutable Unity/Blender source verification, the 86-runtime/9-editor inventory audit, all 16 additional-region FBX checks, Godot resource import, **260 Godot C# tests / 0 failures**, and the explicit no-APK assertion.
- The four regenerated Godot hero FBXs now import an upper-body animation filter with **8 actual bone-track paths per form**. All four forms passed the named-track coverage contract (spine/chest, both shoulders, both upper arms and both lower arms), original rig/material checks, Attack_Light state playback, locomotion movement remaining active during the attack, and return to locomotion.
- The root animation-art defect was fixed in the separate Godot Blender derivative generator: evaluate the destination frame first, apply the pose second, then insert keyframes. A Blender 5.2.5 checksum-verified asset workflow regenerated only the Godot derivative FBXs and .blend; the original Unity/Blender sources remained byte-identical.
- Asset transfer records now classify the 57 FBX files truthfully: **49 unchanged Godot copies** remain byte-identical to Unity sources, while **8 Godot-only derivatives** (four hero forms and four Verdant Reach LOD/collision assets) are independently verified by their new blob hashes. All 57 original Unity source hashes remain pinned and unchanged.
- Godot import generated **25 procedural mobile PBR texture sets** across the five biomes, using packed ORM (R=AO, G=roughness, B=metallic), ASTC 6x6 Albedo/ORM and ASTC 4x4 normal maps. The import logs also confirm assignment of mobile water, wind foliage, map-backed PBR and triplanar terrain materials to the source-derived regional scenes.
- The new water shader compiled during the successful import. It adds depth-based color absorption, a bounded one-sample screen refraction approximation and procedural shore/crest foam; its material uses dielectric metallic=0 rather than the previous high-metallic water preset. This remains pending visual review and real-device GPU/frame-time profiling.
- WorkerThreadPool autosave serialization/checksum/durable file-write and the slot roundtrip test passed in the same 260-test run. The runtime helper also exercises recovery from a deliberately corrupted primary slot using the staged backup.
- The run created **no APK**. The 17 full-game release gates remain false; source parity remains 0/86 Unity runtime scripts and 0/9 Editor tools accepted as fully equivalent. No Realme X2 Pro installation, FPS/frame pacing, GPU time, memory, thermals, battery, touch or long-session stability measurements are available.
- Headless shutdown still reports **866 resources in use**, 352 DummyRenderer material RIDs, 2 shader RIDs, 33 mesh RIDs and 90 scene-instance RIDs. These are tracked as unresolved shutdown diagnostics; this run does not meet the zero-leak requirement.



## Run #25 Blender expansion and asynchronous LOD0 streaming implementation (2026-12-18)

- Active Android-first branch: `feature/aaa-animation-tree-and-four-tier-mobile-quality`; asset-generation commit: `977b6fdc`.
- Blender 5.2.5 run [#25](https://github.com/dockit9-ux/create-the-game-here/actions/runs/50378481831) passed the additive pipeline: 80 FBX outputs across four expanded regions, comprising 64 individual LOD0 cells, 12 HLOD LOD1/LOD2 meshes and 4 terrain-collision exports. All 11 protected original Blender/FBX files stayed byte-identical.
- Godot implementation commit [`6e80cb6`](https://github.com/dockit9-ux/create-the-game-here/commit/6e80cb63ead194b15fa827e62e59f8fbd1b0561c) adds `RegionalEnvironmentChunkStreamer`: threaded PackedScene requests, main-thread instantiation, WorkerThreadPool distance planning over immutable snapshots, 54 m prefetch, 64 m unload hysteresis, bounded concurrent loads and stale-generation rejection. Resident LOD1/LOD2 HLOD remains available.
- Blender chunk meshes now have cell-centred object pivots and cell-local vertices. This corrects the prior zero-origin pivot arrangement that would undermine distance-based visibility/LOD behavior.
- No-APK run [#678](https://github.com/dockit9-ux/create-the-game-here/actions/runs/50378481818) passed source preservation, 86-runtime/9-editor parity inventory audit, Python regressions and Godot C# solution build. It began before Blender committed the chunk FBXs, so its workflow correctly skipped chunk-dependent resource import and in-engine tests. The new TestRunner assertions cover the 4×4 cell-coordinate map and all 64 imported PackedScene paths; a post-generation validation must pass before this streaming implementation is accepted.
- No APK was exported. Device frame pacing, memory, thermals, visuals and touch play remain separate acceptance gates.


## Run #679 import-gate root cause and correction (2026-12-18)

- Godot's headless importer successfully processed all 137 FBX resources, including 64 unique spatial LOD0 chunks, and generated the five biome PBR texture sets.
- The derived-art plugin nevertheless returned before building scenes because its required chunk-name expression omitted the `EOTR_` prefix. Example: source `EOTR_EmberScar_AAA_Chunk_X0_Y0.fbx`; previous gate lookup `EmberScar_AAA_Chunk_X0_Y0.fbx`.
- Corrected the gate to request the exact Blender manifest filenames and added a Python regression test that rejects the missing-prefix form.
- Runtime acceptance remains pending until the next Godot run creates all derived scenes, imports all 64 PackedScenes, and the C# smoke suite passes. No APK was exported.


## Run #681 follow-up: second chunk filename consumer corrected

Run #681 proved all 64 unique chunk FBXs re-imported, but derived scene construction still built a source path without the `EOTR_` prefix. The required-file gate and the scene-builder stem are now both asserted against the exact manifest convention. The four added region scenes remain unaccepted until run #682 builds them, the 64 PackedScene paths are found by the runtime test, and the full C# suite passes. No APK was produced.


## Run #682 test-contract correction

Run #682 passed C# compilation, full 137-FBX import, generated 4/4 expanded region scenes, 42 derived scenes, 25 ASTC PBR map families and the 64 chunk PackedScene lookup assertion. Four legacy smoke assertions failed because they still required a resident monolithic LOD0 node; the streamed architecture correctly keeps only LOD1/LOD2 HLOD in the resident region scene. The helper now checks this new contract explicitly: no monolithic LOD0, both HLOD levels, collision, and the complete spatial chunk catalog. No APK was exported.


## Hero rig-attached detail layer

The new runtime detail layer adds face/eye elements, layered armour, waist panels and a form-specific GPU-wind cape to the original Skeleton3D. Before acceptance it must compile under Godot 4.8 Mono, import the cloth shader without errors, and pass Python source regressions plus Godot gameplay/save smoke tests. Android frame/thermal and visual review remain open.


### Detail-layer test correction

The first run after adding hero details ran 334 tests: 333 passed and one source test expected side-bone names as literal Attach calls, whereas the implementation iterates a bone/side pair table. The regression now checks that table. The runtime layer also rejects repeat application when an EOTR_AAA attachment already exists. Godot compilation/import/smoke verification is pending.


## Ambient wildlife implementation (pending run #691)

Every region now attaches one biome-specific bird flock through a MultiMesh and GPU wing-animation shader. C# and Python tests assert that its count scales with Android quality, weather affects its flight profile, one flock uses no rigid-body/node-per-bird simulation and all five region species identities are selected. Target-device frame-time, visibility distance and thermal cost remain unmeasured; this does not close full animal-ecosystem requirements.


## Ambient wildlife audio (pending run #692)

Procedural bird chirps are mixed into the existing Ambience generator using the current ambience slider and region-specific frequency profiles. Weather changes call cadence and loudness. The implementation must pass repository tests, C# compile, Godot import and gameplay/save smoke tests. Final recorded bird calls and physical-device audio balance remain open.


### Ambient bird-call test scope correction

Run #692 ran 343 source tests; 342 passed and one new test incorrectly prohibited any `new AudioStreamPlayer` inside AudioManager, which already owns four generator players for all existing audio buses. The test now scopes the prohibition to the bird-call mixer code and verifies it writes to the existing Ambience playback buffer. The next run must complete C# compile, import and headless smoke tests.


## Procedural tree branch/crown upgrade

Streamed trees now use a trunk batch, a biome-specific branch batch and a crown batch. Source tests assert branch/crown profiles for all biomes. This change must pass source tests, C# compilation, full Godot import and gameplay/save smoke tests. Device frame-time, overdraw, thermal load and shadow acceptance remain open; no APK export.


### Branch/crown runtime assertions aligned

The Godot runtime test now asserts all five biome branch-count profiles and updated crown cluster counts after the tree silhouette expansion. This removes the stale Verdant expectation from the previous five-cluster canopy.


## Drowned Mire settlement interior dressing (pending Blender generation)

Added an additive interior pass for six village huts and four Reedwater Landing huts. Source tests assert actual door/window gaps and room set dressing. The Blender 5.2.5 workflow must re-export the 80 region FBXs, keep the original source hashes identical, then Godot must re-import and pass its region scene/gameplay checks. The interiors are visual geometry; building collision and navmesh walkability remain open.


## Hero cloth/weather refinement

Only a back mantle and five-panel waist cloth are added to the original skinned hero. The original Blender face, armour, weapon and form ornaments are not duplicated. Cloth is attached to Chest/Hips and updated through a separate weather-wind group with no player self-bend. Accept only after source tests, Godot compile, import and gameplay/save smoke pass. Android visual, FPS and thermal acceptance remains open.


### Run #698 compile failure and correction

The initial hero cloth weather patch placed its new `foreach` loop outside `UpdateFoliageWind()` because an existing method-closing brace was left before the insertion. The compiler reported syntax/scope errors in `RegionalWeatherFx.cs`; the brace is removed so the cloth update is inside the existing method. No export occurred. The next run must pass C# compilation before proceeding.


## Drowned Mire architecture collision (pending run #700)

The original terrain-collider asset now includes a simplified static collision mesh for Drowned Mire hut wall/door/window frames, open door leaves, platforms, posts, roofs, dock and boardwalks. Importer metadata and C# acceptance require 100+ source architecture components plus actual StaticBody3D and CollisionShape3D nodes. Navigation mesh and device traversal remain separate acceptance requirements.


### Blender collision join correction (pending run #28)

Run #27 stopped before FBX validation because copied collision meshes were renamed after linking and did not register in Blender's name-based view-layer lookup. The generator now names objects first, refreshes the layer, and asserts all collision sources are visible before joining. Original hashes and the 80-FBX manifest must pass again before acceptance.


## Four-region static architecture collision (pending run #701)

The existing terrain-collider FBX for each expanded region now also contains filtered static architecture, not only ground. Minimum source counts: Ember 50, Frostveil 70, Drowned Mire 100, Hollow Citadel 80. Blender checks each manifest count and original-source integrity; Godot imports the combined geometry as static trimesh collision and tests all four collision PackedScenes, metadata and live physics nodes. Dynamic foliage, water, portal effects, crystals and small visual props remain excluded. This does not prove baked navmesh, NPC pathing, traversal of every stair/ramp or on-device physics quality.


### FBX collision metadata and runtime scene-state verification

Collision FBXs now carry component counts in custom properties and node names. Godot's import plugin reads both channels; runtime tests inspect StaticBody3D/CollisionShape3D in PackedScene.SceneState, in addition to metadata counts. Accept only after fresh Blender assets are present in the workflow checkout and Godot import/gameplay tests pass.


### Collision PackedScene serialization correction

Run #705's runtime test found zero StaticBody3D/CollisionShape3D nodes in the imported PackedScene.SceneState even though the post-import callback generated them. Root cause: the new child nodes were not assigned Owner, so they were not saved to the imported scene. The importer now assigns Owner=root to mesh/body/shape nodes after parenting, and Python source tests enforce that ownership. Acceptance requires a fresh C# compile, resource import and the all-four-regions gameplay collision test.


## Run #706 — four-region collision persistence passed

- 355 repository/source tests passed.
- Godot 4.8 Mono C# restore/compile passed.
- 80 additive FBX manifest and integrity checks passed.
- Full Godot resource import passed.
- 268 gameplay/save assertions passed.
- Each of the four new region collision PackedScenes contains exactly one persisted StaticBody3D and CollisionShape3D:
  - Ember Scar: 141 architectural components / 50 minimum.
  - Frostveil: 121 / 70.
  - Drowned Mire: 139 / 100.
  - Hollow Citadel: 125 / 80.
- No APK was exported.
- Remaining warning: headless RendererDummy shutdown reports 1,588 ObjectDB instances, 90 scene-cull RIDs, 352 dummy materials, 33 dummy meshes and 2 dummy shaders. The exact same counts occurred in run #699 prior to this collision change. These are not declared fixed; a zero-leak release gate and device memory/thermal validation remain open.


## Regional navigation implementation (pending run #708)

A runtime NavigationRegion3D is built from the existing static collision for each region. The region loader waits for asynchronous bake completion, non-empty polygon count and NavigationServer map/region synchronization. Enemy NavigationAgent3D is now wired for ground chase, ranged retreat, patrol and roaming; raycast avoidance remains a fallback and flying archetypes retain 3D steering. C# runtime acceptance includes a static floor bake and a cross-floor path query. Full five-region paths, authored bridges/stairs, interior navmesh, NPC routes and device baking cost are still pending.


### Run #708 navigation build correction

Run #708 passed the Python/repository tests and restore, then C# compilation found that `NavigationServer3D.MapGetIterationId` and `RegionGetIterationId` return `uint`, not `int`. The builder now uses `uint` for both values. No import, navigation bake or gameplay smoke occurred in #708. Fresh run required.


### Run #709 nav path test diagnostics added

Run #709 compiled and imported successfully but finished 268 passed / 1 failed because the new navigation bake/path acceptance returned false. The bake emitted Recast warnings that agent height/radius/climb values were quantized to cell units; the test did not log polygon count, synchronized iterations, projected endpoints or path length, so the precise failing condition was not visible. The next patch aligns Recast values to voxel units and adds `MapGetClosestPoint` projection plus explicit diagnostics. Navigation/path acceptance remains pending.


### Run #710 — navigation map registration diagnostic

Run #710 passed source tests, C# compile, FBX validation and import but navigation path test still failed: the resource held 2 polygons and map/region iteration IDs were 1, while `MapGetClosestPoint` returned origin for both endpoints and path length was zero. The test now checks that the region RID is actually present in `NavigationServer3D.MapGetRegions`, records `RegionGetClosestPoint`/`MapGetRandomPoint` diagnostics, and explicitly binds the region to the World3D default navigation map. Navigation is not accepted until the next run returns a nonempty cross-floor path.


### Run #711 harness compile correction

Run #711's compile caught one invalid diagnostic call: `TestRunner` inherits Node, so it cannot call `GetWorld3D()`. The harness now reads `region.GetWorld3D().NavigationMap` from its NavigationRegion3D instance. No bake/path test ran in #711.


### Run #712 — map rasterizer configuration correction (pending #713)

Run #712 diagnostics: nav mesh resource contained 2 polygons; region RID was registered in the single active World3D map; map and region iteration IDs were 1. Region-level closest points correctly returned (-6, 0.5, 0) and (6, 0.5, 0), while map-level closest points and random point returned (0,0,0), and map path had 0 points. Godot 4.8 documents that map rasterizer cell size and cell height must match the NavigationMesh values. Both runtime builder and acceptance test now set the shared world map cell dimensions to .50/.25 m before region registration. The next run must prove map-level closest points and nonempty route. No APK.


### Run #713 — active navigation map check (pending #714)

Run #713: source/compile/import passed; 268 gameplay/save checks passed and the nav path check failed. Diagnostics showed map cell size=.50 m, cell height=.25 m, region registered=True, map region count=1, world map matched, resource polygon count=2, region-level nearest points=(-6,0.5,0)/(6,0.5,0), but map closest/random point were all zero and path length 0. The map is now explicitly set active in both runtime builder and test; the next log includes MapIsActive.


### Region enable/layer diagnostics (pending #715)

After #714, map active=true, cell sizes matched, map had 1 registered region, and map iteration IDs were nonzero, but map closest point/random point stayed zero. Runtime builder and test now explicitly enable the region and set navigation layer bitmask 1 at the NavigationServer level. The test records RegionGetEnabled, RegionGetNavigationLayers, RegionGetRandomPoint, MapGetClosestPointOwner and map up direction. Route acceptance remains pending.


## Latest verified no-APK acceptance — campaign endings, regional epilogues and Arabic font (2026-12-25)

- Active branch head: `880b39abe01d14a871709e75f878389a6779a3aa` on `feature/aaa-main-campaign-five-region-arc`. These changes are committed to the feature branch and are not merged to `main`.
- Repository Quality Gate [run #51790417710](https://github.com/dockit9-ux/create-the-game-here/actions/runs/51790417710) passed.
- Godot source validation [run #51790417719](https://github.com/dockit9-ux/create-the-game-here/actions/runs/51790417719) passed Godot 4.8 Mono/.NET 10 compilation, preserved Unity/Godot source audit, the additive 80-FBX region batch check, full Godot resource import, static-environment UV2 generation/reimport and LightmapGI importer-setting diagnostics.
- Godot runtime smoke tests: **326 passed / 0 failed**. New tests verify three distinct bilingual persistent campaign endings, the final boss + quest unlock condition, conflict-safe outcome flags, Noto Sans Arabic import/theme assignment and exactly 15 unique, one-time bilingual resident reactions (five regions × three endings).
- Orin's finale choices require defeating `boss.rift_sovereign` and completing `quest.citadel.void_vault`. The selected ending is recorded as one of three persistent flags and its bilingual epilogue appears in the campaign journal.
- Each of five central residents has a different Arabic/English response for each ending. Each of the 15 responses has a separate persistent “seen” flag. Existing regional event and quest reactions remain separate.
- Noto Sans Arabic variable font and the SIL Open Font License are included in the repository. The generated Godot mobile Theme assigns this font as `DefaultFont`; physical-device Arabic shaping, bidi, clipping and layout acceptance remain pending.
- Static environment FBX import settings and UV2 atlas generation/reimport passed. **No LightmapGIData bake or final baked-light visual approval is claimed.**
- No APK was exported. Realme X2 Pro installation, sustained FPS/frame time, GPU/CPU, memory, thermal, battery, touch, pause/force-stop and full playthrough acceptance remain pending.
- Headless shutdown still reports ObjectDB/RendererDummy/Jolt teardown diagnostics: **2,557 ObjectDB instances** and **1,494 resources still in use at exit**, with Jolt and DummyRenderer RID allocations. Cleanup is not accepted as zero-leak and remains open.
- The 17 release gates in `GODOT_RELEASE_ACCEPTANCE.json` remain false until their actual acceptance evidence is recorded.


## Run #51807108123 — Willowhaven Elder Hall FBX imported and runtime collision passed

- Blender Additive Android Region Expansion [run #51806685579](https://github.com/dockit9-ux/create-the-game-here/actions/runs/51806685579) passed on Blender 5.2.5 LTS.
- The additive Willowhaven Elder Hall FBX is committed at `godot/art/verdant_reach/EOTR_VerdantReach_WillowhavenElderHall.fbx`.
- Manifest records 257 authored components before joining, 13,174 vertices, 25,344 triangles, 10 materials and a 2.15 m clear doorway. The input `EOTR_AAA_Region_Expansion_Source.blend` was not modified.
- Godot 4.8 Mono validation [run #51807108123](https://github.com/dockit9-ux/create-the-game-here/actions/runs/51807108123) passed source validation, C# compilation, import of all regional FBX resources, static-environment UV2 reimport and gameplay/save tests.
- The Willowhaven import log confirms the Blender FBX remains visible and receives exactly one static trimesh collider. Runtime acceptance: `importedMeshes=1; pbrSurfaces=10; staticBodies=1; collisionShapes=1; visible=True; trimesh=True`.
- Gameplay/save test suite: **331 passed / 0 failed**. No Android APK was produced.
- Release acceptance gate `original_blender_and_asset_integrity` is now recorded as passed with workflow and manifest evidence.
- Important remaining limitation: headless Godot shutdown still reports 2,557 ObjectDB instances, 1,494 resources, six Jolt shapes, five Jolt bodies and DummyRenderer RID allocations in use at exit. Zero-leak closure is not accepted.
- Navigation across the five regions, final LightmapGI bake/visual approval, final base hero/transform models, complete cinematic/audio delivery, full playthrough, Arabic shaping on hardware, Realme X2 Pro performance/thermal/battery, device acceptance and final Android packaging remain open. `release_ready` remains `false`.


## Latest verified production delta — imported Willowhaven, hero armour, secret endings (2026-12-25)

- Active validation head: `f201bae974ee6e26ca3b5de95b45b6bdfc1723f9` on `feature/aaa-main-campaign-five-region-arc`. Work remains on this feature branch and is **not merged into `main`**.
- Blender asset generation [run #51806685579](https://github.com/dockit9-ux/create-the-game-here/actions/runs/51806685579) passed on Blender 5.2.5 LTS. It regenerated and validated the 80-FBX additive batch for the four expanded regions and generated the Willowhaven Elder Hall FBX without changing the additive Blender source or protected original Blender/FBX hashes.
- Willowhaven manifest: 257 authored components before joining, 13,174 vertices, 25,344 triangles, 10 PBR materials and a 2.15 m clear doorway; source Blender SHA-256 remained unchanged. The imported FBX is 438,524 bytes.
- Godot 4.8 Mono / .NET 10 validation [run #51811073043](https://github.com/dockit9-ux/create-the-game-here/actions/runs/51811073043) passed source validation, C# compilation, all additive region FBX resource imports, environment UV2 preparation/reimport and gameplay/save smoke tests. No APK was exported.
- Runtime evidence for Willowhaven: `importedMeshes=1; pbrSurfaces=10; staticBodies=1; collisionShapes=1; visible=True; trimesh=True`. The Blender FBX remains visible and the post-import pipeline derives its static trimesh collision.
- Godot gameplay/save suite: **333 passed / 0 failed**. It includes the play/skip/restore path for all four transformation cinematics, no-duplicate/restore checks for the three ending shrine effects across five regions, distinct saved ending score states and the Willowhaven imported-geometry/collider check.
- The four hero forms each received 15 bone-attached armour inlays. The actor manifest contains 33 rigged exports (10 enemies, 5 bosses, 13 NPCs and 5 merchants), with 30–38 generated surface-detail pieces per actor and at least 20 deforming bones per actor. This is a material improvement, but **does not yet constitute final art acceptance** for all characters.
- Repository integrity and the 86-runtime / 9-editor-tool / 7-original-test source audit passed in the validation run.
- The run is headless CI only. It does not certify final LightmapGIData baking or visual approval, final character/region art, complete music/SFX/VFX production, Android rendering, device performance or a complete start-to-finish playthrough.
- Headless shutdown remains a release blocker: 2,549 ObjectDB instances, 1,494 resources, six Jolt shapes, five Jolt bodies and DummyRenderer resource/RID allocations were reported. These are not accepted as zero-leak. A verbose teardown diagnostic is being enabled to identify the remaining owners.
- `GODOT_RELEASE_ACCEPTANCE.json` remains `release_ready: false`; only the original Blender/asset-integrity gate is accepted. No final APK has been created or delivered.

## Latest verified no-APK production validation — Ashen Archive key and Void Vault story gate (2026-12-25)

- Active branch: `feature/aaa-interiors-five-region-production`; validated commit: `ab566484ae58586a69a8f386ec8ab8930924555c`. Changes are isolated from `main`.
- Repository Quality Gate [run #51830573111](https://github.com/dockit9-ux/create-the-game-here/actions/runs/51830573111) passed.
- Godot Source Validation [run #51830573095](https://github.com/dockit9-ux/create-the-game-here/actions/runs/51830573095) passed source validation, the 86 Unity runtime / 9 editor tool / 7 original test-source audit, repository regression suite, Godot 4.8 Mono/.NET 10 compile, the additive 80-FBX region batch, full resource import, LightmapGI static UV2 preparation/reimport, retained importer settings and per-mesh override diagnostics.
- Godot C# gameplay/save smoke suite: **345 passed / 0 failed**. Added end-to-end acceptance verifies the Ashen Archive chest grants the unique `item.vault_seal_key`, the Hollow Citadel gate blocks the player until that key is held, the gate opens with a swing animation and disables its physical collision, the saved open state is restored when the gate is recreated, and Veyra's five-objective quest completes only after the door-open signal.
- The quest key's short item alias is mapped to the canonical item ID for save/import compatibility. The archive key and opened gate are delivered through the existing inventory, quest-signal, persistent world-state and save services.
- The run deliberately produced **no APK**. UV2 generation/reimport and LightmapGI import-setting checks are bake preparation only: no `LightmapGIData` bake or visual approval is claimed.
- Headless shutdown still logs detached-node `get_path` errors and 1,494 resources in use. Test assertions passed, but zero-leak teardown is not accepted. The next cleanup investigation remains open.
- This run is source-only acceptance, not physical Android/device or full-playthrough acceptance. Realme X2 Pro FPS/frame-time, memory, thermals, battery, touch, pause/force-stop, Arabic shaping and complete visual/art review remain pending. All 17 release gates in `GODOT_RELEASE_ACCEPTANCE.json` remain `passed: false` except the previously accepted original Blender/asset-integrity gate; `release_ready` remains `false`.

## Latest verified no-APK production validation — legacy quest provenance and story gate (2026-12-25)

- Active branch: `feature/aaa-interiors-five-region-production`; validated commit: `dee860cbc9416dbedc7de70984b283d889f1616e`. This work is isolated from `main`.
- Repository Quality Gate [run #51831802487](https://github.com/dockit9-ux/create-the-game-here/actions/runs/51831802487) passed.
- Godot Source Validation [run #51831802532](https://github.com/dockit9-ux/create-the-game-here/actions/runs/51831802532) passed source validation, the 86 Unity runtime / 9 editor tool / 7 original test-source audit, repository regression tests, Godot 4.8 Mono/.NET 10 compile, the additive 80-FBX region batch, full Godot resource import, static LightmapGI UV2 preparation/reimport, importer-setting retention, per-mesh UV override diagnostics and the no-APK assertion.
- Gameplay/save smoke suite: **345 passed / 0 failed**. The legacy-save test proves that saved unique key ownership, discovered locations and an already-open persistent gate can restore their corresponding quest objectives, while a generic Rift Shard in inventory does **not** prove that it was collected in the Citadel. The missing region-specific objective only completes when its matching Citadel resource-gathered signal is present.
- The Ashen Archive chest still grants the unique Void Vault Seal Key, the physical Hollow Citadel gate remains locked until the key is owned, door opening disables its blocker and is persisted, and Veyra's quest completes only after the door-open event.
- No APK was built. Static environment UV2 generation/reimport and LightmapGI importer diagnostics are bake preparation only; no LightmapGIData bake or final visual lighting approval is claimed.
- Headless shutdown continues to emit detached-node path errors and report 1,494 resources in use. Gameplay assertions passed, but zero-leak teardown is not accepted.
- Realme X2 Pro installation/performance/thermal/battery tests, Arabic visual layout acceptance, complete start-to-finish playthrough, final character and world visual approval, actual baked-light review and final Android packaging remain pending. `GODOT_RELEASE_ACCEPTANCE.json` remains `release_ready: false`; only the original Blender/asset-integrity gate is accepted.

## Latest verified no-APK production validation — original Blender Void Vault gate and mobile PBR import (2026-12-25)

- Active branch: `feature/aaa-interiors-five-region-production`; validated commit: `26f1e8f2e3f974fb7e70437df70c52c1a5a6867a`. Changes remain isolated from `main`.
- Repository Quality Gate [run #51836873500](https://github.com/dockit9-ux/create-the-game-here/actions/runs/51836873500) passed.
- Godot Source Validation [run #51836873448](https://github.com/dockit9-ux/create-the-game-here/actions/runs/51836873448) passed the preserved Unity/Godot source audit, 86 runtime / 9 editor / 7 original test-source inventory audit, repository regression tests, Godot 4.8 Mono/.NET 10 C# compilation, the 80-FBX additive region batch, full resource import, static environment UV2 generation/reimport, LightmapGI importer-setting retention, per-mesh UV override diagnostics and explicit no-APK assertion.
- The Blender Additive Android Region Expansion workflow [run #51834815937](https://github.com/dockit9-ux/create-the-game-here/actions/runs/51834815937) generated and committed two additional original PBR gate props: the gothic Void Vault portal frame and a separate door leaf whose origin is at its left hinge. The original master Blender scene was not overwritten.
- Both FBXs are present under `godot/art/props/`. Godot importer evidence: frame `joined meshes=1; mobile PBR surfaces=6`; leaf `joined meshes=1; mobile PBR surfaces=6`. The generic foliage classifier is disabled for these two props only, preserving their stone/metal/emissive PBR materials while leaving foliage wind treatment enabled for environment assets.
- Runtime acceptance adds a three-shape static collider assembly for the portal jambs/lintel and a separate moving leaf blocker. The opened door remains tied to the unique key, save-state and Veyra quest signals. Gameplay/save suite: **345 passed / 0 failed**.
- The no-export workflow did not build or package an Android APK. UV2 preparation/reimport is not a LightmapGIData bake; baked-light visual acceptance remains pending.
- Headless shutdown still reports detached-node `get_path` errors and **1,494 resources still in use**. All assertions passed, but zero-leak cleanup remains unaccepted.
- No Realme X2 Pro installation, sustained FPS/frame-time, memory, thermal or battery evidence exists yet. Arabic text shaping/layout, final visual quality approval, full start-to-finish playthrough and final Android packaging remain pending. `GODOT_RELEASE_ACCEPTANCE.json` remains `release_ready: false`; only `original_blender_and_asset_integrity` is accepted.

## Latest additive Blender hero-model expansion — generated and source-protected (2026-12-25)

- Active production branch: `feature/aaa-interiors-five-region-production`; generated FBX/manifest commit: `57e075240a62380b867d32b0b2ce20cce184713d`. The four hero forms remain additive outputs under `godot/art/characters/`; existing original Unity and Blender master sources were preserved.
- Blender 5.2.5 LTS hero pipeline [run #51840377804](https://github.com/dockit9-ux/create-the-game-here/actions/runs/51840377804) completed successfully. It generated four hero forms, passed the higher geometry/detail thresholds and verified every protected original Blender/Unity art source hash before committing only the Godot-derived art.
- New manifest measurements:
  - Rift Awakening: 22,558 vertices / 44,480 triangles; 30 sculpted armour pieces; 4 authored cloth panels; 16 hair details; 33 bones; 44 named animation clips.
  - Wildheart Ascension: 24,708 vertices / 48,760 triangles; 30 sculpted armour pieces; 4 authored cloth panels; 17 hair details; 33 bones; 44 named animation clips.
  - Astral Ascendant: 23,126 vertices / 45,608 triangles; 29 sculpted armour pieces; 4 authored cloth panels; 17 hair details; 33 bones; 44 named animation clips.
  - Rift Sovereign: 23,086 vertices / 45,496 triangles; 30 sculpted armour pieces; 4 authored cloth panels; 17 hair details; 33 bones; 44 named animation clips.
- The Blender source now authors curved, closed, UV-mapped, single-bone-weighted armour panels for the cuirass, gorget, ribs, abdomen, shoulders, forearms, gauntlets, hips, thighs, knees, greaves and boots. Each form also receives authored shoulder drapes and split tabard panels. The four existing rigs, weapon sets and animation libraries are retained.
- The updated hero generator workflow now accepts this branch, commits outputs back to the triggering branch instead of a hard-coded legacy branch, and rejects hero assets that miss the new mesh/armour/cloth detail thresholds.
- The concurrent Godot source-validation [run #51840377883](https://github.com/dockit9-ux/create-the-game-here/actions/runs/51840377883) passed its C# build, resource import and **345 gameplay/save assertions / 0 failures** on parent commit `82ec7c28405e40e8b6029efef0318e39425fbc46`. It started before the Blender pipeline created commit `57e0752`; therefore **it does not yet prove that these new hero FBXs were imported or runtime-accepted**. A fresh source-validation run on the new head is still required.
- No APK was exported. This is a substantial model-geometry expansion, not final artistic approval: close-up face/skin/cloth/armour review, in-game animation acceptance, real-device rendering and the full hero visual gate remain pending. Headless shutdown still reports detached-node path errors and 1,494 resources in use; zero-leak cleanup is not accepted.

## Latest verified hero FBX import and gameplay acceptance — four expanded Blender hero forms (2026-12-25)

- Active production branch: `feature/aaa-interiors-five-region-production`; validated source commit: `2eeef6178a3143c2a7ae9333cfb8b6b959642c21`. The branch remains isolated from `main`.
- Repository Quality Gate [run #51842683110](https://github.com/dockit9-ux/create-the-game-here/actions/runs/51842683110) passed.
- Godot Source Validation [run #51842683093](https://github.com/dockit9-ux/create-the-game-here/actions/runs/51842683093) passed:
  - all 508 Python repository/regression tests;
  - Godot 4.8 Mono / .NET 10 C# compilation;
  - all 80 additive AAA regional FBX checks and full Godot resource import;
  - static LightmapGI UV2 generation/reimport, retained importer settings and per-mesh override diagnostics;
  - **345 Godot gameplay/save assertions / 0 failures**;
  - explicit no-Android-binary assertion.
- The four newly generated hero FBXs were each reimported and passed Godot's original hero import policy: **33 humanoid/facial/spring bones, 44 named clips and 6 skinned weapon meshes** for each of Rift Awakening, Wildheart Ascension, Astral Ascendant and Rift Sovereign. Godot then rebuilt all four source-derived character scenes successfully.
- Blender's new geometry manifest records 22,558–24,708 vertices and 44,480–48,760 triangles per form; 29–30 original sculpted armour panels, four source-authored cloth panels, 16–17 hair details and all 44 clips. The Blender generation workflow independently passed and verified protected original Unity/Blender source hashes before committing its Godot-only outputs.
- The asset transfer metadata now records the current hashes and byte sizes for the **eight regenerated Godot derivatives** (four heroes, three Verdant environment LODs and one terrain collider). Original Unity source file sizes and Git blob hashes were left unchanged; the 508-test transfer audit passed.
- No APK was built. This is import/runtime-source acceptance, **not** final visual approval or physical Android acceptance. No LightmapGIData bake or final baked-light review is claimed. Headless teardown still logs detached-node `get_path` errors and **1,494 resources still in use**; zero-leak cleanup remains unaccepted.
- Remaining release blockers include final close-up artistic review and animation approval, final baked-light and visual review, original audio/music/VFX delivery, complete five-region campaign playthrough, Arabic shaping on a physical device, Realme X2 Pro performance/thermal/battery tests and final Android packaging. `GODOT_RELEASE_ACCEPTANCE.json` remains `release_ready: false`.

## Latest verified Blender actor visual expansion — 10 enemies and 5 region bosses (2026-12-25)

- Active production branch: `feature/aaa-interiors-five-region-production`; generated asset commit: `2fa94a6d487cebd9778c056991357237e38fe01c`. Work remains isolated from `main`.
- Blender Rigged Enemy Boss NPC and Merchant Expansion [run #51844569163](https://github.com/dockit9-ux/create-the-game-here/actions/runs/51844569163) completed successfully using Blender 5.2.5 LTS. All **33 original rigged actor FBXs** were regenerated and committed: 10 enemies, 5 bosses, 13 NPCs and 5 merchants.
- The 10 enemies now contain **18 original sculpted, UV-mapped, closed armour panels each**. Their manifest records 12,212–12,642 vertices and 23,964–24,824 triangles each. Archetype-specific plates include predator ridges, heavy siege shoulders, ranger bracers, wraith shards, arcanist sigils, skyrake scales, lurker carapace, guard crests and corrupted-rift plates.
- Each of the five bosses now has **24 original sculpted armour panels and two skinned cloth panels**:
  - Verdant Guardian: root/bark/leaf armour and root drapes.
  - Ember Tyrant: infernal flame pauldrons, molten ribs, lava armour and ash tabards.
  - Frost Warden: glacial crystal plates and mantle panels.
  - Mire Oracle: carapace, oracle scales/fins and veil panels.
  - Rift Sovereign: void armour, wing-blade plates and void sashes.
  Boss manifests contain 14,496–15,026 vertices and 28,416–29,492 triangles each.
- Every sculpted panel is authored in Blender, UV-mapped, closed with recalculated normals and weighted to an existing deform bone. The original 33-actor facial rigs, dialogue/expressions, boss phase clips and gameplay actions are retained by the same source generator.
- The workflow passed generated mesh/clip/hash validation, recorded new Godot derivative hashes for all 33 actor FBXs, and verified **122 protected hero/world/region source files remained byte-identical**. The 57-entry Unity/Godot FBX transfer inventory remains 16 byte-identical files plus 41 regenerated Godot derivatives, with original Unity source hashes and byte sizes preserved.
- The first attempt's two new source-test name assertions were stale; they were corrected before the successful Blender run. The successful run used the corrected assertions and its repository regression suite passed.
- **Godot import acceptance for these newly committed actor FBXs is still pending.** The successful previous Godot run [#51844352578](https://github.com/dockit9-ux/create-the-game-here/actions/runs/51844352578) preceded the actor FBX commit, so it does not prove these new enemy/boss models were imported or tested in-engine. A fresh Godot import/play/save validation is required.
- No APK was built. This is source-generation and asset-integrity acceptance, not final visual approval or physical Android acceptance. The outstanding LightmapGIData bake/review, zero-leak shutdown (1,494 resources still in use), original audio/music/VFX, full campaign playthrough, Arabic hardware shaping, Realme X2 Pro FPS/thermal/battery tests and Android packaging remain release blockers. `GODOT_RELEASE_ACCEPTANCE.json` remains `release_ready: false`.

## Latest verified Godot import/runtime acceptance — all 33 expanded actors (2026-12-25)

- Active production branch: `feature/aaa-interiors-five-region-production`; validated actor asset commit: `2fa94a6d487cebd9778c056991357237e38fe01c`. The subsequent acceptance-record commit is separate; neither is merged into `main`.
- Repository Quality Gate [run #51846583764](https://github.com/dockit9-ux/create-the-game-here/actions/runs/51846583764) passed.
- Godot Source Validation [run #51846583717](https://github.com/dockit9-ux/create-the-game-here/actions/runs/51846583717) passed the 508+ repository regression suite, Godot 4.8 Mono / .NET 10 C# build, 80-FBX five-region batch checks, full resource import, LightmapGI UV2 preparation/reimport, importer setting retention and per-mesh UV override diagnostics.
- Godot's real FBX post-import policy accepted **all 33 newly regenerated actors**:
  - 10 enemy FBXs: each reported 33 bones and 20 clips.
  - 5 boss FBXs: each reported 33 bones and 24 clips.
  - 13 NPC FBXs: each reported 33 bones and 12 clips.
  - 5 merchant FBXs: each reported 33 bones and 15 clips.
- Runtime gameplay/save smoke suite: **345 passed / 0 failed**. Each regional boss also passed the in-game face-driven phase-transition check for jaw and brows in all five regions.
- The 33 new actor FBXs were committed through the branch-local Blender pipeline, and the transfer manifest was updated. All 122 protected original hero/world/region source files remained byte-identical in the Blender workflow; the original Unity FBX source entries remain intact (16 byte-identical Godot copies, 41 regenerated derivatives).
- No Android APK was exported. This is headless import and gameplay-source acceptance, not final visual/art approval, physical Android acceptance or a complete campaign playthrough.
- **Shutdown cleanup remains unaccepted:** this run reports detached-node `get_path` errors and **1,500 resources still in use at exit**. The count is six higher than the previous 1,494-resource report after expanding the actor meshes/material surfaces. Resource/RID ownership must be traced and cleaned before release acceptance.
- Remaining blockers include final close-up character/boss visual approval, actual LightmapGIData bake and baked-light review, original SFX/music/VFX production, full start-to-end five-region campaign playthrough, Arabic shaping on a physical device, Realme X2 Pro FPS/frame-time/memory/thermal/battery testing, zero-leak cleanup and final Android packaging. `GODOT_RELEASE_ACCEPTANCE.json` remains `release_ready: false`.


## 2026-12-26 — latest verified CI checkpoint

- Godot Source Validation [#51958916807](https://github.com/dockit9-ux/create-the-game-here/actions/runs/51958916807) and Repository Quality Gate [#51958916798](https://github.com/dockit9-ux/create-the-game-here/actions/runs/51958916798) passed on branch head `0864fd6b2261fa639c0fd743aa1adb95d212c697`.
- Verified: source inventory audit, Python suite, C# build, 98 regional FBX checks, Godot resource import, static-environment UV2 preparation/reimport and diagnostics, live gameplay/save suite, and no-APK assertion.
- Campaign acceptance covers five real chapter quest/boss/choice links, all three decision routes, irreversible choices, sequential boss gates and slot-3 disk save/load roundtrips. It is not a substitute for a full human playthrough.
- Release manifest: 19 gates; 1 accepted (original Blender/asset integrity), 18 open; `release_ready=false`.
- Still not accepted: actual LightmapGIData bake/visual review, final character/world art sign-off, recorded dialogue/audio, full Unity source parity, full campaign playthrough, Realme X2 Pro testing, Android performance/thermal/battery/lifecycle, and final APK packaging. No APK was exported.
