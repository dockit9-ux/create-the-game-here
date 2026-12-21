from pathlib import Path


ROOT = Path(__file__).resolve().parents[1]
SHADER_PATH = ROOT / "godot" / "shaders" / "eotr_biome_terrain_mobile.gdshader"
IMPORTER_PATH = ROOT / "godot" / "addons" / "eotr_art_pipeline" / "EotrScenePostImportPlugin.cs"
PROJECT_PATH = ROOT / "godot" / "project.godot"


def test_mobile_biome_terrain_shader_blends_three_complete_pbr_surface_families():
    shader = SHADER_PATH.read_text(encoding="utf-8")
    for family in ("base", "rock", "cover"):
        assert f"{family}_albedo_texture" in shader
        assert f"{family}_orm_texture" in shader
        assert f"{family}_normal_texture" in shader
    assert "rock_slope_start" in shader
    assert "rock_slope_end" in shader
    assert "cover_strength" in shader
    assert "surface_wetness" in shader
    assert "snow_coverage" in shader
    assert "texture(base_normal_texture, UV * detail_scale).rgb * 2.0 - 1.0" in shader
    assert "NORMAL_MAP = blended_normal * 0.5 + 0.5" in shader
    assert "ROUGHNESS = clamp" in shader
    assert "METALLIC = clamp" in shader
    assert "AO = clamp" in shader


def test_mobile_import_pipeline_assigns_cached_biome_maps_and_terrain_shader():
    importer = IMPORTER_PATH.read_text(encoding="utf-8")
    assert 'res://shaders/eotr_biome_terrain_mobile.gdshader' in importer
    assert 'terrainProjection ? terrainShader : pbrShader' in importer
    assert 'root.SetMeta("eotr_layered_terrain_surface_count", layeredTerrainSurfaces)' in importer
    assert "int layeredTerrainSurfaces = 0;" in importer
    assert "layeredTerrainSurfaces++;" in importer
    assert 'Get(biomeId, "stone", textureResolution)' in importer
    assert 'Get(biomeId, coverFamily, textureResolution)' in importer
    for parameter in (
        "base_albedo_texture",
        "base_orm_texture",
        "base_normal_texture",
        "rock_albedo_texture",
        "rock_orm_texture",
        "rock_normal_texture",
        "cover_albedo_texture",
        "cover_orm_texture",
        "cover_normal_texture",
        "rock_tint",
        "cover_tint",
        "surface_wetness",
        "snow_coverage",
    ):
        assert f'"{parameter}"' in importer


def test_android_project_keeps_mobile_renderer_for_biome_shading():
    project = PROJECT_PATH.read_text(encoding="utf-8")
    assert 'renderer/rendering_method="mobile"' in project
    assert 'renderer/rendering_method.mobile="mobile"' in project
    shader = SHADER_PATH.read_text(encoding="utf-8")
    # The terrain pass must remain a mobile material, not quietly depend on
    # Forward+-only screen-space reflections or volumetric post-processing.
    assert "hint_screen_texture" not in shader
    assert "hint_depth_texture" not in shader
    assert "SCREEN_TEXTURE" not in shader
    assert "DEPTH_TEXTURE" not in shader
    assert "ssil" not in shader.lower()
    assert "volumetric" not in shader.lower()



def test_imported_layered_terrain_is_registered_for_region_weather_updates():
    importer = IMPORTER_PATH.read_text(encoding="utf-8")
    assert 'mesh.AddToGroup("world_terrain", true)' in importer
    assert 'mesh.SetMeta("eotr_dynamic_weather_surface", true)' in importer


def test_regional_weather_smoothly_updates_mobile_terrain_wetness_and_snow():
    weather = (ROOT / "godot" / "Scripts" / "World" / "RegionalWeatherFx.cs").read_text(
        encoding="utf-8"
    )
    assert 'GetNodesInGroup("world_terrain")' in weather
    assert 'material.SetShaderParameter("surface_wetness", _surfaceWetness)' in weather
    assert 'material.SetShaderParameter("snow_coverage", _surfaceSnowCoverage)' in weather
    assert "Mathf.Exp(-4.5f * Math.Max(0f, delta))" in weather
    for profile in ('"rain"', '"snow"', '"blizzard"', '"volcanic_ash"', '"fog"', '"rift_storm"'):
        assert profile in weather
