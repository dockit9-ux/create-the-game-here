# Godot migration known issues

Updated: 2026-12-26. Active production branch: `feature/aaa-interiors-five-region-production`.

## Toolchain and build acceptance

- Godot 4.8 Stable Mono and .NET 10 are pinned. C# Android export is officially documented as experimental.
- First workflow run failed before source compilation: the old Android setup action requested a removed SDK `tools` package.
- Second workflow run failed before source compilation: the SDK manager closed its licence input early and shell `pipefail` treated the `yes` producer's broken pipe as a fatal error.
- Third workflow run passed Android SDK/NDK installation, official Godot Mono checksum, template download, SDK path configuration and Python source/original-art validation. The first .NET build then exposed one missing final class brace in `WorldBuilder.cs`. It was corrected in the next source patch; a new compile run is still required.
- Godot Actions run #20 passed solution build, Godot import and the C# smoke suite (48 passed, 0 failed), exported an ARM64 APK, and verified archive/manifest/ABI. The managed assembly is confirmed inside the APK. Realme X2 Pro installation, runtime behavior, thermal and performance acceptance remain pending.

## Original art and world content

- Four original hero transformation FBX files, Verdant Reach environment LOD0/1/2 and its terrain collision FBX are copied byte-for-byte from the original repository.
- The original Blender source, generator and art manifest are preserved; the generator is never run during migration.
- Historical run-94 artifacts predate subsequent asset expansion. Current source tree contains 57 Godot FBX resources: four hero forms, 20 regional environment/collision resources and 33 rigged actors (10 enemies, 5 bosses, 13 NPCs, 5 merchants). All 33 actor scenes and five region scenes passed source-only CI import in run #173. This is not final visual/device production acceptance.
- Missing detailed world interiors, props, audio, base-form hero and final material/visual polish are not replaced with capsules or graybox actor meshes. The five base region environments and actor kits are separate derived Blender outputs; the original master Blender source remains unchanged.
- C# enemy/boss logic and the 10 enemy / 5 boss rigged sets are integrated. The WorldBuilder population path spawned and verified 30 enemy placements and five regional bosses across all five regions; AI feel, baked navigation, boss arenas, attack/VFX balance and device QA remain.
- NPC dialogue/catalogue logic, 13 NPC rigs and five merchant rigs are integrated. Run #173 verifies all five NPC/merchant population sets. Merchant controllers load their 11-clip original rigs and open the existing ShopService; complete economy/stock, service interiors, authored shop visuals and touchscreen QA remain.
- The original hero animation clips must be checked after Godot's FBX importer runs; clip names, skeleton binding, materials and scale are not yet runtime-accepted.

## Gameplay parity still incomplete

- Six weapon profiles and combat timing exist. Fully unique animation-driven movesets, weapon sockets, combo trees, aerial/sprint attacks, finishers and production hit effects remain pending.
- Eight techniques have early C# behaviors; their bespoke presentation/audio, full hit rules and form-ultimate interactions remain incomplete.
- Four transformation unlocks/costs/timers, original FBX switching and skip-safe generic entry/exit choreography are authored; unique cinematic sequences and complete form-specific movesets remain pending.
- Five boss records and phase escalation exist; boss models, signature attacks, arenas and runtime acceptance are blocked/pending.
- NavigationAgent3D components exist, but no baked NavigationRegion3D navigation mesh is in the verified original art set.
- Inventory, crafting, equipment, upgrades, six original starter skills, thirteen NPC dialogue records and five additional regional side quests are wired to C# services and tested through their world signals. Merchant buy/sell/economy parity, full loot economy, longer quest chains and runtime balance remain.
- Door/lever/bridge/treasure/resource/campfire/destructible/hazard classes exist; only the original shrine and bridge discovery are connected to the verified Verdant Reach scene.
- Day/night and weather-driven lighting/fog exist. Regional GPU particles now cover rain/snow/blizzard/ash/Rift/fog/wind/heat haze and are profile-tested; wet/snow/ash surface response, original/licensed weather audio, full cloud/sky polish and phone GPU/thermal tests remain pending.
- Three-slot saves, checksum/backup logic and Unity schema-v1–v8 import are authored but unverified on device. Legacy Unity package data-path compatibility requires confirmation.

