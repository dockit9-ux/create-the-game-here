using Godot;
using System.Threading.Tasks;
using EchoesOfTheRift.Combat;
using EchoesOfTheRift.Core;
using EchoesOfTheRift.Systems;
using EchoesOfTheRift.World;

namespace EchoesOfTheRift.Tests;

public partial class TestRunner : Node
{
    private int _passed;
    private int _failed;

    public override async void _Ready()
    {
        Check(Editor.MobileProjectConfigurationValidator.GetIssues().Length == 0,
            "mobile_renderer_jolt_physics_input_map_and_android_project_settings_validate");

        Shader? regionalSkyShader = GD.Load<Shader>("res://Shaders/Mobile/regional_sky.gdshader");
        bool regionalSkyResourceLoaded = regionalSkyShader is not null;
        bool regionalLutCreated = false;
        try
        {
            ImageTexture3D regionalLut =
                MobileColorLutFactory.CreateForRegion("verdant_reach");
            regionalLutCreated = regionalLut.ResourceName.Contains(
                "verdant_reach", StringComparison.Ordinal);
        }
        catch (Exception exception)
        {
            GD.PushError("Regional 3D color LUT creation failed: " + exception.Message);
        }
        Check(regionalSkyResourceLoaded && regionalLutCreated,
            "android_regional_sky_shader_and_region_specific_16_cube_color_lut_load");

        Check(MobilePbrMaterialFactory.ValidateAllTextureLibraries(out string mobileTextureFailure),
            "all_five_regions_have_complete_original_mobile_pbr_texture_libraries");

        bool materialCategoriesResolve =
            MobilePbrMaterialFactory.TryResolveMaterialCategory(
                "verdant_reach", "EOTR_VerdantReach_Terrain", out string terrainCategory) &&
            terrainCategory == "terrain" &&
            MobilePbrMaterialFactory.TryResolveMaterialCategory(
                "verdant_reach", "EOTR_Ancient_Bark", out string barkCategory) &&
            barkCategory == "wood" &&
            MobilePbrMaterialFactory.TryResolveMaterialCategory(
                "verdant_reach", "EOTR_Deep_Foliage", out string foliageCategory) &&
            foliageCategory == "foliage" &&
            MobilePbrMaterialFactory.TryResolveMaterialCategory(
                "verdant_reach", "EOTR_River_Enamel", out string riverCategory) &&
            riverCategory == "water" &&
            MobilePbrMaterialFactory.TryResolveMaterialCategory(
                "drowned_mire", "EOTR_DrownedMire_Water", out string mireWaterCategory) &&
            mireWaterCategory == "water" &&
            MobilePbrMaterialFactory.TryResolveMaterialCategory(
                "drowned_mire", "EOTR_DrownedMire_Energy", out string mireCrystalCategory) &&
            mireCrystalCategory == "crystal" &&
            MobilePbrMaterialFactory.TryResolveMaterialCategory(
                "hollow_citadel", "EOTR_HollowCitadel_Metal", out string metalCategory) &&
            metalCategory == "metal";
        Check(materialCategoriesResolve,
            "original_blender_material_slots_resolve_to_mobile_pbr_foliage_and_water_shaders");

        Check(QuestCampaignCatalog.Validate(out string campaignCatalogFailure),
            "eight_step_main_campaign_has_a_playable_last_shore_mission_before_the_true_finale");
        bool everyChoiceHasTwoDifferentPlayableBranches =
            NarrativeChoiceCatalog.Choices.Count == 5 &&
            NarrativeChoiceCatalog.Choices.All(choice =>
                GameCatalog.Quests.ContainsKey(choice.First.FollowUpQuestId) &&
                GameCatalog.Quests.ContainsKey(choice.Second.FollowUpQuestId) &&
                choice.First.FollowUpQuestId != choice.Second.FollowUpQuestId);
        Check(NarrativeChoiceCatalog.Validate(out string narrativeChoiceFailure) &&
            everyChoiceHasTwoDifferentPlayableBranches,
            "five_regional_story_choices_each_unlock_two_distinct_playable_follow_up_quests");
        var noRecordedChoices = new Dictionary<string, string>(StringComparer.Ordinal);
        var preserveRootChoice = new Dictionary<string, string>(StringComparer.Ordinal)
        {
            ["choice.verdant.root_memory"] = "preserve_roots"
        };
        bool branchQuestSelectionIsExclusive =
            !NarrativeChoiceCatalog.IsFollowUpQuestUnlocked("quest.choice.verdant.preserve_roots", noRecordedChoices) &&
            NarrativeChoiceCatalog.IsFollowUpQuestUnlocked("quest.choice.verdant.preserve_roots", preserveRootChoice) &&
            !NarrativeChoiceCatalog.IsFollowUpQuestUnlocked("quest.choice.verdant.harvest_rootheart", preserveRootChoice) &&
            NarrativeChoiceCatalog.TryGetNpcFollowUpQuest("npc.verdant.alen", preserveRootChoice, out string selectedBranch) &&
            selectedBranch == "quest.choice.verdant.preserve_roots";
        Check(branchQuestSelectionIsExclusive,
            "story_choice_unlocks_only_its_own_branch_quest_for_the_original_npc");

        QuestService narrativePersistence = QuestService.Instance;
        QuestSnapshot narrativeSnapshotBefore = narrativePersistence.Capture();
        bool narrativeChoiceDiskShapeRoundTrip = false;
        bool narrativeChoiceWaitsForItsStoryQuest = false;
        try
        {
            narrativeChoiceWaitsForItsStoryQuest =
                !NarrativeChoiceCatalog.TryGetPending(
                    "npc.verdant.alen",
                    new HashSet<string>(StringComparer.Ordinal),
                    new Dictionary<string, string>(StringComparer.Ordinal),
                    out _) &&
                NarrativeChoiceCatalog.TryGetPending(
                    "npc.verdant.alen",
                    new HashSet<string>(StringComparer.Ordinal) { "quest.verdant.roots_that_remember" },
                    new Dictionary<string, string>(StringComparer.Ordinal),
                    out NarrativeChoiceDefinition? pendingDecision) &&
                pendingDecision?.Id == "choice.verdant.root_memory";

            narrativePersistence.Restore(new QuestSnapshot
            {
                CompletedQuests = ["quest.verdant.roots_that_remember"],
                StoryChoices = new Dictionary<string, string>(StringComparer.Ordinal)
                {
                    ["choice.verdant.root_memory"] = "preserve_roots"
                }
            });
            string narrativeJson = System.Text.Json.JsonSerializer.Serialize(
                narrativePersistence.Capture());
            QuestSnapshot? loadedNarrative =
                System.Text.Json.JsonSerializer.Deserialize<QuestSnapshot>(narrativeJson);
            narrativePersistence.Restore(loadedNarrative ?? new QuestSnapshot());
            bool recordedDecisionCannotBeOfferedAgain =
                !NarrativeChoiceCatalog.TryGetPending(
                    "npc.verdant.alen",
                    narrativePersistence.CompletedQuests,
                    narrativePersistence.StoryChoices,
                    out _);
            narrativeChoiceDiskShapeRoundTrip = recordedDecisionCannotBeOfferedAgain &&
                narrativePersistence.StoryChoices.TryGetValue(
                    "choice.verdant.root_memory", out string? savedOutcome) &&
                savedOutcome == "preserve_roots" &&
                NarrativeChoiceCatalog.TryGetRecordedAftermath(
                    "npc.verdant.alen", narrativePersistence.StoryChoices, out DialogueLine aftermath) &&
                !string.IsNullOrWhiteSpace(aftermath.Arabic) &&
                !string.IsNullOrWhiteSpace(aftermath.English);
        }
        finally
        {
            narrativePersistence.Restore(narrativeSnapshotBefore);
        }
        Check(narrativeChoiceWaitsForItsStoryQuest && narrativeChoiceDiskShapeRoundTrip,
            "regional_story_choices_require_completed_quests_and_survive_quest_snapshot_serialization");

        var campaignStartPrerequisites = new HashSet<string>(StringComparer.Ordinal)
        {
            "quest.first_echoes"
        };
        bool campaignStaysLockedUntilBothVerdantStoryThreadsAreClaimed =
            !QuestCampaignCatalog.ArePrerequisitesMet(
                "quest.campaign.verdant_seal", campaignStartPrerequisites);
        campaignStartPrerequisites.Add("quest.verdant.roots_that_remember");
        bool verdantCampaignUnlocksAfterItsStoryPrerequisites =
            QuestCampaignCatalog.ArePrerequisitesMet(
                "quest.campaign.verdant_seal", campaignStartPrerequisites);
        Check(campaignStaysLockedUntilBothVerdantStoryThreadsAreClaimed &&
            verdantCampaignUnlocksAfterItsStoryPrerequisites,
            "campaign_first_seal_waits_for_both_intro_and_rootbound_cavern_story_quests");

        var allCampaignPrerequisites = new HashSet<string>(StringComparer.Ordinal)
        {
            "quest.first_echoes", "quest.verdant.roots_that_remember",
            "quest.campaign.verdant_seal", "quest.ember.ashen_forge",
            "quest.campaign.ember_seal", "quest.frost.blueglass_cavern",
            "quest.campaign.frost_seal", "quest.mire.drowned_chapel",
            "quest.campaign.mire_seal", "quest.citadel.void_vault",
            "quest.campaign.citadel_seal", "quest.citadel.names_in_ash"
        };
        bool finaleRequiresEveryRegionalSealAndArchiveStory =
            QuestCampaignCatalog.ArePrerequisitesMet(
                "quest.campaign.final_resonance", allCampaignPrerequisites);

        Dictionary<string, string> allFiveRegionalChoices = new(StringComparer.Ordinal);
        HashSet<string> allChosenConsequenceQuests =
            new(allCampaignPrerequisites, StringComparer.Ordinal);
        foreach (NarrativeChoiceDefinition decision in NarrativeChoiceCatalog.Choices)
        {
            allFiveRegionalChoices[decision.Id] = decision.First.Id;
            allChosenConsequenceQuests.Add(decision.First.FollowUpQuestId);
        }
        bool finaleWaitsForEveryRecordedChoiceAndItsSelectedQuest =
            NarrativeChoiceCatalog.AreRegionalConsequencesComplete(
                allChosenConsequenceQuests, allFiveRegionalChoices);
        Dictionary<string, string> fourRegionalChoices =
            new(allFiveRegionalChoices, StringComparer.Ordinal);
        fourRegionalChoices.Remove(NarrativeChoiceCatalog.Choices[4].Id);
        bool finaleStaysLockedWhenARegionalChoiceIsMissing =
            !NarrativeChoiceCatalog.AreRegionalConsequencesComplete(
                allChosenConsequenceQuests, fourRegionalChoices);
        HashSet<string> fourConsequenceQuests =
            new(allChosenConsequenceQuests, StringComparer.Ordinal);
        fourConsequenceQuests.Remove(NarrativeChoiceCatalog.Choices[3].First.FollowUpQuestId);
        bool finaleStaysLockedUntilTheChosenConsequenceIsCompleted =
            !NarrativeChoiceCatalog.AreRegionalConsequencesComplete(
                fourConsequenceQuests, allFiveRegionalChoices);
        bool epilogueReflectsAllFiveSelectedRegionalConsequences =
            NarrativeChoiceCatalog.GetEndingConsequences(true, allFiveRegionalChoices).Count == 5 &&
            NarrativeChoiceCatalog.GetEndingConsequences(false, allFiveRegionalChoices).Count == 5;
        CampaignEndingProfile restoredOutcome =
            NarrativeChoiceCatalog.ResolveCampaignEnding(allFiveRegionalChoices);
        Dictionary<string, string> allShelterChoices = new(StringComparer.Ordinal);
        foreach (NarrativeChoiceDefinition decision in NarrativeChoiceCatalog.Choices)
            allShelterChoices[decision.Id] = decision.Second.Id;
        CampaignEndingProfile shelterOutcome =
            NarrativeChoiceCatalog.ResolveCampaignEnding(allShelterChoices);
        Dictionary<string, string> mixedChoices = new(allFiveRegionalChoices, StringComparer.Ordinal);
        for (int i = 0; i < 3; i++)
            mixedChoices[NarrativeChoiceCatalog.Choices[i].Id] =
                NarrativeChoiceCatalog.Choices[i].Second.Id;
        CampaignEndingProfile mixedOutcome =
            NarrativeChoiceCatalog.ResolveCampaignEnding(mixedChoices);
        CampaignEndingProfile incompleteOutcome =
            NarrativeChoiceCatalog.ResolveCampaignEnding(fourRegionalChoices);
        string[][] restoredFinalWaves = RiftConvergenceDirector.GetFinalWaves(restoredOutcome.Id);
        string[][] accordFinalWaves = RiftConvergenceDirector.GetFinalWaves(mixedOutcome.Id);
        string[][] shelteredFinalWaves = RiftConvergenceDirector.GetFinalWaves(shelterOutcome.Id);
        RiftConvergenceDirector.FinalBossChallengeProfile restoredBossChallenge =
            RiftConvergenceDirector.GetBossChallengeProfile(restoredOutcome.Id);
        RiftConvergenceDirector.FinalBossChallengeProfile accordBossChallenge =
            RiftConvergenceDirector.GetBossChallengeProfile(mixedOutcome.Id);
        RiftConvergenceDirector.FinalBossChallengeProfile shelteredBossChallenge =
            RiftConvergenceDirector.GetBossChallengeProfile(shelterOutcome.Id);
        bool savedEndingChangesFinalEncounter =
            new[] { restoredFinalWaves, accordFinalWaves, shelteredFinalWaves }
                .All(waves => waves.Length == 3 && waves.All(wave => wave.Length == 3)) &&
            !restoredFinalWaves.SelectMany(wave => wave).SequenceEqual(
                accordFinalWaves.SelectMany(wave => wave), StringComparer.Ordinal) &&
            !accordFinalWaves.SelectMany(wave => wave).SequenceEqual(
                shelteredFinalWaves.SelectMany(wave => wave), StringComparer.Ordinal) &&
            restoredBossChallenge.HealthMultiplier < accordBossChallenge.HealthMultiplier &&
            accordBossChallenge.HealthMultiplier < shelteredBossChallenge.HealthMultiplier &&
            restoredBossChallenge.DamageMultiplier < accordBossChallenge.DamageMultiplier &&
            accordBossChallenge.DamageMultiplier < shelteredBossChallenge.DamageMultiplier;
        bool regionalChoicesChangeTheActualCampaignEnding =
            restoredOutcome.Id == "restored_dawn" && restoredOutcome.RestorationChoices == 5 &&
            shelterOutcome.Id == "sheltered_dawn" && shelterOutcome.ShelterChoices == 5 &&
            mixedOutcome.Id == "fivefold_accord" &&
            mixedOutcome.RestorationChoices == 2 && mixedOutcome.ShelterChoices == 3 &&
            incompleteOutcome.Id == "unresolved" &&
            savedEndingChangesFinalEncounter;

        bool optionalBountiesRemainOutsideTheMainCampaign =
            !QuestCampaignCatalog.IsCampaignQuest("quest.settlement.verdant.rift_bounty") &&
            QuestCampaignCatalog.GetPrerequisites("quest.settlement.verdant.rift_bounty").Count == 0;
        bool sixFollowUpsAreReachableFromTheirOriginalNpcActors =
            GameCatalog.NpcById["npc.mira"].AdditionalQuestIds?.Contains("quest.campaign.verdant_seal") == true &&
            GameCatalog.NpcById["npc.ember.marek"].AdditionalQuestIds?.Contains("quest.campaign.ember_seal") == true &&
            GameCatalog.NpcById["npc.frost.eira"].AdditionalQuestIds?.Contains("quest.campaign.frost_seal") == true &&
            GameCatalog.NpcById["npc.mire.salim"].AdditionalQuestIds?.Contains("quest.campaign.mire_seal") == true &&
            GameCatalog.NpcById["npc.citadel.veyra"].AdditionalQuestIds?.Contains("quest.campaign.citadel_seal") == true &&
            GameCatalog.NpcById["npc.citadel.orin"].AdditionalQuestIds?.Contains("quest.campaign.final_resonance") == true;
        bool finaleRequiresFiveDistinctRegionalShrineEvents =
            GameCatalog.Quests["quest.campaign.final_resonance"].Objectives.Count == 5 &&
            GameCatalog.Quests["quest.campaign.final_resonance"].Objectives
                .Select(objective => objective.SignalId).Distinct(StringComparer.Ordinal).Count() == 5 &&
            GameCatalog.Quests["quest.campaign.final_resonance"].Objectives.All(objective =>
                objective.SignalId.StartsWith("world.shrine_activated.", StringComparison.Ordinal));
        bool shoreMissionUnlocksAfterFivefoldResonance =
            QuestCampaignCatalog.ArePrerequisitesMet("quest.campaign.tidebound_shore",
                new HashSet<string>(StringComparer.Ordinal) { "quest.campaign.final_resonance" }) &&
            GameCatalog.Quests["quest.campaign.tidebound_shore"].Objectives.Count == 3 &&
            GameCatalog.Quests["quest.campaign.tidebound_shore"].Objectives.Any(objective =>
                objective.SignalId == "world.mire.tide_beacon_activated" && objective.RequiredCount == 3) &&
            GameCatalog.NpcById["npc.mire.salim"].AdditionalQuestIds?.Contains(
                "quest.campaign.tidebound_shore") == true;
        var finalPrerequisites = new HashSet<string>(StringComparer.Ordinal)
        {
            "quest.campaign.final_resonance"
        };
        bool finalGateRemainsSealedUntilTheShoreIsSecured =
            !QuestCampaignCatalog.ArePrerequisitesMet("quest.campaign.rift_convergence", finalPrerequisites);
        finalPrerequisites.Add("quest.campaign.tidebound_shore");
        bool trueEndingIsAssignedAfterTheShorelineMission =
            QuestCampaignCatalog.ArePrerequisitesMet("quest.campaign.rift_convergence", finalPrerequisites) &&
            GameCatalog.Quests["quest.campaign.rift_convergence"].Objectives.Any(objective =>
                objective.SignalId == "world.rift_convergence.completed") &&
            GameCatalog.NpcById["npc.citadel.orin"].AdditionalQuestIds?.Contains(
                "quest.campaign.rift_convergence") == true &&
            GameCatalog.Quests["quest.campaign.rift_convergence"].ExperienceReward >= 2500;
        Check(finaleRequiresEveryRegionalSealAndArchiveStory &&
            finaleWaitsForEveryRecordedChoiceAndItsSelectedQuest &&
            finaleStaysLockedWhenARegionalChoiceIsMissing &&
            finaleStaysLockedUntilTheChosenConsequenceIsCompleted &&
            epilogueReflectsAllFiveSelectedRegionalConsequences &&
            regionalChoicesChangeTheActualCampaignEnding &&
            optionalBountiesRemainOutsideTheMainCampaign &&
            sixFollowUpsAreReachableFromTheirOriginalNpcActors &&
            finaleRequiresFiveDistinctRegionalShrineEvents &&
            shoreMissionUnlocksAfterFivefoldResonance &&
            finalGateRemainsSealedUntilTheShoreIsSecured &&
            trueEndingIsAssignedAfterTheShorelineMission,
            "five_saved_regional_choices_unlock_three_epilogues_and_change_the_rift_convergence_enemy_waves_and_boss_challenge_after_tidebound_shore");

        Check(TideboundShoreDirector.Validate(out string shorelineMissionFailure),
            "drowned_mire_has_a_savebacked_three_beacon_coast_mission_with_three_original_enemy_waves");
        Check(World.RegionalEncounterCatalog.IsValid(out string encounterCatalogFailure),
            "fifteen_original_actor_encounters_are_distributed_three_per_region");

        Check(World.RegionSettlementServiceComposer.ValidateCatalog(out string settlementCatalogFailure),
            "thirty_original_settlement_buildings_map_to_five_regional_service_networks_and_contract_boards");
        Check(GameCatalog.Regions.All(region =>
            World.RegionSettlementServiceComposer.HasRegionalContract(region.Id) &&
            GameCatalog.Quests.TryGetValue(World.RegionSettlementServiceComposer.RegionalContractId(region.Id), out QuestDefinition? contract) &&
            contract.Objectives.Count == 1 &&
            contract.Objectives[0].SignalId == "combat.enemy_defeated.region." + region.Id),
            "five_settlement_boards_offer_region_scoped_hunts_and_persist_contract_progress");

        Check(World.WorldDungeonCatalog.Validate(out string dungeonCatalogFailure),
            "three_original_dungeons_have_three_floors_with_unique_encounters_two_seals_and_treasure_per_floor");
        Check(World.WorldDungeonCatalog.All.All(dungeon =>
            dungeon.Floors.Count == 3 &&
            dungeon.Floors[0].BossId == "" && dungeon.Floors[1].BossId == "" &&
            !string.IsNullOrWhiteSpace(dungeon.Floors[2].BossId) &&
            World.ActorSceneCatalog.HasBoss(dungeon.Floors[2].BossId) &&
            dungeon.Floors[1].SpawnPosition.DistanceTo(dungeon.Floors[1].EncounterAnchor) >= 4.5f &&
            dungeon.Floors[2].SpawnPosition.DistanceTo(dungeon.Floors[2].EncounterAnchor) >= 4.5f),
            "each_dungeon_final_floor_uses_its_original_three_phase_regional_boss_scene");
        Check(TestDungeonFloorPersistence(),
            "dungeon_floor_gates_require_both_seals_and_encounter_clear_and_restore_highest_reached_floor");

        WorldPersistentState encounterPersistence = WorldPersistentState.Instance;
        WorldObjectSnapshot worldObjectsBeforeEncounterTest = encounterPersistence.Capture();
        bool encounterSnapshotRoundTrip = false;
        try
        {
            encounterPersistence.Restore(new WorldObjectSnapshot
            {
                ClearedEncounterIds = ["encounter.persistence.acceptance"]
            });
            string encounterSnapshotJson = System.Text.Json.JsonSerializer.Serialize(
                encounterPersistence.Capture());
            WorldObjectSnapshot? restoredEncounterSnapshot =
                System.Text.Json.JsonSerializer.Deserialize<WorldObjectSnapshot>(encounterSnapshotJson);
            encounterPersistence.Restore(restoredEncounterSnapshot ?? new WorldObjectSnapshot());
            encounterSnapshotRoundTrip =
                encounterPersistence.IsEncounterCleared("encounter.persistence.acceptance") &&
                encounterPersistence.Capture().ClearedEncounterIds?.Contains(
                    "encounter.persistence.acceptance") == true;
        }
        finally
        {
            encounterPersistence.Restore(worldObjectsBeforeEncounterTest);
        }

        Check(encounterSnapshotRoundTrip,
            "cleared_exploration_encounters_roundtrip_through_world_save_snapshot");

        Check(World.RegionalCrisisCatalog.IsValid(out string regionalCrisisFailure) &&
            World.RegionalCrisisCatalog.All.Count == 15 &&
            GameCatalog.Regions.All(region =>
                World.RegionalCrisisCatalog.ForRegion(region.Id).Count == 3 &&
                World.RegionalCrisisCatalog.ForRegion(region.Id).All(crisis =>
                    crisis.Waves.Count == 3 &&
                    crisis.Waves.All(wave => wave.Length == 3) &&
                    crisis.ExperienceReward > 0 && crisis.CurrencyReward > 0)),
            "fifteen_regional_crises_have_three_original_three_enemy_waves_and_rewards_in_each_region");

        WorldPersistentState crisisPersistence = WorldPersistentState.Instance;
        WorldObjectSnapshot crisisSnapshotBefore = crisisPersistence.Capture();
        bool crisisCompletionRoundTrip = false;
        try
        {
            crisisPersistence.Restore(new WorldObjectSnapshot
            {
                CompletedRegionalCrisisIds = ["crisis.verdant.rootfall"]
            });
            string crisisJson = System.Text.Json.JsonSerializer.Serialize(crisisPersistence.Capture());
            WorldObjectSnapshot? loadedCrisisSnapshot =
                System.Text.Json.JsonSerializer.Deserialize<WorldObjectSnapshot>(crisisJson);
            crisisPersistence.Restore(loadedCrisisSnapshot ?? new WorldObjectSnapshot());
            crisisCompletionRoundTrip =
                crisisPersistence.IsRegionalCrisisCompleted("crisis.verdant.rootfall") &&
                !crisisPersistence.IsRegionalCrisisCompleted("crisis.verdant.willow_wake");
        }
        finally
        {
            crisisPersistence.Restore(crisisSnapshotBefore);
        }

        Check(crisisCompletionRoundTrip,
            "regional_crisis_completion_roundtrips_through_world_save_and_rejects_unknown_ids");

        WorldObjectSnapshot convergenceSnapshotBefore = crisisPersistence.Capture();
        bool convergenceCompletionRoundTrip = false;
        try
        {
            crisisPersistence.Restore(new WorldObjectSnapshot { RiftConvergenceCompleted = true });
            string convergenceJson = System.Text.Json.JsonSerializer.Serialize(crisisPersistence.Capture());
            WorldObjectSnapshot? loadedConvergence =
                System.Text.Json.JsonSerializer.Deserialize<WorldObjectSnapshot>(convergenceJson);
            crisisPersistence.Restore(loadedConvergence ?? new WorldObjectSnapshot());
            convergenceCompletionRoundTrip = crisisPersistence.IsRiftConvergenceCompleted;
        }
        finally
        {
            crisisPersistence.Restore(convergenceSnapshotBefore);
        }
        Check(convergenceCompletionRoundTrip,
            "final_rift_convergence_completion_roundtrips_through_world_save_state");

        WorldObjectSnapshot shoreSnapshotBefore = crisisPersistence.Capture();
        bool tideBeaconPersistenceRoundTrip = false;
        try
        {
            crisisPersistence.Restore(new WorldObjectSnapshot
            {
                ActivatedMechanismIds = TideboundShoreDirector.BeaconMechanismIds.Take(2).ToArray()
            });
            string shoreJson = System.Text.Json.JsonSerializer.Serialize(crisisPersistence.Capture());
            WorldObjectSnapshot? loadedShore =
                System.Text.Json.JsonSerializer.Deserialize<WorldObjectSnapshot>(shoreJson);
            crisisPersistence.Restore(loadedShore ?? new WorldObjectSnapshot());
            tideBeaconPersistenceRoundTrip =
                TideboundShoreDirector.BeaconMechanismIds.Take(2)
                    .All(id => crisisPersistence.IsMechanismActivated(id)) &&
                !crisisPersistence.IsMechanismActivated(
                    TideboundShoreDirector.BeaconMechanismIds[2]);
        }
        finally
        {
            crisisPersistence.Restore(shoreSnapshotBefore);
        }
        Check(tideBeaconPersistenceRoundTrip,
            "last_shore_tide_beacon_activation_roundtrips_through_world_save_state");
        Check(RiftConvergenceDirector.Validate(out string convergenceFailure),
            "final_convergence_has_three_original_enemy_waves_and_the_original_rift_sovereign_rig");

        Check(World.NpcDailyScheduleCatalog.IsCompleteForSpawnedPopulation(out string npcScheduleFailure) &&
            World.NpcDailyScheduleCatalog.ScheduledNpcCount == 13 &&
            World.NpcDailyScheduleCatalog.PhaseAt(2f) == World.NpcDailyPhase.Rest &&
            World.NpcDailyScheduleCatalog.PhaseAt(7f) == World.NpcDailyPhase.Morning &&
            World.NpcDailyScheduleCatalog.PhaseAt(12f) == World.NpcDailyPhase.Work &&
            World.NpcDailyScheduleCatalog.PhaseAt(19f) == World.NpcDailyPhase.Social,
            "all_thirteen_spawned_region_npcs_have_day_night_routines");

        Check(TransformationDialogueCatalog.Validate(out string transformationDialogueFailure) &&
            TransformationDialogueCatalog.FormIds.Count == 4 &&
            TransformationDialogueCatalog.FormIds.All(formId =>
                TransformationDialogueCatalog.GetLines(formId).Count == 3 &&
                TransformationDialogueCatalog.GetLines(formId).All(line =>
                    line.StartSeconds >= 0 &&
                    line.HoldSeconds >= .25f &&
                    !string.IsNullOrWhiteSpace(line.SpeakerArabic) &&
                    !string.IsNullOrWhiteSpace(line.SpeakerEnglish) &&
                    !string.IsNullOrWhiteSpace(line.TextArabic) &&
                    !string.IsNullOrWhiteSpace(line.TextEnglish))),
            "four_transformations_have_distinct_timed_arabic_and_english_cinematic_subtitle_sequences");
        Check(Actors.TransformationCinematicDirector.HasFourDistinctProfiles() &&
            Actors.TransformationCinematicDirector.GetProfile("rift_awakening").EntryClip ==
                "Transform_RiftAwakening_Entry" &&
            Actors.TransformationCinematicDirector.GetProfile("rift_awakening").RevealClip ==
                "Transform_RiftAwakening_Reveal" &&
            Actors.TransformationCinematicDirector.GetProfile("wildheart_ascension").EntryClip ==
                "Transform_WildheartAscension_Entry" &&
            Actors.TransformationCinematicDirector.GetProfile("astral_ascendant").EntryClip ==
                "Transform_AstralAscendant_Entry" &&
            Actors.TransformationCinematicDirector.GetProfile("rift_sovereign").EntryClip ==
                "Transform_RiftSovereign_Entry",
            "four_transformations_use_distinct_blender_authored_entry_and_reveal_clips_and_camera_energy_profiles");
        Check(AudioManager.Instance is not null &&
            AudioManager.Instance.HasProceduralAudio &&
            AudioManager.Instance.AvailableCueCount == 33 &&
            AudioManager.IsSupportedCue("transformation") &&
            AudioManager.IsSupportedCue("boss_telegraph") &&
            AudioManager.GetTransformationCueId("rift_awakening") == "transform_rift_awakening" &&
            AudioManager.GetTransformationCueId("wildheart_ascension") == "transform_wildheart" &&
            AudioManager.GetTransformationCueId("astral_ascendant") == "transform_astral" &&
            AudioManager.GetTransformationCueId("rift_sovereign") == "transform_sovereign" &&
            new[]
            {
                "transform_rift_awakening", "transform_wildheart", "transform_astral", "transform_sovereign",
                "transform_reveal_rift_awakening", "transform_reveal_wildheart",
                "transform_reveal_astral", "transform_reveal_sovereign"
            }.All(AudioManager.IsSupportedCue),
            "original_procedural_audio_engine_builds_adaptive_score_and_thirty_three_event_cues_including_four_transform_entry_and_reveal_pairs");
        Check(new[] { "menu", "opening", "explore", "dialogue", "combat", "boss", "transformation" }
            .All(AudioManager.IsSupportedMusicState),
            "adaptive_music_supports_every_presentation_and_gameplay_state");
        Check(UI.OpeningCinematic.HasOriginalCinematicAssets(),
            "opening_cinematic_uses_original_imported_hero_and_verdant_reach_environment_assets");
        Check(UI.MainMenuBackdrop.HasCinematicMenuAssets(),
            "main_menu_has_original_imported_hero_and_verdant_reach_environment_assets");
        Check(
            World.NpcDialogueController.CalculateTypewriterDuration(0) >= .35f &&
            World.NpcDialogueController.CalculateTypewriterDuration(10) <= 2.2f &&
            Math.Abs(World.NpcDialogueController.CalculateTypewriterDuration(1000) - 2.2f) < .001f,
            "localized_dialogue_typewriter_uses_bounded_readable_reveal_duration");

        var performanceProfileProbe = new GameState { TargetFrameRate = 90 };
        bool performanceConfigured =
            MobilePerformanceProfile.ConfigurePreset(performanceProfileProbe, "performance") &&
            performanceProfileProbe.QualityPreset == "performance" &&
            Math.Abs(performanceProfileProbe.RenderScale - .70f) < .001f &&
            !performanceProfileProbe.ShadowsEnabled &&
            performanceProfileProbe.ShadowQuality == 0;
        bool balancedConfigured =
            MobilePerformanceProfile.ConfigurePreset(performanceProfileProbe, "balanced") &&
            performanceProfileProbe.ShadowsEnabled &&
            performanceProfileProbe.ShadowQuality == 1;
        bool highConfigured =
            MobilePerformanceProfile.ConfigurePreset(performanceProfileProbe, "high") &&
            Math.Abs(performanceProfileProbe.RenderScale - .98f) < .001f &&
            performanceProfileProbe.ShadowQuality == 2 &&
            performanceProfileProbe.TargetFrameRate == 90;
        bool invalidPresetRejected =
            !MobilePerformanceProfile.ConfigurePreset(performanceProfileProbe, "ultra");
        performanceProfileProbe.Free();
        Check(performanceConfigured && balancedConfigured && highConfigured && invalidPresetRejected,
            "mobile_quality_presets_apply_distinct_render_shadow_particle_profiles_without_overriding_user_fps_cap");

        float adaptiveDownscale = MobilePerformanceProfile.EvaluateAdaptiveRenderScale(
            .85f, .85f, 19f, 3f, 60);
        float adaptiveRecovery = MobilePerformanceProfile.EvaluateAdaptiveRenderScale(
            .70f, .85f, 11f, 2f, 60);
        float cpuBoundUnchanged = MobilePerformanceProfile.EvaluateAdaptiveRenderScale(
            .70f, .85f, 20f, 12f, 60);
        float adaptiveFloor = MobilePerformanceProfile.EvaluateAdaptiveRenderScale(
            .55f, .85f, 30f, 2f, 60);
        Check(Math.Abs(adaptiveDownscale - .815f) < .001f &&
            Math.Abs(adaptiveRecovery - .7125f) < .001f &&
            Math.Abs(cpuBoundUnchanged - .70f) < .001f &&
            Math.Abs(adaptiveFloor - .55f) < .001f,
            "mobile_adaptive_resolution_downscales_recovers_avoids_cpu_bound_frames_and_respects_floor");

        bool manualRenderScaleChangeRebasesGovernor =
            MobilePerformanceProfile.HasRenderProfileChanged("balanced", .82f, "balanced", .90f);
        bool unchangedRenderProfileKeepsGovernor =
            !MobilePerformanceProfile.HasRenderProfileChanged("balanced", .85f, "balanced", .85f);
        bool presetChangeRebasesGovernor =
            MobilePerformanceProfile.HasRenderProfileChanged("balanced", .85f, "performance", .70f);
        Check(manualRenderScaleChangeRebasesGovernor &&
            unchangedRenderProfileKeepsGovernor &&
            presetChangeRebasesGovernor,
            "adaptive_resolution_respects_manual_render_scale_and_quality_preset_changes");

        bool standardInteriorFound = World.WorldInteriorCatalog.TryGet(
            "loc.verdant.mira", out World.WorldInteriorDefinition standardInterior);
        bool dungeonInteriorFound = World.WorldInteriorCatalog.TryGet(
            "loc.ember.ashen_forge", out World.WorldInteriorDefinition dungeonInterior) &&
            World.WorldDungeonCatalog.TryGetByInterior(dungeonInterior.Id, out _);
        World.InteriorReflectionProbeProfile standardReflection =
            standardInteriorFound
                ? World.WorldBuilder.GetInteriorReflectionProbeProfile(standardInterior)
                : default;
        World.InteriorReflectionProbeProfile dungeonReflection =
            dungeonInteriorFound
                ? World.WorldBuilder.GetInteriorReflectionProbeProfile(dungeonInterior)
                : default;
        Check(standardInteriorFound && dungeonInteriorFound &&
            standardReflection.Size.X is > 17f and < 18f &&
            standardReflection.Size.Y is > 6f and < 7f &&
            standardReflection.Size.Z is > 15f and < 16f &&
            dungeonReflection.Size.Y > 14f &&
            standardReflection.Center.Y > standardInterior.Center.Y &&
            dungeonReflection.Center.Y > dungeonInterior.Center.Y,
            "mobile_interior_reflection_profiles_fit_single_floor_rooms_and_three_floor_dungeons");

        var heroAnimationGraph = Actors.HeroAnimationDriver.CreateAnimationTreeGraph(
            "Idle", "Walk", "Run", "Jump", "Fall");
        bool heroAnimationGraphHasGroundBlend =
            heroAnimationGraph.GetNode(new StringName("GroundLocomotion")) is AnimationNodeBlendSpace1D;
        bool heroAnimationGraphHasAirBlend =
            heroAnimationGraph.GetNode(new StringName("AirLocomotion")) is AnimationNodeBlendSpace1D;
        bool heroAnimationGraphHasGroundAirBlend =
            heroAnimationGraph.GetNode(new StringName("GroundAir")) is AnimationNodeBlend2;
        bool heroAnimationGraphHasActionOverlay =
            heroAnimationGraph.GetNode(new StringName("Action")) is AnimationNodeOneShot &&
            heroAnimationGraph.GetNode(new StringName("ActionClip")) is AnimationNodeAnimation;
        Check(heroAnimationGraphHasGroundBlend && heroAnimationGraphHasAirBlend &&
            heroAnimationGraphHasGroundAirBlend && heroAnimationGraphHasActionOverlay,
            "hero_animation_tree_builds_ground_air_blends_and_transient_action_overlay");

        Check(Actors.HeroProceduralIkController.HasRequiredLegBones(
            ["LeftUpperLeg", "LeftLowerLeg", "LeftFoot",
             "RightUpperLeg", "RightLowerLeg", "RightFoot"]) &&
            !Actors.HeroProceduralIkController.HasRequiredLegBones(
                ["LeftUpperLeg", "LeftLowerLeg", "LeftFoot"]),
            "hero_unified_procedural_ik_requires_both_two_bone_leg_chains");
        Check(Actors.HeroProceduralIkController.HasRequiredSupportBones(
            ["LeftUpperArm", "LeftLowerArm", "LeftHand", "RightHand"]) &&
            !Actors.HeroProceduralIkController.HasRequiredSupportBones(
                ["LeftUpperArm", "LeftLowerArm", "LeftHand"]),
            "hero_unified_procedural_ik_requires_complete_off_hand_chain");
        Check(Actors.HeroProceduralIkController.HasRequiredHumanoidBones(
            ["LeftUpperLeg", "LeftLowerLeg", "LeftFoot",
             "RightUpperLeg", "RightLowerLeg", "RightFoot",
             "LeftUpperArm", "LeftLowerArm", "LeftHand", "RightHand"]) &&
            !Actors.HeroProceduralIkController.HasRequiredHumanoidBones(
                ["LeftUpperLeg", "LeftLowerLeg", "LeftFoot",
                 "RightUpperLeg", "RightLowerLeg", "RightFoot"]),
            "hero_unified_procedural_ik_requires_complete_humanoid_rig");

        string[] weaponAnimationStyles =
            ["single_sword", "dual_blades", "greatsword", "spear", "bow", "energy_weapon"];
        string[] weaponAnimationClips = weaponAnimationStyles
            .SelectMany(style => Enumerable.Range(1, 3)
                .Select(step => Actors.HeroAnimationDriver.BuildWeaponAttackClipName(style, false, step))
                .Append(Actors.HeroAnimationDriver.BuildWeaponAttackClipName(style, true, 1)))
            .ToArray();
        Check(weaponAnimationClips.Length == 24 &&
            weaponAnimationClips.Distinct(StringComparer.Ordinal).Count() == 24 &&
            weaponAnimationStyles.All(style =>
                !string.IsNullOrWhiteSpace(Actors.HeroAnimationDriver.BuildWeaponAttackClipName(style, true, 1))) &&
            Actors.HeroAnimationDriver.BuildWeaponAttackClipName("greatsword", false, 2) == "Weapon_Greatsword_Light_2" &&
            Actors.HeroAnimationDriver.BuildWeaponAttackClipName("bow", true, 1) == "Weapon_Bow_Heavy" &&
            Actors.HeroAnimationDriver.BuildWeaponAttackClipName("invalid", false, 1) == "",
            "six_weapon_styles_resolve_to_24_unique_authored_attack_clips");

        var adaptiveSaveProbe = new GameState { AdaptiveResolutionEnabled = false };
        bool adaptivePreferencePersists = !adaptiveSaveProbe.Capture().AdaptiveResolutionEnabled;
        adaptiveSaveProbe.Free();
        Check(adaptivePreferencePersists,
            "adaptive_resolution_preference_is_included_in_player_save_snapshot");

        var settingsSignalProbe = new GameState();
        int settingsNotificationCount = 0;
        settingsSignalProbe.SettingsChanged += () => settingsNotificationCount++;
        settingsSignalProbe.NotifySettingsChanged();
        settingsSignalProbe.EmitSignal(GameState.SignalName.StateChanged);
        bool settingsSignalsAreSeparated = settingsNotificationCount == 1;
        settingsSignalProbe.Free();
        Check(settingsSignalsAreSeparated,
            "render_profile_listens_only_to_settings_notifications_not_frequent_gameplay_state_changes");

        const string premiumThemePath = "res://ui/themes/eotr_mobile_theme.tres";
        Theme? premiumTheme = GD.Load<Theme>(premiumThemePath);
        Check(ProjectSettings.GetSetting("gui/theme/custom", "").AsString() == premiumThemePath &&
            premiumTheme is not null,
            "premium_mobile_theme_is_generated_loaded_and_assigned");
        Check(premiumTheme is not null &&
            premiumTheme.HasStylebox("normal", "Button") &&
            premiumTheme.HasStylebox("hover", "Button") &&
            premiumTheme.HasStylebox("panel", "PanelContainer") &&
            premiumTheme.HasStylebox("fill", "ProgressBar") &&
            premiumTheme.DefaultFontSize >= 16,
            "premium_mobile_theme_contains_button_panel_progress_and_typography_tokens");

        var uiFactoryHost = new Control { Name = "PremiumUiFactoryTestHost" };
        AddChild(uiFactoryHost);
        CanvasLayer factoryCanvas = UI.PremiumCanvasUIFactory.CreateCanvas(
            uiFactoryHost, "FactoryCanvas", 4, out Control factoryRoot, out Control safeArea);
        PanelContainer factoryPanel = UI.PremiumCanvasUIFactory.CreatePanel(
            factoryRoot, "FactoryPanel", new Vector2(320, 220));
        Label factoryText = UI.PremiumCanvasUIFactory.CreateText(
            factoryPanel, "FactoryText", "اختبار الواجهة", "UI Factory Test", 20);
        bool factoryButtonPressed = false;
        Button factoryButton = UI.PremiumCanvasUIFactory.CreateButton(
            factoryPanel, "FactoryButton", "قبول", "Accept", new Vector2(120, 44),
            () => factoryButtonPressed = true, primary: true);
        factoryButton.EmitSignal(BaseButton.SignalName.Pressed);
        float sliderValue = 0;
        HSlider factorySlider = UI.PremiumCanvasUIFactory.CreateSlider(
            factoryPanel, "FactorySlider", 0, 1, .1, .2, value => sliderValue = (float)value);
        factorySlider.Value = .7;
        ProgressBar factoryBar = UI.PremiumCanvasUIFactory.CreateBar(
            factoryPanel, "FactoryBar", Colors.Cyan, new Vector2(180, 12));
        UI.PremiumCanvasUIFactory.SetBar(factoryBar, .42f);
        Check(factoryCanvas.Layer == 4 && factoryRoot.GetParent() == factoryCanvas &&
            safeArea.GetParent() == factoryRoot,
            "premium_ui_factory_builds_canvas_and_safe_area_root");
        Check(factoryPanel.GetParent() == factoryRoot && factoryText.Text.Length > 0 &&
            factoryButtonPressed && Math.Abs(sliderValue - .7) < .001,
            "premium_ui_factory_builds_panels_text_buttons_and_functional_sliders");
        Check(Math.Abs(factoryBar.Value - .42) < .001 &&
            UI.PremiumCanvasUIFactory.Localized("عربي", "English") ==
                (LocaleService.Instance.IsRtl ? "عربي" : "English"),
            "premium_ui_factory_sets_progress_and_localizes_arabic_english");
        uiFactoryHost.Free();

        var weatherHost = new Node3D { Name = "RegionalWeatherFxTestHost" };
        AddChild(weatherHost);
        var weatherFx = new World.RegionalWeatherFx { Name = "RegionalWeatherFxUnderTest" };
        weatherHost.AddChild(weatherFx);
        weatherFx.ApplyWeatherProfile("rain");
        bool rainProfile = weatherFx.ActiveProfile == "rain" &&
            weatherFx.HasActiveParticles && weatherFx.ActiveParticleBudget > 0 &&
            weatherFx.ActiveParticleBudget <= 420;
        weatherFx.ApplyWeatherProfile("snow");
        bool snowProfile = weatherFx.ActiveProfile == "snow" &&
            weatherFx.HasActiveParticles && weatherFx.ActiveParticleBudget > 0 &&
            weatherFx.ActiveParticleBudget <= 220;
        weatherFx.ApplyWeatherProfile("rift_storm");
        bool riftProfile = weatherFx.ActiveProfile == "rift_storm" &&
            weatherFx.HasActiveParticles && weatherFx.ActiveParticleBudget > 0 &&
            weatherFx.ActiveParticleBudget <= 270;
        weatherFx.ApplyWeatherProfile("clear");
        bool clearProfile = weatherFx.ActiveProfile == "clear" &&
            !weatherFx.HasActiveParticles && weatherFx.ActiveParticleBudget == 0;
        Check(rainProfile && snowProfile && riftProfile && clearProfile,
            "regional_mobile_weather_profiles_switch_rain_snow_rift_storm_and_clear_with_bounded_gpu_particle_budgets");
        weatherHost.Free();

        var invalidDamage = new DamageInfo(
            float.NaN,
            new Vector3(float.PositiveInfinity, 0, 0),
            new Vector3(float.NaN, 0, 0),
            null,
            isCritical: true);
        Check(invalidDamage.Amount == 0 &&
            invalidDamage.Point == Vector3.Zero &&
            invalidDamage.Direction == Vector3.Zero &&
            invalidDamage.IsCritical,
            "damage_info_sanitizes_non_finite_values_and_preserves_critical_flag");

        var normalizedDamage = new DamageInfo(
            -5f, new Vector3(1, 2, 3), new Vector3(0, 0, -4), null);
        Check(normalizedDamage.Amount == 0 &&
            normalizedDamage.Point.IsEqualApprox(new Vector3(1, 2, 3)) &&
            normalizedDamage.Direction.IsEqualApprox(Vector3.Forward),
            "damage_info_clamps_negative_amount_and_normalizes_direction");

        Check(typeof(IDamageable).IsAssignableFrom(typeof(Actors.PlayerCharacter)) &&
            typeof(IDamageable).IsAssignableFrom(typeof(Actors.EnemyCharacter)) &&
            typeof(IDamageable).IsAssignableFrom(typeof(World.WorldDestructible)),
            "player_enemy_and_destructible_implement_shared_damage_contract");

        var disabledRiftBlockout = new Validation.ProceduralRiftCreatureBlockout();
        var disabledWarriorBlockout = new Validation.ProceduralStickWarriorBlockout();
        Check(!disabledRiftBlockout.Enabled && !disabledRiftBlockout.IsBuilt &&
            !disabledWarriorBlockout.Enabled && !disabledWarriorBlockout.IsBuilt,
            "procedural_art_blockouts_are_disabled_by_default");

        var creatureBlockout = new Validation.ProceduralRiftCreatureBlockout { Enabled = true, HasWings = true };
        AddChild(creatureBlockout);
        Check(creatureBlockout.IsBuilt && creatureBlockout.GetChildCount() == 1 &&
            creatureBlockout.GetChild(0).GetChildCount() >= 8,
            "unity_rift_creature_blockout_port_builds_validation_mesh_rig");
        creatureBlockout.QueueFree();

        var warriorBlockout = new Validation.ProceduralStickWarriorBlockout { Enabled = true };
        AddChild(warriorBlockout);
        Check(warriorBlockout.IsBuilt && warriorBlockout.GetChildCount() == 1 &&
            warriorBlockout.GetChild(0).GetChildCount() >= 11,
            "unity_stick_warrior_blockout_port_builds_validation_mesh_rig");
        warriorBlockout.QueueFree();

        Check(typeof(World.IWorldRegionScene).IsAssignableFrom(typeof(World.WorldBuilder)),
            "world_builder_implements_authored_region_readiness_contract");
        Check(World.RegionSceneCatalog.TryGetScenePath("verdant_reach", out string verdantScenePath) &&
            verdantScenePath == "res://scenes/regions/verdant_reach.tscn" &&
            ResourceLoader.Exists(verdantScenePath, "PackedScene"),
            "verdant_reach_uses_registered_authored_region_scene");
        Check(World.RegionSceneCatalog.TryGetScenePath("ember_scar", out string emberScenePath) &&
            emberScenePath == "res://scenes/regions/ember_scar.tscn" &&
            ResourceLoader.Exists(emberScenePath, "PackedScene") &&
            World.RegionSceneCatalog.HasOriginalAssets("ember_scar") &&
            WorldService.Instance.HasOriginalEnvironment("ember_scar"),
            "ember_scar_has_original_assets_and_authored_runtime_scene");
        Check(World.RegionSceneCatalog.TryGetScenePath("frostveil", out string frostScenePath) &&
            frostScenePath == "res://scenes/regions/frostveil.tscn" &&
            ResourceLoader.Exists(frostScenePath, "PackedScene") &&
            World.RegionSceneCatalog.HasOriginalAssets("frostveil") &&
            WorldService.Instance.HasOriginalEnvironment("frostveil"),
            "frostveil_has_original_assets_and_authored_runtime_scene");
        Check(World.RegionSceneCatalog.TryGetScenePath("drowned_mire", out string mireScenePath) &&
            mireScenePath == "res://scenes/regions/drowned_mire.tscn" &&
            ResourceLoader.Exists(mireScenePath, "PackedScene") &&
            World.RegionSceneCatalog.HasOriginalAssets("drowned_mire") &&
            WorldService.Instance.HasOriginalEnvironment("drowned_mire"),
            "drowned_mire_has_original_assets_and_authored_runtime_scene");
        Check(World.RegionSceneCatalog.TryGetScenePath("hollow_citadel", out string citadelScenePath) &&
            citadelScenePath == "res://scenes/regions/hollow_citadel.tscn" &&
            ResourceLoader.Exists(citadelScenePath, "PackedScene") &&
            World.RegionSceneCatalog.HasOriginalAssets("hollow_citadel") &&
            WorldService.Instance.HasOriginalEnvironment("hollow_citadel"),
            "hollow_citadel_has_original_assets_and_authored_runtime_scene");

        Check(TestGeneratedRegionArt("ember_scar", "res://scenes/generated/regions/EOTR_EmberScar_Art.tscn"),
            "generated_ember_scar_contains_lods_and_original_collision");
        Check(TestGeneratedRegionArt("frostveil", "res://scenes/generated/regions/EOTR_Frostveil_Art.tscn"),
            "generated_frostveil_contains_lods_and_original_collision");
        Check(TestGeneratedRegionArt("drowned_mire", "res://scenes/generated/regions/EOTR_DrownedMire_Art.tscn"),
            "generated_drowned_mire_contains_lods_and_original_collision");
        Check(TestGeneratedRegionArt("hollow_citadel", "res://scenes/generated/regions/EOTR_HollowCitadel_Art.tscn"),
            "generated_hollow_citadel_contains_lods_and_original_collision");

        Check(await TestMobilePbrMaterialApplicationAsync(
            "ember_scar", "res://scenes/generated/regions/EOTR_EmberScar_Art.tscn"),
            "ember_scar_imported_fbxs_receive_live_mobile_pbr_materials");
        Check(await TestMobilePbrMaterialApplicationAsync(
            "frostveil", "res://scenes/generated/regions/EOTR_Frostveil_Art.tscn"),
            "frostveil_imported_fbxs_receive_live_mobile_pbr_materials");
        Check(await TestMobilePbrMaterialApplicationAsync(
            "drowned_mire", "res://scenes/generated/regions/EOTR_DrownedMire_Art.tscn"),
            "drowned_mire_imported_fbxs_receive_live_mobile_pbr_materials");
        Check(await TestMobilePbrMaterialApplicationAsync(
            "hollow_citadel", "res://scenes/generated/regions/EOTR_HollowCitadel_Art.tscn"),
            "hollow_citadel_imported_fbxs_receive_live_mobile_pbr_materials");

        Check(TestFoliageProximityInteraction(),
            "mobile_foliage_shader_bends_when_player_moves_near_authored_leaf_cards");


        Check(World.ActorSceneCatalog.AllProductionActorsAvailable() &&
            World.ActorSceneCatalog.GetMissingProductionActors().Length == 0 &&
            World.RegionPopulationCatalog.AllMerchantIds.Count == 5 &&
            World.RegionPopulationCatalog.AllMerchantIds.All(World.ActorSceneCatalog.HasMerchant),
            "all_33_original_rigged_actor_scenes_including_five_merchants_are_imported_and_registered");
        Check(GameCatalog.Enemies.Count == 10 && GameCatalog.Bosses.Count == 5 &&
            GameCatalog.NpcById.Count == 13 &&
            World.RegionPopulationCatalog.TotalEnemySpawns == 30 &&
            World.RegionPopulationCatalog.TotalNpcSpawns == 13 &&
            World.RegionPopulationCatalog.TotalShopkeeperSpawns == 5,
            "all_five_regions_have_catalogued_enemy_boss_and_npc_population");

        foreach (RegionDefinition region in GameCatalog.Regions)
        {
            bool populationAvailable = World.RegionPopulationCatalog.HasCompleteOriginalPopulation(
                region.Id, out string[] missingPopulationActors);
            Check(populationAvailable &&
                World.RegionPopulationCatalog.EnemiesFor(region.Id).Count > 0 &&
                World.RegionPopulationCatalog.NpcsFor(region.Id).Count > 0 &&
                World.RegionPopulationCatalog.ShopkeepersFor(region.Id).Count == 1 &&
                World.RegionPopulationCatalog.BossFor(region.Id) is not null,
                "region_original_actor_population_is_complete_" + region.Id +
                (missingPopulationActors.Length > 0 ? "_missing_" + string.Join("_", missingPopulationActors) : ""));
        }

        foreach (RegionDefinition region in GameCatalog.Regions)
        {
            var populationHost = new Node3D { Name = "PopulationAcceptance_" + region.Id };
            AddChild(populationHost);

            bool composed = World.RegionPopulationComposer.TryCompose(
                populationHost, region, out World.RegionPopulationSummary population, out string populationFailure);
            Actors.EnemyCharacter[] spawnedEnemies = FindDescendants<Actors.EnemyCharacter>(populationHost)
                .Where(actor => !actor.IsBoss).ToArray();
            Actors.BossCharacter[] spawnedBosses = FindDescendants<Actors.BossCharacter>(populationHost).ToArray();
            World.NpcDialogueController[] spawnedNpcs = FindDescendants<World.NpcDialogueController>(populationHost).ToArray();
            World.ShopkeeperInteractable[] spawnedShopkeepers =
                FindDescendants<World.ShopkeeperInteractable>(populationHost).ToArray();

            BossDefinition? expectedBoss = World.RegionPopulationCatalog.BossFor(region.Id);
            int expectedBossCount = expectedBoss is not null &&
                !WorldService.Instance.CompletedBosses.Contains(expectedBoss.Id) ? 1 : 0;

            bool populationMatches = composed &&
                population.Enemies == World.RegionPopulationCatalog.EnemiesFor(region.Id).Count &&
                population.Bosses == expectedBossCount &&
                population.Npcs == World.RegionPopulationCatalog.NpcsFor(region.Id).Count &&
                population.Shopkeepers == World.RegionPopulationCatalog.ShopkeepersFor(region.Id).Count &&
                spawnedEnemies.Length == population.Enemies &&
                spawnedBosses.Length == population.Bosses &&
                spawnedNpcs.Length == population.Npcs &&
                spawnedShopkeepers.Length == population.Shopkeepers;
            bool everyActorUsesOriginalRig = spawnedEnemies.All(actor => actor.HasOriginalActorVisual) &&
                spawnedBosses.All(actor => actor.HasOriginalActorVisual) &&
                spawnedNpcs.All(actor => actor.HasOriginalActorVisual) &&
                spawnedShopkeepers.All(actor => actor.HasOriginalActorVisual);
            bool everyMerchantHasShopAnimations = spawnedShopkeepers.All(
                actor => actor.HasCompleteShopAnimationLibrary);

            Check(populationMatches && everyActorUsesOriginalRig && everyMerchantHasShopAnimations,
                "live_region_population_spawns_rigged_enemy_boss_npc_and_shopkeeper_actors_" + region.Id +
                (string.IsNullOrWhiteSpace(populationFailure) ? "" : "_failure_" + populationFailure.Replace(' ', '_')));

            // Stop rig animation tracks before removing imported skeleton/mesh nodes.
            // The headless DummyRenderer otherwise retains animation dependencies
            // while deferred scene-tree deletion is in flight.
            ReleaseImportedActorResources(populationHost);
            populationHost.ProcessMode = Node.ProcessModeEnum.Disabled;
            QueueNodeTreeFree(populationHost);
            // NavigationAgent3D unregisters its server RID on physics sync.
            // Wait for two physics frames so no live NavAgent3D RID reaches shutdown.
            await ToSignal(GetTree(), SceneTree.SignalName.PhysicsFrame);
            await ToSignal(GetTree(), SceneTree.SignalName.PhysicsFrame);
        }

        string[] enemyClips =
        [
            "Idle", "Walk", "Run", "Attack_Light", "Attack_Heavy",
            "HitReact", "Dodge", "Block", "Parry", "Jump", "Fall",
            "Land", "Interact", "Cast"
        ];
        string[] bossClips =
        [
            "Idle", "Walk", "Run", "Attack_Light", "Attack_Heavy",
            "HitReact", "Dodge", "Block", "Parry",
            "Boss_Sweep", "Boss_Shockwave", "Boss_RiftProjectile"
        ];
        string[] npcClips =
        [
            "Idle", "Walk", "Run", "Talk", "Work", "Interact", "Victory", "Defeat"
        ];

        foreach (string enemyId in GameCatalog.Enemies.Keys.OrderBy(value => value, StringComparer.Ordinal))
        {
            Check(await TestOriginalRiggedActorSceneAsync(
                World.ActorSceneCatalog.EnemyScenePath(enemyId), enemyClips),
                "original_enemy_rig_skin_and_combat_clips_" + enemyId);
        }
        foreach (BossDefinition bossDefinition in GameCatalog.Bosses)
        {
            Check(await TestOriginalRiggedActorSceneAsync(
                World.ActorSceneCatalog.BossScenePath(bossDefinition.Id), bossClips),
                "original_boss_rig_skin_and_signature_clips_" + bossDefinition.Id.Replace('.', '_'));
        }
        foreach (string npcId in GameCatalog.NpcById.Keys.OrderBy(value => value, StringComparer.Ordinal))
        {
            Check(await TestOriginalRiggedActorSceneAsync(
                World.ActorSceneCatalog.NpcScenePath(npcId), npcClips),
                "original_npc_rig_skin_and_dialogue_clips_" + npcId.Replace('.', '_'));
        }
        Check(GameCatalog.NpcById.Keys.All(World.NpcDialogueController.HasOriginalNpcPortrait),
            "every_dialogue_character_has_an_original_rigged_3d_portrait_scene");

        Check(Math.Abs(Actors.PlayerCharacter.GetCameraImpactScale(true) - .42f) < .001f &&
            Math.Abs(Actors.PlayerCharacter.GetCameraImpactScale(false) - 1f) < .001f,
            "camera_impact_respects_reduced_camera_shake_accessibility_setting");

        var damageTestParent = new Node3D { Name = "DamageContractTestParent" };
        var damageTestSource = new Node3D { Name = "DamageContractTestSource" };
        var damageTestEnemy = new Actors.EnemyCharacter
        {
            Name = "DamageContractTestEnemy",
            Position = new Vector3(2, 0, 0)
        };
        AddChild(damageTestParent);
        damageTestParent.AddChild(damageTestSource);
        damageTestParent.AddChild(damageTestEnemy);
        damageTestEnemy.Configure("riftling");
        float healthBeforeDamageContract = damageTestEnemy.Health;
        damageTestEnemy.ReceiveDamage(new DamageInfo(
            5f, damageTestEnemy.GlobalPosition, Vector3.Right, damageTestSource, isCritical: true));
        Check(damageTestEnemy.Health < healthBeforeDamageContract &&
            damageTestEnemy.IsAlive,
            "damage_info_routes_through_enemy_receiver_and_preserves_liveness");
        Label3D? criticalDamageNumber = GetTree().CurrentScene?
            .FindChild("CriticalDamageNumber", recursive: true, owned: false) as Label3D;
        Check(criticalDamageNumber is not null &&
            criticalDamageNumber.Billboard == BaseMaterial3D.BillboardModeEnum.Enabled &&
            criticalDamageNumber.FontSize >= 40 &&
            criticalDamageNumber.NoDepthTest,
            "critical_hits_create_high_visibility_billboard_damage_feedback");
        if (criticalDamageNumber is not null && GodotObject.IsInstanceValid(criticalDamageNumber))
            criticalDamageNumber.QueueFree();

        // This single live damage-contract enemy also loads a production FBX rig.
        ReleaseImportedActorResources(damageTestParent);
        QueueNodeTreeFree(damageTestParent);
        await ToSignal(GetTree(), SceneTree.SignalName.ProcessFrame);
        await ToSignal(GetTree(), SceneTree.SignalName.ProcessFrame);

        Check(GameCatalog.Regions.Count == 5, "five_world_regions");
        Check(GameCatalog.Weapons.Count == 7, "six_weapon_types_plus_training_weapon");
        Check(GameCatalog.Weapons.Values.Select(w => w.Style).Distinct().Count() == 6,
            "six_distinct_weapon_styles");
        Check(GameCatalog.Forms.Count == 4, "four_transformations");
        Check(GameCatalog.Forms.Values.All(form =>
            Math.Abs(form.Cooldown - 8f) < .001f &&
            !string.IsNullOrWhiteSpace(form.UniqueAbilityId) &&
            GameCatalog.Abilities.ContainsKey(form.UniqueAbilityId)),
            "all_four_transformations_preserve_original_cooldown_and_signature_ability");
        Check(GameCatalog.Forms["rift_awakening"].UniqueAbilityId == "rift_blast" &&
            GameCatalog.Forms["wildheart_ascension"].UniqueAbilityId == "earthbreaker" &&
            GameCatalog.Forms["astral_ascendant"].UniqueAbilityId == "nova_burst" &&
            GameCatalog.Forms["rift_sovereign"].UniqueAbilityId == "void_impact",
            "each_transformation_references_its_original_signature_technique");
        Check(GameCatalog.Forms["rift_awakening"].AuraColor.IsEqualApprox(new Color(.05f,.90f,.78f)) &&
            GameCatalog.Forms["wildheart_ascension"].AuraColor.IsEqualApprox(new Color(.88f,.32f,.08f)) &&
            GameCatalog.Forms["astral_ascendant"].AuraColor.IsEqualApprox(new Color(.28f,.48f,1f)) &&
            GameCatalog.Forms["rift_sovereign"].AuraColor.IsEqualApprox(new Color(.86f,.12f,.94f)),
            "four_transformation_original_aura_colors_are_preserved");
        Check(GameCatalog.Forms["wildheart_ascension"].UnlockBossId == "boss.verdant_guardian" &&
            GameCatalog.Forms["astral_ascendant"].UnlockBossId == "boss.frost_warden" &&
            GameCatalog.Forms["rift_sovereign"].UnlockBossId == "boss.mire_oracle",
            "boss_milestone_unlock_requirements_match_unity");
        Check(GameCatalog.Abilities.Count == 8, "eight_energy_techniques");
        Check(Math.Abs(AbilityTuning.DashInvulnerabilitySeconds - .18f) < .001f &&
            Math.Abs(AbilityTuning.GodotDashTravelSeconds - .18f) < .001f,
            "shadow_flash_preserves_original_dash_invulnerability_window");
        Check(Math.Abs(AbilityTuning.CalculateDamageMultiplier(1.3f, 1.2f) - 1.56f) < .001f,
            "ability_damage_scales_by_transformation_and_progression");
        Check(AbilityTuning.PassesForwardArc(new Vector3(0, 0, -1), new Vector3(0, 0, -1)) &&
            AbilityTuning.PassesForwardArc(new Vector3(0, 0, 1), new Vector3(0, 0, -1)) == false,
            "forward_blast_uses_original_forward_arc_boundary");
        Check(Math.Abs(GameCatalog.Abilities["shadow_flash"].DashDistance - 6.2f) < .001f &&
            Math.Abs(GameCatalog.Abilities["astral_edge"].DamageMultiplier - 1.65f) < .001f &&
            Math.Abs(GameCatalog.Abilities["astral_edge"].Duration - 9f) < .001f &&
            GameCatalog.Abilities["celestial_spear"].PierceCount == 4 &&
            Math.Abs(GameCatalog.Abilities["void_impact"].Delay - 1.1f) < .001f,
            "eight_original_technique_data_retains_unique_dash_buff_pierce_and_delay");
        Check(GameCatalog.Enemies.Count == 10, "ten_enemy_archetypes");

        var fastProfile = new Actors.EnemyCharacter();
        fastProfile.Configure("wraith");
        Check(Math.Abs(fastProfile.MoveSpeed - 4.7f) < .001f &&
            Math.Abs(fastProfile.AttackRange - 1.45f) < .001f &&
            Math.Abs(fastProfile.AttackDamage - 7f) < .001f &&
            Math.Abs(fastProfile.AttackCooldownDuration - .78f) < .001f,
            "fast_attacker_original_profile");
        var heavyProfile = new Actors.EnemyCharacter();
        heavyProfile.Configure("brute");
        Check(heavyProfile.UsesHeavyTelegraph &&
            Math.Abs(heavyProfile.MoveSpeed - 1.85f) < .001f &&
            Math.Abs(heavyProfile.AttackTelegraphSeconds - .78f) < .001f,
            "heavy_enemy_original_telegraph_profile");
        var rangedProfile = new Actors.EnemyCharacter();
        rangedProfile.Configure("ranger");
        Check(rangedProfile.IsRanged &&
            Math.Abs(rangedProfile.PreferredRangedDistance - 6.8f) < .001f &&
            Math.Abs(rangedProfile.ProjectileSpeed - 15f) < .001f &&
            Math.Abs(rangedProfile.ProjectileGravity - .45f) < .001f,
            "ranged_enemy_retreat_spacing_and_projectile_profile");
        var flyingProfile = new Actors.EnemyCharacter();
        flyingProfile.Configure("skyrake");
        Check(flyingProfile.IsFlying && Math.Abs(flyingProfile.MoveSpeed - 3.5f) < .001f,
            "flying_enemy_original_archetype_profile");
        var magicProfile = new Actors.EnemyCharacter();
        magicProfile.Configure("arcanist");
        Check(magicProfile.IsRanged &&
            Math.Abs(magicProfile.PreferredRangedDistance - 8f) < .001f &&
            Math.Abs(magicProfile.ProjectileGravity) < .001f,
            "magical_enemy_original_projectile_profile");
        var ambushProfile = new Actors.EnemyCharacter();
        ambushProfile.Configure("stalker");
        Check(ambushProfile.IsAmbushArchetype &&
            Math.Abs(ambushProfile.AggroRange - 4.8f) < .001f,
            "ambush_enemy_original_trigger_range");
        var roamingProfile = new Actors.EnemyCharacter();
        roamingProfile.Configure("lurker");
        Check(roamingProfile.IsRoamingCreature && Math.Abs(roamingProfile.MoveSpeed - 2.35f) < .001f,
            "roaming_creature_original_profile");
        var eliteProfile = new Actors.EnemyCharacter();
        eliteProfile.Configure("elite_guard");
        Check(eliteProfile.UsesHeavyTelegraph &&
            Math.Abs(eliteProfile.MaxHealth - GameCatalog.Enemies["elite_guard"].Health * 1.65f) < .01f &&
            eliteProfile.XpReward == 55,
            "elite_enemy_original_health_xp_and_telegraph_profile");
        Check(fastProfile.XpReward == 20 && fastProfile.CurrencyReward == 0,
            "standard_enemy_reward_does_not_invent_currency_from_unity_source");
        var corruptedProfile = new Actors.EnemyCharacter();
        corruptedProfile.Configure("rift_hunter");
        Check(corruptedProfile.IsCorrupted &&
            Math.Abs(corruptedProfile.MaxHealth - GameCatalog.Enemies["rift_hunter"].Health * 1.18f) < .01f &&
            Math.Abs(corruptedProfile.CorruptedRegenerationPerSecond - 2.6f) < .001f,
            "rift_corrupted_enemy_regeneration_profile");
        fastProfile.Free(); heavyProfile.Free(); rangedProfile.Free(); flyingProfile.Free();
        magicProfile.Free(); ambushProfile.Free(); roamingProfile.Free(); eliteProfile.Free(); corruptedProfile.Free();
        Check(GameCatalog.Bosses.Count == 5, "five_regional_bosses");

        Check(Math.Abs(Actors.BossTuning.DamageMultiplier(0) - 1f) < .001f &&
            Math.Abs(Actors.BossTuning.DamageMultiplier(1) - 1.22f) < .001f &&
            Math.Abs(Actors.BossTuning.DamageMultiplier(2) - 1.55f) < .001f,
            "boss_damage_multipliers_match_unity_phase_progression");
        Check(Math.Abs(Actors.BossTuning.CooldownMultiplier(0) - 1f) < .001f &&
            Math.Abs(Actors.BossTuning.CooldownMultiplier(1) - .86f) < .001f &&
            Math.Abs(Actors.BossTuning.CooldownMultiplier(2) - .72f) < .001f &&
            Math.Abs(Actors.BossTuning.PhaseMovementMultiplier - 1.08f) < .001f,
            "boss_attack_cooldowns_and_phase_movement_match_unity");
        Check(GameCatalog.Bosses.All(definition =>
        {
            var boss = new Actors.BossCharacter();
            boss.Configure(definition);
            bool valid = boss.Definition?.Id == definition.Id &&
                Math.Abs(boss.MaxHealth - definition.Health) < .001f &&
                boss.BossPhaseCount == 3 && boss.CurrentPhase == 1 &&
                boss.BossId == definition.Id &&
                boss.XpReward == definition.ExperienceReward;
            boss.Free();
            return valid;
        }), "all_five_original_bosses_configure_from_preserved_definitions");
        Check(GameCatalog.Bosses.All(b => b.AttackPatterns.Count == 5 &&
            b.AttackPatterns.Select(pattern => pattern.AttackId)
                .Distinct(StringComparer.Ordinal).Count() == 5),
            "every_regional_boss_has_three_core_attacks_and_two_phase_signature_attacks");
        Check(GameCatalog.Bosses.All(definition =>
        {
            IReadOnlyList<BossAttackPatternDefinition> opening =
                Actors.BossCharacter.GetAvailableAttackPatterns(definition, 0);
            IReadOnlyList<BossAttackPatternDefinition> second =
                Actors.BossCharacter.GetAvailableAttackPatterns(definition, 1);
            IReadOnlyList<BossAttackPatternDefinition> final =
                Actors.BossCharacter.GetAvailableAttackPatterns(definition, 2);
            return opening.Count == 3 && opening.All(pattern => pattern.PhaseIndex == -1) &&
                second.Count == 4 &&
                second.Any(pattern => pattern.Style == BossAttackStyle.RiftNova && pattern.PhaseIndex == 1) &&
                second.All(pattern => pattern.Style != BossAttackStyle.RiftBarrage) &&
                final.Count == 4 &&
                final.Any(pattern => pattern.Style == BossAttackStyle.RiftBarrage && pattern.PhaseIndex == 2) &&
                final.All(pattern => pattern.Style != BossAttackStyle.RiftNova);
        }), "boss_phases_unlock_rift_nova_then_three_lane_rift_barrage_without_early_access");
        Check(GameCatalog.Bosses.All(definition =>
            definition.AttackPatterns.Where(pattern => pattern.Style == BossAttackStyle.RiftNova)
                .All(pattern => pattern.Radius >= 7f && pattern.TelegraphSeconds >= 1.2f) &&
            definition.AttackPatterns.Where(pattern => pattern.Style == BossAttackStyle.RiftBarrage)
                .All(pattern => pattern.ProjectileSpeed >= 14f && pattern.TelegraphSeconds >= 1f)),
            "boss_signature_attacks_have_readable_warning_windows_and_bounded_combat_geometry");
        Check(GameCatalog.Bosses.All(b =>
            Math.Abs(b.SecondPhaseThreshold - .68f) < .001f &&
            Math.Abs(b.FinalPhaseThreshold - .32f) < .001f),
            "original_boss_phase_thresholds");
        Check(GameCatalog.Bosses.SelectMany(b => b.AttackPatterns)
            .Select(p => p.Style).Distinct().Count() == 5,
            "boss_combat_uses_five_distinct_melee_area_projectile_nova_and_barrage_styles");
        Check(GameCatalog.SkillTrees.Count == 6, "six_skill_trees");
        Check(GameCatalog.Skills.Count == 30, "thirty_skills_across_six_full_trees");
        Check(Enum.GetValues<SkillCategory>().All(category =>
            GameCatalog.Skills.Values.Count(skill => skill.Category == category) == 5),
            "each_of_six_skill_trees_contains_five_linked_nodes");
        Check(GameCatalog.Skills.Values.All(skill =>
            skill.RequiredLevel >= 1 && skill.SkillPointCost >= 1 &&
            (string.IsNullOrEmpty(skill.PrerequisiteSkillId) ||
                GameCatalog.Skills.ContainsKey(skill.PrerequisiteSkillId))),
            "all_skill_nodes_have_valid_level_cost_and_prerequisite_links");
        Check(TestFullSkillTreeModifiers(),
            "thirty_skill_tree_nodes_apply_live_combat_defence_energy_and_mobility_effects");
        Check(GameCatalog.Npcs.Count >= 13, "original_npc_dialogue_catalogue");
        Check(GameCatalog.MapLocations.Count >= 36, "regional_map_location_catalogue");
        Check(WorldInteriorActivityCatalog.Validate(out string interiorActivityFailure),
            "all_sixteen_interior_rooms_have_unique_persistent_gameplay_activities_and_valid_item_rewards");
        Check(TestInteriorPortalSaveAndExit(),
            "sixteen_region_interiors_persist_visit_state_and_return_to_exact_exterior_position");
        Check(TestRegionTransitionBlockedInsideInterior(),
            "region_gate_cannot_detach_player_from_an_active_interior");

        WorldSnapshot worldBeforeLegacyShrineTest = WorldService.Instance.Capture();
        WorldService.Instance.RestoreLegacy(
            ["VerdantReach", "EmberScar"],
            ["loc.verdant.shrine", "loc.ember.shrine", "loc.verdant.bridge"],
            []);
        bool legacyShrinesRemainFastTravelEnabled =
            WorldService.Instance.ActivatedShrines.SetEquals(
                ["loc.verdant.shrine", "loc.ember.shrine"]) &&
            WorldService.Instance.HasFastTravelShrineInRegion("verdant_reach") &&
            WorldService.Instance.HasFastTravelShrineInRegion("ember_scar") &&
            !WorldService.Instance.ActivatedShrines.Contains("loc.verdant.bridge");
        WorldService.Instance.Restore(worldBeforeLegacyShrineTest);
        Check(legacyShrinesRemainFastTravelEnabled,
            "unity_legacy_discovered_shrines_are_backfilled_as_activated_fast_travel_without_promoting_landmarks");

        Check(Math.Abs(Actors.PlayerTargetResolver.LookupRetrySeconds - .75) < .001,
            "shared_player_target_resolver_preserves_unity_retry_interval");
        Check(TestRegionTransitionRequestsAreTransactional(),
            "fast_travel_request_keeps_the_selected_shrine_position_and_does_not_mutate_save_state");
        Check(TestRegionEntryRequestsAuthoredSpawnPoint(),
            "region_gate_requests_authored_region_spawn_without_precommitting_save_state");

        Check(TestPlayerSceneDependencies(),
            "player_scene_contains_every_required_runtime_component");
        Check(TestHeroAssetImport("res://art/characters/EOTR_Hero_RiftAwakening.fbx", "Technique_RiftBlast"),
            "blender_rift_awakening_has_original_rig_and_clips");
        Check(TestHeroAssetImport("res://art/characters/EOTR_Hero_WildheartAscension.fbx", "Finisher_Wildheart"),
            "blender_wildheart_has_original_rig_and_unique_finisher");
        Check(TestHeroAssetImport("res://art/characters/EOTR_Hero_AstralAscendant.fbx", "Technique_CelestialSpear"),
            "blender_astral_has_original_rig_and_unique_technique");
        Check(TestHeroAssetImport("res://art/characters/EOTR_Hero_RiftSovereign.fbx", "Ultimate_VoidImpact"),
            "blender_sovereign_has_original_rig_and_unique_ultimate");

        string[] combatHeroForms =
        [
            "RiftAwakening", "WildheartAscension", "AstralAscendant", "RiftSovereign"
        ];
        bool everyCombatHeroImportsAllWeaponMovesets = combatHeroForms.All(form =>
            TestHeroWeaponMovesetAssetImport(
                $"res://art/characters_combat/EOTR_Hero_{form}.fbx", form));
        Check(everyCombatHeroImportsAllWeaponMovesets,
            "all_four_original_hero_forms_import_24_animated_weapon_clips_from_additive_combat_fbx");
        Check(TestStaticModelImport("res://art/verdant_reach/EOTR_VerdantReach_Environment_LOD0.fbx"),
            "original_verdant_environment_lod0_imports");
        Check(TestStaticModelImport("res://art/verdant_reach/EOTR_VerdantReach_Environment_LOD1.fbx"),
            "original_verdant_environment_lod1_imports");
        Check(TestStaticModelImport("res://art/verdant_reach/EOTR_VerdantReach_Environment_LOD2.fbx"),
            "original_verdant_environment_lod2_imports");
        Check(TestStaticModelImport("res://art/verdant_reach/EOTR_VerdantReach_TerrainCollision.fbx"),
            "original_verdant_terrain_collision_mesh_imports");

        Check(TestGeneratedHeroScene("res://scenes/generated/characters/EOTR_Hero_RiftAwakening.tscn"),
            "generated_rift_awakening_scene_is_loadable");
        Check(TestGeneratedHeroScene("res://scenes/generated/characters/EOTR_Hero_WildheartAscension.tscn"),
            "generated_wildheart_scene_is_loadable");
        Check(TestGeneratedHeroScene("res://scenes/generated/characters/EOTR_Hero_AstralAscendant.tscn"),
            "generated_astral_scene_is_loadable");
        Check(TestGeneratedHeroScene("res://scenes/generated/characters/EOTR_Hero_RiftSovereign.tscn"),
            "generated_sovereign_scene_is_loadable");
        Check(TestGeneratedRegionArt("verdant_reach", "res://scenes/generated/regions/EOTR_VerdantReach_Art.tscn"),
            "generated_verdant_scene_contains_three_lods_and_original_collision");
        Check(await TestMobilePbrMaterialApplicationAsync(
            "verdant_reach", "res://scenes/generated/regions/EOTR_VerdantReach_Art.tscn"),
            "verdant_reach_imported_fbxs_receive_live_mobile_pbr_materials");
        Check(GameCatalog.Weapons.ContainsKey("weapon.training_sword"), "starter_training_sword_data");
        Check(GameCatalog.Armours.ContainsKey("armour.traveler"), "starter_armour_data");
        Check(GameCatalog.Items.ContainsKey("item.ancient_key"), "ancient_key_item_data");
        Check(GameState.Instance.Health == GameState.Instance.MaxHealth, "initial_health");
        Check(Math.Abs(GameState.StaminaRegenerationRate - 24f) < .001f &&
            Math.Abs(GameState.StaminaRegenerationDelay - .85f) < .001f,
            "stamina_regeneration_matches_original_unity_values");
        var dodgeDefaults = new Actors.PlayerCharacter();
        Check(Math.Abs(dodgeDefaults.DodgeSpeed - 8f) < .001f &&
            Math.Abs(dodgeDefaults.DodgeDuration - .2f) < .001f,
            "dodge_motion_matches_original_unity_timing_and_speed");
        dodgeDefaults.Free();
        Check(Math.Abs(CombatTuning.BlockStaminaPerSecond - 7f) < .001f &&
            Math.Abs(CombatTuning.PerfectParryWindowSeconds - .22f) < .001f,
            "block_and_perfect_parry_match_original_unity_timing");
        Check(Math.Abs(CombatTuning.DualBladeSecondStrikeDelaySeconds - .12f) < .001f &&
            Math.Abs(CombatTuning.DualBladeStrikeDamageMultiplier - .52f) < .001f &&
            Math.Abs(CombatTuning.GreatswordSweepRadiusMultiplier - 1.45f) < .001f &&
            Math.Abs(CombatTuning.SpearThrustReachBonus - 1.35f) < .001f &&
            Math.Abs(CombatTuning.SpearThrustRadiusMultiplier - .58f) < .001f &&
            Math.Abs(CombatTuning.EnergyPulseRadiusMultiplier - 1.65f) < .001f,
            "weapon_specific_hit_geometry_matches_original_unity");
        Check(CombatTuning.GetMaximumComboSteps("dual_blades") == 4 &&
            CombatTuning.GetMaximumComboSteps("greatsword") == 2 &&
            CombatTuning.GetMaximumComboSteps("bow") == 1 &&
            CombatTuning.GetMaximumComboSteps("spear") == 3,
            "original_weapon_combo_lengths");
        Check(Math.Abs(CombatTuning.GetLightComboMultiplier("dual_blades", 1) - .86f) < .001f &&
            Math.Abs(CombatTuning.GetLightComboMultiplier("dual_blades", 4) - 1.18f) < .001f &&
            Math.Abs(CombatTuning.GetLightComboMultiplier("greatsword", 2) - 1.45f) < .001f &&
            Math.Abs(CombatTuning.GetLightComboMultiplier("spear", 3) - 1.27f) < .001f &&
            Math.Abs(CombatTuning.GetLightComboMultiplier("energy_weapon", 3) - 1.36f) < .001f,
            "original_per_weapon_light_combo_damage_multipliers");
        Check(Math.Abs(CombatTuning.BowProjectileSpeed - 34f) < .001f &&
            Math.Abs(CombatTuning.BowProjectileGravity - 9.81f) < .001f &&
            Math.Abs(CombatTuning.BowProjectileLifetimeSeconds - 3.2f) < .001f &&
            Math.Abs(CombatTuning.BowProjectileKnockback - 1.2f) < .001f,
            "original_bow_projectile_ballistics");
        Check(GameCatalog.GetRegion("EmberScar").UnlockLevel == 3, "original_region_progression_level");

        var regionGate = new World.WorldInteractable
        {
            Name = "EmberRegionGateTest",
            Kind = World.WorldInteractable.InteractableKind.RegionGate,
            DestinationRegionId = "ember_scar"
        };
        Check(!regionGate.CanInteract(null!) &&
            regionGate.GetPrompt(null!).Contains(LocaleService.Instance.IsRtl
                ? "المستوى 3" : "level 3", StringComparison.OrdinalIgnoreCase),
            "region_gate_preserves_level_lock_prompt");
        Check(WorldService.Instance.HasOriginalEnvironment("ember_scar") &&
            !regionGate.CanInteract(null!),
            "region_gate_stays_level_locked_when_original_region_art_is_available");
        regionGate.Free();

        var authoredSpawn = new World.RegionSpawnPoint
        {
            Name = "AuthoredSpawnPointTest",
            RegionId = "verdant_reach",
            Position = new Vector3(4, 2, 5)
        };
        AddChild(authoredSpawn);
        Check(WorldService.Instance.RegionSpawnPosition("verdant_reach")
                .IsEqualApprox(new Vector3(4, 2, 5)),
            "world_region_spawn_prefers_authored_marker_over_fallback");
        authoredSpawn.Free();
        Check(SaveService.SlotCount == 3, "three_save_slots");
        Check(GameCatalog.Recipes.Count == 3, "ported_original_crafting_recipe_catalogue");
        Check(!CraftingService.Instance.CanCraft("recipe.missing", out _),
            "crafting_rejects_unknown_recipe_without_mutation");
        Check(ShopService.GetStockPrice(ShopService.ShopRole.Herbalist, "item.healing_herb") == 18,
            "ported_original_herbalist_price");
        Check(ShopService.GetStockPrice(ShopService.ShopRole.Trader, "item.frost_essence") == 26,
            "ported_original_trader_price");
        Check(Enum.IsDefined(typeof(World.WorldInteractable.InteractableKind),
            World.WorldInteractable.InteractableKind.CraftingStation) &&
            Enum.IsDefined(typeof(World.WorldInteractable.InteractableKind),
            World.WorldInteractable.InteractableKind.Shopkeeper),
            "world_integrates_crafting_and_shopkeeper_interactions");
        Check((int)World.WorldInteractable.InteractableKind.CraftingStation == 7 &&
            (int)World.WorldInteractable.InteractableKind.Shopkeeper == 8 &&
            (int)World.WorldInteractable.InteractableKind.RegionGate == 9,
            "new_region_gate_preserves_existing_interactable_enum_ids");

        var worldDefaults = new World.WorldInteractable();
        Check(worldDefaults.CurrencyReward == 18 &&
            Math.Abs(worldDefaults.HealingReward - 10f) < .001f &&
            Math.Abs(worldDefaults.EnergyReward - 15f) < .001f,
            "treasure_defaults_match_original_unity_rewards");
        Check(Math.Abs(worldDefaults.DoorSwingDegrees - 94f) < .001f &&
            Math.Abs(worldDefaults.DoorOpenDuration - 1.1f) < .001f,
            "ancient_door_defaults_match_original_unity_timing");
        Check(Math.Abs(worldDefaults.ResourceRespawnSeconds - 150f) < .001f &&
            Math.Abs(worldDefaults.CampfireHealthRestore - 45f) < .001f &&
            Math.Abs(worldDefaults.CampfireEnergyRestore - 50f) < .001f &&
            Math.Abs(worldDefaults.CampfireStaminaRestore - 50f) < .001f,
            "resource_and_campfire_defaults_match_original_unity");

        float savedHealth = GameState.Instance.Health;
        float savedEnergy = GameState.Instance.Energy;
        float savedStamina = GameState.Instance.Stamina;
        GameState.Instance.Health = 10;
        GameState.Instance.Energy = 10;
        GameState.Instance.Stamina = 10;
        worldDefaults.Kind = World.WorldInteractable.InteractableKind.Campfire;
        bool campfireUsed = worldDefaults.Interact(null!);
        Check(campfireUsed &&
            Math.Abs(GameState.Instance.Health - 55f) < .001f &&
            Math.Abs(GameState.Instance.Energy - 60f) < .001f &&
            Math.Abs(GameState.Instance.Stamina - 60f) < .001f,
            "campfire_restores_only_original_configured_amounts");
        GameState.Instance.Health = savedHealth;
        GameState.Instance.Energy = savedEnergy;
        GameState.Instance.Stamina = savedStamina;
        worldDefaults.Free();

        WorldSnapshot worldBeforeShrineTest = WorldService.Instance.Capture();
        MapLocationDefinition shrineDefinition = GameCatalog.MapLocations
            .First(location => location.Kind == MapLocationKind.Shrine);
        WorldService.Instance.ActivatedShrines.Remove(shrineDefinition.Id);
        WorldService.Instance.DiscoveredLocations.Remove(shrineDefinition.Id);
        savedHealth = GameState.Instance.Health;
        savedEnergy = GameState.Instance.Energy;
        savedStamina = GameState.Instance.Stamina;
        GameState.Instance.Health = Math.Max(1, savedHealth * .3f);
        GameState.Instance.Energy = Math.Max(1, savedEnergy * .3f);
        GameState.Instance.Stamina = Math.Max(1, savedStamina * .3f);
        bool shrineMapRequested = false;
        string shrineMapRegion = "";
        void CaptureShrineMapRequest(string regionId)
        {
            shrineMapRequested = true;
            shrineMapRegion = regionId;
        }
        WorldService.Instance.MapOpenRequested += CaptureShrineMapRequest;
        var shrineInteractable = new World.WorldInteractable
        {
            Name = "ShrineParityTest",
            Kind = World.WorldInteractable.InteractableKind.Shrine,
            Identifier = shrineDefinition.Id
        };
        string shrinePrompt = shrineInteractable.GetPrompt();
        bool shrineUsed = shrineInteractable.Interact(null!);
        Check(shrinePrompt.Contains(LocaleService.Instance.IsRtl
                ? "اكتشف المزار" : "Discover ancient shrine") &&
            shrineUsed && shrineMapRequested &&
            shrineMapRegion == shrineDefinition.RegionId &&
            WorldService.Instance.ActivatedShrines.Contains(shrineDefinition.Id) &&
            WorldService.Instance.DiscoveredLocations.Contains(shrineDefinition.Id),
            "shrine_discovers_location_and_opens_regional_map");
        Check(Math.Abs(GameState.Instance.Health - Math.Max(1, savedHealth * .3f)) < .001f &&
            Math.Abs(GameState.Instance.Energy - Math.Max(1, savedEnergy * .3f)) < .001f &&
            Math.Abs(GameState.Instance.Stamina - Math.Max(1, savedStamina * .3f)) < .001f,
            "shrine_does_not_replace_campfire_rest_behavior");
        WorldService.Instance.MapOpenRequested -= CaptureShrineMapRequest;
        shrineInteractable.Free();
        WorldService.Instance.Restore(worldBeforeShrineTest);
        GameState.Instance.Health = savedHealth;
        GameState.Instance.Energy = savedEnergy;
        GameState.Instance.Stamina = savedStamina;

        WorldSnapshot worldBeforeRegionTest = WorldService.Instance.Capture();
        bool regionDiscovered = WorldService.Instance.DiscoverRegion("frostveil");
        Check(regionDiscovered || WorldService.Instance.DiscoveredRegions.Contains("frostveil"),
            "region_discovery_trigger_marks_known_region");
        Check(!WorldService.Instance.DiscoverRegion("region.not_in_catalog"),
            "region_discovery_rejects_unknown_region_ids");
        WorldService.Instance.Restore(worldBeforeRegionTest);

        WorldObjectSnapshot persistentBeforeLeverTest = WorldPersistentState.Instance.Capture();
        const string linkedLeverId = "test_linked_bridge_mechanism";
        WorldPersistentState.Instance.MarkMechanismActivated(linkedLeverId);
        var restoredLever = new World.WorldInteractable
        {
            Name = "RestoredLinkedLeverTest",
            Kind = World.WorldInteractable.InteractableKind.Lever,
            Identifier = linkedLeverId,
            LinkedBridgePath = new NodePath("Bridge"),
            BridgeRaiseOffset = new Vector3(0, 1.45f, 0)
        };
        var linkedBridge = new Node3D { Name = "Bridge", Position = new Vector3(0, 2, 0) };
        restoredLever.AddChild(linkedBridge);
        AddChild(restoredLever);
        Check(Math.Abs(linkedBridge.Position.Y - 3.45f) < .001f,
            "saved_lever_mechanism_restores_linked_bridge_transform");
        restoredLever.Free();
        WorldPersistentState.Instance.Restore(persistentBeforeLeverTest);

        WorldObjectSnapshot persistentBeforeDoorTest = WorldPersistentState.Instance.Capture();
        const string openedDoorId = "test_opened_ancient_door";
        WorldPersistentState.Instance.MarkDoorOpened(openedDoorId);
        var restoredDoor = new World.WorldInteractable
        {
            Name = "RestoredAncientDoorTest",
            Kind = World.WorldInteractable.InteractableKind.LockedDoor,
            Identifier = openedDoorId
        };
        var solidDoorShape = new CollisionShape3D
        {
            Name = "SolidDoorCollision",
            Shape = new BoxShape3D()
        };
        var triggerArea = new Area3D { Name = "DoorDetectionTrigger" };
        var triggerShape = new CollisionShape3D
        {
            Name = "TriggerShape",
            Shape = new SphereShape3D()
        };
        triggerArea.AddChild(triggerShape);
        restoredDoor.AddChild(solidDoorShape);
        restoredDoor.AddChild(triggerArea);
        AddChild(restoredDoor);
        Check(solidDoorShape.Disabled && !triggerShape.Disabled,
            "opened_door_disables_solid_collision_but_preserves_trigger_area");
        restoredDoor.Free();
        WorldPersistentState.Instance.Restore(persistentBeforeDoorTest);

        var temporaryResource = new World.WorldInteractable
        {
            Name = "TemporaryResourceTest",
            Kind = World.WorldInteractable.InteractableKind.Resource,
            ItemId = "item.rift_shard",
            ItemQuantity = 2,
            PersistentWorldDrop = false,
            ResourceRespawnSeconds = 150f,
        };
        var resourceMesh = new MeshInstance3D { Mesh = new SphereMesh() };
        var resourceCollider = new CollisionShape3D { Shape = new SphereShape3D() };
        temporaryResource.AddChild(resourceMesh);
        temporaryResource.AddChild(resourceCollider);
        temporaryResource._Ready();
        int shardsBeforeGather = InventoryService.Instance.Count("item.rift_shard");
        bool resourceGathered = temporaryResource.Interact(null!);
        Check(resourceGathered &&
            InventoryService.Instance.Count("item.rift_shard") == shardsBeforeGather + 2 &&
            !resourceMesh.Visible && resourceCollider.Disabled,
            "temporary_resource_gather_hides_mesh_and_collision_after_reward");
        temporaryResource._Process(151);
        Check(resourceMesh.Visible && !resourceCollider.Disabled,
            "temporary_resource_respawns_after_original_delay");
        temporaryResource.Free();

        const string persistentDropId = "test_persistent_world_drop";
        var persistentResource = new World.WorldInteractable
        {
            Name = "PersistentResourceTest",
            Kind = World.WorldInteractable.InteractableKind.Resource,
            Identifier = persistentDropId,
            ItemId = "item.iron_ore",
            ItemQuantity = 1,
            PersistentWorldDrop = true
        };
        var persistentMesh = new MeshInstance3D { Mesh = new SphereMesh() };
        var persistentCollider = new CollisionShape3D { Shape = new SphereShape3D() };
        persistentResource.AddChild(persistentMesh);
        persistentResource.AddChild(persistentCollider);
        persistentResource._Ready();
        bool persistentGathered = persistentResource.Interact(null!);
        Check(persistentGathered && WorldPersistentState.Instance.IsWorldDropCollected(persistentDropId),
            "persistent_resource_drop_is_saved_to_world_state");
        persistentResource.Free();

        var restoredPersistentResource = new World.WorldInteractable
        {
            Name = "RestoredPersistentResourceTest",
            Kind = World.WorldInteractable.InteractableKind.Resource,
            Identifier = persistentDropId,
            ItemId = "item.iron_ore",
            PersistentWorldDrop = true
        };
        var restoredPersistentMesh = new MeshInstance3D { Mesh = new SphereMesh() };
        var restoredPersistentCollider = new CollisionShape3D { Shape = new SphereShape3D() };
        restoredPersistentResource.AddChild(restoredPersistentMesh);
        restoredPersistentResource.AddChild(restoredPersistentCollider);
        restoredPersistentResource._Ready();
        Check(!restoredPersistentMesh.Visible && restoredPersistentCollider.Disabled,
            "persistent_world_drop_stays_collected_after_scene_reload");
        restoredPersistentResource.Free();

        var destructible = new World.WorldDestructible
        {
            Name = "PersistentDestructibleTest",
            PersistentId = "test_destructible_world_object",
            MaximumHealth = 10,
            LootItemId = "item.iron_ore",
            LootNameArabic = "خام الحديد",
            LootNameEnglish = "Iron Ore",
            LootQuantity = 2
        };
        var destructibleVisual = new MeshInstance3D { Mesh = new BoxMesh() };
        var destructibleCollision = new CollisionShape3D { Shape = new BoxShape3D() };
        destructible.AddChild(destructibleVisual);
        destructible.AddChild(destructibleCollision);
        AddChild(destructible);
        bool destroyed = destructible.ApplyDamage(10);
        string generatedDropId = "test_destructible_world_object.drop";
        World.WorldInteractable? generatedDrop = GetTree().GetNodesInGroup("interactables")
            .OfType<World.WorldInteractable>()
            .FirstOrDefault(node => node.Identifier == generatedDropId);
        Check(destroyed && destructible.IsBroken &&
            WorldPersistentState.Instance.IsObjectDestroyed(destructible.PersistentId) &&
            !destructibleVisual.Visible && destructibleCollision.Disabled,
            "destructible_object_breaks_and_persists_original_state");
        Check(generatedDrop is not null &&
            generatedDrop.Kind == World.WorldInteractable.InteractableKind.Resource &&
            generatedDrop.ItemId == "item.iron_ore" && generatedDrop.ItemQuantity == 2,
            "destructible_spawns_original_style_interactive_loot_drop");
        int oreBeforePickup = InventoryService.Instance.Count("item.iron_ore");
        bool lootCollected = generatedDrop?.Interact(null!) == true;
        Check(lootCollected &&
            InventoryService.Instance.Count("item.iron_ore") == oreBeforePickup + 2 &&
            WorldPersistentState.Instance.IsWorldDropCollected(generatedDropId),
            "destructible_loot_is_granted_only_when_collected");

        if (generatedDrop is not null && GodotObject.IsInstanceValid(generatedDrop))
            generatedDrop.Free();
        destructible.Free();
        var restoredDestructible = new World.WorldDestructible
        {
            Name = "RestoredDestructibleTest",
            PersistentId = "test_destructible_world_object",
            LootItemId = "item.iron_ore",
            LootQuantity = 2
        };
        AddChild(restoredDestructible);
        bool duplicateDropCreated = GetTree().GetNodesInGroup("interactables")
            .OfType<World.WorldInteractable>()
            .Any(node => node.Identifier == generatedDropId);
        Check(restoredDestructible.IsBroken && !duplicateDropCreated,
            "destroyed_object_does_not_duplicate_collected_drop_after_reload");
        restoredDestructible.Free();

        var slowTestPlayer = new Actors.PlayerCharacter();
        slowTestPlayer.ApplyEnvironmentalSlow("test_hazard_a", .65f);
        slowTestPlayer.ApplyEnvironmentalSlow("test_hazard_b", .40f);
        Check(Math.Abs(slowTestPlayer.EnvironmentalSpeedMultiplier - .40f) < .001f,
            "environmental_slow_effects_stack_using_strongest_slow");
        slowTestPlayer.ClearEnvironmentalSlow("test_hazard_b");
        Check(Math.Abs(slowTestPlayer.EnvironmentalSpeedMultiplier - .65f) < .001f,
            "environmental_slow_restores_remaining_effect_after_exit");
        slowTestPlayer.ClearEnvironmentalSlow("test_hazard_a");
        Check(Math.Abs(slowTestPlayer.EnvironmentalSpeedMultiplier - 1f) < .001f,
            "environmental_slow_returns_to_normal_after_all_exits");
        slowTestPlayer.Free();
        var hazardDefaults = new World.EnvironmentalHazard();
        Check(Math.Abs(hazardDefaults.TickInterval - .75f) < .001f,
            "environmental_hazard_tick_matches_original_unity_interval");
        hazardDefaults.Free();
        Check(TestPoolReuse(), "runtime_pool_reuses_scene_and_renews_lease");
        Check(GameState.Instance.Language is "ar" or "en", "supported_saved_language");

        int shardsBeforeInventoryTransaction = InventoryService.Instance.Count("item.rift_shard");
        Check(InventoryService.Instance.AddItem("item.rift_shard", 3), "inventory_add");
        Check(InventoryService.Instance.RemoveItem("item.rift_shard", 2), "inventory_remove");
        Check(InventoryService.Instance.Count("item.rift_shard") == shardsBeforeInventoryTransaction + 1,
            "inventory_count_after_transaction");
        Check(!CraftingService.Instance.TryCraft("recipe.greater_healing"),
            "craft_is_blocked_outside_an_open_station");
        Check(!CraftingService.Instance.CanCraft("recipe.greater_healing", out _),
            "craft_requires_recipe_ingredients_and_currency");

        GameState.Instance.Currency = 1000;
        int herbsBeforeCraft = InventoryService.Instance.Count("item.healing_herb");
        int shardsBeforeCraft = InventoryService.Instance.Count("item.rift_shard");
        int outputBeforeCraft = InventoryService.Instance.Count("item.greater_healing_herb");
        Check(InventoryService.Instance.AddItem("item.healing_herb", 2), "craft_seed_primary_ingredient");
        int shardIngredientCount = GameCatalog.Recipes["recipe.greater_healing"].Ingredients
            .Where(i => GameCatalog.NormalizeItemId(i.ItemId) == "item.rift_shard")
            .Sum(i => i.Quantity);
        Check(InventoryService.Instance.AddItem("item.rift_shard", shardIngredientCount),
            "craft_seed_secondary_ingredient");
        bool stationOpened = CraftingService.Instance.OpenStation();
        Check(stationOpened && GetTree().Paused, "crafting_station_opens_and_pauses_gameplay");
        bool crafted = stationOpened && CraftingService.Instance.TryCraft("recipe.greater_healing");
        Check(crafted, "crafting_station_completes_original_recipe");
        Check(InventoryService.Instance.Count("item.healing_herb") == herbsBeforeCraft &&
            InventoryService.Instance.Count("item.rift_shard") == shardsBeforeCraft,
            "crafting_consumes_only_recipe_ingredients");
        Check(InventoryService.Instance.Count("item.greater_healing_herb") == outputBeforeCraft + 1 &&
            GameState.Instance.Currency == 988,
            "crafting_commits_output_and_original_currency_cost");
        CraftingService.Instance.CloseStation();
        Check(!GetTree().Paused && !CraftingService.Instance.IsOpen,
            "crafting_close_restores_gameplay_pause_state");

        bool herbalistOpened = ShopService.Instance.OpenShop(
            ShopService.ShopRole.Herbalist, "Alen");
        int herbBeforePurchase = InventoryService.Instance.Count("item.healing_herb");
        bool herbPurchased = herbalistOpened &&
            ShopService.Instance.TryPurchaseStockItem("item.healing_herb", 18);
        Check(herbalistOpened && herbPurchased, "herbalist_shop_purchase_succeeds");
        Check(InventoryService.Instance.Count("item.healing_herb") == herbBeforePurchase + 1 &&
            GameState.Instance.Currency == 970,
            "herbalist_shop_commits_item_and_original_price");
        ShopService.Instance.CloseShop();
        Check(!GetTree().Paused && !ShopService.Instance.IsOpen,
            "shop_close_restores_gameplay_pause_state");

        GameState.Instance.Currency = 1000;
        bool blacksmithOpened = ShopService.Instance.OpenShop(
            ShopService.ShopRole.Blacksmith, "Blacksmith");
        bool weaponUnlocked = blacksmithOpened &&
            ShopService.Instance.TryPurchaseOrEquipWeapon("weapon.single_sword");
        bool weaponEquipped = weaponUnlocked &&
            ShopService.Instance.TryPurchaseOrEquipWeapon("weapon.single_sword");
        bool weaponUpgraded = weaponEquipped && ShopService.Instance.TryUpgradeEquippedWeapon();
        Check(weaponUnlocked && EquipmentService.Instance.IsWeaponUnlocked("weapon.single_sword"),
            "blacksmith_unlocks_purchased_weapon");
        Check(weaponEquipped && GameState.Instance.EquippedWeapon == "weapon.single_sword",
            "blacksmith_equips_unlocked_weapon");
        Check(weaponUpgraded && EquipmentService.Instance.WeaponUpgrades.GetValueOrDefault("weapon.single_sword") == 1,
            "blacksmith_applies_weapon_upgrade");
        ShopService.Instance.CloseShop();

        Check(QuestService.Instance.Accept("quest.first_echoes"), "quest_accept");
        Check(QuestService.Instance.AddProgressBySignal("combat.enemy_defeated") == 1,
            "quest_first_objective_signal");
        Check(QuestService.Instance.AddProgressBySignal("combat.enemy_defeated") == 1,
            "quest_first_objective_second_kill");
        Check(QuestService.Instance.AddProgressBySignal("world.treasure_opened") == 1,
            "quest_second_objective_signal");
        Check(QuestService.Instance.ActiveQuests["quest.first_echoes"].Completed,
            "multi_objective_completion_state");
        Check(QuestService.Instance.ClaimReward("quest.first_echoes"), "quest_reward_once");
        Check(QuestService.Instance.CompletedQuests.Contains("quest.first_echoes"),
            "completed_quest_persisted");
        Check(!QuestService.Instance.Accept("quest.first_echoes"), "completed_quest_cannot_repeat");

        var regionalSideQuests = new (string NpcId, string QuestId, string[] Signals)[]
        {
            ("npc.verdant.alen", "quest.verdant.roots_that_remember",
                ["world.resource_gathered.item.healing_herb", "world.location_discovered.loc.verdant.rootbound_cavern"]),
            ("npc.ember.baran", "quest.ember.ashen_pottery",
                ["world.location_discovered.loc.ember.obsidian_mine", "world.resource_gathered.region.ember.item.ember_core"]),
            ("npc.frost.helia", "quest.frost.windward_records",
                ["world.location_discovered.loc.frost.windward_observatory", "world.location_discovered.loc.frost.blueglass_cavern"]),
            ("npc.mire.sada", "quest.mire.last_lantern",
                ["world.campfire_used", "world.location_discovered.loc.mire.sunken_ferry"]),
            ("npc.citadel.orin", "quest.citadel.names_in_ash",
                ["world.location_discovered.loc.citadel.ashen_archive", "world.mechanism_activated",
                 "world.dungeon.completed.dungeon.citadel.ashen_archive"])
        };

        bool sideQuestDataIsComplete = regionalSideQuests.All(entry =>
            GameCatalog.NpcById.TryGetValue(entry.NpcId, out NpcDefinition? npc) &&
            npc.QuestId == entry.QuestId &&
            GameCatalog.Quests.TryGetValue(entry.QuestId, out QuestDefinition? quest) &&
            quest.Objectives.Count == entry.Signals.Length &&
            quest.Objectives.Select(objective => objective.SignalId)
                .SequenceEqual(entry.Signals) &&
            quest.ExperienceReward > 0 && quest.CurrencyReward > 0);
        Check(GameCatalog.Quests.Count == 26 + NarrativeChoiceCatalog.Choices.Count * 2 && sideQuestDataIsComplete,
            "five_bilingual_regional_side_quests_are_bound_to_real_npcs_and_world_signals");

        bool alenCavernWasDiscoveredEarly =
            WorldService.Instance.DiscoverLocation("loc.verdant.rootbound_cavern");
        bool alenQuestAccepted = QuestService.Instance.Accept("quest.verdant.roots_that_remember");
        bool priorDiscoveryWasReconciled =
            QuestService.Instance.ActiveQuests.TryGetValue(
                "quest.verdant.roots_that_remember", out QuestProgress? alenInitialProgress) &&
            alenInitialProgress.ObjectiveProgress.GetValueOrDefault("alen.find_cavern") == 1;
        int herbsGathered = QuestService.Instance.AddProgressBySignal(
            "world.resource_gathered.item.healing_herb", 2);
        int cavernDiscovered = QuestService.Instance.AddProgressBySignal(
            "world.location_discovered.loc.verdant.rootbound_cavern");
        bool alenQuestReady = QuestService.Instance.ActiveQuests.TryGetValue(
            "quest.verdant.roots_that_remember", out QuestProgress? alenProgress) &&
            alenProgress.Completed;
        bool alenQuestRewardClaimed = QuestService.Instance.ClaimReward(
            "quest.verdant.roots_that_remember");
        Check(alenCavernWasDiscoveredEarly && alenQuestAccepted && priorDiscoveryWasReconciled &&
            herbsGathered == 1 && cavernDiscovered == 0 &&
            alenQuestReady && alenQuestRewardClaimed &&
            QuestService.Instance.CompletedQuests.Contains("quest.verdant.roots_that_remember"),
            "regional_side_quest_progresses_from_real_resource_and_discovery_signals_and_claims_reward");

        bool CompleteRegionalQuest(string questId, params Action[] worldEvents)
        {
            if (!QuestService.Instance.Accept(questId)) return false;
            foreach (Action worldEvent in worldEvents)
                worldEvent();
            bool completed = QuestService.Instance.ActiveQuests.TryGetValue(
                questId, out QuestProgress? progress) && progress.Completed;
            return completed && QuestService.Instance.ClaimReward(questId) &&
                QuestService.Instance.CompletedQuests.Contains(questId);
        }

        string previousRegionForQuestTests = GameState.Instance.CurrentRegion;
        GameState.Instance.CurrentRegion = "ember_scar";
        WorldService.Instance.RecordResourceGathered("item.ember_core", 2);
        bool baranQuestCompleted = CompleteRegionalQuest("quest.ember.ashen_pottery",
            () => WorldService.Instance.DiscoverLocation("loc.ember.obsidian_mine"));

        GameState.Instance.CurrentRegion = "frostveil";
        WorldService.Instance.DiscoverLocation("loc.frost.windward_observatory");
        bool heliaQuestCompleted = CompleteRegionalQuest("quest.frost.windward_records",
            () => WorldService.Instance.DiscoverLocation("loc.frost.blueglass_cavern"));

        GameState.Instance.CurrentRegion = "drowned_mire";
        QuestService.Instance.AddProgressBySignal("world.campfire_used");
        bool sadaQuestCompleted = CompleteRegionalQuest("quest.mire.last_lantern",
            () => WorldService.Instance.DiscoverLocation("loc.mire.sunken_ferry"));

        GameState.Instance.CurrentRegion = "hollow_citadel";
        WorldService.Instance.RecordMechanismActivated();
        bool orinQuestCompleted = CompleteRegionalQuest("quest.citadel.names_in_ash",
            () => WorldService.Instance.DiscoverLocation("loc.citadel.ashen_archive"),
            () => QuestService.Instance.AddProgressBySignal(
                "world.dungeon.completed.dungeon.citadel.ashen_archive"));
        GameState.Instance.CurrentRegion = previousRegionForQuestTests;

        Check(baranQuestCompleted && heliaQuestCompleted && sadaQuestCompleted &&
            orinQuestCompleted && GameCatalog.Quests.Count == 26 + NarrativeChoiceCatalog.Choices.Count * 2,
            "all_five_regional_side_quests_complete_from_their_actual_world_events_and_claim_rewards");

        var signalHistorySnapshot = QuestService.Instance.Capture();
        int savedCampfireSignals = signalHistorySnapshot.SignalHistory?
            .GetValueOrDefault("world.campfire_used") ?? 0;
        QuestService.Instance.SignalHistory.Clear();
        QuestService.Instance.Restore(signalHistorySnapshot);
        Check(savedCampfireSignals > 0 &&
            QuestService.Instance.SignalHistory.GetValueOrDefault("world.campfire_used") == savedCampfireSignals,
            "pre_quest_world_signal_history_survives_quest_snapshot_save_restore");

        Check(EquipmentService.Instance.IsWeaponUnlocked("weapon.training_sword"),
            "starter_weapon_unlocked");
        Check(EquipmentService.Instance.IsArmourUnlocked("armour.traveler"),
            "starter_armour_unlocked");
        Check(EquipmentService.Instance.DamageTakenMultiplier < 1f,
            "armour_damage_reduction_is_applied");
        Check(GameCatalog.NormalizeRegionId("EmberScar") == "ember_scar",
            "unity_region_id_migration");
        Check(GameCatalog.NormalizeWeaponId("training_sword") == "weapon.training_sword",
            "legacy_weapon_id_migration");
        Check(GameCatalog.NormalizeQuestId("first_echoes") == "quest.first_echoes",
            "legacy_quest_id_migration");

        Vector3 originalPosition = GameState.Instance.PlayerPosition;
        GameState.Instance.PlayerPosition = new Vector3(12, 2, -8);
        PlayerSnapshot snapshot = GameState.Instance.Capture();
        GameState.Instance.PlayerPosition = originalPosition;
        GameState.Instance.Restore(snapshot);
        Check(GameState.Instance.PlayerPosition.IsEqualApprox(new Vector3(12, 2, -8)),
            "player_position_save_roundtrip");
        GameState.Instance.PlayerPosition = originalPosition;

        Check(WorldPersistentState.Instance.MarkCacheOpened("test_cache"),
            "world_cache_persistent_flag");
        Check(WorldPersistentState.Instance.IsCacheOpened("test_cache"),
            "world_cache_state_query");
        Check(WorldService.Instance.HasOriginalEnvironment("verdant_reach") &&
            WorldService.Instance.HasOriginalEnvironment("ember_scar") &&
            WorldService.Instance.HasOriginalEnvironment("frostveil") &&
            WorldService.Instance.HasOriginalEnvironment("drowned_mire") &&
            WorldService.Instance.HasOriginalEnvironment("hollow_citadel"),
            "all_five_regions_have_original_blender_assets_and_derived_godot_scenes");

        int worldSignalHistoryBeforeDiskSave =
            QuestService.Instance.SignalHistory.GetValueOrDefault("world.campfire_used");
        bool saved = SaveService.Instance.SaveSlot(2);
        Check(saved, "disk_save_slot_2");
        Check(SaveService.Instance.HasSlot(2), "save_slot_integrity");
        Check(SaveService.Instance.LoadSlot(2), "disk_save_load_slot_2");
        Check(worldSignalHistoryBeforeDiskSave > 0 &&
            QuestService.Instance.SignalHistory.GetValueOrDefault("world.campfire_used") ==
                worldSignalHistoryBeforeDiskSave,
            "disk_save_roundtrip_preserves_world_signals_completed_before_quest_acceptance");
        Check(TestUnityLegacySaveV8Migration(),
            "unity_schema_v8_real_save_file_migrates_all_progression_inventory_quest_world_and_mobile_settings_without_losing_source");

        GD.Print($"GODOT_TESTS_PASSED={_passed} GODOT_TESTS_FAILED={_failed}");

        // Flush queued nodes, physics shapes and renderer instances before the
        // headless test process exits. Short-lived presentation used by an assertion
        // is freed explicitly immediately after that assertion.
        GetTree().CreateTimer(.50).Timeout += () =>
            GetTree().Quit(_failed == 0 ? 0 : 1);
    }

