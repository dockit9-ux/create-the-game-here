# Godot 4.8 rendering and technology stack

Updated: 2026-12-18. Target: Android ARM64, Realme X2 Pro / Android 11.

## 1. Engine and languages

- Godot 4.8 Stable Mono is the game engine/editor distribution.
- C# / .NET 10 is the gameplay and application language. Core gameplay is not being moved to GDScript.
- Godot's runtime, rendering and physics engine is native C++.
- C++ GDExtension is an opt-in optimization/integration layer, not a default dependency. It is added only after profiling identifies a workload that the built-in engine cannot meet, and only when its Android ABI, memory ownership, thread safety and lifecycle can be verified.
- Blender remains the source-authoring tool. The original .blend, generator, manifest and FBX exports stay preserved; the migration does not re-run the generator or overwrite originals.

## 2. Renderer choice for the actual target

**Android default: Godot Mobile renderer.**

This is a deliberate performance/compatibility choice, not a reduced-quality accident. Godot 4.8 describes Mobile as intended for newer/high-end mobile devices. Forward+ provides more rendering features but is documented as poorly optimized for mobile. The Realme X2 Pro must still be measured; its actual Vulkan driver, frame time and sustained thermals decide the final preset.

### Feature compatibility matrix

| Technique | Godot 4.8 Mobile renderer | Android decision |
|---|---|---|
| Standard PBR / StandardMaterial3D / ORM | Supported | Use for heroes, weapons, props and world surfaces |
| Normal, roughness, metallic, emission | Supported where material feature allows | Use authored maps and texture budgets; no giant textures by default |
| LightmapGI | Supported | Preferred GI for static authored regions once valid lightmaps are baked |
| ReflectionProbe | Supported | Use selectively for water/interiors/metal, measure probe count and cost |
| Depth/height fog | Supported | Use for forest depth, swamp haze, ash/snow atmosphere |
| Glow | Supported | Use restrained energy/bloom presentation |
| MSAA / FXAA / SMAA | Mobile supports these AA paths | Select after device comparison; do not stack expensive AA methods |
| SDFGI | Forward+ only | Not enabled in Android Mobile project |
| VoxelGI | Forward+ only | Not enabled in Android Mobile project |
| SSR | Forward+ only | Use ReflectionProbe/material fallback on Android |
| Volumetric Fog / FogVolumes | Forward+ only | Use depth/height fog and authored shader/particle layers on Android |
| SSAO | Not supported by Mobile in Godot 4.8 | Do not configure it for Android; use baked contact shading/material detail |
| SSIL | Forward+ only | Not enabled in Android build |

**Important:** SDFGI, VoxelGI, SSR and Volumetric Fog are real Godot features, but Godot 4.8's renderer compatibility table does not list them as Mobile-supported. Turning them on in the Android project would either do nothing or require changing to Forward+, which Godot explicitly does not recommend for mobile performance. Their existence is not a reason to force Forward+ onto the phone build.

A separate Forward+ desktop visualization build may be explored later, but it must not become a dependency of the Android project and must have its own build/test profile.

## 3. Mobile visual quality strategy

### PBR and texture authoring

- Use Godot's StandardMaterial3D/ORM material workflow with source-authored maps where available and deterministic biome/material-family Albedo, tangent Normal and packed ORM maps generated during the Godot import pass.
- Preserve the original FBX/Blender files first. Verify mesh scale, transforms, skeleton, skin weights, clip names, UVs, materials and collision in Godot before any re-export.
- Prefer authored GLB/glTF exports from Blender for future assets only after the FBX import comparison proves a better result; never destructively replace the source FBX or .blend.
- Keep ETC2/ASTC Android texture compression, mipmaps and sensible texture dimensions. Use texture atlases only where they reduce material switches without harming authoring.
- Reuse materials and shaders; limit transparent surfaces and overdraw. Use emission selectively for Rift energy, weapon trails and transformation effects.
- Do not claim PBR quality for an asset until the material maps are present and visually verified in-engine.

### Lighting and GI

