# Acceptance tracker

Statuses: Implemented, Tested, Partially implemented, Unverified, Blocked, Not started.

| Milestone | Requirement | Status | Evidence / next step |
|---|---|---|---|
| Phase 0 | Repository and branches | Implemented | main, develop, feature branch, draft PR #1 |
| Phase 0 | Stable Unity LTS selection | Implemented | 6000.3.28f1 is on current UBA LTS list |
| Phase 0 | URP + Input System package manifest | Implemented | Package versions pinned; import pending |
| Phase 0 | Active URP pipeline asset and Graphics/Quality configuration | Not started | Requires actual pinned Unity Editor import and configuration |
| Phase 0 | Repository validation CI | Tested | GitHub Actions run 48571713600 passed |
| Phase 0 | Unity import and C# compilation | Blocked | Requires UBA or a licensed Editor worker |
| Phase 0 | Android validation APK | Blocked | Requires successful Unity Android IL2CPP build |
| Phase 1 | Third-person movement | Partially implemented | Runtime source exists; compile/gameplay and touch controls pending |
| Phase 1 | Orbit camera and collision | Partially implemented | Runtime source exists; runtime validation pending |
| Phase 1 | Mobile joystick and touch HUD | Not started | Implement after package import/build passes |
| Phase 1 | Original hero rig and animation | Not started | Requires original 3D assets |
| Phase 2 | Combat, hit detection, enemies, lock-on | Not started | Not implemented |
| Phase 3 | Verdant Reach and boss | Not started | Not implemented |
| Phase 4 | First transformation | Not started | Not implemented |
| Phase 5 | RPG progression and save system | Not started | Not implemented |
| Phase 6 | Other four regions | Not started | Not implemented |
| Phase 7 | Four transformations and advanced combat | Not started | Not implemented |
| Phase 8 | Art, audio, Arabic/English localization, optimization | Not started | Not implemented / unprofiled |
| Phase 9 | Release APK/AAB and QA | Blocked | No build or device test exists |

Mark a feature Tested only when real test output is stored or linked from CI/UBA.
