# ECHOES OF THE RIFT — Godot acceptance tracker

Updated: 22 December 2026. Active work branch: `feature/aaa-full-production-acceptance`. Draft PR #6 remains open and unmerged; do not merge into `main` before full acceptance.

## Verified CI evidence — current checkpoint

| Gate | Latest evidence | Status |
|---|---|---|
| Godot 4.8 Mono / .NET 10 toolchain | Restore and C# compilation passed in source-validation [run #1641](https://github.com/dockit9-ux/create-the-game-here/actions/runs/51157744026). | Passed |
| Preserved source and asset integrity | Unity/Blender source migration audit passed; additive region workflow checks the complete 80-FBX batch and verifies protected original-source hashes remain unchanged. | Passed as an integrity/import check; semantic source parity remains partial |
| Godot resource import | All active Godot resources, including additive region/actor scenes and embedded Arabic font, imported in run #1641. | Passed |
| Gameplay/save smoke suite | **369 Godot gameplay/save assertions passed; 0 failed** in run #1641. | Passed |
| Integrated gameplay vertical slice | Verdant Reach loaded with 194 environment meshes, 12 hero meshes, original hero rig, 6 enemies, 1 boss, 5 NPCs, 1 merchant, 18 interactables, HUD and mobile controls. | Headless scene integration passed; final visual/device acceptance pending |
| Real gameplay interaction loop | The test switched to the original Wildheart FBX form, landed a spear hit that reduced an imported enemy's health, opened/closed original NPC dialogue and opened/closed the merchant ShopService with pause restoration. | Passed for this bounded fixture; not a full combat/campaign playthrough |
| Gameplay scene teardown | The interaction-complete vertical slice captured **655 nodes** and released all of them; zero survivors were reported. | Passed in this headless fixture |
| Native resource shutdown | Run #1641 has no ObjectDB-leak summary, RID-leak summary, leaked-instance records or resources-still-in-use summary; **31 orphan StringNames** remain from imported actor/skeleton/bone names. | Improved; not perfectly clean |
| Android ARM64 APK export | The source-validation workflow explicitly confirms that no APK or Android binary is packaged. | Intentionally not exported |
| Realme X2 Pro installation and device performance | No accepted phone install, sustained FPS/frame-time, CPU/GPU, RAM, thermal, battery, touch or Android lifecycle report. | Pending |
| Full-game production release | Final character art, complete region/interior content, bespoke cinematics, final audio/voice, complete campaign, localization-on-device and full playthrough remain open. | Not release-ready |

Historical run #94 APK SHA-256: `6b5552d36250c50542d2dca7fc7a5fe68da510e358ddc92ecc056776528268fe`. This is not the final game APK.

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
- Unity source parity remains **7/86 runtime and 1/9 Editor tools accepted as complete**. The project release manifest still has 16 false gates; no Android APK was exported.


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


## Additional Unity quest parity closure — December 21, 2026

- Unity `QuestDefinition.cs` and `QuestLog.cs` have been promoted from pending to accepted only after adding Godot runtime assertions for bilingual multi-objective definitions, invalid/null objective filtering, minimum goal counts, reward normalization, Arabic/English journal lines, multi-signal completion, one-time rewards and legacy save recovery.
- This closes two source-parity rows only. It does not claim the whole narrative, complete campaign, all 86 Unity runtime files, all nine Editor tools or the final release gate is complete.


## Quest journal source-parity correction — December 21, 2026

- A bilingual journal runtime assertion found that the Godot implementation omitted each quest's general description. The code now includes title, quest description, objective text/progress and separators in Arabic or English.
- Quest definition parity is accepted. QuestLog parity remains pending until the engine test verifies the correction; the other quest lifecycle/save checks remain in place.


## Verified source parity and imported AAA region batch — December 21, 2026

