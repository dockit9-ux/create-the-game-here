# Godot 4.8 settlement lightmap workflow

## What is now generated

The Blender settlement export adds a dedicated `UV2_Lightmap` channel to each of the five settlement environment LOD exports. The existing first UV map remains active for the tiled PBR albedo/normal/ORM materials. CI validates that the secondary channel covers the mesh loops and stays inside the 0–1 atlas.

The Godot art pipeline then imports the settlement FBXs and builds a `LightmapGI` node into each region art scene. Only the close-range settlement LOD0 geometry is marked `GI_MODE_STATIC`; distant LODs stay outside the static bake. Each of the five furnished building interiors receives one static bake light and one box-projected, one-shot `ReflectionProbe`. A low subdivision of LightmapGI probes is enabled for dynamic actors.

## Final editor bake still required

UV2, LightmapGI nodes and light sources are not themselves a baked lightmap. Godot creates `LightmapGIData` only after the editor bake succeeds. The region scenes must not be marked as lightmap-complete until this resource is present and saved.

For each generated region scene:

1. Open `scenes/generated/regions/EOTR_VerdantReach_Art.tscn` or the corresponding region art scene.
2. Select `SettlementLightmapGI` in the scene tree.
3. Run **Bake Lightmaps** from the 3D editor toolbar.
4. Save the scene and its generated lightmap data resource.
5. Confirm the baked resource is present, the scene reloads without missing resources, and the indoor probes capture the intended rooms.

Repeat for all five regions. If a bake fails with `BAKE_ERROR_NO_MESHES`, inspect the imported settlement LOD0 mesh's UV2 channel and GI mode. If it fails with a texture/atlas size error, increase the lightmap texel size or reduce the scene's texel density before retrying.

## Mobile constraints

- Bake only static LOD0 settlement architecture; keep characters, foliage motion, particles, weather and all gameplay effects dynamic.
- Use a moderate atlas cap and low probe subdivision for Android memory budgets.
- Keep real-time sun/weather illumination outside and preserve the existing dynamic environment cycle.
- Keep local ReflectionProbes box-projected and update-once; the five indoor probes plus two regional probes remain below the eight-probe budget per mesh resource.
- A generated UV2 atlas, a LightmapGI node, or an empty LightmapGIData resource is not proof of a successful bake. Device visual acceptance and thermal testing remain separate gates.
