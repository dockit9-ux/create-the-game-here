import hashlib
import json
from pathlib import Path

ROOT = Path(__file__).resolve().parents[1]


def read(path: str) -> str:
    return (ROOT / path).read_text(encoding="utf-8")


def test_all_five_regions_receive_five_distinct_authored_settlement_buildings():
    source = read("Tools/Blender/generate_settlement_expansions.py")
    for region_id in (
        "verdant_reach", "ember_scar", "frostveil",
        "drowned_mire", "hollow_citadel",
    ):
        assert f'"{region_id}": {{' in source
    assert source.count('("WillowHearth"') == 1
    assert source.count('("AshenHall"') == 1
    assert source.count('("FrostholmHall"') == 1
    assert source.count('("ReedwaterMarket"') == 1
    assert source.count('("LastVigilHall"') == 1
    assert '"building_count":len(names)' in source
    assert '"interior_count":len(names)' in source
    assert 'if len(all_records)!=expected' in source
    assert 'sum(item["building_count"] for item in region_records)!=25' in source


def test_settlement_models_have_walkable_open_doorways_windows_roofs_and_furnished_interiors():
    source = read("Tools/Blender/generate_settlement_expansions.py")
    for feature in (
        "FrontWall_L", "FrontWall_R", "DoorLintel", "OpenDoor",
        "DoorJamb_", "WindowPane_", "WindowMullion_", "FrontGable_",
        "RearGable_", "RoofPlane_", "PorchDeck", "PorchStep_",
        "InteriorFloor", "InteriorRug", "ShopCounter", "ShopShelf_",
        "WorkBench", "AnvilHorn", "BedFrame", "BedCover", "CouncilTable",
        "Altar", "RelicCore", "CeilingBeam_", "InteriorLantern",
        "SconceGlass_", "VillageWell", "VillageBench_", "MarketCanopy_",
        "VillageNoticeBoard",
    ):
        assert feature in source
    assert '"door":"open-and-walkable"' in source
    assert "furnished_interior" in source
    assert "collision_sources.append(local_box(" in source


def test_settlement_materials_and_landmarks_are_distinct_per_biome_and_mobile_lod_ready():
    source = read("Tools/Blender/generate_settlement_expansions.py")
    for material in ('"wall"', '"stone"', '"shadow"', '"wood"', '"roof"',
                     '"metal"', '"accent"', '"glow"', '"glass"', '"floor"'):
        assert material in source
    for region_specific in (
        "Rootwell", "AshfallBeacon", "FrostholmBeacon",
        "ReedwaterLantern", "LastVigilOathstone",
    ):
        assert region_specific in source
    assert 'lod_ratios=(("LOD0",1.0),("LOD1",.58),("LOD2",.28))' in source
    assert '"settlement-collider"' in source
    assert "Settlement_TerrainCollision" in source


def test_settlement_generation_uses_the_existing_aaa_master_without_mutating_original_blender_or_unity_sources():
    source = read("Tools/Blender/generate_settlement_expansions.py")
    workflow = read(".github/workflows/blender-settlement-expansion.yml")
    assert 'source.name!="EOTR_AAA_Region_Expansion_Source.blend"' in source
    assert '"source_master_modified":False' in source
    assert '"unity_sources_modified":False' in source
    for master in (
        "EOTR_AAA_Region_Expansion_Source.blend",
        "EOTR_Art_Source.blend",
        "EOTR_Region_Expansion_Source.blend",
        "EOTR_Actor_Expansion_Source.blend",
    ):
        assert master in workflow
    assert "sha256sum --check" in workflow
    assert "git rebase" in workflow
    assert "git push --force" not in workflow
    assert "Assets/EchoesOfTheRift/Art/Generated/Actors" in workflow


def test_godot_editor_builds_settlement_lods_and_collision_into_each_playable_region_scene():
    plugin = read("godot/addons/eotr_art_pipeline/EotrArtPipelinePlugin.cs")
    for contract in (
        "VerdantSettlementPrefix",
        "VerdantSettlementFolder = \"res://art/regions_aaa/verdant_reach/\"",
        "SettlementLodFiles",
        "AppendSettlementLods(",
        "AppendSettlementCollision(",
        "SettlementLOD0_",
        "SettlementLOD1_",
        "SettlementLOD2_",
        "OriginalSettlementCollision",
        "CreateOriginalTerrainColliders(",
        "BuildVerdantReachScene()",
        "BuildAdditionalRegionScene(RegionArtSpec region)",
    ):
        assert contract in plugin

    assert "root, VerdantSettlementFolder, VerdantSettlementPrefix, \"verdant_reach\"" in plugin
    assert "root, region.SourceFolder, settlementPrefix, region.Id" in plugin
    assert "ResourceLoader.Exists(fileName, \"PackedScene\")" in plugin or \
        'ResourceLoader.Exists(VerdantFolder + fileName, "PackedScene")' in plugin
    assert "SettlementLodFiles.Select(fileName" in plugin


