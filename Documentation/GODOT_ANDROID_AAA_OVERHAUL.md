# ECHOES OF THE RIFT — Android AAA architecture overhaul

Updated: 2026-12-20  
Work branch: feature/aaa-android-visual-gameplay-overhaul  
Base: feature/full-source-parity-no-apk  
Target: Android ARM64 / Godot 4.8 Mono / C# / Mobile renderer (Vulkan where supported)

## Release principle

This document starts a measurable Android-first production overhaul; it does not declare the game AAA-complete. The original Unity project, 86 runtime scripts, 9 Unity editor tools, source Blender master and existing FBX files remain preserved. The later owner decision to migrate this same game to Godot supersedes the Unity-only engine instructions in the original master prompt, not its story, gameplay, art, quality, offline, localization or delivery scope.

No APK is exported by this work branch. The release lock remains in force until the source-port audit, assets, gameplay, UI, localization, performance and real-device gates are accepted.

## Implemented in this change set

### 1. Android Mobile shader foundation

Three reusable Godot spatial-shader templates have been added under godot/Shaders/Mobile/:

- triplanar_pbr_orm.gdshader: world-space triplanar albedo and normal sampling. ORM is interpreted as **R = AO, G = roughness, B = metallic**. A detail-normal texture is blended into each projection to reduce visible UV stretching on terrain.
- water_surface.gdshader: depth-reconstructed water thickness, depth absorption, animated normal perturbation and shoreline foam. It intentionally avoids a screen-texture copy and screen-space reflections in its default mobile path.
- foliage_wind.gdshader: vertex wind deformation plus optional player-distance bending, with alpha scissor instead of a blended transparency layer.

These templates are not assigned to all world surfaces yet. They require authored source textures, compatible mesh UV/scale conventions, actual scene integration, shader import checks and visual profiling. No generated texture is being represented as a production material.

### 2. Frame-time driven adaptive render scale

MobilePerformanceProfile now samples Godot's frame and physics process-time monitors at a restrained interval. It lowers the viewport 3D scale only after repeated over-budget samples when physics time is not the dominant measured cost, then recovers more slowly after sustained headroom. The floor is 0.55 and the existing Performance/Balanced/High preset ceiling is respected.

The adaptive-resolution option is saved in PlayerSnapshot and exposed in the bilingual settings panel. Its default is enabled. When the owner manually moves the render-scale slider or changes quality preset, the governor rebases to that chosen ceiling and clears stale samples; automatic recovery then stays below the new ceiling. The governor uses CPU-visible frame/physics timing as a heuristic; it is not a dedicated GPU timer, so its thresholds must be calibrated on the Realme X2 Pro. No 60-FPS claim follows from the existence of this governor.

### 3. Initial AnimationTree playback architecture

The hero animation driver now builds an `AnimationTree` over the original FBX `AnimationPlayer` clip library:

- A grounded `BlendSpace1D` blends the existing Idle, Walk and Run clips.
- An airborne `BlendSpace1D` blends the existing Jump and Fall clips.
- A `Blend2` switches between the ground and air branches.
- A `OneShot` overlays the requested attack, guard, parry, hit, cast or interaction clip on the locomotion base.
- If the imported hero rig lacks any required base locomotion clip, the driver retains the existing direct-clip fallback rather than silently inventing an animation.

This is an integrated first playback graph, not the full animation acceptance target. Directional `BlendSpace2D` clips, hierarchical combat state machines, upper/lower body track masks, additive breathing/recoil, IK, facial blend shapes, look-at and runtime foot-contact review remain open. The current original animation library does not establish that all of those authored source clips or bone targets exist.

### 3. Regression coverage

The Godot C# test runner now checks downscale, recovery, CPU-bound protection, the minimum scale and save-snapshot persistence. A Python source-contract test covers the ORM channel contract, shader features, Android renderer setting and adaptive-resolution wiring.

## Renderer choices and non-negotiable Android constraints