    private bool TestUnityLegacySaveV8Migration()
    {
        const int slot = 3;
        const string fixtureResourcePath = "res://tests/fixtures/unity_save_schema_v8_full.json";
        Godot.FileAccess? fixture = Godot.FileAccess.Open(
            fixtureResourcePath, Godot.FileAccess.ModeFlags.Read);
        if (fixture is null)
        {
            GD.PushError("Unity schema-v8 fixture is missing: " + fixtureResourcePath);
            return false;
        }

        string fixtureJson = fixture.GetAsText();
        fixture.Close();
        string userData = OS.GetUserDataDir();
        string saveDirectory = Path.Combine(userData, "saves");
        string legacyPath = Path.Combine(userData, "echoes-save-slot-" + slot + ".json");
        string[] temporaryPaths =
        [
            legacyPath,
            legacyPath + ".bak",
            Path.Combine(saveDirectory, "slot_" + slot + ".json"),
            Path.Combine(saveDirectory, "slot_" + slot + ".json.bak"),
            Path.Combine(saveDirectory, "slot_" + slot + ".json.tmp")
        ];

        var originalFiles = new Dictionary<string, byte[]>(StringComparer.Ordinal);
        foreach (string path in temporaryPaths)
            if (File.Exists(path))
                originalFiles[path] = File.ReadAllBytes(path);

        PlayerSnapshot originalPlayer = GameState.Instance.Capture();
        ProgressionSnapshot originalProgression = ProgressionService.Instance.Capture();
        EquipmentSnapshot originalEquipment = EquipmentService.Instance.Capture();
        InventorySnapshot originalInventory = InventoryService.Instance.Capture();
        QuestSnapshot originalQuests = QuestService.Instance.Capture();
        WorldSnapshot originalWorld = WorldService.Instance.Capture();
        WorldObjectSnapshot originalWorldObjects = WorldPersistentState.Instance.Capture();

        try
        {
            foreach (string path in temporaryPaths)
                if (File.Exists(path))
                    File.Delete(path);

            Directory.CreateDirectory(userData);
            Directory.CreateDirectory(saveDirectory);
            File.WriteAllText(legacyPath, fixtureJson);

            bool imported = SaveService.Instance.LoadSlot(slot);
            bool sourceRetained = File.Exists(legacyPath);
            string migratedSlotPath = Path.Combine(saveDirectory, "slot_" + slot + ".json");
            bool migratedEnvelopeExists = SaveService.Instance.HasSlot(slot) &&
                File.Exists(migratedSlotPath);

            GameState state = GameState.Instance;
            bool mappedPlayerAndSettings =
                state.CurrentRegion == "ember_scar" &&
                state.PlayerPosition.IsEqualApprox(new Vector3(-14.5f, 2.75f, 19.25f)) &&
                state.PlayerRotation.IsEqualApprox(new Quaternion(0, .7071068f, 0, .7071068f).Normalized()) &&
                state.Level == 17 && state.Experience == 12345 &&
                state.Currency == 4321 &&
                state.Vitality == 5 && state.Strength == 6 &&
                state.Agility == 7 && state.Spirit == 8 &&
                Math.Abs(state.Health - 144f) < .01f &&
                Math.Abs(state.Energy - 86f) < .01f &&
                Math.Abs(state.Stamina - 73f) < .01f &&
                state.QualityPreset == "high" && state.TargetFrameRate == 60 &&
                Math.Abs(state.CameraSensitivity - .12f) < .001f &&
                Math.Abs(state.ControlScale - 1.2f) < .001f &&
                state.LeftHandedLayout && !state.VibrationEnabled &&
                !state.ReducedCameraShake &&
                Math.Abs(state.MusicVolume - .45f) < .001f &&
                Math.Abs(state.EffectsVolume - .65f) < .001f &&
                Math.Abs(state.AmbienceVolume - .35f) < .001f &&
                Math.Abs(state.RenderScale - .82f) < .001f &&
                state.TextureMipmapLimit == 2 && state.ShadowQuality == 2 &&
                Math.Abs(state.ShadowDistance - 50f) < .001f &&
                Math.Abs(state.LodDetailScale - 1.25f) < .001f &&
                state.SoftParticles;

            bool mappedInventoryAndEquipment =
                state.EquippedWeapon == "weapon.greatsword" &&
                state.EquippedArmour == "armour.emberplate" &&
                EquipmentService.Instance.IsWeaponUnlocked("weapon.greatsword") &&
                EquipmentService.Instance.IsArmourUnlocked("armour.emberplate") &&
                EquipmentService.Instance.WeaponUpgrades.GetValueOrDefault("weapon.greatsword") == 2 &&
                EquipmentService.Instance.ArmourUpgrades.GetValueOrDefault("armour.emberplate") == 1 &&
                InventoryService.Instance.Count("item.ember_core") == 3 &&
                InventoryService.Instance.Count("item.rift_shard") == 7;

            bool mappedProgressAndWorld =
                ProgressionService.Instance.SkillPoints == 6 &&
                ProgressionService.Instance.UnlockedSkills.Contains("skill.physical.power_strike") &&
                ProgressionService.Instance.UnlockedSkills.Contains("skill.weapon.discipline") &&
                state.UnlockedForms.Contains("wildheart_ascension") &&
                QuestService.Instance.CompletedQuests.Contains("quest.first_echoes") &&
                QuestService.Instance.ActiveQuests.TryGetValue("quest.rift_hunt", out QuestProgress? hunt) &&
                hunt.ObjectiveProgress.GetValueOrDefault("rift_hunt.defeat_stalkers") == 1 &&
                WorldService.Instance.CompletedBosses.Contains("boss.verdant_guardian") &&
                WorldService.Instance.DiscoveredRegions.Contains("ember_scar") &&
                WorldService.Instance.ActivatedShrines.Contains("loc.verdant.shrine") &&
                WorldService.Instance.ActivatedShrines.Contains("loc.ember.shrine") &&
                WorldService.Instance.HasFastTravelShrineInRegion("ember_scar") &&
                WorldPersistentState.Instance.IsCacheOpened("verdant.cache.fixture") &&
                WorldPersistentState.Instance.IsDoorOpened("verdant.door.fixture") &&
                WorldPersistentState.Instance.IsMechanismActivated("verdant.bridge.lever.fixture") &&
                WorldPersistentState.Instance.IsObjectDestroyed("verdant.barrel.fixture") &&
                WorldPersistentState.Instance.IsWorldDropCollected("verdant.drop.fixture");

            bool modernEnvelopeReloads = migratedEnvelopeExists &&
                SaveService.Instance.LoadSlot(slot) &&
                GameState.Instance.CurrentRegion == "ember_scar" &&
                InventoryService.Instance.Count("item.ember_core") == 3 &&
                WorldService.Instance.HasFastTravelShrineInRegion("ember_scar");

            return imported && sourceRetained && migratedEnvelopeExists &&
                mappedPlayerAndSettings && mappedInventoryAndEquipment &&
                mappedProgressAndWorld && modernEnvelopeReloads;
        }
        catch (Exception exception)
        {
            GD.PushError("Unity schema-v8 migration fixture failed: " + exception);
            return false;
        }
        finally
        {
            // Restore runtime services before restoring any user files touched by the test.
            ProgressionService.Instance.Restore(originalProgression);
            EquipmentService.Instance.Restore(originalEquipment);
            InventoryService.Instance.Restore(originalInventory);
            QuestService.Instance.Restore(originalQuests);
            WorldService.Instance.Restore(originalWorld);
            WorldPersistentState.Instance.Restore(originalWorldObjects);
            GameState.Instance.Restore(originalPlayer);
            LocaleService.Instance.SetLanguage(GameState.Instance.Language);
            AudioManager.Instance.ApplySavedVolumes();

            foreach (string path in temporaryPaths)
                if (File.Exists(path))
                    File.Delete(path);
            foreach ((string path, byte[] bytes) in originalFiles)
            {
                Directory.CreateDirectory(Path.GetDirectoryName(path)!);
                File.WriteAllBytes(path, bytes);
            }
        }
    }

