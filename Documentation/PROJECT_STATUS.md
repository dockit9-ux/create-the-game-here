## Transformation Animator regression checkpoint — 2026-12-12

- Added a Unity PlayMode regression, `ActivateForm_ExposesAnimatorFromOnlyTheCurrentlyActiveRig`, which confirms the active Animator changes with the selected transformation and is cleared when the base visual is restored. The test uses distinct Animator components on the Wildheart and Astral visual roots.
- Added a repository source-contract assertion requiring that PlayMode regression to remain present. The Unity PlayMode test is authored but has **not** been executed inside Unity.
- Repository Quality Gate [push #48927609042](https://github.com/dockit9-ux/create-the-game-here/actions/runs/48927609042) and [push follow-up #48927611476](https://github.com/dockit9-ux/create-the-game-here/actions/runs/48927611476) both passed the metadata validator and all **235 Python/source-contract tests**. These are repository checks, not Unity compilation or Unity Test Framework results.
- **Verification boundary:** Unity import/C# compilation, EditMode/PlayMode execution, Android ARM64 APK, installation, and Realme X2 Pro performance/device testing remain unverified. No APK is claimed.

## Latest source quality checkpoint — 2026-12-12 (transformation Animator contract corrected)

- Current source head: `7d0fb0664de21094bd5a9df7a00abacef56680ff` on `feature/unity-foundation`.
- The previous head's Repository Quality Gate runs [#48887091627](https://github.com/dockit9-ux/create-the-game-here/actions/runs/48887091627) and [#48887102703](https://github.com/dockit9-ux/create-the-game-here/actions/runs/48887102703) failed one of 235 Python/source-contract tests. The failing assertion incorrectly prohibited every `GetComponentInChildren<Animator>(true)` occurrence in the presentation resolver, even though the code intentionally keeps a guarded compatibility fallback for actors that have no `TransformationVisualSet`.
- Corrected the regression contract to check both branches separately: when a visual set exists, the presentation Animator must come only from `visualSet.ActiveAnimator`; the legacy child lookup is allowed only in the `else if (presentationAnimator == null)` path when no visual set exists. No runtime gameplay code was weakened or changed for this fix.
- The corrected source passed [push Quality Gate #48926466912](https://github.com/dockit9-ux/create-the-game-here/actions/runs/48926466912) and [pull-request Quality Gate #48926473186](https://github.com/dockit9-ux/create-the-game-here/actions/runs/48926473186). Both passed repository metadata validation and all **235 Python/source-contract tests**.
- **Verification boundary remains unchanged:** these are source/integrity tests, not Unity Editor import, C# compilation, EditMode/PlayMode execution, Android export, APK installation or target-device performance evidence. Unity acceptance and Realme X2 Pro testing remain required; no APK is claimed.

## Major art-production checkpoint — 2026-12-12 (Blender hero rig, 19-clip animation library and first authored region)

- Source checkpoint before this documentation update: `4b4d8235034386163ff43077ae7097001e9eb019` on `feature/unity-foundation`.
- Added a cloud-hosted Blender 5.2.5 LTS production pipeline. GitHub Actions downloads the official archive, checks its published SHA-256, runs the repository-owned Blender generator, validates the FBX/manifest outputs and commits generated art back to the feature branch without force-pushing.
- The committed art batch contains four distinct skinned hero transformation models: Rift Awakening, Wildheart Ascension, Astral Ascendant and Rift Sovereign. Each model has a 20-bone humanoid hierarchy (19 deforming bones) and **19 named animation clips**: idle, walk, run, light/heavy attack, dodge, block, parry, hit reaction, jump, fall, land, interaction, cast, victory, defeat, transformation entry, transformation exit and a form-specific signature move. The four forms have distinct geometry/silhouette details, not just colour changes.
- Generated and committed a Verdant Reach environment with LOD0/LOD1/LOD2, a separate terrain-only collision mesh (foliage/bridge/river visuals are not part of the collision mesh), an editable Blender `.blend` source scene and a manifest containing geometry counts and SHA-256 hashes.
- Blender Original Art Asset Pipeline [run #17](https://github.com/dockit9-ux/create-the-game-here/actions/runs/48884096738) completed successfully and ran 234 Python/source regression tests. The manifest was independently read from the branch and confirms 19 clips on each of the four FBX models. The latest Repository Quality Gate [#972](https://github.com/dockit9-ux/create-the-game-here/actions/runs/48885196952) and [#973](https://github.com/dockit9-ux/create-the-game-here/actions/runs/48885203623) both passed **235 Python/source-contract tests**.
- Added a Unity Editor FBX importer/postprocessor to require a valid Generic Avatar, skin/root-bone references and all 19 clips; convert generated materials to URP/Lit; construct an AnimatorController/BlendTree for each form; build hero prefabs and a three-level environment LODGroup; and attach the independent terrain MeshCollider. The first region scene builder now places the generated Verdant Reach prefab when it is available, retaining a labelled graybox fallback if import has not happened.
- Connected generated clips to source gameplay events: movement drives jump/fall/land; combat drives block/parry/hit reaction/defeat; abilities drive cast/signature; world interaction drives Interact; boss defeat drives Victory; transformation activation/expiry drives form entry/exit. Unity PlayMode tests for form switching exist, and source tests guard the event/Animator wiring.
- **Verification boundary:** Blender execution/export, generated asset presence/hashes, manifest contents and source tests are verified. The Unity Editor import postprocessor has **not** been run in Unity; no Unity C# compilation, generated prefab/Animator runtime, Unity EditMode/PlayMode execution, Android APK/AAB, installation, FPS/thermal/memory benchmark or Realme X2 Pro test has been verified. The Blender assets are an original stylized production foundation—not a final high-resolution sculpt/UV texture/hand-polished AAA release art set. Other regions, creatures/boss models, interiors, water/shader, VFX, music/SFX and final cinematic content remain outstanding.
- Pinned toolchain remains unchanged: Unity `6000.3.30f1`, URP `17.3.0`, Input System `1.20.2`. PR #1 remains draft; no promotion to `develop` or `main`.

## Latest source checkpoint — 2026-12-11 (enemy/boss telegraph fairness and navigation regression coverage)

- Latest verified code head: `242474025dfe820f407bc12d35d6bb4f7878467d` on `feature/unity-foundation`.
- Heavy and Elite enemy attacks now capture the player's position when their wind-up begins. Damage is rejected if the player moves outside the warned ground radius before the wind-up expires; the hit still has to pass the existing range, facing-arc and line-of-sight checks.
- Pending telegraphs are cleared on Stagger, target reassignment, resolution and component disable, so an old attack cannot transfer to a newly assigned target.
- Added Python/source regressions for snapshot capture, dodge miss, cancellation on target change, multi-angle SphereCast avoidance scoring, side continuity and filtering of self/character colliders. The repository validator enforces the heavy-attack snapshot and obstacle-avoidance contracts.
- Repository Quality Gate [#764 push](https://github.com/dockit9-ux/create-the-game-here/actions/runs/48869258702) and [#765 pull request](https://github.com/dockit9-ux/create-the-game-here/actions/runs/48869268732) both passed metadata validation and **215 Python/source-contract tests**.
- Runs #752/#753 failed two telegraph tests because the test helper extracts only method bodies while the test searched the body for a parameter declared in the method signature. The tests were corrected to assert the complete signatures separately; the gameplay code was not weakened. The green #754/#755 checkpoint passed all 212 tests before further AI work.
- **Verification boundary:** Unity import/C# compilation, enemy/boss PlayMode behaviour, visual telegraph readability, animation synchronization, obstacle-rich scene navigation, crowd profiling, Android build and Realme X2 Pro acceptance remain unverified. Unity `6000.3.30f1`, URP `17.3.0` and Input System `1.20.2` remain pinned; no Unity build/APK was launched.
## Latest source checkpoint — 2026-12-11 (shared enemy/boss targeting and pooled boss projectile lifecycle)

- Latest verified code head: `2bf2d2edf8f42740fadb517c068b9067e40f5a8c` on `feature/unity-foundation`.
- Added `PlayerTargetResolver`, a single session-reset static service used by `EnemyBrain` and `BossBrain`. It caches only an active Player-tagged transform and performs at most one global tag search per 0.75-second retry window when no valid player is cached. It resets static state at `SubsystemRegistration`.
- Fixed the pooled boss projectile path: `BossBrain` now reuses an existing `BossRiftProjectile` component on a rented primitive and only adds one when absent. A PlayMode regression test checks that the same pooled sphere retains exactly one component.
- Repository Quality Gate [#736 push](https://github.com/dockit9-ux/create-the-game-here/actions/runs/48867374987) and [#737 pull request](https://github.com/dockit9-ux/create-the-game-here/actions/runs/48867384015) both passed repository metadata validation and **208 Python/source-contract tests**.
- Earlier runs #726–#735 failed because the new resolver was initially created on the default branch rather than the feature branch, followed by a missing Python test helper. The misplaced file was removed from `main`, restored to the feature branch, and the test helper was added before the green #736/#737 checkpoint.
- **Verification boundary:** the Unity PlayMode regression is authored but not executed. Unity Editor import/C# compilation, boss projectile PlayMode, enemy crowd profiling, Android export and Realme X2 Pro runtime tests remain unperformed. Unity `6000.3.30f1`, URP `17.3.0`, Input System `1.20.2` remain pinned; no Unity build/APK was produced.
## Latest source checkpoint — 2026-12-11 (active combat hit windows and weapon-specific timing)

- Latest verified code head: `a1743c2be56b5715cab60e86ad1175d64c37db3b` on `feature/unity-foundation`.
- Melee attacks now sample non-allocating sphere/capsule hit queries over a weapon-defined active window instead of resolving only one instant after wind-up. Each `CombatHealth` can be hit once per swing despite multiple colliders or several sampled frames; the two dual-blade strikes have separate windows, while a bow input still launches exactly one ballistic projectile.
- Attack overlap capacity is now 64 colliders; saturation emits one warning per player-combat component instead of silently hiding the full-buffer condition.
- `WeaponDefinition` owns light/heavy active duration data. The generated catalogue gives Single Sword, Dual Blades, Greatsword, Spear, Bow and Energy Weapon different wind-up, active and recovery timings. Existing generated assets have only timing refreshed, preserving manually tuned damage/radius/reach/economy values.
- Added Unity PlayMode test source for moving targets, multiple colliders, independent swings and pause/resume. These tests are authored but **not executed in Unity**.
- Repository Quality Gate [#707 push](https://github.com/dockit9-ux/create-the-game-here/actions/runs/48865031245) and [#708 pull request](https://github.com/dockit9-ux/create-the-game-here/actions/runs/48865044052) both passed metadata validation and **207 Python/source-contract tests**.
- **Verification boundary:** this does not prove C# compilation or actual hitbox timing/feel. Unity import/compile, EditMode/PlayMode execution, animation synchronization, dense-crowd hit testing, Android input and Realme X2 Pro profiling remain pending. Pinned Unity `6000.3.30f1` / URP `17.3.0` / Input System `1.20.2` unchanged; no Unity build or APK was produced.

## Latest source checkpoint — 2026-12-11 (scalable enemy navigation and shared target discovery)

- Latest verified code head: `4744610aeafeb7be6e12de2bfc4b97ec45302acc` on `feature/unity-foundation`.
- Enemy obstacle avoidance now uses its own serialized obstacle layer mask and probe radius, a fixed multi-angle candidate table, scored forward progress, a short side-continuity window and a least-blocked fallback. It excludes the enemy's own colliders and character targets. Melee chase, patrol, ranged approach, retreat and strafing all use the avoidance path.
- Unassigned enemies no longer perform a scene-wide Player-tag lookup independently. They share a static cached player transform and a 0.75-second global retry window when no active player is cached. Individual health, perception, decisions and movement remain per-enemy.
- Repository Quality Gate [#666 push](https://github.com/dockit9-ux/create-the-game-here/actions/runs/48862287608) and [#667 pull request](https://github.com/dockit9-ux/create-the-game-here/actions/runs/48862295002) both passed repository metadata validation and **198 Python/source-contract tests**.
- **Verification boundary:** these checks validate source contracts only. They do not prove runtime navigation quality, obstacle/edge cases, crowd pathfinding or C# compilation. Unity import, EditMode/PlayMode execution, NavMesh or equivalent pathfinding, generated-scene testing and Android profiling remain unverified. The project stays pinned to Unity `6000.3.30f1` / URP `17.3.0` / Input System `1.20.2`.
- This execution environment has no Unity Editor, C# compiler, Blender executable or connected Unity Build Automation action. No Unity build was launched and no APK was produced in this checkpoint. Production character/creature models, rigs, authored animations and final environments remain outstanding; existing primitive models are Graybox only.
## Latest source checkpoint — 2026-12-11 (opening cinematic Canvas presentation)

- Latest verified code head: `833d2422b0536e195fbc815bcb50be530d9213e2` on `feature/unity-foundation`.
- Added `PremiumOpeningCinematicCanvasView` for bilingual RTLTextMeshPro captions, a safe-area skip control, loading state and retryable scene-load error state. It reads the existing sequence timer and loading/error state from `OpeningCinematicController`; camera choreography, duration, skip input and scene-loading remain controller-owned.
- The opening-scene generator now attaches/configures the Canvas view. The controller's IMGUI rendering is suppressed while the Canvas is active; the skip control is hidden during loading/error/completion.
- Repository Quality Gate [#633 push](https://github.com/dockit9-ux/create-the-game-here/actions/runs/48860460524) and [#634 pull request](https://github.com/dockit9-ux/create-the-game-here/actions/runs/48860467205) both passed: repository metadata validation and 194 Python/source-contract tests.
- **Verification boundary:** this is source-level UI integration, not a played/compiled cinematic. The generated opening scene remains a graybox camera sequence with procedural blockout hero/portal; authored cinematic assets, original character animation, VFX/audio and licensed Arabic TMP font coverage remain outstanding. Unity import/C# compilation, actual UI/skip/retry playback, Android export and device acceptance are unverified. No Unity cloud build was launched; Unity 6000.3.30f1 remains pinned.
## Latest source checkpoint — 2026-12-11 (diagnostics Canvas and HUD mobile-efficiency pass)

- Latest verified code head: `8c59e336f516b0ecb7f309e75f4f4acff8ad4453` on `feature/unity-foundation`.
- Added `PremiumDiagnosticsCanvasView` to present the existing live diagnostics source through Canvas/RTLTextMeshPro: FPS, frame time, allocated/reserved memory, active enemies/bosses/particle systems and region-loading state. The HUD now has a diagnostics toggle, and the legacy diagnostics IMGUI panel is suppressed while the Canvas view is enabled.
- Reduced source-side HUD work: boss discovery is throttled to a 1.5-second retry interval when there is no valid tracked boss; touch feedback reuses a fixed 11-entry boolean array instead of allocating a new array each update. The stale array read found in manual review was fixed and is now regression-guarded.
- Repository Quality Gate [#614 push](https://github.com/dockit9-ux/create-the-game-here/actions/runs/48859855911) and [#615 pull request](https://github.com/dockit9-ux/create-the-game-here/actions/runs/48859866348) both passed: repository metadata validation and **193 Python/source-contract tests**.
- Earlier source-gate failures #604–#608 were caused by the newly written validator checking a non-matching null-safe call and referencing the validation-scene variable before initialization; those validator defects were fixed. A separate stale HUD variable found in source review was fixed before the green #614/#615 checkpoint.
- **Verification boundary:** diagnostics are now presented by a Canvas view but have not been observed running in Unity. The displayed figures are not Realme X2 Pro measurements. Unity Editor import/C# compilation, EditMode/PlayMode execution, TMP Arabic glyph rendering, actual FPS/frame-time profiling, Android export and device acceptance remain unverified. No Unity Build Automation build was launched; the pinned Unity 6000.3.30f1 toolchain was not changed.

## Latest source checkpoint — 2026-12-11 (premium crafting and merchant Canvas)

- Latest source head: `dd0e7a1507317b806c2bb47b18813373ed71e8a2` on `feature/unity-foundation`.
- Added `PremiumCraftingShopCanvasView`, a scrollable RTLTextMeshPro Canvas for crafting stations and the Blacksmith, Herbalist and Trader shop roles.
- Crafting rows read the live recipe catalogue, ingredient counts and currency, disable unavailable recipes, and call the existing transactional `PlayerCraftingController.TryCraft` path.
- Merchant rows read the existing weapon/armour catalogues and stock definitions. Buying, equipping, upgrading and resource purchases call the existing equipment/inventory controllers and save flow; unaffordable purchases/upgrades are disabled. Failed stock additions refund the currency.
- Replaced the old crafting/shop IMGUI screens while the Canvas view is enabled. Mobile gameplay touch controls are hidden while crafting/shop modals are open.
- Added event-safe transaction refresh: inventory/equipment change events do not rebuild a list mid-transaction. Lists refresh on actual state changes and after each action rather than on a recurring timer. Merchant stock catalogues are cached.
- Repository Quality Gate [#578 push](https://github.com/dockit9-ux/create-the-game-here/actions/runs/48858629250) and [#579 pull request](https://github.com/dockit9-ux/create-the-game-here/actions/runs/48858635345) both passed.
- **Verification boundary:** these are repository metadata and Python/source-contract checks only. Unity compilation, actual Canvas rendering, Arabic font fallback, transaction/PlayMode behaviour, Android export and Realme X2 Pro tests remain unverified. No Unity cloud build was launched.

## Latest source checkpoint — 2026-12-11 (premium world map Canvas)

- Latest source head: `1421b62f18f5cae6082a915eb65fe8b5ae46caa7` on `feature/unity-foundation`.
- Added `PremiumWorldMapCanvasView`: a responsive, safe-area-aware Canvas/RTLTextMeshPro map panel with separate scrollable region and discovered-site lists.
- Region visibility and site visibility are driven by the existing `WorldDiscoveryState`; locked/undiscovered regions are not selectable. Fast travel delegates to the existing `WorldMapController.TryFastTravel` path, which enforces discovered shrine requirements and region loading.
- The validation scene attaches/configures the Canvas view; the legacy IMGUI world map is suppressed while this view is active.
- Repository Quality Gate runs [#551 push](https://github.com/dockit9-ux/create-the-game-here/actions/runs/48857481853) and [#552 pull request](https://github.com/dockit9-ux/create-the-game-here/actions/runs/48857492716) both passed.
- **Verification boundary:** the checks validate repository metadata and Python source contracts only. The map is a functional discovered-content list foundation, not the final illustrated cartographic map. Unity import/compile, rendering, RTL glyph fallback, scrolling/touch, additive scene travel and Android device QA remain unverified. No Unity cloud build was launched.

## Latest source checkpoint — 2026-12-11 (premium inventory and quest journal Canvas)

## Latest source checkpoint — 2026-12-11 (premium inventory and quest journal Canvas)

- Latest source head: `4298974dc9dbd64fdcc43865970aec876c86d3a2` on `feature/unity-foundation`.
- Added `PremiumInventoryJournalCanvasView` as a responsive, safe-area-aware uGUI/RTLTextMeshPro layer with scrollable inventory and quest journal panels.
- The inventory panel reads the actual `PlayerInventory` data, displays currency/slot counts and item quantities, and invokes the existing save-aware consumable-use path. The journal renders live `QuestLog.GetJournalLines()` output and refreshes from inventory/quest change events.
- The validation scene now attaches and configures the Canvas view. Legacy IMGUI inventory/journal drawing is suppressed while the premium Canvas is active, avoiding duplicate overlays.
- GitHub Repository Quality Gate runs [#535 push](https://github.com/dockit9-ux/create-the-game-here/actions/runs/48856918741) and [#536 pull request](https://github.com/dockit9-ux/create-the-game-here/actions/runs/48856931147) both passed on this source head.
- **Verification boundary:** these runs execute repository metadata validation and Python source-contract tests only. Unity Editor import/C# compilation, Unity EditMode/PlayMode execution, visual RTL/font rendering, Android export and Realme X2 Pro testing remain unverified. No Unity cloud build was launched in this UI step.

## Latest source checkpoint — 2026-12-11 (quest-save integrity)

## Latest source checkpoint — 2026-12-11 (quest-save integrity)

- Latest source head: `b362b3d7f35ec3643d5a8692e7f5e445ed955972` on `feature/unity-foundation`.
- GitHub Repository Quality Gate push run #514 and PR run #515 passed: metadata validation and 177 Python repository/source tests.
- Quest restoration now discards duplicate or empty active-quest records, preventing duplicate objective processing and repeated reward grants from malformed save data. Objective progress uses a 64-bit intermediate before saturating at the objective requirement, preventing signed 32-bit overflow.
- Added a Unity EditMode regression for duplicate active-quest save entries, single reward delivery, and a large progress signal; added three Python source-contract tests.
- **Verification boundary:** the Python suite and metadata validator passed. Unity Editor import, C# compilation, EditMode/PlayMode execution, Android export and physical-device profiling remain unverified. The new Unity regression is authored but not run by Unity. No APK exists.

## Latest source checkpoint — 2026-12-11

- Latest source head: `ac0bcaa888ca658420d3e65e7a9c6f0a185730a2` on `feature/unity-foundation`.
- GitHub Repository Quality Gate run #508 (push) and run #509 (pull request) passed: Unity project metadata validation and 174 Python repository/source tests.
- Combat numeric hardening now rejects non-finite values in `DamageInfo`, `CombatHealth`, `EnergyResource` and `StaminaResource`; invalid positions/directions are sanitized and invalid health/resource mutations leave valid state unchanged.
- Added four Unity EditMode regression tests for non-finite damage/vector inputs and health, energy and stamina state corruption.
- **Verification boundary:** the 174 Python tests and metadata validator passed. The new Unity EditMode tests have only been authored; Unity Editor import, C# compilation, EditMode/PlayMode execution, Android export and physical-device profiling remain unverified. No APK exists from this checkpoint.

## Corrected headless Unity licensing blocker — 2026-12-11

- GitHub-hosted Unity CLI experiment installed Unity CLI 1.3.0 and Unity 6000.3.30f1 + Android modules, then stopped at the Personal account sign-in step. No Unity Editor import, C# compile, EditMode/PlayMode run, or APK export was reached.
- The login to Unity Dashboard/UBA does not transfer to a fresh GitHub-hosted runner. Unity documents that service-account tokens cannot activate Editor licenses, and Unity 6.3's manual .alf/.ulf activation procedure excludes Personal. Repeating browser sign-in on each fresh runner is not an unattended solution.
- Removed the CLI workflow; do not ask the owner to repeat OAuth and do not treat source CI as Unity validation.
- Preserve Unity 6000.3.30f1. The only currently configured phone-only Unity Editor build path is the already-connected Unity Build Automation Default Android target, subject to its included free monthly DevOps allowance. If the included allowance is exhausted, stop without payment.
- No Unity compile, Unity test result, or APK is claimed by this experiment.

# Project status

Last updated: 2026-12-11.

## Latest repository validation — 2026-12-11

- Latest verified source/documentation head: `ec2f326e0126efe7e8ecd7a205378b9feeb5a6bf` on `feature/unity-foundation`.
- GitHub Repository Quality Gate run #475 passed: Unity project metadata validation and 170 Python source/integrity tests.
- Run #475 checks the presence/metadata of the newly added Unity test assemblies; it does not compile C# in Unity, execute EditMode/PlayMode tests, produce an APK, or measure device performance.

## Unity Test Framework scaffolding — 2026-12-11

- Added separate `EchoesOfTheRift.EditModeTests` and `EchoesOfTheRift.PlayModeTests` assemblies under `Assets/EchoesOfTheRift/Tests/`, referencing the runtime assembly and Unity Test Framework test assemblies.
- Initial EditMode coverage checks damage-data invariants, weapon configuration clamps, null quest objectives/reward clamps, save schema defaults and invalid-slot guards.
- Initial PlayMode coverage checks object-pool instance reuse and protects a reused object from an earlier delayed-release lease.
- These are authored Unity tests, not test results: they have not yet been imported, compiled or executed by Unity 6000.3.30f1. A real cloud Unity test/build run is still required.

## Free-only delivery constraint — 2026-12-11

- Owner explicitly requires the entire workflow to remain free: no payment card, paid subscription, pay-as-you-go, spending-limit increase, worker upgrade, or paid asset/service.
- Unity Personal is free for eligible users. Unity's published 2026 DevOps free usage includes 200 Windows Micro minutes, 100 Mac Standard minutes, 100 Linux Micro minutes, 25 GB shared cloud storage and 100 GB egress per organization/month. Check the live account allowance before every build; stop if any applicable free limit is reached. Do not continue via a paid plan.
- Official references: https://unity.com/products/pricing-updates ; https://unity.com/products/unity-personal ; https://docs.unity.com/en-us/devops/pricing/free-plan .

## First Unity cloud compiler attempt — 2026-12-11

- Unity Build Automation Build #1 checked out commit `5a08f1b9d010f8f54e144d738b3b0da1171e9dbe` from `feature/unity-foundation` using the pinned Editor `6000.3.30f1` and the free-tier-eligible Windows Micro worker. Checkout succeeded; the build phase failed during C# compilation with 21 compiler errors. No Android player export or APK artifact was produced. The worker used 4:36 of the included Windows build allowance; no payment method was configured and no paid plan/settings were enabled.
- The compiler report identified duplicate public members in `PlayerEquipment.cs`, missing `EchoesOfTheRift.Diagnostics` imports in three runtime callers, and missing built-in Animation, Audio and Particle System module dependencies.
- Source fixes are committed on this feature branch: duplicate members removed, Diagnostics imports added, built-in modules pinned, and regression checks added. Build #2 then exposed `CS0246 TouchControl`; the Controls namespace is now imported and tested. Build #4 resolved packages but exposed five distinct C# errors: ambiguous `Random` in `BossBrain.cs`, missing `QuestSignalBus` in `WorldMapDiscoveryTrigger.cs`, and missing `GameLocale` in `TreasureCache.cs`. These were fixed by qualifying `UnityEngine.Random` and importing the existing Quests and Localization namespaces. Latest source HEAD `02b1a5f2a635f933e62c770fd5813f96498b6dd5` passed Repository Quality Gate run #350 with 107 tests. A new Unity compile is still required; Build #4 did not reach pre-export, URP/scene generation, Unity tests or Android export. No APK exists.
- Unity Build Automation Build #5 was launched after the Build #4 source fixes on the saved `Default Android` target. Pre-launch checks confirmed Editor `6000.3.30f1`, Windows Micro free-tier eligibility, SDK 37, APK output and the existing pre-export method; included Windows Micro quota remained available, with no billing settings changed. Build #5 was reported as Queued at the last verified dashboard observation. Its terminal result has not been independently confirmed; no APK artifact is verified. Re-check its terminal result before starting another build.
- Unity Build Automation Build #2 checked out the updated branch successfully but found one remaining C# error: `CS0246` for `TouchControl` at `MobileTouchInput.cs(112,35)`. Unity's Input System API places this type in `UnityEngine.InputSystem.Controls`; the import is now committed and guarded by a regression test. Repository Quality Gate run #333 passed 104 tests on commit `004948c1db39ac1ce777749c2228f5387ddd5c3c`. Build #2 did not reach pre-export, URP/scene generation, Unity tests or Android export. A third cloud compile is required; no APK exists.

## Repository and workflow

- [x] Master prompt coverage matrix added in `Documentation/PROMPT_COVERAGE_MATRIX.md`; each of the 31 prompt sections is mapped to current evidence, status and remaining acceptance work.

- [x] Repository and branches exist: main, develop, feature/unity-foundation.
- [x] Draft pull request #1 targets develop; not merged.
- [x] GitHub permissions verified: admin, maintain, pull, push, triage.
- [ ] Branch protection / required-check policy not independently verified.

## Pinned toolchain

- Unity Editor: **6000.3.30f1 (Unity 6.3 LTS)**.
- URP: **17.3.0**.
- Input System: **1.20.2**.
- Android build entry point and cloud pre-export hook set IL2CPP, ARM64, Android 11 minimum API, automatic target SDK, landscape-only orientation, fullscreen and APK output.
- Unity Dashboard Source Control settings were saved for `dockit9-ux/create-the-game-here`; the `Default Android` target was verified with branch `feature/unity-foundation`, Editor `6000.3.30f1`, SDK 37, Bundle ID `com.dockit9.echoesofthe.rift`, and Pre-Export Method `EchoesOfTheRift.CloudBuild.CloudBuildPreExport.PreExport`.
- Builder OS was inspected as Windows 11 24H2 / Windows Micro (free-tier eligible at the time checked). SDK 37, the Pre-Export Method and Bundle ID were saved and verified in the Dashboard; no build has started.
- Keep pinned versions until a real import/build validates any migration.

## Source foundations — not Unity-tested

| Area | Current source work | Status |
|---|---|---|
| Third-person movement / orbit camera | CharacterController, camera-relative movement, jump, sprint, 360 orbit, collision avoidance, touch drag and bounded two-finger pinch zoom | Source implemented with distance-scaled think cadence and frame-based movement; Unity runtime unverified |
| Mobile input | Multi-touch joystick, camera drag, sprint, attack, heavy attack, dodge, block, transform, lock-on, interaction and primary/secondary abilities | Router plus visible Arabic-first controls, floating joystick, left-hand mirroring and menu-aware hiding implemented in source; device validation pending |
| Protagonist / enemies | Procedural articulated hero and Rift creature; regional enemies now follow four-point cyclic patrols before aggro, pause at waypoints, then chase/attack; ambush archetypes remain hidden until triggered | Graybox only; no final skinned rig/animations, Unity AI/pathfinding verification pending |
| Enemy combat visibility | Melee attacks require a forward arc and clear raycast; ranged enemies reposition around blocked sightlines and recheck before projectile spawn | Source implemented; Unity PlayMode validation and NavMesh pathfinding remain pending |
| Combat | Light/heavy attacks, buffered combo input, category-specific combo lengths, Animator weapon/step/style metadata, dual-blade double-hit windows, greatsword wide cleave, spear capsule thrust, energy heavy radial pulse, ballistic bow projectile, charged heavy hold/release with extra stamina cost, sprint/aerial contexts and charge HUD, guard, perfect-parry/stagger reward, dodge i-frames, deduplicated 3D hit queries and lock-aware camera | Partial; counter follow-ups, air/sprint attacks, authored per-weapon animation clips/controller wiring, bow draw/release/charge animation and production projectile visuals, finishers and Unity combat tuning pending |
| Weapons / armour | Six weapon definitions; distinct source-level hit behaviours for all six weapon categories; unlock/equip/upgrade APIs; five armour definitions with mitigation and health bonuses | Gear source is wired to combat and saves; polished shop/equipment UI and unique weapon movesets pending |
| Transformations | Four forms with energy, timed stats, unique ability links, save hooks and source-level transition hooks for optional per-form Animator/VFX/audio plus camera pulse/shake | Partial framework; final models/rigs, bespoke animations and four unique complete cinematic sequences pending |
| Energy techniques | Eight behaviour types: forward wave, normal/piercing projectile, dash, weapon buff, shockwave, radial burst and delayed impact | Source foundation; final VFX/audio, balancing and Unity tests pending |
| RPG progression / quests | XP, levels, attributes, six skill categories, skill effects; First Echoes, Rift Hunt, Shards for the Scholar, Old Cartographer's Trail and four region-specific two-objective quests for Ember, Frostveil, Drowned Mire and Hollow Citadel | Source definitions, region-specific resource/discovery signals and bilingual NPCs implemented; Unity end-to-end playthrough and reward balance pending |
| NPC / dialogue / quests / journal | Eight bilingual quest givers with personalized post-completion responses, plus five non-quest village residents with Arabic/English conversations and cyclic plaza routes; main, combat, gathering, exploration and four regional quest arcs; active/completed journal and automatic checkpoints | Dialogue selection and source wiring are tested; Unity resident movement, scene unload/reload, dialogue playback and quest reward tests pending |
| Bosses | Five regional boss definitions, three telegraphed attack styles, health phases, projectiles, rewards and completion ledger | Source definitions and five region-specific graybox arena layouts added; boss models, animation, cinematics and Unity tuning remain |
| Inventory / crafting / shops | Inventory panel, consumables, transactional resource gathering, three recipes, blacksmith weapon/armour purchases and upgrades, herbalist remedies and trader resources | Source and graybox interactables implemented; Unity interaction, pricing balance and save tests pending |
| Saving | Schema v7, three independent save slots, v1-v6 migrations, per-slot backup recovery, progression, quests, inventory, equipment, settings and persistent world-interaction flags | Source implemented; Unity restart and Android lifecycle tests pending |
| Regions / map / travel / mechanisms | Five region definitions, additive loading, discovered-location persistence, shrine fast travel and gates; ten cave/dungeon/secret POIs; five discoverable village/rest hubs with huts, campfires, crafting tables and regional merchants; regional enemy patrols/ambushes, distinct boss arenas, gathering, persistent deposits and five damage-tuned hazards; regional ash/snow/rift ParticleSystem bindings controlled by the day/night/weather controller; key/door/bridge interactions | Source generators and map data updated; actual scene generation, Unity traversal/save tests and production interiors/art remain pending |
| UI / main menu / settings / diagnostics / localization | Generated main menu and a 13-second skippable opening cinematic scene with touch/keyboard skip, camera choreography and procedural hero/Rift backdrop; new-game/continue/credits/language entry flows and smooth transitions | Source and Editor bootstrap committed; generated regional scenes use a versioned recipe marker so only generator-owned scenes can be refreshed; Unity Editor generation and runtime/device verification pending |
| CI | GitHub Actions metadata/file-integrity and Python tests | Source-only CI; not a Unity compile |
| Rendering / Android | Editor helper creates/assigns URP 17.3.0; UBA pre-export method validates URP, pins Android 11+/ARM64/IL2CPP, landscape/fullscreen, APK output and generated startup/validation/five-region graybox scenes | Source hook committed; Unity Cloud source-control and target settings saved, but hook has not run in a UBA worker; no APK exists |

## Still missing from the full request

Final character art/rig/animation and four unique transformation appearances/cinematics; production terrain, water/waterfalls, villages, caves, dungeons, dense secrets, production shrine art and a polished full-screen cartographic map; five region-specific boss models/arenas; varied ranged/flying/magical/ambush/elite enemies and scalable AI; production six-weapon animation movesets, authored effects and balancing; equipment, armour and crafting; complete weather particles/sky/audio; main menu and opening cinematic; premium main menu and cinematic presentation; full Arabic RTL/shaping and translated content; correct Arabic shaping/RTL, English coverage and verified mobile fonts; active URP asset; LOD/pooling, profiling optimization and actual performance acceptance; Unity EditMode/PlayMode tests; cloud APK and real-device performance tests.

## Recent source-quality fixes

- Added five region-specific trigger hazards to the scene generator: Verdant spore bloom, Ember lava vent, Frostveil ice fissure, Drowned Mire toxic pool and Hollow Citadel Rift pulse. Each uses an explicit trigger volume, visual placeholder, per-region damage and damage interval; only the player CombatHealth receives periodic damage. Repository CI validated the configuration; hazard balance and trigger behaviour remain unverified in Unity/device playtests.
- Added versioned regional scene recipes: generated scenes receive a recipe marker, and cloud generation only rebuilds scenes carrying this marker when the recipe version changes. Unmarked hand-authored scenes are not overwritten. The version is now `2026.12.11.4` so the five regional graybox scenes will be regenerated with their new village inhabitants and corrected capsule ground placement without replacing manual scenes. Actual Unity scene load/save and regeneration still require a Unity Editor worker.
- Added one non-quest resident to each regional village (Alen, Baran, Helia, Sada and Orin). Each has two bilingual dialogue lines and a four-point world-space route with waypoint pauses. These residents do not offer quests and use the existing dialogue pause/input-block system. NPC capsule roots are lifted to floor level and wander routes are derived from the actual capsule root. The generated capsules/routes are graybox only; Unity runtime movement and collision remain unverified.
- Added personalized bilingual post-completion dialogue for all eight quest givers. DialogueSession selects these response lines when the linked quest is completed; active quests still cannot be accepted twice, and completed quests are not re-offered. CI run #441 passed 150 source tests and Unity metadata validation; actual Unity dialogue playback remains pending.
- Connected generated regional weather particles to the existing atmosphere controller: VolcanicAsh, Snow and RiftStorm each receive a bounded particle profile; weather changes control playback, while the existing fog system covers the Mire and Clear regions stay particle-free. Particle profiles use the built-in ParticleSystem module and require no external assets. Source CI passed 142 tests; visual quality, GPU cost and device performance remain unmeasured.

- Added five discoverable regional settlements (Willowhaven, Ashfall Camp, Frostholm Refuge, Reedwater Landing and Last Vigil Refuge). Their generated graybox hubs contain several huts, a rest campfire linked to health/energy/stamina recovery, a working crafting-station interactable, and a region-appropriate herbalist/trader/blacksmith linked to the existing shop system. The map labels settlements separately. Scene generation and end-to-end play remain unverified in Unity.
- Added cyclic enemy patrols to regional encounters. Patrol route assignment is excluded from the ambush archetype; the enemy AI continues to update motion each frame while patrol/target decisions remain within the existing distance-scaled Think cadence. The latest GitHub Repository Quality Gate before the hazard update passed 135 Python tests; the hazard update then passed 136 Python tests and Unity metadata validation; this is source-only CI, not a Unity compile or runtime test.

- Added four regional quest givers and bilingual two-objective quest arcs in Ember Scar, Frostveil, Drowned Mire and Hollow Citadel. Each arc requires a region-specific resource signal plus discovery of its named landmark; resource nodes retain their generic/item signals and additionally publish the scoped objective signal. Quest dialogue no longer offers an already-active quest a second time. Repository tests pass; scene generation, dialogue, save/load and reward flow remain unverified in Unity.

- Expanded the five regional content recipes with ten bilingual discovery sites (caves, dungeons and secrets), visible placeholder entrance structures, two archetype-specific enemy encounters per region, two gatherable resource nodes and one stable-ID destructible deposit per region. Each regional boss now has a distinct graybox arena layout and landmark set. The generated enemy model is a child visual so its scale does not alter the root CharacterController. This is still graybox/source work; region scenes have not been generated or run in Unity.

- One-time resource drops now have separate collected-state IDs: leaving a region after breaking a deposit preserves the pending pickup, and collecting it updates inventory and world save state so it cannot respawn as a duplicate. This is covered by repository regression checks; region unload/reload and Android persistence still require Unity PlayMode validation.

- Added schema-v7 world-interaction persistence for opened caches, opened ancient doors, activated bridge mechanisms, destroyed deposits and collected world drops. Stable region-qualified IDs are assigned in the validation scene; destroyed deposits restore with an uncollected pending drop, while a collected drop is not recreated. Existing v6 saves migrate by initializing the new arrays. Repository regression tests cover the source wiring; Unity PlayMode save/reload checks remain pending.

- Enemy melee attacks now require a clear physics line-of-sight check and a forward-facing attack arc. Ranged enemies reposition with the existing obstacle-avoidance probes when a wall blocks their target, and projectile creation rechecks visibility. Regional encounters now assign four-point cyclic patrol routes to non-ambush enemies; idle movement and patrol decisions share the distance-throttled Think cadence, while ambushers remain stationary until triggered. Dedicated repository tests and source validation cover these contracts; Unity PlayMode testing and full NavMesh pathfinding remain pending.

- Added an Editor bootstrap that explicitly selects Input System Package (New) in global Player Settings and the active Build Profile override, where present. Both Android build entry points now verify this setting and stop if Unity must reload scripts. This is source-configured only; the first real UBA worker must confirm the Editor API path and package import.

- Corrected the day/night daylight curve so the sun is below the horizon at night, crosses the horizon at dawn/dusk and peaks around noon; added source regression checks. Actual visual timing and lighting still require Unity scene/device testing.

- Added two-finger pinch zoom in the mobile touch router and connected it to clamped orbit-camera distance. One-finger drag remains the orbit input; pinch values are consumed once per frame. Source checks pass; device gesture tuning remains pending.

- Added buffered light/heavy follow-up input during an active attack, category-specific combo lengths (dual blades 4, greatsword 2, bow 1, other melee 3), and optional Animator integer parameters for weapon category/combo step. Source gate passes; animation-controller wiring and Unity PlayMode timing tests remain pending.

- Added a shared stamina resource with delayed regeneration, sprint/jump/dodge/heavy-attack/guard costs, HUD display and schema-v7 persistence (introduced in schema 6 and retained through migration). Schema-v5 saves migrate with full initial stamina. Repository source checks cover the wiring; Unity gameplay and stamina-balance tests remain pending.

- Corrected the enemy AI timing model: think cadence now scales by target distance; target/state decisions are throttled while pursuit movement, facing and CharacterController gravity update every frame. Lost-target lookup is also backed off. Added repository regression tests for this contract. This source change is CI-tested but still awaits Unity PlayMode verification.

- Completed the first quest reward loop: bilingual objectives, 90 XP + 80 currency, inventory-backed reward payout and automatic checkpoints on acceptance, progress and completion; existing quest assets update idempotently.

- Added interacting shopkeepers for three roles: blacksmith (weapon/armour unlock, equip and upgrades), herbalist (healing items) and trader (crafting materials); purchases deduct currency, respect inventory capacity and save the transaction.

- Added a visible Arabic-first inventory panel showing item names, quantities, slot use and currency; healing/energy consumables can be used and the resulting state is saved.

- Added four gatherable resource nodes, an interactable crafting station and three recipes (greater healing draught, Riftsteel ingot and Rift elixir); crafting checks ingredients/currency/capacity, restores materials on transaction failure, and saves successful output.

- Added three independent save slots with per-slot temporary/backup files, slot selection, explicit overwrite confirmation, and backward compatibility with the original single-save file in slot 1.

- Added a skippable opening sequence for New Game: camera moves around the procedural hero and Rift portal, captions are Arabic/English, and skip accepts touch, mouse or keyboard; Continue bypasses the intro.
- Latest GitHub Repository Quality Gate on the current feature branch (run #441) passed Unity metadata validation and 150 Python source tests. This does not verify Unity import/C# compilation, generated scenes, PlayMode tests, APK export or phone performance.

- Added a runtime 3D main-menu backdrop with the procedural warrior blockout, an emissive rotating Rift portal, environment pedestal and directional/point lighting. Menu UI now fades in and uses a short real-time transition before entering gameplay.

- Added an Arabic-first main menu with new game, continue (only when a valid save exists), language selection and project credits. The Editor bootstrap creates the menu and validation gameplay scene, orders the menu first in Build Settings and is invoked by the Android build entry point. Menu settings remain independent when no campaign exists and update the current campaign when one does.

- Added visible on-screen mobile controls for joystick, sprint, combat, dodge, guard, transformation, target lock, abilities and interaction; layout mirrors in left-handed mode and hides while settings/map/pause/diagnostics are open.

- Added an in-game performance diagnostics overlay for rolling FPS/frame time, allocated/reserved memory, active enemies/bosses/particles and region-streaming status. This is a diagnostic tool, not measured Realme X2 Pro proof.

- Added keyboard/gamepad/touch target lock, front-biased enemy selection, lock-aware camera/hit direction and target health HUD; a brief perfect-parry window staggers enemies/bosses and restores energy.

- Added persisted mobile settings (three quality presets, 30/60 FPS cap, touch sensitivity/size, left-handed layout, vibration, reduced camera shake and separate music/effects/ambience levels); save schema is now v6.

- Gear management now supports unlocking/equipping six weapon types, weapon-specific upgrade levels, five armour sets, mitigation/health bonuses and schema-v4 persistence.
- World map displays only discovered location markers; shrine discoveries are persisted and unlock actual fast-travel destinations using region scene loading. Shrine interactions resolve the player's live discovery service in additive scenes.

- Startup region loading preserves the player's saved transform instead of replacing it with the region entrance.
- Region transitions write a checkpoint after applying the new spawn and discovery state.
- Previously defeated bosses restore as defeated and cannot award XP again; shockwave hits are deduplicated across multiple colliders.
- HUD boss health tracking listens for bosses loaded in additive region scenes.
- The validation-scene builder passes chest/inventory references directly instead of searching for the Player by tag.

## Mobile graphics controls update — 2026-12-11

- Added user-selectable URP render scale (0.65–1.0), texture mipmap detail (full/half/quarter), shadows enable/quality/distance, distant LOD detail scale and soft-particle control to the bilingual, scrollable settings panel.
- The three presets now choose starting values for these controls; users can fine-tune them afterwards. Values persist through campaign saves and the main-menu PlayerPrefs path.
- Save schema is v8. The v7-to-v8 migration initializes only the new graphics fields and retains existing player/world progress. Repository validation and dedicated source regression tests enforce this contract.
- These are source-level controls only: URP behaviour, texture compatibility/visual quality, frame-time, memory use and device thermals still require Unity and Realme X2 Pro testing. The distant LOD control changes LOD bias; it is not a camera far-clip or world-streaming distance control.

## Runtime pooling update — 2026-12-11

- Added a persistent prefab-keyed runtime pool with a 16-instance retention cap per prefab, lease-safe timed returns, and particle/audio reset on release.
- Integrated pooling for prefab-based ability/enemy/bow projectiles, boss projectile spheres, boss attack telegraphs, primitive placeholder projectiles and timed ability presentation effects. Primitive templates are cached by type, and the 16-item retention cap remains in force. This remains source-only until Unity lifecycle/performance testing.
- This is an allocation-control foundation, not a measured FPS claim. Enemy, loot, general world-spawn and asset-streaming coverage plus Unity lifecycle/performance tests remain outstanding.

## Hard blockers

1. Unity Dashboard Source Control and `Default Android` are saved. Cloud workers checked out the feature branch and resolved packages, but the latest detailed build failed during C# compilation before pre-export. All compiler findings identified in Builds #1, #2 and #4 have source fixes and regression coverage.
2. Unity `6000.3.30f1` has been through multiple real compile attempts. Build #4 identified five distinct compiler errors, all fixed in source; latest source CI passed 107 tests. Successful Unity compilation, pre-export, URP/scene generation, Unity tests and APK export remain unverified pending another cloud worker run.
3. URP 17.3.0 is pinned but no UniversalRenderPipelineAsset is assigned in GraphicsSettings/QualitySettings.
4. Graybox scene generators have not been executed inside Unity.
5. No Android ARM64 APK/AAB exists.
6. No Realme X2 Pro FPS, frame-time, thermal, memory, battery or crash measurements exist.

A green repository CI workflow is not a Unity compile, APK or device acceptance test.