## Mobile and production acceptance

- Multi-touch joystick/actions/camera, two-finger zoom, left-handed layout, safe areas, control scale, lock-on, sprint and vibration are authored; touch responsiveness needs actual phone testing.
- Quality settings apply 3D render scale, frame cap, shadow mode/distance and environment LOD distances; profiler measurements have not been collected.
- Arabic/English labels and layout direction exist; font coverage, shaping, punctuation and RTL composition need Godot import and Android review.
- FPS telemetry is not a benchmark. GPU/CPU frame times, memory, heat, battery, load times and long-session stability are unmeasured.
- No original finished music/SFX/VFX batch has been confirmed in the checked art directories.

## Strict asset and cost policy

- New assets are authored in Blender derivative source files: 16 regional environment/LOD/collision FBXs and 33 rigged actor FBXs. They are original procedural Blender-authored meshes, not final AAA sculpted art. No external commercial-game assets were copied; original source .blend and original eight FBXs remain unchanged.
- No paid asset services, paid workers, paid runners, TinyFish, payment card, Codespaces or pay-as-you-go service is used.
- Standard GitHub-hosted Actions only; if included free allowance is exhausted, stop instead of enabling billing or overages.


## Run 10 export correction (2026-12-14 audit)

- The run-10 Actions job completed and published an ARM64 APK archive, but its Godot export log contained repeated Export .NET Project errors because godot/EchoesOfTheRift.sln was absent. The APK archive checks only proved ZIP/manifest/ABI integrity; they did not prove that the C# runtime assembly was exported. Run 10 must therefore not be treated as an accepted playable build.
- A Visual Studio solution and explicit solution build were added. Run #11 confirmed the managed assembly is exported; run #20 repeated the process after the pooling/diagnostics changes. The export step fails if Godot logs C# export errors even if the exporter process exits with code zero.
- Jolt Physics is being selected explicitly. It is not accepted for gameplay until movement, camera collision, combat hit tests, terrain collision and save/load regression tests pass under the new physics backend.
- SDFGI, VoxelGI, SSR and volumetric fog are not enabled in the Android Mobile renderer because Godot 4.8 documents them as Forward+-only. Use baked LightmapGI, ReflectionProbe, mobile fog and shader-based effects on Android instead.
- No Realme X2 Pro installation, frame-time, thermal, memory, battery or long-session stability result is available yet.


## Performance subsystem migration (2026-12-14)

- The generic Unity prefab pool now has a Godot C# counterpart and the current EnergyProjectile uses it. Other future effects must opt into the pool by scene key and implement IPooledObject reset hooks when they own timers, hit lists or one-shot state.
- The new diagnostics panel is opt-in and samples engine-provided monitors at 0.5 s intervals. Memory monitors may return zero or be unavailable in some export configurations; treat those readings as informational.
- The pool and diagnostics changes passed run #20's compile/import and C# smoke suite, including the pool-reuse/lease smoke test. No phone profiling, FPS acceptance, or thermal/memory/battery result is implied.


## Latest Android export warnings (run #20)

- Godot emitted a non-fatal message that no project icon is configured. The APK still passed archive/manifest/ABI checks, but the final original game icon remains a presentation task; do not replace it with a fake production logo.
- Godot emitted `EditorSettings not instantiated yet` when querying `export/android/shutdown_adb_on_exit`. This did not stop export and is not evidence of a runtime crash. Review the headless export-settings warning when hardening the workflow.
- No APK install or device profiling has been performed on the Realme X2 Pro / Android 11.


## Latest verified build and dialogue port (run #31)

- Run #31 passed .NET solution build, Godot import, C# smoke tests (48/0), ARM64 export and APK archive/manifest/ABI checks. The managed C# assembly is present in the package.
- The NPC dialogue session port compiles and is included in the APK. It has not yet been exercised through a physical touchscreen session; scene population still awaits original NPC models.
- The non-fatal missing-project-icon and headless EditorSettings messages noted above remain open.


