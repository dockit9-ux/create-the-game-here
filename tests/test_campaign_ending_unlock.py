from pathlib import Path

ROOT = Path(__file__).resolve().parents[1]


def read(path: str) -> str:
    return (ROOT / path).read_text(encoding="utf-8")


def test_campaign_ending_unlock_requires_the_final_boss_completion_flag_and_all_five_decisions():
    quest = read("godot/Scripts/Systems/QuestService.cs")
    runner = read("godot/Scripts/Tests/TestRunner.cs")
    start = quest.index("public void NotifyFinalBossDefeated()")
    end = quest.index("public bool AddProgress(", start)
    method = quest[start:end]
    assert 'CompletedBosses.Contains("boss.rift_sovereign")' in method
    assert "outcome.HasAllFiveDecisions" in method
    assert "CampaignEndingRoute.Unresolved" in method
    assert 'SetPersistentFlag("campaign.route." + routeId)' in method
    assert 'SetPersistentFlag("campaign.ending.unlocked")' in method
    assert 'HasPersistentFlag("campaign.ending.presented")' in method
    assert "CampaignEndingUnlocked?.Invoke(outcome)" in method
    assert "TestCampaignEndingUnlockRequiresFinalBossVictory()" in runner


def test_final_boss_victory_publishes_once_and_only_after_the_five_choices_are_complete():
    runner = read("godot/Scripts/Tests/TestRunner.cs")
    start = runner.index("private bool TestCampaignEndingUnlockRequiresFinalBossVictory()")
    end = runner.index("private bool TestEndToEndCampaignChapterProgression()", start)
    method = runner[start:end]
    assert "WorldSnapshot originalWorld = world.Capture()" in method
    assert "QuestSnapshot originalQuests = quests.Capture()" in method
    assert "endingEvents == 0" in method
    assert "world.CompletedBosses.Add(\"boss.rift_sovereign\")" in method
    assert "endingEvents == 1" in method
    assert "CampaignEndingRoute.Restoration" in method
    assert 'HasPersistentFlag("campaign.route.restoration")' in method
    assert 'HasPersistentFlag("campaign.ending.unlocked")' in method
    assert 'SetPersistentFlag("campaign.ending.presented")' in method
    assert "presentedEndingIsNotRepeated" in method
    assert "quests.Restore(originalQuests)" in method
    assert "world.Restore(originalWorld)" in method