1. **Static authored environments:** LightmapGI is the first choice for Android. It has low runtime cost and is documented as suitable for mobile/low-end hardware. Bake each production region after the geometry and UV2 layouts are final.
2. **Dynamic characters:** receive the baked environment through supported light probes/lightmap probe workflows where appropriate, plus a small, controlled set of real-time lights.
3. **Local reflections:** ReflectionProbe for designated water/interior/metal zones; test the visual benefit against the memory and rendering cost.
4. **Dynamic energy effects:** emission and controlled local lights; avoid large numbers of shadow-casting lights.
5. **Mobile atmosphere:** depth/height fog, sky/ambient color, limited particles and region-tuned lights. Use Godot-native GPU particles/shaders only when they genuinely add value.

SDFGI and VoxelGI remain documented options for Forward+ experiments, not the baseline Android GI solution. LightmapGI baking is performed during content production, never on the player's phone during gameplay.

## 4. Shader pipeline prewarming and stutter control

Godot 4.4+ introduced ubershaders and automatic pipeline precompilation for Mobile and Forward+. This reduces first-use hitches, but it depends on the engine seeing the meshes, materials and rendering features before they are first needed.

Project rules:

- Keep the main menu as an early warm-up stage: it loads the preserved hero and Verdant Reach environment instead of showing only a flat title screen.
- When additional regions and original assets are ready, preload their representative meshes/materials during a loading screen, then let the scene render a warm-up frame before player input is re-enabled.
- Keep representative materials for combat VFX, weapon trails, water, weather and transformation effects available before a boss/cinematic begins.
- Do not toggle MSAA levels, GI systems, renderer features or other pipeline-generating options during active gameplay. Apply graphics changes from Settings with a loading transition/restart when required.
- Track Godot's pipeline-compilation monitors during first-region entry, first combat, transformation and boss encounters. A new Draw/Surface compilation spike during active play is a regression to investigate.
- Load meshes asynchronously before adding them to the active scene. Avoid spawning a large batch of new material/mesh variants during combat.
- Shader Baker is not enabled in the current headless CI export. Godot's 4.8 documentation says shader baking is unsupported when exporting with --headless; it complements rather than replaces pipeline precompilation. Revisit only with a verified GPU-backed export step.

"Shader pre-warming" means reducing measurable first-use pipeline hitches, not promising that shaders never compile or that every GPU driver behaves identically.

### Procedural tileable PBR material maps (Android Mobile)

- The editor import pass generates reusable 256×256 albedo, tangent normal and packed ORM maps for five biome palettes and six surface families (terrain, stone, bark, foliage, metal and crystal). A stable seed makes each map deterministic across LOD reimports.
- The packed ORM contract is AO in red, roughness in green and metallic in blue. The factory generates periodic integer-lattice noise to avoid UV seams, finite-difference normal maps, and a mip chain before compression.
- The editor attempts ASTC 6×6 for color/ORM and ASTC 4×4 for normal detail; ETC2 is the fallback, and mipmapped RGBA remains only when neither encoder is available. The selected result is attached as an ImageTexture resource to the imported material so it is available from the derived scene.
- Terrain surfaces use world-space triplanar albedo/ORM/normal projections to avoid stretched UVs on slopes. Other props use authored UVs with the same map set, material-specific tiling and a procedural detail-normal blend.
- Vegetation receives its own foliage albedo/ORM/normal set and retains wind deformation, per-instance hue/wetness, and leaf backlight.
- This is a deterministic procedural material authoring stage, not a claim that hand-authored scanning textures or final art direction have been completed. Visual review and GPU/VRAM measurement on the reference Android device remain required.

### Deterministic regional vegetation streaming (Android Mobile)

