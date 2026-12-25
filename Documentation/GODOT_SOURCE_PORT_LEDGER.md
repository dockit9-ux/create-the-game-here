# Unity-to-Godot source and asset port ledger

Updated: 2026-12-18. This ledger deliberately distinguishes **preserved source** from **ported behavior**.

## Snapshot from the current repository tree

| Source group | Present and preserved | Godot-side snapshot | Meaning |
|---|---:|---:|---|
| Unity runtime C# scripts | 86 | 72 Godot C# files (68 scripts + 4 editor add-on files) | The original code is still preserved; 60 is a Godot file count, not 86/86 semantic parity. Each original module remains audited independently. |
| Unity Editor C# tools | 9 | Engine-specific replacements are staged | UnityEditor APIs cannot be compiled as Godot gameplay scripts. Their useful operations must be recreated using Godot Editor plugins/tools or CI. |
| Original FBX art | 8 | 8 byte-identical original copies plus 65 additive Godot FBX derivatives | The active Godot tree has 73 FBX files: four hero forms, 33 rigged actors, 20 baseline region LOD/collision resources and 16 additive AAA region LOD/collision copies. The active RegionSceneCatalog uses the latter for the four expanded regions. |
| Blender source files | original .blend, generator, manifest | Original master preserved; separate region/actor derivative .blend files added | The original source scene, generator and manifest remain unchanged. Additive authoring workflows produce derivative sources; destructive re-generation of the original master is prohibited. |

The Unity C# files remain at Assets/EchoesOfTheRift/. They are the source of truth for behavior that still needs porting. This folder is not disposable legacy clutter.

## Existing Godot mappings

