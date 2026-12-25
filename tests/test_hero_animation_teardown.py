import unittest
from pathlib import Path

ROOT = Path(__file__).resolve().parents[1]


def read(path: str) -> str:
    return (ROOT / path).read_text(encoding="utf-8")


class HeroAnimationTeardownTests(unittest.TestCase):
    def test_animation_driver_stops_all_writers_before_exiting_imported_rig(self):
        source = read("godot/Scripts/Actors/HeroAnimationDriver.cs")
        self.assertIn("public bool StopForSceneTeardown()", source)
        self.assertIn("_animationTree.Active = false", source)
        self.assertIn("_animationPlayer.Stop()", source)
        self.assertIn("StopWeaponTrails()", source)
        self.assertIn("_footPlacementModifier.Influence = 0f", source)
        self.assertIn("modifier.Influence = 0f", source)
        self.assertIn("public override void _ExitTree()", source)

    def test_hero_acceptance_waits_for_deferred_fbx_scene_detachment(self):
        source = read("godot/Scripts/Tests/TestRunner.cs")
        self.assertIn("animationDriver.StopForSceneTeardown()", source)
        self.assertIn("model.QueueFree()", source)
        self.assertIn("await ToSignal(GetTree(), SceneTree.SignalName.ProcessFrame)", source)
        self.assertIn("await ToSignal(GetTree(), SceneTree.SignalName.PhysicsFrame)", source)
        self.assertNotIn("            model.Free();\n        }\n    }\n\n    private bool TestPlayerSceneDependencies()", source)


if __name__ == "__main__":
    unittest.main()
