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
    assert "HasAllCompletedCampaignDecisions" in service
    assert "CompletedQuests.Contains(definition.UnlockQuestId)" in service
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
    assert "CompletedQuests.Contains(definition.UnlockQuestId)" in quests
    assert "HasAllCompletedCampaignDecisions" in quests
    assert "HasAllCompletedCampaignDecisions" in boss
    assert "choicesWithoutQuestsStayInvalid" in runner
    assert "stillSealedWithoutFifthQuest" in runner
    assert "TestFinalBossWaitsForAllFiveCampaignDecisions()" in runner
    assert "sealedBossCannotBeDamaged" in runner
    assert "awakenedWithRestorationRoute" in runner

def test_main_campaign_journal_unifies_all_five_region_quests_bosses_choices_and_gates():
    journal = read("godot/Scripts/Systems/CampaignChapterJournal.cs")
    quest_service = read("godot/Scripts/Systems/QuestService.cs")
    expected = (
        ("verdant_reach", "quest.verdant.roots_that_remember", "boss.verdant_guardian", "choice.verdant.root_memory"),
        ("ember_scar", "quest.ember.ashen_pottery", "boss.ember_tyrant", "choice.ember.kiln_future"),
        ("frostveil", "quest.frost.windward_records", "boss.frost_warden", "choice.frost.watcher_record"),
        ("drowned_mire", "quest.mire.last_lantern", "boss.mire_oracle", "choice.mire.last_lantern"),
        ("hollow_citadel", "quest.citadel.names_in_ash", "boss.rift_sovereign", "choice.citadel.erased_names"),
    )
    for region, quest, boss, choice in expected:
        assert f'"{region}"' in journal
        assert f'"{quest}"' in journal
        assert f'"{boss}"' in journal
        assert f'"{choice}"' in journal
    assert "Every authored region must have exactly one campaign chapter" in journal
    assert "questDone && bossDone && choiceDone" in journal
    assert "Regional boss:" in journal
    assert "Permanent decision:" in journal
    assert "Next region gate:" in journal
    assert "world.CanEnterRegion(next.RegionId)" in journal
    assert "requires the main quest, this boss, this decision and level" in journal
    assert "تتطلب المهمة الرئيسية وهزيمة الزعيم وتسجيل القرار وبلوغ المستوى" in journal
    assert "بوابة المنطقة التالية" in journal
    assert "CampaignChapterJournal.BuildJournalLines(this, english)" in quest_service


def test_campaign_chapter_journal_runtime_acceptance_checks_bilingual_story_progress():
    runner = read("godot/Scripts/Tests/TestRunner.cs")
    assert "CampaignChapterJournal.Validate" in runner
    assert "CampaignChapterJournal.BuildJournalLines(QuestService.Instance, english: false)" in runner
    assert "CampaignChapterJournal.BuildJournalLines(QuestService.Instance, english: true)" in runner
    assert "five_main_campaign_chapters_show_bilingual_quest_boss_permanent_decision_and_next_gate_progress" in runner

def test_mobile_hud_tracks_actionable_main_campaign_objectives_and_final_boss_unlock_order():
    journal = read("godot/Scripts/Systems/CampaignChapterJournal.cs")
    hud = read("godot/Scripts/UI/GameplayHud.cs")
    runner = read("godot/Scripts/Tests/TestRunner.cs")
    assert "BuildHudObjectiveLines(" in journal
    assert "Gather two healing herbs" in journal
    assert "Defeat the regional boss:" in journal
    assert "Speak with {guideName} and record the decision" in journal
    assert "cross the rift gate to {nextRegion.NameEn}" in journal
    assert "Return to {guideName} and record the final decision" in journal
    assert "The five memories converge" in journal
    assert "CampaignChapterJournal.BuildHudObjectiveLines(QuestService.Instance, english)" in hud
    assert "TestCampaignHudObjectives()" in runner
    assert "finalBossRemainsSealedUntilDecision" in runner
    assert "awakensAfterFifthChoice" in runner
    assert "finalRouteIsShown" in runner