- Per-file Unity Runtime source parity now has **7/86 accepted** files. Newly accepted rows: `QuestLog.cs` and `WeaponDefinition.cs`; `QuestDefinition.cs` remains accepted. The nine Unity Editor tool rows remain open.
- Blender Additive Android Region Expansion run #50819325182 generated and preserved an additive 80-FBX region batch: 64 spatial LOD0 chunks, 12 HLOD meshes and four terrain/architecture collision meshes. The workflow verified 11 original Blender/FBX hashes remained unchanged.
- Godot no-APK source validation run #50822728751 then built C#, imported the region/actor assets (including all 64 chunk PackedScenes), and passed **321 gameplay/save checks with zero failures**. Its Android-binary absence assertion passed. No APK was created.
- The wider 17 release acceptance gates remain false until all art/audio/campaign/mobile/device requirements have evidence; this successful migration test run is not the final-game release sign-off.


## Startup menu and per-file parity acceptance — December 21, 2026

- Accepted Unity parity rows: **7/86 Runtime files** and **1/9 Editor tools**.
- The Godot startup menu now has a dedicated engine test for save-aware Continue, all eight actions, language event refresh and RTL/LTR direction. The corresponding Unity editor tool `MainMenuSceneBuilder.cs` is accepted.
- Godot source validation #50824805633 passed **322 tests / 0 failures**, including the menu runtime assertion and the 64 additive streamed region chunk scenes. Android export remains locked and no APK was created.
- RendererDummy shutdown still reports native ObjectDB/resource/RID allocations; this is tracked and not represented as leak-free device acceptance.


## Arabic font asset integrated — December 21, 2026

- Added Noto Sans Arabic from the official Google Fonts `ofl/notosansarabic` source, with its SIL OFL 1.1 license stored alongside the font.
- Set it as the Godot project Theme default font and updated `LocaleService` to set both `Control.LayoutDirection` and `Control.TextDirection` for Arabic/English.
- Added a runtime check for Arabic/Latin glyph coverage, non-empty shaped sample bounds and RTL/LTR control direction. Physical-device shaping, clipping, safe-area and all-screen screenshots remain open.


## Arabic font source state — December 21, 2026

The premium UI source row is **partial**: Noto Sans Arabic is embedded under SIL OFL 1.1 and tested in Godot, while physical Android shaping, line-wrap, input caret, clipping and safe-area screenshot acceptance remain unverified.

## Regional procedural score signatures — Godot 4.8 Mono runtime verified (December 21, 2026)

- The adaptive score now has five distinct exploration signatures: region-specific four-bar chord-root paths, chord voicings, eight-step melodic contours, motif accents, bass-note movement and exploration tempo.
- The five signatures are keyed to Verdant Reach, Ember Scar, Frostveil, Drowned Mire and Hollow Citadel. Combat/boss tempo and cinematic state transitions remain independent.
- The Godot runtime assertion compares tempo, harmonic path and melodic contour uniqueness for all five regions, checks regional accent/bass data and verifies negative-step wrapping.
- Godot Source Validation run #50847996303 passed **325 gameplay/save assertions / 0 failures**, including the five-region music signature test. The Android-binary absence assertion passed; no APK was created.
- Scope boundary: this is an original adaptive procedural score layer, not the final recorded/licensed orchestral soundtrack. Composer-authored themes, stems, transitions, mix/master and in-device audio QA remain open.
- Headless RendererDummy shutdown still reports 1,834 ObjectDB instances and 965 resources in use. The gameplay process exits successfully, but leak-free shutdown and device memory/thermal acceptance remain open.


## Active mobile theme, regional score identity and IK — Godot 4.8 Mono run #50847996303

