#!/usr/bin/env python3
"""Validate project structure and exact preservation of original source art.
Godot import, .NET compilation and C# runtime tests remain the real technical acceptance checks.
"""
from __future__ import annotations

import hashlib
from pathlib import Path

ROOT = Path(__file__).resolve().parents[1]


def require(condition: bool, message: str) -> None:
    if not condition:
        raise SystemExit(f"FAIL: {message}")
    print(f"PASS: {message}")


def git_blob_sha1(path: Path) -> str:
    data = path.read_bytes()
    header = f"blob {len(data)}\0".encode("ascii")
    return hashlib.sha1(header + data).hexdigest()


def main() -> None:
    project = (ROOT / "project.godot").read_text(encoding="utf-8")
    require('config/name="ECHOES OF THE RIFT"' in project, "project identity")
    require('config/features=PackedStringArray("4.8", "C#")' in project, "Godot 4.8 C# feature pin")
    require('renderer/rendering_method="mobile"' in project, "mobile renderer selected")
    require('textures/vram_compression/import_etc2_astc=true' in project,
            "Android ETC2/ASTC VRAM texture compression enabled")
    require('occlusion_culling/use_occlusion_culling=true' in project,
            "selective static interior occlusion culling enabled for Android Mobile")
    require('3d/physics_engine="Jolt Physics"' in project,
            "Jolt Physics selected for 3D simulation")
    require("common/physics_ticks_per_second=60" in project,
            "60 Hz fixed physics tick configured")
    require("common/physics_interpolation=true" in project,
            "physics interpolation enabled for render smoothness")
    source_ignore = ROOT / "art/source/.gdignore"
    require(source_ignore.is_file() and source_ignore.read_bytes() == b"",
            "source-only Blender folder is hidden from Godot import without removing Git sources")
    require('window/handheld/orientation=0' in project, "landscape orientation")
    require('run/main_scene="res://scenes/main_menu.tscn"' in project, "main menu entry scene")

    required_autoloads = [
        "GameState", "LocaleService", "ProgressionService", "InventoryService",
        "EquipmentService", "QuestService", "WorldService", "WorldPersistentState",
        "SaveService", "AudioManager", "MobilePerformanceProfile", "RuntimeObjectPool",
        "CraftingService", "ShopService",
    ]
    for name in required_autoloads:
        require(f'{name}="*res://Scripts/' in project, f"C# autoload {name}")

    csproj = (ROOT / "EchoesOfTheRift.csproj").read_text(encoding="utf-8")
    require("Godot.NET.Sdk/4.8.0" in csproj, "Godot .NET SDK 4.8.0")
    require("<TargetFramework>net10.0</TargetFramework>" in csproj, ".NET 10 target")
    solution = ROOT / "EchoesOfTheRift.sln"
    require(solution.is_file(), "Visual Studio solution exists for Godot C# import/export")
    require('"EchoesOfTheRift.csproj"' in solution.read_text(encoding="utf-8"),
            "solution includes the Godot .NET project")

    catalog = (ROOT / "Scripts/Core/GameCatalog.cs").read_text(encoding="utf-8")
    required_regions = ["verdant_reach", "ember_scar", "frostveil", "drowned_mire", "hollow_citadel"]
    require(all(f'"{key}"' in catalog for key in required_regions), "all five regions catalogued")
    for key in [
        "weapon.training_sword", "weapon.single_sword", "weapon.dual_blades",
        "weapon.greatsword", "weapon.spear", "weapon.bow", "weapon.energy",
    ]:
        require(f'["{key}"]' in catalog, f"weapon data {key}")
    for key in ["armour.traveler", "armour.rootguard", "armour.emberplate",
                "armour.frostweave", "armour.rift_aegis"]:
        require(f'["{key}"]' in catalog, f"armour data {key}")
    for key in ["rift_awakening", "wildheart_ascension", "astral_ascendant", "rift_sovereign"]:
        require(f'["{key}"]' in catalog, f"transformation {key}")
    for key in ["spiral_core", "rift_blast", "shadow_flash", "earthbreaker",
                "astral_edge", "nova_burst", "celestial_spear", "void_impact"]:
        require(f'["{key}"]' in catalog, f"ability {key}")
    require(catalog.count('new("') >= 60, "typed gameplay catalogue is present")
    require("BossAttackStyle.MeleeSweep" in catalog and
            "BossAttackStyle.GroundShockwave" in catalog and
            "BossAttackStyle.RiftProjectile" in catalog,
            "all three original boss attack patterns")
    require("CreateOriginalBossPatterns" in catalog and
            ".68f, .32f, CreateOriginalBossPatterns" in catalog,
            "original boss phase thresholds and attack data")

    preset = (ROOT / "export_presets.cfg").read_text(encoding="utf-8")
    require('name="Android Debug"' in preset, "Android export preset")
    require("architectures/arm64-v8a=true" in preset, "ARM64 export enabled")
    require("architectures/armeabi-v7a=false" in preset, "32-bit ABI excluded")
    require("permissions/vibrate=true" in preset, "Android vibration permission")

    required_files = [
        "scenes/main_menu.tscn", "scenes/opening_cinematic.tscn",
        "scenes/gameplay.tscn", "scenes/test_runner.tscn",
        "scenes/actors/player.tscn", "scenes/actors/enemy.tscn", "scenes/actors/boss.tscn",
        "Scripts/Actors/PlayerCharacter.cs", "Scripts/Actors/HeroAnimationDriver.cs",
        "Scripts/Actors/EnemyCharacter.cs", "Scripts/Actors/BossCharacter.cs",
        "Scripts/Actors/EnergyProjectile.cs", "Scripts/Systems/CombatController.cs",
        "Scripts/Systems/MobilePerformanceProfile.cs", "Scripts/Systems/RuntimeObjectPool.cs",
        "Scripts/Systems/TransformationController.cs", "Scripts/Systems/TargetLockController.cs",
        "Scripts/Systems/EquipmentService.cs", "Scripts/Systems/WorldPersistentState.cs",
        "Scripts/Systems/CraftingService.cs", "Scripts/Systems/ShopService.cs",
        "Scripts/World/AmbientVillagerWanderBehaviour.cs",
        "Scripts/World/WorldBuilder.cs", "Scripts/World/WorldLocationTrigger.cs",
        "Scripts/World/EnvironmentalHazard.cs", "Scripts/World/WorldDestructible.cs",
        "Scripts/World/NpcDialogueController.cs", "Scripts/UI/MobileControls.cs",
        "Scripts/UI/GameplayHud.cs", "Scripts/UI/MainMenuController.cs",
        "Scripts/UI/PerformanceDiagnosticsOverlay.cs",
        "scenes/effects/energy_projectile.tscn",
        "art/props/EOTR_HollowCitadel_AAA_VoidVaultGateFrame.fbx",
        "art/props/EOTR_HollowCitadel_AAA_VoidVaultGateLeaf.fbx",
        "Scripts/Tests/TestRunner.cs",
        "tools/configure_lightmap_imports.py",
    ]
    for relative_path in required_files:
        require((ROOT / relative_path).is_file(), f"required C# / scene file {relative_path}")

    lightmap_importer = (ROOT / "tools/configure_lightmap_imports.py").read_text(encoding="utf-8")
    require('"meshes/light_baking"' in lightmap_importer and
            '"meshes/lightmap_texel_size"' in lightmap_importer,
            "static environment FBX import explicitly configures LightmapGI and generated UV2")
    source_validation_workflow = (ROOT.parent / ".github/workflows/godot-source-validation.yml").read_text(encoding="utf-8")
    require("configure_lightmap_imports.py --project-root godot" in source_validation_workflow and
            "configure_lightmap_imports.py --project-root godot --check" in source_validation_workflow,
            "no-APK CI prepares, reimports and verifies LightmapGI configuration")

    # Immutable originals are protected at their Unity / original Blender source paths.
    # Godot art is an additive derivative and is intentionally allowed to evolve.
    original_assets = {
        "Assets/EchoesOfTheRift/Art/Generated/Characters/EOTR_Hero_RiftAwakening.fbx": "48f17baadbcc565779c2aefd06ca147d54c4b2c5",
        "Assets/EchoesOfTheRift/Art/Generated/Characters/EOTR_Hero_WildheartAscension.fbx": "8399886f998ece186535ce471bf65c642d21a671",
        "Assets/EchoesOfTheRift/Art/Generated/Characters/EOTR_Hero_AstralAscendant.fbx": "2f704c3fedb0f25350a7f04895c00a7f27b051ad",
        "Assets/EchoesOfTheRift/Art/Generated/Characters/EOTR_Hero_RiftSovereign.fbx": "4b0d8950e2cca194176795ad9d9adcfc8971348f",
        "Assets/EchoesOfTheRift/Art/Generated/Environment/EOTR_VerdantReach_Environment_LOD0.fbx": "e3fa98e23de73ce389223bf03237b706a87ce6e1",
        "Assets/EchoesOfTheRift/Art/Generated/Environment/EOTR_VerdantReach_Environment_LOD1.fbx": "28f45bb2372fa178fbfd8b16e39b65e95c86374f",
        "Assets/EchoesOfTheRift/Art/Generated/Environment/EOTR_VerdantReach_Environment_LOD2.fbx": "deb00a22a5fc9c7cfaf4b7a846debaf54e16728e",
        "Assets/EchoesOfTheRift/Art/Generated/Environment/Collision/EOTR_VerdantReach_TerrainCollision.fbx": "71d33134390e20d6d36c9d07b77a7ea866ca90e6",
        "Tools/Blender/Generated/Source/EOTR_Art_Source.blend": "3bfbc0d0e2ab462a5bbe8fe39d9bc50211bb9e3a",
        "Assets/EchoesOfTheRift/Art/Generated/EOTR_Art_Manifest.json": "8f090f3329673d224f48d2211f65b05c7a47c876",
    }
    repository_root = ROOT.parent
    for relative_path, expected_sha in original_assets.items():
        path = repository_root / relative_path
        require(path.is_file(), f"immutable original art source exists: {relative_path}")
        require(git_blob_sha1(path) == expected_sha,
                f"immutable original art unchanged byte-for-byte: {relative_path}")

    # These are mutable Godot-only derivatives. Require their presence, not the
    # obsolete hashes of the copied FBXs that predated the corrected rig pipeline.
    required_godot_derivatives = [
        "art/characters/EOTR_Hero_RiftAwakening.fbx",
        "art/characters/EOTR_Hero_WildheartAscension.fbx",
        "art/characters/EOTR_Hero_AstralAscendant.fbx",
        "art/characters/EOTR_Hero_RiftSovereign.fbx",
        "art/verdant_reach/EOTR_VerdantReach_Environment_LOD0.fbx",
        "art/verdant_reach/EOTR_VerdantReach_Environment_LOD1.fbx",
        "art/verdant_reach/EOTR_VerdantReach_Environment_LOD2.fbx",
        "art/verdant_reach/EOTR_VerdantReach_TerrainCollision.fbx",
        "art/source/EOTR_Art_Godot_Derived_Source.blend",
        "art/EOTR_Godot_Art_Manifest.json",
    ]
    for relative_path in required_godot_derivatives:
        require((ROOT / relative_path).is_file(),
                f"Godot-derived art output exists: {relative_path}")

    original_blender_tools = {
        "generate_eotr_assets.py": "0ede70cf80865aae4717118f5449ba30bac27f01",
        "generate_region_expansions.py": "4a7a59d2381b420348722495d2c1949ce3b63a49",
        "generate_actor_expansions.py": "d88415cdae1cb392309154ba47acc42750ba6734",
        "validate_eotr_blend_source.py": "cd9343381f5308a3a947eb73a585ab03cdc5442b",
    }
    for filename, expected_sha in original_blender_tools.items():
        original_tool = ROOT.parent / "Tools/Blender" / filename
        require(original_tool.is_file(), f"original Blender authoring tool preserved: {filename}")
        require(
            git_blob_sha1(original_tool) == expected_sha,
            f"original Blender authoring tool unchanged byte-for-byte: {filename}",
        )

    adapted_tools = {
        "generate_eotr_assets.py",
        "generate_region_expansions.py",
        "generate_actor_expansions.py",
        "generate_willowhaven_elder_hall.py",
    }
    for filename in adapted_tools:
        godot_tool = ROOT / "art/source" / filename
        require(godot_tool.is_file(), f"Godot-side path-adapted Blender tool exists: {filename}")

    # The Godot runtime is C#; Blender and source scripts remain preserved but never run in CI.
    for path in (ROOT / "Scripts").rglob("*.gd"):
        raise SystemExit(f"Unexpected GDScript runtime file: {path}")

    backdrop = (ROOT / "Scripts/UI/MainMenuBackdrop.cs").read_text(encoding="utf-8")
    require("EOTR_VerdantReach_Environment_LOD0.fbx" in backdrop, "menu uses original environment FBX")
    require("EOTR_Hero_RiftAwakening.fbx" in backdrop, "menu uses original hero FBX")
    require("AddOriginalModel(" in backdrop and
            "new CapsuleMesh" not in backdrop and "new BoxMesh" not in backdrop and
            "CreateSubstituteHero" not in backdrop and "CreateSubstituteEnvironment" not in backdrop,
            "menu keeps original hero/environment FBX and limits generated geometry to additive light/particle presentation")
    require("BuildAncientSourceLights" in backdrop and "BuildAmbientMotes" in backdrop,
            "menu adds bounded atmosphere without replacing original world or character assets")
    opening_cinematic = (ROOT / "Scripts/UI/OpeningCinematic.cs").read_text(encoding="utf-8")
    require(
        "HeroAnimationDriver" in opening_cinematic and
        "BindOriginalHero(hero)" in opening_cinematic and
        'PlayAction("Cinematic_RiftAwakening")' in opening_cinematic and
        '"private AnimationPlayer"' not in opening_cinematic and
        "PlayPreferredHeroClip" not in opening_cinematic,
        "opening cinematic uses the shared full-body hero animation, face, gaze and IK driver",
    )
    world_builder = (ROOT / "Scripts/World/WorldBuilder.cs").read_text(encoding="utf-8")
    require("TemporaryRegionCollisionFallback" not in world_builder, "no generated floor substitute")
    require("CreateTemporaryFloorCollision" not in world_builder, "no fallback world collision")
    require("new BoxMesh" not in world_builder and "new SphereMesh" not in world_builder,
            "world does not generate substitute environment art")
    require(
        "GD.Load<PackedScene>(WillowhavenInteriorScenePath)" in world_builder and
        "TryAttachWillowhavenElderHall" in world_builder,
        "Willowhaven is loaded from a dedicated Blender-authored FBX scene",
    )
    require(
        (ROOT / "art/source/generate_willowhaven_elder_hall.py").is_file(),
        "Willowhaven Blender FBX authoring source is preserved",
    )

    print("GODOT_CSHARP_PROJECT_VALIDATION=PASSED")


if __name__ == "__main__":
    main()

# Runtime pooling and diagnostics are first-class Godot C# systems.

# Mobile pipeline diagnostics and the first combat effect are prewarmed from the menu.
