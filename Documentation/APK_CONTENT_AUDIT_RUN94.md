# APK content audit — run #94

Date: 2026-12-14
Repository: dockit9-ux/create-the-game-here
Branch: feature/godot-mobile-rendering-foundation
Workflow: https://github.com/dockit9-ux/create-the-game-here/actions/runs/49340634757

## Package verification

- APK path in workflow artifact: EchoesOfTheRift-debug.apk
- APK size: 47,074,829 bytes.
- SHA-256: 06e2dc61e52df3d9cc949400ec62086d892d6cf1fcd6480dd944777ffb6ad050.
- ZIP/archive integrity: passed.
- AndroidManifest.xml: present.
- ABI payload: arm64-v8a native libraries present.
- Managed gameplay assembly: assets/.godot/mono/publish/arm64/EchoesOfTheRift.dll (904,192 bytes).
- Native Godot Android library: lib/arm64-v8a/libgodot_android.so (70,189,128 bytes uncompressed).
- Archive entries: 371.

The APK size is dominated by the compressed native Godot and .NET/Mono runtime plus the current managed project. It is not evidence of a large finished game's art/content.

## Imported original 3D assets found in the APK

Exactly eight original FBX resources are represented as Godot imported scene resources:

1. EOTR_Hero_RiftAwakening — hero transformation rig/clips.
2. EOTR_Hero_WildheartAscension — hero transformation rig/clips.
3. EOTR_Hero_AstralAscendant — hero transformation rig/clips.
4. EOTR_Hero_RiftSovereign — hero transformation rig/clips.
5. EOTR_VerdantReach_Environment_LOD0.
6. EOTR_VerdantReach_Environment_LOD1.
7. EOTR_VerdantReach_Environment_LOD2.
8. EOTR_VerdantReach_TerrainCollision.

The original .blend, source generator and manifest remain preserved in Git, not in the Android runtime package.

## Art/content absences confirmed

- No production enemy-character models.
- No production boss models.
- No production NPC character models.
- No Ember Scar environment batch.
- No Frostveil environment batch.
- No Drowned Mire environment batch.
- No Hollow Citadel environment batch.
- No game music or sound-effect files.
- No complete production VFX/texture batch.

## Runtime scene scope visible in source

- Eight source .tscn scenes exist: player, enemy, boss, energy projectile, gameplay, main menu, opening cinematic and test runner.
- WorldBuilder accepts Verdant Reach only. It loads the three original Verdant environment LODs and terrain collision; adds one Forest Shrine interaction and one bridge discovery trigger.
- WorldBuilder deliberately refuses to create substitute environments and does not spawn enemy/boss encounters unless original character models exist.
- enemy.tscn and boss.tscn currently use capsule mesh visuals. They are validation scaffolds, not production characters. They are not accepted as the game's enemy/boss art.
- The game's world data contains five region records and 36 map-location definitions, but four regions are not real built environments. Data records are not the same thing as authored playable regions.

## QA meaning

Run #94 passed 131 automated C# logic/save/scene-contract smoke checks and exported the ARM64 APK. It did not provide a complete gameplay playthrough, an installed-device result on the Realme X2 Pro, actual 60 FPS or thermal/battery measurements, or acceptance of all animation playback, touch controls, audio or five-region world content.

This is a transparent inventory of the CI artifact, not a final release claim.