- **325 gameplay/save assertions passed; 0 failed.** The same source-only validation passed repository/source audits, .NET 10 restore and C# compilation, the complete 80-FBX additive region batch check, the Arabic font binary integrity check, Godot resource import, and the explicit assertion that no Android binaries were packaged.
- The generated active theme is `res://ui/themes/eotr_mobile_theme.tres`. `EotrArtPipelinePlugin.GeneratePremiumMobileTheme()` now loads the bundled Noto Sans Arabic FontFile and assigns it as `Theme.DefaultFont` before saving and activating the mobile theme. Runtime acceptance verifies the effective project theme, that exact embedded font instance, Arabic and Latin/digit glyph coverage, non-empty text bounds, and RTL/LTR layout and text direction on Label, RichTextLabel, Button, LineEdit and TextEdit.
- The runtime suite now exercises five distinct *procedural* regional score signatures: each region has its own exploration tempo, chord-root path, chord voicing, melodic contour, motif accents and bass pattern. The five-signature engine assertion passed. This is adaptive synthesized score material, **not** the final authored/recorded soundtrack; the complete audio/VFX gate remains open.
- Both native hand IK chains were tested with the production AnimationTree and pole update active over eight physics frames on all four hero forms. Each measured hand reached its target. The four transformation/weapon/animation checks remained green.
- The no-APK run still reports RendererDummy process-shutdown allocations: 1,834 ObjectDB instances, 965 resources and the logged dummy renderer RIDs. These are not marked resolved or leak-free; actual renderer/device memory, performance and thermal testing remain open.
- Physical Android acceptance remains pending: contextual Arabic shaping, mixed-script line wrapping, caret position, clipping, safe areas and screenshots must still be verified on the Realme X2 Pro. No APK was produced and no phone test is claimed.
- The release manifest remains `release_ready: false`; all 17 master release gates remain open until their own evidence is attached.


## NavigationServer bake/path acceptance fixture — Godot 4.8 verified (December 21, 2026)

- Godot source-validation run #50847996303 passed the runtime navigation fixture after the navigation map and region synchronization diagnostics were added.
- Evidence: NavigationMesh baked 2 walkable polygons; map iteration advanced from 0 to 2; region iteration advanced from 0 to 1; the region RID was registered and enabled on the active World3D map; map rasterizer cell size/height matched the mesh (.50/.25 m); the merged map owned its region sample; a three-point 12 m path was returned; NavigationAgent3D returned a valid three-point path.
- The fixture passed within the **325/325** Godot gameplay/save assertion run. No APK was exported.
- Scope boundary: this proves the Godot 4.8 static-geometry bake/map-query/path API contract on a controlled floor. It does not yet accept the five imported world regions, bridges/stairs, cliffs, cave/interior navmeshes, off-mesh links, NPC route quality or navigation-bake cost on Realme X2 Pro. Those remain open under the five-region world gate.

## Latest no-APK validation — 22 December 2026 (run #1549)

