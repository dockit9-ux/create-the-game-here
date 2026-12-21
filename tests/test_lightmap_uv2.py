import re
import unittest
from pathlib import Path

ROOT = Path(__file__).resolve().parents[1]


class LightmapUv2PipelineTests(unittest.TestCase):
    def test_blender_smart_project_scales_uv2_into_the_unit_atlas(self):
        source=(ROOT/"Tools/Blender/generate_region_expansions.py").read_text()
        helper=source[source.index("def ensure_lightmap_uv2"):source.index("def export_fbx(filepath:")]
        self.assertIn('mesh.uv_layers.new(name="LightmapUV")',helper)
        self.assertIn("bpy.ops.uv.smart_project(",helper)
        self.assertIn("scale_to_bounds=True",helper)
        self.assertIn("bpy.ops.uv.pack_islands(",helper)
        self.assertIn('udim_source="ACTIVE_UDIM"',helper)
        self.assertIn('margin_method="FRACTION"',helper)
        self.assertIn("min_u < -0.001",helper)
        self.assertIn("max_u > 1.001",helper)
        self.assertIn("LightmapUV coordinates escaped the 0..1 atlas",helper)

    def test_uv2_preparation_is_applied_to_every_non_collision_fbx_export(self):
        source=(ROOT/"Tools/Blender/generate_region_expansions.py").read_text()
        export=source[source.index("def export_fbx(filepath:"):source.index("def region_materials")]
        self.assertIn('if not filepath.stem.endswith("TerrainCollision")',export)
        self.assertIn("ensure_lightmap_uv2([obj])",export)


if __name__ == "__main__":
    unittest.main()
