## Confirmed no-cost Unity headless licensing limitation — 2026-12-11

The added GitHub Actions Unity CLI experiment installed Unity CLI 1.3.0 and Unity 6000.3.30f1 with Android modules, but the run stayed at interactive Personal sign-in. It did not reach Unity Editor project import or C# compilation. This is not a newly discovered code error: Unity's official CLI guidance says service-account authentication cannot activate an Editor license, and Unity 6.3's manual .alf/.ulf activation method does not support Unity Personal. A login previously completed in Dashboard/UBA is not a license session on a fresh ephemeral GitHub runner. The experiment's workflow has been removed; do not repeat the same OAuth flow as a supposed fix. The existing saved UBA target is the only current phone-only Unity Editor path, and is limited to the account's included monthly DevOps allowance. No paid fallback is permitted. See `Documentation/FREE_UNITY_CI.md`.

# Known issues and blockers

Last checked: 2026-12-11.

## Build blockers

- Unity Dashboard is authenticated and the exact GitHub repository/Default Android target are connected. UBA Build #1 ran on the included free-tier Windows Micro worker: repository checkout succeeded, but the Unity 6000.3.30f1 build step failed during C# compilation with 21 reported compiler errors. The worker consumed 4:36 of the included Windows allowance; no payment method or paid plan is configured and no paid settings were changed. No APK was produced.

- Build #1 findings have source fixes on `feature/unity-foundation`: four duplicate public members removed from `PlayerEquipment.cs`; missing `EchoesOfTheRift.Diagnostics` imports added to the three runtime callers; `com.unity.modules.animation`, `com.unity.modules.audio` and `com.unity.modules.particlesystem` pinned at `1.0.0` in the package manifest. Regression tests cover all three findings. These fixes have passed repository source CI (103 Python tests), but a second Unity Editor compile is still required.
- Build #2 reached Unity compilation but failed on `CS0246` for `TouchControl` in `MobileTouchInput.cs(112,35)`. The Input System API defines `TouchControl` in `UnityEngine.InputSystem.Controls`; that namespace is now imported and covered by a regression test/validator. Repository Quality Gate run #48727048715 passed 104 Python tests. Build #2 did not execute the pre-export method or Android export. A third worker compile remains required; no APK exists.
- Build #4 checked out the branch and resolved packages, then failed compilation with five distinct findings: ambiguous `Random` in `BossBrain.cs`; unresolved `QuestSignalBus` in `WorldMapDiscoveryTrigger.cs`; and unresolved `GameLocale` in `TreasureCache.cs` (two references each). These are fixed by explicitly qualifying `UnityEngine.Random` and importing the existing `EchoesOfTheRift.Quests` and `EchoesOfTheRift.Localization` namespaces. The latest source-only Repository Quality Gate run #421 passed 142 tests, but no later Unity C# worker result is confirmed. Build #4 did not reach pre-export, URP/scene generation, Unity tests or Android export; no APK exists. A new cloud compile is still required.

- Active Input Handling was not previously explicit in the repository. The Editor bootstrap now selects Input System Package (New) in global Player Settings and the active Build Profile override, and both Android build paths validate it. This is still source-level evidence; the next UBA worker must confirm the serialized setting and package import after the latest namespace fix.

- No local Unity Editor, Blender, Android SDK/NDK, Gradle or adb is available in this execution session; the pinned Unity Editor can only be tested through the connected cloud worker.
- Unity workers have proved checkout and package resolution, but Unity C# compilation still failed before pre-export. All currently reported compiler findings have source fixes; a new worker compile is required to verify them. The cloud pre-export scene/URP preparation still needs an actual successful execution.
- URP package is pinned. An Editor command now creates/assigns the URP asset and Android builds fail when the active pipeline is not URP; this command has not been executed in Unity, so GraphicsSettings/QualitySettings still need real Editor verification.
- The UBA pre-export method can generate the main menu, opening cinematic, validation scene and five regional graybox scenes without an interactive dialog. Regional graybox scenes now carry a recipe-version marker; a future version bump rebuilds only scenes carrying the generator's marker and leaves unmarked hand-authored scenes alone. This protocol is source-tested but has not run in a real Unity worker; generated scenes are not yet committed or tested.
- Android ARM64/IL2CPP Player settings are specified and source-checked by the cloud pre-export hook, and two UBA workers have run, but compilation failed before the hook could execute. No APK exists.
- GitHub Actions performs source validation only; it does not compile C# or execute Unity tests.