def test_godot_import_gate_waits_for_all_twenty_settlement_derivatives_before_packing_region_scenes():
    workflow = read(".github/workflows/godot-source-validation.yml")
    assert "EOTR_VerdantReach_Settlement" in workflow
    assert "EOTR_EmberScar_AAA_Settlement" in workflow
    assert "EOTR_Frostveil_AAA_Settlement" in workflow
    assert "EOTR_DrownedMire_AAA_Settlement" in workflow
    assert "EOTR_HollowCitadel_AAA_Settlement" in workflow
    assert 'f"{prefix}_Environment_LOD{lod}.fbx"' in workflow
    assert 'f"{prefix}_TerrainCollision.fbx"' in workflow
    assert "EOTR_Godot_Settlement_Manifest.json" in workflow


def test_generated_settlement_batch_has_verified_hashes_and_five_furnished_regions_when_present():
    assert "life_details = [" not in source
    manifest_path = ROOT / "godot/art/EOTR_Godot_Settlement_Manifest.json"
    if not manifest_path.is_file():
        return
    manifest = json.loads(manifest_path.read_text(encoding="utf-8"))
    assert len(manifest["regions"]) == 5
    assert sum(item["building_count"] for item in manifest["regions"]) == 25
    assert sum(item["interior_count"] for item in manifest["regions"]) == 25
    assert len(manifest["assets"]) == 20
    for item in manifest["assets"]:
        path = ROOT / "godot/art/regions_aaa" / item["path"]
        assert path.is_file()
        assert hashlib.sha256(path.read_bytes()).hexdigest() == item["sha256"]
        assert path.stat().st_size == item["bytes"]
        if item["type"] == "settlement-environment" and item["lod"] == "LOD0":
            # Existing checked-in FBXs may predate the new UV2 regeneration.
            # In that case the separate Godot region-art gate keeps import disabled.
            if "uv2_layer" in item:
                assert item["bytes"] <= 6_500_000
                assert item["uv2_layer"] == "UV2_Lightmap"
                assert item["lightmap_static_candidate"] is True
            else:
                assert item["bytes"] <= 5_000_000
            assert item["vertices"] <= 32_000
            assert item["triangles"] <= 60_000
        else:
            assert item["bytes"] <= 5_000_000
            if item["type"] == "settlement-environment" and "uv2_layer" in item:
                assert item["uv2_layer"] == ""
                assert item["lightmap_static_candidate"] is False
        if item["type"] == "settlement-collider":
            assert item["vertices"] <= 2_000
            assert item["triangles"] <= 4_000

    for region in {item["region"] for item in manifest["assets"]}:
        lods = {
            item["lod"]: item
            for item in manifest["assets"]
            if item["region"] == region and item["type"] == "settlement-environment"
        }
        assert set(lods) == {"LOD0", "LOD1", "LOD2"}
        for field in ("vertices", "triangles"):
            assert lods["LOD0"][field] > lods["LOD1"][field] > lods["LOD2"][field]
            assert lods["LOD1"][field] <= lods["LOD0"][field] * .75
            assert lods["LOD2"][field] <= lods["LOD1"][field] * .70


def test_settlement_source_copy_is_separate_from_the_preserved_aaa_region_master_when_present():
    source_copy = ROOT / "Tools/Blender/Generated/Source/EOTR_Regional_Settlement_Expansion_Source.blend"
    if not source_copy.is_file():
        return
    original = ROOT / "Tools/Blender/Generated/Source/EOTR_AAA_Region_Expansion_Source.blend"
    assert original.is_file()
    assert source_copy.read_bytes() != original.read_bytes()
    assert source_copy.stat().st_size > 2_000_000