    private bool TestHeroAssetImport(string resourcePath, string uniqueClip)
    {
        PackedScene? packed = GD.Load<PackedScene>(resourcePath);
        if (packed is null)
        {
            GD.PushError("Original Blender hero FBX did not import as a PackedScene: " + resourcePath);
            return false;
        }

        Node model = packed.Instantiate();
        try
        {
            List<Skeleton3D> skeletons = FindDescendants<Skeleton3D>(model).ToList();
            List<AnimationPlayer> players = FindDescendants<AnimationPlayer>(model).ToList();
            string[] clips = players.SelectMany(player => player.GetAnimationList())
                .Select(name => CanonicalClipName(name.ToString()))
                .Distinct(StringComparer.OrdinalIgnoreCase)
                .ToArray();

            string[] requiredBaseClips =
            [
                "Idle", "Walk", "Run", "Attack_Light", "Attack_Heavy", "Dodge",
                "Transform", "Transform_End", "Block", "Parry", "HitReact",
                "Jump", "Fall", "Land", "Interact", "Cast", "Victory", "Defeat"
            ];

            bool completeLocomotionAndCombat = requiredBaseClips.All(required =>
                clips.Contains(required, StringComparer.OrdinalIgnoreCase));
            bool hasUniqueClip = clips.Contains(uniqueClip, StringComparer.OrdinalIgnoreCase);
            bool hasHumanoidRig = skeletons.Any(skeleton => skeleton.GetBoneCount() >= 18);
            bool hasClipLibrary = players.Count > 0 && clips.Length >= 19;

            GD.Print($"[EOTR][FBX] {resourcePath}: skeletons={skeletons.Count}, " +
                $"maxBones={skeletons.Select(s => s.GetBoneCount()).DefaultIfEmpty(0).Max()}, " +
                $"animationClips={clips.Length}, unique={hasUniqueClip}");

            return hasHumanoidRig && hasClipLibrary && completeLocomotionAndCombat && hasUniqueClip;
        }
        finally
        {
            model.Free();
        }
    }

