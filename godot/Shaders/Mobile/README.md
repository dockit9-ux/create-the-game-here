# EOTR Android Mobile shader library

These are Godot 4.8 spatial-shader resources authored for the Android **Mobile** renderer.
Godot's shader language is compiled by the engine for the selected rendering backend; it is
not raw desktop GLSL pasted into a material.

## Included material templates

- triplanar_pbr_orm.gdshader: world-space triplanar albedo and normal sampling. ORM is
  interpreted as **R = AO, G = roughness, B = metallic**. A detail-normal texture is blended
  into each projection to reduce visible UV stretching on terrain.
- water_surface.gdshader: depth-based color absorption, moving wave normals and shoreline
  foam. It intentionally does not request screen-texture copies or screen-space reflections
  in the default mobile path. Use carefully placed ReflectionProbe nodes for local
  reflections; measure any future refraction variant before enabling it globally.
- foliage_wind.gdshader: vertex wind deformation with player-proximity bending driven by
  the active region's FoliageInteractionController. The controller publishes the player
  world position only after meaningful movement, so the wind remains GPU-driven and the
  CPU only updates one shared foliage material per region. Weather profiles also scale speed, strength and direction for rain,
  snow, blizzard, volcanic ash, rift storms, fog, wind and clear conditions. The authored Frostveil pines
  and Drowned Mire mangroves use merged, UV-mapped leaf-card meshes rather than hundreds
  of independent leaf objects. Alpha is cut out to preserve the opaque depth path and
  avoid a transparent overdraw layer.

## Authored biome texture library and runtime assignment

The append-only Blender region build now generates a deterministic tileable texture
library for all five biomes under
`godot/art/regions/materials/<region>/`. Each biome has terrain, stone, wood,
metal, crystal and foliage sets. Each set contains albedo, normal, detail-normal
and packed ORM maps (R = ambient occlusion, G = roughness, B = metallic).
Terrain maps are 384px; the other material maps are 256px. The original Blender
master and original region FBX batches are preserved; the four new environment
kits are regenerated from the appended source copy.

`MobilePbrMaterialFactory` resolves the imported Blender material names and
assigns the triplanar, foliage-wind or depth-water shader to the corresponding
surface before a region becomes playable. The runtime rejects an incomplete
biome texture library or a region with no successfully assigned authored surfaces.
This is the first complete source-to-runtime material integration pass, not a
claim that the maps are scanned, hand-painted or final art-directed AAA textures.
Normal/ORM tuning, visual material QA, lightmap UV2/baking, reflection probes,
overdraw and performance still require review on Android hardware.

## Integration contract

1. Assign only when a matching authored mesh and source textures exist. Do not fabricate
   albedo, normal or ORM maps to make an asset appear complete.
2. Use ASTC only after comparing actual Android import size, visual quality and device support;
   retain ETC2 fallback. Mipmaps remain enabled for world textures.
3. Use LightmapGI for finished static environments after final UV2 unwrap and bake validation.
   Do not pretend an unbaked or placeholder lightmap is accepted production lighting.
4. Use MultiMeshInstance3D for repeated grass/rock/prop meshes only after source assets are
   separated into reusable meshes and instance transforms are validated.
5. Use visibility ranges and mesh LODs first in large open vistas. Add occlusion culling only
   where measured overdraw savings exceed CPU visibility-query cost.
6. The three mobile shaders are now assigned to classified source material slots during region composition. Frostveil and Drowned Mire additionally author merged UV foliage-card meshes and drive their proximity-bend uniform from player movement. Every imported material still needs visual review; unclassified or placeholder surfaces must be tracked rather than treated as accepted. Realme X2 Pro profiling remains an explicit acceptance item.
