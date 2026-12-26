from pathlib import Path
import unittest

ROOT = Path(__file__).resolve().parents[1]


def read(relative: str) -> str:
    return (ROOT / relative).read_text(encoding="utf-8")


class CampaignProgressionTests(unittest.TestCase):
    def test_five_main_chapters_link_existing_quests_bosses_and_optional_secrets(self):
        campaign = read("godot/Scripts/Core/CampaignProgressionCatalog.cs")
        catalog = read("godot/Scripts/Core/GameCatalog.cs")
        for chapter in (
            '"campaign.roots"', '"campaign.forge"', '"campaign.frost"',
            '"campaign.lanterns"', '"campaign.void"',
        ):
            self.assertIn(chapter, campaign)
        for identifier in (
            '"quest.verdant.roots_that_remember"', '"quest.ember.ashen_pottery"',
            '"quest.frost.windward_records"', '"quest.mire.last_lantern"',
            '"quest.citadel.names_in_ash"',
        ):
            self.assertIn(identifier, campaign)
            self.assertIn(identifier, catalog)
        for identifier in (
            '"boss.verdant_guardian"', '"boss.ember_tyrant"',
            '"boss.frost_warden"', '"boss.mire_oracle"',
            '"boss.rift_sovereign"',
        ):
            self.assertIn(identifier, campaign)
            self.assertIn(identifier, catalog)
        for identifier in (
            '"loc.verdant.watchtower"', '"loc.ember.obsidian_mine"',
            '"loc.frost.windward_observatory"', '"loc.mire.sunken_ferry"',
            '"loc.citadel.outer_watch"',
        ):
            self.assertIn(identifier, campaign)
            self.assertIn(identifier, catalog)

    def test_finale_progression_uses_the_same_playable_main_quests_and_decisions(self):
        campaign = read("godot/Scripts/Core/CampaignProgressionCatalog.cs")
        journal = read("godot/Scripts/Systems/CampaignChapterJournal.cs")
        choices = read("godot/Scripts/Core/NarrativeChoiceCatalog.cs")

        quest_choice_pairs = (
            ("quest.verdant.roots_that_remember", "choice.verdant.root_memory"),
            ("quest.ember.ashen_pottery", "choice.ember.kiln_future"),
            ("quest.frost.windward_records", "choice.frost.watcher_record"),
            ("quest.mire.last_lantern", "choice.mire.last_lantern"),
            ("quest.citadel.names_in_ash", "choice.citadel.erased_names"),
        )
        for quest_id, choice_id in quest_choice_pairs:
            self.assertIn(f'"{quest_id}"', campaign)
            self.assertIn(f'"{quest_id}"', journal)
            self.assertIn(f'"{quest_id}"', choices)
            self.assertIn(f'"{choice_id}"', journal)
            self.assertIn(f'"{choice_id}"', choices)

        self.assertIn("CampaignChapterJournal.Chapters", campaign)
        self.assertIn("journalChapter.MainQuestId != chapter.QuestId", campaign)
        self.assertIn("choice => choice.UnlockQuestId == chapter.QuestId", campaign)
        for side_quest_id in (
            '"quest.first_echoes"', '"quest.ember.ashen_forge"',
            '"quest.frost.blueglass_cavern"', '"quest.mire.drowned_chapel"',
            '"quest.citadel.void_vault"',
        ):
            self.assertNotIn(side_quest_id, campaign)

    def test_campaign_progress_derives_from_existing_saved_quest_and_boss_state(self):
        campaign = read("godot/Scripts/Core/CampaignProgressionCatalog.cs")
        self.assertIn("QuestService.Instance?.CompletedQuests", campaign)
        self.assertIn("WorldService.Instance?.CompletedBosses", campaign)
        self.assertIn("completedQuests.Contains(chapter.QuestId)", campaign)
        self.assertIn("defeatedBosses.Contains(chapter.BossId)", campaign)
        self.assertNotIn("SaveService.Instance.RequestAutosave", campaign)
        self.assertIn("ResolveChapterStatus", campaign)

    def test_optional_secret_discoveries_do_not_block_main_chapter_completion(self):
        campaign = read("godot/Scripts/Core/CampaignProgressionCatalog.cs")
        start = campaign.index("public static bool IsChapterComplete(")
        end = campaign.index("public static CampaignChapterStatus ResolveChapterStatus(", start)
        completion = campaign[start:end]
        self.assertIn("chapter.QuestId", completion)
        self.assertIn("chapter.BossId", completion)
        self.assertNotIn("OptionalSecretLocationId", completion)

    def test_campaign_appears_before_side_quest_journal_in_both_locales(self):
        hud = read("godot/Scripts/UI/GameplayHud.cs")
        start = hud.index("private void ToggleQuestJournal()")
        end = hud.index("private static string GetQuestName", start)
        journal = hud[start:end]
        campaign_position = journal.index("CampaignProgressionCatalog.GetJournalLines")
        side_quest_position = journal.index("QuestService.Instance.GetJournalLines")
        self.assertLess(campaign_position, side_quest_position)
        self.assertIn("SIDE QUESTS & REGIONAL ACTIVITIES", journal)
        self.assertIn("المهام الجانبية وأنشطة المناطق", journal)

    def test_godot_acceptance_runner_checks_campaign_order_and_bilingual_journal(self):
        runner = read("godot/Scripts/Tests/TestRunner.cs")
        self.assertIn("CampaignProgressionCatalog.Validate", runner)
        self.assertIn("CampaignChapterStatus.Current", runner)
        self.assertIn("optionalSecretDoesNotBlockTheMainChapter", runner)
        self.assertIn("five_chapter_main_campaign_progress_is_visible_in_arabic_and_english_quest_journal", runner)


if __name__ == "__main__":
    unittest.main()
