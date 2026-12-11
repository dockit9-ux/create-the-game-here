| 2026-12-11 | feature/unity-foundation | Made Heavy/Elite wind-up attacks snapshot the warned player position and miss after a dodge; cancel stale pending attacks on Stagger, target reassignment and disable; added obstacle-avoidance scoring/blocker-filter regressions and validator contracts | Quality Gate #764 push and #765 PR passed metadata validation and 215 Python/source-contract tests | Unity compile, PlayMode combat/navigation, visual telegraph and Android acceptance pending; no Unity build launched | No APK |
| 2026-12-11 | feature/unity-foundation | Added shared PlayerTargetResolver for enemy/boss brains with active-transform validation, global 0.75-second retry and subsystem reset; reused BossRiftProjectile components on pooled primitives and added source/PlayMode regression coverage | Quality Gate #736 push and #737 PR passed metadata validation and 208 Python/source-contract tests | Unity compilation and PlayMode lifecycle/AI runtime tests not run; Android/device profiling pending; no Unity build launched | No APK |
| 2026-12-11 | feature/unity-foundation | Added per-weapon active melee hit windows sampled over frames, full-swing target deduplication, separate dual-blade windows, 64-collider overlap buffer with one-time saturation warning, six category-specific timing profiles and four Unity PlayMode hit-window regression tests | Quality Gate #707 push and #708 PR passed metadata validation and 207 Python/source-contract tests | Unity compile and PlayMode hitbox/animation synchronization not run; Android profiling pending; no Unity build launched | No APK |
| 2026-12-11 | feature/unity-foundation | Added shared cached Player target discovery with a 0.75-second global retry window for unassigned enemies; guarded the resolver contract in Python tests and repository validator | Quality Gate #666 push and #667 PR passed metadata validation and 198 Python/source-contract tests | Unity compilation, runtime crowd/navigation, obstacle-rich PlayMode, Android profiling pending; no Unity build launched | No APK |
| 2026-12-11 | feature/unity-foundation | Improved enemy obstacle avoidance with a dedicated obstacle mask/radius, scored fixed multi-angle probes, previous-side continuity, least-blocked fallback, self/character filtering and retreat/strafe integration | Quality Gate #659/#660 passed | Unity PlayMode navigation tests and crowd profiling pending; no Unity build launched | No APK |
| 2026-12-11 | feature/unity-foundation | Audited 11 legacy IMGUI presentation screens and added a global validator plus regression test requiring immediate handoff to the matching Canvas view | Repository Quality Gate #645 push and #646 PR passed metadata validation and 195 Python/source-contract tests | Unity rendering, lifecycle, C# compilation and Android/device acceptance remain unverified; no Unity build launched | No APK |
| 2026-12-11 | feature/unity-foundation | Added PremiumOpeningCinematicCanvasView for timed bilingual captions, safe-area skip, loading and retryable error states; wired it into OpeningCinematic scene generation and suppressed legacy IMGUI presentation | Repository Quality Gate #633 push and #634 PR passed metadata validation and 194 Python/source-contract tests | Cinematic generation/playback, Unity import/compile, TMP rendering and Android input acceptance pending; no Unity build launched | No APK |
| 2026-12-11 | feature/unity-foundation | Added PremiumDiagnosticsCanvasView, live diagnostic metric accessors, HUD diagnostics toggle and legacy GUI suppression; throttled missing-boss scans and reused touch-state storage, then fixed and regression-guarded a stale touch-state variable | Repository Quality Gate #614 push and #615 PR passed metadata validation and 193 Python/source-contract tests | Unity import/compile, rendered UI, runtime metric verification and Android/device profiling pending; no Unity build launched | No APK |
| 2026-12-11 | feature/unity-foundation | Added premium Canvas/RTLTextMeshPro crafting and merchant panels for recipe crafting, Blacksmith weapons/armour/upgrades, Herbalist remedies and Trader resources; wired existing transaction/save APIs, affordability states, modal touch suppression and transaction-safe event refresh | Repository Quality Gate #578 push and #579 PR passed metadata validation and Python source-contract tests | Unity import/compile, rendered UI, transaction PlayMode, Arabic glyphs and Android acceptance pending; no Unity build launched | No APK |
| 2026-12-11 | feature/unity-foundation | Added discovered-only Canvas/RTLTextMeshPro world map region/site lists and shrine fast-travel buttons through existing WorldMapController validation; validation-scene wiring and legacy IMGUI suppression | Repository Quality Gate #551 push and #552 PR passed metadata validation and Python source-contract tests | Unity import/compile, rendering and Android/additive travel acceptance pending; no Unity build launched | No APK |
| 2026-12-11 | feature/unity-foundation | Added scrollable premium Canvas/RTLTextMeshPro inventory and quest journal views backed by live inventory/quest state; connected save-aware consumable use, change-event refresh, validation-scene wiring and IMGUI suppression | Repository Quality Gate #535 push and #536 PR passed metadata validation and Python source-contract tests | Unity import/compile and UI runtime/device testing pending; no Unity build launched | No APK |
| 2026-12-11 | feature/unity-foundation | Removed the attempted GitHub-hosted Unity CLI job after confirming that Personal licensing cannot be unattended via service-account auth or manual ULF activation; new ephemeral runner stalled at interactive sign-in | GitHub source Quality Gate remains separate and passed 170 Python tests | No Unity compile/tests from CLI route; use existing UBA target only while included free allowance remains | No verified APK |
# Build history

