# Original art source manifest

This Godot port reuses the original project art without regeneration.

Copied exactly from the Unity repository:

- Four FBX hero form models:
  - EOTR_Hero_RiftAwakening.fbx
  - EOTR_Hero_WildheartAscension.fbx
  - EOTR_Hero_AstralAscendant.fbx
  - EOTR_Hero_RiftSovereign.fbx
- Verdant Reach environment FBX LOD0/LOD1/LOD2.
- Verdant Reach terrain collision FBX.
- Original Blender source scene EOTR_Art_Source.blend.
- Existing generator source and EOTR_Art_Manifest.json.

The original SHA-256/geometry/rig manifest is kept alongside the assets. Do not run the Blender generator during migration, overwrite imported FBX files or replace them with new placeholder art. Existing primitive enemy/boss geometry is only a temporary gameplay test fixture because production enemy and boss art is not present in the verified original art batch.