def test_five_regional_story_choices_create_persistent_pbr_landmarks_at_authored_world_sites():
    composer = read("godot/Scripts/World/CampaignChoiceWorldConsequenceComposer.cs")
    visual = read("godot/Scripts/World/CampaignConsequenceLandmarkVisual.cs")
    builder = read("godot/Scripts/World/WorldBuilder.cs")
    expected = (
        ("choice.verdant.root_memory", "loc.verdant.rootbound_cavern", "preserve_roots", "harvest_rootheart"),
        ("choice.ember.kiln_future", "loc.ember.ashen_forge", "restore_kiln", "fortify_pass"),
        ("choice.frost.watcher_record", "loc.frost.windward_observatory", "reveal_record", "protect_refuge"),
        ("choice.mire.last_lantern", "loc.mire.sunken_ferry", "follow_lantern", "secure_landing"),
        ("choice.citadel.erased_names", "loc.citadel.ashen_archive", "restore_names", "seal_archive"),
    )
    for choice_id, location_id, restoration, containment in expected:
        assert f'"{choice_id}"' in composer
        assert f'"{location_id}"' in composer
        assert f'"{restoration}"' in composer
        assert f'"{containment}"' in composer
    assert "EotrProceduralPbrTextureFactory.Get(normalizedRegion, \"stone\", 256)" in composer
    assert "EotrProceduralPbrTextureFactory.Get(normalizedRegion, \"crystal\", 256)" in composer
    assert "eotr_interior_surface_mobile.gdshader" in composer
    assert "EnergyRing" in composer
    assert "StoryAccentLight" in composer
    assert "BuildRegionalForm(" in composer
    assert "public override void _Process(double delta)" in visual
    assert "StoryChoiceRecorded += OnCampaignStoryChoiceRecorded" in builder
    assert "StoryChoiceRecorded -= OnCampaignStoryChoiceRecorded" in builder
    assert "OnCampaignStoryChoiceRecorded(" in builder
    assert "TryApply(this, _region.Id" in builder


def test_world_choice_landmarks_are_checked_against_the_five_decision_runtime_catalogue():
    composer = read("godot/Scripts/World/CampaignChoiceWorldConsequenceComposer.cs")
    runner = read("godot/Scripts/Tests/TestRunner.cs")
    assert "public static bool Validate(out string[] issues)" in composer
    assert "MapLocationKind.Cave" in composer
    assert "MapLocationKind.Dungeon" in composer
    assert "MapLocationKind.Secret" in composer
    assert "CampaignChoiceWorldConsequenceComposer.Validate" in runner
    assert "all_five_permanent_story_decisions_have_unique_mobile_pbr_world_landmark_anchors" in runner

def test_campaign_epilogue_plays_original_hero_and_boss_performances_with_three_route_landmark_styles():
    stage = read("godot/Scripts/UI/CampaignEndingCinematicStage.cs")
    runner = read("godot/Scripts/Tests/TestRunner.cs")
    assert 'CampaignEndingRoute.Restoration => "Victory"' in stage
    assert 'CampaignEndingRoute.Containment => "Cast"' in stage
    assert 'CampaignEndingRoute.Balance => "Victory"' in stage
    assert 'HeroPerformanceClip = PlayBestClip(' in stage
    assert 'BossPerformanceClip = PlayBestClip(bossAnimation, "Defeat")' in stage
    assert 'Name = $"EpilogueRoutePillar_{index}"' in stage
    assert 'Name = $"EpilogueRestorationLeaf_{index}"' in stage
    assert 'Name = $"EpilogueContainmentSeal_{index}"' in stage
    assert 'Name = $"EpilogueBalanceOrb_{index}"' in stage
    assert "float easedReveal = reveal * reveal * (3f - 2f * reveal)" in stage
    assert "Mathf.Lerp(13.4f, 11.65f, easedReveal)" in stage
    assert "originalRigPerformances" in runner
    assert "routeLandmarksReady" in runner
    assert "activeEndingAnimations.Length >= 2" in runner

