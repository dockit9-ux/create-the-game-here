# Acceptance tracker

Statuses: Implemented, Tested, Partially implemented, Unverified, Blocked, Not started.

| Phase | Requirement | Status | Acceptance evidence / remaining work |
|---|---|---|---|
| 0 | New repo, branches and draft PR | Implemented | Repository exists; PR #1 remains draft |
| 0 | Complete 31-section master prompt audit | Implemented | PROMPT_COVERAGE_MATRIX.md maps every section to current source, graybox, blockers and required acceptance evidence; the game itself remains incomplete |
| 0 | Unity toolchain pin | Implemented | 6000.3.30f1 / URP 17.3.0 / Input System 1.20.2 |
| 0 | Active Input Handling uses Input System Package (New) | Partially implemented | Editor bootstrap configures and verifies global Player Settings plus active Build Profile override; first UBA import and Android touch test pending |
| 0 | Unity import and C# compilation | Blocked | Findings from Builds #1, #2 and #4 have source fixes and regression coverage. Latest GitHub Quality Gate #468 passed 170 Python source/integrity tests; this is not a Unity C# compile. Unity Build #5's terminal result remains unconfirmed; a fresh real Unity compile is required |
| 0 | Active URP asset and mobile settings | Partially implemented | Cloud pre-export configures the URP asset, validates the active pipeline, applies Android 11+/ARM64/IL2CPP, landscape/fullscreen and APK settings; actual worker execution pending |
| 0 | Unity Test Framework EditMode/PlayMode suites | Implemented as test source; not run | Added Editor data-contract/save-guard tests and PlayMode pool-reuse/lease-safety tests. They still need import, compilation and execution in Unity 6000.3.30f1 |
| 0 | Source repository CI | Tested | Quality Gate #468 passed project metadata validation and 170 Python source/integrity tests; does not run Unity Test Framework |

