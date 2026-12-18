# Blender production asset pipeline

This folder contains the original procedural Blender source used to create the first art-production batch for **ECHOES OF THE RIFT**.

## Pinned authoring tool

- Blender **5.2.5 LTS** (Linux x64 in the public GitHub Actions runner).
- The pipeline downloads the official Blender Foundation archive and validates its published SHA-256 checksum before execution.
- It does not download or depend on third-party models, textures, animation packs, or paid services.

## Generated asset batch

The pipeline creates and validates eight exported FBX assets (four skinned characters, three environment LODs and one terrain-collision mesh), plus the editable Blender source scene and manifest:

| Output | Contents |
|---|---|
| `Characters/EOTR_Hero_RiftAwakening.fbx` | Rigged hero with Rift Awakening visual identity |
| `Characters/EOTR_Hero_WildheartAscension.fbx` | Separate organic/antler/leaf silhouette |
| `Characters/EOTR_Hero_AstralAscendant.fbx` | Separate astral halo/orbit armour silhouette |
| `Characters/EOTR_Hero_RiftSovereign.fbx` | Separate final-form crown/spine/rift silhouette |
| `Environment/EOTR_VerdantReach_Environment_LOD0.fbx` | Composed first-region forest, river, ruins, bridge and shrine |
| `Environment/EOTR_VerdantReach_Environment_LOD1.fbx` | Decimated mobile LOD |
| `Environment/EOTR_VerdantReach_Environment_LOD2.fbx` | Far-distance mobile LOD |
| `Tools/Blender/Generated/Source/EOTR_Art_Source.blend` | Editable Blender source scene, deliberately outside Unity's `Assets/` import tree |
| `EOTR_Art_Manifest.json` | Tool version, geometry counts, bone counts, clips, file hashes and paths |

The hero variants share the same humanoid skeleton layout and hand/back attachment sockets. Their armour shapes, energy structures, silhouettes and finisher clips are different; they are not simple material recolours.

The character source creates an armature, bone-weighted mesh, humanoid joint hierarchy and NLA animation clips for idle, walk, run, light attack, heavy attack, dodge, transformation entry/exit and a form-specific signature move.

## Run locally (not required by the owner)

From the repository root, with Blender 5.2.5 installed:

```bash
blender --background --factory-startup --python Tools/Blender/generate_eotr_assets.py -- \
  --output-dir Assets/EchoesOfTheRift/Art/Generated
```

The owner does not need to install Blender. The workflow `.github/workflows/blender-art-pipeline.yml` runs this in GitHub's cloud runner when the Blender source or pipeline changes, validates all eight generated assets and their hashes, checks the four 19-clip hero libraries and editable `.blend` file, runs the repository source test gate, and commits FBX/manifest output under `Assets/` plus the editable source under `Tools/Blender/Generated/Source/`. The `.blend` master is intentionally outside Unity's asset-import tree, so Unity can consume the FBX files without requiring Blender on the Unity machine.

## Unity import boundary

The FBX files are authored in Blender's Z-up metre units and exported with the FBX Unity axis conversion (Y-up). The Unity Editor import postprocessor sets consistent scale, normals, tangents, URP/Lit material conversion, mesh compression and animation settings, then builds hero prefabs/controllers and a three-level LODGroup. It imports the terrain-only FBX as a non-convex MeshCollider and attaches it as a non-rendering child of the environment prefab. RegionGrayboxSceneBuilder places that prefab in Verdant Reach and retains the graybox recipe only as a fallback when the imported prefab is unavailable. That Unity import step must still be verified by a real Unity Editor/UBA import; successful Blender export does not prove Unity import, animation retargeting, scene integration or Android runtime behaviour.

## Quality boundary

These are original stylized production-foundation assets, not the final complete AAA art set. The first batch establishes a reproducible modelling/rigging/animation/export/import pipeline and a first authored Verdant Reach landmark kit. Final high-resolution sculpting, UV texture painting, hand-authored animation polish, bespoke creature/boss models, village/dungeon interiors, terrain art, water shader, VFX, audio and Realme X2 Pro profiling remain separate acceptance items.


## Additive Android AAA region pipeline

The original `generate_region_expansions.py` is retained byte-for-byte as the original authoring tool. The active Android AAA branch uses a separate `generate_aaa_region_expansions.py` derivative, which adds mobile water and wind-foliage material roles and the expanded Hollow Citadel Rift Gate. It starts from the same preserved `EOTR_Art_Source.blend`, writes only additive region/actor source and FBX outputs, and never overwrites the original master or original generator.


### Immutable original region source and AAA derivative

The region expansion workflow preserves `EOTR_Region_Expansion_Source.blend` byte-for-byte and saves the expanded Android AAA variant as `EOTR_AAA_Region_Expansion_Source.blend`. It hashes all three existing Blender sources and the original eight FBX assets before generation, rechecks them after generation, and commits only the new AAA region source plus additive regional FBX exports. Existing hero/enemy/boss/NPC/merchant rigs are never regenerated by the region workflow.
