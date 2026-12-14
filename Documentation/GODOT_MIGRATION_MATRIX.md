# ECHOES OF THE RIFT — Godot 4.8 C# migration matrix

Updated: 2026-12-14.

## Migration rules

The owner's later engine decision is Godot 4.8 Mono with C# / .NET 10 as the gameplay language. All creative scope from the original ECHOES OF THE RIFT master prompt remains active. Unity-specific APIs are superseded by Godot-native C# equivalents; the original Unity C# source remains in the repository as the source/reference implementation.

This is a staged engine migration, not a claim that a completed AAA game already exists. A source implementation is not marked verified until Godot imports it, compiles it, the runtime tests pass and the exported APK is exercised on the target phone.

No new repository has been created. Current work is on `feature/godot-mobile-rendering-foundation`; draft PR #2 targets `migration/godot-4.8-csharp`. No existing source branch is force-pushed or deleted.

## Engine, source and build

| Area | Existing source / scope | Godot destination | Status |
|---|---|---|---|
| Engine | Preserved Unity 6000.3.30f1 C# source foundation | Godot 4.8 Stable Mono, C# / .NET 10, Android Mobile renderer | Run #20: solution build, Godot import, 48/0 smoke tests and ARM64 export passed; physical-device acceptance pending |
| Native layer | Unity native engine | Godot native C++ runtime; optional C++ GDExtension only for measured hot paths | Native engine used; do not add arbitrary extensions |
| Art source | Existing FBX, Blender source, generator and manifest | Same source files copied byte-for-byte into `godot/art/` | Git blob IDs are pinned in validation; Godot FBX import/rig/material acceptance pending |
| CI | Existing Unity-oriented tests and scripts retained | Standard GitHub Actions: .NET 10, Godot Mono, Android SDK/NDK, ARM64 export | Run #20 passed compile/import/48 tests/export/archive/manifest/ABI; managed C# assembly verified inside APK |
| Free/cost policy | No paid build dependency | Open-source Godot and standard included GitHub Actions only | If free Actions allowance is exhausted, stop rather than enable billing |

## Original art confirmed in the repository

The current committed Unity art tree and art manifest contain exactly these production groups:

- Four distinct, skinned hero FBX forms: Rift Awakening, Wildheart Ascension, Astral Ascendant and Rift Sovereign. Each original manifest entry records its own 20-bone rig and animation clips.
- Verdant Reach environment FBX LOD0, LOD1 and LOD2 plus the separately authored terrain-collision FBX.
- Original Blender source scene, asset generator source and art manifest.

The checked art tree does not currently contain production enemy or boss models, NPC character models, or production environments for Ember Scar, Frostveil, Drowned Mire and Hollow Citadel. Those content slots are deliberately not filled with newly generated images, primitive stand-in characters or fabricated environment models. The original Unity and Blender files are retained unchanged.

## Functional migration inventory

Status meanings:
- **C# foundation** — Godot C# implementation exists; compilation/runtime still unverified.
- **Partial** — a first usable mechanic is ported but the original scope is broader.
- **Original preserved** — source asset or source C# remains unchanged.
- **Blocked by original art** — logic/data exists, but verified original model/region content is absent.
- **Unverified** — needs successful Godot import/compile/runtime/Android evidence.
- **Pending** — not yet ported or not yet implemented.

