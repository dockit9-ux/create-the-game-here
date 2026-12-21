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


if __name__ == "__main__":
    unittest.main()