    private bool TestHeroWeaponMovesetAssetImport(string resourcePath, string form)
    {
        PackedScene? packed = GD.Load<PackedScene>(resourcePath);
        if (packed is null)
        {
            GD.PushError("Additive Blender weapon-moveset FBX did not import as a PackedScene: " + resourcePath);
            return false;
        }

        Node model = packed.Instantiate();
        var probeBody = new CharacterBody3D { Name = "HeroIKAcceptanceBody_" + form };
        Actors.HeroAnimationDriver? probeDriver = null;
        try
        {
            AddChild(probeBody);
            probeBody.AddChild(model);
            List<Skeleton3D> skeletons = FindDescendants<Skeleton3D>(model).ToList();
            List<AnimationPlayer> players = FindDescendants<AnimationPlayer>(model).ToList();
            if (players.Count == 0 || !skeletons.Any(skeleton => skeleton.GetBoneCount() >= 18) ||
                !FindDescendants<MeshInstance3D>(model).Any(mesh => mesh.Mesh is not null && mesh.Skin is not null))
                return false;

            string[] styles =
                ["SingleSword", "DualBlades", "Greatsword", "Spear", "Bow", "EnergyWeapon"];
            string[] required = styles.SelectMany(style =>
                Enumerable.Range(1, 3).Select(step => $"Weapon_{style}_Light_{step}")
                    .Append($"Weapon_{style}_Heavy")).ToArray();
            // Every hero FBX can be the source or destination form in any transformation.
            string[] cinematicForms =
                ["RiftAwakening", "WildheartAscension", "AstralAscendant", "RiftSovereign"];
            string[] requiredFormCinematics = cinematicForms.SelectMany(cinematicForm => new[]
            {
                $"Transform_{cinematicForm}_Entry",
                $"Transform_{cinematicForm}_Reveal"
            }).ToArray();

            Dictionary<string, Animation> clips = [];
            foreach (AnimationPlayer player in players)
            {
                foreach (StringName animationName in player.GetAnimationList())
                {
                    string canonical = CanonicalClipName(animationName.ToString());
                    if (!clips.ContainsKey(canonical))
                        clips[canonical] = player.GetAnimation(animationName);
                }
            }

            string[] missing = required.Where(name => !clips.ContainsKey(name)).ToArray();
            string[] empty = required.Where(name => clips.TryGetValue(name, out Animation? clip) &&
                (clip.GetTrackCount() == 0 || clip.Length < .10)).ToArray();
            string[] missingFormCinematics =
                requiredFormCinematics.Where(name => !clips.ContainsKey(name)).ToArray();
            string[] emptyFormCinematics = requiredFormCinematics.Where(name =>
                clips.TryGetValue(name, out Animation? clip) &&
                (clip.GetTrackCount() == 0 || clip.Length < .10)).ToArray();

            if (model is not Node3D modelRoot)
                return false;

            probeDriver = new Actors.HeroAnimationDriver
            {
                Name = "HeroAnimationIKAcceptance_" + form
            };
            probeBody.AddChild(probeDriver);
            probeDriver.BindOriginalHero(modelRoot);
            bool footIkBound = probeDriver.HasProceduralFootIk;
            bool supportHandIkBound = probeDriver.HasProceduralOffHandIk;
            bool threeIkModifiersBound = probeDriver.ProceduralIkModifierCount == 3;

            GD.Print($"[EOTR][WEAPON-FBX] {form}: players={players.Count}, " +
                $"bones={skeletons.Select(s => s.GetBoneCount()).DefaultIfEmpty(0).Max()}, " +
                $"weaponClips={required.Length - missing.Length - empty.Length}/24, " +
                $"formCinematics={requiredFormCinematics.Length - missingFormCinematics.Length - emptyFormCinematics.Length}/8, " +
                $"footIK={footIkBound}, supportHandIK={supportHandIkBound}, modifiers={probeDriver.ProceduralIkModifierCount}/3, " +
                $"missing=[{string.Join(", ", missing)}], empty=[{string.Join(", ", empty)}], " +
                $"missingCinematics=[{string.Join(", ", missingFormCinematics)}]");

            return missing.Length == 0 && empty.Length == 0 &&
                missingFormCinematics.Length == 0 && emptyFormCinematics.Length == 0 &&
                footIkBound && supportHandIkBound && threeIkModifiersBound;
        }
        catch (Exception exception)
        {
            GD.PushError($"Imported weapon moveset validation failed for {form}: {exception}");
            return false;
        }
        finally
        {
            if (probeDriver is not null && GodotObject.IsInstanceValid(probeDriver))
                probeDriver.ReleaseBoundRig();
            if (GodotObject.IsInstanceValid(probeBody))
                probeBody.Free();
        }
    }