| 2026-12-11 | feature/unity-foundation | Hardened quest-save restoration against duplicate/empty active quest records and prevented objective-progress integer overflow; added a Unity EditMode regression and three source-contract tests | Quality Gate push run 48839048294 and PR run 48839061187 passed: metadata validator + 177 Python tests | Unity EditMode regression authored only; Unity import/compile/test execution pending | No APK |

| 2026-12-11 | feature/unity-foundation | Hardened damage, health, energy and stamina against NaN/infinity inputs; added four Unity EditMode regression tests and four Python source checks | Quality Gate #508 (push) and #509 (PR) passed: metadata validation + 174 Python tests | New Unity EditMode tests authored only; Unity import/compile/test execution pending | No APK |

| 2026-12-11 | feature/unity-foundation | Recorded strict free-only Unity policy: Personal eligibility, DevOps monthly included usage, and mandatory stop when a free allowance is exhausted | Official Unity pricing documentation reviewed; GitHub Quality Gate #475 passed 170 Python tests separately | UBA Build #5 terminal state still unverified | No verified APK |
| 2026-12-11 | feature/unity-foundation | Added Unity Test Framework EditMode/PlayMode assemblies with initial combat-data, quest, save-guard and object-pool lifecycle tests | Passed GitHub Quality Gate run #468: 170 Python source/integrity tests and metadata validation (not Unity tests) | Unity import/compile and Unity test execution pending | No APK |
| 2026-12-11 | feature/unity-foundation | Added bounded prefab and primitive-template pooling with lease-safe timed returns; integrated player/ability/enemy/boss projectiles, boss attack telegraphs and timed effects; added source regression coverage | Passed CI runs #457 (push) and #458 (PR): 166 Python source tests and metadata validator | Not run in Unity | No APK |
| 2026-12-11 | feature/unity-foundation | Added adjustable URP render scale, texture mipmap detail, shadow controls, distant LOD detail and soft-particle settings; persisted preferences in save schema v8 with v7 migration and added source regression tests | Pending CI for this commit | Not run in Unity | No APK |
| Date (UTC) | Branch | Change | Repository CI | Unity result | APK |
|---|---|---|---|---|---|
| 2026-12-10 | main | Initialized repository and project rules | Not run | Not run | None |
| 2026-12-10 | feature/unity-foundation | Added Unity foundation, camera, movement, touch routing, blockout hero/enemy, weapon/form data and graybox generation | Passed on earlier commits | Not run | None |
| 2026-12-10 | feature/unity-foundation | Added distinct ability behaviours, touch ability selection and five-region definitions | Passed on prior commits | Not run | None |
| 2026-12-10 | feature/unity-foundation | Added quests/skill progression, v2 save migration and time/weather source foundation | Passed on prior commits | Not run | None |
| 2026-12-10 | feature/unity-foundation | Fixed DamageInfo source-property contract; added NPC dialogue, five boss definitions/telegraphed AI, stack inventory/currency and save schema v3 | Passed on that commit | Not run | None |
| 2026-12-10 | feature/unity-foundation | Preserved player transform during startup region streaming, prevented repeat boss rewards, deduplicated shockwave hits, connected live boss HUD and added source contract regression checks | Passed on that commit | Not run | None |
| 2026-12-10 | feature/unity-foundation | Added weapon unlock/equip and per-weapon upgrades, five armour sets and armour stat effects, plus schema-v4 persistence | Passed on that commit | Not run | None |
| 2026-12-10 | feature/unity-foundation | Added discovered-only world map, persistent location discovery, five regional shrines, landmark/quest/boss/gate markers and shrine-gated fast travel | Passed on that commit | Not run | None |
| 2026-12-10 | feature/unity-foundation | Fixed shrine interactables to resolve the active player's discovery component when created in additive region scenes; hardened map control when streaming is unavailable | Passed on that commit | Not run | None |
| 2026-12-10 | feature/unity-foundation | Added persisted mobile quality/frame-rate, touch layout/sensitivity/size, haptics, camera shake and independent audio levels; save schema v5 | Passed on that commit | Not run | None |
| 2026-12-10 | feature/unity-foundation | Split AudioChannelSource into a Unity attachable component, added scrollable safe-area settings and moved pause/map controls clear of the health HUD | Pending for this commit | Not run | None |