## Gameplay gaps

- Protagonist and enemy art are procedural primitive blockouts, not finished production models, rigging or animations.
- Enemy melee and ranged attacks now check line of sight; melee hits also require a forward-facing arc, and ranged enemies use the existing obstacle probes to reposition when blocked. Non-ambush regional encounters receive cyclic four-point patrol routes and pause at waypoints before resuming; ambush enemies remain hidden until triggered. Patrol decisions share the existing distance-throttled AI tick, while frame-based motion is preserved. These protections are source-tested only. Full NavMesh routing and Unity PlayMode validation remain outstanding.
- Combat now includes a brief perfect-parry window, attacker stagger reward, target lock with camera/hit alignment, buffered follow-up input and category-dependent combo chain lengths. Six weapon categories have different source hit behaviour: dual blades perform two timed light strikes, greatsword uses a wide frontal cleave, spear uses an extended capsule thrust, bow launches a ballistic projectile, energy weapon heavy attacks pulse radially, and single sword retains a balanced frontal strike. Enemy AI decision cadence scales with distance while motion remains frame-based. Unique authored animation clips/controller wiring, production projectile visuals/trails/impact audio, counter follow-ups, hit-stop, aerial/sprint/charged attacks, finishers and Unity PlayMode tests remain.
- Six weapon categories now have distinct source-level attack shapes/timing and category/combo/style Animator metadata, with bow projectile flight and lock-on trajectory compensation. Production per-weapon clips, Animator Controller transitions, drawn/released bow animation, projectile art/VFX/audio, charged shot tuning and Unity hitbox/PlayMode testing remain.
- Four transformation data forms still lack distinct final models, bespoke animations and four unique full cutscenes. A reusable source presentation hook now supports optional per-form ParticleSystem/audio clips, Animator start/end triggers, a short camera FOV pulse and camera shake. No form-specific assets have been assigned or validated in Unity.
- Eight ability behaviours are represented in code, but final authored VFX/audio, bespoke animation, balancing and tests remain.
- NPC dialogue now defines eight bilingual quest givers: Mira, Rami, Sahar and Nabil in Verdant Reach, plus Marek (Ember Scar), Eira (Frostveil), Salim (Drowned Mire) and Veyra (Hollow Citadel). Four region-specific quest arcs each require both a scoped resource collection signal and discovery of a named forge/cavern/chapel/vault landmark. Each of the eight quest givers also has a personalized Arabic/English response after the linked quest is completed; completed quests are not offered again and active quests cannot be accepted twice. Five further non-quest village residents (Alen, Baran, Helia, Sada and Orin) have two-line Arabic/English dialogue and four-point ambient plaza routes; their capsule roots are raised to floor level and their route points follow the actual spawned root. They use the same dialogue system but do not offer quests. A scrollable quest journal lists active objectives/progress and completed quests, and pauses/restores gameplay. Resident/quest scene playback, route collisions, rewards and save/reload have not been run in Unity.
- Boss models, arenas, boss-specific cinematics, unique attack animation and polished encounter design remain.
- Inventory/currency/consumables, chest rewards and weapon/armour progression APIs exist. Four resource nodes, an interactive crafting station and three transactional recipes are now in source. A visible inventory panel supports item quantities, currency and consumable use; Unity interaction tests, broader loot tables, Unity interaction tests, merchant pricing balance and full crafting progression remain incomplete. Blacksmith, herbalist and trader interfaces are now present in source and each successful purchase is checkpointed.
- Five region generators now include ten discoverable cave/dungeon/secret sites with placeholder entrance structures, five discoverable settlement/rest hubs (huts, campfire recovery, crafting table, region-appropriate merchant and one non-quest bilingual resident with a cyclic plaza route), two enemy-archetype encounters with patrol/ambush behaviours, two resource nodes, one stable-ID destructible deposit and one damage-tuned environmental trigger hazard per region. Five different graybox boss arena layouts now match their regional identity. These are generated graybox recipes, not finished cave interiors, dungeons, villages or production environment art; the scenes have not yet been generated or tested in Unity. Regional enemy encounters include source-configured patrol paths; this does not yet provide full NavMesh pathfinding or live obstacle-rich patrol validation. The validation scene also includes a chest-supplied ancient key, key-locked door, lever-raised bridge, campfire and damage vent. Schema-v7 flags persist opened caches/doors, activated bridges, destroyed deposits and collected drops; pending drops return after reload and collected drops do not respawn. Unity PlayMode save/reload testing remains pending. Production terrain, water/waterfalls, villages, wildlife, authored dungeons/interiors, secrets, patrols and final shrine/map art remain.
- Weather/time source controls directional light, ambient light, regional fog and generated VolcanicAsh/Snow/RiftStorm ParticleSystem bindings through the same WorldAtmosphereController. Particle counts are bounded and playback follows the region's default/current weather. Scene timing, visual quality, sky, wind/surface effects, rain variants and weather audio still need Unity/device verification.
- Main menu source and Editor bootstrap now include a runtime procedural 3D hero and rotating Rift portal, fading entrance and smooth scene transition; generated scenes are still not created in a real Unity Editor session. This remains graybox presentation, not original final logo/hero art or a skippable opening cinematic. Polished Canvas UI, original logo artwork, authored cinematic animation/VFX, menu music and UI sound assets remain. The new opening is a scripted graybox camera sequence and has not been run in Unity. The performance overlay has not been run or profiled on the target phone. A configurable settings panel and separate audio-channel source are now implemented in source; category-tagged AudioSources and device verification remain.
- RTLTMPro 4.0.0 is pinned and GameLocale now applies Arabic shaping/bidirectional reordering to current IMGUI text across HUD, menu, inventory, journal, mobile controls, opening cinematic, settings, world map, shops, crafting and performance diagnostics; key panels/action rows mirror in RTL. A regression test covers these screens and the map's Screen.width calculation. This remains source-only: the package has not been resolved or compiled in Unity, no licensed Arabic TMP font/fallback chain has been added, current screens still use placeholder IMGUI, and full Canvas/Android RTL verification is pending. Eight techniques and four forms have explicit English names, and the five regions now have translated display names; all remaining menu, quest, NPC, item and notification strings still require a full English-language playthrough review.
- Save schema v7 captures stamina, progression, quests, inventory, currency, weapons/armour/upgrades, bosses, regions, transformations, language, mobile settings and persistent world-interaction flags. Schema-v5 saves migrate with full starting stamina; schema-v6 saves initialize world-state arrays while preserving existing progression. Three independent save slots use separate files and backups; the original single-save file is read as slot 1 and migrates on its next save. Application restart, interrupted-write and Android lifecycle tests remain pending.

