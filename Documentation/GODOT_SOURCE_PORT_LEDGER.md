# Unity-to-Godot source and asset port ledger

Updated: 2026-12-14. This ledger deliberately distinguishes **preserved source** from **ported behavior**.

## Snapshot from the current repository tree

| Source group | Present and preserved | Godot-side snapshot | Meaning |
|---|---:|---:|---|
| Unity runtime C# scripts | 86 | 34 Godot C# scripts | The original code is still in the repository; not all 86 source modules have a one-to-one completed Godot port. |
| Unity Editor C# tools | 9 | Engine-specific replacements are staged | UnityEditor APIs cannot be compiled as Godot gameplay scripts. Their useful operations must be recreated using Godot Editor plugins/tools or CI. |
| Original FBX art | 8 | 8 byte-identical Godot-side copies | Four hero forms plus Verdant Reach LOD0/1/2 and terrain collision. |
| Blender source files | .blend, generator, manifest | Preserved in godot/art/source/ | The source scene and generator remain unchanged; CI does not execute the generator. |

The Unity C# files remain at Assets/EchoesOfTheRift/. They are the source of truth for behavior that still needs porting. This folder is not disposable legacy clutter.

## Existing Godot mappings

| Unity source area | Existing Godot implementation | Status |
|---|---|---|
| AI / EnemyBrain | Actors/EnemyCharacter.cs | Partial: chase, attack-state foundation and throttling exist; archetype-specific behavior, navigation and production asset binding remain. |
| Abilities / AbilityDefinition / PlayerAbilityCaster / RiftAbilityProjectile | GameCatalog.cs, CombatController.cs, EnergyProjectile.cs | Partial: eight records and early ability behaviors exist; per-skill animations, VFX, audio and balance remain. |
| Bosses / BossBrain / BossDefinition / BossProgression / BossRiftProjectile | Actors/BossCharacter.cs, GameCatalog.cs, EnergyProjectile.cs | Partial: five boss records and phase/attack foundations exist; unique arenas, full attack choreography, boss visuals and acceptance tests remain. |
| Camera / OrbitCameraRig | Actors/PlayerCharacter.cs | Core orbit/camera behavior is combined with player movement; camera collision, zoom and feel require device QA. |
| Combat / health / damage / stamina / energy / weapons | GameState.cs, CombatController.cs, PlayerCharacter.cs, GameCatalog.cs | Partial: core resource and hit-window foundations exist; all six weapon-specific full movesets, finishers, reactions and effects remain. |
| Input / MobileTouchInput | UI/MobileControls.cs, Actors/PlayerCharacter.cs | Partial: multi-touch joystick/actions/camera and pinch zoom exist; real phone touch conflict and lifecycle QA remain. |
| Inventory / equipment / armour / items | InventoryService.cs, EquipmentService.cs, GameCatalog.cs | Partial: stacks, capacity, equipment, upgrade data and UI foundations exist; complete loot catalogue, visuals and balance remain. |
| Localization / GameLocale | Core/LocaleService.cs | Partial: Arabic-first labels and English switching exist; fonts, glyph shaping and mixed-direction Android QA remain. |
| Player / motor / target lock / targeting resolver | Actors/PlayerCharacter.cs, TargetLockController.cs | Partial: movement and target lock are adapted; slopes, ledges, crowd target selection and physical input response need regression tests. |
| Progression / skills | ProgressionService.cs, GameCatalog.cs | Partial: XP/level/attributes and six starter skills exist; full skill-tree breadth and balance remain. |
| Quests / quest log / signals | QuestService.cs, NpcDialogueController.cs | Partial: multi-objective quest/reward state and dialogue records exist; populated NPC scenes and full quest chains remain. |
| Save / save data / player save controller | SaveService.cs, GameState.cs | Partial: three slots, checksummed/backup file strategy and Unity schema v1-v8 import path exist; device lifecycle and migration compatibility remain unverified. |
| Settings / audio channels | AudioManager.cs, GameState.cs, MobilePerformanceProfile.cs | Partial: buses, saved levels and visual settings foundation exist; all options and device behavior require QA. |
| Transformations / visual sets | TransformationController.cs, HeroAnimationDriver.cs, original FBX forms | Partial: four unlocks, model switch and generic entrance/exit clips exist; unique bespoke sequences and form-specific movesets remain. |
| UI / main menu / HUD / cinematic | Scripts/UI/* and Godot scenes | Partial: menus, HUD, touch overlay and skippable opening exist; the full Unity premium Canvas screens and Arabic typography need parity review. |
| World atmosphere / discovery / map / persistent state | WorldAtmosphere.cs, WorldService.cs, WorldPersistentState.cs, GameplayHud.cs | Partial: five-region metadata, weather/time, discovery/map and persistence exist; only authored Verdant content is connected. |
| World interactables / hazards / destructibles | WorldInteractable.cs, EnvironmentalHazard.cs, WorldDestructible.cs, WorldLocationTrigger.cs | Partial: core classes exist; only a subset is connected to the preserved original Verdant scene. |
| Region loader / region gates | WorldService.cs, WorldBuilder.cs | Partial: region metadata and locking exist; asynchronous connected-world streaming and the four missing environment batches remain. |

## Unity runtime modules still requiring explicit port or parity acceptance

These source files must remain preserved until their behavior is either deliberately superseded or implemented and tested in Godot:

- Runtime/Art/ProceduralRiftCreature.cs, Runtime/Art/ProceduralStickWarrior.cs: original procedural-art helpers are preserved. They are **not** used to fabricate production hero/enemy art; the prompt requires authored original character models.
- Runtime/Pooling/RuntimeObjectPool.cs: port/replace with a Godot C# pool for repeated projectiles, hit effects and transient combat UI; performance-critical.
- Runtime/Diagnostics/PerformanceDiagnosticsOverlay.cs: parity review against current Godot HUD; add actual frame-time, memory and pipeline-compilation reporting.
- Runtime/NPCs/AmbientVillagerWanderBehaviour.cs: port when original NPC models/scenes are available.
- Runtime/NPCs/DialogueSession.cs, NPCDefinition.cs, NPCInteractable.cs: dialogue data is represented in catalog/controller foundations, but complete interaction/session behavior and NPC scene population remain.
- Runtime/Crafting/CraftingRecipeDefinition.cs, CraftingStationInteractable.cs, PlayerCraftingController.cs: inventory service has recipe data and crafting logic; station detection, session UX and end-to-end scene wiring need parity tests.
- Runtime/Shops/PlayerEquipmentShopController.cs, ShopkeeperInteractable.cs: equipment data/UI foundations exist; full shopkeeper session, buy/sell transaction validation and original NPC integration remain.
- Runtime/World/AncientLeverInteractable.cs, AncientLockedDoorInteractable.cs, CampfireRestInteractable.cs, DestructibleWorldObject.cs, EnvironmentalHazard.cs, IWorldInteractable.cs, PlayerInteractor.cs, RegionDiscoveryTrigger.cs, RegionSpawnPoint.cs, ResourceNodeInteractable.cs, TreasureCache.cs, WorldMapController.cs, WorldMapDiscoveryTrigger.cs, WorldMapLocationDefinition.cs, WorldRegionGate.cs, WorldRegionLoader.cs, WorldShrineInteractable.cs: several concepts have Godot counterparts, but each interaction must be mapped and tested individually. Existing class presence alone does not prove parity.
- Any source file not named above still requires a source-to-Godot comparison before the migration can be marked complete. This ledger is not a license to delete or ignore a source module.

## Unity Editor tools: adapt intent, not UnityEditor code

The nine Unity Editor scripts remain available as reference. Their editor-only responsibilities are not gameplay runtime:
- Data bootstrap, generated-art postprocessing and scene builders should be replaced only where needed by reproducible Godot editor tooling or validated import scripts.
- Unity Android build scripts are replaced by the verified Godot/.NET/Android GitHub Actions workflow.
- Unity-specific URP/Input System setup scripts are superseded by Godot project settings and C# touch controls.
- Validation scene builders should become Godot scenes/tests, with behavior coverage tracked in the acceptance matrix.

## Source preservation rules

1. Never delete or overwrite Assets/EchoesOfTheRift/Runtime while behavior is still being ported.
2. Never rename original item, weapon, skill, region, boss, quest or save identifiers without an explicit save migration.
3. Preserve original Blender scene/generator/manifest and original FBX file bytes.
4. Do not run the Blender generator as part of a Godot migration build.
5. Do not fabricate missing production enemy/boss/NPC or four-region art with primitive or capsule substitutes.
6. Mark each module Implemented, Tested, Partial, Unverified, Blocked or Not Started in the acceptance tracker.
