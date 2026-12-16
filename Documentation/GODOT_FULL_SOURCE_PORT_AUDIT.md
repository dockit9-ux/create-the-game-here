# Complete Unity C# and Editor-tool port audit

Updated: 2026-12-16
Scope: every Unity Runtime C# source file and every Unity Editor C# tool present in the repository branch snapshot. This is an inventory, not a claim that the migration is complete.

## Status definitions

- **Equivalent present — parity still required:** a Godot C# implementation or direct runtime equivalent exists, but behavior-by-behavior comparison, scene integration or QA is still required.
- **Merged/partial:** the source behavior is represented across multiple Godot files or a broader service, but not all source behavior is accepted.
- **Pending:** no adequate Godot implementation was found in this audit, or only data scaffolding exists.
- No row is marked **fully ported and accepted** until semantic comparison, integration and applicable tests prove parity.

## Unity Runtime — 86 source files

| # | Preserved Unity source | Current Godot counterpart | Status / note |
|---:|---|---|---|
| 1 | AI/EnemyBrain.cs | godot/Scripts/Actors/EnemyCharacter.cs | Merged/partial — ten archetype profiles and AI behaviors exist; navigation mesh, original character models and runtime behavior QA remain. |
| 2 | Abilities/AbilityDefinition.cs | godot/Scripts/Core/GameCatalog.cs; godot/Scripts/Systems/AbilityTuning.cs | Merged/partial — eight data definitions and shared tuning exist; verify every source field and all form-specific ultimates. |
| 3 | Abilities/PlayerAbilityCaster.cs | godot/Scripts/Systems/CombatController.cs; godot/Scripts/Systems/AbilityTuning.cs | Merged/partial — eight behavior branches are ported; source-by-source animation, hit rules, effects, audio and balancing remain. |
| 4 | Abilities/RiftAbilityProjectile.cs | godot/Scripts/Actors/EnergyProjectile.cs | Merged/partial — pooled projectile implementation exists; compare all original projectile collision/lifetime/knockback semantics. |
| 5 | Art/ProceduralRiftCreature.cs | godot/Scripts/Validation/ProceduralRiftCreatureBlockout.cs | **Validation-only port present.** Original procedural primitive rig/motion controls are ported and regression-tested in Godot, disabled by default and never spawned in production. It remains a blockout tool, not final enemy art. |
| 6 | Art/ProceduralStickWarrior.cs | godot/Scripts/Validation/ProceduralStickWarriorBlockout.cs | **Validation-only port present.** Articulated blockout hierarchy and gait motion are ported and regression-tested, disabled by default and not used as production character art. |
| 7 | Bosses/BossBrain.cs | godot/Scripts/Actors/BossCharacter.cs; godot/Scripts/Actors/BossTuning.cs | Merged/partial — phases/patterns/telegraphs and three patterns per boss exist; full attack timing, animation, arena and runtime QA remain. |
| 8 | Bosses/BossDefinition.cs | godot/Scripts/Core/GameCatalog.cs | Merged/partial — five boss definitions exist; verify all source fields and rewards. |
| 9 | Bosses/BossProgression.cs | godot/Scripts/Systems/WorldService.cs; godot/Scripts/Core/GameState.cs | Merged/partial — defeat/form-unlock progression exists; verify every original progression rule and save lifecycle. |
| 10 | Bosses/BossRiftProjectile.cs | godot/Scripts/Actors/EnergyProjectile.cs; godot/Scripts/Actors/BossCharacter.cs | Merged/partial — shared projectile path exists; boss-specific projectile parity and visual/audio assets remain. |
| 11 | Camera/OrbitCameraRig.cs | godot/Scripts/Actors/PlayerCharacter.cs; godot/scenes/actors/player.tscn | Merged/partial — orbit camera and SpringArm exist inside player; camera-specific collision, shoulder/orbit limits and mobile feel need tests. |
| 12 | Combat/CombatHealth.cs | godot/Scripts/Core/GameState.cs | Merged/partial — health/damage state exists; compare exact damage events, death/revive and source component API. |
| 13 | Combat/DamageInfo.cs | godot/Scripts/Combat/DamageInfo.cs; player, enemy, boss, projectile and destructible receivers | **Equivalent present — gameplay integration added.** Godot readonly value type and shared `IDamageable` contract now sanitize finite amounts/vectors and route player, enemy, boss, projectile and destructible hits through one damage payload; regression coverage is included. Point/knockback/critical-hit behavior still requires full source semantic comparison and gameplay acceptance. |
| 14 | Combat/EnergyResource.cs | godot/Scripts/Core/GameState.cs | Merged/partial — energy state/costs exist; compare resource events, regen and restore APIs. |
| 15 | Combat/StaminaResource.cs | godot/Scripts/Core/GameState.cs | Merged/partial — stamina state/regen/block costs exist; compare the complete original component API. |
| 16 | Combat/WeaponDefinition.cs | godot/Scripts/Core/GameCatalog.cs; godot/Scripts/Systems/CombatTuning.cs | Merged/partial — six weapon styles and timing/geometry data exist; source assets, sockets and moveset parity remain. |
| 17 | Crafting/CraftingRecipeDefinition.cs | godot/Scripts/Core/GameCatalog.cs | Merged/partial — three original recipe definitions exist; verify ingredients/results/unlock metadata. |
| 18 | Crafting/CraftingStationInteractable.cs | godot/Scripts/World/WorldInteractable.cs; godot/Scripts/Systems/CraftingService.cs | Merged/partial — station action/UI exists; authored station placement and in-world end-to-end test remain. |
| 19 | Crafting/PlayerCraftingController.cs | godot/Scripts/Systems/CraftingService.cs; godot/Scripts/UI/GameplayHud.cs | Merged/partial — crafting service/UI exists; all original controller validation and input paths need comparison. |
| 20 | Diagnostics/PerformanceDiagnosticsOverlay.cs | godot/Scripts/UI/PerformanceDiagnosticsOverlay.cs | Equivalent present — samples runtime monitors; validate exported-device memory/CPU/GPU readings and complete requested counters. |
| 21 | Input/MobileTouchInput.cs | godot/Scripts/UI/MobileControls.cs; godot/Scripts/Actors/PlayerCharacter.cs | Merged/partial — joystick, camera and action controls exist; pointer interruption, simultaneous touch, safe areas and phone tests remain. |
| 22 | Inventory/ArmourDefinition.cs | godot/Scripts/Core/GameCatalog.cs | Merged/partial — five armour records exist; inspect complete stats, equip rules and visual attachment parity. |
| 23 | Inventory/InventoryItemDefinition.cs | godot/Scripts/Core/GameCatalog.cs | Merged/partial — item catalogue exists; audit every item field, stack/weight/rarity/description behavior. |
| 24 | Inventory/PlayerEquipment.cs | godot/Scripts/Systems/EquipmentService.cs | Equivalent present — equipment service exists; verify slot restrictions, stat recalculation and visual attachment. |
| 25 | Inventory/PlayerInventory.cs | godot/Scripts/Systems/InventoryService.cs | Equivalent present — inventory/currency/capacity service exists; verify every original add/remove/stack/persistence rule. |
| 26 | Localization/GameLocale.cs | godot/Scripts/Core/LocaleService.cs | Equivalent present — Arabic/English locale and direction helper exist; Arabic font/shaping/mixed RTL acceptance remains. |
| 27 | NPCs/AmbientVillagerWanderBehaviour.cs | godot/Scripts/World/AmbientVillagerWanderBehaviour.cs | Equivalent present — basic wander behavior exists; scene placement and path/avoidance behavior need QA. |
| 28 | NPCs/DialogueSession.cs | godot/Scripts/World/NpcDialogueController.cs | Merged/partial — sequential localized dialogue, completed-quest lines and explicit accept/decline exist; pause/input edge cases and scene QA remain. |
| 29 | NPCs/NPCDefinition.cs | godot/Scripts/Core/GameCatalog.cs | Merged/partial — 13 NPC dialogue records exist; source fields and full quest/completion dialogue parity require audit. |
| 30 | NPCs/NPCInteractable.cs | godot/Scripts/World/NpcDialogueController.cs | Merged/partial — dialogue Area3D/session exists; NPC art/population, interaction radius and quest chain QA absent. |
| 31 | Player/LockOnTargeting.cs | godot/Scripts/Systems/TargetLockController.cs | Equivalent present — target lock exists; compare source target scoring, cycling, LOS and mobile input. |
| 32 | Player/PlayerCombatController.cs | godot/Scripts/Systems/CombatController.cs | Merged/partial — combo/weapon/ability controller exists; all source attack paths and animation windows remain to verify. |
| 33 | Player/PlayerTargetResolver.cs | godot/Scripts/Actors/PlayerTargetResolver.cs | Equivalent present — shared target resolver exists; crowded target selection and performance QA remain. |
| 34 | Player/ThirdPersonPlayerMotor.cs | godot/Scripts/Actors/PlayerCharacter.cs | Merged/partial — motor moved into CharacterBody3D; slopes, ledges, jump, movement and device-control parity remain. |
| 35 | Pooling/RuntimeObjectPool.cs | godot/Scripts/Systems/RuntimeObjectPool.cs | Equivalent present — bounded scene pool/lease checks exist; extend to every frequent effect/projectile and reset all state. |
| 36 | Progression/PlayerProgression.cs | godot/Scripts/Systems/ProgressionService.cs; godot/Scripts/Core/GameState.cs | Merged/partial — XP/levels/attributes/skills exist; full progression and all unlock/reward semantics require audit. |
| 37 | Progression/SkillDefinition.cs | godot/Scripts/Core/GameCatalog.cs; godot/Scripts/Systems/ProgressionService.cs | Merged/partial — six starter skills/six trees exist; full skill effects and unlock graph remain. |
| 38 | Quests/QuestDefinition.cs | godot/Scripts/Core/GameCatalog.cs | Merged/partial — eight quest records exist; all objectives/rewards/prerequisites/branches require file-level parity. |
| 39 | Quests/QuestLog.cs | godot/Scripts/Systems/QuestService.cs | Equivalent present — quest tracking/journal/rewards exist; full gameplay progression and quest-chain tests remain. |
| 40 | Quests/QuestSignalBus.cs | godot/Scripts/Systems/QuestService.cs | Merged/partial — signal-driven progress is represented by QuestService; verify all signal names and payloads. |
| 41 | Save/GameSaveData.cs | godot/Scripts/Systems/SaveService.cs; snapshots in game services | Merged/partial — DTOs/versioned persistence exist; compare every field and actual Unity v1–v8 fixture import. |
| 42 | Save/PlayerSaveController.cs | godot/Scripts/Systems/SaveService.cs; godot/Scripts/Core/GameState.cs | Merged/partial — centralized save lifecycle exists; interruption/Android lifecycle and migration tests remain. |
| 43 | Save/SaveService.cs | godot/Scripts/Systems/SaveService.cs | Equivalent present — three-slot/checksum/backup system exists; restart/corruption/Android testing remains. |
| 44 | Settings/AudioChannelSource.cs | godot/Scripts/Systems/AudioManager.cs | Merged/partial — audio buses/volume controls exist; no game audio content is packaged and source routing needs audit. |
| 45 | Settings/GameSettingsController.cs | godot/Scripts/Systems/MobilePerformanceProfile.cs; godot/Scripts/Core/LocaleService.cs; godot/Scripts/Systems/AudioManager.cs | Merged/partial — settings are split across services; check every setting persists and takes effect. |
| 46 | Shops/PlayerEquipmentShopController.cs | godot/Scripts/Systems/ShopService.cs; godot/Scripts/Systems/EquipmentService.cs | Merged/partial — buy/sell/equipment flows exist in service; UI and end-to-end economy QA remain. |
| 47 | Shops/ShopkeeperInteractable.cs | godot/Scripts/World/WorldInteractable.cs; godot/Scripts/Systems/ShopService.cs | Merged/partial — shopkeeper interaction exists; authored NPC scene population and merchant QA remain. |
| 48 | Transformations/TransformationController.cs | godot/Scripts/Systems/TransformationController.cs | Equivalent present — unlock/timer/energy and visual switching exist; interruption/cinematic/device tests remain. |
| 49 | Transformations/TransformationDefinition.cs | godot/Scripts/Core/GameCatalog.cs | Merged/partial — four form records exist; all source fields and form-ultimate unlocks require audit. |
| 50 | Transformations/TransformationVisualSet.cs | godot/Scripts/Actors/PlayerCharacter.cs; godot/Scripts/Actors/HeroAnimationDriver.cs | Merged/partial — original FBX switching/animation binding exists; sockets/material/aura/camera and cinematic parity absent. |
| 51 | UI/BasicGameplayHUD.cs | godot/Scripts/UI/GameplayHud.cs | Merged/partial — HUD exists; all elements, responsiveness, minimap and device layouts need review. |
| 52 | UI/MainMenuBackdropController.cs | godot/Scripts/UI/MainMenuBackdrop.cs | Equivalent present — menu backdrop and targeted warm-up exist; polished authored backdrop remains. |
| 53 | UI/MainMenuController.cs | godot/Scripts/UI/MainMenuController.cs | Equivalent present — menu/save/settings navigation exists; original logo and premium visual transition remain. |
| 54 | UI/MobileTouchControlsOverlay.cs | godot/Scripts/UI/MobileControls.cs | Merged/partial — controls overlay exists; full simultaneous touch/safe-area tests remain. |
| 55 | UI/OpeningCinematicController.cs | godot/Scripts/UI/OpeningCinematic.cs | Merged/partial — text-led intro and skip flow exist; original authored cinematic visuals/audio remain. |
| 56 | UI/PlayerInventoryOverlay.cs | godot/Scripts/UI/GameplayHud.cs; godot/Scripts/Systems/InventoryService.cs | Merged/partial — inventory UI/service integrated; full equipment/loot interactions require QA. |
| 57 | UI/PremiumCanvasUIFactory.cs | godot/Scripts/UI/PremiumCanvasUIFactory.cs; godot/Scripts/UI/GameplayHud.cs; godot/Scripts/UI/MainMenuController.cs | **Factory port present and integrated.** Godot C# factory creates CanvasLayer and safe-area root, localized RTL/LTR labels, panels, focus/hover/pressed/disabled buttons, sliders and progress bars. Main menu and gameplay HUD button flows now use it; runtime behavior regression tests added. Visual comparison on target phone remains. |
| 58 | UI/PremiumCraftingShopCanvasView.cs | godot/Scripts/Systems/CraftingService.cs; godot/Scripts/Systems/ShopService.cs | Merged/partial — service UIs exist; compare full layout/accessibility and all buttons. |
| 59 | UI/PremiumDiagnosticsCanvasView.cs | godot/Scripts/UI/PerformanceDiagnosticsOverlay.cs | Merged/partial — diagnostic panel exists; complete metric parity and device validation remain. |
| 60 | UI/PremiumGameplayCanvasView.cs | godot/Scripts/UI/GameplayHud.cs | Merged/partial — gameplay HUD exists; premium layout/visual parity remains. |
| 61 | UI/PremiumInventoryJournalCanvasView.cs | godot/Scripts/UI/GameplayHud.cs | Merged/partial — inventory/journal panels are consolidated; full contents and interaction parity require audit. |
| 62 | UI/PremiumMainMenuCanvasView.cs | godot/Scripts/UI/MainMenuController.cs | Merged/partial — menu logic exists; original premium canvas styling and assets not accepted. |
| 63 | UI/PremiumOpeningCinematicCanvasView.cs | godot/Scripts/UI/OpeningCinematic.cs | Merged/partial — opening UI exists; cinematic sequence/presentation parity remains. |
| 64 | UI/PremiumWorldMapCanvasView.cs | godot/Scripts/UI/GameplayHud.cs; godot/Scripts/Systems/WorldService.cs | Merged/partial — region/location list and fast-travel logic exist; true map/minimap, five authored regions and marker QA remain. |
| 65 | UI/QuestJournalOverlay.cs | godot/Scripts/UI/GameplayHud.cs; godot/Scripts/Systems/QuestService.cs | Merged/partial — quest journal is consolidated into HUD; compare every objective/reward state. |
| 66 | World/AncientLeverInteractable.cs | godot/Scripts/World/WorldInteractable.cs | Merged/partial — linked-bridge animation/persistence exists; authored mechanisms/scenes and physical QA remain. |
| 67 | World/AncientLockedDoorInteractable.cs | godot/Scripts/World/WorldInteractable.cs | Merged/partial — key gate/open animation/persistence exists; authored door scenes and all collider configurations need testing. |
| 68 | World/CampfireRestInteractable.cs | godot/Scripts/World/WorldInteractable.cs | Equivalent present — configured health/energy/stamina restore and save signal exist; placement/visual/audio QA remains. |
| 69 | World/DestructibleWorldObject.cs | godot/Scripts/World/WorldDestructible.cs | Equivalent present — health/break/drop/persistence exists; authored props and all original events require QA. |
| 70 | World/EnvironmentalHazard.cs | godot/Scripts/World/EnvironmentalHazard.cs | Equivalent present — hazard/damage/slow foundations exist; region-specific authored hazard content absent. |
| 71 | World/IWorldInteractable.cs | godot/Scripts/World/IWorldInteractable.cs | Equivalent present — common interaction contract exists; confirm every interactable implements it and prompt behavior matches. |
| 72 | World/PlayerInteractor.cs | godot/Scripts/World/PlayerInteractor.cs | Equivalent present — standalone target scan/prompt/dispatch component exists; area/raycast and touchscreen tests remain. |
| 73 | World/RegionDiscoveryTrigger.cs | godot/Scripts/World/RegionDiscoveryTrigger.cs; godot/Scripts/World/WorldBuilder.cs | Equivalent present — Area3D discovery and per-region location trigger placement are integrated in all five region builders; actual marker/POI placement and complete discovery-loop QA remain. |
| 74 | World/RegionSpawnPoint.cs | godot/Scripts/World/RegionSpawnPoint.cs; godot/Scripts/World/WorldBuilder.cs; godot/Scripts/World/WorldRegionLoader.cs | Equivalent present — each region builder authors its region-specific Marker3D; the loader applies it only for region-gate entry after readiness. Initial saved transforms and explicit shrine fast-travel coordinates take precedence. Device/coordinate acceptance remains. |
| 75 | World/ResourceNodeInteractable.cs | godot/Scripts/World/WorldInteractable.cs | Merged/partial — resource gather/respawn/persistence/quest signals exist; authored resources/region content absent. |
| 76 | World/TreasureCache.cs | godot/Scripts/World/WorldInteractable.cs | Merged/partial — multi-item/currency/reward transaction exists; authored chest models/placement and full save tests remain. |
| 77 | World/WorldAtmosphereController.cs | godot/Scripts/World/WorldAtmosphere.cs; godot/Scripts/Systems/WorldService.cs | Merged/partial — time/weather/fog foundations exist; sky/clouds/particles/weather audio/surface response incomplete. |
| 78 | World/WorldDiscoveryState.cs | godot/Scripts/Systems/WorldService.cs | Merged/partial — discovered regions/sites and save snapshots exist; validate original state event semantics. |
| 79 | World/WorldMapController.cs | godot/Scripts/UI/GameplayHud.cs; godot/Scripts/Systems/WorldService.cs | Merged/partial — map list, shrine discovery and gated fast travel exist; true spatial map/minimap/streaming acceptance absent. |
| 80 | World/WorldMapDiscoveryTrigger.cs | godot/Scripts/World/WorldLocationTrigger.cs | Equivalent present — location discovery Area3D trigger exists; all original trigger placements are not ported. |
| 81 | World/WorldMapLocationDefinition.cs | godot/Scripts/Core/GameCatalog.cs | Merged/partial — 36 location records exist; data presence does not create world objects/environments. |
| 82 | World/WorldPersistentState.cs | godot/Scripts/Systems/WorldPersistentState.cs | Equivalent present — cache/door/mechanism/drop/destructible persistence exists; full migration fixture tests remain. |
| 83 | World/WorldRegionDefinition.cs | godot/Scripts/Core/GameCatalog.cs; godot/Scripts/World/RegionSceneCatalog.cs | Merged/partial — five definitions now map to five original/derived environment scene sets and required FBX batches. Detailed interiors, region props/POIs, enemy/boss art, traversal and content acceptance remain. |
| 84 | World/WorldRegionGate.cs | godot/Scripts/World/WorldInteractable.cs; godot/Scripts/Systems/WorldService.cs; godot/Scripts/World/WorldRegionLoader.cs | Merged/partial — level-gated region requests are transactional and commit only after the authored scene is ready. Visible gate meshes/placement and full in-world progression QA remain. |
| 85 | World/WorldRegionLoader.cs | godot/Scripts/World/WorldRegionLoader.cs; godot/Scripts/World/RegionSceneCatalog.cs; godot/Scripts/World/IWorldRegionScene.cs; godot/Scripts/World/WorldBuilder.cs; godot/Scripts/Systems/WorldService.cs | **Five-region streaming foundation implemented and CI-validated; gameplay parity partial.** Threaded wrapper/art-scene loading, original LOD0/1/2 and static terrain collision, readiness validation, keep-old-until-new-ready promotion and transactional state commit are implemented. Initial load preserves the saved position; gate entry uses the candidate's authored spawn marker; fast travel preserves the selected shrine position. Detailed interiors, navigation/streaming-performance tests, complete region content, and physical-device validation remain. |
| 86 | World/WorldShrineInteractable.cs | godot/Scripts/World/WorldInteractable.cs; godot/Scripts/UI/GameplayHud.cs; godot/Scripts/Systems/WorldService.cs | Merged/partial — five-region shrine location/activation and shrine-gated travel data/events are mapped; visible authored shrine models/placement, regional discovery presentation and in-world/phone QA remain. |

