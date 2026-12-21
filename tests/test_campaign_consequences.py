from pathlib import Path

ROOT = Path(__file__).resolve().parents[1]


def read(path: str) -> str:
    return (ROOT / path).read_text(encoding="utf-8")


def test_five_regional_choices_target_the_current_campaign_npcs_and_quests():
    catalog = read("godot/Scripts/Core/NarrativeChoiceCatalog.cs")
    expected = {
        "choice.verdant.root_memory": ("npc.verdant.alen", "quest.verdant.roots_that_remember"),
        "choice.ember.kiln_future": ("npc.ember.baran", "quest.ember.ashen_pottery"),
        "choice.frost.watcher_record": ("npc.frost.helia", "quest.frost.windward_records"),
        "choice.mire.last_lantern": ("npc.mire.sada", "quest.mire.last_lantern"),
        "choice.citadel.erased_names": ("npc.citadel.orin", "quest.citadel.names_in_ash"),
    }
    for choice_id, (npc_id, quest_id) in expected.items():
        assert f'"{choice_id}"' in catalog
        assert f'"{npc_id}"' in catalog
        assert f'"{quest_id}"' in catalog
    assert "Exactly five unique campaign choices" in catalog
    assert "LabelAr" in catalog and "LabelEn" in catalog
    assert "AftermathAr" in catalog and "AftermathEn" in catalog
    assert "npc.ember.marek" not in catalog
    assert "npc.frost.eira" not in catalog
    assert "npc.mire.salim" not in catalog
    assert "npc.citadel.veyra" not in catalog


def test_campaign_route_requires_all_five_and_resolves_three_distinct_endings():
    catalog = read("godot/Scripts/Core/CampaignConsequenceCatalog.cs")
    assert "CampaignEndingRoute.Restoration" in catalog
    assert "CampaignEndingRoute.Balance" in catalog
    assert "CampaignEndingRoute.Containment" in catalog
    assert "CampaignEndingRoute.Unresolved" in catalog
    assert "restoration >= 4" in catalog
    assert "containment >= 4" in catalog
    assert "recorded == NarrativeChoiceCatalog.Choices.Count" in catalog
    assert "GetEndingBody" in catalog
    assert "GetJournalSummary" in catalog


def test_quest_service_persists_and_validates_choices_before_rewarding():
    service = read("godot/Scripts/Systems/QuestService.cs")
    assert "Dictionary<string, string> StoryChoices" in service
    assert "TryRecordStoryChoice(" in service
    assert "CompletedQuests.Contains(definition.UnlockQuestId)" in service
    assert "StoryChoices.ContainsKey(definition.Id)" in service
    assert "StoryChoices = new(StoryChoices, StringComparer.Ordinal)" in service
    assert "snapshot.StoryChoices" in service
    assert "CampaignConsequenceCatalog.Resolve(StoryChoices)" in service
    assert "StoryChoiceRecorded" in service
    assert "NotifyStoryChoiceRecorded(" in service
    assert "InventoryService.Instance.AddItem(option.RewardItemId" in service


def test_npc_dialogue_offers_regional_choices_after_quest_epilogue_and_remembers_aftermath():
    dialogue = read("godot/Scripts/World/NpcDialogueController.cs")
    assert "NarrativeChoiceCatalog.TryGetPending(" in dialogue
    assert "RefreshNarrativeChoice(english);" in dialogue
    assert "SelectNarrativeChoice(choice.First.Id)" in dialogue
    assert "SelectNarrativeChoice(choice.Second.Id)" in dialogue
    assert "QuestService.Instance.TryRecordStoryChoice(" in dialogue
    assert "NarrativeChoiceCatalog.TryGetRecordedAftermath(" in dialogue
    assert "_offeringNarrativeChoice = false;" in dialogue
    assert "_pendingNarrativeChoice = null;" in dialogue


def test_runtime_acceptance_covers_routes_persistence_and_bilingual_catalog_validation():
    runner = read("godot/Scripts/Tests/TestRunner.cs")
    assert "NarrativeChoiceCatalog.Validate" in runner
    assert "CampaignConsequenceCatalog.Validate" in runner
    assert "TestCampaignChoiceRoutes()" in runner
    assert "TestNarrativeChoiceSnapshotPersistence()" in runner
    assert "regional_campaign_choices_restore_only_after_their_unlocking_story_quest" in runner
    assert "five_regional_decisions_resolve_to_restoration_balance_and_containment_endings" in runner



def test_final_boss_and_campaign_ending_use_the_five_regional_choices():
    catalog = read("godot/Scripts/Core/CampaignConsequenceCatalog.cs")
    boss = read("godot/Scripts/Actors/BossCharacter.cs")
    quests = read("godot/Scripts/Systems/QuestService.cs")
    dialogue = read("godot/Scripts/World/NpcDialogueController.cs")
    hud = read("godot/Scripts/UI/GameplayHud.cs")
    assert "GetFinalBossProfile" in catalog
    assert "CampaignProfile" in boss and "_campaignDamageMultiplier" in boss
    assert "_campaignAttackCooldownMultiplier" in boss
    assert "RefreshCampaignConsequenceProfile" in dialogue
    assert "NotifyFinalBossDefeated" in quests and "NotifyFinalBossDefeated" in boss
    assert "CampaignEndingUnlocked" in quests and "CampaignEndingUnlocked" in hud
    assert "campaign.ending.unlocked" in quests
    assert "GetEndingBody" in hud
    assert "CampaignEndingCinematic" in hud
    assert "campaign.ending.presented" in hud

def test_rift_sovereign_stays_sealed_until_the_fifth_story_decision_is_committed():
    boss = read("godot/Scripts/Actors/BossCharacter.cs")
    quests = read("godot/Scripts/Systems/QuestService.cs")
    runner = read("godot/Scripts/Tests/TestRunner.cs")
    assert "StoryChoiceRecorded += OnStoryChoiceRecorded" in boss
    assert "choice.citadel.erased_names" in boss
    assert "CampaignConsequenceCatalog.Resolve(" in boss
    assert "SealFinalBossUntilFifthDecision()" in boss
    assert "CollisionLayer = 0" in boss
    assert "CollisionMask = 0" in boss
    assert "RemoveFromGroup(\"enemies\")" in boss
    assert "RemoveFromGroup(\"bosses\")" in boss
    assert "public override void TakeDamage(" in boss
    assert "if (_isCampaignSealed)" in boss
    assert "Record the fifth regional decision to unseal the Rift" in boss
    assert "سجّل القرار الخامس لفتح الصدع" in boss
    assert "AwakenFinalBoss" not in boss
    assert "StoryChoiceRecorded?.Invoke(choiceId, optionId)" in quests
    assert "TestFinalBossWaitsForAllFiveCampaignDecisions()" in runner
    assert "sealedBossCannotBeDamaged" in runner
    assert "awakenedWithRestorationRoute" in runner
