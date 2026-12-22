# ECHOES OF THE RIFT — أصداء الصدع

A premium 3D open-world action RPG in production for Android.

## Active engine and Android target

- **Engine:** Godot 4.8 Stable Mono.
- **Gameplay language:** C# / .NET 10.
- **Renderer:** Godot Mobile renderer, Vulkan on supported Android devices.
- **Physics:** Godot built-in Jolt integration.
- **Target:** Android ARM64-v8a, landscape, touch-first.
- **Reference device:** Realme X2 Pro / Android 11.
- **Localization:** Arabic first, English available.
- **Core game:** offline single-player.

The project owner later selected Godot instead of Unity because of Unity cloud-build, credit, storage and cost constraints. The original Unity project, Blender masters, generators, manifests and FBX sources remain preserved as migration references. The migration is not complete; file counts are not treated as semantic source parity.

## Active development

- **Production branch:** `feature/aaa-full-production-acceptance`.
- **Draft review:** [PR #6](https://github.com/dockit9-ux/create-the-game-here/pull/6).
- PR #6 is not merged. The stable/default branch has not been changed by this production work.
- Keep Unity and Blender source files, original manifests and original FBX content intact. Do not force-push or discard source history.

## Latest verified source checkpoint — 22 December 2026

[Godot source-validation run #1641](https://github.com/dockit9-ux/create-the-game-here/actions/runs/51157744026) completed successfully on commit `7cdfeaab`:

- Godot 4.8 Mono / .NET 10 restore and C# compilation passed.
- Original-source/migration validation, the 86 Unity runtime / 9 Editor / 7 Unity-test inventory audit, repository regressions, the 80-FBX additive region validation, embedded Arabic-font integrity and full Godot resource import passed.
- **369 Godot gameplay/save assertions passed; 0 failed.**
- The integrated Verdant Reach scene loaded 194 environment meshes, 12 hero meshes and the original skinned hero rig, plus six enemies, one boss, five NPCs, one merchant, 18 interactables, HUD and touch controls.
- The test exercised the actual in-scene interaction loop: Wildheart Ascension replaced the hero's visible FBX form; a spear attack reduced an imported enemy's health; an original NPC dialogue session opened and closed; and the merchant opened and closed the ShopService while restoring the unpaused game state.
- The interaction-complete scene teardown released all **655 captured nodes**; the test recorded **0 survivors**.
- The exact run's process-exit log has no ObjectDB-leak summary, leaked RID allocation summary, leaked-instance records or resources-still-in-use summary. Godot still reports **31 unclaimed StringNames** associated with imported actor rigs, Skeleton3D and bone names; shutdown is not perfectly clean.
- The workflow's explicit no-Android-binary / no-APK assertion passed. No APK was exported.

This is a headless source/import/integration result, **not** final visual acceptance, Android export, or device-performance acceptance. The interaction check proves one melee hit, one form switch and open/close of one NPC and one merchant session; it is not a full combat/boss/campaign playthrough. Final character art, PBR/lighting approval, complete five-region interiors and secrets, four finished cinematic sequences, recorded music/SFX/voice, full branching campaign, Android Arabic visual QA, Realme X2 Pro frame-time/FPS/CPU/GPU/memory/thermal/battery/touch/lifecycle tests remain open. The game is not release-ready.

## Production scope still open

The game is not complete. Required work still includes final base-form hero and character art; hand-finished PBR/UV/materials; final locomotion, weapon and boss animation; four distinct transformation cinematics; full weapon/combat and boss encounter acceptance; detailed interiors, props, navigation, life and exploration content across all five regions; complete branching campaign and end-to-end quests; final recorded/licensed music, SFX and voice; full Arabic/English visual acceptance; Android touch/lifecycle QA; and measured CPU/GPU frame time, FPS, memory, heat and battery on the reference phone.

The Mobile renderer is selected specifically for Android. Forward+-only features that are unavailable or too expensive in Mobile must use mobile-compatible alternatives.

## Release policy

`Documentation/GODOT_RELEASE_ACCEPTANCE.json` contains 17 full-game release gates. They remain closed until each gate has traceable evidence. **Do not export or deliver a new APK merely because source tests pass.** No APK was exported by run #1641. Historical debug APKs are not final-game deliveries.

No paid services, subscriptions, asset purchases or billing-enabled workarounds are authorized. Preserve the phone-only workflow: the owner should not need to install Godot, Blender, Android Studio, SDKs or local build tools.

## Project records

- `Documentation/GODOT_ACCEPTANCE_TRACKER.md` — verified evidence and acceptance status.
- `Documentation/GODOT_MASTER_PROMPT_PARITY.md` — section-by-section coverage of the complete creative prompt.
- `Documentation/GODOT_SOURCE_PORT_LEDGER.md` — Unity-to-Godot behavior and asset migration status.
- `Documentation/GODOT_FULL_SOURCE_PORT_AUDIT.md` — file-by-file audit of 86 Unity runtime files and nine Editor tools.
- `Documentation/GODOT_KNOWN_ISSUES.md` — unresolved runtime, visual and device issues.
- `Documentation/GODOT_RENDERING_AND_TECH_STACK.md` — Android-first rendering choices and technical budgets.
- `Documentation/GODOT_RELEASE_ACCEPTANCE.json` — fail-closed release gates.
- `Documentation/ASSET_LICENSES.md` — asset provenance and licensing.
