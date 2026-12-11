# Known issues and blockers

Last checked: 2026-12-11.

## Build blockers

- No Unity Editor, C# compiler, Blender, Android SDK/NDK, Gradle or adb is available in this execution session.
- Unity Dashboard / UBA is not authenticated or authorized for this project in the connected browser profile. The Android build entry point now attempts to generate the URP-validated main menu and validation scenes inside Unity before building.
- URP package is pinned. An Editor command now creates/assigns the URP asset and Android builds fail when the active pipeline is not URP; this command has not been executed in Unity, so GraphicsSettings/QualitySettings still need real Editor verification.
- The UBA pre-export method can generate the main menu, opening cinematic, validation scene and five regional graybox scenes without an interactive dialog. It has not run in a real Unity worker; generated scenes are not yet committed or tested.
- Android ARM64/IL2CPP Player settings are specified and source-checked by the cloud pre-export hook, but no UBA build has run. No APK exists.
- GitHub Actions performs source validation only; it does not compile C# or execute Unity tests.

## Gameplay gaps

- Protagonist and enemy art are procedural primitive blockouts, not finished production models, rigging or animations.
- Combat now includes a brief perfect-parry window, attacker stagger reward, target lock with camera/hit alignment, buffered follow-up input and category-dependent combo chain lengths. Six weapon categories have different source hit behaviour: dual blades perform two timed light strikes, greatsword uses a wide frontal cleave, spear uses an extended capsule thrust, bow launches a ballistic projectile, energy weapon heavy attacks pulse radially, and single sword retains a balanced frontal strike. Enemy AI decision cadence scales with distance while motion remains frame-based. Unique authored animation clips/controller wiring, production projectile visuals/trails/impact audio, counter follow-ups, hit-stop, aerial/sprint/charged attacks, finishers and Unity PlayMode tests remain.
- Six weapon categories now have distinct source-level attack shapes/timing and category/combo/style Animator metadata, with bow projectile flight and lock-on trajectory compensation. Production per-weapon clips, Animator Controller transitions, drawn/released bow animation, projectile art/VFX/audio, charged shot tuning and Unity hitbox/PlayMode testing remain.
- Four transformation data forms do not yet have distinct final models, cinematics, bespoke animations or authored VFX/audio.
- Eight ability behaviours are represented in code, but final authored VFX/audio, bespoke animation, balancing and tests remain.
- NPC dialogue now offers four source-defined quest types: First Echoes main quest, Rift Hunt, Shards for the Scholar (item-specific Rift Shards), and Old Cartographer's Trail (specific ancient-bridge discovery). Rami, Sahar and Nabil join Mira as bilingual quest givers; four enemy spawns and a map-discovery trigger support the first graybox loop. A scrollable quest journal now lists active objectives/progress and completed quests, and pauses/restores gameplay. End-to-end behaviour has not been run in Unity.
- Boss models, arenas, boss-specific cinematics, unique attack animation and polished encounter design remain.
- Inventory/currency/consumables, chest rewards and weapon/armour progression APIs exist. Four resource nodes, an interactive crafting station and three transactional recipes are now in source. A visible inventory panel supports item quantities, currency and consumable use; Unity interaction tests, broader loot tables, Unity interaction tests, merchant pricing balance and full crafting progression remain incomplete. Blacksmith, herbalist and trader interfaces are now present in source and each successful purchase is checkpointed.
- Five regions have separate graybox recipes; shrine-based fast travel and discovered-only map data now have source foundations. The validation scene now includes a chest-supplied ancient key, key-locked door, lever-raised moving bridge, campfire, periodic damage vent and a destructible rock that drops iron ore. Chest rewards are delivered transactionally before it commits as opened. These mechanism/destruction states are scene-local and not yet persisted across scene reloads. Production shrine art, full cartographic layout, villages, waterfalls, caves, dungeons, secrets, wildlife and patrols remain.
- Weather/time source controls directional light, ambient light, regional fog and configured weather-particle bindings; the daylight curve now models night/dawn/noon/sunset. Scene particle assets, complete sky, wind, surface effects and audio remain; runtime timing is unverified.
- Main menu source and Editor bootstrap now include a runtime procedural 3D hero and rotating Rift portal, fading entrance and smooth scene transition; generated scenes are still not created in a real Unity Editor session. This remains graybox presentation, not original final logo/hero art or a skippable opening cinematic. Polished Canvas UI, original logo artwork, authored cinematic animation/VFX, menu music and UI sound assets remain. The new opening is a scripted graybox camera sequence and has not been run in Unity. The performance overlay has not been run or profiled on the target phone. A configurable settings panel and separate audio-channel source are now implemented in source; category-tagged AudioSources and device verification remain.
- RTLTMPro 4.0.0 is pinned and GameLocale now applies Arabic shaping/bidirectional reordering to current IMGUI text across HUD, menu, inventory, journal, mobile controls, opening cinematic, settings, world map, shops, crafting and performance diagnostics; key panels/action rows mirror in RTL. A regression test covers these screens and the map's Screen.width calculation. This remains source-only: the package has not been resolved or compiled in Unity, no licensed Arabic TMP font/fallback chain has been added, current screens still use placeholder IMGUI, and full Canvas/Android RTL verification is pending. Eight techniques and four forms have explicit English names, and the five regions now have translated display names; all remaining menu, quest, NPC, item and notification strings still require a full English-language playthrough review.
- Save schema v6 captures stamina, progression, quests, inventory, currency, weapons/armour/upgrades, bosses, regions, transformations, language and mobile settings. Schema-v5 saves migrate with full starting stamina. Three independent save slots now use separate files and backups; the original single-save file is read as slot 1 and migrates on its next save. Application restart, interrupted-write and Android lifecycle tests remain pending.

- Region startup now preserves the saved position and a checkpoint is written after transitions; Unity additive-scene PlayMode testing is still required.
- Boss completion is idempotent and shockwave hits are deduplicated in source; boss return/reward PlayMode testing is pending.
- Map location discovery is saved and the map only offers fast travel to discovered shrine definitions. Additive scene streaming, shrine interaction and device UI still need PlayMode verification.
- Target lock and perfect parry exist in source; target selection, camera framing and boss stagger timing require Unity PlayMode tuning.
- Mobile settings apply Unity quality/frame-rate preferences, touch scaling/left-hand layout, haptics and camera shake reduction. Visible on-screen buttons and joystick now follow the same logical zones; touch hitbox precision, safe-area fit, pinch-zoom gesture tuning and device behaviour remain unverified. The repository metadata gate was updated to expect save schema v6.

## Device / performance

No APK installation or target-device FPS, frame-time, crash, memory, CPU/GPU, temperature, thermal or battery test has been performed. Source now includes a diagnostics overlay, but no runtime measurements have been collected. 60 FPS remains a target only. Realme X2 Pro device acceptance is pending.

## Governance / cost

GitHub admin and push permissions were verified. Branch protection settings were not independently verified. No paid service, purchased asset, signing key or external spending action was created.