| 0 | Android ARM64 debug APK | Blocked | Builds #1, #2 and #4 did not produce an APK. Build #5 is queued on the same validated target after source fixes; Android export and APK artifact are not yet confirmed |
| 1 | Movement, orbit camera, touch routing and visible mobile HUD | Partially implemented | Multi-touch input, visible floating joystick/action buttons, left-hand mirroring and bounded two-finger camera pinch zoom; Unity PlayMode/phone gesture tests pending |
| 1 | Arabic-first main menu and game-entry flows | Partially implemented | Scene generator, new game/continue/language/credits, procedural 3D hero/Rift backdrop and animated transition added; Unity generation/runtime verification pending |
| 1 | Skippable opening cinematic | Partially implemented | Generated scene, camera choreography, Arabic/English captions and touch/keyboard skip added; Unity playback test pending |
| 1 | Menu music/UI audio and original logo art | Not started | No authored sound assets or final logo artwork |
| 1 | Finished hero rig/animation and polished main menu art | Not started | Character art/cinematics and polished Canvas presentation remain |
| 2 | Basic attacks, combo, guard, dodge and perfect parry | Partially implemented | Source includes parry/stagger, attack buffering, category-dependent combo lengths, active per-weapon melee hit windows sampled with NonAlloc queries, per-swing CombatHealth deduplication, and six authored wind-up/active/recovery profiles. Four Unity PlayMode hit-window regression tests are authored. Quality Gate #707/#708 passed 207 Python/source-contract tests; Unity compile and PlayMode execution remain pending. Unique production weapon animation movesets and final combat polish are outstanding |
| 2 | Target lock and lock-aware camera | Partially implemented | Keyboard/gamepad/touch selection, health HUD and attack facing integrated; PlayMode tuning pending |
| 2 | Regional bosses | Partially implemented | Five definitions/phases/telegraphs/arenas exist; bosses and enemy archetypes now share one 0.75-second rate-limited active-player resolver. Pooled boss projectile primitives reuse their existing component; a PlayMode lifecycle regression is authored. Quality Gate #736/#737 passed 208 Python/source-contract tests; Unity compile, boss projectile PlayMode, unique boss moves and final arenas/art remain pending |
| 3 | Main quest and side-quest categories | Partially implemented | First Echoes, Rift Hunt, Shards for the Scholar and Old Cartographer's Trail plus four region-specific two-objective quest arcs; eight bilingual quest givers with personalized post-completion responses, scoped resource/location signals and autosave; Unity end-to-end tests pending |
| 3 | First region production content | Not started | Region builder remains graybox |
| 4 | Four transformation definitions and ability links | Partially implemented | Data/stats only; unique models/cinematics pending |
| 4 | Eight special techniques | Partially implemented | Distinct code behaviours; VFX/audio/animation/test coverage pending |
| 5 | XP, attributes, six skill categories and quests | Partially implemented | Source foundation; full tree/UI/balance pending |
| 5 | Stamina resource and action costs | Partially implemented | Regeneration, sprint/jump/dodge/heavy-attack/guard costs, schema-v7 save/load migration and HUD meter added; Unity balance and PlayMode tests pending |
| 5 | Inventory, currency and consumables | Partially implemented | Stack inventory, currency, chest rewards, gatherable resources, capacity checks and save hooks |
| 5 | Crafting station and recipes | Partially implemented | Three recipes, resource nodes, material consumption and saved output added; Unity PlayMode tests pending |
| 5 | Inventory UI and consumable use | Partially implemented | Visible item/currency/slot panel and saved healing/energy use added; Unity device UI tests pending |
| 5 | Weapon/armour unlock, equip and upgrade logic | Partially implemented | Source APIs and five armour definitions; UI and Unity PlayMode tests pending |
| 5 | Crafting station and recipes | Partially implemented | Resource nodes, three recipes, station interaction and save hooks added; Unity PlayMode tests pending |
| 5 | Blacksmith, herbalist and trader interactions | Partially implemented | Weapon/armour purchase/equip/upgrade, remedies and materials purchasing; Unity PlayMode and pricing balance pending |
| 5 | Versioned saves and three save slots | Partially implemented | Schema v7 with v1/v2/v3/v4/v5/v6 migration, independent slot files/backups and legacy slot-1 migration; restart/lifecycle testing pending |
| 5 | Saved position and boss reward idempotence | Partially implemented | Source regression checks added; Unity PlayMode save/return tests pending |
| 6 | Five connected regional scenes | Partially implemented | Separate versioned graybox generator and gates; ten cave/dungeon/secret sites, five discoverable village hubs with rest/crafting/merchant services and one bilingual ambient resident with a cyclic plaza route each, using floor-aligned character placement; patrol/ambush encounters, regional hazards and gatherable/destructible resources are authored; scenes not generated/tested |
| 6 | Discovered-only map markers and persistent shrine discovery | Partially implemented | Map catalog, discovery triggers and save fields added; Unity UI/trigger tests pending |
| 6 | Shrine-gated fast travel | Partially implemented | Destination scene/position loading added; additive PlayMode tests pending |
| 6 | Regional exploration density and encounter placement | Partially implemented | Ten bilingual cave/dungeon/secret POIs, five settlement hubs with five non-quest ambient residents, visible graybox landmarks, patrol/ambush enemies, resource/deposit placements per region, distinct boss arenas and four regional quest arcs; production interiors/art, full NPC population and Unity PlayMode tests remain |
| 6 | Full production cartographic map and regional quest content | Not started | Final layout, map art and full quest integration remain |
| 7 | Weapon movesets, final transformations and bosses | Not started | Production implementation and balancing pending |
| 8 | Configurable mobile graphics, controls, haptics and saved audio levels | Partially implemented | Three presets, 30/60 FPS, URP render scale, texture mipmap limit, shadow toggle/quality/distance, LOD detail scale, soft particles, touch settings and per-channel volume are source-wired; schema v8 migrates v7 saves. URP/device visual and performance acceptance pending |
| 7 | Day/night lighting and regional weather | Partially implemented | Day cycle, sun/ambient/fog variation and generated ash/snow/rift ParticleSystem bindings are integrated with WorldAtmosphereController; Unity scene timing, visual quality, sky/surface effects and audio remain unverified |
| 8 | Runtime diagnostics overlay | Partially implemented | FPS/frame time, memory, active AI/effects and streaming status added; runtime/device readings pending |
| 25 | Projectile/effect object pooling | Partially implemented | Persistent prefab/primitive pool now serves ability, enemy and boss projectiles, boss telegraphs and timed ability effects; pooled particles/audio are reset and retention is capped. Extend to other high-churn actors and verify in Unity/device profiling |
| 8 | Final art/audio, Arabic RTL and performance profiling | Not started | No release art/audio or device profiling |
| 9 | APK/AAB and device QA | Blocked | No build or physical-device test |