## Unity Editor tools — 9 source files

| # | Preserved Unity Editor source | Godot/CI counterpart | Status / note |
|---:|---|---|---|
| 1 | GameDataBootstrapper.cs | godot/Scripts/Core/GameCatalog.cs; Godot C# data records | Merged/partial — runtime data records exist; no Godot Editor data-asset authoring/validation workflow equivalent. |
| 2 | GeneratedArtAssetPostprocessor.cs | godot/addons/eotr_art_pipeline/EotrScenePostImportPlugin.cs; godot/addons/eotr_art_pipeline/EotrArtPipelinePlugin.cs | **Editor-tool port present; parity partial.** Godot post-import policy validates four hero rigs/clips and applies source-preserving PBR/LOD/collision rules. Editor plugin auto-generates four hero scenes plus five region art scenes from 24 original/source FBX resources. Run #95 validates the saved LOD/collision hierarchies. Full AnimatorController graph/moveset generation, remaining source types, material/animation visual review and game-play acceptance remain. |
| 3 | MainMenuSceneBuilder.cs | godot/scenes/main_menu.tscn; godot/scenes/opening_cinematic.tscn | Merged/partial — authored source scenes exist; no equivalent idempotent scene-builder tool or build-scene ordering command confirmed. |
| 4 | MobileInputProjectSetup.cs | godot/project.godot; godot/Scripts/UI/MobileControls.cs; godot/addons/eotr_art_pipeline/MobileProjectConfigurationValidator.cs | **Validator port present.** Fifteen required InputMap actions, mobile renderer, Jolt, 60 Hz physics, interpolation, keep-screen-on, texture compression and main-scene configuration are checked from Godot settings. Physical touch/pointer/device acceptance remains. |
| 5 | MobileUrpProjectSetup.cs | godot/project.godot; godot/addons/eotr_art_pipeline/MobileProjectConfigurationValidator.cs; Documentation/GODOT_RENDERING_AND_TECH_STACK.md | **Validator port present.** The editor command verifies the selected Godot Mobile renderer and Android override plus the Jolt/physics/texture/mobile project settings. It does not copy Unity URP assets; Godot-native renderer configuration is the correct equivalent. Physical GPU/device profiling remains. |
| 6 | PremiumUiProjectSetup.cs | godot/Scripts/UI/PremiumCanvasUIFactory.cs; godot/Scripts/Core/LocaleService.cs; godot/addons/eotr_art_pipeline/EotrArtPipelinePlugin.cs | **UI setup foundation ported.** Shared Godot theme/style primitives, Arabic/English direction and labels, safe-area containers, focus/hover/pressed/disabled states and editor validation are integrated. A dedicated packaged Arabic font/theme resource with visual glyph/shape QA is still missing. |
| 7 | RegionGrayboxSceneBuilder.cs | — | **Not ported by design** — Unity editor tool builds primitive graybox regions. It remains preserved and is not re-run because the owner requires original assets, not newly fabricated replacement regions. Its useful non-art data/placement logic still needs review for safe reuse. |
| 8 | UnityAndroidBuild.cs | .github/workflows/godot-android.yml | Engine-specific workflow replaced by Godot export workflow; no Unity build is used after the owner's engine switch. |
| 9 | ValidationSceneBuilder.cs | godot/scenes/test_runner.tscn; godot/Scripts/Tests/TestRunner.cs | Merged/partial — C# smoke runner exists; original validation scene's complete interactive test fixtures have not all been recreated. |

