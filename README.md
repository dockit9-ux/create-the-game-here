# ECHOES OF THE RIFT — أصداء الصدع

Premium 3D open-world action RPG in production for Android.

## Current production snapshot — 26 December 2026

- **Active engine:** Godot 4.8 Stable Mono, C# / .NET 10.
- **Renderer and physics:** Godot Mobile renderer (Vulkan on supported devices) and built-in Jolt Physics.
- **Target:** Android ARM64-v8a, landscape, touch-first; Realme X2 Pro / Android 11 is the reference device.
- **Language:** Arabic-first, with English.
- **Active production branch:** `feature/aaa-interiors-five-region-production`.
- **Integration:** PR #8's seven-system integration is merged into this isolated production branch. Stable `main` has not been changed by that production integration.
- **Original source policy:** preserve the original Unity C# project, Blender masters, generators, manifests and original FBX sources. Godot assets are additive derivatives; do not restart the game or overwrite original masters.

## Owner-required final production order

The exact nine-point scope is mandatory and machine-validated:

1. Final production art approval for the hero, enemies and bosses.
2. Real baked lighting, reflections and visual approval for all regions and interiors.
3. Complete animation, combat, IK and all four transformation cinematics.
4. Original music, sound effects, voices and cinematic dialogue.
5. Complete settlements, interiors, caves, secrets and meaningful interactions across five regions.
6. Complete main campaign, branches, consequences, endings and final-boss experience.
7. Arabic/English menus, settings, accessibility and phone controls.
8. Behavioral Unity-to-Godot source, editor-tool and test parity—not file counts.
9. A full start-to-finish playthrough and final Android device/release acceptance.

Detailed requirements and acceptance evidence: [FINAL_PRODUCTION_NINE_POINT_LOCK.md](Documentation/FINAL_PRODUCTION_NINE_POINT_LOCK.md).

## Verified integration checkpoint

The latest recorded integration checkpoint documents:

- 516 Python repository/regression tests passed.
- 345 Godot gameplay/save assertions passed with zero failures.
- 98 additive regional FBX sources checked.
- 33 rigged actor imports and four hero forms passed their importer policies.
- 105 static-environment import sidecars prepared with LightmapGI/UV2 settings.

These are source, import and headless test results—not final artistic approval or a finished game. Actual LightmapGIData bakes and visual approval remain pending. The latest recorded headless run reported detached-node path diagnostics and 1,500 resources still in use at shutdown.

## Release status

**Not release-ready. No final APK is available from this checkpoint.**

`Documentation/GODOT_RELEASE_ACCEPTANCE.json` contains 19 fail-closed release gates and the nine ordered production groups. The independent gates `five_region_lightmap_bakes_and_reflections` and `complete_branching_campaign_and_final_boss` prevent the baked-lighting work or story finale from being hidden inside generic categories. Every gate needs explicit evidence; an imported model, code file, shader, animation name or green source test cannot by itself approve visual quality, a complete campaign, recorded audio or device performance.

The Android release workflow remains locked until every required gate is accepted. Do not build or deliver an APK just because the source compiles.

## Cost and delivery policy

- Use free, open-source tooling and standard free GitHub Actions only.
- Do not use paid services, subscriptions, asset purchases, billing, paid runners or overages.
- Keep the workflow phone-first: the owner should not need to install Godot, Blender, Android Studio or local build tools.
- Preserve the original Unity/Blender source and history. Never force-push or discard existing game work.

## Project records

- [Nine-point final production lock](Documentation/FINAL_PRODUCTION_NINE_POINT_LOCK.md)
- [Godot acceptance tracker](Documentation/GODOT_ACCEPTANCE_TRACKER.md)
- [Master-prompt parity matrix](Documentation/GODOT_MASTER_PROMPT_PARITY.md)
- [Unity-to-Godot source port ledger](Documentation/GODOT_SOURCE_PORT_LEDGER.md)
- [Known issues](Documentation/GODOT_KNOWN_ISSUES.md)
- [LightmapGI bake procedure](Documentation/GODOT_LIGHTMAP_BAKING.md)
- [Fail-closed release acceptance manifest](Documentation/GODOT_RELEASE_ACCEPTANCE.json)