    private bool TestPlayerSceneDependencies()
    {
        PackedScene? packed = GD.Load<PackedScene>("res://scenes/actors/player.tscn");
        if (packed is null)
        {
            GD.PushError("Original player gameplay scene did not load.");
            return false;
        }

        Node instance = packed.Instantiate();
        try
        {
            bool hasActor = instance is Actors.PlayerCharacter;
            bool hasCombat = instance.GetNodeOrNull<CombatController>("CombatController") is not null;
            bool hasTransformation = instance.GetNodeOrNull<TransformationController>("TransformationController") is not null;
            bool hasAnimation = instance.GetNodeOrNull<Actors.HeroAnimationDriver>("HeroAnimationDriver") is not null;
            bool hasTargetLock = instance.GetNodeOrNull<TargetLockController>("TargetLockController") is not null;
            bool hasInteractor = instance.GetNodeOrNull<World.PlayerInteractor>("PlayerInteractor") is not null;
            GD.Print($"[EOTR][PLAYER] actor={hasActor}, combat={hasCombat}, transform={hasTransformation}, animation={hasAnimation}, targetLock={hasTargetLock}, interactor={hasInteractor}");
            return hasActor && hasCombat && hasTransformation && hasAnimation && hasTargetLock && hasInteractor;
        }
        finally
        {
            // This dependency-only instance intentionally never entered the tree.
            // Free it immediately rather than queueing a deletion for a detached node.
            instance.Free();
        }
    }

