# ECHOES OF THE RIFT — Unity to Godot 4.8 C# migration matrix

## Migration rules

The owner's engine decision on 2026-12-12 replaces Unity with Godot. All creative and gameplay scope from the uploaded master prompt remains active. Engine-specific Unity requirements (Unity Editor, URP, Unity Input System, ScriptableObjects, Animator/Unity packages and Unity Build Automation) are superseded by Godot-native equivalents.

No new repository is created. The active port branch is `migration/godot-4.8-csharp`, based on the existing `feature/unity-foundation` head. The original Unity source and its C# gameplay systems remain untouched in the repository root as the source/reference archive. Nothing is force-pushed or deleted.

Status labels:
- **C# port foundation** — a Godot C# implementation exists.
- **Partial** — initial source port is present but parity/acceptance work remains.
- **Preserved original** — original C# source or art file remains unchanged and is copied or referenced.
- **Pending** — not yet ported.
- **Unverified** — requires Godot import/compile/runtime/Android evidence.

## Engine and tools

| Requirement | Unity source preserved | Godot implementation | Status |
|---|---|---|---|
| Engine and language | Unity 6000.3.30f1 / C# source | Godot 4.8 Stable Mono + .NET 10 C# | C# project created; Android support is experimental and early CI gate required |
| Native performance layer | Unity native engine | Godot native C++ runtime; optional C++ GDExtension only for measured hot paths | Native engine used; no unnecessary plugin |
| Art workflow | Blender 5.2.5 LTS source/generator and generated FBX assets | Same original Blender source and FBX files copied byte-for-byte; Godot ufbx importer | Preserved; import still needs validation |
| CI/build | Unity cloud-build scripts and source tests | Python validation + Godot Mono + .NET 10 + Android SDK/JDK + ARM64 export | Workflow configured; no APK until run passes |
| Mobile renderer | URP mobile settings | Godot Mobile renderer, Android ARM64, landscape | Configuration authored; device profiling pending |

## Functional parity inventory

