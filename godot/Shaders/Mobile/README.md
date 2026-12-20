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
- foliage_wind.gdshader: vertex wind deformation with optional player-proximity bending.
  Alpha is cut out to preserve the opaque depth path and avoid a transparent overdraw layer.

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
6. The three shaders are templates, not proof that all world surfaces have been converted.
   Scene assignment, texture authoring, material QA, shader import and Realme X2 Pro profiling
   remain explicit acceptance items.
