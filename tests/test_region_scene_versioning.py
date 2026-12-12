import unittest
from pathlib import Path

ROOT = Path(__file__).resolve().parents[1]


def read(path: str) -> str:
    return (ROOT / path).read_text(encoding="utf-8")


class RegionSceneVersioningTests(unittest.TestCase):
    def test_cloud_build_checks_scene_recipe_version_not_just_file_existence(self):
        source = read("Assets/EchoesOfTheRift/Editor/RegionGrayboxSceneBuilder.cs")
        self.assertIn("GeneratedRecipeVersion", source)
        self.assertIn("NeedsRegionSceneBuild(path)", source)
        self.assertIn("OpenSceneMode.Additive", source)
        self.assertIn("GeneratedMarkerPrefix + GeneratedRecipeVersion", source)

    def test_only_scenes_created_by_this_generator_can_be_rebuilt(self):
        source = read("Assets/EchoesOfTheRift/Editor/RegionGrayboxSceneBuilder.cs")
        method = source[source.index("private static bool NeedsRegionSceneBuild"):
                        source.index("private static void BuildRegion")]
        self.assertIn("hasOurMarker && !hasCurrentVersion", method)
        self.assertIn("Never replace a hand-authored scene", method)
        self.assertIn("EditorSceneManager.CloseScene(existingScene, true)", method)

    def test_new_scenes_receive_the_recipe_marker_before_save(self):
        source = read("Assets/EchoesOfTheRift/Editor/RegionGrayboxSceneBuilder.cs")
        build = source[source.index("private static void BuildRegion"):
                       source.index("private static void BuildLandmarks")]
        self.assertIn("GeneratedMarkerPrefix + GeneratedRecipeVersion", build)


if __name__ == "__main__":
    unittest.main()
