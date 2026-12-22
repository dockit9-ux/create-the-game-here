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

[Godot source-validation run #1554](https://github.com/dockit9-ux/create-the-game-here/actions/runs/51102412085) completed successfully on commit `a1f7adef`:

- Godot 4.8 Mono / .NET 10 C# restore and compilation passed.
- The full Godot project import passed; CI verified **42 source-derived hero, region and actor scenes** and **76 tileable ASTC material-family sets** across all five biomes.
- Original-source/migration validation and the inventory audit of 86 Unity runtime, 9 Editor and 7 Unity test source files passed. This is an inventory/audit check, not proof that every Unity behavior or test has full semantic parity.
- The additive 80-FBX region batch and embedded Arabic font checks passed.
- **341 Godot gameplay/save assertions passed; 0 failed.** The actor-rig teardown checks that previously failed also pass.
- The workflow's explicit no-Android-binary / no-APK assertion passed.

This is a source/import/headless gameplay test result, **not** final visual acceptance, Android export, or device-performance acceptance. Shutdown is still not clean: the same run reports **623 ObjectDB instances**, **393 resources still in use**, leaked Jolt and RendererDummy RIDs, and detached-node messages in Godot's leak dump. These are unresolved; the project is not leak-free.

The latest branch revision adds a SceneTree-based audit that records nodes which leave the tree but remain valid after test cleanup. Its result is pending in [run #1556](https://github.com/dockit9-ux/create-the-game-here/actions/runs/51103545745).

## Production scope still open

The game is not complete. Required work still includes final base-form hero and character art; hand-finished PBR/UV/materials; final locomotion, weapon and boss animation; four distinct transformation cinematics; full weapon/combat and boss encounter acceptance; detailed interiors, props, navigation, life and exploration content across all five regions; complete branching campaign and end-to-end quests; final recorded/licensed music, SFX and voice; full Arabic/English visual acceptance; Android touch/lifecycle QA; and measured CPU/GPU frame time, FPS, memory, heat and battery on the reference phone.

The Mobile renderer is selected specifically for Android. Forward+-only features that are unavailable or too expensive in Mobile must use mobile-compatible alternatives.

## Release policy

`Documentation/GODOT_RELEASE_ACCEPTANCE.json` contains 17 full-game release gates. They remain closed until each gate has traceable evidence. **Do not export or deliver a new APK merely because source tests pass.** No APK was exported by run #1549. Historical debug APKs are not final-game deliveries.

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