- [Godot source-validation run #1549](https://github.com/dockit9-ux/create-the-game-here/actions/runs/51092175500), commit `4e197f2b`, completed successfully.
- Preserved-source validation, the 86 Unity-runtime / 9 Unity-editor inventory audit, repository regressions, Godot 4.8 Mono / .NET 10 compilation, the 80-FBX additive region check, Arabic-font check and full Godot resource import all passed.
- **341 Godot gameplay/save assertions passed; 0 failed.** All 28 actor fixture tests now pass: 10 enemy rigs, 5 boss rigs and 13 NPC rigs. The generated actor scene now uses the original Blender FBX Node3D root directly instead of nesting it below an additional wrapper; runtime tests verify the rig is in the SceneTree and the imported subtree is released.
- Four actor-related Python regressions are now registered inside the unittest class; the `unittest.main()` guard is at the end of the file.
- The final workflow assertion verified that **no Android binaries or APK were packaged**.
- Headless process shutdown still reports **615 ObjectDB instances**, 5 Jolt shape RIDs, 10 Jolt body RIDs, 183 DummyRenderer materials, 7 dummy shaders, 32 dummy meshes, 168 dummy textures and 32 renderer scene-cull RIDs, plus orphan StringNames and leaked-instance dependencies. This is not accepted as leak-free teardown.
- No Realme X2 Pro install, sustained FPS/frame-time, CPU/GPU time, memory, thermal, battery, touch, Android lifecycle or long-session stability result is implied. The game is not release-ready, and all 17 full-game release gates remain open.

## Headless shutdown baseline — 22 December 2026 (run #1629)

- [Godot Source Validation run #1629](https://github.com/dockit9-ux/create-the-game-here/actions/runs/51140799207), commit `d5cae9fb`, completed successfully with **368 gameplay/save assertions passed and 0 failed**.
- The captured process-exit log for this exact run contains **no ObjectDB-leak summary, no leaked RID allocation summary, no leaked-instance records and no “resources still in use” summary**.
- Godot still reports **31 unclaimed StringNames**, primarily imported Skeleton3D, actor-rig and bone-name identifiers. This is not described as completely clean shutdown.
- This run is a baseline for the recursive generated-region-scene disposal change. It predates the later change that attaches temporary imported FBX/collision fixtures to the active physics SceneTree before release; that later lifecycle change still requires its own successful run.
- The final workflow assertion confirms no APK was exported. No Android device/performance or visual acceptance is implied.

## Latest integrated lifecycle validation — 22 December 2026 (run #1635)

- [Godot source-validation run #1635](https://github.com/dockit9-ux/create-the-game-here/actions/runs/51154596810), commit `ea5e9ad0`, passed C# compilation, repository regressions, the complete 80-FBX region check, embedded Arabic font integrity, Godot resource import and **368 gameplay/save assertions / 0 failures**.
- The real gameplay scene recorded: Verdant Reach environment ready, 194 environment meshes, 12 hero meshes, original skinned hero rig, six enemies, one boss, five NPCs, one merchant, 18 interactables, HUD, touch controls and adaptive boss music.
- The gameplay scene captured 624 nodes and reported **0 surviving nodes** after teardown. Each of the five authored region navigation fixtures and the temporary imported FBX/collision fixtures also reported zero remaining nodes, including the five regional Jolt collision scenes after entering and exiting the physics SceneTree.
- Process shutdown reported no ObjectDB leaks, RID allocation leaks, leaked instances or resources still in use. It still reported **31 orphan StringNames** associated with imported actor rigs, Skeleton3D and bone names; do not claim completely clean shutdown.
- No APK or Android binary was packaged. This is headless source/import/integration acceptance only; final visual art, physical Android behaviour, measured performance/thermal/battery, final music/voice, complete campaign and 17 release gates remain unaccepted.

## Interaction-complete vertical slice — 22 December 2026 (run #1641)

- [Godot source-validation run #1641](https://github.com/dockit9-ux/create-the-game-here/actions/runs/51157744026), commit `7cdfeaab`, completed successfully with **369 gameplay/save assertions / 0 failures**, after C# compilation, repository/source audits, the complete 80-FBX check, Arabic-font integrity and full resource import.
- The Verdant Reach gameplay scene passed with 194 environment meshes, 12 hero meshes, the original skinned hero, 6 enemies, 1 boss, 5 NPCs, 1 merchant, 18 interactables, HUD and touch controls.
- The runtime test executed four real interactions: Wildheart Ascension was switched to and remained the single visible imported form; a `weapon.spear` attack reduced an imported enemy's health; an original NPC dialogue session opened and closed; and a merchant opened and closed ShopService while restoring the game's unpaused state.
- The scene teardown audit captured **655 nodes; remaining=0**. The run's process-exit log reported no ObjectDB, RID, leaked-instance or resources-still-in-use summaries. **31 orphan StringNames** from imported actor/skeleton/bone names remain.
- No APK was exported. This verifies one narrow interaction loop in a headless fixture; it is not final movement/feel/boss balance, full story, full campaign or visual/device acceptance. The release manifest remains `release_ready: false`; all 17 gates remain open.