- The five existing authored region scenes retain their original Blender/FBX terrain, landmarks and collision. A separate ground-cover layer streams 14 m cells around the committed player region; it is never used as replacement geometry or gameplay collision.
- Each cell's candidate transforms are generated as plain managed data on Godot's WorkerThreadPool. Worker tasks never create or mutate Godot rendering objects. The main thread waits for completion and uploads at most one cell per frame as MultiMeshInstance3D.
- Ground-cover density, chunk radius and flower accents follow the saved Low/Medium/High/Ultra preset. LOD-like distance rings reduce instance counts before cells are unloaded; deterministic region/chunk seeds avoid vegetation popping into a different arrangement after a reload.
- Five biome samplers match the authored Blender terrain height functions. River, boardwalk, altar and fortress corridors are excluded so grass/reeds do not cover authored navigation or major landmarks. A local slope mask prevents foliage appearing on steep faces.
- Six curved, cross-oriented blade meshes per grass tuft use MultiMesh transforms, per-instance tint/custom data, GPU wind, and near-player bending. Verdant Reach adds a separate instanced wildflower layer. Shadows are disabled on individual ground cover to protect mobile shadow bandwidth.
- RegionalWeatherFx updates both authored foliage and the streamed MultiMesh materials using the same weather wind vector and player position.
- CI validates the deterministic samplers, path masks, budgets, worker-task lifecycle contract and Godot C# compile/import. Actual grass quality, overdraw, GPU time, memory and thermal stability remain subject to Realme X2 Pro device acceptance.

### Animated Hollow Citadel Rift Gate (Android Mobile)

- The authored Hollow Citadel portal membrane is exported as its own `EOTR_HollowCitadel_RiftPortal` material in LOD0, LOD1 and LOD2. The terrain-collision FBX intentionally excludes the membrane.
- Godot replaces that source material with `eotr_rift_portal.gdshader`, a sampler-free spatial shader using time-driven radial turbulence, spiral filaments, a brighter central core and a fading outer rim.
- The importer records the number of portal surfaces on each imported scene and fails the Hollow Citadel visual import if its visible environment LOD does not contain the portal surface.
- The shader uses additive blending and emission for the Rift glow; the three LOD meshes use the same shader path so the energy animation remains consistent while geometry detail changes.
- The headless renderer validates import assignment and resource parsing; actual visual appearance, transparency ordering, sustained GPU cost and frame pacing still require the Realme X2 Pro device acceptance pass.

## Rigged hero animation asset integrity

The four Godot hero variants are driven by the additive Blender derivative generator under godot/art/source/. Each authored keyframe must follow this order: evaluate the scene frame, apply the authored bone pose, insert the pose-bone keys. Changing this order is a regression because Blender frame evaluation can discard the just-applied pose. Godot import acceptance checks the resulting skeleton track paths and requires upper-body coverage across spine/chest/neck/head and both arm chains; a clip name or a non-empty AnimationPlayer is not sufficient evidence.

## 11. Android application lifecycle persistence and audio (2026-12-18)

- On application focus-out (Godot notification 2017), the active save slot is captured and queued through the background WorkerThreadPool writer if no save is already pending.
- On Android Back (1007), application pause (2015), desktop close (1006) or low-memory warning (2009), the service waits for a pending save of the active slot and only falls back to a fresh synchronous durable save if that operation was absent or failed.
- On application pause/focus-out, the AudioManager mutes the Master bus; on application resume/focus-in (2014/2016), it restores the user's saved Master/Music/SFX/Ambience/Dialogue bus levels.
- The notification constants and behavior follow the Godot 4.8 MainLoop/Node lifecycle documentation. CI source-contract tests verify the routing; actual call interruption, screen lock, OS process kill and resume must still be tested on Realme X2 Pro / Android 11.

## 10. Non-blocking crash-resistant autosave (2026-12-18)

- Autosave now captures all engine/service snapshots on the main thread, then dispatches JSON serialization, SHA-256 generation and durable filesystem writes through Godot WorkerThreadPool.
- The worker touches only immutable/plain snapshot DTO data and .NET file APIs; it never reads scene nodes or calls Godot object APIs.
- The new save file is written to a same-directory temporary file with WriteThrough + Flush(true), the previous valid primary is staged and flushed as a backup temp, and same-directory rename commits the backup and primary.
- SaveCompleted is raised on the main thread after task completion. Explicit load/delete operations wait for a pending write to avoid reading or removing a slot mid-commit. Android pause/close and service teardown retain a synchronous, durable fallback boundary.
- CI runs a real Godot smoke test that queues an async save on WorkerThreadPool, waits through ProcessFrame, reloads the checksum-verified slot, and checks the saved player transform. This validates the headless filesystem path; sudden-power-loss and Android storage behavior still require device QA.