| Unity source area | Existing Godot implementation | Status |
|---|---|---|
| AI / EnemyBrain | Actors/EnemyCharacter.cs, PlayerTargetResolver.cs, ActorSceneCatalog.cs, OriginalActorVisual.cs | Code port expanded across all ten archetypes, and 10 original Blender-derived skinned enemy models now import into runtime scenes (16 clips each). Run #135 verifies model/Skin/AnimationPlayer, required attack/cast clips and live population in the five region roots. Baked NavigationRegion3D, target-device navigation/avoidance, AI encounter balance and runtime feel remain unverified. |
| Abilities / AbilityDefinition / PlayerAbilityCaster / RiftAbilityProjectile | GameCatalog.cs, CombatController.cs, EnergyProjectile.cs, AbilityTuning.cs, PlayerCharacter.cs | Eight source behaviors are represented; latest port adds form/progression damage scaling, separate centers for forward blast/ground shockwave/radial burst, forward-arc filtering, dash travel with 0.18 s invulnerability, piercing projectiles with knockback/lifetime, weapon enhancement, and a visible delayed-impact telegraph. Run #75 is still required to accept this latest change. Original per-skill VFX/audio assets and physical gameplay feel are pending. |
| Bosses / BossBrain / BossDefinition / BossProgression / BossRiftProjectile | Actors/BossCharacter.cs, BossTuning.cs, GameCatalog.cs, EnergyProjectile.cs, WorldService.cs, ActorSceneCatalog.cs, OriginalActorVisual.cs | Five bosses retain three source attack patterns each, phase thresholds/multipliers, telegraphs, shockwaves, source-aware projectiles, stagger cancellation and persistence. Five original Blender-derived skinned boss models now load with 19 clips each, including signature sweep/shockwave/Rift projectile clips; run #135 verifies all five and live regional placement. Unique arenas, baked navigation, bespoke VFX/SFX, balance and device acceptance remain. |
| Pooling / RuntimeObjectPool | `Systems/RuntimeObjectPool.cs`, `EnergyProjectile.cs`, `scenes/effects/energy_projectile.tscn` | Ported: scene-keyed reuse, bounded retention, collision/process deactivation, lease-safe delayed return and projectile reuse. Reuse smoke test added; broader VFX/audio reset coverage remains. |
| Performance diagnostics / overlay | `UI/PerformanceDiagnosticsOverlay.cs` | Ported: opt-in frame/CPU/physics/draw-call/memory/enemy/boss/pool metrics using engine monitors. These readings are not target-device acceptance evidence. |
| Camera / OrbitCameraRig | Actors/PlayerCharacter.cs | Core orbit/camera behavior is combined with player movement; camera collision, zoom and feel require device QA. |
| Combat / health / damage / stamina / energy / weapons | GameState.cs, CombatController.cs, PlayerCharacter.cs, GameCatalog.cs, CombatTuning.cs | Six distinct weapon styles retain separate combo lengths/timing/hit geometry; charge, sprint/aerial scaling, buffered combo continuity, block stamina drain, 0.22 s perfect-parry window, stagger and bow ballistics are represented in C#. Full animation-driven weapon movesets, finishers, hit-stop, authored impact VFX/audio and physical feel remain. |
| Input / MobileTouchInput | UI/MobileControls.cs, Actors/PlayerCharacter.cs | Partial: multi-touch joystick/actions/camera and pinch zoom exist; real phone touch conflict and lifecycle QA remain. |
| Inventory / equipment / armour / items | InventoryService.cs, EquipmentService.cs, GameCatalog.cs | Partial: stacks, capacity, equipment, upgrade data and UI foundations exist; complete loot catalogue, visuals and balance remain. |
| Localization / GameLocale | Core/LocaleService.cs | Partial: Arabic-first labels and English switching exist; fonts, glyph shaping and mixed-direction Android QA remain. |
| Player / motor / target lock / targeting resolver | Actors/PlayerCharacter.cs, TargetLockController.cs, PlayerTargetResolver.cs | Third-person motor, camera-relative movement, lock-on and shared rate-limited player target resolution are adapted. Ability dash now uses collision-swept CharacterBody3D motion. Slopes, ledges, crowded target cycling, camera feel and physical input response still need regression tests. |
| Progression / skills | ProgressionService.cs, GameCatalog.cs, GameState.cs | Godot now has 30 linked skill nodes across six trees (5 each), with modifiers for damage, attack speed, critical chance, stamina, energy, abilities, transformations, defence, healing, parry and dodge. CI verifies tree count, per-tree node count, prerequisites and modifier application. Full gameplay balance and every node's real encounter/device acceptance remain. |
| Quests / quest log / signals | QuestService.cs, NpcDialogueController.cs, RegionPopulationComposer.cs | 13 bilingual quest definitions, pause-safe dialogue/accept/decline, 13 NPC rigs, five merchant rigs and five-region population are integrated. Five added regional side quests pass end-to-end world-signal/reward tests. `SignalHistory` now records events before quest acceptance, seeds objectives on acceptance and persists through QuestSnapshot plus actual disk save/load. Remaining: full narrative/branching, longer quest chains, dialogue voice and in-world/device QA. |
| Save / save data / player save controller | SaveService.cs, GameState.cs | Partial: three slots, checksummed/backup file strategy and Unity schema v1-v8 import path exist; device lifecycle and migration compatibility remain unverified. |
| Settings / audio channels | AudioManager.cs, GameState.cs, MobilePerformanceProfile.cs, RegionalFoliageStreamer.cs | Four saved Low/Medium/High/Ultra profiles are applied to rendering; the vegetation streamer listens for SettingsChanged and rebuilds instance budgets after invalidating stale worker generations. The Low → Ultra transition is a Godot runtime test. Audio bus/device behavior and sustained frame-time remain unverified. |
| Transformations / visual sets | TransformationController.cs, HeroAnimationDriver.cs, original FBX forms | Partial: four unlocks, model switch and generic entrance/exit clips exist; unique bespoke sequences and form-specific movesets remain. |
| UI / main menu / HUD / cinematic | Scripts/UI/* and Godot scenes | Partial: menus, HUD, touch overlay and skippable opening exist; the full Unity premium Canvas screens and Arabic typography need parity review. |
| World atmosphere / discovery / map / persistent state | WorldAtmosphere.cs, RegionalLightingCatalog.cs, RegionalWeatherFx.cs, WorldService.cs, WorldPersistentState.cs, GameplayHud.cs, RegionalFoliageStreamer.cs | Five-region time/weather/discovery/map/persistent state is integrated. Each region has its own sun/twilight/night palette; direct sunlight is reduced smoothly by rain, snow, fog, ash, rift storms and eclipse, while mobile shadow cascades and static reflection probes retain their four-tier budgets. The four secondary regions have 112 m × 112 m terrain, eight outer destinations, branch paths and five additional bilingual map entries. Ground cover streams as 14 m MultiMesh cells with weather/player wind and live quality changes. LightmapGI is reserved for fixed interiors because the outdoor sun rotates dynamically; those interiors still need final geometry/UV2 and actual baking. Full map UI, detailed POI/interior art, wildlife, weather audio/surface response and real-device review remain. |
| World interactables / hazards / destructibles | WorldInteractable.cs, EnvironmentalHazard.cs, WorldDestructible.cs, WorldLocationTrigger.cs, ShopkeeperInteractable.cs | Core interaction contracts, five-region discovery markers, shrines, resources, doors, levers, bridges, hazards, destructibles, NPCs and five role-specific shopkeepers are integrated. Drowned Mire's ten open-sided huts use sixty wall panels that preserve all door/window apertures; Ember Ashwatch and Frostveil Monastery now add authored roof/closed-door occluders, and Hollow Citadel's Outer Ossuary adds its sealed rune-door occluder. Runtime tests verify covered surfaces and uncovered approach points. Individual prop placement, full interior mechanisms and end-to-end touch QA remain. |
| Region loader / region gates | WorldService.cs, WorldBuilder.cs, WorldRegionLoader.cs, RegionPopulationComposer.cs | Threaded readiness-gated loading of all five region wrappers plus four expanded region art batches; gate entry and shrine travel use transactional commit semantics. Shared population has 38 enemy positions, five bosses, 13 NPCs and five merchants. Each expansion region has LOD0/1/2 plus a terrain-collision FBX. Detailed interiors/navmesh, dense interactable POIs, measured performance and device acceptance remain. |

## Unity runtime modules still requiring explicit port or parity acceptance

These source files must remain preserved until their behavior is either deliberately superseded or implemented and tested in Godot:

- Runtime/Art/ProceduralRiftCreature.cs, Runtime/Art/ProceduralStickWarrior.cs: original procedural-art helpers are preserved. They are **not** used to fabricate production hero/enemy art; the prompt requires authored original character models.
- Runtime/Pooling/RuntimeObjectPool.cs: Godot C# equivalent exists and is integrated with EnergyProjectile. Scene-keyed leases, bounded retention and reset hooks are smoke-tested; broader VFX/audio/AI reset coverage remains.
- Runtime/Diagnostics/PerformanceDiagnosticsOverlay.cs: parity review against current Godot HUD; add actual frame-time, memory and pipeline-compilation reporting.
- Runtime/NPCs/AmbientVillagerWanderBehaviour.cs: all 13 live quest givers have distinct authored dawn/workday/evening/night routes tied to the shared world clock, plus a NavigationAgent3D that follows the region's baked static-collision navmesh and uses RVO avoidance against other live NPC agents. Targets are snapped only within bounded tolerances; the behavior fails closed instead of walking through walls if no valid navigation path is available. Runtime bake acceptance exercises NavigationAgent3D path traversal as well as NavigationServer paths. While stationary, role-aware authored Blender FBX clips now drive Work, Interact, Talk or Idle according to period; Walk plays while navigating, dialogue is never overridden, and unsupported imported clips safely fall back to Idle. Profession-specific prop interactions, crowd-density tuning, final village art and device acceptance remain.
- Runtime/NPCs/DialogueSession.cs, NPCDefinition.cs, NPCInteractable.cs: sequential pause-safe dialogue, completion lines, explicit quest accept/decline and 13 NPC rigs are integrated. Five additional regional side quests are event/reward tested; complete narrative branching, voice, schedules, source-field parity and touch QA remain.
- Runtime/Crafting/CraftingRecipeDefinition.cs, CraftingStationInteractable.cs, PlayerCraftingController.cs: inventory service has recipe data and crafting logic; station detection, session UX and end-to-end scene wiring need parity tests.
- Runtime/Shops/PlayerEquipmentShopController.cs, ShopkeeperInteractable.cs: five separate original skinned merchant rigs (11 clips each) are spawned in their regions; shopkeeper interaction opens ShopService, and service-level herbalist/blacksmith purchase/equip/upgrade checks pass. Full stock/loot/economy, trainer parity, merchant visuals/interiors and touch QA remain.
- Runtime/World/AncientLeverInteractable.cs, AncientLockedDoorInteractable.cs, CampfireRestInteractable.cs, DestructibleWorldObject.cs, EnvironmentalHazard.cs, IWorldInteractable.cs, PlayerInteractor.cs, RegionDiscoveryTrigger.cs, RegionSpawnPoint.cs, ResourceNodeInteractable.cs, TreasureCache.cs, WorldMapController.cs, WorldMapDiscoveryTrigger.cs, WorldMapLocationDefinition.cs, WorldRegionGate.cs, WorldRegionLoader.cs, WorldShrineInteractable.cs: Godot counterparts exist across `WorldInteractable`, `WorldService`, `WorldPersistentState`, `WorldRegionLoader` and the HUD. Chest/resource/door/lever/shrine/discovery and gate behaviors have focused checks, but each original serialized field, event, scene placement and lifecycle path still needs source-by-source parity acceptance.
- Any source file not named above still requires a source-to-Godot comparison before the migration can be marked complete. This ledger is not a license to delete or ignore a source module.

## Unity Editor tools: adapt intent, not UnityEditor code

The nine Unity Editor scripts remain available as reference. Their editor-only responsibilities are not gameplay runtime:
- Data bootstrap, generated-art postprocessing and scene builders should be replaced only where needed by reproducible Godot editor tooling or validated import scripts.
- Unity Android build scripts are replaced by the verified Godot/.NET/Android GitHub Actions workflow.
- Unity-specific URP/Input System setup scripts are superseded by Godot project settings and C# touch controls.
- Validation scene builders should become Godot scenes/tests, with behavior coverage tracked in the acceptance matrix.

## Latest verified Android-world and persistence engineering delta (2026-12-18)

- Godot no-APK validation [run #50309194282](https://github.com/dockit9-ux/create-the-game-here/actions/runs/50309194282) passed .NET/Godot compilation, import, source inventory, all Python checks and **260 Godot C# tests / 0 failures**. No Android package was created.
- Blender 5.2.5 expansion [run #50307549795](https://github.com/dockit9-ux/create-the-game-here/actions/runs/50307549795) generated 16 FBX exports for four 112 m × 112 m secondary-region environments (LOD0/1/2 and terrain collider each). Hash validation confirmed the 11 protected source Blender/FBX assets were not changed.
- Eight outer landmarks and their branching paths are authored in Blender. Five bilingual map entries were added; three existing discovery/travel markers were moved to the corresponding mine, observatory and ferry models. Population records now total 38 enemies, plus five bosses, 13 NPCs and five merchants.
- PBR import creates and assigns cached 256×256 tileable Albedo, tangent Normal and packed ORM maps across five biome palettes and six surface families; the workflow gates ASTC 6×6 color/ORM and ASTC 4×4 normals.
- Regional foliage uses deterministic 14 m MultiMesh cells. WorkerThreadPool produces transform DTOs, the main thread uploads a maximum of one cell per frame, and runtime quality changes invalidate old generations and rebuild density. CI passed a live Low → Ultra transition.
- SaveService now captures service snapshots on the main thread and dispatches serialization, checksum and durable file operations to WorkerThreadPool. Same-directory temp/backup files, WriteThrough/Flush(true), rename commit and load/delete/shutdown task joins are covered by the async-save smoke test.
- Headless RendererDummy/ObjectDB/RID cleanup diagnostics remain in the log. No claim of zero leaks, physical-device performance, Android lifecycle resilience or full AAA content acceptance is made. The per-file Unity parity gate remains **5/86 runtime and 0/9 Editor tools accepted as complete**.

## Source preservation rules

1. Never delete or overwrite Assets/EchoesOfTheRift/Runtime while behavior is still being ported.
2. Never rename original item, weapon, skill, region, boss, quest or save identifiers without an explicit save migration.
3. Preserve original Blender scene/generator/manifest and original FBX file bytes.
4. Do not run the original destructive Blender master generator as part of a Godot migration build. Separate additive derivative generators must retain their own `.blend` source and may never overwrite the original master.
5. Do not fabricate missing production enemy/boss/NPC or four-region art with primitive or capsule substitutes.
6. Mark each module Implemented, Tested, Partial, Unverified, Blocked or Not Started in the acceptance tracker.


## New performance-related Godot ports (2026-12-14)

- The former Unity prefab pool has a Godot C# counterpart. The new pool is keyed by PackedScene identity, retains at most 16 instances by default, disables processing and collision while stored, stops transient audio, pauses particle emission, invokes IPooledObject reset hooks and guards delayed returns with a monotonically increasing lease ID.
- EnergyProjectile now rents from that pool and shares its sphere mesh/material resources; it returns to the pool at hit/range completion rather than always queuing a new node for deletion. A focused smoke test verifies instance reuse and lease renewal.
- PerformanceDiagnosticsOverlay is an opt-in Arabic/English HUD panel. It samples engine frame deltas and queries Godot Performance monitors at a low frequency; it reports runtime indicators only and must not be used as proof of Realme X2 Pro performance.


## Build verification snapshot (2026-12-14)

- Godot run #20 compiled the C# solution, imported the project, ran 48 smoke checks with 0 failures, exported the ARM64 debug APK and verified the APK archive/manifest/ABI. The managed assembly was confirmed in the exported package.
- The focused pool smoke check verifies that a second rent reuses the same Node instance and obtains a new lease ID. Broader reset behavior for pooled AI, audio, particles and all transient effects remains to be covered.
- This build result does not certify all 86 Unity runtime modules as ported, nor does it certify imported animation fidelity, full world gameplay or physical-device performance.


## NPC dialogue session parity (2026-12-14)

- The Godot NPC controller now follows the preserved Unity `DialogueSession` behavior: sequential lines instead of one-line-per-interaction, completed-quest dialogue selection, gameplay pause while the session is open, explicit quest accept/decline, result feedback, and restoration of the previous pause state on close or NPC removal.
- Quest offers are not accepted automatically. The controller verifies that the quest exists and is neither active nor complete before presenting the choice.
- This is a code/session-system port with original NPC rigs integrated into five-region population. Dialogue behavior is headless-tested through the shared runtime adapter; touch UX, authored quest-giver/merchant placements and full in-world quest-loop acceptance remain.
- Godot Actions run #31 compiled this controller and exported it in the ARM64 APK; the existing smoke suite remains 48/0. Full touchscreen interaction on the Realme device is still pending.


## Additional gameplay parity ports (2026-12-14; current branch)

- `EnemyCharacter.cs` now maps the source's ten archetypes to distinct profiles and behaviors. The exact role-to-archetype mapping remains explicit in code because the original and Godot catalogue IDs differ.
- `BossCharacter.cs` now uses the shared virtual telegraph/resolve hooks inherited from `EnemyCharacter` while selecting boss-specific patterns and resolving melee, ground shockwave and Rift projectile attacks. Boss state and region quest signals are persisted through `WorldService`.
- `CombatTuning.cs` and `BossTuning.cs` centralize migrated combat timing, weapon geometry and boss phase values so they can be regression-tested.
- `AbilityTuning.cs` centralizes source-matched ability damage scaling, forward-arc rules and dash invulnerability; `CombatController.CastAbility` now ports all eight behavior branches more faithfully. Actions run #75 verified this increment with 116 passed / 0 failed, ARM64 export and APK integrity checks.
- The active Godot tree contains 60 C# scripts versus 86 preserved Unity runtime scripts; this is not one-to-one semantic parity. Current no-APK source validation is run #212 (209 C# tests / 0 failures); historical Android packages are not final-game delivery.


## Latest verified parity/build checkpoint (2026-12-14)

- Godot Actions run #75 passed .NET build, Godot import and 116 C# smoke/save tests with 0 failures.
- Android ARM64 debug APK size: 47,058,093 bytes; SHA-256: 6b5552d36250c50542d2dca7fc7a5fe68da510e358ddc92ecc056776528268fe.
- APK archive, AndroidManifest, arm64-v8a payload and managed C# assembly were verified.
- The new section-by-section source-of-truth matrix is Documentation/GODOT_MASTER_PROMPT_PARITY.md. The older PROMPT_COVERAGE_MATRIX.md remains historical Unity-era context only.
- This checkpoint still does not mean all 86 Unity runtime files or 9 Unity editor tools have been ported, nor does it imply all original game content or device tests are accepted.

## Latest repository and APK inventory (run #94)

- Source snapshot: 86 Unity Runtime C# scripts preserved; 9 Unity Editor C# tools preserved; 47 Godot C# scripts. This count is not equivalent to a completed one-to-one port. Several source classes are merged into Godot services, while other modules have no complete Godot counterpart yet.
- Current Godot art source tree: 57 FBX resources (4 hero forms, 20 five-region LOD/collision resources, 33 rigged actors). The original eight FBXs and master `.blend` remain byte-identical; additional assets live in separate derivative Blender outputs.
- Historical APK run #94 contains only eight imported art resources; it predates the 16 regional environment FBXs and 28 actor rigs, which were subsequently integrated and verified by no-APK source runs. No current APK is being packaged; game music/SFX assets remain absent.
- `WorldBuilder` now uses one shared `RegionPopulationComposer` for all five regions. Run #135 verified live rigged enemy/boss/NPC instances in each region. Enemy/boss controller templates retain physics collision shapes only; rendered characters come from original imported Blender rigs, not capsule meshes.
- Run #94: 131 passed / 0 failed, APK 47,074,829 bytes, SHA-256 06e2dc61e52df3d9cc949400ec62086d892d6cf1fcd6480dd944777ffb6ad050. CI pass does not mean Android device play acceptance.
- Full run #94 APK inventory evidence is documented in Documentation/APK_CONTENT_AUDIT_RUN94.md.

## Historical no-APK source and save checkpoint (2026-12-17)

- Godot Actions [run #212](https://github.com/dockit9-ux/create-the-game-here/actions/runs/50039504459): 240 Python tests, Godot 4.8 Mono/.NET 10 build, resource import, **209 C# tests / 0 failures**, and no APK export.
- `QuestService.SignalHistory` now records positive progress events whether or not a quest is active. Accepting a quest reconciles the recorded counts, while legacy location discovery and mechanism flags are backfilled from `WorldService` / `WorldPersistentState` where safely available.
- The five added regional quests were tested with events both before and after acceptance. Signal history passed a QuestSnapshot roundtrip and an actual SaveService slot 2 disk save/load roundtrip.
- History changes request the existing 1.2-second debounced autosave. Old Unity saves did not contain arbitrary event history, so missing historical resource counts cannot be reconstructed; the source save is retained and only safe world-state backfills are used.
- The no-APK import validator now accepts only the exact two known Godot 4.8 headless Android EditorSettings shutdown messages (one each at most). Other importer errors remain fatal.

## Enforced per-file source parity gate (2026-12-17)

- `godot/metadata/unity_source_parity.json` inventories every preserved Unity runtime C# script and every Unity Editor C# tool individually: **86 runtime files and 9 editor tools**.
- Each inventory row records a concrete Godot destination, an honest `partial`/`pending` state, a parity note and a required next action. A destination mapping is explicitly **not** accepted behavioral parity.
- `godot/tools/validate_source_parity.py` compares the manifest against the live Unity source tree, rejects duplicate or omitted source files, checks every mapped Godot destination, requires evidence before an item can be accepted, and prevents the release manifest from claiming source parity while any item remains open.
- `.github/workflows/godot-source-validation.yml` runs this audit as part of the normal source-only CI. It does not export an APK.
- At this checkpoint, **7/86 runtime files and 1/9 editor tools are accepted as complete parity**. The mapped items remain partial until each behavior and its edge cases are tested. Existing 16 final release gates remain locked.


## Quest definition and journal parity — Godot 4.8 Mono runtime verified (2026-12-21)

- `QuestDefinition.cs` is accepted: Godot's immutable records preserve the Arabic/English title, description and objective text; multiple signal-driven objectives; minimum required count of one; trimmed IDs; and zero-clamped XP/currency rewards. The engine test now covers valid, invalid and null objective inputs, including a two-objective quest with a three-event requirement.
- `QuestLog.cs` is accepted: `QuestService` now has engine-level coverage for acceptance, signal progress across multiple objectives, immediate one-time reward granting, duplicate claim/re-accept rejection, duplicate legacy record filtering, snapshot/save restoration and Arabic/English quest-journal lines.
- These source-level acceptances do not close the wider campaign gate: authored full-length side/main quest chains, final dialogue, voice acting and a full start-to-finish playthrough remain separate.


## Quest journal compatibility correction — December 21, 2026

- The new runtime test caught a real parity gap: Godot's quest journal listed the title and objectives but omitted the quest-level description present in Unity's `QuestLog.GetJournalLines()`.
- `QuestService.GetJournalLines(bool english)` now emits the localized title, localized description, each localized objective with progress, and a separating line. The runtime acceptance assertion verifies both Arabic and English content.
- `QuestDefinition.cs` remains accepted; `QuestLog.cs` stays pending until this runtime correction passes CI. Current accepted Unity Runtime source count: **5/86**.


## QuestLog and WeaponDefinition — accepted after Godot 4.8 Mono runtime verification (December 21, 2026)

- Unity `QuestLog.cs` is accepted. Godot runtime coverage now verifies Arabic and English active quest title, full description, objective text and progress; completed-quest journal entries; the bilingual empty state; multi-objective signal completion; immediate single reward grant; rejection of duplicate claims/re-acceptance; and save/snapshot restoration.
- Unity `WeaponDefinition.cs` is accepted. The Godot `CreateSafe` factory now preserves the six Unity attack timing defaults and the original finite-value bounds: windup [0,2] seconds, active [0.02,0.75] seconds, recovery [0,5] seconds, with safe fallback values for NaN/Infinity. Engine assertions cover the defaults and all six boundaries.
- Current accepted Unity runtime parity: **7/86**; Unity Editor tool parity: **0/9**. The latest no-APK Godot CI run #50822728751 passed **321 tests / 0 failures**, imported all required region chunk scenes and exited cleanly.
- This is per-file behavioral acceptance only; it does not close the complete campaign, authored audio, realistic final art, lightmap baking, phone QA, or the final release gate.


## Additional per-file acceptance — menu builder, quest log and weapon definition (December 21, 2026)

- `MainMenuSceneBuilder.cs` is accepted: authored Godot startup scene and controller have a headless runtime check for all eight menu actions, save-aware Continue state, Arabic/English text refresh and RTL/LTR layout, plus the original imported menu backdrop and opening-cinematic transition wiring. Godot run #50824805633 passed 322 gameplay/save checks.
- `QuestLog.cs` and `WeaponDefinition.cs` are accepted from engine run #50823995250 (321/321). Their evidence and boundaries are recorded in `godot/metadata/unity_source_parity.json`.
- Current counts: **7/86 Unity Runtime files** and **1/9 Unity Editor tools** accepted. Premium UI remains partial pending a licensed embedded Arabic font and device shaping checks; Android build tool remains pending until the final acceptance-gated export and device test.
- Latest run #50824805633 still reports RendererDummy/ObjectDB/RID resources in use at shutdown. Test assertions pass and the process exits successfully, but native leak-free renderer shutdown is not yet accepted.


## Arabic font status correction — December 21, 2026

- Premium UI editor-source parity remains **partial**, not accepted. The font asset and Godot theme are embedded and engine checks are being run, but physical Android shaping/clipping/caret/safe-area checks are still required.
- Current source parity count remains **7/86 Runtime** and **1/9 Editor** accepted; the main-menu scene builder is the single accepted Editor tool.

## Five-region adaptive score signature — runtime acceptance (December 21, 2026)

- `AudioManager` now resolves region-specific tempo, chord progression, chord voicing, eight-step melodic contour and accents, plus bass movement and beat emphasis.
- The score remains state-adaptive for menu, opening, dialogue, exploration, combat, boss and transformation. Exploration tempo and phrase signatures are regional; combat/boss state tempos remain separately authored.
- `TestRunner` verifies five distinct tempos, harmonic progressions and melodic contours, with safe negative-step wrapping and regional accent data.
- Godot run #50847996303 passed **325/325 gameplay/save assertions** after C# build and resource import; no APK was exported.
- These source/engine results do not accept the complete audio gate. A final authored/licensed soundtrack, voice acting, full mix and Realme X2 Pro audio QA remain pending. RendererDummy still reports native resources in use at shutdown.


## Active mobile theme, regional procedural score and IK verified — run #50847996303 (2026-12-21)

- Godot 4.8 Mono + .NET 10 source validation passed **325/325 gameplay/save assertions**. Repository quality tests, 86-runtime/9-editor/7-Unity-test source inventory audit, C# restore/compile, complete 80-FBX region check, font binary verification, two-pass resource import and no-Android-binary assertion all passed.
- The editor plugin generates the active `res://ui/themes/eotr_mobile_theme.tres` and now embeds the licensed `NotoSansArabic-Variable.ttf` as `Theme.DefaultFont`. Runtime test reads the effective `gui/theme/custom` setting and validates the actual active theme/font identity, Arabic and Latin glyph coverage, shaped sample bounds and RTL/LTR for five built-in text controls. Premium UI parity remains partial pending physical Android screenshots, contextual shaping, input caret and safe-area checks.
- Five regions passed a runtime uniqueness test for procedural score tempo, harmonic progression, chord voicing, melody contour and bass accents. This is a stronger adaptive regional score layer, not an original recorded/licensed soundtrack; the complete audio/VFX release gate remains open.
- Native IK tests passed on four hero forms with AnimationTree live and eight-frame convergence checks. Both arm targets, hand modifiers and production pole nodes were verified.
- Shutdown still reports RendererDummy/ObjectDB/RID allocations. The no-APK CI pass is not evidence of leak-free native shutdown or sustained device performance; memory/thermal/battery validation remains open.
- The physical Realme X2 Pro Arabic UI and overall device acceptance have not been performed. No APK was exported by this run.
- Overall release gate stays locked: all 17 acceptance gates remain false until individual content, parity, art, audio, performance and device evidence is complete.


## NavigationServer static-bake and path fixture — runtime verified (December 21, 2026)

- Godot run #50847996303 verified an asynchronous/runtime NavigationServer integration fixture: 2 baked polygons, post-bake map and region iteration advances, active map, registered/enabled region, matching .50/.25 m rasterizer cells, map ownership of the sample, a 12 m three-point path and a valid NavigationAgent3D path.
- Overall Godot gameplay/save acceptance: 325 passed / 0 failed, with no Android package produced.
- This closes the synthetic navigation API/bake regression only. Actual region terrain, world traversal and interior/NPC navigation remain pending and must be measured separately.
