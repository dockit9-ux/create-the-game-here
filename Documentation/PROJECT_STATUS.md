# Project status

Last updated: 2026-12-10.

## Repository and workflow

- [x] New GitHub repository: dockit9-ux/create-the-game-here.
- [x] Default branch confirmed: main.
- [x] main, develop, and feature/unity-foundation exist.
- [x] Draft pull request #1 targets develop.
- [x] GitHub permissions verified: admin, maintain, pull, push, triage.
- [ ] Pull request is not merged.
- [ ] Branch protection / required-check policy not independently verified.

## Pinned toolchain

- Unity Editor: **6000.3.28f1 (Unity 6.3 LTS)**.
- URP: **17.3.0**.
- Input System: **1.20.2**.
- Android build entry point sets IL2CPP and ARM64.
- Keep these pinned; do not change without a verified migration.

Unity 6.7 LTS was announced on 2026-12-09, but the UBA supported-version table checked on 2026-12-10 did not list 6000.7 LTS as supported. The project remains on 6000.3.28f1, the selected stable UBA-supported LTS patch.

## Source foundations — not Unity-tested

| Area | Current source work | Status |
|---|---|---|
| Third-person movement | Camera-relative CharacterController, jump, gravity, sprint and progression movement bonuses | Implemented; Unity compile/runtime unverified |
| Orbit camera | 360 yaw, pitch, smooth follow, sphere-cast obstruction, touch drag | Implemented; Unity runtime unverified |
| Mobile input | Multi-touch joystick/look, sprint, combat, transform, ability, interact | Input router implemented; final configurable HUD and device testing pending |
| Protagonist | Articulated procedural 3D blockout with primitive parts | Graybox only; no production skinned rig/animation |
| Enemies | Procedural Rift creature and basic melee chase/attack; defeat awards XP and quest signal | One basic enemy class; no navmesh/ranged/flying/boss archetypes |
| Combat | Light/heavy attacks, three-step light chain, guard reduction, dodge invulnerability, deduplicated 3D overlap hits and skill damage bonuses | Partial; no charged, air, parry, counters, lock-on, finishers or weapon-specific full movesets |
| Weapons | Six ScriptableObject weapon definitions | Data foundations only; equip/upgrade UI, separate movesets and bow projectiles pending |
| Transformations | Four form data assets, timed activation, energy costs, stat multipliers and unique ability links | Framework only; form-specific models, animation, VFX and cinematics pending |
| Abilities | Area caster with costs/cooldowns; four form-linked definitions | Framework only; all eight named techniques not yet authored as distinct mechanics |
| World interaction | Generic interactable scan/prompt and treasure cache with healing/energy and quest signal | One graybox interactable; doors, keys, mechanisms, shrines and NPCs pending |
| Quests | First quest definition, signal bus, enemy-defeat and treasure objectives, objective tracker | First graybox objective loop wired in source; Unity runtime verification pending |
| Progression | XP/level, skill points, four attributes, six skill-tree categories, data-driven skill effects | Foundation; catalogue/balance/UI and tests pending |
| Saving | Schema 2, temp-file/backup recovery, v1 migration, player stats, skills and active/completed quests | Partial; inventory/equipment/transformation/discovery/settings still incomplete |
| Environment | Verdant Reach graybox generator with trees, rocks, ruins, cache and two enemy spawns | Generator not run in Unity; no water, villages, caves, shrine or boss yet |
| HUD | Temporary Arabic health/energy, form, quest and interaction debug display | Not final Canvas; Arabic shaping/RTL not verified |
| CI | GitHub Actions checks pinned metadata, source structure and Python integrity tests | Source-only CI; not a Unity build |
| Unity / APK | Android ARM64 IL2CPP build method exists | Blocked; no Dashboard/UBA authorization, no APK |

## Not started or still missing

Main menu and intro; five authored connected regions; story/NPC dialogue; proper boss AI and arenas; all eight unique techniques; four unique transformation appearances and cinematics; six complete weapon movesets; inventory, armour, crafting, loot, settings and equipment UI; functional shrines/map/fast travel; full weather/day-night; verified Arabic shaping and English localization; production art/rigging/animation/audio; world streaming/LOD/pooling; URP asset assignment; Unity EditMode/PlayMode testing; APK and physical device tests.

## Blockers

1. Unity Dashboard / Build Automation sign-in and repository authorization are not available in the current browser connection.
2. No Unity Editor import or C# compile has been performed.
3. URP package is pinned but no UniversalRenderPipelineAsset is assigned in GraphicsSettings/QualitySettings.
4. The graybox scene generator has not run inside Unity.
5. No Android ARM64 APK/AAB has been built or verified.
6. No 60 FPS, thermal, memory, battery or crash measurements exist for the target phone.

A passing source-validation workflow is not a Unity compilation, APK build, or device acceptance result.
