# Godot 4.8 settlement lightmap workflow

## What is now generated

The Blender settlement export adds a dedicated packed `UV2_Lightmap` channel only to the near-field LOD0 mesh in each of the five regions. The original first UV map remains active for the tiled PBR albedo/normal/ORM materials. Distant LOD1/LOD2 deliberately omit UV2 because they are not baked; this keeps atlas size and mobile asset memory down. CI validates that every LOD0 UV2 channel covers the mesh loops and stays inside the 0–1 atlas.

The Godot art pipeline then imports the settlement FBXs and builds a `LightmapGI` node into each region art scene. Only the close-range settlement LOD0 geometry is marked `GI_MODE_STATIC`; distant LODs stay outside the static bake. Each of the five furnished building interiors receives one ceiling pendant, two wall-sconce static bake lights and one box-projected, one-shot `ReflectionProbe` (15 static light sources and five probes per region). A low subdivision of LightmapGI probes is enabled for dynamic actors. Each generated region also records a source/bake fingerprint derived from the LOD0 FBX hash, the authored room layout and the bake settings.

## Final editor bake still required

UV2, LightmapGI nodes and light sources are not themselves a baked lightmap. Godot creates `LightmapGIData` only after the editor bake succeeds. The region scenes must not be marked as lightmap-complete until this resource is present and saved. Runtime acceptance independently checks the imported UV2 surface arrays, `GI_MODE_STATIC`, five `BAKE_STATIC` interior lights, and five box-projected one-shot interior reflection probes. A successful source import is only the `uv2-ready-not-baked` stage.

For each generated region scene:

1. Open `scenes/generated/regions/EOTR_VerdantReach_Art.tscn` or the corresponding region art scene.
2. Select `SettlementLightmapGI` in the scene tree.
3. Run **Bake Lightmaps** from the 3D editor toolbar.
4. Save the scene and its generated lightmap data resource.
5. Confirm the baked resource is present, the scene reloads without missing resources, and the indoor probes capture the intended rooms.

Repeat for all five regions. If a bake fails with `BAKE_ERROR_NO_MESHES`, inspect the imported settlement LOD0 mesh's UV2 channel and GI mode. If it fails with a texture/atlas size error, increase the lightmap texel size or reduce the scene's texel density before retrying.

## Preserving or invalidating a previous bake

When the art pipeline regenerates a region scene, it compares the previous scene's bake fingerprint with the newly generated fingerprint. If the LOD0 FBX hash, room/building layout and bake settings are unchanged, and the previous `LightmapGIData` contains baked users, the existing data resource is carried forward into the newly derived scene. If any fingerprint input changes, the previous resource is not reused and the scene is marked `bake-invalidated`; rebake that region in the editor. The pipeline never creates placeholder `LightmapGIData`.

## Mobile constraints

- Bake only static settlement LOD0 architecture; LOD1/LOD2, characters, foliage motion, particles, weather and gameplay effects remain outside the static bake.
- Use a moderate atlas cap and low probe subdivision for Android memory budgets.
- Keep real-time sun/weather illumination outside and preserve the existing dynamic environment cycle.
- Keep local ReflectionProbes box-projected and update-once; the five indoor probes plus two regional probes remain below the eight-probe budget per mesh resource.
- A generated UV2 atlas, a LightmapGI node, or an empty LightmapGIData resource is not proof of a successful bake. Device visual acceptance and thermal testing remain separate gates.