| 8 | Premium Canvas inventory and quest journal | Partially implemented | Scrollable uGUI/RTLTextMeshPro panels are wired to live inventory, consumable use, quest progress and existing pause/input lifecycle; legacy IMGUI rendering is suppressed. Source Quality Gate #535/#536 passed. Unity import/compile, rendered layout, Arabic font fallback, scroll/touch behaviour and device acceptance remain pending. |

| 8 | Premium world map Canvas | Partially implemented | Canvas/RTLTextMeshPro panel lists all five region entries with discovery/level-lock status and enables only discovered regions; its site list shows only discovered locations and shrine travel uses the existing validation path. Source Quality Gate #551/#552 passed. Final illustrated cartographic map, Unity compilation/rendering, discovery refresh, scrolling/touch and additive travel/device acceptance remain pending. |

| 8 | Premium crafting and merchant Canvas | Partially implemented | Scrollable Canvas/RTLTextMeshPro views are wired to live recipes, material/currency checks, existing craft transactions, weapon/armour purchase/equip/upgrade and herbalist/trader stock transactions. Source Quality Gate #578/#579 passed; Unity compilation, visual RTL/font rendering, touch, save lifecycle and Android acceptance remain pending. |

| 8 | Premium runtime diagnostics Canvas and HUD efficiency | Partially implemented | Canvas/RTLTextMeshPro shows the existing FPS, frame-time, memory, AI, particle and streaming metrics; HUD toggle and legacy GUI suppression are wired. HUD boss scans are throttled and touch feedback reuses a fixed array. Quality Gate #614/#615 passed 193 Python/source-contract tests. Actual Unity rendering, measured performance and Realme X2 Pro acceptance remain pending. |

| 8 | Premium opening cinematic Canvas | Partially implemented | RTLTextMeshPro captions, skip, loading and retryable load-error panels are connected to the existing opening controller and generated scene. Quality Gate #633/#634 passed 194 Python/source-contract tests. Cinematic scene playback, Unity compilation, Arabic font coverage, fades and Android input behaviour remain pending. |

| 8 | Cross-screen legacy IMGUI-to-Canvas handoff | Partially implemented | Eleven legacy presentation screens are guarded to return immediately while their matching Canvas view is active; repository validator and regression suite enforce the guards. Quality Gate #645/#646 passed 195 Python/source-contract tests. Visual overlap, runtime lifecycle and Unity/device behaviour still need Unity/Android evidence. |

| 2 | Dodgeable heavy/elite and boss telegraphs | Partially implemented | Heavy/Elite enemies now snapshot the warned player position and miss when the player dodges outside the marked radius; boss melee/projectile attacks execute against their warned position. Quality Gate #764/#765 passed 215 Python/source-contract tests. Warning readability, animation synchronization and Unity PlayMode/device acceptance remain pending. |

A feature is marked Tested only when actual Unity/device output has been retained and reviewed.

| 6 | Keys, locked doors, levers, moving bridges and campfires | Partially implemented | Chest grants an ancient key; door validates it; lever raises a bridge; schema-v7 persistence now restores opened caches/doors and activated bridges; campfire restores health/energy/stamina; Unity PlayMode validation pending |

| 6 | Environmental hazards and destructible objects | Partially implemented | Five region-specific trigger hazards (spores, lava, ice fissure, toxic pool, rift pulse) apply tuned periodic player-only damage; broken deposits persist, pending drops return after reload, and collected drops do not respawn; Unity combat/device tests pending |

| 5 | Quest journal UI | Partially implemented | Scrollable active/completed quest list with objective progress; Unity UI/layout tests pending |

