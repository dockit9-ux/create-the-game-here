from pathlib import Path

ROOT = Path(__file__).resolve().parents[1]


def read(path: str) -> str:
    return (ROOT / path).read_text(encoding="utf-8")


def test_blender_settlement_meshes_generate_a_secondary_uv2_atlas_without_replacing_material_uv0():
    source = read("Tools/Blender/generate_settlement_expansions.py")
    workflow = read(".github/workflows/blender-settlement-expansion.yml")
    assert "def generate_lightmap_uv2(obj, region_id):" in source
    assert 'PREF_NEW_UVLAYER=True' in source
    assert 'PREF_PACK_IN_ONE=True' in source
    assert 'PREF_BOX_DIV=24' in source
    assert '"UV2_Lightmap"' in source
    assert 'mesh.uv_layers.active_render_index = original_render_index' in source
    assert '"eotr_lightmap_uv2": True' in source
    assert '"uv2_generated_from_uv0":True' in source
    assert 'assert item.get("uv2_layer") == "UV2_Lightmap"' in workflow
    assert 'assert item.get("uv2_loop_count", 0) > 0' in workflow
    assert 'assert item.get("uv2_generated_from_uv0") is True' in workflow


def test_godot_bakes_only_nearfield_settlement_lod0_and_keeps_far_lods_out_of_static_lightmaps():
    plugin = read("godot/addons/eotr_art_pipeline/EotrArtPipelinePlugin.cs")
    assert "giMode: index == 0 ? 1 : 0" in plugin
    assert 'copy.Set("gi_mode", giMode)' in plugin
    assert "HasValidLightmapUv2(staticMesh.Mesh)" in plugin
    assert 'arrays[(int)Mesh.ArrayType.TexUV2].AsVector2Array()' in plugin
    assert 'Name = "SettlementLightmapGI"' in plugin
    assert 'lightmap.Set("bounces", 2)' in plugin
    assert 'lightmap.Set("max_texture_size", 4096)' in plugin
    assert 'lightmap.Set("environment_mode", 3)' in plugin
    assert 'lightmap.Set("generate_probes_subdiv", 1)' in plugin


def test_every_settlement_interior_gets_a_static_bake_light_and_box_projected_reflection_probe():
    plugin = read("godot/addons/eotr_art_pipeline/EotrArtPipelinePlugin.cs")
    assert "CreateSettlementLightmapRig(root, \"verdant_reach\")" in plugin
    assert "CreateSettlementLightmapRig(root, region.Id)" in plugin
    assert 'Name = "SettlementInteriorReflection_" + buildingId' in plugin
    assert 'reflection.Set("box_projection", true)' in plugin
    assert 'reflection.UpdateMode = ReflectionProbe.UpdateModeEnum.Once' in plugin
    assert "CreateSettlementStaticBakeLight(" in plugin
    assert "staticLightCount += 3" in plugin
    assert "probeCount != 5 || staticLightCount != 15" in plugin
    assert "environment=3;lights=15;reflections=5" in plugin
    assert 'Name = "SettlementInteriorBakeLight_" + buildingId + "_" + fixture' in plugin
    assert 'light.Set("light_bake_mode", 1)' in plugin
    builder = read("godot/Scripts/World/WorldBuilder.cs")
    assert "FindDescendants<ReflectionProbe>(this).Count()" in builder
    assert 'probe.IsInGroup("world_reflection_probe")' in builder
    runner = read("godot/Scripts/Tests/TestRunner.cs")
    assert "activeWorld.MobileReflectionProbeCount == 7" in runner
    assert "TestRegionalSettlementLightmapRig(" in runner
    assert 'mesh.Get("gi_mode").AsInt32() != 1' in runner
    assert "Mesh.ArrayType.TexUV2" in runner
    assert 'light.Get("light_bake_mode").AsInt32() != 1' in runner
    assert "interiorBakeLights.Length != 15" in runner
    assert 'bakeStatus is not ("uv2-ready-not-baked" or "baked-preserved" or "bake-invalidated")' in runner


def test_runtime_lightmap_bake_is_not_claimed_until_editor_lightmap_data_exists():
    plugin = read("godot/addons/eotr_art_pipeline/EotrArtPipelinePlugin.cs")
    assert 'lightmap.SetMeta("eotr_lightmap_bake_status", "uv2-ready-not-baked")' in plugin
    assert "editorBakeRequired=True" in plugin
    assert "PreserveMatchingBakedLightmapData(root, path)" in plugin
    assert "eotr_lightmap_bake_fingerprint" in plugin
    assert "GetUserCount() > 0" in plugin
    assert 'SetMeta("eotr_lightmap_bake_status", "baked-preserved")' in plugin
    assert 'SetMeta("eotr_lightmap_bake_status", "bake-invalidated")' in plugin

def test_godot_source_validation_waits_for_uv2_lightmap_assets_before_importing_region_scenes():
    workflow = read(".github/workflows/godot-source-validation.yml")
    assert 'lod0.get("uv2_layer") != "UV2_Lightmap"' in workflow
    assert 'lod0.get("uv2_generated_from_uv0") is not True' in workflow
    assert 'lod0.get("lightmap_static_candidate") is not True' in workflow
    assert "uv2_missing.append(" in workflow
    assert "missing.extend(uv2_missing)" in workflow

def test_editor_lightmap_assistant_opens_and_selects_the_saved_lightmap_node_for_all_five_regions():
    plugin = read("godot/addons/eotr_art_pipeline/EotrArtPipelinePlugin.cs")
    for region, scene in (
        ("Verdant Reach", "EOTR_VerdantReach_Art.tscn"),
        ("Ember Scar", "EOTR_EmberScar_AAA_Art.tscn"),
        ("Frostveil", "EOTR_Frostveil_AAA_Art.tscn"),
        ("Drowned Mire", "EOTR_DrownedMire_AAA_Art.tscn"),
        ("Hollow Citadel", "EOTR_HollowCitadel_AAA_Art.tscn"),
    ):
        assert f'"{region}"' in plugin
        assert scene in plugin
    assert "private void AddLightmapBakeSceneMenuItems()" in plugin
    assert "private void OpenLightmapBakeScene(string scenePath, string regionLabel)" in plugin
    assert "EditorInterface.Singleton.OpenSceneFromPath(scenePath)" in plugin
    assert "EditorInterface.Singleton.GetEditedSceneRoot()" in plugin
    assert "EditorInterface.Singleton.EditNode(lightmap)" in plugin
    assert "bakedUsers={bakedUsers}; status={status}" in plugin
    assert "Select Bake Lightmaps in the 3D editor toolbar" in plugin
    assert "LightmapGIEditorPlugin" not in plugin
    assert "Call(\\"_bake\\"" not in plugin


def test_lightmap_bake_documentation_lists_exact_five_scene_paths_and_reload_validation():
    docs = read("Documentation/GODOT_LIGHTMAP_BAKING.md")
    for scene in (
        "EOTR_VerdantReach_Art.tscn",
        "EOTR_EmberScar_AAA_Art.tscn",
        "EOTR_Frostveil_AAA_Art.tscn",
        "EOTR_DrownedMire_AAA_Art.tscn",
        "EOTR_HollowCitadel_AAA_Art.tscn",
    ):
        assert scene in docs
    assert "Open and Select Bake Scene" in docs
    assert "GetUserCount() > 0" in docs or "user count is greater than zero" in docs
    assert "uv2-ready-not-baked" in docs
