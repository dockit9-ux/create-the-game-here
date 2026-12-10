# Acceptance tracker

Statuses: Implemented, Tested, Partially implemented, Unverified, Blocked, Not started.

| Phase | Requirement | Status | Evidence / remaining acceptance |
|---|---|---|---|
| 0 | New repository, branches and draft PR | Implemented | main, develop, feature branch, draft PR #1 |
| 0 | Unity LTS and package pin | Implemented | 6000.3.28f1 / URP 17.3.0 / Input System 1.20.2 |
| 0 | Unity import and C# compile | Blocked | Requires authenticated Unity Editor/UBA worker |
| 0 | Active URP asset/settings | Not started | Create and verify in Unity Editor |
| 0 | Repository metadata/integrity CI | Tested | GitHub Actions source-validation previously passed |
| 0 | Android ARM64 debug APK | Blocked | No Unity build has run; no artifact |
| 1 | Third-person movement/camera/touch routing | Partially implemented | Source exists; Unity PlayMode and real device tests pending |
| 1 | Original hero rig/animation and final HUD | Not started | Current art/HUD are graybox only |
| 2 | Light/heavy combo, guard and dodge | Partially implemented | Source foundation; advanced combat and Unity tests pending |
| 2 | Enemy AI | Partially implemented | Basic melee chaser only; archetypes/bosses absent |
| 3 | Verdant Reach | Partially implemented | Graybox scene recipe; not executed or accepted in Unity |
| 3 | Story NPCs, forest boss and dense landmarks | Not started | No authored content yet |
| 4 | Four transformation definitions | Partially implemented | Data/stat/ability links; no distinct models or cinematics |
| 4 | Eight named techniques | Partially implemented | Caster foundation; unique techniques still incomplete |
| 5 | XP, levels, attributes, six skill categories, quest loop | Partially implemented | Runtime/data foundation; Unity gameplay tests and full skill catalogue pending |
| 5 | Versioned saves | Partially implemented | Schema 2 and v1 migration; inventory/equipment/settings/discovery incomplete |
| 5 | Full inventory, equipment, armor, crafting | Not started | Not implemented |
| 6 | Five connected regions, map, shrines and fast travel | Not started | Only Verdant Reach graybox recipe |
| 7 | Weapon movesets, transformations, bosses and finishers | Not started | Not implemented |
| 8 | Production art/audio, Arabic and English localization, optimization | Not started | No finished assets/RTL validation/device profiling |
| 9 | Release APK/AAB and device QA | Blocked | No Unity build or device test |

A feature may be marked Tested only when actual Unity/device test output is stored or linked.
