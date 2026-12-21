import re
import unittest
from pathlib import Path

ROOT = Path(__file__).resolve().parents[1]


class LightmapUv2PipelineTests(unittest.TestCase):
    def test_blender_smart_project_preserves_and_uniformly_fits_uv2_into_unit_atlas(self):
        source=(ROOT/"Tools/Blender/generate_region_expansions.py").read_text()
        helper_start=source.index("def ensure_lightmap_uv2(")
        helper_end=source.index("def export_fbx(",helper_start)
        helper=source[helper_start:helper_end]
        self.assertIn('mesh.uv_layers.new(name="LightmapUV")',helper)
        self.assertIn("bpy.ops.uv.smart_project(",helper)
        self.assertIn("atlas_extent = max(span_u, span_v)",helper)
        self.assertIn("normalization_scale = usable_extent / atlas_extent",helper)
        self.assertIn("item.uv.x = (item.uv.x - center_u) * normalization_scale + .5",helper)
        self.assertIn("item.uv.y = (item.uv.y - center_v) * normalization_scale + .5",helper)
        self.assertIn("atlas_padding",helper)
        self.assertIn("LightmapUV coordinates escaped the 0..1 atlas",helper)
        self.assertIn("degenerate UV atlas",helper)
        self.assertNotIn("bpy.ops.uv.pack_islands(",helper)
        self.assertNotIn("scale_to_bounds=True",helper)

    def test_uv2_preparation_is_limited_to_static_lod0_environment_exports(self):
        source=(ROOT/"Tools/Blender/generate_region_expansions.py").read_text()
        export=source[source.index("def export_fbx(filepath:"):source.index("def region_materials")]
        self.assertIn('filepath.stem.endswith("_Environment_LOD0")',export)
        self.assertIn("ensure_lightmap_uv2([obj])",export)
        self.assertIn("LOD1/LOD2 are runtime-dynamic replacements",export)
        self.assertNotIn('endswith("TerrainCollision")',export)

    def test_service_buildings_stay_visible_but_outside_the_static_lightmap_atlas(self):
        source=(ROOT/"Tools/Blender/generate_region_expansions.py").read_text()
        export=source[source.index("def export_fbx_collection"):source.index("# Each room is authored")]
        importer=(ROOT/"godot/addons/eotr_art_pipeline/EotrScenePostImportPlugin.cs").read_text()
        self.assertIn('not obj.name.startswith("EOTR_SETTLEMENT_")',export)
        self.assertIn("ensure_lightmap_uv2(lightmap_meshes)",export)
        self.assertIn("for obj in meshes:",export)  # Every visible building still exports.
        self.assertIn('meshName.StartsWith("EOTR_SETTLEMENT_"',importer)
        self.assertIn('mesh.Set("gi_mode", 2); // GI_MODE_DYNAMIC',importer)
        self.assertIn('mesh.SetMeta("eotr_dynamic_gi_reason", "regional_service_building_mobile_budget")',importer)
        self.assertIn('"eotr_dynamic_settlement_mesh_count"',importer)
        self.assertIn("invalidUv2Meshes == 0",importer)


if __name__ == "__main__":
    unittest.main()