    private bool TestStaticModelImport(string resourcePath)
    {
        PackedScene? packed = GD.Load<PackedScene>(resourcePath);
        if (packed is null)
        {
            GD.PushError("Original Blender environment FBX did not import as a PackedScene: " + resourcePath);
            return false;
        }

        // Static Blender FBX import is verified from the serialized scene state.
        // Avoid instantiating renderer nodes solely to count mesh entries in a
        // headless smoke test; live render assignment is tested on the region scenes.
        SceneState state = packed.GetState();
        int meshCount = 0;
        for (int nodeIndex = 0; nodeIndex < state.GetNodeCount(); nodeIndex++)
        {
            string nodeType = state.GetNodeType(nodeIndex).ToString();
            if (nodeType is "MeshInstance3D" or "GeometryInstance3D")
                meshCount++;
        }

        GD.Print($"[EOTR][FBX] {resourcePath}: serializedMeshInstances={meshCount}");
        return meshCount > 0;
    }

    private bool TestFullSkillTreeModifiers()
    {
        ProgressionService progression = ProgressionService.Instance;
        GameState state = GameState.Instance;
        ProgressionSnapshot progressionSnapshot = progression.Capture();
        PlayerSnapshot playerSnapshot = state.Capture();
        int originalLevel = state.Level;

        try
        {
            progression.UnlockedSkills.Clear();
            progression.SkillPoints = 200;

            state.Level = 1;
            bool levelRequirementReported =
                progression.GetSkillUnlockState("skill.physical.heavy_hands") ==
                    SkillUnlockState.RequiresLevel;

            state.Level = 99;
            bool prerequisiteReported =
                progression.GetSkillUnlockState("skill.physical.heavy_hands") ==
                    SkillUnlockState.RequiresPrerequisite;
            bool prerequisiteBlocksEarlyUnlock =
                !progression.UnlockSkill("skill.physical.heavy_hands");

            bool rootUnlocks = progression.UnlockSkill("skill.physical.power_strike");
            progression.SkillPoints = 0;
            bool insufficientPointsReported =
                progression.GetSkillUnlockState("skill.physical.heavy_hands") ==
                    SkillUnlockState.RequiresSkillPoints;
            progression.SkillPoints = 200;
            bool childReadyReported =
                progression.GetSkillUnlockState("skill.physical.heavy_hands") ==
                    SkillUnlockState.Ready;
            bool childUnlocks = progression.UnlockSkill("skill.physical.heavy_hands");
            bool unlockedStateReported =
                progression.GetSkillUnlockState("skill.physical.heavy_hands") ==
                    SkillUnlockState.Unlocked;

            progression.UnlockedSkills.UnionWith(GameCatalog.Skills.Keys);
            state.RecalculateResourceMaximums();

            bool allThirtyUnlocked = progression.UnlockedSkills.Count == 30;
            bool liveModifiersAreApplied =
                state.ProgressionDamageMultiplier > 1f &&
                state.ProgressionMovementMultiplier > 1f &&
                state.ProgressionAttackSpeedMultiplier > 1f &&
                state.ProgressionStaminaCostMultiplier < 1f &&
                state.ProgressionStaminaRegenerationMultiplier > 1f &&
                state.ProgressionDamageReductionBonus > 0f &&
                state.ProgressionAbilityCooldownMultiplier < 1f &&
                state.ProgressionCriticalChanceBonus > 0f &&
                state.ProgressionDodgeCooldownMultiplier < 1f &&
                state.ProgressionHealingMultiplier > 1f &&
                state.ProgressionEnergyRegenerationMultiplier > 1f &&
                state.ProgressionTransformationDurationMultiplier > 1f &&
                state.ProgressionParryWindowBonus > 0f &&
                state.ProgressionEnergyCostMultiplier < 1f &&
                state.ProgressionTransformationDamageMultiplier > 1f &&
                state.ProgressionDodgeDistanceMultiplier > 1f &&
                state.MaxHealth > state.BaseMaximumHealth &&
                state.MaxEnergy > state.BaseMaximumEnergy;

            return levelRequirementReported && prerequisiteReported &&
                prerequisiteBlocksEarlyUnlock && rootUnlocks &&
                insufficientPointsReported && childReadyReported && childUnlocks &&
                unlockedStateReported && allThirtyUnlocked && liveModifiersAreApplied;
        }
        finally
        {
            state.Level = originalLevel;
            state.Restore(playerSnapshot);
            progression.Restore(progressionSnapshot);
        }
    }

