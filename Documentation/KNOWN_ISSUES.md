# Known issues and blockers

Last checked: 2026-12-10.

## Toolchain and release blockers

1. Unity Editor is pinned at 6000.3.28f1, but the execution session has no Unity Editor, .NET/C# compiler, Blender, Android SDK/NDK, Gradle or adb.
2. Unity Build Automation support is documented, but the Unity Dashboard browser connection is not authenticated/authorized for this project. No cloud player build has started.
3. URP 17.3.0 is pinned; a UniversalRenderPipelineAsset is not yet committed or assigned to GraphicsSettings/QualitySettings.
4. ValidationSceneBuilder exists, but Unity has not executed it. No generated .unity scene is committed.
5. Android ARM64 IL2CPP build code exists but has not run. No APK exists.
6. GitHub Actions checks repository metadata and Python tests only; it does not import Unity, compile C#, run EditMode/PlayMode tests, or build Android.

## Gameplay limits

- The multi-touch input router is not yet a polished, configurable button Canvas. Left-handed layout, button size/position settings, sensitivity, safe-area handling, vibration and device-aspect tests remain.
- The hero and enemy use procedural primitive blockout meshes, not final production models, skinning or polished animations.
- Combat provides light/heavy attacks and a three-step light combo, overlap checks, guard mitigation and dodge invulnerability. It lacks animation-window hitboxes, charged/sprint/jump/air attacks, parry, counter, stagger, hit-stop, lock-on and finishers.
- Six weapon categories have data definitions but not distinct full movesets, animation clips, upgrade/equipment UX or a bow projectile system.
- Four form data definitions and four ability references exist; they do not yet have visibly distinct final models, animations, cinematics, unique VFX and layered audio.
- The area ability caster is a foundation, not eight authored techniques. Spiral Core, Rift Blast, Shadow Flash, Earthbreaker, Astral Edge, Nova Burst, Celestial Spear and Void Impact still need separate mechanics and authored effects.
- The first quest uses only test signals for enemy defeats and opening a cache. Story NPCs, dialogue, side quests, main quest chain and regional rewards remain.
- TreasureCache is a graybox object; opened-state/loot persistence, keys, locked doors, shrines, levers and puzzle mechanics remain.
- Progression now includes XP, levels, stat points and six skill-tree categories in source, but the authored catalogue, balance, UI and Unity tests are incomplete.
- Save schema v2 migrates v1 and captures progression/quest foundations. Inventory, armour, resources, unlocked transformations, region discoveries, boss completions and settings still need complete ownership/persistence integration.
- Only the first region's graybox generation recipe exists. No five-region production environments, authored landmarks, rivers, villages, caves, shrines or bosses exist.
- Main menu, production UI, RTL shaping/English localization, audio/music, fast travel, world map, weather/day-night and production art are pending.

## Device / performance

No APK installation, FPS, frame time, crash, memory, CPU/GPU, temperature, thermal or battery test has been performed. 60 FPS is a target only. Realme X2 Pro device acceptance is pending.

## Governance / cost

- GitHub admin and push permission verified.
- Branch protection/ruleset settings not independently verified.
- No signing key, paid subscription, purchased asset or external spending action was created.
