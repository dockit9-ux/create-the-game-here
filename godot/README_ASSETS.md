# ECHOES OF THE RIFT — art source parity and generated assets

## Preservation boundary

The original Unity art sources and the original Blender master remain preserved. The Godot migration does not overwrite the master file:

- Original hero FBX forms are retained: Rift Awakening, Wildheart Ascension, Astral Ascendant and Rift Sovereign.
- The original Verdant Reach environment LOD0/LOD1/LOD2 and its terrain-collision FBX remain retained.
- The original Blender master is retained at `godot/art/source/EOTR_Art_Source.blend`.
- The original source hash/geometry/rig manifests remain available for parity checks.

The expanded regions are authored from an append-only working copy of the Blender source. The working copies are stored separately as:

- `Tools/Blender/Generated/Source/EOTR_Region_Expansion_Source.blend`
- `Tools/Blender/Generated/Source/EOTR_Actor_Expansion_Source.blend`

The Blender workflow validates the original master before and after the operation and asserts that it was not modified. It only commits the additive regional/actor outputs and the derived working copies.

## Current regional art batch

Four additional biomes are included alongside the preserved Verdant Reach. Each additional biome has LOD0, LOD1, LOD2 and an independent lower-density terrain-collision FBX: 16 regional FBX files total.

| Region | New foliage-card meshes | Leaf cards |
|---|---:|---:|
| Ember Scar | 18 charred-thorn clumps | 108 |
| Frostveil | 32 pine needle clusters | 1,280 |
| Drowned Mire | 22 mangrove canopy clusters | 770 |
| Hollow Citadel | 16 wall-ivy clusters | 96 |
| **Total** | **88** | **2,254** |

Foliage is merged per cluster into UV-mapped meshes rather than exported as hundreds of independent leaf objects. The Mobile foliage shader supplies wind animation and player-proximity bending; the runtime controller also scales wind speed/strength and blends wind direction for regional weather profiles.

## Mobile PBR library

The project contains 120 tileable PBR maps:

- 5 biomes × 6 material classes (terrain, stone, wood, metal, crystal, foliage) × 4 maps (albedo, normal, detail-normal, packed ORM).
- Terrain maps are 384 × 384; the other maps are 256 × 256.
- The Blender workflow reopens the saved PNGs and validates channel statistics, not just file existence or byte size.
- Godot imports the texture library and applies triplanar PBR/ORM, foliage-wind or water shaders to the FBX material surfaces. The test suite checks live surface assignment for all five regions.

The maps are procedural source-authored maps, not photogrammetry scans or final hand-painted AAA texture sets. The meshes and landmark kits also remain an intermediate production-art pass and still require visual art direction and device review.

## Rigged actors

The generated actor batch contains 33 FBX models: 10 enemies, 5 bosses, 13 NPCs and 5 merchants. The four hero forms are retained separately. Blender validates imported armatures, expected animation clips, geometry and SHA-256 hashes before the batch is copied to Godot.

## Godot import behavior

Godot's FBX importer creates the source-derived `res://scenes/generated/**` scenes during the editor import step. These generated scenes are build/import outputs and are not stored as hand-authored source files in the repository. The Godot validation workflow checks that all required hero, region, enemy, boss, NPC and merchant scenes are generated before running gameplay/save tests.

## Acceptance status and remaining work

- Source-preservation, Blender output, geometry/rig/hash and PBR texture-statistics gates are automated.
- Region runtime tests verify that every visible FBX surface is assigned and that all five regions expose foliage materials to the weather/proximity controller.
- Shader translation is checked during the headless Godot run.
- No APK has been exported. Realme X2 Pro frame-time, thermal, memory, battery and long-session checks remain outstanding.
- The procedural source assets are not claimed to be finished AAA art. Sculpt/high-detail topology, final UV/texturing, baked lighting, reflection probes, dense POIs, HLOD/occlusion and Android visual profiling remain production tasks.
