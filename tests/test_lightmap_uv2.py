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

    def test_only_lod0_and_static_architecture_enter_lightmap_bake(self):
        importer=(ROOT/"godot/addons/eotr_art_pipeline/EotrScenePostImportPlugin.cs").read_text()
        self.assertIn('"environment_lod0" or "region_lod0"',importer)
        self.assertIn('"environment_lod1" or "environment_lod2"',importer)
        self.assertIn("ApplyDynamicGiProfile(scene, profile)",importer)
        self.assertIn('mesh.Set("gi_mode", 2)',importer)

    def test_every_original_region_scene_receives_one_validated_outdoor_lightmap_target(self):
        builder=(ROOT/"godot/addons/eotr_art_pipeline/EotrArtPipelinePlugin.cs").read_text()
        self.assertIn('ConfigureOutdoorStaticLighting(root, "verdant_reach")',builder)
        self.assertIn("ConfigureOutdoorStaticLighting(root, region.Id)",builder)
        self.assertIn('Name = "OutdoorLightmapGI"',builder)
        self.assertIn("Directional = true",builder)
        self.assertIn("Bounces = 2",builder)
        self.assertIn('GetNodeOrNull<Node3D>("LOD0_Original")',builder)
        self.assertIn('GetNodeOrNull<Node3D>("OriginalLandmarkArchitecture")',builder)
        self.assertIn('"pending_editor_gpu_bake"',builder)
        self.assertIn("eotr_outdoor_lightmap_static_mesh_count",builder)
        self.assertIn("LightmapGIData", (ROOT/"godot/Scripts/Tests/TestRunner.cs").read_text() +
                      builder.replace("LightmapGI", "LightmapGIData", 0))

    def test_uv2_preparation_is_applied_to_every_non_collision_fbx_export(self):
        source=(ROOT/"Tools/Blender/generate_region_expansions.py").read_text()
        export=source[source.index("def export_fbx(filepath:"):source.index("def region_materials")]
        self.assertIn('if not filepath.stem.endswith("TerrainCollision")',export)
        self.assertIn("ensure_lightmap_uv2([obj])",export)


if __name__ == "__main__":
    unittest.main()