- Keep Godot's Mobile renderer. Do not switch the Android build to Forward+ to gain desktop rendering features.
- Godot 4.8 documents FSR 1 and FSR 2.2 as Forward+-only. They are not the correct upscaler to promise on the Mobile renderer. The Android path uses measured viewport scaling; do not advertise FSR on this target.
- Use baked LightmapGI after final static environment meshes, UV2, lighting layout and bake quality are accepted. Use bounded ReflectionProbe placement for local environment reflections.
- Use mobile-compatible depth/height fog, glow, controlled directional shadows and a small number of measured dynamic lights. Do not enable SDFGI, VoxelGI, SSR or volumetric fog in the Mobile preset.
- ASTC is a candidate format for compatible Android devices; preserve ETC2 fallback and verify actual import/export settings and image quality. A single project compression setting does not prove every shipped texture is ASTC.
- Prefer mesh LODs and visibility ranges in broad open views. MultiMeshInstance3D should be used for repeated source meshes after the asset pipeline has separated them into reusable instances. Occlusion culling is conditional on a measured overdraw benefit exceeding visibility-query CPU overhead.
- Pipeline warm-up belongs behind loading transitions and must be checked using pipeline-compilation monitors. It must not trigger a visible first-use hitch during combat, transformations or boss encounters.

## Mandatory work still open

The following requirements are not marked complete by these initial changes:

1. Assign and visually validate PBR/ORM/normal materials on the hero, every actor, terrain, rock, foliage, architecture, props and water. Author missing texture maps and verify licenses.
2. Build final UV2 layouts and bake LightmapGI for all finished regions; place and validate reflection probes, directional cascades, shadow bias and distance on target hardware.
3. Build actual HLOD and reusable foliage/rock prop batches; add MultiMesh instancing and occlusion only after draw-call, overdraw and CPU measurements.
4. Verify ASTC/ETC2 variants, mipmaps, anisotropic filtering and memory budgets with real Android exports.
5. Extend the initial AnimationTree playback graph with authored directional locomotion clips/BlendSpace2D, hierarchical combat transitions, upper/lower body track masks, additive breathing/recoil and interruption-safe action rules. Add foot/hand IK only after the final skeleton bone names, target markers and source animation clips are present and validated; the current graph does not claim those features.
6. Finish hero/NPC anatomy, topology, <=4 bone weights, facial poses, look-at, weapon attachment, hand IK and foot IK. Imported skeleton presence alone is not visual acceptance.
7. Complete all five dense regions: village interiors, caves, dungeons, traversal routes, wildlife, authored points of interest, working mechanisms, dynamic encounters, secrets, map/minimap and full quest progression.
8. Complete branching story dialogue, quest consequences, daily NPC schedules and weather/region response.
9. Finish combat presentation: weapon trails, material response, hit-stop, haptics, authored particles, unique ability and transformation animation/audio, fair boss telegraphs and finishers.
10. Complete the full mobile UI: safe areas, all audio buses, touch customization, Bluetooth/gamepad support, responsive layouts, tutorials, credits, robust save/load and lifecycle behavior.
11. Verify offline behavior, legacy Unity save migration, corruption recovery, app pause/resume, calls and screen-lock scenarios.
12. Measure CPU and GPU frame times, draw calls, render-target/texture memory, loading hitches, thermals, battery, sustained FPS and 20–30 minute stability on the Realme X2 Pro.
13. Complete the 86-runtime/9-editor source-parity audit. Every source item must have semantic parity evidence or an explicit owner-approved supersession; mapped files alone do not count.
14. Run a complete playthrough and regression suite, close all release gates, then create and verify the signed Android package.

## Current source-validation warnings

The successful headless validation run reports **224 Godot C# tests passed / 0 failed** and completes the no-APK assertion. At process shutdown, however, the DummyRenderer/Jolt headless session reports retained ObjectDB instances, resources and renderer/Jolt RID allocations. These warnings are not hidden or interpreted as proof of a device runtime leak: the test scene imports and touches many resources under a dummy renderer. They are still an open cleanup/ownership investigation, and they block any blanket "zero leaks" claim until the shutdown path is understood and a real Android lifecycle/memory test is recorded.

## Acceptance rule

A feature moves to accepted only after all of the following that apply are true: the source is implemented, the asset is present, the feature is integrated into the real scene/UI, automated tests pass, runtime behavior is visually/gameplay checked, and the Android device gate is recorded. A clean compile is necessary but not sufficient.
