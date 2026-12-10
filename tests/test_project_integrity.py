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

    def test_input_actions_include_combat_abilities_and_interaction(self):
        actions = json.loads(
            (ROOT / "Assets/EchoesOfTheRift/Input/PlayerControls.inputactions").read_text(
                encoding="utf-8"
            )
        )
        gameplay = next(item for item in actions["maps"] if item["name"] == "Gameplay")
        names = {item["name"] for item in gameplay["actions"]}
        required = {
            "Move", "Look", "Jump", "Sprint", "LightAttack", "HeavyAttack",
            "Dodge", "Block", "Transform", "Ability", "SecondaryAbility", "CycleAbility", "Interact"
        }
        self.assertTrue(required.issubset(names))

    def test_blockout_and_gameplay_systems_exist(self):
        paths = (
            "Assets/EchoesOfTheRift/Runtime/Art/ProceduralStickWarrior.cs",
            "Assets/EchoesOfTheRift/Runtime/Art/ProceduralRiftCreature.cs",
            "Assets/EchoesOfTheRift/Runtime/Progression/PlayerProgression.cs",
            "Assets/EchoesOfTheRift/Runtime/Progression/SkillDefinition.cs",
            "Assets/EchoesOfTheRift/Runtime/Quests/QuestDefinition.cs",
            "Assets/EchoesOfTheRift/Runtime/Quests/QuestSignalBus.cs",
            "Assets/EchoesOfTheRift/Runtime/Quests/QuestLog.cs",
            "Assets/EchoesOfTheRift/Runtime/World/PlayerInteractor.cs",
            "Assets/EchoesOfTheRift/Runtime/World/TreasureCache.cs",
            "Assets/EchoesOfTheRift/Runtime/World/WorldRegionDefinition.cs",
            "Assets/EchoesOfTheRift/Runtime/World/WorldRegionLoader.cs",
            "Assets/EchoesOfTheRift/Runtime/World/WorldRegionGate.cs",
            "Assets/EchoesOfTheRift/Runtime/World/WorldDiscoveryState.cs",
            "Assets/EchoesOfTheRift/Runtime/World/WorldAtmosphereController.cs",
            "Assets/EchoesOfTheRift/Runtime/World/RegionSpawnPoint.cs",
            "Assets/EchoesOfTheRift/Runtime/World/RegionDiscoveryTrigger.cs",
            "Assets/EchoesOfTheRift/Editor/RegionGrayboxSceneBuilder.cs",
            "Assets/EchoesOfTheRift/Runtime/Abilities/RiftAbilityProjectile.cs",
            "Assets/EchoesOfTheRift/Runtime/Localization/GameLocale.cs",
            "Assets/EchoesOfTheRift/Runtime/NPCs/NPCDefinition.cs",
            "Assets/EchoesOfTheRift/Runtime/NPCs/DialogueSession.cs",
            "Assets/EchoesOfTheRift/Runtime/NPCs/NPCInteractable.cs",
            "Assets/EchoesOfTheRift/Runtime/Bosses/BossDefinition.cs",
            "Assets/EchoesOfTheRift/Runtime/Bosses/BossBrain.cs",
            "Assets/EchoesOfTheRift/Runtime/Bosses/BossRiftProjectile.cs",
            "Assets/EchoesOfTheRift/Runtime/Bosses/BossProgression.cs",
            "Assets/EchoesOfTheRift/Runtime/Inventory/InventoryItemDefinition.cs",
            "Assets/EchoesOfTheRift/Runtime/Inventory/PlayerInventory.cs",
        )
        for path in paths:
            self.assertTrue((ROOT / path).is_file(), path)

    def test_save_schema_supports_migration_and_rpg_state(self):
        save = (ROOT / "Assets/EchoesOfTheRift/Runtime/Save/GameSaveData.cs").read_text(encoding="utf-8")
        service = (ROOT / "Assets/EchoesOfTheRift/Runtime/Save/SaveService.cs").read_text(encoding="utf-8")
        self.assertIn("schemaVersion = 3", save)
        self.assertIn("loaded.schemaVersion == 2", service)
        self.assertIn("loaded.schemaVersion == 1", service)
        self.assertIn("activeQuestProgress", save)
        self.assertIn("unlockedSkillIds", save)
        self.assertIn("completedBossIds", save)
        self.assertIn("inventoryStacks", save)


if __name__ == "__main__":
    unittest.main()