A passing repository validation workflow is not a Unity compile or Android build.
| 2026-12-11 | feature/unity-foundation | Launched Unity Build Automation Build #5 on the fixed feature branch using the saved Default Android configuration (Unity 6000.3.30f1 / Windows Micro / SDK 37 / APK); free-tier eligibility and remaining quota verified, no paid settings changed | Source CI passed 107 tests | Queued at last check; terminal result pending | No APK confirmed |
| 2026-12-11 | feature/unity-foundation | Unity Build Automation Build #4 checked out commit 62b21670dc8af08f9ed9cf1cf6e423fc74a084fe, resolved packages and failed C# compilation with five distinct errors (Random ambiguity, missing QuestSignalBus and GameLocale namespaces); no pre-export, tests, Android export or APK | Prior source CI passed | Unity compile failed | No APK |
| 2026-12-11 | feature/unity-foundation | Fixed Build #4 findings by qualifying UnityEngine.Random and importing Quests/Localization namespaces; added three regression tests and validator gates | Passed Repository Quality Gate run #48730051386 (107 Python tests) | Further Unity compile pending | No APK |

| 2026-12-11 | feature/unity-foundation | Unity Build Automation Build #1 on commit 5a08f1b9d010f8f54e144d738b3b0da1171e9dbe (Unity 6000.3.30f1 / Windows Micro): checkout succeeded; build failed during C# compilation with 21 reported errors; Android export and publish skipped; 4:36 included Windows compute consumed | Source CI at that commit passed earlier | Unity compile failed | No APK |
| 2026-12-11 | feature/unity-foundation | Corrected Build #1 findings: removed duplicate PlayerEquipment catalogue/upgrade declarations, imported the Diagnostics namespace in three callers, pinned Unity Animation/Audio/Particle System built-in modules, and added three regression tests plus metadata enforcement | Passed in Repository Quality Gate run #48723491948 (103 Python tests) | Second Unity compile pending | No APK |
| 2026-12-11 | feature/unity-foundation | Unity Build Automation Build #2 checked out the updated branch, then failed Unity 6000.3.30f1 script compilation with CS0246 `TouchControl` at MobileTouchInput.cs(112,35); pre-export and Android export did not execute | Prior source CI passed | Unity compile failed | No APK |
| 2026-12-11 | feature/unity-foundation | Imported `UnityEngine.InputSystem.Controls` in MobileTouchInput.cs and added regression test plus repository validator coverage for TouchControl namespace resolution | Passed Repository Quality Gate run #48727048715 (104 Python tests) | Third Unity compile pending | No APK |