    private bool TestDungeonFloorPersistence()
    {
        WorldPersistentState persistent = WorldPersistentState.Instance;
        WorldObjectSnapshot before = persistent.Capture();
        string previousRegion = GameState.Instance.CurrentRegion;
        WorldDungeonDefinition dungeon = WorldDungeonCatalog.All[0];
        GameState.Instance.CurrentRegion = dungeon.RegionId;

        try
        {
            WorldDungeonFloorDefinition floor = dungeon.Floors.Single(item => item.Index == 1);
            persistent.Restore(new WorldObjectSnapshot
            {
                ActiveInteriorId = dungeon.InteriorId,
                InteriorRegionId = dungeon.RegionId,
                InteriorReturnPosition = [12f, .2f, 18f],
                ActiveDungeonId = dungeon.Id,
                ActiveDungeonFloor = 1,
                DungeonHighestFloorReached = new Dictionary<string, int>
                {
                    [dungeon.Id] = 1
                }
            });

            bool initiallyLocked = !WorldDungeonCatalog.CanAdvance(dungeon.Id, 2);
            bool firstSeal = persistent.MarkMechanismActivated(floor.SealId(dungeon.Id, 0));
            bool bossArenaStillSealed = !WorldDungeonCatalog.AreFloorSealsActivated(dungeon.Id, 1);
            bool secondSeal = persistent.MarkMechanismActivated(floor.SealId(dungeon.Id, 1));
            bool bossArenaUnlocked = WorldDungeonCatalog.AreFloorSealsActivated(dungeon.Id, 1);
            bool stillLocked = !WorldDungeonCatalog.CanAdvance(dungeon.Id, 2);
            bool encounterCleared = persistent.MarkEncounterCleared(floor.EncounterId(dungeon.Id));
            bool gateReady = WorldDungeonCatalog.CanAdvance(dungeon.Id, 2);
            bool advanced = persistent.AdvanceDungeonFloor(dungeon.Id, 2);

            string json = System.Text.Json.JsonSerializer.Serialize(persistent.Capture());
            WorldObjectSnapshot? restored =
                System.Text.Json.JsonSerializer.Deserialize<WorldObjectSnapshot>(json);
            persistent.Restore(restored ?? new WorldObjectSnapshot());

            bool progressRestored = persistent.ActiveDungeonId == dungeon.Id &&
                persistent.ActiveDungeonFloor == 2 &&
                persistent.DungeonHighestFloorReached.GetValueOrDefault(dungeon.Id) == 2 &&
                WorldDungeonCatalog.IsCurrentFloor(dungeon.Id, 2);

            return initiallyLocked && firstSeal && bossArenaStillSealed && secondSeal &&
                bossArenaUnlocked && stillLocked && encounterCleared && gateReady && advanced && progressRestored;
        }
        finally
        {
            persistent.Restore(before);
            GameState.Instance.CurrentRegion = previousRegion;
        }
    }

    private bool TestInteriorPortalSaveAndExit()
    {
        WorldPersistentState persistent = WorldPersistentState.Instance;
        WorldObjectSnapshot before = persistent.Capture();
        WorldInteriorDefinition? interior = WorldInteriorCatalog.All.FirstOrDefault(
            item => item.RegionId == GameState.Instance.CurrentRegion);
        if (interior is null)
            return false;

        Vector3 exteriorPosition = new(-4.25f, .08f, 7.5f);
        try
        {
            bool entered = persistent.TryEnterInterior(
                interior.Id, interior.RegionId, exteriorPosition);
            WorldObjectSnapshot saved = persistent.Capture();
            bool savedState = saved.ActiveInteriorId == interior.Id &&
                saved.InteriorRegionId == interior.RegionId &&
                saved.VisitedInteriorIds?.Contains(interior.Id) == true &&
                saved.InteriorReturnPosition is { Length: >= 3 };

            persistent.Restore(saved);
            bool restoredState = persistent.ActiveInteriorId == interior.Id &&
                persistent.InteriorRegionId == interior.RegionId &&
                persistent.InteriorReturnPosition.IsEqualApprox(exteriorPosition);

            bool wrongExitRejected = !persistent.TryExitInterior(
                "loc.not_a_real_room", out _);
            bool exited = persistent.TryExitInterior(interior.Id, out Vector3 returnPosition);
            bool exactReturn = returnPosition.IsEqualApprox(exteriorPosition) &&
                string.IsNullOrEmpty(persistent.ActiveInteriorId) &&
                persistent.VisitedInteriorIds.Contains(interior.Id);

            return entered && savedState && restoredState && wrongExitRejected &&
                exited && exactReturn;
        }
        finally
        {
            persistent.Restore(before);
        }
    }

    private bool TestRegionTransitionBlockedInsideInterior()
    {
        WorldPersistentState persistent = WorldPersistentState.Instance;
        WorldObjectSnapshot before = persistent.Capture();
        string currentRegion = GameState.Instance.CurrentRegion;
        WorldInteriorDefinition? interior = WorldInteriorCatalog.All
            .FirstOrDefault(item => item.RegionId == currentRegion);
        if (interior is null)
            return false;

        bool transitioned = false;
        Action<string, Vector3, bool> observer = (_, _, _) => transitioned = true;
        WorldService.Instance.RegionTransitionRequested += observer;
        try
        {
            if (!persistent.TryEnterInterior(interior.Id, interior.RegionId, new Vector3(2, .1f, 3)))
                return false;

            bool refused = !WorldService.Instance.EnterRegion(currentRegion);
            return refused && !transitioned;
        }
        finally
        {
            WorldService.Instance.RegionTransitionRequested -= observer;
            persistent.Restore(before);
        }
    }