## 9. Deterministic tileable biome PBR maps (2026-12-18)

- The Godot import plugin now creates and assigns a cached PBR texture set for each biome/material family. The generated 256x256 maps are deterministic and tileable; they supplement preserved Blender/FBX material colors and any source textures rather than replacing source art.
- Families: terrain, stone, bark, foliage, metal and crystal. Each set contains albedo, tangent-space normal and packed ORM maps. ORM layout is R=ambient occlusion, G=roughness, B=metallic.
- Import-time mipmaps are generated before ASTC compression. CI currently verifies ASTC 6x6 for albedo/ORM and ASTC 4x4 for normal maps. ETC2 is a fallback when ASTC compression is unavailable; an RGBA fallback is logged and rejected by the release source-validation workflow.
- Terrain surfaces use world-space triplanar projection so slopes and rock faces do not stretch UVs. Non-terrain surfaces use authored UVs and material-family scale settings. The same maps feed the wind-enabled foliage material.
- Successful Godot 4.8 headless import on 2026-12-18 reported generated terrain and foliage texture families for all five biomes and assigned the map-backed PBR shader to imported region LOD surfaces. The workflow now asserts these material families and compression formats rather than relying only on source-code tests.
- This is a reliable mobile PBR foundation, not a claim that the procedural maps equal hand-authored 2K/4K artist textures or that final surface quality is device-approved. Final visual assessment, texture density, anisotropy, GPU bandwidth and sustained thermal performance still require a Realme X2 Pro run.

## 11. Expanded biome production and live mobile quality (2026-12-18)