- Region startup now preserves the saved position and a checkpoint is written after transitions; Unity additive-scene PlayMode testing is still required.
- Boss completion is idempotent and shockwave hits are deduplicated in source; boss return/reward PlayMode testing is pending.
- Map location discovery is saved and the map only offers fast travel to discovered shrine definitions. Additive scene streaming, shrine interaction and device UI still need PlayMode verification.
- Target lock and perfect parry exist in source; target selection, camera framing and boss stagger timing require Unity PlayMode tuning.
- Mobile settings apply Unity quality/frame-rate preferences, touch scaling/left-hand layout, haptics, camera shake, URP render scale, texture mipmap detail, shadow enable/quality/distance, LOD detail scale and soft particles. These graphics preferences persist in schema v8; the v7 migration preserves progression/world state and initializes only the new display fields. Touch hitbox precision, safe-area fit, pinch-zoom gesture tuning, URP visual correctness and device behaviour remain unverified.

- The settings screen now exposes URP render scale, global texture mipmap detail, shadow enable/quality/distance, LOD detail scale and soft particles. They are source-wired and saved in v8; no performance benefit or visual quality has been measured on device.

- A persistent runtime pool now reuses prefab/primitive ability, enemy and boss projectiles, boss telegraphs and timed ability effects, with bounded retention and lease-safe returns. It does not yet cover every transient world object, and its GC/frame-time effect has not been measured.

## Device / performance

No APK installation or target-device FPS, frame-time, crash, memory, CPU/GPU, temperature, thermal or battery test has been performed. Source now includes a diagnostics overlay, but no runtime measurements have been collected. 60 FPS remains a target only. Realme X2 Pro device acceptance is pending.

## Governance / cost

GitHub admin and push permissions were verified. Branch protection settings were not independently verified. No paid service, purchased asset, signing key or external spending action was created.