## AI, boss and ability parity update (2026-12-14)

- Unity `EnemyBrain` has now been compared against the Godot C# implementation. All ten original behavior profiles are mapped; distance-tiered thinking, target aggro/disengage, ranged retreat/strafe/LOS, heavy/elite telegraphs, roaming/patrol, flying altitude/bob, ambush burst, corrupted regeneration, avoidance, stagger, and source-aware ranged attacks are present. Production character art and navigation mesh content remain absent.
- `BossBrain` parity now includes source attack selection rules, three attack patterns per regional boss, the original phase thresholds and damage/cooldown multipliers, visible telegraphs, shockwave damage, projectile timing, and cancellation on stagger. Boss assets/arenas and in-world acceptance remain pending.
- The latest ability port scales damage by active form and progression, separates the original attack area centers, implements the original forward arc, applies the Shadow Flash invulnerability window and uses a collision-swept dash, passes projectile pierce/knockback/lifetime and shows the delayed-impact warning. Actions run #75 accepted this code at CI level.
- Latest fully verified APK is run #94: 131 C# smoke checks / 0 failures, ARM64 APK verified, SHA-256 `06e2dc61e52df3d9cc949400ec62086d892d6cf1fcd6480dd944777ffb6ad050`, size 47,074,829 bytes. Physical device installation remains pending.

## Historical complete-package gap confirmed by run #94 archive inspection

- The 47,074,829-byte APK from run #94 is a historical debug build; it predates the additional 16 region FBXs and 28 actor FBXs now in source. Those additions have only passed source-only CI and were not packaged.
- Exactly 8 imported source art FBX resources were found in the archive: 4 hero form rigs and 4 Verdant Reach environment/collision resources.
- Run #94 archive contains no enemy/boss/NPC models, no additional-region environments and no game audio; this is a historical package fact only. Current source contains the rigs/region FBXs, but original/licensed music and SFX remain absent.
- WorldBuilder now streams five region scenes and composes the region population through `RegionPopulationComposer`. Enemy/boss template scenes retain collision shapes only; all visible characters load the original Blender-derived rigged scenes. Detailed shrines/props, interiors, navigation and full interaction loops remain.
- The existing 131 smoke checks do not provide an in-game playthrough or device acceptance.
- The owner explicitly prohibited any new APK work, export or delivery until the complete game passes every master-prompt gate. Historical APKs are evidence only; the Android export workflow is now manual and fail-closed behind 16 acceptance gates.


## Historical no-APK source validation and migration work (2026-12-16)

- Historical run #135 passed 240 Python tests, the .NET 10 solution build, Godot resource import, all 28 actor scene assertions and 201 Godot C# tests / 0 failures.
- The current source tree contains 57 FBX resources: four hero forms, 20 region environment/collision resources, and 33 actor assets (10 enemies, 5 bosses, 13 NPCs, 5 merchants). The original Blender master source remains unchanged.
- Godot Editor generates all 33 actor scenes. `OriginalActorVisual` loads their skinned meshes and AnimationPlayer; CI plays the required clips for every actor (16 enemy, 19 boss, 8 NPC clips).
- `RegionPopulationComposer` is the single population implementation called by `WorldBuilder` and the acceptance tests. CI instantiated its real enemy/boss/NPC/merchant populations in all five source-derived region roots; all five tests passed.
- Five region environment wrappers, original LOD0/1/2 and terrain collision, readiness-gated streaming and transactional gate/shrine travel remain integrated. The loader preserves the saved initial transform, uses authored gate spawn markers and preserves selected shrine travel coordinates.
- This is five-base-environment plus live actor population integration, not a complete open world. Detailed caves/dungeon interiors, populated buildings and service interiors, visible POI props, moving platforms/traps/secrets, baked navigation, patrols/wildlife, complete regional quest chains, original/licensed audio, final base-form hero and visual/material polish remain partial or absent.
- Blender 5.2.5 read-only validation passed for the preserved master source; the region and actor batches are in separate derived Blender outputs.
- A non-fatal headless CI shutdown diagnostic remains (cached DummyRenderer/Jolt resources/RIDs, and an uninitialized EditorSettings ADB setting). Test exit code and assertions pass; shutdown cleanup is tracked separately.
- Release manifest `Documentation/GODOT_RELEASE_ACCEPTANCE.json` still contains 16 required gates and all remain false. Do not enable APK export or mark any gate passed without traceable visual/device/content/QA evidence.