## Current source-only validation evidence (2026-12-16)

- Branch `feature/full-source-parity-no-apk`, commit `e4d4630`: 240 Python tests, .NET 10 build, Godot resource import, **141/0 C# tests**, and an explicit no-APK assertion all passed in [Actions run #14](https://github.com/dockit9-ux/create-the-game-here/actions/runs/49888594695).
- This verifies source/build/import/smoke behavior only. It does not prove complete Unity parity, visual quality, five-region content or physical-device acceptance.

## Asset preservation facts

- The original Unity C# source remains under Assets/EchoesOfTheRift/Runtime and Assets/EchoesOfTheRift/Editor.
- Original .blend, generator and manifest are preserved. The generator is not rerun as part of the current migration.
- Eight original FBX files are present in Unity and eight byte-identical copies are in Godot (four hero forms, three Verdant LODs, one Verdant collision model).
- Those eight source assets do not contain production enemy, boss or NPC models or four additional regional environments.
- The Android run-94 APK archive contains eight imported original art resources, not a complete open-world art package.
- Missing art is not silently replaced with generated images, primitive meshes, capsules or placeholder region worlds. Capsule enemy/boss scenes are validation scaffolds only and are not accepted production assets.

## Acceptance policy

A mapped row is not complete merely because a target class exists. Before closing a row, compare all serialized data, methods, state transitions, events, inputs, scene bindings and save/load semantics with the preserved Unity source; add regression tests; verify imported original assets; and record runtime/device acceptance where applicable. Keep the original Unity source unchanged until every required counterpart and owner acceptance gate is complete.
