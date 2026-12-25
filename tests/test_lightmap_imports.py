import importlib.util
import tempfile
import unittest
from pathlib import Path


ROOT = Path(__file__).resolve().parents[1]
MODULE_PATH = ROOT / "godot" / "tools" / "configure_lightmap_imports.py"
SPEC = importlib.util.spec_from_file_location("configure_lightmap_imports", MODULE_PATH)
assert SPEC is not None and SPEC.loader is not None
LIGHTMAP = importlib.util.module_from_spec(SPEC)
SPEC.loader.exec_module(LIGHTMAP)


class LightmapImportProfileTests(unittest.TestCase):
    def test_godot_canonical_float_spelling_is_accepted(self):
        with tempfile.TemporaryDirectory() as directory:
            sidecar = Path(directory) / "Environment.fbx.import"
            sidecar.write_text(
                "[remap]\nimporter=scene\n\n[params]\n"
                "meshes/light_baking=2\n"
                "meshes/lightmap_texel_size=0.4\n",
                encoding="utf-8",
            )
            self.assertFalse(
                LIGHTMAP.update_import_sidecar(sidecar, "0.40", check_only=True)
            )

    def test_lightmap_check_rejects_a_different_numeric_texel_size(self):
        with tempfile.TemporaryDirectory() as directory:
            sidecar = Path(directory) / "Environment.fbx.import"
            sidecar.write_text(
                "[params]\nmeshes/light_baking=2\n"
                "meshes/lightmap_texel_size=0.5\n",
                encoding="utf-8",
            )
            with self.assertRaisesRegex(ValueError, "expected numeric value"):
                LIGHTMAP.update_import_sidecar(sidecar, "0.40", check_only=True)

    def test_missing_static_lightmap_settings_are_added_without_losing_existing_values(self):
        with tempfile.TemporaryDirectory() as directory:
            sidecar = Path(directory) / "Building.fbx.import"
            sidecar.write_text(
                "[remap]\nimporter=scene\n\n[params]\n"
                "nodes/root_type=\"Node3D\"\n",
                encoding="utf-8",
            )
            changed = LIGHTMAP.update_import_sidecar(
                sidecar, LIGHTMAP.INTERIOR_TEXEL_SIZE, check_only=False
            )
            output = sidecar.read_text(encoding="utf-8")
            self.assertTrue(changed)
            self.assertIn("nodes/root_type=\"Node3D\"", output)
            self.assertIn("meshes/light_baking=2", output)
            self.assertIn("meshes/lightmap_texel_size=0.18", output)

    def test_per_mesh_override_normalizer_preserves_global_static_lightmaps(self):
        normalizer = (ROOT / "godot" / "tools" / "normalize_lightmap_subresources.gd").read_text(
            encoding="utf-8"
        )
        for required in (
            '"generate/lightmap_uv"',
            '"meshes/light_baking"',
            'options.erase(LIGHTMAP_OVERRIDE_KEY)',
            'config.set_value("params", "_subresources", subresources)',
            'verify.load(sidecar_path)',
            '"/characters/"',
            '"/actors/"',
            '"/weapons/"',
            '"/collision/"',
        ):
            self.assertIn(required, normalizer)

        workflow = (ROOT / ".github" / "workflows" / "godot-source-validation.yml").read_text(
            encoding="utf-8"
        )
        self.assertIn("normalize_lightmap_subresources.gd", workflow)
        self.assertIn("reimport static environment assets with generated UV2 atlases", workflow.lower())

    def test_static_environment_filter_excludes_characters_and_collision_only_meshes(self):
        with tempfile.TemporaryDirectory() as directory:
            root = Path(directory)
            environment = root / "art" / "regions" / "forest" / "EOTR_Environment_LOD0.fbx"
            interior = root / "art" / "regions" / "forest" / "EOTR_House_Interior.fbx"
            collision = root / "art" / "regions" / "forest" / "EOTR_TerrainCollision.fbx"
            actor = root / "art" / "actors" / "EOTR_Enemy.fbx"
            character = root / "art" / "characters" / "EOTR_Hero.fbx"
            for path in (environment, interior, collision, actor, character):
                path.parent.mkdir(parents=True, exist_ok=True)
                path.touch()

            self.assertTrue(LIGHTMAP.is_static_environment_asset(environment, root))
            self.assertTrue(LIGHTMAP.is_static_environment_asset(interior, root))
            self.assertFalse(LIGHTMAP.is_static_environment_asset(collision, root))
            self.assertFalse(LIGHTMAP.is_static_environment_asset(actor, root))
            self.assertFalse(LIGHTMAP.is_static_environment_asset(character, root))
            self.assertEqual(LIGHTMAP.texel_size_for(interior), "0.18")
            self.assertEqual(LIGHTMAP.texel_size_for(environment), "0.40")


if __name__ == "__main__":
    unittest.main()