| Master-prompt requirement | Godot C# destination | Honest current status |
|---|---|---|
| Original hero and transformation forms | PlayerCharacter, HeroAnimationDriver, TransformationController and four preserved FBX forms | All four original FBX files are preserved; C# locates imported AnimationPlayer clips and binds the selected original model. Godot's FBX rig/clip import and physical animation playback remain unverified |
| Original Verdant Reach | WorldBuilder imports original LOD0/1/2 and original collision FBX | Source assets preserved; LOD and terrain-collision import still require successful Godot import and scene validation |
| Other four regions | GameCatalog, WorldService region progression and map definitions | Names, original unlock levels, weather metadata, locations and gates exist. Region travel is blocked because their original production environment assets are not present in the verified repository batch |
| Third-person camera/movement | CharacterBody3D, SpringArm3D, camera-relative movement | Walk/run, jump, dodge and orbit drag code present; slopes, ledges, traversal, camera feel and performance need runtime/device QA |
| Android multi-touch | MobileControls and PlayerCharacter | Multi-pointer joystick/actions/camera, sprint, lock-on, two-finger camera zoom, safe areas, mirrored left-handed layout, control scaling, vibration and stuck-touch reset are authored; no physical-device verification yet |
| Six weapon types | GameCatalog weapons and CombatController | Six type profiles plus the starter training sword, individual light/heavy windup/active/recovery values, charged heavy, buffered chain and ranged bow projectile are authored. Six fully unique animation-driven movesets, attachment sockets, weapon trails and balance are incomplete |
| Combat | CombatController, PlayerCharacter, TargetLockController and EnemyCharacter | Light/heavy hit windows, target de-duplication, stamina, charging, combo buffer, dodge, guard, timed perfect parry, target-lock and knockback are authored. Aerial/sprint/finisher/counter parity, high-quality reaction animation, camera/audio hit feedback and combat acceptance tests remain pending |
| Eight energy techniques | GameCatalog abilities, CombatController and EnergyProjectile | Eight data records and early projectile/dash/area/weapon-enhancement/delayed behaviors exist. Unique original per-skill art/animation/audio, hit rules, VFX and form ultimates are incomplete |
| Ten enemy archetypes | EnemyCharacter and GameCatalog.Enemies | Ten archetype records, chase/telegraph, melee/ranged behavior foundations, rewards and throttled thinking are authored. Verified production enemy art and role-specific AI/navigation are absent/unverified; WorldBuilder does not spawn substitute enemies |
| Five bosses | BossCharacter and GameCatalog.Bosses | Five names, region, health, phase count, speed, rewards and phase escalation foundation exist. Production boss models, arenas, signature phase attacks, cinematics and runtime acceptance are blocked/pending; no capsule boss is spawned as a substitute |
| Four transformations | TransformationController, original form FBXs and HeroAnimationDriver | Four unlocks/costs/durations/multipliers, model switching, generic original transform entrance/exit clips and skip-safe control restoration are authored. Unique choreography, full form movesets and imported animation validation remain incomplete |
| RPG attributes and six skill trees | GameState, ProgressionService and GameCatalog.Skills | XP/levels, vitality/strength/agility/spirit, skill points, prerequisite validation and six original starter skills (one per tree) are authored. A wider balanced skill graph is not in the original starter data and is not fabricated |
| Inventory/crafting | InventoryService, GameCatalog.Items and Recipes | Stack limits, capacity checks, consumables, currency, original item IDs and three recipes are authored; in-game inventory/crafting UI is now wired. Complete loot drop catalogue, merchant economy, item balance and runtime QA remain pending |
| Equipment and upgrades | EquipmentService and GameCatalog.Weapons/Armours | Five armour entries, unlock/equip, weapon/armour upgrades, reduction/health effects and persistence are authored; equipment UI now exposes them. Full equipment visuals, attachment rigs and balance are pending |
| Quests and NPCs | QuestService, original 13 NPC dialogue records, NpcDialogueController | Eight quest definitions, multi-objective signals, rewards, journal and original dialogue data are authored. NPC models/scene population are blocked by absent verified NPC art; end-to-end quest QA remains pending |
| World interactions | WorldInteractable, WorldDestructible, EnvironmentalHazard, WorldPersistentState | C# shrine, key-door, cache, lever/bridge, resource, campfire, destructible and hazard logic exists. Only original Verdant shrine/bridge discovery hooks are connected to the imported scene; unmodelled objects are not fabricated |
| Exploration/map/fast travel | WorldService and GameplayHud | Five-region map metadata, discovered-only entries, saved shrines and map/journal UI exist. Fast travel requires a discovered, activated shrine and an imported original region; the other four regions remain blocked |
| Weather/day/night | WorldAtmosphere and RegionDefinition | Time cycle, sun/ambient/fog changes and region-specific weather-state selection are authored. Rain/snow/ash particles, surface response, storm audio and device tuning remain pending |
| Main menu and opening | MainMenuBackdrop, MainMenuController, OpeningCinematic | Menu loads original hero and Verdant environment FBX, bilingual New/Continue, slots, settings and a text-led skippable opening exist. Premium cinematic art/audio and scene transitions need QA |
| HUD | GameplayHud | Health/energy/stamina/XP, transformation duration, enemy lock target, boss health, ability cooldown labels, map, journal, inventory, equipment, skills, pause/save and return-to-menu screens are wired in C#; layout/accessibility remain unverified on phone |
| Arabic/English | LocaleService, Godot Control RTL/LTR layout | Arabic-first labels and locale switching exist. Arabic font glyph coverage, shaping, mixed-direction strings, subtitle fit and full Android UI QA are unverified |
| Offline saves | SaveService and snapshots from all systems | Three slots, active slot setting, checksum envelope, atomic temporary file, backup recovery, Android lifecycle handlers and Unity schema-v1–v8 import DTO are authored. CI smoke tests include disk save/load for a slot; restart/device lifecycle and legacy-save compatibility remain unverified |
| Audio | AudioManager | Music/SFX/Ambience buses and saved volumes/settings exist. Original audio content is not present in the verified art batch; final event/music/audio mix is pending |
| Mobile performance | MobilePerformanceProfile, mobile renderer and original LOD | Runtime 3D resolution scale, frame cap, shadow distance/mode and LOD distance scaling use the saved quality preset. Profiler, GPU/memory/thermal/battery metrics and Realme X2 Pro measurement are pending |
| QA/build | Python source validator, C# smoke test scene, Android workflow | Run #20: .NET solution build and resource import succeeded; 48 passed / 0 failed; ARM64 APK archive, manifest and ABI passed; managed C# DLL confirmed. Realme X2 Pro installation and profiling remain pending |

