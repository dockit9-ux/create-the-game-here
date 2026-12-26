# Godot 4.8 mobile LightmapGI workflow

## Static-lighting sources and scene ownership

The Blender region assets retain their original tiled PBR UV channel and receive a dedicated UV2 channel through Godot's `StaticLightmaps` import option. `godot/tools/configure_lightmap_imports.py` applies the profile to visible environment, architecture, interior and streamed chunk FBXs while excluding characters, weapons, source Blender files and collision-only FBXs. Environment texel size is 0.40 and interior/building texel size is 0.18. Godot's reimport stage must generate UV2 arrays for every static surface; CI checks the actual surface arrays and rejects missing or malformed UV2.

The derived scene builder adds one `SettlementLightmapGI` node to each of the five region art scenes and to every independently streamed LOD0 chunk scene. The four expanded regions contain 16 chunk scenes each, so the complete bake batch is **5 region scenes + 64 streamed LOD0 chunks = 69 self-contained bake targets**. A chunk carries its own LightmapGIData because it is instanced and removed independently of the parent region scene. Collision-only meshes remain hidden, GI-disabled and outside the atlas. Characters, weapons, dynamic foliage, particles and weather are not part of the static bake.

Each LightmapGI uses directional lightmaps, two indirect bounces, denoising and the mobile-compatible default medium bake quality. Dynamic actors receive the generated light probes; runtime sunlight and weather continue to update separately. Reflection probes are still used for local specular reflections.

## Actual editor bake — automated and manual

The editor plugin exposes **Project > Tools > EOTR > Lighting > Bake and Verify All Five Region Lightmaps**. It opens all 69 authored scenes, selects each `SettlementLightmapGI`, and invokes the same built-in Godot 4.8 `LightmapGIEditorPlugin` bake command connected to the editor's Bake Lightmaps toolbar button.

The bake tool creates each `.lmbake` output path, then lets Godot's own `LightmapGI::bake` generate the lightmap data and atlas textures. An empty `LightmapGIData` is never accepted as a bake. A scene passes only when its saved data resource exists, has at least one baked mesh user, has at least one lightmap atlas texture, and can be reopened with that data intact.

The free CI workflow `.github/workflows/godot-lightmap-bake.yml` runs the same editor operation with Xvfb and Mesa's Vulkan software adapter (Lavapipe). It does not use Godot's headless Dummy renderer for the bake. After the editor saves all results, a separate headless Godot process reopens the five region scenes and all 64 chunks and asserts that all 69 persisted `.lmbake` resources have non-empty atlas/user data. The workflow commits the generated scene, bake and atlas files to the feature branch only after every target and the full gameplay/save test suite pass. It exports no APK.

## Bake preservation and invalidation

Before regenerating a derived art scene, the pipeline computes a SHA-256 fingerprint from its visible static mesh sources, mesh/UV surface formats, transforms, relevant lighting/environment state and LightmapGI bake settings. After a successful bake and scene save, the pipeline writes the fingerprint to a sibling `.lightmap.sha256` sidecar. During a later art build it reads that sidecar and loads the matching `.lmbake` resource directly; it does not instantiate the previous PackedScene just to inspect its LightmapGI node. This avoids recreating editor Window/Dialog nodes from the prior scene while the editor restores its layout. Baked data is reused only when the sidecar fingerprint matches exactly and the loaded LightmapGIData has a non-zero user count and atlas textures. If the geometry, source FBX bytes, UV2/import result, lighting inputs or bake settings differ, the old data is not reused and the scene is marked `bake-invalidated`. A new bake is required.

The editor pipeline never manufactures placeholder `LightmapGIData`, and a sidecar setting or an empty resource is never reported as baked.

## Mobile constraints and acceptance

- Use the Godot Mobile renderer and static lightmaps for stationary environment geometry. LOD0 streamed chunks and region HLOD scenes are separate bake targets because they are loaded independently.
- Keep animated characters, moving vegetation, particles, weather and gameplay effects outside the static atlas.
- Retain moderate atlas sizes, limited probe subdivision, one-shot reflection probes and the mobile texture-compression profile.
- Keep dynamic sun/weather lighting outside the bake so day/night and weather changes continue at runtime.
- An actual editor bake and a successful save/reopen test are necessary, but not sufficient for final approval. The five-region lighting still needs a visual review for light leaks, seams, texel density, interior quality, shadow bias, normal-map response and reflection capture, followed by sustained Realme X2 Pro / Android 11 GPU, memory, thermal and battery testing.

## Current status

The source importer, UV2 validation, 69-node bake targets, fingerprint-based preservation, editor automation and Vulkan CI workflow are implemented on `feature/aaa-final-art-lighting-acceptance`. The bake is **not accepted until the dedicated Vulkan workflow reports 69 successful bake/reopen verifications**. Device visual approval and Android performance acceptance remain separate gates.