## Historical no-APK source validation and 33-actor integration (2026-12-17)

- Godot source-validation [run #173](https://github.com/dockit9-ux/create-the-game-here/actions/runs/50006223035) passed 240 Python tests, the Godot 4.8 Mono/.NET 10 build, resource import, derived scene assertions and **201 Godot C# tests / 0 failures**. No APK was exported.
- The current source tree contains 57 Godot FBX resources: four hero forms, 20 regional LOD/collision resources across five regions, and 33 rigged actors (10 enemies, 5 bosses, 13 NPCs, 5 merchants).
- Blender 5.2.5 run #7 generated 16 region FBXs and 33 actor FBXs in derivative .blend sources. The original Blender master, generator inputs and original eight FBXs remain hash-verified and unchanged.
- Godot Editor created 4 hero scenes, 5 region scenes and 33 actor scenes. Import validation found 20-bone skinned rigs with the required animation clips; each merchant has 11 clips including Trade, Present_Goods and Restock.
- Runtime population tests passed in all five regions: 30 enemy placements, 5 active regional bosses, 13 NPCs and 5 shopkeepers. Detailed authored world content, final visual art review, quest chains, audio, Arabic font/device review and Realme X2 Pro profiling remain incomplete.

## Historical regional weather and side-quest update (2026-12-17)

- `RegionalWeatherFx` now provides quality-scaled, bounded GPU particle profiles for rain, snow, blizzard, volcanic ash/embers, Rift storms/eclipse, fog/toxic mist, wind and heat haze. The controller follows the player so effects remain local and uses lower particle budgets for Performance/Balanced profiles.
- Every `WorldBuilder` creates its own WorldAtmosphere and RegionalWeatherFx. A candidate region stays dormant while asynchronously prepared; only after WorldRegionLoader commits does it advance the shared day/weather clock or emit particles. This prevents duplicate world-time advancement during overlapping region loads.
- Five additional bilingual NPC side quests are connected to actual discovery/resource/campfire/mechanism signals. QuestService now persists pre-acceptance signal history, reconciles it on quest acceptance, and requests debounced autosave; snapshot and disk roundtrip tests are present.
- Run #202 [Godot no-APK validation](https://github.com/dockit9-ux/create-the-game-here/actions/runs/50037121420) passed 240 Python tests, Godot/.NET build, resource import and **207 Godot C# tests / 0 failed**. No APK was exported.
- Remaining weather acceptance: original/license-cleared thunder/rain/wind audio, wet/snow/ash surface response, high-quality fog/cloud effects and real-device GPU/thermal testing. The current particles are a tested mobile presentation layer, not final AAA visual sign-off.

## Persistent quest-event history and disk save acceptance (2026-12-17)

- `QuestService.SignalHistory` stores event counts independently of active quest sessions. `Accept` seeds objective counts from history; pre-acceptance location/mechanism state also has safe world-state backfill for legacy saves.
- Signal-history changes request the SaveService debounce, and `QuestSnapshot` serializes/restores the event map as an optional backward-compatible property. Legacy Unity save files cannot provide generic historical resource-event counts that were never stored.
- [Run #212](https://github.com/dockit9-ux/create-the-game-here/actions/runs/50039504459) passed **209 Godot C# tests / 0 failures**, including pre-acceptance quest signals, snapshot restore, and actual slot-2 disk save/load verification; no APK was exported.
- Remaining: real Android pause/termination/process-kill validation, old Unity fixture migration for every schema, and long-session data durability on the target device.

## Unity schema-v8 save fixture and resource-preserving migration (2026-12-17)

- `godot/tests/fixtures/unity_save_schema_v8_full.json` represents the original `GameSaveData` JSON field layout, including nested vector/quaternion, inventories, upgrades, active objective progress, discovered locations, world flags and phone settings.
- Run #225 exercises the actual legacy `SaveService.LoadSlot(3)` file path, verifies migrated fields, verifies the original source file is retained, confirms a checksummed Godot slot is written, and reloads that slot. The test safely backs up/restores any existing file paths and runtime service snapshots.
- The fixture exposed that recalculating maximum health/energy after importing attributes and equipment could add resource points to a saved character. Migration now recalculates maxima, then reapplies the exact saved Health/Energy/Stamina values, clamped only to the new maxima.
- [Run #225](https://github.com/dockit9-ux/create-the-game-here/actions/runs/50043075542) passed 240 Python tests and **211 Godot C# tests / 0 failed**. No APK was exported.
- Remaining: target-device pause/process-kill, backup corruption/recovery and long-term mobile file durability.

## Cinematic presentation and combat feedback update (2026-12-17; run #281)

- Main-menu backdrop now uses the preserved Verdant Reach LOD0 FBX and original Rift Awakening hero FBX, with slow camera movement, mobile-bounded ambient motes, filmic/fog/glow environment and five source lights. The 3D stage does not generate a substitute hero or world.
- OpeningCinematic is now a real 3D presentation scene using the original Blender-derived hero/environment, animated camera, a five-source light constellation, motes and five bilingual story captions. It is skippable through a fade transition.
- TransformationCinematicDirector now has four data profiles with distinct aura/secondary colours, camera orbit/FOV, shockwave rings, local light and GPU particle budgets. It calls the original form-specific Blender/FBX technique/finisher clips and restores camera state on completion/skip.
- AudioManager now synthesizes an adaptive score and regional/weather ambience at 22.05 kHz and a 15-cue event bank. It is connected to menu, opening, exploration, dialogue, combat, boss, transformation, attacks, hit/critical/parry/dodge/abilities, UI, NPC sessions, world interactions, discovery, quest reward and boss phases. These are original runtime-generated sounds; they are not final recorded/composed soundtrack, professional voice acting or a substitute for licensed asset delivery.
- Confirmed damage events now create billboarded 3D floating numbers; criticals receive a more prominent size/colour. Camera impulses are damped by the saved ReducedCameraShake preference and cancelled before transformation cinematics. BossReady, phase change and defeat events drive the boss intro banner and adaptive score.
- [Run #281](https://github.com/dockit9-ux/create-the-game-here/actions/runs/50066935406) passed the source validator, all 86/9 audit checks, 240 Python tests, C# solution build, Godot resource import, **218 Godot tests / 0 failures**, and the explicit no-APK assertion.
- A prior CI validator assertion failed because it prohibited all generated meshes in the menu, including light-orb and particle-only presentation. It was narrowed to protect original hero/environment assets and reject substitute hero/world meshes while allowing additive atmosphere. The corrected assertion passed in run #281.
- Remaining: unique final-quality animation graphs and transformation film direction, authored boss arenas and bespoke VFX, original/licensed music/SFX/voice, base hero/PBR/UV polish, detailed towns/interiors/dungeons/props/navigation, complete story arcs, Arabic shaping review, Realme X2 Pro touch/performance/thermal testing and a full start-to-finish playthrough.
- Headless shutdown still reports EditorSettings Android path/shutdown configuration messages, PhysicsServer singleton teardown warnings and cached DummyRenderer/Jolt resource/RID reports after the test assertions pass. These are not being hidden or marked accepted; investigate cleanup and confirm they do not reproduce in a normal editor/device runtime.
- Source-parity gate remains **0/86 Unity runtime files and 0/9 Unity Editor tools accepted as full behavioral parity**. The 16 release gates remain false; no APK was produced.


## Original NPC 3D dialogue portraits and typewriter reveal (2026-12-17; run #290)

- NPC dialogue lines now use a timed visible-character reveal in Arabic and English. The dialogue Tween is configured to continue while the world is paused; the first action completes the sentence, and the following action advances the conversation.
- Dialogue UI loads the existing per-NPC generated PackedScene from `ActorSceneCatalog.NpcScenePath` into an isolated SubViewport. The portrait uses the original rig/skin/AnimationPlayer, a dedicated camera, environment and local lighting, and plays the existing Talk clip. It does not create a capsule, icon or substitute model.
- If a required original portrait scene cannot load, the portrait is omitted; the conversation and quest flow remain available without inventing fallback art.
- Run #290 [passed](https://github.com/dockit9-ux/create-the-game-here/actions/runs/50069657082): 240 Python tests, Godot 4.8/.NET 10 build, resource import, **220 Godot tests / 0 failures**, and no-APK assertion. It also validates that all 13 catalogue NPCs have original generated portrait scenes available.
- Remaining: verify portrait camera framing for different body proportions, face visibility and animation on device; check Arabic shaping and line reveal at phone resolution, portrait budget/overdraw, safe-area and touch reachability. The portrait is a single per-conversation viewport, not a recorded cinematic or voice-over.
- The current narrative remains partial: complete story arcs/branching, voice acting, subtitle cinematics and full NPC quest playthrough have not been accepted. Headless renderer/Jolt/ObjectDB teardown diagnostics also remain.

## Latest no-APK validation and known issues (2026-12-18)

- [Godot source-validation run #50318203387](https://github.com/dockit9-ux/create-the-game-here/actions/runs/50318203387) passed the 313 Python tests, Godot 4.8 Mono/.NET 10 solution build, all 16 additional-region FBX source checks, complete Godot import and **260 Godot C# tests / 0 failures**. No APK was exported.
- Blender source regeneration corrected the four Godot hero animation FBXs; runtime tests now accept eight upper-body tracks per form and verify attack playback while the locomotion BlendSpace2D remains active.
- The mobile water shader now compiles during Godot 4.8 import. It uses the supported spatial `VIEWPORT_SIZE` built-in for refraction UV scaling; the CanvasItem-only `SCREEN_PIXEL_SIZE` was rejected by the engine and removed.
- Remaining verified issue: headless shutdown reports 866 resources still in use and renderer dummy RIDs (352 materials, 2 shaders, 33 meshes, 90 scene instances). This is not hidden or whitelisted. Inspect verbose shutdown details and identify the owning scene/resource lifetime before claiming zero leaks.
- Not yet verified: Realme X2 Pro install, Vulkan driver behavior, touch/safe-area comfort, actual GPU frame time, 30/60-FPS consistency, memory/thermal/battery behavior and Android pause/force-stop recovery. Release acceptance remains blocked and no APK is to be exported.



## Latest no-APK run — 2026-12-25 (run #51790417719)

- [Repository Quality Gate #51790417710](https://github.com/dockit9-ux/create-the-game-here/actions/runs/51790417710) and [Godot Source Validation #51790417719](https://github.com/dockit9-ux/create-the-game-here/actions/runs/51790417719) passed.
- Godot 4.8 Mono/.NET 10 compile, 80-FBX validation/import, static-environment UV2 generation/reimport and LightmapGI importer settings all passed. No actual LightmapGIData bake is recorded.
- Runtime suite: **326 passed / 0 failed**. This includes three persistent bilingual campaign endings, final quest/boss unlock conditions, exclusive outcome flags, bundled Noto Sans Arabic font/theme verification and 15 one-time bilingual post-ending reactions across five regions.
- No APK was exported; no Realme X2 Pro installation, touch test, Arabic screenshot review, FPS/thermal/memory/battery profiling or full playthrough was performed.
- **Open teardown diagnostics:** 2,557 ObjectDB instances leaked at exit; 1,494 resources still in use; 5 JoltShape3D and 5 JoltBody3D RIDs, 535 DummyMaterial, 7 DummyShader, 65 DummyMesh, 267 DummyTexture and 111 RendererSceneCull instance RIDs reported. Do not suppress/whitelist or describe as fixed without root-cause evidence and a clean rerun.
- The 17 release gates remain closed.


## Latest no-APK verification — 2026-12-26 (run #51955252535)

- [Godot Source Validation #51955252535](https://github.com/dockit9-ux/create-the-game-here/actions/runs/51955252535) passed Godot 4.8 Mono/.NET 10 compilation, the Unity-to-Godot source inventory audit, complete resource import, 98 additive regional FBX checks, StaticLightmaps/UV2 configuration and reimport, per-mesh import diagnostics, and the complete Godot gameplay/save test step. The explicit no-APK assertion passed.
- [Repository Quality Gate #51955252501](https://github.com/dockit9-ux/create-the-game-here/actions/runs/51955252501) passed.
- The live campaign suite now exercises all three five-decision routes (Restoration, Balance and Containment), verifies that recorded decisions cannot be reversed, verifies that the route and ending-unlocked flags survive quest/world snapshot restore, and verifies that only four decisions fail closed.
- Imported-actor teardown now explicitly releases the FBX descendant hierarchy deepest-first after stopping/clearing animation players and trees. A runtime assertion fails if the imported root or its tracked animation player remains valid after release. This narrows the earlier orphan-actor issue; it does **not** certify that every renderer, Jolt or cached resource is leak-free.
- Headless runtime output still contains native hierarchy diagnostics (`Children name does not match parent name in hashtable` and `Condition "data.parent" is true`). These remain open and must not be suppressed or described as fixed. The editor shutdown's known ADB EditorSettings message also remains.
- Static FBX UV2 settings survived reimport, but no real `LightmapGIData` bake or baked-light visual approval is recorded. No APK was exported.
- Physical Realme X2 Pro / Android 11 performance, thermal, battery, touch, lifecycle and Arabic shaping acceptance, full campaign playthrough, recorded Arabic/English voice-over, full Unity source/test parity and the final 17-gate release approval remain open.


## Latest no-APK verification — 2026-12-26 (run #51958916807)

- [Godot Source Validation #51958916807](https://github.com/dockit9-ux/create-the-game-here/actions/runs/51958916807) passed on head `0864fd6b2261fa639c0fd743aa1adb95d212c697`. The run passed the Unity/Godot source inventory audit, Python repository/release-gate suite, Godot 4.8 Mono/.NET 10 C# build, all 98 additive regional FBX source checks, full Godot resource import, StaticLightmaps/UV2 configuration and reimport, retained importer settings, per-mesh UV override diagnostics, the live Godot gameplay/save suite, and the explicit no-APK assertion.
- [Repository Quality Gate #51958916798](https://github.com/dockit9-ux/create-the-game-here/actions/runs/51958916798) passed.
- Campaign progression now uses the same five playable regional main quests, five regional bosses and five permanent decisions shown in the bilingual campaign journal. The finale unlock guard requires the final Sovereign, all five irreversible regional choices, and every sequential regional chapter milestone.
- The live campaign test exercises Restoration, Balance and Containment routes, rejects a reversed decision, checks that the finale remains locked while earlier regional bosses are missing, and writes/reloads each completed route through checksum-protected save slot 3 while restoring the original slot files afterward.
- This verifies the tested Godot source path only; it is not a complete player playthrough or campaign/art sign-off. The full Unity behavioral parity audit remains open: 86 runtime files, nine editor tools and seven Unity test files are still not fully accepted as one-to-one behavior.
- Static FBX import/UV2 preparation passed, but **no editor-generated `.lmbake`/LightmapGIData bake or baked-light visual approval exists**. Do not mark lighting complete from UV2 success.
- No Android APK was exported. There is still no Realme X2 Pro / Android 11 installation, touch, Arabic shaping, FPS/frame-time, memory, thermal, battery or lifecycle acceptance. Recorded Arabic/English voice-over and final authored music/SFX are also not accepted. Global renderer/Jolt shutdown cleanup has not been demonstrated leak-free; no zero-leak claim is made.
- The release manifest has 19 gates: only `original_blender_and_asset_integrity` is accepted; the other 18 remain closed and `release_ready` remains false.