    private bool TestRegionTransitionRequestsAreTransactional()
    {
        WorldService world = WorldService.Instance;
        GameState state = GameState.Instance;
        string originalRegion = state.CurrentRegion;
        Vector3 originalPosition = state.PlayerPosition;
        string originalWeather = world.CurrentWeather;
        double originalTime = world.WorldTimeHours;

        MapLocationDefinition? shrine = GameCatalog.MapLocations.FirstOrDefault(location =>
            location.RegionId == "verdant_reach" &&
            location.Kind == MapLocationKind.Shrine);
        if (shrine is null)
            return false;

        world.ActivatedShrines.Add(shrine.Id);
        string requestedRegion = "";
        Vector3 requestedPosition = Vector3.Zero;
        bool authoredSpawnWasRequested = true;
        Action<string, Vector3, bool> observer = (region, position, useAuthoredSpawnPoint) =>
        {
            requestedRegion = region;
            requestedPosition = position;
            authoredSpawnWasRequested = useAuthoredSpawnPoint;
        };

        world.RegionTransitionRequested += observer;
        Vector3 destination = new(17, 2, -9);
        bool accepted = world.FastTravel("verdant_reach", destination);
        world.RegionTransitionRequested -= observer;
        world.ActivatedShrines.Remove(shrine.Id);

        bool requestWasRaised = accepted &&
            requestedRegion == "verdant_reach" &&
            requestedPosition.IsEqualApprox(destination) &&
            !authoredSpawnWasRequested;
        bool saveStateWasNotMutated = state.CurrentRegion == originalRegion &&
            state.PlayerPosition.IsEqualApprox(originalPosition) &&
            world.CurrentWeather == originalWeather &&
            Mathf.IsEqualApprox((float)world.WorldTimeHours, (float)originalTime);

        return requestWasRaised && saveStateWasNotMutated;
    }

    private bool TestRegionEntryRequestsAuthoredSpawnPoint()
    {
        WorldService world = WorldService.Instance;
        GameState state = GameState.Instance;
        int originalLevel = state.Level;
        string originalRegion = state.CurrentRegion;
        Vector3 originalPosition = state.PlayerPosition;
        string originalWeather = world.CurrentWeather;

        state.Level = Math.Max(originalLevel, GameCatalog.GetRegion("ember_scar").UnlockLevel);
        string requestedRegion = "";
        Vector3 requestedPosition = Vector3.Zero;
        bool useAuthoredSpawnPoint = false;
        Action<string, Vector3, bool> observer = (region, position, useAuthored) =>
        {
            requestedRegion = region;
            requestedPosition = position;
            useAuthoredSpawnPoint = useAuthored;
        };

        world.RegionTransitionRequested += observer;
        bool accepted = world.EnterRegion("ember_scar");
        world.RegionTransitionRequested -= observer;

        state.Level = originalLevel;
        bool requestWasRaised = accepted &&
            requestedRegion == "ember_scar" &&
            useAuthoredSpawnPoint &&
            requestedPosition.IsEqualApprox(world.RegionSpawnPosition("ember_scar"));
        bool saveStateWasNotMutated = state.CurrentRegion == originalRegion &&
            state.PlayerPosition.IsEqualApprox(originalPosition) &&
            world.CurrentWeather == originalWeather;

        return requestWasRaised && saveStateWasNotMutated;
    }

    private async Task<bool> TestOriginalRiggedActorSceneAsync(
        string resourcePath, IReadOnlyList<string> requiredClips)
    {
        var host = new Node3D { Name = "OriginalActorRuntimeAcceptanceHost" };
        AddChild(host);

        var visual = new Actors.OriginalActorVisual
        {
            Name = "OriginalActorAcceptanceVisual"
        };
        host.AddChild(visual);

        bool loaded = visual.LoadOriginalScene(resourcePath, .2f);
        bool clipsPlayable = loaded && requiredClips.All(name =>
            visual.HasClip(name) &&
            visual.Play(name, restart: true) &&
            visual.CurrentClip == name &&
            visual.AnimationPlayer?.IsPlaying() == true);
        bool valid = loaded && visual.IsLoaded &&
            visual.MeshCount > 0 && visual.SkinCount > 0 &&
            clipsPlayable &&
            visual.Play("Idle", restart: true) &&
            visual.CurrentClip == "Idle";

        if (!valid)
        {
            GD.PushError($"Original actor runtime acceptance failed: {resourcePath}; " +
                $"loaded={loaded}; meshes={visual.MeshCount}; skins={visual.SkinCount}; " +
                $"clips={visual.AnimationCount}; missing=[{string.Join(", ", requiredClips.Where(name => !visual.HasClip(name)))}].");
        }

        // Stop every imported animation before the actor leaves the tree. This
        // clears live track activity on Skeleton3D/BoneAttachment3D and lets the
        // DummyRenderer release its mesh dependencies during deferred deletion.
        ReleaseImportedActorResources(host);
        host.ProcessMode = Node.ProcessModeEnum.Disabled;
        QueueNodeTreeFree(host);
        await ToSignal(GetTree(), SceneTree.SignalName.ProcessFrame);
        await ToSignal(GetTree(), SceneTree.SignalName.ProcessFrame);
        return valid;
    }

    private static void QueueNodeTreeFree(Node root)
    {
        if (!GodotObject.IsInstanceValid(root))
            return;

        // All imported rig descendants must remain parented until Godot processes
        // the hierarchy exit notifications. Queue the root once so child paths,
        // skeleton attachments, physics RIDs and renderer dependencies unwind
        // through the normal scene-tree lifecycle.
        root.ProcessMode = Node.ProcessModeEnum.Disabled;
        if (root.IsInsideTree())
            root.QueueFree();
        else
            GD.PushWarning($"[EOTR][TEST_CLEANUP] Refused detached root cleanup for '{root.Name}'.");
    }

    private static void ReleaseImportedActorResources(Node root)
    {
        foreach (Actors.OriginalActorVisual visual in
            FindDescendants<Actors.OriginalActorVisual>(root))
        {
            visual.ReleaseImportedScene();
            visual.ProcessMode = Node.ProcessModeEnum.Disabled;
        }

        // Imported FBX scenes may include more than one AnimationPlayer per actor.
        // Clear every remaining track cache before the host is removed.
        foreach (AnimationPlayer animationPlayer in FindDescendants<AnimationPlayer>(root))
        {
            animationPlayer.Stop();
            animationPlayer.ClearCaches();
            animationPlayer.ProcessMode = Node.ProcessModeEnum.Disabled;
        }

        foreach (AnimationTree animationTree in FindDescendants<AnimationTree>(root))
        {
            animationTree.Active = false;
            animationTree.ProcessMode = Node.ProcessModeEnum.Disabled;
        }
    }

    private bool TestGeneratedHeroScene(string resourcePath)
    {
        PackedScene? packed = GD.Load<PackedScene>(resourcePath);
        if (packed is null)
        {
            GD.PushError("Source-derived hero scene could not be loaded: " + resourcePath);
            return false;
        }

        SceneState state = packed.GetState();
        int nodeCount = state.GetNodeCount();
        GD.Print($"[EOTR][DERIVED_HERO] {resourcePath}: packedNodes={nodeCount}");
        return nodeCount >= 2;
    }

    private async Task<bool> TestMobilePbrMaterialApplicationAsync(string regionId, string resourcePath)
    {
        PackedScene? packed = GD.Load<PackedScene>(resourcePath);
        if (packed is null)
        {
            GD.PushError($"Mobile PBR acceptance could not load region art: {resourcePath}");
            return false;
        }

        Node? instance = packed.Instantiate();
        if (instance is not Node3D artRoot)
        {
            instance?.Free();
            GD.PushError($"Mobile PBR art root is not Node3D: {resourcePath}");
            return false;
        }

        // Imported MeshInstance3D resources must enter the scene tree before
        // PBR assignment; detached renderer instances can survive headless shutdown.
        AddChild(artRoot);
        try
        {
            MobilePbrMaterialFactory.ApplicationSummary summary =
                MobilePbrMaterialFactory.ApplyToRegion(regionId, artRoot);
            GD.Print($"[EOTR][PBR_ACCEPTANCE] {regionId}: " +
                $"meshes={summary.MeshInstances}, surfaces={summary.Surfaces}, " +
                $"applied={summary.AppliedSurfaces}, terrain={summary.TerrainSurfaces}, " +
                $"stone={summary.StoneSurfaces}, wood={summary.WoodSurfaces}, " +
                $"metal={summary.MetalSurfaces}, crystal={summary.CrystalSurfaces}, " +
                $"foliage={summary.FoliageSurfaces}, water={summary.WaterSurfaces}, " +
                $"excluded_collision_meshes={summary.ExcludedCollisionMeshes}, " +
                $"unassigned={summary.UnassignedSurfaces}; details=[{string.Join(" || ", summary.UnassignedSurfaceDetails)}].");

            bool expectsFoliage = regionId is
                "ember_scar" or "frostveil" or "drowned_mire" or
                "hollow_citadel" or "verdant_reach";
            bool expectsWater = regionId is "ember_scar" or "drowned_mire" or "verdant_reach";
            bool categoryCoverage =
                summary.TerrainSurfaces > 0 &&
                summary.StoneSurfaces > 0 &&
                summary.CrystalSurfaces > 0 &&
                (summary.FoliageSurfaces > 0) == expectsFoliage &&
                (summary.WaterSurfaces > 0) == expectsWater;

            IReadOnlyList<ShaderMaterial> foliageMaterials =
                MobilePbrMaterialFactory.CollectFoliageMaterials(artRoot);
            bool foliageBindingCoverage =
                (foliageMaterials.Count > 0) == expectsFoliage;

            return summary.MeshInstances > 0 &&
                summary.Surfaces > 0 &&
                summary.ExcludedCollisionMeshes >= 1 &&
                summary.AppliedSurfaces == summary.Surfaces &&
                summary.UnassignedSurfaces == 0 &&
                categoryCoverage &&
                foliageBindingCoverage;
        }
        catch (Exception exception)
        {
            GD.PushError($"Mobile PBR acceptance failed for '{regionId}': {exception}");
            return false;
        }
        finally
        {
            // A derived region is one imported scene hierarchy. Free the hierarchy
            // root as a unit so Godot can release its FBX child-name tables and
            // renderer dependencies together; manually freeing each imported
            // MeshInstance child causes stale-parent warnings in Godot 4.8.
            if (GodotObject.IsInstanceValid(artRoot))
                artRoot.QueueFree();
            await ToSignal(GetTree(), SceneTree.SignalName.ProcessFrame);
            await ToSignal(GetTree(), SceneTree.SignalName.ProcessFrame);
        }
    }

    private bool TestGeneratedRegionArt(string regionId, string path)
    {
        PackedScene? packed = GD.Load<PackedScene>(path);
        if (packed is null || !packed.CanInstantiate())
        {
            GD.PushError("Source-derived Verdant Reach art scene was not generated: " + path);
            return false;
        }

        // Inspect the serialized scene state without instantiating eight imported
        // meshes in Godot's headless DummyRenderer. This still proves the collider
        // nodes and LOD instances were written into the actual .tscn output.
        SceneState state = packed.GetState();
        int geometryCount = 0;
        int staticBodyCount = 0;
        int collisionShapeCount = 0;
        int landmarkPoiMeshCount = 0;
        int settlementBuildingMeshCount = 0;
        int landmarkStaticBodyCount = 0;
        int landmarkCollisionShapeCount = 0;
        bool landmarkRoot = false;
        int interiorRoomMeshCount = 0;
        int interiorStaticBodyCount = 0;
        int interiorCollisionShapeCount = 0;
        bool interiorRoot = false;
        bool lod0 = false;
        bool lod1 = false;
        bool lod2 = false;

        for (int nodeIndex = 0; nodeIndex < state.GetNodeCount(); nodeIndex++)
        {
            string nodeType = state.GetNodeType(nodeIndex).ToString();
            string nodeName = state.GetNodeName(nodeIndex).ToString();
            if (nodeType is "MeshInstance3D" or "GeometryInstance3D")
                geometryCount++;
            if (nodeType == "StaticBody3D")
                staticBodyCount++;
            if (nodeType == "CollisionShape3D")
                collisionShapeCount++;

            if (nodeName == "OriginalLandmarkArchitecture")
                landmarkRoot = true;
            if (nodeType == "MeshInstance3D" &&
                nodeName.StartsWith("EOTR_POI_", StringComparison.Ordinal))
                landmarkPoiMeshCount++;
            if (nodeType == "MeshInstance3D" &&
                nodeName.StartsWith("EOTR_SETTLEMENT_", StringComparison.Ordinal))
                settlementBuildingMeshCount++;
            if (nodeType == "StaticBody3D" &&
                nodeName.EndsWith("_LandmarkStaticBody", StringComparison.Ordinal))
                landmarkStaticBodyCount++;
            if (nodeType == "CollisionShape3D" && nodeName == "LandmarkTrimeshCollision")
                landmarkCollisionShapeCount++;

            if (nodeName == "OriginalWalkableInteriors")
                interiorRoot = true;
            if (nodeType == "MeshInstance3D" &&
                nodeName.StartsWith("EOTR_INTERIOR_", StringComparison.Ordinal))
                interiorRoomMeshCount++;
            if (nodeType == "StaticBody3D" &&
                nodeName.EndsWith("_InteriorStaticBody", StringComparison.Ordinal))
                interiorStaticBodyCount++;
            if (nodeType == "CollisionShape3D" && nodeName == "InteriorTrimeshCollision")
                interiorCollisionShapeCount++;

            // Godot omits default-valued serialized properties such as
            // visibility_range_begin = 0 on LOD0. Scene node identity is the
            // durable evidence for that authored LOD entry.
            if (nodeName == "LOD0_Original") lod0 = true;
            if (nodeName == "LOD1_Original") lod1 = true;
            if (nodeName == "LOD2_Original") lod2 = true;

            int propertyCount = state.GetNodePropertyCount(nodeIndex);
            for (int propertyIndex = 0; propertyIndex < propertyCount; propertyIndex++)
            {
                string propertyName = state.GetNodePropertyName(nodeIndex, propertyIndex).ToString();
                Variant value = state.GetNodePropertyValue(nodeIndex, propertyIndex);
                if (propertyName == "visibility_range_begin")
                {
                    float begin = (float)value.AsDouble();
                    if (Mathf.IsEqualApprox(begin, 0f)) lod0 = true;
                    if (Mathf.IsEqualApprox(begin, 42f)) lod1 = true;
                    if (Mathf.IsEqualApprox(begin, 90f)) lod2 = true;
                }
            }
        }

        GD.Print($"[EOTR][DERIVED_REGION] nodes={state.GetNodeCount()}, " +
            $"geometry={geometryCount}, staticBodies={staticBodyCount}, " +
            $"collisionShapes={collisionShapeCount}, POIs={landmarkPoiMeshCount}, " +
            $"settlementBuildings={settlementBuildingMeshCount}, " +
            $"landmarkBodies={landmarkStaticBodyCount}, landmarkShapes={landmarkCollisionShapeCount}, " +
            $"interiorRooms={interiorRoomMeshCount}, interiorBodies={interiorStaticBodyCount}, " +
            $"interiorShapes={interiorCollisionShapeCount}, interiorRoot={interiorRoot}, " +
            $"landmarkRoot={landmarkRoot}, lod0={lod0}, lod1={lod1}, lod2={lod2}");

        return geometryCount >= 4 && staticBodyCount > 0 &&
            collisionShapeCount > 0 && lod0 && lod1 && lod2 &&
            landmarkRoot && landmarkPoiMeshCount >= 7 &&
            settlementBuildingMeshCount == 6 &&
            landmarkStaticBodyCount >= landmarkPoiMeshCount + settlementBuildingMeshCount &&
            landmarkCollisionShapeCount >= landmarkPoiMeshCount + settlementBuildingMeshCount &&
            interiorRoot &&
            interiorRoomMeshCount == WorldInteriorCatalog.ForRegion(regionId).Count &&
            interiorStaticBodyCount >= interiorRoomMeshCount &&
            interiorCollisionShapeCount >= interiorRoomMeshCount;
    }

    private static IEnumerable<T> FindDescendants<T>(Node root) where T : Node
    {
        if (root is T match)
            yield return match;
        foreach (Node child in root.GetChildren())
            foreach (T descendant in FindDescendants<T>(child))
                yield return descendant;
    }

    private static string CanonicalClipName(string clipName)
    {
        int separator = Math.Max(clipName.LastIndexOf('|'),
            Math.Max(clipName.LastIndexOf('/'), clipName.LastIndexOf(':')));
        return separator >= 0 && separator < clipName.Length - 1
            ? clipName[(separator + 1)..]
            : clipName;
    }

    private bool TestFoliageProximityInteraction()
    {
        Shader? shader = GD.Load<Shader>("res://Shaders/Mobile/foliage_wind.gdshader");
        if (shader is null)
        {
            GD.PushError("Foliage proximity acceptance could not load the authored foliage shader.");
            return false;
        }

        var material = new ShaderMaterial { Shader = shader };
        material.SetShaderParameter("wind_speed", 1.15f);
        material.SetShaderParameter("wind_strength", .052f);
        material.SetShaderParameter("wind_direction", new Vector3(.82f, 0f, .42f));
        var controller = new World.FoliageInteractionController
        {
            Name = "FoliageProximityAcceptance"
        };
        AddChild(controller);

        Vector3 initial = new(4.0f, 1.0f, -7.0f);
        controller.Configure(new[] { material }, initial);

        bool materialEnabled = material.GetShaderParameter("player_bend_enabled").AsDouble() > .5;
        bool initialPositionPublished = material.GetShaderParameter("player_world_position")
            .AsVector3().IsEqualApprox(initial);
        bool smallMotionThrottled = !controller.PublishPlayerPosition(
            initial + new Vector3(.02f, 0f, 0f));
        Vector3 moved = initial + new Vector3(1.1f, 0f, -.4f);
        bool meaningfulMotionPublished = controller.PublishPlayerPosition(moved) &&
            material.GetShaderParameter("player_world_position")
                .AsVector3().IsEqualApprox(moved);
        bool oneSharedMaterialManaged = controller.ManagedMaterialCount == 1;

        double clearSpeed = material.GetShaderParameter("wind_speed").AsDouble();
        double clearStrength = material.GetShaderParameter("wind_strength").AsDouble();
        controller.ApplyWeatherProfile("blizzard");
        double blizzardSpeed = material.GetShaderParameter("wind_speed").AsDouble();
        double blizzardStrength = material.GetShaderParameter("wind_strength").AsDouble();
        Vector3 blizzardDirection = material.GetShaderParameter("wind_direction").AsVector3();
        controller.ApplyWeatherProfile("fog");
        double fogSpeed = material.GetShaderParameter("wind_speed").AsDouble();
        controller.ApplyWeatherProfile("clear");
        double restoredSpeed = material.GetShaderParameter("wind_speed").AsDouble();
        double restoredStrength = material.GetShaderParameter("wind_strength").AsDouble();
        bool weatherWindResponds =
            blizzardSpeed > clearSpeed &&
            blizzardStrength > clearStrength &&
            blizzardDirection.IsFinite() &&
            fogSpeed < clearSpeed &&
            Math.Abs(restoredSpeed - clearSpeed) < .001 &&
            Math.Abs(restoredStrength - clearStrength) < .001;

        controller.QueueFree();
        return materialEnabled && initialPositionPublished && smallMotionThrottled &&
            meaningfulMotionPublished && oneSharedMaterialManaged && weatherWindResponds;
    }

    private bool TestPoolReuse()
    {
        var template = new Node3D { Name = "PoolLeaseTest" };
        var packed = new PackedScene();
        Error packResult = packed.Pack(template);
        template.Free();
        if (packResult != Error.Ok) return false;

        var parent = new Node3D { Name = "PoolTestParent" };
        AddChild(parent);
        RuntimeObjectPool pool = RuntimeObjectPool.Instance;
        Node3D? first = pool.Rent<Node3D>("tests/pool-lease", packed, parent);
        if (first is null)
        {
            parent.QueueFree();
            return false;
        }

        ulong firstId = first.GetInstanceId();
        int firstLease = pool.GetLeaseId(first);
        bool returned = pool.Return(first);
        Node3D? second = pool.Rent<Node3D>("tests/pool-lease", packed, parent);
        bool reused = second is not null &&
            second.GetInstanceId() == firstId &&
            pool.GetLeaseId(second) > 0 &&
            pool.GetLeaseId(second) != firstLease;

        if (second is not null) pool.Return(second);
        parent.QueueFree();
        return returned && reused;
    }

    private void Check(bool condition, string name)
    {
        if (condition)
        {
            _passed++;
            GD.Print("PASS: " + name);
        }
        else
        {
            _failed++;
            GD.PushError("FAIL: " + name);
        }
    }
}