| 2026-12-10 | feature/unity-foundation | Updated repository validator to require save schema v5 and the v4-to-v5 migration path | Passed on that commit | Not run | None |
| 2026-12-10 | feature/unity-foundation | Added touch/keyboard/gamepad target lock with camera/HUD integration and perfect-parry stagger/energy rewards | Passed on that commit | Not run | None |
| 2026-12-10 | feature/unity-foundation | Added Unity Editor URP asset creation/assignment command and enforced URP active-pipeline validation before Android builds | Passed | Unity run pending | No APK |
| 2026-12-10 | feature/unity-foundation | Added runtime diagnostics for rolling frame time/FPS, allocated/reserved memory, active enemies/bosses/particles and region streaming | Passed on that commit | Not run | None |
| 2026-12-10 | feature/unity-foundation | Added visible mobile joystick/action HUD matching touch router zones, including left-hand mirroring and menu-aware visibility | Passed on that commit | Not run | None |
| 2026-12-10 | feature/unity-foundation | Added Arabic-first main menu, save-aware continue/new-game, language and credits, menu scene bootstrap, and Android startup scene ordering | Passed on that commit | Not run | None |
| 2026-12-10 | feature/unity-foundation | Corrected menu safe-area coordinates and made menu preferences update existing campaign saves without creating a fake new-game save | Passed on that commit | Not run | None |
| 2026-12-10 | feature/unity-foundation | Added procedural hero and animated Rift portal to 3D main menu background, entrance fade and smooth transition to gameplay | Passed on that commit | Not run | None |
| 2026-12-10 | feature/unity-foundation | Added a skippable New Game opening scene with camera choreography, bilingual captions, touch/keyboard skip and direct Continue-to-gameplay flow | Source gate found a stale transition-method assertion; corrected in next commit | Not run | None |

| 2026-12-10 | feature/unity-foundation | Updated validator/tests for renamed generic scene transition and fixed opening captions to use scene-relative elapsed time | Pending for this commit | Not run | None |

| 2026-12-10 | feature/unity-foundation | Added three independent save slots, per-slot backup recovery, slot selector and explicit overwrite confirmation, with legacy single-save migration to slot 1 | Pending for this commit | Not run | None |

| 2026-12-10 | feature/unity-foundation | Added transactional inventory capacity validation, four gatherable resource nodes, a crafting table and three recipes with rollback and save checkpoints | Pending for this commit | Not run | None |

| 2026-12-10 | feature/unity-foundation | Added inventory UI with item counts, currency, quick consumable use, save checkpoint and gameplay input pause | Pending for this commit | Not run | None |

| 2026-12-10 | feature/unity-foundation | Added blacksmith/herbalist/trader shopkeepers, currency-priced weapons/armour/upgrades and consumable/resource stock with save checkpoints | Pending for this commit | Not run | None |

| 2026-12-10 | feature/unity-foundation | Added localized quest objectives, 90 XP + 80 currency reward for First Echoes, save checkpoints on accept/progress/complete, and load-safe restore | Pending for this commit | Not run | None |

| 2026-12-10 | feature/unity-foundation | Added dialogue pause mode to stop movement/combat/world interaction/map/mobile controls while talking, then restore the previous enabled states/time scale; hidden overlapping interaction prompt | Pending for this commit | Not run | None |

| 2026-12-10 | feature/unity-foundation | Added chest-supplied ancient key, animated key-locked door, lever-raised bridge and restorative campfire to validation scene | Pending for this commit | Not run | None |

| 2026-12-10 | feature/unity-foundation | Hardened treasure chest reward transaction so it opens only after all item rewards are delivered; localized capacity prompts | Pending for this commit | Not run | None |

| 2026-12-10 | feature/unity-foundation | Added periodic Rift vent damage and a destructible resource deposit that drops collectible iron ore | Pending for this commit | Not run | None |

| 2026-12-10 | feature/unity-foundation | Added dedicated source/validator tests for hunting, item-specific resource collection and location-specific exploration quests with four bilingual NPCs | Pending for this commit | Not run | None |

| 2026-12-10 | feature/unity-foundation | Added in-game scrollable quest journal for active objectives/progress and completed quests; pauses/restores gameplay and touch input | Pending for this commit | Not run | None |

| 2026-12-10 | feature/unity-foundation | Corrected enemy AI timing so think throttling no longer slows movement/turning; added source regression tests | Passed | Not run | None |
| 2026-12-10 | feature/unity-foundation | Pinned Unity Editor to official 6000.3.30f1 patch, updated repository validator, and recorded UBA/version rationale | Pending | Not run | None |

| 2026-12-10 | feature/unity-foundation | Added stamina resource with delayed regeneration, sprint/jump/dodge/heavy-attack/guard costs, HUD and save schema v6 migration | Pending for latest commit | Not run | None |

| 2026-12-10 | feature/unity-foundation | Added buffered follow-up attack input, per-category combo lengths and Animator weapon/combo metadata with source regression checks | Pending for latest commit | Not run | None |