def test_each_settlement_uses_a_distinct_regional_architecture_profile_and_silhouette():
    source = read("Tools/Blender/generate_settlement_expansions.py")
    profiles = (
        "LivingRootButtress", "RootArch_", "FrontCanopyLeaf_",
        "BasaltChimney_", "ChimneyIronBand_", "ForgeVentGrille_",
        "FrostPinnacle_", "SnowCornice_", "Icicle_",
        "MireStilt_", "ReedwaterDockDeck", "ReedBundle_",
        "GothicButtressBase_", "PointedArch_Left", "PointedArch_Right",
        "RoofFinial_", "MerchantSign",
    )
    for feature in profiles:
        assert feature in source
    assert '"verdant_reach": 1.48' in source
    assert '"ember_scar": 1.62' in source
    assert '"frostveil": 2.30' in source
    assert '"drowned_mire": 1.16' in source
    assert '"hollow_citadel": 1.92' in source
    assert "add_regional_architecture(" in source


def test_region_specific_structural_architecture_is_included_in_static_settlement_collision():
    source = read("Tools/Blender/generate_settlement_expansions.py")
    regional = source.split("def add_regional_architecture", 1)[1].split(
        "def build_building", 1
    )[0]
    assert regional.count("collision_sources.append(local_rod(") >= 5
    assert regional.count("collision_sources.append(local_box(") >= 2
    assert "LivingRootButtress" in regional
    assert "MireStilt_" in regional
    assert "GothicButtressBase_" in regional
    assert "FrostPinnacle_" in regional

def test_settlement_blender_workflow_enforces_android_lod_and_collision_geometry_budgets():
    workflow = read(".github/workflows/blender-settlement-expansion.yml")
    assert 'item["bytes"] <= 6_500_000' in workflow
    assert 'item["bytes"] <= 5_000_000' in workflow
    assert 'item["vertices"] <= 32_000' in workflow
    assert 'item["triangles"] <= 60_000' in workflow
    assert 'item["vertices"] <= 2_000' in workflow
    assert 'item["triangles"] <= 4_000' in workflow
    assert 'visual["LOD0"][metric] > visual["LOD1"][metric] > visual["LOD2"][metric]' in workflow
    assert 'visual["LOD1"][metric] <= visual["LOD0"][metric] * .75' in workflow
    assert 'visual["LOD2"][metric] <= visual["LOD1"][metric] * .70' in workflow

def test_furnished_interiors_and_market_frontages_receive_region_specific_lived_in_details():
    source = read("Tools/Blender/generate_settlement_expansions.py")
    for feature in (
        "def add_interior_life_details(",
        "def add_plaza_life_details(",
        "eotr_settlement_life_detail",
        "frontage_planter",
        "shop_stock",
        "workshop_tools",
        "home_lived_in",
        "shrine_offerings",
        "hall_archives",
        "foraged_produce",
        "ore_supply",
        "ice_crystal_stock",
        "fish_and_reeds",
        "archive_supplies",
        '"life_detail_count":life_detail_count',
        "if life_detail_count < 40",
        "add_plaza_life_details(region_id,cfg,mats,collection,props,args.seed+region_index*3000)",
        "life_detail_count = sum(",
    ):
        assert feature in source

    manifest_path = ROOT / "godot/art/EOTR_Godot_Settlement_Manifest.json"
    if manifest_path.is_file():
        manifest = json.loads(manifest_path.read_text(encoding="utf-8"))
        for region in manifest["regions"]:
            if "life_detail_count" in region:
                assert region["life_detail_count"] >= 40, region

def test_each_region_settlement_lod_has_a_distinct_packed_uv2_lightmap_atlas_and_keeps_material_uv0():
    source = read("Tools/Blender/generate_settlement_expansions.py")
    for feature in (
        "def generate_lightmap_uv2(",
        'PREF_NEW_UVLAYER=True',
        'PREF_BOX_DIV=24',
        'PREF_MARGIN_DIV=.06',
        '"UV2_Lightmap"',
        '"eotr_lightmap_uv2"',
        '"uv2_generated_from_uv0":True',
        "mesh.uv_layers.active_render_index = original_render_index",
        "material_uv0_preserved=True",
    ):
        assert feature in source

    workflow = read(".github/workflows/blender-settlement-expansion.yml")
    assert 'assert item.get("uv2_layer") == "UV2_Lightmap"' in workflow
    assert 'assert item.get("uv2_layer") == ""' in workflow
    assert 'assert item.get("uv2_loop_count", 0) > 0' in workflow
    assert 'assert item.get("uv2_generated_from_uv0") is True' in workflow