| 0 | Unity Build Automation source/target configuration | Worker attempted; compile failed | Source Control and Default Android target are saved; workers checked out `feature/unity-foundation` using Editor 6000.3.30f1 / SDK 37. Latest detailed Build #4 package resolution succeeded but C# compilation failed on five source errors now corrected. No APK exists |
| 0 | Headless cloud scene and Android pre-export preparation | Partially implemented | Public Assets/Editor hook enforces Android Player settings and version-checks generated region recipes while preserving unmarked hand-authored scenes; source checks only, not Unity execution |

| 2 | Functional bow projectile loop | Partially implemented | Bow attacks now spawn a moving SphereCast projectile, aim toward a locked target, apply weapon/transformation/progression/upgrade damage, and restore configured energy on valid hit; Unity PlayMode projectile tests and production arrow art/animation/effects are pending |

| 2 | Ten distinct enemy archetype behaviours and scalable navigation | Partially implemented | Source defines ten archetypes, patrols, line-of-sight/attack arcs, telegraphed heavy attacks, distance-scaled think cadence, scored multi-angle obstacle avoidance and shared rate-limited player discovery. Quality Gate #666/#667 passed 198 Python/source-contract tests. Unity PlayMode, obstacle-rich navigation, crowd profiling, full NavMesh/pathfinding, production models/rigs/animations and regional encounter acceptance remain pending. |
| 2 | Enemy melee/ranged line-of-sight, facing and roaming | Partially implemented | Raycast visibility, forward attack arc, obstruction-aware repositioning and cyclic four-point patrols for non-ambush enemies have repository regression coverage; Unity PlayMode checks and full NavMesh pathfinding remain pending |

| 8 | Arabic shaping and right-to-left UI integration | Partially implemented | RTLTMPro 4.0.0 pinned; GameLocale applies Arabic shaping/bidirectional ordering to all current IMGUI label/button calls across HUD/menu/inventory/journal/mobile controls/cinematic/settings/map/shops/crafting/diagnostics, with key panels and action rows mirrored. Source regression checks pass. Unity package resolution/compilation, licensed Arabic TMP font/fallback chain, final Canvas conversion and Android glyph/layout tests remain pending |

| 8 | English display data for all techniques and transformations | Partially implemented | Eight special techniques and four transformation forms have Arabic/English display names; bootstrapper backfills existing ScriptableObject files, and HUD/ability/projectile labels use language-aware properties. Unity data-generation and English playthrough checks remain pending |

| 8 | Bilingual names for all five regions | Partially implemented | Verdant Reach, Ember Scar, Frostveil, Drowned Mire and Hollow Citadel now have explicit English names and the editor bootstrapper updates existing assets; Unity asset generation and English playthrough review remain pending |

| 10 | Six weapon categories have distinct attack behaviour | Partially implemented | Six categories use distinct source behaviour (two-window dual-blade strikes, wide greatsword cleave, extended spear capsule, single ballistic bow projectile, radial energy heavy pulse and balanced sword strike), with per-weapon wind-up/active/recovery timing and per-swing target deduplication. PlayMode tests are authored but not run; production animation clips, projectile art/VFX/audio and Unity hitbox/animation synchronization remain pending |

| 10 | Hold-to-charge heavy attack and sprint/aerial contexts | Partially implemented | Heavy attack starts on press and fires on release with bounded charge damage and extra stamina cost; touch interruptions, focus loss, pause and dodge cancel the hold; HUD displays charge progress; sprint and airborne contexts modify damage/reach/height and expose optional Animator metadata. Unity PlayMode/device input and animation validation remain pending |

| 12 | Transformation activation/deactivation presentation hooks | Partially implemented | Per-form optional ParticleSystem/audio, safe optional Animator triggers, brief camera FOV pulse and shake; existing gameplay stats/aura/duration preserved. Unity asset assignment and render/audio testing pending |
| 13 | Four unique transformation cinematics | Not accepted | A shared source presentation hook exists, but the four distinct animation/camera/lighting/VFX/audio sequences and Unity acceptance tests are not authored or verified |