| 2026-12-10 | feature/unity-foundation | Added a section-by-section audit mapping all 31 master-prompt sections to current source evidence, blockers and release gates | Pending for latest commit | Not run | None |

| 2026-12-10 | feature/unity-foundation | Added distance-scaled enemy AI think intervals and slower lost-target retries while preserving frame-based movement; added regression checks | Pending for latest commit | Not run | None |

| 2026-12-11 | feature/unity-foundation | Added UBA pre-export preparation for pinned Editor, URP validation, Android 11+/ARM64/IL2CPP, landscape/fullscreen/APK and startup/validation/five-region graybox scene checks | Pending | Not run in Unity | No APK |

| 2026-12-11 | feature/unity-foundation | Saved and verified Unity Cloud target Android SDK 37, package identifier and pre-export method while retaining the pinned branch/Editor and free-tier machine; no build queued | Passed source CI earlier | Not run in Unity | No APK |

| 2026-12-11 | feature/unity-foundation | Added Bow-category moving projectile attacks with lock-on aim, swept SphereCast hit detection, optional production visual prefab, temporary placeholder arrow and per-hit energy reward; added source regression tests | Pending | Not run in Unity | No APK |

| 2026-12-11 | feature/unity-foundation | Added ten source-level enemy archetypes, ranged/magical projectiles, flying/ambush/roaming/corrupted behaviours, heavy telegraphs, elite defense and validation-scene showcase variants | Pending | Not run in Unity | No APK |

| 2026-12-11 | feature/unity-foundation | Updated enemy AI timing regression assertions for the renamed disengage threshold and roaming state; added stagger cancellation checks | Pending re-run | Not run in Unity | No APK |

| 2026-12-11 | feature/unity-foundation | Added pinned RTLTMPro 4.0.0 Git UPM dependency, cached Arabic shaping/bidi formatter, formatter routing across current IMGUI labels/buttons, English HUD labels and RTL-mirrored menu/inventory/journal/settings layouts | Pending | Not run in Unity | No APK |

| 2026-12-11 | feature/unity-foundation | Extended Arabic shaping/RTL formatter coverage to world map, shops, crafting and diagnostics; mirrored their key controls and fixed world-map panel sizing to use Screen.width; expanded automated coverage tests | Passed source CI in run #48708116897 | Not run in Unity | No APK |

| 2026-12-11 | feature/unity-foundation | Added language-aware English display names for all eight special techniques and four transformations; bootstrapper backfills existing assets and HUD/ability/projectile presentation uses localized names without changing IDs or gameplay stats | Pending | Not run in Unity | No APK |

| 2026-12-11 | feature/unity-foundation | Added explicit English display names for all five world regions and updated the editor bootstrapper to refresh existing region assets without changing region IDs, scene names or world tuning | Pending | Not run in Unity | No APK |

| 2026-12-11 | feature/unity-foundation | Implemented distinct source hit behaviour for all six weapon categories, dual-blade double-hit timing, wide greatsword cleave, extended spear thrust, energy heavy radial pulse and Animator attack-style metadata; added regression tests | Passed source CI run #48710503619 (78 Python tests) | Not run in Unity | No APK |

| 2026-12-11 | feature/unity-foundation | Added charged heavy attack release/cancel handling for keyboard and mobile touch, bounded damage and extra stamina cost, sprint/aerial attack context multipliers, optional Animator parameters and a temporary HUD charge meter; interrupted holds now clear queued attacks and reset transient Animator state | Passed source CI run #48712614943 (86 Python tests) | Not run in Unity | No APK |

| 2026-12-11 | feature/unity-foundation | Added optional per-form transformation VFX/audio, safe Animator activation/deactivation triggers, a short unscaled camera FOV pulse and camera shake with FOV restoration; documented that four unique full transformation cinematics remain outstanding | Passed source CI run #48713285003 (94 Python tests) | Not run in Unity | No APK |

| 2026-12-11 | feature/unity-foundation | Added an Editor bootstrap that selects Input System Package (New) for global Player Settings and active Build Profile overrides; enforced the setting in cloud and local Android build paths, migrated the diagnostics F3 toggle off the legacy Input Manager, and added regression coverage | Passed source CI run #48716690550 (100 Python tests) | Not run in Unity | No APK |
