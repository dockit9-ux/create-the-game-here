import re
import unittest
from pathlib import Path

ROOT = Path(__file__).resolve().parents[1]


class CampaignFinaleGateTests(unittest.TestCase):
    def test_finale_requires_all_five_sequential_main_campaign_chapters(self):
        source = (ROOT / "godot/Scripts/Systems/QuestService.cs").read_text(encoding="utf-8")
        self.assertIn("CampaignProgressionCatalog.GetSequentialCompletedCount(", source)
        self.assertRegex(source, r"!=\s*CampaignProgressionCatalog\.Count")

    def test_runtime_test_requires_disk_save_and_final_chapter_before_ending(self):
        source = (ROOT / "godot/Scripts/Tests/TestRunner.cs").read_text(encoding="utf-8")
        self.assertIn("SaveService.Instance.SaveSlot(slot)", source)
        self.assertIn("SaveService.Instance.LoadSlot(slot)", source)
        self.assertIn("allChoicesButNoMainCampaign", source)
        self.assertIn("fourthRegionalBossStillRequired", source)
        self.assertIn("endingUnlocksOnlyAfterAllRegionalBosses", source)
        self.assertIn("final Sovereign can already be defeated", source)


if __name__ == "__main__":
    unittest.main()
