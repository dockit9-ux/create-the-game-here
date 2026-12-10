import json
import unittest
from pathlib import Path

ROOT = Path(__file__).resolve().parents[1]


class ProjectIntegrityTests(unittest.TestCase):
    def test_manifest_is_valid_and_pinned(self):
        manifest = json.loads((ROOT / "Packages/manifest.json").read_text(encoding="utf-8"))
        self.assertEqual(manifest["dependencies"]["com.unity.render-pipelines.universal"], "17.3.0")
        self.assertEqual(manifest["dependencies"]["com.unity.inputsystem"], "1.20.2")

    def test_editor_assembly_is_editor_only(self):
        asmdef = json.loads(
            (ROOT / "Assets/EchoesOfTheRift/Editor/EchoesOfTheRift.Editor.asmdef").read_text(
                encoding="utf-8"
            )
        )
        self.assertEqual(asmdef["includePlatforms"], ["Editor"])

    def test_runtime_has_no_editor_namespace_reference(self):
        for source in (ROOT / "Assets/EchoesOfTheRift/Runtime").rglob("*.cs"):
            self.assertNotIn("using UnityEditor", source.read_text(encoding="utf-8"))

    def test_input_actions_include_combat(self):
        actions = json.loads(
            (ROOT / "Assets/EchoesOfTheRift/Input/PlayerControls.inputactions").read_text(
                encoding="utf-8"
            )
        )
        gameplay = next(item for item in actions["maps"] if item["name"] == "Gameplay")
        names = {item["name"] for item in gameplay["actions"]}
        self.assertTrue({"Move", "Look", "Jump", "Sprint", "LightAttack", "HeavyAttack",
                         "Dodge", "Block", "Transform"}.issubset(names))

    def test_player_and_enemy_blockout_art_exists(self):
        self.assertTrue((ROOT / "Assets/EchoesOfTheRift/Runtime/Art/ProceduralStickWarrior.cs").is_file())
        self.assertTrue((ROOT / "Assets/EchoesOfTheRift/Runtime/Art/ProceduralRiftCreature.cs").is_file())

    def test_required_gameplay_systems_exist(self):
        paths = (
            "Assets/EchoesOfTheRift/Runtime/Input/MobileTouchInput.cs",
            "Assets/EchoesOfTheRift/Runtime/Combat/CombatHealth.cs",
            "Assets/EchoesOfTheRift/Runtime/Combat/EnergyResource.cs",
            "Assets/EchoesOfTheRift/Runtime/Player/PlayerCombatController.cs",
            "Assets/EchoesOfTheRift/Runtime/AI/EnemyBrain.cs",
            "Assets/EchoesOfTheRift/Runtime/Transformations/TransformationController.cs",
            "Assets/EchoesOfTheRift/Runtime/Save/SaveService.cs",
            "Assets/EchoesOfTheRift/Runtime/UI/BasicGameplayHUD.cs",
            "Assets/EchoesOfTheRift/Editor/GameDataBootstrapper.cs",
            "Assets/EchoesOfTheRift/Editor/ValidationSceneBuilder.cs",
        )
        for path in paths:
            self.assertTrue((ROOT / path).is_file(), path)


if __name__ == "__main__":
    unittest.main()
