#!/usr/bin/env python3
"""Repository-level source/asset contracts. Godot and dotnet do the real import/compile checks in CI."""
from pathlib import Path

ROOT = Path(__file__).resolve().parents[1]

def require(condition: bool, message: str) -> None:
    if not condition:
        raise SystemExit(f"FAIL: {message}")
    print(f"PASS: {message}")

def main() -> None:
    project = (ROOT / "project.godot").read_text(encoding="utf-8")
    require('config/name="ECHOES OF THE RIFT"' in project, "project identity")
    require('config/features=PackedStringArray("4.8", "C#")' in project, "Godot 4.8 C# feature pin")
    require('renderer/rendering_method="mobile"' in project, "mobile renderer selected")
    require('window/handheld/orientation=0' in project, "landscape orientation")
    require('run/main_scene="res://scenes/main_menu.tscn"' in project, "main menu entry scene")
    require('GameState="*res://Scripts/Core/GameState.cs"' in project, "C# GameState autoload")
    for name in ["LocaleService", "ProgressionService", "InventoryService", "QuestService",
                 "WorldService", "SaveService", "AudioManager"]:
        require(f'{name}="*res://Scripts/' in project, f"C# autoload {name}")

    csproj = (ROOT / "EchoesOfTheRift.csproj").read_text(encoding="utf-8")
    require('Godot.NET.Sdk/4.8.0' in csproj, "Godot .NET SDK 4.8.0")
    require('<TargetFramework>net10.0</TargetFramework>' in csproj, ".NET 10 target")

    catalog = (ROOT / "Scripts/Core/GameCatalog.cs").read_text(encoding="utf-8")
    required_regions = ["verdant_reach", "ember_scar", "frostveil", "drowned_mire", "hollow_citadel"]
    require(all(f'"{key}"' in catalog for key in required_regions), "all five regions catalogued")
    for key in ["single_sword", "dual_blades", "greatsword", "spear", "bow", "energy_weapon"]:
        require(f'["{key}"]' in catalog, f"weapon category {key}")
    for key in ["rift_awakening", "wildheart_ascension", "astral_ascendant", "rift_sovereign"]:
        require(f'["{key}"]' in catalog, f"transformation {key}")
    for key in ["spiral_core", "rift_blast", "shadow_flash", "earthbreaker",
                "astral_edge", "nova_burst", "celestial_spear", "void_impact"]:
        require(f'["{key}"]' in catalog, f"ability {key}")
    require(catalog.count('new("') >= 20, "typed catalog records are present")

    preset = (ROOT / "export_presets.cfg").read_text(encoding="utf-8")
    require('name="Android Debug"' in preset, "Android export preset")
    require("architectures/arm64-v8a=true" in preset, "ARM64 export enabled")
    require("architectures/armeabi-v7a=false" in preset, "32-bit ABI excluded")
    required_files = [
        "scenes/main_menu.tscn", "scenes/opening_cinematic.tscn",
        "scenes/gameplay.tscn", "scenes/test_runner.tscn",
        "scenes/actors/player.tscn", "scenes/actors/enemy.tscn", "scenes/actors/boss.tscn",
        "Scripts/Actors/PlayerCharacter.cs", "Scripts/Actors/EnemyCharacter.cs",
        "Scripts/Actors/BossCharacter.cs", "Scripts/Actors/EnergyProjectile.cs",
        "Scripts/Systems/CombatController.cs", "Scripts/Systems/TransformationController.cs",
        "Scripts/World/WorldBuilder.cs", "Scripts/UI/MobileControls.cs",
        "Scripts/UI/GameplayHud.cs", "Scripts/UI/MainMenuController.cs",
        "Scripts/Tests/TestRunner.cs"
    ]
    for path in required_files:
        require((ROOT / path).is_file(), f"required C# / scene file {path}")

    original_assets = [
        "art/characters/EOTR_Hero_RiftAwakening.fbx",
        "art/characters/EOTR_Hero_WildheartAscension.fbx",
        "art/characters/EOTR_Hero_AstralAscendant.fbx",
        "art/characters/EOTR_Hero_RiftSovereign.fbx",
        "art/verdant_reach/EOTR_VerdantReach_Environment_LOD0.fbx",
        "art/verdant_reach/EOTR_VerdantReach_Environment_LOD1.fbx",
        "art/verdant_reach/EOTR_VerdantReach_Environment_LOD2.fbx",
        "art/verdant_reach/EOTR_VerdantReach_TerrainCollision.fbx",
        "art/source/EOTR_Art_Source.blend",
        "art/source/generate_eotr_assets.py",
        "art/source/EOTR_Art_Manifest.json"
    ]
    for path in original_assets:
        require((ROOT / path).is_file(), f"preserved original art source {path}")

    for path in (ROOT / "Scripts").rglob("*.gd"):
        raise SystemExit(f"Unexpected GDScript runtime file: {path}")
    print("GODOT_CSHARP_PROJECT_VALIDATION=PASSED")

if __name__ == "__main__":
    main()