| System / master-prompt scope | Source effort already made in Unity C# | Godot C# destination | Current status |
|---|---|---|---|
| Original hero and forms | Four original skinned hero FBX forms; 20-bone rigs and 19 clips/form | `godot/art/characters/`, PlayerCharacter and TransformationController | Exact source assets preserved; FBX import/rig playback pending |
| Verdant Reach environment | Original Blender river/forest/ruins/shrine; LOD0/1/2 and terrain collision | `godot/art/verdant_reach/`, WorldBuilder | Exact assets preserved; runtime import pending |
| Other regions | Unity region recipes and graybox generators; no final art in verified manifest | Five RegionDefinitions and future native Godot region scenes | Content plan/data preserved; production environments pending |
| Third-person movement and camera | ThirdPersonPlayerMotor, OrbitCameraRig, lock-on logic | PlayerCharacter, CharacterBody3D, SpringArm3D | Basic camera-relative movement, jump, sprint, dodge and orbit drag ported; test pending |
| Android multi-touch | Unity mobile touch router, joystick/actions and left-hand support | MobileControls Control with independent joystick, camera pointer and action pointers | Initial touch routing ported; device gesture/accessibility tests pending |
| Six weapon categories | Six WeaponDefinition profiles and distinct strike/query behaviour | GameCatalog weapon records + CombatController | Six profiles and per-swing target de-duplication ported; unique animation movesets, bow/energy projectile variants and combo chains incomplete |
| Combat | Hit windows, light/heavy/charged attacks, block/parry, dodge, lock-on, hit reactions | CombatController and PlayerCharacter | Light/heavy timing, hit target gating, stamina, guard/perfect-block timing and basic skills ported; charged/aerial/sprint/weapon-specific combos and lock-on incomplete |
| Eight energy techniques | Eight special technique definitions and ability caster | GameCatalog.Ablities + CombatController + EnergyProjectile | Data definitions, cooldown/energy spend, dash, projectile, area and delayed actions started; each skill's bespoke VFX/audio/hit behavior incomplete |
| Ten enemy archetypes | EnemyBrain archetypes, telegraphed attacks, cache, obstacle handling | EnemyCharacter + GameCatalog.Enemies + NavigationAgent3D | All ten archetype records, chase, wind-up, warned-position attack, distance-based thinking and damage loop ported; role-specific AI/navigation tests pending |
| Five bosses | Five BossDefinition phases/telegraphs/progression | BossCharacter + GameCatalog.Bosses | Definitions and phase escalation foundation ported; unique phase attacks, boss models, arenas and acceptance tests pending |
| Four transformations | Four unique source FBX forms, unlock/save links, presentation hooks | TransformationController and preserved form FBXs | Energy cost/duration/unlock/model switch ported; four cinematic sequences, animation sync and unique form abilities pending |
| Player resources and progression | Health, energy, stamina, XP, attributes, six skill trees | GameState + ProgressionService | State, regeneration, XP leveling and stat upgrades ported; skill graph/effects/balance UI pending |
| Inventory/equipment/crafting | Stack inventory, currency, armour/weapons, shop/craft definitions | InventoryService | Item stacking, transaction checks, potions, currency and 3 recipes ported; complete equipment catalogue, upgrades and merchant UI pending |
| Quests/NPCs/dialogue | Main and side quest arcs, 4 bilingual quest givers, scoped signals | QuestService + future NPC dialogue controllers | Four quest definitions, acceptance/progress/reward/idempotence foundation ported; dialogue/NPC population and quest-journal UI pending |
| Five regions / open world | Five region definitions, sites, village hubs, residents, patrols and secrets | GameCatalog.Regions, WorldService, WorldBuilder | Region gating/discovery/shrine/fast-travel state ported; only original Verdant Reach environment model is present, other four authored regions/streaming pending |
| World interactions | Keys/doors, levers/bridges, chests, shrines, campfires, hazards and resources | WorldInteractable and WorldService | Shrine/cache/resource/campfire foundation; key/door/lever/bridge/destructible/hazard parity pending |
| Map and fast travel | Discovered-only map and shrine gating | WorldService | Persistent location/shrine/region state; map UI and streamed transition pending |
| Weather/day-night | World atmosphere controller, day cycle and region weather | WorldAtmosphere | Time and regional weather selection started; sky, fog, snow/rain/ash VFX and ambience pending |
| Menu/opening/HUD | Arabic-first menu, new/continue, skippable opening, premium Canvas HUD | MainMenuController, MainMenuBackdrop, OpeningCinematic, GameplayHud | Basic flow and diagnostic FPS text ported; production cinematic art/audio and complete HUD panels pending |
| Arabic-first localization | RTLTMPro integration and bilingual terms in source | LocaleService and Godot RTL Control direction | Arabic/English basic labels, RTL direction and locale switching; shaping/font coverage and Android QA pending |
| Offline save | Three slots, checksums, backups, schema migrations through Unity schema v8 | SaveService + snapshots from all services | Three slots, atomic temp-file replacement, checksum, backup/restore foundation; import/migration of old Unity schema-v8 saves pending |
| Audio | Music/SFX/ambience channel settings; original sound assets absent | AudioManager buses | Independent volume buses and saved settings; original music/SFX and event wiring pending |
| Mobile performance | Presets, LOD, pooling, diagnostics | Mobile renderer, LOD imports, navigation, streaming/profiling roadmap | FPS/frame-time overlay foundation; three presets, GPU/memory/thermal/battery/real-device profiles pending |
| QA | Prior Unity Python source tests and unexecuted Unity test source | Godot C# smoke/integration test scene + Python validation | Test code and CI configured; Godot compile/import/test/Android export not verified yet |

## No-regression commitments

- Keep all five regions and names: Verdant Reach, Ember Scar, Frostveil, Drowned Mire and Hollow Citadel.
- Keep all six weapons, eight energy abilities, four transformation forms, ten enemy roles, five bosses and six skill-tree groups.
- Keep Arabic-first UI with English option; offline save, three slots and durable progression.
- Keep Realme X2 Pro / Android 11 as the reference target; 60 FPS is a measured goal only.
- Preserve all original Unity source, Blender source, generated FBX files and manifests; do not regenerate or replace art assets.
- Do not use paid assets, paid services, paid runners, Unity Build Automation, Codespaces, TinyFish, payment cards or pay-as-you-go.
- Owner uses only an Android phone; deliver APK through GitHub artifact/release once CI succeeds.
- Never say Unity C# source compiles in Godot without a real port; APIs must be ported to Godot C#.

## Acceptance gates

1. Godot 4.8 Mono opens the project; .NET 10 C# compiles; C# smoke tests pass.
2. All original FBX assets import, hero rigs/clips are visible, and first region loads.
3. ARM64 debug APK exports and passes ZIP/manifest/ABI integrity checks.
4. Movement, camera, multi-touch, weapon movesets, hit windows, enemy/boss AI, transformations and three-slot saves pass runtime tests.
5. Five regions are meaningfully explorable; NPC/dialogue/quests, map, discovery, interactions, fast travel and world streaming work.
6. Production art/audio/UI, Arabic font shaping and profiling are accepted.
7. APK installs on Realme X2 Pro; frame time, memory, heat, battery and stability are measured.

Never mark an acceptance gate complete based on file presence, code text or a successful Python test alone.
