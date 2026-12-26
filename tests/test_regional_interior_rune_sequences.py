from pathlib import Path

ROOT = Path(__file__).resolve().parents[1]


def read(path: str) -> str:
    return (ROOT / path).read_text(encoding="utf-8")


def test_exploration_interiors_receive_two_to_four_ordered_rune_pedestals():
    composer = read("godot/Scripts/World/RegionalInteriorTreasureCacheComposer.cs")
    assert "public static int GetRuneStepCount(string? interiorName)" in composer
    assert "return 4;" in composer
    assert "return 3;" in composer
    assert "return 2;" in composer
    for interior in (
        "AshenArchive", "VoidVault", "DrownedChapel", "ObsidianMine",
        "AshenForge", "BlueglassCavern", "RootboundCavern", "SunkenFerry",
        "FallenWatchtower", "OuterWatch", "ObservatoryShelter",
    ):
        assert interior in composer
    assert "AttachRunePedestals(artRoot, profile, runePuzzleId, runeStepCount" in composer
    assert 'Name = "RuneInteractionShape"' in composer
    assert 'Name = "RuneGlow"' in composer
    assert 'AddToGroup("world_interior_rune_pedestal")' in composer


def test_rune_steps_are_stable_contiguous_and_persisted():
    interactable = read("godot/Scripts/World/WorldInteractable.cs")
    persistent = read("godot/Scripts/Systems/WorldPersistentState.cs")
    assert "ConfigureRunePedestal(string puzzleId, int sequenceIndex, int sequenceLength)" in interactable
    assert '=> $"{puzzleId.Trim()}.step.{Math.Max(0, sequenceIndex)}";' in interactable
    assert "RuneSequenceLength = Math.Clamp(sequenceLength, 2, 4);" in interactable
    assert "GetRuneSequenceProgress(" in interactable
    assert "activated.Contains(BuildRuneMechanismId(puzzleId, progress))" in interactable
    assert "RuneSequenceIndex != progress" in interactable
    assert "MarkMechanismActivated(Identifier)" in interactable
    assert "ActivatedMechanismIds = ActivatedMechanismIds.ToArray()" in persistent
    assert "ActivatedMechanismIds = Clean(mechanisms)" in persistent


def test_treasure_caches_remain_sealed_until_their_rune_route_is_complete():
    interactable = read("godot/Scripts/World/WorldInteractable.cs")
    composer = read("godot/Scripts/World/RegionalInteriorTreasureCacheComposer.cs")
    assert "RequiredRunePuzzleId" in interactable
    assert "RequiredRuneCount" in interactable
    assert "if (_cacheOpened || !AreRequiredRunesCompleted() || !CanAcceptChestRewards())" in interactable
    assert "GetRequiredRunePrompt(english)" in interactable
    assert "Chest sealed — complete the ancient rune sequence" in interactable
    assert "الصندوق مختوم — أكمل تسلسل الأحجار القديمة" in interactable
    assert "requiredRunePuzzleId: runePuzzleId" in composer
    assert "requiredRuneCount: runeStepCount" in composer


def test_rune_activation_publishes_quest_progress_and_saves_the_checkpoint():
    interactable = read("godot/Scripts/World/WorldInteractable.cs")
    assert 'QuestSignalBus.Publish("world.rune_sequence_step", 1)' in interactable
    assert 'QuestSignalBus.Publish("world.rune_sequence_completed", 1)' in interactable
    assert "SaveService.Instance.SaveSlot(SaveService.Instance.ActiveSlot)" in interactable
    assert 'InteractableKind.RunePedestal => ActivateRunePedestal()' in interactable
    assert "ApplyRunePedestalState();" in interactable
    assert "activeMaterial.EmissionEnergyMultiplier = 2.4f;" in interactable


def test_completed_regional_quests_offer_the_two_real_story_choices_in_dialogue():
    dialogue = read("godot/Scripts/World/NpcDialogueController.cs")
    service = read("godot/Scripts/Systems/QuestService.cs")
    assert "NarrativeChoiceCatalog.TryGetPending(" in dialogue
    assert "RefreshNarrativeChoice(english);" in dialogue
    assert "SelectNarrativeChoice(choice.First.Id)" in dialogue
    assert "SelectNarrativeChoice(choice.Second.Id)" in dialogue
    assert "QuestService.Instance.TryRecordStoryChoice(" in dialogue
    assert "NarrativeChoiceCatalog.TryGetRecordedAftermath(" in dialogue
    assert "StoryChoices.Add(definition.Id, option.Id)" in service
    assert "CompletedQuests.Contains(definition.UnlockQuestId)" in service
    assert "option.ExperienceReward" in service
    assert "option.CurrencyReward" in service
    assert "option.RewardItemId" in service


def test_final_boss_is_sealed_until_all_five_choices_then_uses_route_combat_profile():
    boss = read("godot/Scripts/Actors/BossCharacter.cs")
    catalog = read("godot/Scripts/Core/CampaignConsequenceCatalog.cs")
    assert "SealFinalBossUntilFifthDecision()" in boss
    assert "HasAllCompletedCampaignDecisions" in boss
    assert "StoryChoiceRecorded += OnStoryChoiceRecorded" in boss
    assert "StoryChoiceRecorded -= OnStoryChoiceRecorded" in boss
    assert "RemoveFromGroup(\"enemies\")" in boss
    assert "RemoveFromGroup(\"bosses\")" in boss
    assert "if (_isCampaignSealed || IsDefeated) return;" in boss
    assert "_campaignDamageMultiplier" in boss
    assert "_campaignAttackCooldownMultiplier" in boss
    assert "GetFinalBossProfile(outcome.Route)" in boss
    assert "CampaignEndingRoute.Restoration" in catalog
    assert "CampaignEndingRoute.Balance" in catalog
    assert "CampaignEndingRoute.Containment" in catalog