- Heavy attacks now charge through keyboard/action or held mobile input; normal release fires, while touch cancellation, focus loss, application pause, in-game pause, light attack or dodge cancels the hold. Charge scales damage up to a configured cap and adds stamina cost. Sprint and airborne contexts add damage/reach/height and optional Animator metadata. A temporary IMGUI charge meter is present; timing, animation, input order and balance still require Unity PlayMode/device validation.


## Premium inventory and quest journal Canvas — 2026-12-11

- Scrollable inventory and quest journal Canvas panels are now connected to the live inventory and quest data in the generated validation scene. The previous IMGUI versions are hidden while the Canvas view is active.
- Repository source validation and Python regression checks passed in push run #535 and pull-request run #536.
- Unity import/compilation and visual/runtime testing remain pending: TextMeshPro Arabic font coverage, safe-area layout, list scrolling, consumable use, pause/resume, touch interaction and Android device rendering still need direct Unity/device evidence.


## Premium discovered-only world map Canvas — 2026-12-11

- Added a Canvas/RTLTextMeshPro world map view with a discovered-region list, discovered site list and shrine fast-travel buttons. It uses the existing `WorldDiscoveryState` and `WorldMapController` rules rather than exposing hidden map data or bypassing travel validation.
- The new view is wired into the generated validation scene and suppresses the previous IMGUI map.
- GitHub source Quality Gate #551 (push) and #552 (pull request) passed on the new source head.
- Remaining acceptance: real Unity compilation/rendering, Arabic font coverage, responsive safe-area layout, touch scrolling, live discovery updates, additive region travel and Android device validation. The current panel is not yet the final illustrated cartographic map. No Unity build was run for this change.


## Premium crafting and merchant Canvas — 2026-12-11

- Added scrollable RTLTextMeshPro Canvas panels for recipe crafting and three merchant roles (Blacksmith, Herbalist and Trader). Actions call the existing game controllers and save path; the previous IMGUI windows are suppressed while the Canvas view is active.
- Crafting and purchase checks show material, slot and currency constraints; unavailable actions are disabled. Inventory/equipment events are ignored during an in-flight UI transaction to prevent destroying list controls during their own callback. Lists rebuild on state changes/actions, not on a recurring timer.
- Gameplay touch controls are suppressed while commerce modals are open.
- Source Quality Gate #578 (push) and #579 (pull request) passed. Unity import/compilation, Canvas/TMP rendering, Arabic fallback font, device touch, save lifecycle and Android acceptance remain pending. No Unity cloud build was run.


## Premium diagnostics Canvas and HUD efficiency — 2026-12-11

- Added a Canvas/RTLTextMeshPro presentation for the existing diagnostics source, plus a HUD toggle and suppression of the legacy IMGUI diagnostics panel while the Canvas is active.
- HUD source now retries boss discovery at most every 1.5 seconds when no valid boss is tracked, and reuses a fixed touch-state array. A stale identifier found during review was corrected and guarded by regression checks.
- GitHub Quality Gate #614 (push) and #615 (pull request) passed repository metadata validation and 193 Python/source-contract tests. The earlier source-gate failures #604–#608 were validator defects, not Unity or C# compile results; they were corrected before the passing checkpoint.
- **Still unverified:** Unity import/C# compilation, Canvas runtime rendering, Arabic TMP font coverage, actual diagnostics values in a running player, Unity Profiler results, Android APK, Realme X2 Pro FPS/frame-time/thermal/memory/battery/crash measurements. The diagnostics overlay is a measurement interface, not evidence that the target device meets 60 FPS.
- The Unity Editor remains pinned at 6000.3.30f1. No Unity cloud build was run for this source/UI checkpoint.


## Opening cinematic Canvas presentation — 2026-12-11

- Replaced the opening sequence's runtime presentation source with a Canvas/RTLTextMeshPro view for timed bilingual captions, skip, loading and retryable scene-load errors. The original controller remains responsible for camera movement, elapsed time, touch/keyboard skip input and loading the gameplay scene.
- The generated opening-scene builder attaches the Canvas, and legacy IMGUI drawing is suppressed while it is enabled. Quality Gate #633/#634 passed 194 Python/source-contract tests.
- **Still unverified:** Unity scene generation/import/compilation, actual caption timing and safe areas, skip/retry interaction, Canvas/TMP rendering, Arabic licensed font/fallback, cinematic fade, Android playback. The cinematic art itself is still graybox and no final authored soundtrack/VFX/animation has been added. No Unity cloud build was run.