- Blender 5.2.5 generated four additive secondary-region environments at approximately 112 m × 112 m (±56 m). Each region has three named static-environment LOD exports plus a separate terrain-collision export. The LOD0 meshes range from about 29,793–36,045 vertices and 58,052–69,700 triangles; terrain collision meshes range from 25,921–28,561 vertices and 51,200–56,448 triangles. These counts describe imported source geometry, not a GPU performance guarantee.
- The 16 regional FBX exports were copied into `godot/art/regions_aaa`; `RegionSceneCatalog` uses these additive sources for Ember Scar, Frostveil, Drowned Mire and Hollow Citadel. The four expansions add eight outer destinations (Ashwatch Outpost, Obsidian Mine, Windward Monastery, Windward Observatory, Outer Reedwater Landing, Sunken Ferry, Outer Ossuary and Outer Watch-post), connecting paths and five additional bilingual map entries; three existing mine/observatory/ferry markers were moved to the authored sites.
- The shared regional population now has 38 enemy spawn records, alongside five regional bosses, 13 NPCs and five merchants. The extra placements cover the new outer routes. Detailed interior layouts, authored mechanisms/loot, wildlife, navigation meshes and complete quest/environmental storytelling remain outstanding.
- The 14 m-cell vegetation streamer now uses a 56 m world extent in the four expanded regions. Changing Low/Medium/High/Ultra at runtime invalidates the previous vegetation generation, discards stale WorkerThreadPool results and rebuilds active cells at the new density. A Godot runtime smoke test switches Low → Ultra and verifies the higher live instance budget.
- Autosave captures all service snapshots on the main thread, then performs JSON serialization, SHA-256 checksum generation and durable file replacement on WorkerThreadPool. The worker uses `FileStreamOptions`, WriteThrough/Flush(true), a same-directory temporary file, staged backup and atomic rename; explicit load/delete and service teardown join any pending write. CI tests the async save/restore path, but power-loss guarantees and Android filesystem behavior still require device testing.
- Source-only Godot Actions run [50309194282](https://github.com/dockit9-ux/create-the-game-here/actions/runs/50309194282) passed C# compilation, import, the source/asset gates and **260 Godot C# tests / 0 failures**. The final workflow assertion confirms that no APK was exported.
- Headless shutdown still reports ObjectDB/RendererDummy resource/RID cleanup diagnostics after the passing tests. These are tracked and are not evidence of zero leaks. No Realme X2 Pro installation, sustained frame-time, thermal, memory or battery measurements are claimed.

## 5. Physics: Jolt

Jolt is selected explicitly as Godot's built-in 3D physics engine. It has been integrated as an engine option since Godot 4.4, so the project does not need an external Jolt plugin or paid package.

- C# remains responsible for player, combat, world and gameplay logic.
- Godot's native C++ physics module executes simulation.
- Fixed physics tick is configured to 60 Hz and physics interpolation is enabled for rendering smoothness.
- Revalidate CharacterBody3D movement, floor/slope detection, terrain collision, SpringArm camera collision, attack overlap queries, projectile collision, enemy knockback and save/restore after changing the backend.
- Do not tune Jolt solver values speculatively. Change them only when a reproducible physics test and profile show a problem.
- Never mix Jolt and GodotPhysics assumptions in gameplay code; use Godot physics abstractions and regression tests.

## 6. C++ / GDExtension policy

The Godot engine itself is C++. The game uses C# for high-level gameplay. A native extension is not automatically faster end-to-end: crossing the managed/native boundary, ownership, marshaling and Android ABI maintenance can outweigh gains.

C++ GDExtension may be considered only for a proven hot path such as bulk procedural geometry, a specialized crowd/visibility system or a compute-adjacent native integration. Acceptance requires:
- a profiler capture showing the measured bottleneck;
- a C# baseline and native comparison on the same scene/device;
- Android ARM64 compile/link and clean startup/shutdown;
- no unsafe memory lifetime, thread or crash regressions;
- measurable benefit at the 16.67 ms 60-FPS frame budget.

Until those gates pass, keep the stack lean: Godot C++ runtime + C# / .NET gameplay + Jolt built-in.

## 7. Performance budgets and acceptance

- 60 FPS is a target, not a promise. The frame budget is 16.67 ms; capture CPU and GPU frame time separately.
- Provide Performance, Balanced and High presets. Performance prioritizes 30/60 FPS stability, lower 3D render scale, shorter shadow distance and fewer particles. Balanced targets sustainable 60 FPS. High is used only if device profiling leaves headroom.
- Keep the existing runtime render-scale, FPS-cap, shadow and LOD controls; verify they actually affect the frame time and image quality.
- Add object pooling for high-frequency projectiles, hit effects and transient combat UI before large encounter batches are introduced.
- Use view/frustum and visibility-range culling, LODs, resource reuse and region-scoped loading/unloading. Do not keep all five regions resident.
- Do not use expensive real-time global illumination, excessive real-time shadows or many transparent particles in the Android default.
- Profile first launch, first shader use, dense forest, multiple enemies, boss phases, all transformations, map/inventory overlays and 20–30 minute sessions.
- Physical-device measurements are mandatory for FPS, frame pacing, heat, memory, battery and crash stability. CI success does not provide these results.

## 8. Source/asset preservation

- Unity project source under Assets/EchoesOfTheRift/Runtime remains intact as a reference; Godot equivalents are ported/adapted rather than deleted or copied blindly.
- Unity-specific editor scripts are retained for reference. Their intended authoring/build functions are reimplemented with Godot tools or GitHub Actions, not compiled as gameplay C#.
- Original FBX art, Blender scene, art generator and manifest are preserved byte-for-byte in Git. The Godot art copies are verified by source hashes.
- Missing enemy, boss, NPC and four regional environment art is a production blocker. Do not generate primitive/capsule replacements and label them production assets.

## References

- Godot 4.8 renderer feature comparison: https://docs.godotengine.org/en/4.8/tutorials/rendering/renderers.html
- LightmapGI runtime performance and mobile suitability: https://docs.godotengine.org/en/4.8/classes/class_lightmapgi.html
- SDFGI renderer restriction and performance: https://docs.godotengine.org/en/4.8/tutorials/3d/global_illumination/using_sdfgi.html
- VoxelGI renderer restriction and performance: https://docs.godotengine.org/en/4.8/classes/class_voxelgi.html
- Volumetric fog restriction: https://docs.godotengine.org/en/4.8/classes/class_environment.html
- Shader pipeline compilation/precompilation: https://docs.godotengine.org/en/4.8/tutorials/performance/pipeline_compilations.html
- Built-in Jolt physics: https://docs.godotengine.org/en/4.8/tutorials/physics/using_jolt_physics.html
- Godot 4.8 C# / .NET / GDExtension support: https://docs.godotengine.org/en/4.8/about/list_of_features.html


## Implemented first-effect warm-up and runtime counters (2026-12-14)

- `MainMenuBackdrop` awaits a first menu frame, loads the authored energy-projectile scene and calls `RuntimeObjectPool.WarmSceneAsync`. The pooled projectile is added to the scene tree, hidden, allowed one process frame for the renderer to observe its resources, then returned inactive. This is a targeted first-effect warm-up, not a guarantee that every pipeline or GPU driver variant is precompiled.
- `PerformanceDiagnosticsOverlay` now reads Godot's cumulative pipeline monitors for Canvas, Mesh, Surface, Draw and Specialization compilations. In particular, monitor increases in Draw during gameplay can indicate a missed pipeline precompile; Canvas has separate first-use behavior; Specialization runs in the background.
- The counters are cumulative and can remain at zero in exported release builds depending on monitor availability. Compare values before/after a known scene transition and correlate with frame-time captures; do not label them as direct FPS results.

## 12. Four-form layered hero animation (2026-12-18)

- The four hero FBX variants are generated only from the separate Godot Blender derivative source. The original `Tools/Blender` generator, original master .blend, Unity FBX sources and original manifest remain immutable.
- The source-keying order is important: set the destination frame, then apply the requested pose, then insert pose-bone keyframes. Previously applying the pose before `scene.frame_set()` allowed Blender frame evaluation to overwrite the pose; the exported files had clip names but only two imported upper-body tracks.
- The fixed Blender 5.2.5 asset workflow verifies the official archive SHA-256, all four hero form exports, 20-bone skeleton metadata and 19 named clips, then verifies original sources are unchanged.
- In Godot, the AnimationTree root is a BlendTree with a base locomotion/full-body state machine and a parallel upper-action state machine blended through a filtered Blend2 layer. Dodge/transformation/victory/defeat remain full-body; attacks, blocks, parries, casts and interactions use the upper layer while the locomotion BlendSpace2D continues.
- Godot 4.8 source validation run #50318203387 passed all four hero imports with eight upper-body bone tracks per rig and the attack-plus-moving-locomotion runtime test. This proves the imported track contract and state behavior; it is not a final visual animation review or physical-device acceptance. Hand IK, gaze/facial animation, root-motion validation and complete weapon/form moveset review remain separate work.

## 13. Mobile water shader (2026-12-18)

- Imported Blender river/water surfaces receive a dielectric material (metallic 0, tuned roughness/specular) rather than a nearly metallic blue surface.
- The mobile spatial shader uses one scene-depth sample to estimate water thickness and depth-based absorption, a bounded single scene-color sample for approximate refraction, and procedural shore/crest foam. The shader avoids ray-marched refraction and unbounded texture sampling.
- The Godot 4.8 resource-import pass compiled the shader and verified the post-import material stack. Transparent sorting, real water-body geometry, shore alignment, reflections and frame-time impact still need visual review and device profiling.

## 14. Immutable source and Godot derivative asset policy (2026-12-18)

- Immutable Unity sources are verified at their original `Assets/EchoesOfTheRift/Art/Generated` paths and the original Blender source generator/master paths.
- Godot-only derivatives are independently mutable. Of the 57 FBX transfers, 49 remain byte-identical; four hero FBXs and four Verdant Reach LOD/collision FBXs are regenerated derivative outputs with their own recorded Git blob hashes and byte lengths.
- Asset acceptance must never require a Godot derivative to retain the stale byte hash of its pre-upgrade copy. It must require the original source hash, a valid derivative output hash, the expected rig/material contract and a successful Godot import.