## No-regression commitments

- Keep the five regions, six weapon types, eight techniques, four transformations, ten enemy archetypes, five boss records and six skill trees from the original project.
- Keep Arabic-first UI, English option, offline progression, three save slots and original identifiers.
- Keep Realme X2 Pro / Android 11 as the reference phone; 60 FPS is only a measured target.
- Preserve Unity C# source, Blender source, original FBX files and manifest; do not run the Blender generator or replace missing models with generated art.
- Do not use paid assets, services, paid runners, Unity Build Automation, Codespaces, TinyFish, cards or pay-as-you-go services.
- Use Godot C# for gameplay logic; do not silently move core gameplay to GDScript.
- Never mark a task accepted because a file exists or text has been authored. Require Godot compile/import, runtime tests and device evidence as appropriate.

## Acceptance gates

1. Godot 4.8 Mono project imports; .NET 10 C# compiles; C# smoke tests and save tests pass.
2. Four original hero FBX rigs/clips and Verdant Reach environment/collision import, display and animate correctly.
3. Android ARM64 debug APK exports and passes archive/manifest/ABI integrity.
4. Movement, camera, multi-touch/pinch, combat, hit windows, parry, forms, original animation playback, three-slot saves and Unity save migration pass runtime tests.
5. NPCs, quest chains, map/discovery, region streaming, shops, interactables and all five worlds have original production assets and work end to end.
6. Audio, Arabic shaping, UI, mobile memory/GPU/thermal/performance and device stability are accepted.
7. APK installs on Realme X2 Pro / Android 11 and is measured in real play sessions.

Never mark an acceptance gate complete based only on source presence, a successful Python contract test or a workflow start.

---

## Current technical build evidence

- Initial migration workflow run stopped in the old Android setup action before source compilation.
- The corrected workflow then stopped during SDK licence acceptance because a closed pipe was treated as a failure under shell `pipefail`.
- A further workflow revision now ignores only the `yes` producer's early pipe closure and then independently verifies `sdkmanager --licenses` succeeds and reports all licences accepted.
- The subsequent workflow must reach the Godot import and .NET compile stages before code correctness is known.