## Cross-screen legacy IMGUI handoff audit — 2026-12-11

- Added an automated contract covering the 11 known legacy IMGUI presentation screens paired with Canvas views. Each `OnGUI()` method must return immediately while its Canvas replacement is active; the repository validator and Python regression test enforce the exact guard.
- Quality Gate #645 (push) and #646 (pull request) passed 195 Python/source-contract tests.
- This does not prove rendered layout, actual Unity lifecycle or Android usability. Unity import/C# compile, scene generation, PlayMode, touch interaction, Arabic TMP fonts and device testing remain pending. No Unity cloud build was launched; the pinned Editor remains `6000.3.30f1`.


## Enemy navigation scalability checkpoint — 2026-12-11

- Added scored multi-angle obstacle avoidance and shared/rate-limited Player-tag discovery; Quality Gate #666/#667 passed 198 Python/source-contract tests.
- The first validator attempt #664/#665 failed because its string slice treated the new resolver as part of `Think()`. The validator was corrected to isolate the two methods, and the final checkpoint passed. This was a repository-validator issue, not evidence of a C# compilation.
- Full navigation around complex geometry, ledges, dynamic doors, narrow passages, multiple simultaneous enemies and region streaming still requires Unity PlayMode tests. Full NavMesh/pathfinding is not implemented/accepted yet.
- The current execution environment has no Unity Editor, C# compiler or Blender executable and no connected UBA action; no Unity compile, APK or device profiling was performed.


## Active melee hit windows and per-weapon timing — 2026-12-11

- Melee attacks now use short per-weapon active windows that sample the existing NonAlloc hit shapes across frames; each `CombatHealth` is deduplicated for a complete swing, while dual blades reset between their two distinct strikes. Bow remains one projectile per input.
- The overlap buffer is 64 colliders and logs once per player when full. This makes saturation visible but does not guarantee coverage beyond that capacity; dense encounters still require profiling and hit validation.
- Six generated weapon categories now have different light/heavy wind-up, active and recovery timings. The editor bootstrapper updates timing fields on existing generated assets without overwriting their other tuning fields.
- Four Unity PlayMode regression tests were authored for moving targets, duplicate colliders, separate swings and pause/resume. They have not been run. Quality Gate #707/#708 passed 207 Python/source-contract tests, which are not C# compile or PlayMode results.
- Remaining: Unity compile and PlayMode results, animation-event/swing timing synchronization, effects/audio/hit-stop, crowd saturation tests and Android device acceptance.

## Shared enemy/boss target discovery and pooled boss projectiles — 2026-12-11

- Enemy and boss brains now use a single `PlayerTargetResolver` cache with a global 0.75-second retry interval and a SubsystemRegistration reset. Source tests verify both classes use the shared resolver and neither performs its own Player-tag search.
- Boss projectile reuse now calls `GetComponent<BossRiftProjectile>()` before adding a component, preventing component accumulation on pooled primitive projectiles. A Unity PlayMode regression test checks same-instance reuse and exactly one boss-projectile component.
- Quality Gate #736 push and #737 PR passed 208 Python/source-contract tests. The earlier #726–#735 failures came from the resolver file being created on the default branch rather than the feature branch and a missing Python test helper; both were corrected before the green checkpoint.
- **Still unverified:** C# compilation, Unity PlayMode projectile lifecycle, actual enemy/boss startup with player discovery, multi-enemy/boss crowd profiling and Android runtime testing. No Unity build or APK was produced.


## Dodgeable heavy/elite and boss telegraphs — 2026-12-11

- Heavy/Elite wind-ups capture a position snapshot and miss when the player leaves the warned radius before the strike resolves. The strike also rechecks range, melee facing and line of sight. Pending attacks are cancelled on Stagger, target reassignment and disable.
- Boss melee and projectile attacks now resolve against the position used by their telegraph rather than silently tracking the live player during the warning window. Quality Gate #764/#765 passed 215 Python/source-contract tests.
- **Still unverified:** actual Unity compilation, PlayMode dodge timing, warning rendering/animation readability, boss projectile flight, crowd/path navigation, and Android device combat feel. Existing enemies/bosses remain blockout/source foundations until original models, rigs, animation clips, VFX and audio are authored and validated. No Unity cloud build or APK was produced.
