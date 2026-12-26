# ECHOES OF THE RIFT — Original master-prompt parity for Godot

Updated: 2026-12-26. Active migration branch: `feature/aaa-interiors-five-region-production`. PR #8's seven-gap integration is merged into this production branch; stable `main` remains untouched. All prior work and original Unity/Blender sources remain preserved.
Requirement source: the owner's uploaded ECHOES_OF_THE_RIFT.txt, sections 1–31 and the final Arabic/English creative vision.

## Latest seven-gap integration evidence — 2026-12-26

- Active production branch is `feature/aaa-interiors-five-region-production`; integration PR [#8](https://github.com/dockit9-ux/create-the-game-here/pull/8) is merged at `0cf8a786e829e6e3078023ae385bece9cd20dbbc`. Stable `main` remains untouched.
- Latest no-APK source validation [run #51955252535](https://github.com/dockit9-ux/create-the-game-here/actions/runs/51955252535) passed Godot 4.8 Mono/.NET 10 compilation, Unity source inventory audit, all 98 additive regional FBX checks, full resource import, StaticLightmaps/UV2 configuration and reimport, per-mesh import diagnostics, and the complete gameplay/save test step. Repository Quality Gate [run #51955252501](https://github.com/dockit9-ux/create-the-game-here/actions/runs/51955252501) passed. The new runtime checks exercise all three five-decision campaign routes and irreversible choice/save-restore behavior, plus explicit imported-actor root/animation-player teardown.
- Integrated production systems include: four hero-form presentations and transformation cinematics; imported face/gaze/blink and hand/foot IK; all five regional story decisions, save-backed consequences, region gates and ending routes; interior rune puzzles, treasure caches and persistent story gates; original enemy/boss rigs, branching bilingual NPC dialogue and daily NPC/merchant routines; adaptive procedural score, synthesized original SFX and dialogue audio channel; five-region mobile lighting/weather profiles and LightmapGI preparation.
- These are integrated systems, not universal final acceptance. The four hero FBXs passed import policy (33 bones, 44 clips and six skinned weapon meshes each); 33 enemy/boss/NPC/merchant actor FBXs passed their rig import policies. Artist close-up review and live device animation/visual approval remain open.
- LightmapGI preparation is verified, not baked: 105 static-environment FBX import sidecars use StaticLightmaps and UV2 generation; all five region scenes report valid UV2. No `LightmapGIData` editor bake or final baked-light visual approval is claimed.
- Original synthesized cues and adaptive procedural music are not recorded human Arabic/English voice acting or a finished authored/licensed soundtrack. Those deliverables and the final audio mix remain open.
- The same source-parity validator reports 86 Unity runtime modules (1 accepted, 19 ported awaiting engine verification, 66 partial), 9 Unity editor tools (0 accepted, 8 awaiting verification, 1 partial), and 7 Unity test files (0 accepted, 0 awaiting verification, 7 partial). Source parity is not complete.
- Headless shutdown is not accepted as clean: the latest runtime output includes native child-hashtable/parent diagnostics, while global ObjectDB/Renderer/Jolt resource cleanup remains unverified. The imported-actor teardown assertion now passes, but this is not a zero-leak claim. Complete start-to-finish campaign playthrough, Realme X2 Pro / Android 11 frame-time/FPS/memory/thermal/battery/touch acceptance, physical Arabic shaping review and final Android packaging remain pending. No APK was exported; `GODOT_RELEASE_ACCEPTANCE.json` remains `release_ready: false`.

## Governing decision: preserve the game scope, migrate the engine

The uploaded prompt was originally written for a clean Unity/C#/URP project. Its section 3 and rule 30 explicitly prohibit Godot. The owner later made a direct, later-in-time project decision on 2026-12-12: stop the Unity route and continue this same game in Godot because of the Unity cloud-build, credit, storage and cost barriers. That later decision supersedes only the Unity-specific engine/toolchain instructions. It does **not** reduce, replace or waive the game's creative, gameplay, asset, quality, offline, Android, free-tooling or testing requirements.

The active technical translation is Godot 4.8 Stable Mono + C#/.NET 10, Android Mobile renderer, Godot's built-in Jolt 3D physics, GitHub Actions Android ARM64 builds, and the original Blender/FBX source retained. Core gameplay remains C#; GDScript is not being used for core systems. The native Godot runtime is C++; C++ GDExtension is reserved for a bottleneck demonstrated by profiling and is not added merely to increase the number of technologies.

No existing Unity C# source, Blender scene, generator, manifest or original FBX is to be discarded, overwritten or regenerated. Unity-specific APIs and editor tooling are adapted to Godot equivalents, while original gameplay data, identifiers, visual assets and intended behavior remain the comparison source.

## Section-by-section acceptance matrix

Status vocabulary: **Verified in CI** means only the named CI/build/test evidence passed. **Implemented / partial** means code or data exists but full gameplay/art/device acceptance is not proven. **Blocked** means required original assets or another prerequisite are absent. **Pending** means no sufficient evidence is recorded.

| Prompt section | Required scope retained | Current Godot evidence | Status / remaining work |
|---|---|---|---|
| 1. Role, mission and quality | A real premium-quality 3D open-world Android action RPG, not a mockup or tiny prototype. Full gameplay, art, AI, audio, QA and delivery responsibilities remain. | Godot C# project, original source/art migration, Android ARM64 CI and modular gameplay/services exist. | **Partial.** This is not a complete game yet. Production world content, models, authored audio/VFX, integrated gameplay and device acceptance remain. |
| 2. Repository and owner workflow | One GitHub repository, stable branch discipline, isolated feature work, and an owner workflow of download APK → install → play on Realme X2 Pro / Android 11. No owner desktop toolchain required. | dockit9-ux/create-the-game-here; isolated `feature/aaa-animation-tree-and-four-tier-mobile-quality` branch; source-only GitHub Actions workflow; Android workflow locked behind a final acceptance manifest. Historical PR #2 remains on the previous Godot branch. | **Repository/source-validation flow verified.** No new APK is exported or delivered during production migration. Phone installation and play-session acceptance remain pending until the complete game is accepted. |
| 3. Engine and toolchain | The original prompt specifies Unity, C#, URP, pinned packages and verified Android tooling. | Superseded by the owner's later Godot decision: Godot 4.8 Mono, C#/.NET 10, Mobile renderer, Jolt and Android ARM64 CI. | **Engine decision translated.** Godot import/compile/export pass in CI. Unity-specific APIs/packages are not copied as dependencies; equivalent behavior is ported. |
| 4. Anti-error engineering | Verify APIs and dependencies, isolated changes, source tests, root-cause fixes, no untested merge, and an honest issue/build record. | GitHub quality gates, Godot solution build, import checks, C# smoke/save tests, build history, acceptance tracker and known-issues ledger. Source-validation run #225 passed 240 Python tests, the Godot 4.8/.NET 10 build, Godot import and **211/0 Godot C# tests**, without exporting an APK. | **CI gates verified.** This is not proof of zero bugs, full in-game QA or physical-device behavior. |
| 5. Art direction and protagonist | Original Stickman-inspired but fully modelled 3D humanoid, proper rig/skin, armour/accessories, attachments and distinctive premium art. | Four original transformation hero FBXs with humanoid rigs and animation clips are preserved/imported. | **Partial / blocked.** The final base-form hero, high-resolution sculpt/UV/PBR texture pass, refined weights, weapons/armour attachments and visual acceptance remain. The four forms are not accepted as four finished cinematics or full final hero production. |
| 6. Blender and asset pipeline | Blender models, rigs, skinning, animation, environments, collision, LOD, scale/material/texture validation and licence records. | Original four hero/Verdant source FBXs and master `.blend` remain byte-preserved. Separate derivative Blender scenes added 16 region LOD/collision FBXs and 28 rigged actor FBXs (10 enemies, 5 bosses, 13 NPCs); Godot now tracks 57 FBX resources. Blender 5.2.5 read-only verification passed for the preserved master source. Godot Editor generated 4 hero scenes, 5 region art scenes and 33 actor scenes; run #173 accepted all 33 actors through `OriginalActorVisual` (20-bone skinned meshes, AnimationPlayer; 16 enemy, 19 boss, 8 NPC and 11 merchant clips). | **Rigged source integration and CI animation acceptance passed; visual production acceptance remains partial.** Base-form hero, bespoke weapon/form cinematic animation graphs, final PBR/UV/material finish, expressive facial/secondary animation, effects, licensed audio and physical-device visual review remain. Generated actors are not yet signed off as final AAA art. |
| 7. Story and Aetheria | Original story, NPCs, mysteries, main/side quests, discoveries, dramatic revelations and a satisfying final confrontation. | Existing bilingual quest/dialogue foundations now include three mutually exclusive persistent campaign endings after the Rift Sovereign and final void-vault quest; Orin offers distinct seal/names/Rift choices, the journal shows the selected bilingual epilogue, and five regional residents each have an Arabic/English reaction for each ending (15 unique one-time responses total). Run #51790417719 passed 326/0 Godot assertions, including ending/reaction save-state tests. | **Partial.** This adds the finale/outcome layer but does not complete the full campaign, longer character arcs, all story branches, full side-story chains, recorded voice acting, authored cinematic dialogue or full playthrough. |
| 8. True 3D open world | Full third-person 360° camera, smooth free movement, traversal and five meaningfully different connected regions with dense content. | Five region wrappers and five source-derived art scenes load through threaded `WorldRegionLoader`; all base LOD0/1/2 and terrain-collision batches import. `RegionPopulationComposer` is the live game population path; run #50309194282 verifies the current content inventory and latest region tests; the population catalog now has 38 enemy placements, 5 regional bosses, 13 NPCs and 5 merchants across the active-region roots. Gate entry, saved-position restore and shrine travel use distinct transactional spawn policies. | **Five base environments and five live actor populations pass headless integration tests; complete open-world content remains partial.** Detailed caves/dungeon interiors, authored buildings/interiors, town services/props, mechanisms/platforms, navigation meshes, patrol/wildlife placement, dense regional quest chains, spatial map/minimap, full playthrough and device streaming/performance acceptance remain. |
| 9. Character animation | Full locomotion, jump/fall/land, dodge/roll, weapon draw, six weapon attacks, charge, air combos, block/parry, hit/stagger/knockback, interaction, casting, victory/defeat and form transitions. | Four source hero rigs each import a 19-clip library; HeroAnimationDriver and combat/movement/ability action hooks exist. | **Partial.** Godot import tests pass, but animation playback/blending, weapon attachment, root/in-place motion, foot contact, upper-body layers, weapon-specific clips and complete finishers need runtime review. |
| 10. Combat | Responsive hit-window combat, six distinct weapon categories, combos, charged/sprint/jump/air attacks, dodge i-frames, guard, perfect parry, counters, hit-stop, trails, impact effects and boss mechanics. | C# combat supports six weapon styles, per-style combo/hit geometry and timing, charge, buffered sequence, dodge, blocking, perfect parry/stagger, bow ballistics and ability damage rules. Run #281 adds floating 3D hit/critical numbers, short camera impacts with reduced-shake accessibility scaling, and procedural event cues on confirmed contacts. | **Code/presentation partial; feel unverified.** Hit-stop, original weapon trails/VFX/audio, finishers, weapon sockets, timing/balance and Android touch responsiveness remain. |
| 11. Enemies and bosses | Ten enemy families with models/animations/AI/death behavior; five regional bosses with patterns, telegraphs, phases, arenas, weaknesses and rewards. | Ten C# enemy archetypes and five boss profiles are mapped to 10 enemy and 5 boss Blender-derived skinned FBXs; all 33 actor assets include the additional 13 NPCs and 5 merchants. Enemy scenes contain 16 clips each; boss scenes contain 19, including three signature pattern clips. All scenes pass the runtime visual adapter checks; the shared population composer spawns regional enemy/boss instances in all five regions. Run #281 adds a localized boss encounter banner and music/cue/camera feedback on phase change and defeat. | **Actor assets and live population integration verified; combat acceptance partial.** Individual AI behavior in real encounters, navigation/avoidance on final terrain, boss arena design, telegraph fairness, phase/reward balance, bespoke VFX/SFX and sustained gameplay/device testing remain. |
| 12. Four transformations | Four visually and mechanically distinct forms, unique moves/abilities and progression unlocks; never simple recolours. | Four original separate FBX forms; unlock, duration, costs, multipliers, model switching and generic entry/exit choreography exist. | **Partial.** Bespoke form-specific movesets, original unique animations, aura/VFX, audio, cinematic progression and device verification remain. |
| 13. Epic transformation cinematics | Four unique sequences with camera choreography, time/atmosphere response, body/armour change, energy gathering, shockwave, sound, final pose and safe skip/restore. | Run #281 adds four distinct transformation profiles with different auras, camera orbit/FOV, ring shockwaves, local light and bounded GPU particles; profile reveals call the original Blender/FBX signature clips. Sequence skip/restore is preserved. | **Partial, not complete.** Bespoke final animation graphs, art/armour change polish, time/weather response, unique authored VFX/audio, interruption QA and phone performance remain. |
| 14. Eight energy techniques | Spiral Core, Rift Blast, Shadow Flash, Earthbreaker, Astral Edge, Nova Burst, Celestial Spear, Void Impact; plus transformation ultimates, distinct mechanics, animations, effects, sounds and costs/cooldowns. | All eight source names/data and C# behavior branches exist. Run #75 passed after form/progression scaling, separate area centers, dash/invulnerability, forward-arc filtering, projectile pierce/knockback and visible delayed-impact telegraph were ported. | **Code behavior partial; presentation incomplete.** Bespoke ability VFX/audio, animation polish, balancing, mobile effects budgets and transformation-specific ultimates remain. |
| 15. RPG progression | XP, levels, attributes, skill points, six trees, equipment, weapons, armour, upgrades, inventory, resources, crafting, loot and meaningful skill effects. | C# progression now defines **30 linked skill nodes across six full trees** (five per tree): physical combat, weapon mastery, energy techniques, transformation mastery, defence and mobility. Effects include attack damage/speed, critical chance, stamina costs/regeneration, energy capacity/cost/regeneration, cooldowns, transformation damage/duration, damage mitigation, parry window, healing and dodge range/cooldown. Inventory, equipment, crafting, currency and save integration remain. | **Partial.** The six-branch/30-node skill graph and modifier hooks exist and pass graph/field smoke assertions. Full economic/loot progression, all in-world skill unlock/effect validation, balance curves and end-to-end mobile play acceptance remain. |
| 16. World interactivity | Working chests, keys/doors, levers, mechanisms, bridges, platforms, destructibles, traps, hazards, resources, healing objects, shrines, campfires, secret passages/rooms and meaningful traders/trainers/quest NPCs. | C# interaction systems and five-region location catalogues are present; 13 Blender-derived NPC rigs are imported, dialogue controllers attach original visuals, and `RegionPopulationComposer` instantiates region NPCs alongside enemies and bosses. Run #290 gives each dialogue a live 3D portrait viewport sourced from its original rig, Talk animation and localized typewriter reveal; all 13 original portrait scenes are checked in CI. | **Interaction systems and NPC population foundation verified; authored world-interaction content partial.** Five role-specific merchant actors load their skinned Blender rigs and 11 animation clips; ShopService opens. Complete stock/economy parity, service interiors, quest giver placements, chests/doors/levers/platforms/traps/secrets, full quest chains and end-to-end/touch QA remain. |
| 17. Day/night and atmosphere | Dawn through night, rain/fog/thunder/snow/blizzards/wind/ash/Rift storms, sky/clouds, particles, audio and surface response by region. | WorldAtmosphere and RegionalWeatherFx are attached to each region; tested GPU particles cover rain, snow/blizzard, volcanic ash/embers, Rift storm/eclipse, fog/toxic mist, wind and heat haze. Candidate worlds stay dormant until async commit; run #202 verifies bounded particle switching and active-region-only world time. | **Partial.** Original weather/thunder audio, sky/cloud polish, wet/snow/ash surface response, weather-driven gameplay hazards and Realme device visual/performance review remain. |
| 18. Android touch controls and HUD | Landscape/full screen, analogue joystick, touch camera, actions, lock-on, transform, interaction, safe area, left-handed layout, sensitivity, vibration, reduced shake, adjustable controls and premium HUD. | Multi-touch controls, joystick, camera drag/pinch, action buttons, left-handed/control scale settings and HUD panels exist in C#. | **Code foundation.** Real device touch conflicts, simultaneous multi-touch, safe areas/aspect ratios, accessibility and responsive layout remain untested on Android. |
| 19. Menu and presentation | Logo, Continue/New Game/Settings/Language/Credits, 3D presentation, animated transitions, menu sound, save slots and skippable opening cinematic. | Main menu now stages the original hero and Verdant Reach FBX in a moving 3D scene with five source lights/motes; the opening is a skippable 3D scene with camera choreography and five Arabic/English captions. Run #281 verifies import/build/tests. | **Partial.** Final original logo/branding, cinematic shot/asset polish, voiced story, transitions and audio mix remain. |
| 20. Graphics/materials/lighting | High-quality PBR/normal/metal/roughness/emission, terrain/vegetation/water/architecture/props, compressed/mipped textures, baked and limited real-time lighting, trails, magic, fire/weather VFX. | Existing mobile PBR material pipeline, five-biome tileable Albedo/Normal/ORM maps, ASTC compression checks, regional LODs, fog/glow, water and instanced wind-bent vegetation remain. Run #51790417719 configured StaticLightmaps/UV2 on static environment FBXs, reimported them and verified settings/UV overrides. | **Partial.** This is LightmapGI bake preparation only: no LightmapGIData bake or final baked-light visual approval is proven. Hand-authored high-resolution surface packs, final texture/UV art direction, reflection tuning, authored VFX and Realme device visual review remain. Forward+-only SDFGI/VoxelGI/SSR/volumetric fog remain disabled in Android Mobile. |
| 21. Audio and music | Original/licensed menu, region, combat, boss, transformation, weapon, impact, footsteps, weather, NPC, UI, victory/defeat sounds; separate music/SFX/ambience controls. | AudioManager has adaptive procedural score/ambience streams and event cues; each transformation has an individual activation cue. | **Partial.** Procedural cues/audio foundations are not final composed/licensed music, recorded SFX, voice acting, finished mix or device audio-lifecycle acceptance. |
| 22. Map/quests/fast travel | Five-region map, discovered-only landmarks/shrines/quests/locked areas/boss sites, shrine-gated fast travel and working objective tracker/minimap. | Five-region location catalogues, discovery/save state, transactional gate entry and shrine-gated travel are in Godot. Five additional bilingual outer POI map entries are discoverable; three older mine/observatory/ferry travel markers now target their authored Blender landmarks. Region entry resolves the candidate scene's authored spawn marker only after readiness; shrine travel preserves the exact selected shrine coordinate. | **Gameplay/state foundation verified; spatial content partial.** Final spatial/cartographic map, minimap, visible shrine/landmark models, interiors, boss-site content, complete five-region discovery loop and full playthrough remain. |
| 23. Arabic-first localization | Arabic default, correct shaping/RTL/punctuation/numbers/fonts, all UI/dialogue/tutorial/story translated, English option. | Arabic-first strings, locale switching and direction-aware UI foundations are present. Noto Sans Arabic variable font and its SIL OFL 1.1 licence are bundled; the generated mobile Theme loads it as `DefaultFont`, and run #51790417719 verifies the imported FontFile/Theme reference. | **Partial.** Physical-device Arabic shaping, ligatures, punctuation, mixed bidi/Arabic-Indic numerals, long-text wrapping, clipping, safe areas and full UI/dialogue/tutorial review on Realme X2 Pro remain open. |
| 24. Offline save system | Offline play and versioned saves for position, region, level/XP/attributes/skills, equipment/inventory/resources/quests/bosses/discoveries/forms/settings, atomic writes/backups/recovery and lifecycle safety. | Three save slots, checksummed/backup writes, and migration DTOs for Unity save schemas v1–v8 exist. Run #225 imports a real-shape schema-v8 fixture through `SaveService.LoadSlot`, verifies player/progression/inventory/equipment/quests/world objects/settings and then reloads the newly written Godot envelope. Quest pre-acceptance signal history also survives an actual disk roundtrip; legacy shrine activation is reconstructed from discovered shrine locations. | **Code/CI partial.** A full schema-v8 JSON fixture is now being run through the actual migration path; process-kill/restart, corrupt-backup recovery and Android lifecycle/device acceptance remain. |
| 25. Mobile performance, 60 FPS target | 16.67 ms target frame budget, three quality presets, scalable render/shadow/texture/view/particle settings, LOD/HLOD/culling/instancing/pooling/streaming, diagnostics and sustained thermal/memory/battery profiling. | Four quality presets, render-scale/FPS/shadow/LOD controls, object pooling, distance-scaled AI and opt-in FPS/frame-time/engine-monitor diagnostics exist. The regional foliage instance density now rebuilds at runtime when the selected quality preset changes. | **Target only, not measured.** No Realme X2 Pro GPU/CPU frame time, sustained FPS, thermal, memory, battery, load-stutter or long-session crash acceptance exists. |
| 26. Project architecture | Separate modular systems for bootstrap, player, camera, animation, combat, weapons, AI, bosses, forms, abilities, resources, RPG, quests, world, NPCs, UI, audio, localization, save/settings/performance; pooling and separated editor/runtime tooling. | Godot C# services and actors are separated by system; pool, diagnostics and test runner exist. Godot .NET compiles. | **Partial.** Remaining Unity runtime modules and nine editor tools need a class-by-class port ledger; avoid monolithic scripts; test lifecycle and dependencies. |
| 27. Android/cloud workflow and deliverables | Phone-only workflow, cloud source validation/compile/import/test, genuine ARM64 APK, later secure Release APK/AAB, artifact integrity and protected signing; never guess tooling or spend without permission. | No-APK GitHub source validation run #51790417719 passed build, import and 326/0 gameplay/save tests. Android export has no automatic push/PR trigger and is blocked by 17 explicit release gates. Historical APKs are test evidence only. | **Delivery remains locked.** No new APK was exported or delivered. Content, full source parity, final art, LightmapGI bake/visual review, full gameplay, localization, Realme device performance and QA still require acceptance before an APK. |
| 28. Roadmap | Nine testable phases from foundation through gameplay, first region, transformations, progression, five-region expansion, polish and final Android delivery. | Godot project foundation and multiple gameplay systems are in place; acceptance tracker separates source/CI/device gates. | **Phases 1–9 not accepted as complete.** Follow gates in order; one successful APK is not a complete open-world game. |
| 29. QA checklist | Launch/menu/new/continue, movement/camera/touch, combat/weapons/AI/bosses/forms/skills/equipment/quests/interactions/discovery/travel/save/Arabic/settings/audio/pause/lifecycle/crash/assets/performance; maintain real bug list. | C# smoke tests, Godot resource import, Android package checks, quality gates and known-issues/build history exist. | **CI smoke verified.** Interactive playthrough, real-device test, Arabic visual audit, Android lifecycle, no-missing-assets and measured performance remain pending. |
| 30. Strict non-negotiable rules | No fabricated APIs, beta tools, broken dependencies, untested merges, fake 60 FPS, placeholder-as-production art, decorative buttons, scope reduction, paid services or secret leaks. | C# and CI evidence, source/asset preservation rules, draft PR #2 and explicit no-fabricated-art policy are documented. | **Process is active.** Keep PR draft until review; don't label any unverified feature complete; no generated replacement assets or paid workarounds. The Unity-only prohibition on Godot is superseded by the owner's later explicit engine-switch decision. |
| 31. First action | Verify tools/repository/toolchain, create project/CI/validation scene, compile, produce and verify first test APK, then begin the full roadmap. | Repository exists; Godot 4.8 Mono/C# project and Android workflow exist; run #75 has a real ARM64 debug APK with passing C# suite. | **Foundation actions completed.** Full production scope, device acceptance and release remain. |

## Current migration inventory

- Original Unity runtime files preserved: **86 C# scripts**.
- Original Unity Editor tools preserved: **9 C# scripts**.
- Current Godot scripts on `feature/aaa-animation-tree-and-four-tier-mobile-quality`: **72 C# files** (68 under godot/Scripts and 4 editor add-on files) at the 2026-12-18 snapshot. This is a file count only, not proof that all Unity behaviors have parity. This is not a claim that all 86 Unity scripts have one-to-one complete Godot equivalents.
- Original FBX assets preserved: **8** — four hero transformation models, Verdant Reach LOD0/1/2, and its separate terrain collision FBX.
- Original Blender .blend, generator and manifest remain in the repository; the migration does not run the generator or overwrite the originals.
- The current Godot tree contains 73 FBX resources: four hero forms, 33 rigged actors, 20 baseline region environment/collision resources and 16 additive AAA region copies for the four expanded regions. Base-form hero art, final visual polish, interiors/POI props and audio remain incomplete.
- Unity runtime source remains at Assets/EchoesOfTheRift/ as the behavior reference. Editor-specific Unity APIs are adapted to Godot editor tools/CI; they are not copied into gameplay assemblies.

## Historical source-only verification (2026-12-16; no APK)

- GitHub Actions source-validation run #14: https://github.com/dockit9-ux/create-the-game-here/actions/runs/49888594695
- Python repository suite: **240 passed**.
- Godot 4.8 Mono / .NET 10 solution build: passed.
- Godot resource import: passed.
- C# gameplay/save smoke suite: **141 passed / 0 failed**.
- Final workflow step confirmed no Android APK was packaged.
- This is source and engine validation only; it does not establish complete gameplay, art/content parity, physical-device compatibility or AAA acceptance.

## Historical Android build evidence (run #94; not a completed-game delivery)

- Godot Actions run #94: https://github.com/dockit9-ux/create-the-game-here/actions/runs/49340634757
- .NET solution build: passed.
- Godot resource import: passed.
- C# and save-system smoke suite: **131 passed / 0 failed**.
- Android ARM64 debug APK: **47,074,829 bytes**.
- APK SHA-256: 06e2dc61e52df3d9cc949400ec62086d892d6cf1fcd6480dd944777ffb6ad050.
- ZIP integrity: passed; AndroidManifest.xml, arm64-v8a native library and assets/.godot/mono/publish/arm64/EchoesOfTheRift.dll verified.
- Archive audit: exactly 8 imported original art FBX resources (four hero forms, Verdant Reach LOD0/1/2 and collision); no enemy/boss/NPC models, no other four region art, and no music/SFX assets were found in the APK. The two enemy/boss scene files use capsule meshes, but WorldBuilder deliberately does not spawn them as stand-ins.
- Test APK only. Realme X2 Pro installation, runtime gameplay, sustained performance, heat, battery and lifecycle remain untested.
- Godot reported a missing project icon and a headless EditorSettings ADB shutdown setting message. They did not fail run #75; final original game logo/icon and workflow warning cleanup remain open.

## Hard blockers and remaining production acceptance

1. Final character art: the 33 enemy/boss/NPC/merchant FBX rigs are now integrated, but base-form hero art, unique facial/secondary motion, bespoke combat animation graphs, refined PBR/UV/materials, expressive silhouettes, final VFX and artistic review are still required. Do not equate a rig or passing import test with final AAA visual acceptance.
2. Full open world: five base environments and five live actor populations now exist, but authored caves/dungeon interiors, complete village/shop interiors, POI props, secret rooms, traversal/platform mechanisms, wildlife, navmeshes, patrol routes, regional quest loops and full playthrough remain.
3. Animation/presentation: verify the four imported hero clip libraries in gameplay; author distinct six-weapon movesets, four cinematic transformations, boss-specific animations and all ability VFX/SFX.
4. Gameplay parity: complete the remaining Unity C# source-to-Godot comparison, especially every world interaction, crafting/shop session, map/streaming, target selection, save compatibility and UI screen.
5. Localization/audio: Arabic shaping/fonts/long dialogue, original/licensed audio content and complete event routing.
6. Device performance and QA: install on the Realme X2 Pro / Android 11, test controls and every gameplay loop, then capture sustained CPU/GPU frame time, FPS, memory, thermal, battery and crashes.
7. Release: only after content and QA gates pass, configure secure release signing and AAB/APK workflow. Current artifacts are debug/test APKs only.

No completion percentage or AAA-complete claim is assigned from file counts or CI alone. The original prompt's full creative scope remains active.

## Run #135 source-only validation and five-region actor population (no APK)

- Godot Actions [run #135](https://github.com/dockit9-ux/create-the-game-here/actions/runs/49903643634), commit `6775eb77`: **240 Python tests passed**, Godot 4.8 Mono/.NET 10 solution build passed, resource import passed, **201 Godot C# tests passed / 0 failed**.
- Godot generated 4 hero scenes, 5 region art scenes and all 33 rigged actor scenes (10 enemies, 5 bosses, 13 NPCs). The runtime adapter checked skinned meshes and the required animations and played each required clip.
- The same `RegionPopulationComposer` used by `WorldBuilder` spawned the catalogued rigged enemies, active boss and NPCs successfully in all five region roots.
- The workflow's all-33-scene assertion and final no-APK assertion both passed.
- A non-fatal headless shutdown diagnostic remains: Godot reports cached Renderer/Jolt resources/RIDs in use at exit, and the headless editor queries an uninitialized ADB shutdown setting. The gameplay tests still exit successfully; this is tracked for CI cleanup, not presented as a gameplay pass/fail.
- Original Blender master validation and separate region/actor derivative generation passed earlier workflows; source master hashes remained unchanged.

## Run #95 source-only validation and five-region integration (historical)

- Godot Actions [run #95](https://github.com/dockit9-ux/create-the-game-here/actions/runs/49898649499), commit `81d7120c`: **240 Python tests passed**, .NET 10/Godot 4.8 C# solution build passed, Godot resource import passed, and **161 Godot C# tests passed / 0 failed**.
- Godot generated and validated four hero scenes plus five regional art scenes. For each of the four new region scenes, CI found 4 geometry nodes, 1 StaticBody3D, 1 CollisionShape3D and LOD0/1/2; the all-five-region asset/scene assertion passed.
- Transaction tests confirm gate entry requests the authored spawn point without mutating the saved region, while fast travel preserves the selected shrine coordinate and does not mutate save state before the loader commits.
- The final workflow assertion confirms no Android APK was packaged.
- Blender 5.2.5 read-only source verification [run #1](https://github.com/dockit9-ux/create-the-game-here/actions/runs/49896339033) passed; the original master `.blend` files remained byte-identical. The additive four-region Blender expansion was verified in [run #1](https://github.com/dockit9-ux/create-the-game-here/actions/runs/49896252807).

## Run #94 content-size explanation (historical physical package audit)

The 47.07 MB APK is a historical Godot/.NET ARM64 debug package, not a measurement of final content volume. Its archive audit reflects the earlier run-94 package only: eight imported hero/Verdant art resources, no additional regions, no enemy/boss/NPC assets and no game audio. The 16 region FBXs and 33 rigged actor FBXs were added later and validated in source-only workflows (#95 and #135); they were never packaged. Run #135 verified live populations in all five source-derived region roots, but this does not certify a complete open world or device performance.

## Run #173 source-only validation, 33 rigged actors and five live shopkeepers (2026-12-17)

- Godot Actions [run #173](https://github.com/dockit9-ux/create-the-game-here/actions/runs/50006223035), commit `bbaeb3eb`: 240 Python tests passed, Godot 4.8 Mono/.NET 10 build passed, resource import and derived-scene generation passed, and 201 Godot C# tests passed / 0 failed.
- Godot generated 4 hero scenes, 5 region art scenes and 33 actor scenes: 10 enemies, 5 bosses, 13 NPCs and 5 merchants. Every actor import passed the 20-bone, skinned-mesh and required-animation checks; merchants have 11 clips including Trade, Present_Goods and Restock.
- All five live region populations passed: 30 enemy spawns, 5 active regional bosses, 13 NPCs and 5 shopkeepers. Each region has one tested merchant using its original skinned model. Each expansion region scene contains original LOD0/1/2 and terrain collision.
- Blender 5.2.5 cloud run [#7](https://github.com/dockit9-ux/create-the-game-here/actions/runs/50004730793) generated and hash-validated 16 regional FBXs and 33 actor FBXs in derivative Blender sources. The original master Blender source and original eight FBXs remained hash-verified and unchanged.
- The final CI assertion confirmed no APK was exported. This verifies source, import and headless composition—not final AAA visual quality, complete narrative, real-device behavior or sustained performance.

## Run #202 — active-region weather and five side-quest gameplay loops (2026-12-17)

- Godot no-APK validation [run #202](https://github.com/dockit9-ux/create-the-game-here/actions/runs/50037121420) passed on commit `d509c5b4`: 240 Python tests, Godot 4.8/.NET 10 build, resource import and **207 Godot C# tests / 0 failures**.
- All five new regional side quests completed via their world event signals and each reward was claimed. The Alen quest test additionally covers a cave discovered before accepting the quest, so the saved discovery is reconciled and the player is not soft-locked.
- GPU weather profiles for rain, snow, blizzard, ash/embers, Rift storm/eclipse, fog/toxic mist, wind and heat haze are integrated with region runtime composition. CI switched rain, snow, Rift storm and clear profiles and checked particle budgets.
- During asynchronous region transitions, candidate worlds keep their weather emitters dormant and do not advance shared world time; the newly committed world becomes the sole active atmosphere/weather driver.
- The no-APK assertion passed. The headless test process still reports renderer/Jolt resource cleanup diagnostics on shutdown; these are non-fatal teardown issues, not accepted performance or memory measurements.
- Weather effects are presentation foundations, not final AAA visual approval. Original weather audio, surface response, full visual polish and real-device review remain open.

## Run #212 — persistent quest-event history and disk-save regression (2026-12-17)

- Godot no-APK validation [run #212](https://github.com/dockit9-ux/create-the-game-here/actions/runs/50039504459), commit `9ea31acd`: **240 Python tests**, Godot 4.8 Mono/.NET 10 build, complete resource import, and **209 Godot C# tests / 0 failures**. The no-APK assertion passed.
- `QuestService` now records world-event signal history even when no quest is active, initializes newly accepted objectives from that history, backfills one-shot location/mechanism events from legacy world state, and persists the history in `QuestSnapshot`.
- The five regional side quests passed with pre-acceptance events. CI also passed `pre_quest_world_signal_history_survives_quest_snapshot_save_restore` and `disk_save_roundtrip_preserves_world_signals_completed_before_quest_acceptance`.
- Signal-history changes request the existing debounced SaveService autosave. This closes the regression where events completed before a quest giver conversation were lost on acceptance or restart.
- Exact Godot headless EditorSettings messages for `export/android/android_sdk_path` and `export/android/shutdown_adb_on_exit` are now the only whitelisted import-shutdown diagnostics; all other `ERROR:` lines remain fatal. No APK was exported.
- This is source/save/test evidence, not full story completion, final art acceptance or device QA. Old Unity save formats cannot reconstruct arbitrary event totals they never stored; safe shrine/location/mechanism state is backfilled where available.

## Run #225 — real Unity schema-v8 fixture migration (2026-12-17)

- Godot no-APK validation [run #225](https://github.com/dockit9-ux/create-the-game-here/actions/runs/50043075542), commit `e99b968f`: **240 Python tests**, Godot 4.8 Mono/.NET 10 build, resource import, and **211 Godot C# tests / 0 failures**. The no-APK assertion passed.
- Added `godot/tests/fixtures/unity_save_schema_v8_full.json`, a representative Unity `GameSaveData` schema-v8 fixture using the original field names and nested Vector3/Quaternion, inventory-stack, upgrade and quest-objective structures.
- A Godot test now writes the fixture to an isolated legacy slot path, calls the real `SaveService.LoadSlot(3)` migration path, verifies player position/rotation, level/XP/attributes, exact saved Health/Energy/Stamina, weapon/armour upgrades, inventory, 30-node skill IDs, transformation unlocks, active/completed quests, defeated bosses, discovered regions/locations, shrine travel activation, persistent world flags and mobile settings.
- The same test confirms the source legacy file is retained, a new checksummed Godot envelope is written, and the converted slot can be loaded again. It backs up and restores any pre-existing test paths and all live service snapshots after the test.
- The fixture exposed that equipment/skill maximum recalculation could inadvertently heal/refill a legacy player during migration. `ImportUnitySave` now recalculates maximum resources then restores the exact saved absolute Health/Energy/Stamina values, clamped only by the resulting maximums.
- This remains a headless regression test, not proof of Android process-kill, cloud backup or long-session lifecycle acceptance. No APK was exported.

## Enforced per-file source parity gate (2026-12-17)

- `godot/metadata/unity_source_parity.json` inventories every preserved Unity runtime C# script and every Unity Editor C# tool individually: **86 runtime files and 9 editor tools**.
- Each inventory row records a concrete Godot destination, an honest `partial`/`pending` state, a parity note and a required next action. A destination mapping is explicitly **not** accepted behavioral parity.
- `godot/tools/validate_source_parity.py` compares the manifest against the live Unity source tree, rejects duplicate or omitted source files, checks every mapped Godot destination, requires evidence before an item can be accepted, and prevents the release manifest from claiming source parity while any item remains open.
- `.github/workflows/godot-source-validation.yml` runs this audit as part of the normal source-only CI. It does not export an APK.
- At this checkpoint, **0/86 runtime files and 0/9 editor tools are accepted as complete parity**. The mapped items remain partial until each behavior and its edge cases are tested. Existing 16 final release gates remain locked.


## Run #281 — cinematic/audio/feedback integration (2026-12-17)

- [Godot no-APK run #281](https://github.com/dockit9-ux/create-the-game-here/actions/runs/50066935406), commit `f113f5c1`: 240 Python tests, Godot 4.8 Mono/.NET 10 build, complete resource import, **218 Godot C# tests / 0 failures**, and explicit no-APK assertion all passed.
- Menu, opening, four transformation profiles, adaptive procedural audio, damage/critical feedback, camera-impact accessibility and boss encounter/phase presentation were extended without replacing original Blender/FBX hero or region assets.
- The 15-cue audio library is procedurally generated at runtime and is a tested foundation, not a final recorded/composed soundtrack or voice-over package.
- This does not finish the original master prompt. The per-file audit remains 0/86 Unity runtime and 0/9 Unity Editor tools accepted as full behavioral parity; all 16 release gates remain false. Detailed final models/materials/animation, world interiors and props, story arcs, complete authored audio/VFX, full playthrough, Arabic/mobile visual review, sustained Realme X2 Pro performance and final QA remain open. No APK was exported.


## Run #290 — pause-safe dialogue presentation and original 3D NPC portraits (2026-12-17)

- [Godot no-APK run #290](https://github.com/dockit9-ux/create-the-game-here/actions/runs/50069657082), commit `6d8b0c3a`: 240 Python tests, Godot 4.8 Mono/.NET 10 build, complete resource import, **220 Godot C# tests / 0 failures**, source-parity audit and final no-APK assertion passed.
- NPC Arabic/English dialogue now reveals text progressively while the world is paused. The first tap completes the sentence; the next tap advances the conversation. Quest-choice/result states remain immediate.
- Each conversation optionally renders its actual original skinned NPC scene in a dedicated SubViewport with a portrait camera, lighting and Talk animation. Missing originals do not produce a replacement mesh or icon; the UI simply omits the portrait.
- The new test verifies all 13 catalogue NPC portrait scenes exist. It does not replace visual review on phone for camera crop, skin/face animation, Arabic shaping, viewport cost, safe areas or touch reachability.
- This is dialogue presentation polish, not story completion. Voice acting, full story/side-quest branches, environmental storytelling, complete NPC services and final cinematics remain pending. Per-file Unity behavioral parity remains 0/86 runtime and 0/9 editor; all 16 release gates remain false. No APK was exported.

## Run #50309194282 — expanded regions, mobile PBR, streamed foliage and async persistence (2026-12-18)

- Godot source validation [run #50309194282](https://github.com/dockit9-ux/create-the-game-here/actions/runs/50309194282), commit `502fd346`: source parity audit, .NET 10/Godot 4.8 build, complete imported-asset gate and **260 Godot C# tests / 0 failures** passed. The workflow explicitly confirms no APK was packaged.
- Blender expansion [run #50307549795](https://github.com/dockit9-ux/create-the-game-here/actions/runs/50307549795) generated 16 additive FBX exports from Blender 5.2.5 for four 112 m × 112 m secondary regions, with LOD0/1/2 and a terrain-collision export per region. All 11 protected original Blender/FBX assets remained byte-identical.
- Eight authored outer landmarks, branching routes, five additional bilingual map records and eight additional enemy placements are integrated. Population totals are now 38 enemy placements, five bosses, 13 NPCs and five merchants.
- Imported region surfaces receive deterministic tileable 256×256 Albedo/Normal/ORM map sets. CI confirms ASTC 6×6 color/ORM and ASTC 4×4 normal maps across all biome terrain/foliage families.
- Regional vegetation builds live MultiMesh chunks from WorkerThreadPool-produced transforms and responds to Low → Ultra quality changes by discarding stale generations and rebuilding density. SaveService now serializes and durably writes snapshots on a worker after main-thread capture; async save/restore smoke tests pass.
- These are code/import/runtime smoke results, not final AAA or device acceptance. Headless shutdown still emits ObjectDB/RendererDummy/RID cleanup diagnostics. Physical Realme X2 Pro FPS/frametime/thermal/memory/battery/touch/lifecycle testing, detailed interiors, navigation/wildlife, story completion, final hero/animation/art/audio and the 86/9 source parity audit remain open. All 16 final Android release gates remain false; no APK was exported.



## Android visual/open-world streaming addendum (2026-12-18)

- The photo/video references supplied for this milestone define two targets: a dense, living forest with tree/grass silhouettes, wind, atmospheric depth and reflective water; and a dark-fantasy ruined citadel with a monumental Rift portal, layered architecture, fog and cinematic lighting. These are visual targets, not evidence that current assets already meet them.
- Existing Godot Mobile foundations include map-backed biome PBR textures, triplanar terrain, mobile water and foliage shaders, procedural sky/cloud layers, regional weather particles, four mobile quality tiers, dynamic-resolution logic and a layered hero AnimationTree with upper-body action blending and two-bone foot-placement setup.
- A true LOD0 streaming path was added for Ember Scar, Frostveil, Drowned Mire and Hollow Citadel. Each 4×4 grid is generated as 16 separate Blender FBX cells; resident region scenes retain LOD1/LOD2 HLOD. Runtime requests are asynchronous, distance priority is calculated on WorkerThreadPool from immutable value snapshots, and PackedScene instantiation remains on the main thread.
- Cell meshes now export with object origins at their own centres and local-space vertices, fixing the previous all-at-origin pivot arrangement.
- Source run #678 confirms the updated C# solution compiles and source-parity/Python checks pass, but it predates the generated chunk assets and therefore skipped Godot resource import and its C# engine suite. Blender run #25 passed all 80 asset checks and preserved all 11 original source hashes. The next source validation must import all 64 chunk scenes and pass the added runtime assertions.
- The project remains incomplete against AAA acceptance: base-form hero art, final character anatomy/materials/faces, full animation/IK, dense forest species and world props, detailed interiors/dungeons, baked navigation, complete narrative/quest loops, composed music/voice/SFX and physical Android visual/performance tests remain open. All 17 release gates remain locked and no APK is authorized yet.


## Mobile forest and biome canopy streaming (2026-12-18)

- Every region now attaches a dedicated `RegionalCanopyStreamer` beside the ground-cover streamer. It produces deterministic biome-specific tree transforms on WorkerThreadPool and uploads trunk/canopy MultiMeshes on the main thread.
- Broadleaf regions use five layered canopy clusters per tree; Frostveil uses four tapered evergreen tiers; Ember Scar and Hollow Citadel use sparser biome palettes; Drowned Mire uses wet broadleaf forms.
- The four Android quality tiers scale near/mid/far tree budgets. Changes to settings invalidate old worker generations, unload stale tree cells and rebuild only the active region. Canopy meshes share the bounded GPU foliage-wind shader and the existing weather controller updates their wind parameters.
- Tree placement rejects invalid terrain slopes and keeps the Verdant shrine, gate, river/bridge corridor and the expanded biomes' authored paths/landmark footprints clear. Authored region meshes remain the far-field HLOD.
- This is a runtime density and silhouette layer, not a claim of final photorealistic tree art. Artist-authored species, detailed bark/leaf texture sets, physical trunk collision, baked occlusion, target-device shadow quality and sustained Android performance still require acceptance.


## Regional LOD acceptance update (2026-12-18)

The acceptance contract now matches the intended scene architecture. Each expanded region's resident scene keeps LOD1 and LOD2 HLOD plus its original terrain collision. LOD0 is stored as 16 separate spatial PackedScenes and must be catalogued as a complete 4x4 batch. This avoids forcing the monolithic LOD0 mesh into memory while the streamed near-field cells are active.


## Rig-attached hero detail pass (2026-12-18)

- A runtime-only visual layer is attached to the imported hero's original Skeleton3D with BoneAttachment3D. It adds face/eye components, collar and chest sigils, shoulder armour, forearm and shin guards, segmented waist panels and a cloth mantle.
- The mantle is a 10x10 mesh surface animated with a sampler-free spatial shader on the GPU. Each transformation form has an independent palette and mantle silhouette/length.
- The original Blender FBX, skin, AnimationPlayer clip library, AnimationTree, upper-body action mask and foot IK remain authoritative. The extra detail is added after the original tree is bound and performs no CPU per-vertex updates.
- This is a mobile-cost visual enhancement layer, not a final replacement for sculpted hero meshes, facial capture or physical-device acceptance.


## Runtime canopy PBR material binding (2026-12-18)

- Dynamic tree trunks and crowns now use the same cached per-biome PBR texture factory as imported world materials: tileable albedo, normal maps and ORM packing (AO red, roughness green, metallic blue), with mipmaps and ASTC/ETC2 fallback.
- Bark uses a separate low-amplitude wind response, near-zero metallic and higher roughness; broadleaf and conifer canopies retain stronger wind motion and their own translucency settings. Tree instances supply phase and wetness through MultiMesh custom data.
- Texture sets are cached by biome and material family. Device memory, compression support and shader cost still require Android profiling.


## Ground-cover PBR binding (2026-12-18)

The dynamic grass and wildflower MultiMeshes now use the cached biome foliage map set instead of a flat shader tint: tileable albedo, tangent normal and packed ORM, with separate ground-cover/flower roughness, translucency and wind response. The map factory remains shared with the dynamic canopy and imported world materials, avoiding duplicate texture generation per cell.


## Ambient wildlife and biome bird ecology (2026-12-18)

- Every region now receives a dedicated RegionalWildlifeStreamer alongside ground cover and canopy. The current ambient fauna layer is one bird flock per active region, with distinct silhouettes/colors and species identifiers: canopy swifts, ash kites, frost gulls, marsh herons and Rift crows.
- The flock is a single MultiMesh draw call with per-instance colour/phase and GPU vertex-wing animation. Its V formation follows a smooth orbit around the player at a terrain-relative altitude; weather changes altitude, flight path speed and wing cadence.
- Low/Medium/High/Ultra tiers cap the number of visible birds from 2–14. The flock is non-physical (no collision bodies, navigation agents or per-bird Nodes), is hidden when its region is not committed and rebuilds on quality changes.
- This is ambient aerial wildlife, not a complete animal ecosystem. Ground mammals, predators/prey interactions, flocking AI, nests, animal quests and recorded animal calls remain future acceptance items; the flock's appearance and visual distance need Android device review.


## Ambient bird-call synthesis (2026-12-18)

A small set of original procedural chirps now mixes directly into the regional Ambience stream. The five biomes use distinct frequency profiles; severe weather suppresses call frequency and loudness. The layer reuses the existing AudioStreamGenerator and Ambience gain, so it adds no audio player per flock or bird. This is a procedural ambience foundation, not final recorded wildlife audio or voice performance.


## Regional tree silhouette pass (2026-12-18)

- Each streamed canopy cell now draws separate MultiMesh batches for trunk, secondary branches and crown. Radial branch ellipsoids vary by biome and use the cached biome bark PBR texture set.
- Broadleaf crowns use six higher-resolution overlapping foliage clusters; Frostveil retains four tapered evergreen tiers. Branch counts are 4–6 per tree by region; existing Low/Medium/High/Ultra tree budgets still control the total instance count.
- The change adds visible branching silhouettes without one Node or draw call per branch. Tree transforms remain deterministic, worker-prepared and main-thread uploaded; wind, region culling and quality rebuild behaviour remain intact.
- This is a procedural mobile forest improvement, not a substitute for final authored species assets, scan-quality bark, physical tree collision or on-device thermal/visual approval.


## Drowned Mire settlement interior dressing (2026-12-18)

- The six Mire stilt huts and four Reedwater Landing huts in the additive Blender region expansion now use split wall segments with a real doorway gap, an open rear window, door frames and deliberately ajar leaves. The old single solid wall cubes are removed only from the new appended expansion collection.
- Each room receives a work table, bench, shelf, supply chest, woven mat, hanging lantern, ceramic vessels and drying bundles, with small variations across all ten huts. Existing stilt platforms, posts, roofs and boardwalks are kept.
- Blender 5.2.5 must regenerate the 80 additive FBX outputs and validate all 64 spatial LOD0 chunks; Godot import and visual/device review remain pending. These are visual interior meshes; building collision and navigation/pathing remain independent acceptance requirements.


## Hero cloth and weather integration refinement (2026-12-19)

The Blender hero already contains eyes, brow/crest, jawguard, chestplate/core, belt, shoulder plates, forearm bracers, greaves, boots, weapon and form ornaments. The Godot additive layer now adds only a vertical back mantle and a five-panel hanging waist mantle attached to Chest/Hips. Both use four form palettes and GPU vertex wind. The separate `hero_cloth_wind` group receives the active region's wind vector/gust at the existing low update rate and does not inherit foliage's player self-bend effect.


## Drowned Mire building collision (2026-12-19)

- The existing Drowned Mire terrain-collider FBX now also carries simplified static collision for the six village huts and four Reedwater Landing huts: walls, doorway/window frames, open door leaves, platforms, stilts, roofs, dock and timber boardwalk planks. Doors/windows remain genuine gaps; furniture and lanterns remain visual-only.
- The output remains the same manifest-listed terrain-collider asset, so the 80-FBX region contract does not grow. A custom component count is embedded in the FBX and copied to Godot metadata during import. TestRunner requires at least 100 architecture components plus actual StaticBody3D and CollisionShape3D nodes.
- This is static collision, not a baked NavigationMesh or complete NPC path planning. Navmesh traversal and Android physical play remain open.


### Blender collision join correction

Run #27 exposed a Blender view-layer lookup issue: copied collision objects were linked under temporary names and renamed afterward, so `join_region_meshes()` could not find them in the active view layer. The final names are now assigned before linking, the view layer is updated, and missing collision objects are reported before the join. The failed run created no accepted asset commit; the next Blender run must prove the collision piece count and protected source hashes.


## Static architecture collision coverage for the expanded regions (2026-12-19)

All four expanded biome collision FBXs now combine their terrain with an allowlisted static-architecture mesh. Major structures and traversal surfaces are included while vegetation, water, crystal/rune/portal effects, furniture and small décor are excluded. Component minimums (50 Ember / 70 Frostveil / 100 Drowned Mire / 80 Hollow Citadel) are asserted by the Blender workflow; Godot reads the FBX user metadata, creates static trimesh collision and the headless runtime test instantiates every regional collision PackedScene to verify bodies and shapes. This does not establish navmesh baking or prove NPC navigation, and does not replace physical-device traversal testing.


## FBX collision metadata compatibility hardening (2026-12-19)

Blender collision objects encode component count/minimum both as custom properties and in their imported node names (`_ARCHn_MINm`). Godot reads either representation. Runtime acceptance counts StaticBody3D and CollisionShape3D from the imported PackedScene.SceneState and checks root acceptance metadata. This is a compatibility path for differences in FBX user-property preservation; the collision remains one combined static collider asset per expanded region.


## Imported collision scene ownership fix (2026-12-19)

Godot post-import-created children are now assigned the imported scene root as Owner after parenting. The imported MeshInstance3D is assigned the root as Owner if it had none; added StaticBody3D and its CollisionShape3D both receive Owner=root. This is required for the nodes to be serialized in the imported PackedScene rather than existing only during the post-import callback.


## Collision persistence acceptance result (2026-12-19)

Run #706 confirmed the four regional terrain+architecture collision PackedScenes persist one StaticBody3D and CollisionShape3D each. Accepted imported counts were Ember 141/50, Frostveil 121/70, Drowned Mire 139/100 and Hollow Citadel 125/80. The persistence bug was caused by import-created nodes lacking Owner=root; setting Owner after parenting makes them serialize in the scene.

The same run passed 355 Python source tests, Godot 4.8 C# compilation, full 80-FBX validation/import and 268 gameplay/save smoke assertions. Headless shutdown still reports 1,588 ObjectDB instances, 90 scene-cull RIDs, 352 dummy materials, 33 dummy meshes and 2 dummy shaders leaked. This exact count also appeared on run #699 before the new collision work, so it is a pre-existing unresolved CI resource warning rather than a newly introduced collision-node issue. It is not accepted as zero memory leaks; target Android profiling remains required.


## Regional navigation mesh and enemy pathfinding (2026-12-19)

- Added a `NavigationRegion3D` wrapper around each imported region art root. Its `NavigationMesh` parses only layer-1 `StaticBody3D` collision (not visual LOD meshes, GPU foliage, particles or actors), with a 0.42 m agent radius, 1.82 m height, 0.40 m climb and 43-degree slope limit.
- Navigation baking runs asynchronously during the existing region-load candidate phase. `WorldBuilder.EnvironmentReady` remains false until the bake contains polygons and both NavigationServer region/map iteration IDs have synchronized. A failed/empty navigation surface fails the region load instead of allowing NPCs/enemies to silently run without navigation.
- The existing `NavigationAgent3D` in each enemy scene now receives live destinations for ground-based chase, ranged retreat, patrol and roaming. Each physics step follows `GetNextPathPosition()` and retains local raycast avoidance as a fallback while the navigation map is unavailable or a corridor is missing. Flying archetypes retain their direct 3D steering.
- The TestRunner includes a real static-floor bake and NavigationServer path query. This is not yet acceptance for authored ramp/stair links, disconnected interiors, NPC schedule routes or performance on Realme X2 Pro; those remain separate runtime/device requirements.


### Navigation iteration binding correction

The first navigation integration compile run caught a C# binding-type mismatch: Godot 4.8 exposes map/region iteration IDs as unsigned integers. Both local variables now use `uint`. The previous run stopped before import and no gameplay path test was accepted.


### Nav bake/path acceptance refinement (2026-12-19)

The first headless path test did not pass, so a navigation mesh is not yet accepted. It now projects test endpoints onto the synchronized map before requesting a route, logs polygon count/map-region iterations/path length and uses voxel-aligned Recast values (0.50 m radius, 2.00 m height, 0.25 m climb; 0.50 m cell, 0.25 m cell height). The region builder uses the same profile to avoid Recast's rounding warnings.


### NavigationServer map registration investigation (2026-12-19)

Run #710's resource bake did create two polygons, but map/region IDs being nonzero did not prove the region had been registered with the queried map: closest-point queries returned zero vectors and no route. The builder now explicitly binds each NavigationRegion3D to the active World3D.NavigationMap. The next runtime test additionally requires its RID to be returned by MapGetRegions and records region/map closest point results and a random point before path acceptance.


### Navigation test harness compile correction

The map-registration diagnostic now reads the active world map from `region.GetWorld3D()`, since TestRunner itself inherits Node rather than Node3D. No runtime path acceptance from run #711.


### Navigation map rasterizer cell profile correction (2026-12-19)

Run #712 proved the region itself had a baked floor and was registered, but world-map queries returned no surface. Godot's 4.8 NavigationServer docs state the map cell size/height must match all uploaded NavigationMeshes. The active World3D map is now explicitly configured to the common .50 m / .25 m cell profile before the NavigationRegion3D is registered. All five region builders share this profile; the next runtime test must verify map-level closest points and a valid path before acceptance.


### Explicit active navigation map setting

After #713, cell dimensions and region registration were verified, but map queries remained empty while direct region queries found the mesh. The builder/test now explicitly mark the World3D NavigationMap active before the region contributes to it. Next runtime acceptance requires MapIsActive=true, nonzero map closest/random points and a nonempty path.


### Navigation region enable and layer verification

The next diagnostic iteration explicitly enables the region and sets server-side navigation layers to 1, then checks those values and queries region random point, map owner RID and map up vector. Map-level route acceptance has not yet passed; no agent navigation is claimed complete until it does.


## Run #51790417719 — campaign finale, regional outcome dialogue and Arabic font (2026-12-25)

- Active branch: `feature/aaa-main-campaign-five-region-arc`, commit `880b39abe01d14a871709e75f878389a6779a3aa`. The feature branch is not merged into `main`.
- Repository Quality Gate [#51790417710](https://github.com/dockit9-ux/create-the-game-here/actions/runs/51790417710) passed.
- Godot source validation [#51790417719](https://github.com/dockit9-ux/create-the-game-here/actions/runs/51790417719) passed C# build, source-preservation audit, 80-FBX region batch check, Godot import, UV2 generation/reimport and LightmapGI importer-setting diagnostics.
- Godot C# gameplay/save suite: **326 passed / 0 failed**. Acceptance includes three bilingual persistent endings, final boss + quest gating, mutually exclusive outcome flags, Noto Sans Arabic font/theme import and 15 unique one-time bilingual resident reactions.
- The three campaign endings are: restore/guard the seal; free the names/voices held by the Rift; or bear and direct the Rift's power. Orin's choice requires defeat of `boss.rift_sovereign` plus completion of `quest.citadel.void_vault`; the campaign journal shows the saved bilingual epilogue.
- Five central residents (one per region) react to each ending. Each of the 15 replies is bilingual and has a persistent one-time seen flag. Existing regional event/quest reactions are not replaced.
- Noto Sans Arabic variable font is bundled with the full SIL OFL 1.1 text and assigned to the generated Godot mobile Theme. CI import/assignment passed; device shaping/layout remains pending.
- Static environment FBXs now import with StaticLightmaps and UV2 generation, and the sidecars retained the settings after reimport. **No LightmapGIData bake or final visual lighting approval is claimed.**
- No APK was exported. Physical Realme X2 Pro / Android 11 installation and profiling, full playthrough, Arabic screenshot review and release QA remain pending.
- Headless shutdown still reports **2,557 ObjectDB instances** and **1,494 resources** in use at exit, plus Jolt/RendererDummy RID allocations. These diagnostics are unresolved; no zero-leak claim is made.
- All 17 release-acceptance gates remain false pending full evidence.


## Follow-up source validation — 2026-12-26 (run #51955252535)

- The production branch now passes the full no-APK Godot workflow on head `a02071f7b240148aa5dc8aa8536fa2d09be32a16`: C# build, source audit, resource import, all regional FBX source checks, StaticLightmaps/UV2 reimport and the live gameplay/save suite.
- The added campaign acceptance test records all five regional choices through `QuestService.TryRecordStoryChoice`, tests the three route outcomes, rejects a second/opposite choice, restores saved quest/world snapshots, and proves four-of-five choices cannot unlock the finale.
- The added actor cleanup assertion verifies that the imported actor root and its tracked primary AnimationPlayer are invalidated after explicit descendant teardown. Native hierarchy shutdown diagnostics remain unresolved; no general leak-free claim is made.
- The run asserted that no APK was packaged. The saved LightmapGI bake, visual art sign-off, complete playthrough and device acceptance are still mandatory release work.


## Latest no-APK integration verification — 2026-12-26 (run #51958916807)

- [Godot source-validation run #51958916807](https://github.com/dockit9-ux/create-the-game-here/actions/runs/51958916807) passed on production branch head `0864fd6b2261fa639c0fd743aa1adb95d212c697`; [Repository Quality Gate #51958916798](https://github.com/dockit9-ux/create-the-game-here/actions/runs/51958916798) also passed.
- CI accepted C# compilation, the source-preservation/parity inventory audit, the 98-file additive five-region art inventory, full Godot resource import, UV2/StaticLightmaps reimport and diagnostics, and the live gameplay/save suite. It explicitly verified that no APK was created.
- The five chapter records now share their exact main quest, regional boss and permanent choice IDs with the playable campaign journal. The final unlock guard requires all five sequential region milestones and all five choices, not only the last boss flag.
- The live test exercises all three campaign consequence routes and a real SaveService slot-3 disk save/load roundtrip, then restores any original slot files. This remains a deterministic smoke/acceptance test, not a full start-to-finish play session by a player.
- Source parity still remains incomplete: the live audit lists 86 Unity runtime sources, nine Unity editor tools and seven Unity test files, with partial/awaiting-verification status on nearly all. A source mapping or passing smoke suite does not mean one-to-one behavioral parity has been accepted.
- Real LightmapGI baking and saved LightmapGIData, final visual approval, recorded voice/dialogue, actual Android hardware profiling/playtest, full playthrough and release packaging remain pending. Static UV2 settings are preparation only.
