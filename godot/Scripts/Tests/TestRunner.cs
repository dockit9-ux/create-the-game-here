using Godot;
using System.Threading.Tasks;
using EchoesOfTheRift.Actors;
using EchoesOfTheRift.Combat;
using EchoesOfTheRift.Core;
using EchoesOfTheRift.Systems;
using EchoesOfTheRift.World;

namespace EchoesOfTheRift.Tests;

public partial class TestRunner : Node
{
    private int _passed;
    private int _failed;
    private readonly Dictionary<ulong, string> _detachedNodeAudit = [];
    private Callable _nodeAddedAuditCallable = new();
    private Callable _nodeRemovedAuditCallable = new();
    private int _trackedNodeEntries;
    private int _trackedNodeExits;

    public override async void _Ready()
    {
        StartDetachedNodeAudit(GetTree());

        bool heroPresentationProfilesValid =
            HeroPresentationProfiles.Validate(out string[] heroPresentationIssues) &&
            HeroAnimationDriver.ResolveWeaponTrailColor("single_sword", "rift_awakening") !=
                HeroAnimationDriver.ResolveWeaponTrailColor("single_sword", "wildheart_ascension") &&
            HeroPresentationProfiles.ResolveWeaponTrailColor("astral_ascendant", "spear") !=
                HeroPresentationProfiles.ResolveWeaponTrailColor("rift_sovereign", "spear");
        Check(heroPresentationProfilesValid,
            "four_hero_forms_have_unique_biome_pbr_accents_and_form_matched_weapon_trails");
        if (!heroPresentationProfilesValid)
            GD.PushError("[EOTR][HERO_PROFILE] " + string.Join("; ", heroPresentationIssues));

        const string runeTestPuzzle = "rune.test_interior";
        var noActivatedRunes = new HashSet<string>(StringComparer.Ordinal);
        var firstRuneOnly = new HashSet<string>(StringComparer.Ordinal)
        {
            $"{runeTestPuzzle}.step.0"
        };
        var outOfOrderRunes = new HashSet<string>(StringComparer.Ordinal)
        {
            $"{runeTestPuzzle}.step.0",
            $"{runeTestPuzzle}.step.2"
        };
        var completedRunes = new HashSet<string>(StringComparer.Ordinal)
        {
            $"{runeTestPuzzle}.step.0",
            $"{runeTestPuzzle}.step.1",
            $"{runeTestPuzzle}.step.2"
        };
        bool runeSequenceLogicValid =
            WorldInteractable.GetRuneSequenceProgress(noActivatedRunes, runeTestPuzzle, 3) == 0 &&
            WorldInteractable.GetRuneSequenceProgress(firstRuneOnly, runeTestPuzzle, 3) == 1 &&
            WorldInteractable.GetRuneSequenceProgress(outOfOrderRunes, runeTestPuzzle, 3) == 1 &&
            WorldInteractable.GetRuneSequenceProgress(completedRunes, runeTestPuzzle, 3) == 3 &&
            WorldInteractable.GetRuneSequenceProgress(completedRunes, runeTestPuzzle, 0) == 0;
        Check(runeSequenceLogicValid,
            "interior_rune_sequence_progress_requires_contiguous_order_and_never_counts_later_steps_early");

        Check(Editor.MobileProjectConfigurationValidator.GetIssues().Length == 0,
            "mobile_renderer_jolt_physics_input_map_and_android_project_settings_validate");

        Check(await TestEmbeddedArabicFontAndBidi(),
            "embedded_noto_arabic_font_covers_arabic_latin_and_applies_rtl_ltr_text_direction");

        Check(await TestCinematicMainMenuScene(),
            "actual_main_menu_scene_loads_original_verdant_world_hero_cinematic_camera_mobile_lighting_motes_and_bilingual_controls");
        Check(await TestOpeningCinematicScene(),
            "new_game_opening_cinematic_loads_original_hero_and_world_with_an_animated_rift_reveal_stage");

        Check(await TestMainMenuControllerRuntime(),
            "unity_main_menu_builder_replacement_instantiates_all_save_settings_language_and_navigation_controls");

        Check(await TestGameplayVerticalSliceScene(),
            "gameplay_scene_loads_original_hero_five_region_world_population_boss_npc_hud_touch_controls_and_adaptive_audio_together");

        string[] transformationFormIds =
        [
            "rift_awakening",
            "wildheart_ascension",
            "astral_ascendant",
            "rift_sovereign"
        ];
        bool transformationScriptsValid =
            TransformationDialogueCatalog.Validate(out string transformationDialogueFailure) &&
            transformationFormIds.All(formId =>
            {
                IReadOnlyList<TransformationSubtitleLine> lines =
                    TransformationDialogueCatalog.GetLines(formId);
                return lines.Count == 3 &&
                    lines.All(line =>
                        line.StartSeconds >= 0f &&
                        line.HoldSeconds >= .25f &&
                        !string.IsNullOrWhiteSpace(line.SpeakerArabic) &&
                        !string.IsNullOrWhiteSpace(line.SpeakerEnglish) &&
                        !string.IsNullOrWhiteSpace(line.TextArabic) &&
                        !string.IsNullOrWhiteSpace(line.TextEnglish)) &&
                    lines[0].StartSeconds < lines[1].StartSeconds &&
                    lines[1].StartSeconds < lines[2].StartSeconds;
            });
        Check(transformationScriptsValid,
            "all_four_transformations_have_valid_timed_arabic_and_english_cinematic_dialogue");
        if (!transformationScriptsValid)
            GD.PushError("[EOTR][CINEMATIC] " + transformationDialogueFailure);

        bool transformationCueLibraryValid = transformationFormIds.All(formId =>
            AudioManager.Instance.HasCue(AudioManager.ResolveTransformationCueId(formId, reveal: false)) &&
            AudioManager.Instance.HasCue(AudioManager.ResolveTransformationCueId(formId, reveal: true)));
        Check(transformationCueLibraryValid,
            "all_four_transformations_have_distinct_original_start_and_reveal_sound_cues");


        Check(await TestNavigationMeshBakingAndPathfinding(),
            "navigation_mesh_bakes_static_geometry_and_returns_a_valid_cross_region_path");
        Check(await TestFiveAuthoredRegionNavigationBakes(),
            "all_five_authored_region_scenes_bake_and_register_queryable_navigation_surfaces");

        bool regionalLevelsValid =
            !RegionGateCatalog.MeetsLevelRequirement("ember_scar", 2) &&
            RegionGateCatalog.MeetsLevelRequirement("ember_scar", 3) &&
            !RegionGateCatalog.MeetsLevelRequirement("frostveil", 5) &&
            RegionGateCatalog.MeetsLevelRequirement("frostveil", 6) &&
            !RegionGateCatalog.MeetsLevelRequirement("drowned_mire", 8) &&
            RegionGateCatalog.MeetsLevelRequirement("drowned_mire", 9) &&
            !RegionGateCatalog.MeetsLevelRequirement("hollow_citadel", 11) &&
            RegionGateCatalog.MeetsLevelRequirement("hollow_citadel", 12);

        bool regionalCampaignRequirementsValid =
            RegionGateCatalog.MeetsCampaignRequirement(
                "verdant_reach",
                new HashSet<string>(StringComparer.Ordinal),
                new HashSet<string>(StringComparer.Ordinal),
                new Dictionary<string, string>(StringComparer.Ordinal));

        foreach (RegionGateDefinition gate in RegionGateCatalog.Gates)
        {
            bool validChoiceFound =
                NarrativeChoiceCatalog.TryGet(gate.RequiredChoiceId, out NarrativeChoiceDefinition? choice) &&
                choice is not null;
            string optionId = validChoiceFound ? choice!.First.Id : "";
            var withChoiceOnly = new Dictionary<string, string>(StringComparer.Ordinal)
            {
                [gate.RequiredChoiceId] = optionId
            };
            var withBossOnly = new HashSet<string>(StringComparer.Ordinal)
            {
                gate.RequiredBossId
            };
            var withRequiredQuest = new HashSet<string>(StringComparer.Ordinal);
            if (choice is not null)
                withRequiredQuest.Add(choice.UnlockQuestId);

            bool missingBossStaysLocked = !RegionGateCatalog.MeetsCampaignRequirement(
                gate.DestinationRegionId,
                new HashSet<string>(StringComparer.Ordinal),
                withRequiredQuest,
                withChoiceOnly);
            bool missingDecisionStaysLocked = !RegionGateCatalog.MeetsCampaignRequirement(
                gate.DestinationRegionId,
                withBossOnly,
                withRequiredQuest,
                new Dictionary<string, string>(StringComparer.Ordinal));
            bool missingMainQuestStaysLocked = !RegionGateCatalog.MeetsCampaignRequirement(
                gate.DestinationRegionId,
                withBossOnly,
                new HashSet<string>(StringComparer.Ordinal),
                withChoiceOnly);
            bool allThreeChapterRequirementsUnlock = RegionGateCatalog.MeetsCampaignRequirement(
                gate.DestinationRegionId,
                withBossOnly,
                withRequiredQuest,
                withChoiceOnly);
            regionalCampaignRequirementsValid &= validChoiceFound &&
                missingBossStaysLocked && missingDecisionStaysLocked &&
                missingMainQuestStaysLocked && allThreeChapterRequirementsUnlock;
        }

        bool regionalGatesValid = RegionGateCatalog.Validate(out string[] regionalGateIssues) &&
            RegionGateCatalog.Gates.Count == 4 &&
            regionalLevelsValid && regionalCampaignRequirementsValid;
        Check(regionalGatesValid,
            "four_authored_region_portals_require_prior_boss_victory_completed_main_quest_story_choice_and_destination_level");
        if (regionalGateIssues.Length > 0)
            GD.PushError("[EOTR][REGION_GATE] " + string.Join(" | ", regionalGateIssues));

        Check(TestEndToEndCampaignChapterProgression(),
            "full_five_region_campaign_requires_each_prior_boss_and_story_choice_before_opening_the_next_chapter");

        Check(TestRegionalGatePortalVisuals(),
            "four_regional_gates_build_distinct_mobile_rift_membranes_stone_frames_energy_rings_and_glow_lights");

        Check(await TestCombatImpactFeedback(),
            "mobile_combat_impact_flash_ring_and_sparks_spawn_and_clean_up_on_schedule");

        Check(await TestBossPhaseTransitionFeedback(),
            "regional_boss_phase_transitions_spawn_distinct_mobile_vfx_and_clean_up_on_schedule");

        Check(await TestRegionalWorldActivityComposition(),
            "regional_world_activities_compose_into_all_five_biomes_with_weather_gated_village_events");

        bool regionalActivitiesValid = RegionalActivityCatalog.Validate(out string[] activityIssues);
        Check(regionalActivitiesValid && RegionalActivityCatalog.Total >= 19 &&
            GameCatalog.Regions.All(region =>
                RegionalActivityCatalog.ForRegion(region.Id).Count >= 3) &&
            RegionalActivityCatalog.TotalWaves >= 38,
            "five_regions_offer_nineteen_or_more_authored_multi_wave_activities_with_valid_original_enemy_rigs");
        if (activityIssues.Length > 0)
            GD.PushError("[EOTR][WORLD_ACTIVITY] " + string.Join(" | ", activityIssues));

        bool weatherEventsValid = RegionalActivityCatalog.WeatherEventCount == 5 &&
            RegionalActivityCatalog.Total >= 24 &&
            RegionalActivityCatalog.TotalWaves >= 55 &&
            GameCatalog.Regions.All(region =>
                RegionalActivityCatalog.ForRegion(region.Id).Count(item =>
                    item.Type == RegionalActivityType.WeatherCrisis) == 1);
        Check(weatherEventsValid,
            "five_villages_have_one_weather_bound_multi_wave_crisis_event_each");

        bool npcReactionsValid = RegionalNpcReactionCatalog.Validate(out string[] reactionIssues);
        Check(npcReactionsValid,
            "ten_village_npcs_have_unique_bilingual_reactions_to_saved_protection_outcomes");
        if (reactionIssues.Length > 0)
            GD.PushError("[EOTR][NPC_REACTION] " + string.Join(" | ", reactionIssues));

        bool npcRoutinesValid = NpcRoutineCatalog.Validate(out string[] npcRoutineIssues) &&
            NpcRoutineCatalog.All.Count == 13 &&
            NpcRoutineCatalog.All.All(profile =>
                profile.DawnOffsets.Length >= 2 &&
                profile.DayOffsets.Length >= 2 &&
                profile.EveningOffsets.Length >= 2 &&
                profile.NightOffsets.Length >= 2);
        Check(npcRoutinesValid &&
            AmbientVillagerWanderBehaviour.ResolveSchedulePeriod(4.99f) == NpcRoutinePeriod.Night &&
            AmbientVillagerWanderBehaviour.ResolveSchedulePeriod(5f) == NpcRoutinePeriod.Dawn &&
            AmbientVillagerWanderBehaviour.ResolveSchedulePeriod(7.99f) == NpcRoutinePeriod.Dawn &&
            AmbientVillagerWanderBehaviour.ResolveSchedulePeriod(8f) == NpcRoutinePeriod.Day &&
            AmbientVillagerWanderBehaviour.ResolveSchedulePeriod(16.99f) == NpcRoutinePeriod.Day &&
            AmbientVillagerWanderBehaviour.ResolveSchedulePeriod(17f) == NpcRoutinePeriod.Evening &&
            AmbientVillagerWanderBehaviour.ResolveSchedulePeriod(19.99f) == NpcRoutinePeriod.Evening &&
            AmbientVillagerWanderBehaviour.ResolveSchedulePeriod(20f) == NpcRoutinePeriod.Night &&
            AmbientVillagerWanderBehaviour.ResolveSchedulePeriod(24f) == NpcRoutinePeriod.Night,
            "all_thirteen_npcs_have_unique_role_based_dawn_work_evening_and_night_routes");
        bool routineAnimationsValid = NpcRoutineCatalog.All.All(profile =>
            new[]
            {
                NpcRoutineCatalog.GetAmbientAnimation(profile, NpcRoutinePeriod.Dawn),
                NpcRoutineCatalog.GetAmbientAnimation(profile, NpcRoutinePeriod.Day),
                NpcRoutineCatalog.GetAmbientAnimation(profile, NpcRoutinePeriod.Evening),
                NpcRoutineCatalog.GetAmbientAnimation(profile, NpcRoutinePeriod.Night)
            }.All(clip => clip is "Idle" or "Work" or "Interact" or "Talk") &&
            NpcRoutineCatalog.GetAmbientAnimation(profile, NpcRoutinePeriod.Day) == "Work" &&
            NpcRoutineCatalog.GetAmbientAnimation(profile, NpcRoutinePeriod.Night) == "Idle");
        Check(routineAnimationsValid &&
            NpcRoutineCatalog.TryGet("npc.ember.marek", out NpcRoutineProfile? smith) &&
            smith is not null &&
            NpcRoutineCatalog.GetAmbientAnimation(smith, NpcRoutinePeriod.Dawn) == "Work" &&
            NpcRoutineCatalog.TryGet("npc.sahar", out NpcRoutineProfile? scholar) &&
            scholar is not null &&
            NpcRoutineCatalog.GetAmbientAnimation(scholar, NpcRoutinePeriod.Dawn) == "Interact" &&
            NpcRoutineCatalog.TryGet("npc.rami", out NpcRoutineProfile? hunter) &&
            hunter is not null &&
            NpcRoutineCatalog.GetAmbientAnimation(hunter, NpcRoutinePeriod.Dawn) == "Talk",
            "npc_profession_animations_switch_between_work_interact_talk_and_night_idle");

        if (npcRoutineIssues.Length > 0)
            GD.PushError("[EOTR][NPC_ROUTINE] " + string.Join(" | ", npcRoutineIssues));

        bool allRegionalQuestsLinked = GameCatalog.Regions.All(region =>
            GameCatalog.Quests.Values.Any(quest => quest.Objectives.Any(objective =>
                objective.SignalId == RegionalActivityCatalog.VillageProtectedFlag(region.Id))));
        Check(allRegionalQuestsLinked,
            "all_five_regional_side_quest_chains_include_their_village_protection_story_outcome");

        WorldSnapshot npcReactionWorldBefore = WorldService.Instance.Capture();
        RegionalNpcReaction? reactionProbe = RegionalNpcReactionCatalog.All.FirstOrDefault(
            reaction => reaction.RegionId == GameState.Instance.CurrentRegion);
        bool reactionHiddenBeforeOutcome = reactionProbe is not null &&
            !RegionalNpcReactionCatalog.TryGetCompletedReaction(
                reactionProbe.NpcId, out _);
        if (reactionProbe is not null)
        {
            WorldService.Instance.SetPersistentFlag(
                RegionalActivityCatalog.VillageProtectedFlag(reactionProbe.RegionId), true);
        }
        bool reactionAppearsAfterOutcome = reactionProbe is not null &&
            RegionalNpcReactionCatalog.TryGetCompletedReaction(
                reactionProbe.NpcId, out DialogueLine eventReaction) &&
            !string.IsNullOrWhiteSpace(eventReaction.Arabic) &&
            !string.IsNullOrWhiteSpace(eventReaction.English);
        bool reactionIsOneTime = reactionProbe is not null &&
            RegionalNpcReactionCatalog.MarkReactionSeen(reactionProbe.NpcId) &&
            !RegionalNpcReactionCatalog.TryGetCompletedReaction(reactionProbe.NpcId, out _);
        WorldService.Instance.Restore(npcReactionWorldBefore);
        Check(reactionHiddenBeforeOutcome && reactionAppearsAfterOutcome && reactionIsOneTime,
            "settlement_npc_epilogue_unlocks_after_protection_once_then_returns_to_normal_dialogue");

        RegionDifficultyProfile[] difficultyCurve = GameCatalog.Regions
            .Select(region => RegionPopulationCatalog.DifficultyFor(region.Id))
            .ToArray();
        bool difficultyEscalates = difficultyCurve.Length == 5 &&
            difficultyCurve.Zip(difficultyCurve.Skip(1),
                (left, right) => right.Health > left.Health &&
                    right.Damage > left.Damage && right.Movement >= left.Movement)
                .All(value => value);
        Check(difficultyEscalates &&
            difficultyCurve[0].Health == 1f &&
            difficultyCurve[^1].Health >= 1.6f,
            "regional_enemy_population_and_wave_pressure_scale_with_biome_progression");

        string[] dialogueGraphIssues = GameCatalog.GetDialogueGraphIssues();
        Check(dialogueGraphIssues.Length == 0,
            "all_bilingual_npc_dialogue_graphs_have_valid_entries_routes_conditions_and_effects");
        if (dialogueGraphIssues.Length > 0)
            GD.PushError("[EOTR][DIALOGUE] " + string.Join(" | ", dialogueGraphIssues));

        const string dialogueStoryFlag = "test.dialogue.story_flag_roundtrip";
        WorldService.Instance.SetPersistentFlag(dialogueStoryFlag, false);
        WorldService.Instance.SetPersistentFlag(dialogueStoryFlag, true);
        WorldSnapshot dialogueWorldSnapshot = WorldService.Instance.Capture();
        WorldService.Instance.SetPersistentFlag(dialogueStoryFlag, false);
        WorldService.Instance.Restore(dialogueWorldSnapshot);
        bool dialogueStoryFlagRestored =
            WorldService.Instance.HasPersistentFlag(dialogueStoryFlag);
        WorldService.Instance.SetPersistentFlag(dialogueStoryFlag, false);
        Check(dialogueStoryFlagRestored,
            "branching_dialogue_story_consequences_survive_world_snapshot_save_restore");

        WorldSnapshot discoveryWorldBefore = WorldService.Instance.Capture();
        QuestSnapshot discoveryQuestsBefore = QuestService.Instance.Capture();
        RegionDefinition? undiscoveredRegion = GameCatalog.Regions.FirstOrDefault(region =>
            !WorldService.Instance.IsRegionDiscovered(region.Id));
        MapLocationDefinition? undiscoveredLocation = GameCatalog.MapLocations.FirstOrDefault(location =>
            !WorldService.Instance.IsLocationDiscovered(location.Id));
        bool regionDiscoveryEventRaised = false;
        bool locationDiscoveryEventRaised = false;
        bool regionDiscoveryWasOneShot = false;
        bool locationDiscoveryWasOneShot = false;
        bool locationQuestSignalsWerePublished = false;

        if (undiscoveredRegion is not null)
        {
            Action<string> onRegionDiscovered = id =>
                regionDiscoveryEventRaised |= id == undiscoveredRegion.Id;
            WorldService.Instance.RegionDiscovered += onRegionDiscovered;
            bool firstRegionDiscovery = WorldService.Instance.DiscoverRegion(undiscoveredRegion.Id);
            bool duplicateRegionDiscovery = WorldService.Instance.DiscoverRegion(undiscoveredRegion.Id);
            WorldService.Instance.RegionDiscovered -= onRegionDiscovered;
            regionDiscoveryWasOneShot = firstRegionDiscovery && !duplicateRegionDiscovery;
        }

        if (undiscoveredLocation is not null)
        {
            string locationId = undiscoveredLocation.Id;
            int broadSignalBefore = QuestService.Instance.SignalHistory.GetValueOrDefault(
                "world.location_discovered");
            int specificSignalBefore = QuestService.Instance.SignalHistory.GetValueOrDefault(
                "world.location_discovered." + locationId);
            Action<string> onLocationDiscovered = id =>
                locationDiscoveryEventRaised |= id == locationId;
            WorldService.Instance.LocationDiscovered += onLocationDiscovered;
            bool firstLocationDiscovery = WorldService.Instance.DiscoverLocation(locationId);
            bool duplicateLocationDiscovery = WorldService.Instance.DiscoverLocation(locationId);
            WorldService.Instance.LocationDiscovered -= onLocationDiscovered;
            locationDiscoveryWasOneShot = firstLocationDiscovery && !duplicateLocationDiscovery;
            locationQuestSignalsWerePublished =
                QuestService.Instance.SignalHistory.GetValueOrDefault("world.location_discovered") ==
                    broadSignalBefore + 1 &&
                QuestService.Instance.SignalHistory.GetValueOrDefault(
                    "world.location_discovered." + locationId) == specificSignalBefore + 1;
        }

        WorldService.Instance.Restore(discoveryWorldBefore);
        QuestService.Instance.Restore(discoveryQuestsBefore);
        SaveService.Instance.RequestAutosave();
        Check(undiscoveredRegion is not null && regionDiscoveryWasOneShot && regionDiscoveryEventRaised,
            "unity_region_discovery_state_emits_one_region_discovered_event_and_persists_discovery");
        Check(undiscoveredLocation is not null && locationDiscoveryWasOneShot &&
            locationDiscoveryEventRaised && locationQuestSignalsWerePublished,
            "unity_world_map_discovery_trigger_emits_broad_and_location_specific_quest_signals_once");

        QuestSnapshot questSignalSnapshot = QuestService.Instance.Capture();
        const string questBusSignal = "test.quest_signal_bus.port_roundtrip";
        QuestSignalBus.Publish("", 9);
        QuestSignalBus.Publish(questBusSignal, 2);
        QuestSignalBus.Publish(questBusSignal, 0);
        bool questBusDelivered =
            QuestService.Instance.SignalHistory.GetValueOrDefault(questBusSignal) == 2;
        QuestSnapshot questBusSavedSnapshot = QuestService.Instance.Capture();
        QuestService.Instance.Restore(questSignalSnapshot);
        QuestService.Instance.Restore(questBusSavedSnapshot);
        bool questBusHistoryRestored =
            QuestService.Instance.SignalHistory.GetValueOrDefault(questBusSignal) == 2;
        QuestService.Instance.Restore(questSignalSnapshot);
        Check(questBusDelivered && questBusHistoryRestored,
            "unity_quest_signal_bus_publish_routes_through_quest_service_and_survives_snapshot_restore");

        Check(Actors.TransformationCinematicDirector.HasFourDistinctProfiles(),
            "four_transformations_have_distinct_cinematic_camera_energy_and_particle_profiles");
        Check(NarrativeChoiceCatalog.Validate(out string narrativeChoiceFailure) &&
            NarrativeChoiceCatalog.Choices.Count == 5,
            "five_regional_narrative_choices_are_bilingual_and_linked_to_the_current_npc_quest_catalog");
        Check(CampaignConsequenceCatalog.Validate(out string campaignConsequenceFailure) &&
            TestCampaignChoiceRoutes(),
            "five_regional_decisions_resolve_to_restoration_balance_and_containment_endings_only_when_complete");
        Check(TestNarrativeChoiceSnapshotPersistence(),
            "regional_campaign_choices_restore_only_after_their_unlocking_story_quest_and_remain_in_the_journal");

        bool campaignChapterCatalogueValid =
            CampaignChapterJournal.Validate(out string[] campaignChapterIssues) &&
            CampaignChapterJournal.Chapters.Count == GameCatalog.Regions.Count &&
            CampaignChapterJournal.Chapters.Select(chapter => chapter.RegionId)
                .SequenceEqual(GameCatalog.Regions.Select(region => region.Id));
        IReadOnlyList<string> arabicCampaignJournal =
            CampaignChapterJournal.BuildJournalLines(QuestService.Instance, english: false);
        IReadOnlyList<string> englishCampaignJournal =
            CampaignChapterJournal.BuildJournalLines(QuestService.Instance, english: true);
        bool campaignJournalBilingualAndConnected =
            arabicCampaignJournal.FirstOrDefault()?.Contains("الحملة الرئيسية") == true &&
            englishCampaignJournal.FirstOrDefault()?.Contains("MAIN CAMPAIGN") == true &&
            arabicCampaignJournal.Any(line => line.Contains("المهمة الرئيسية")) &&
            englishCampaignJournal.Any(line => line.Contains("Main quest:")) &&
            arabicCampaignJournal.Any(line => line.Contains("زعيم المنطقة")) &&
            englishCampaignJournal.Any(line => line.Contains("Regional boss:")) &&
            arabicCampaignJournal.Any(line => line.Contains("القرار الدائم")) &&
            englishCampaignJournal.Any(line => line.Contains("Permanent decision:")) &&
            arabicCampaignJournal.Any(line => line.Contains("بوابة المنطقة التالية")) &&
            englishCampaignJournal.Any(line => line.Contains("Next region gate:"));
        Check(campaignChapterCatalogueValid && campaignJournalBilingualAndConnected,
            "five_main_campaign_chapters_show_bilingual_quest_boss_permanent_decision_and_next_gate_progress");
        if (campaignChapterIssues.Length > 0)
            GD.PushError("[EOTR][CAMPAIGN_CHAPTER] " + string.Join(" | ", campaignChapterIssues));

        bool campaignWorldConsequencesValid =
            CampaignChoiceWorldConsequenceComposer.Validate(out string[] consequenceIssues) &&
            CampaignChoiceWorldConsequenceComposer.ChoiceIds.Count ==
                NarrativeChoiceCatalog.Choices.Count;
        Check(campaignWorldConsequencesValid,
            "all_five_permanent_story_decisions_have_unique_mobile_pbr_world_landmark_anchors");
        if (consequenceIssues.Length > 0)
            GD.PushError("[EOTR][CAMPAIGN_WORLD] " + string.Join(" | ", consequenceIssues));

        Check(TestCampaignHudObjectives(),
            "campaign_hud_tracks_collect_quest_boss_choice_gate_and_sealed_final_boss_as_next_actions");

        AudioManager? audioManager = AudioManager.Instance;
        Check(audioManager is not null &&
            audioManager.HasProceduralAudio &&
            audioManager.ProceduralAudioReady &&
            audioManager.AvailableCueCount == 45 &&
            audioManager.HasCue("ending_restoration") &&
            audioManager.HasCue("ending_balance") &&
            audioManager.HasCue("ending_containment") &&
            AudioManager.IsSupportedCue("ending_restoration") &&
            AudioManager.IsSupportedCue("ending_balance") &&
            AudioManager.IsSupportedCue("ending_containment") &&
            audioManager.HasCue("transform_rift_awakening") &&
            audioManager.HasCue("transform_wildheart") &&
            audioManager.HasCue("transform_astral") &&
            audioManager.HasCue("transform_sovereign") &&
            audioManager.HasCue("transform_reveal_rift_awakening") &&
            audioManager.HasCue("transform_reveal_wildheart") &&
            audioManager.HasCue("transform_reveal_astral") &&
            audioManager.HasCue("transform_reveal_sovereign") &&
            AudioManager.IsSupportedCue("footstep_grass") &&
            AudioManager.IsSupportedCue("footstep_stone") &&
            AudioManager.IsSupportedCue("footstep_wood") &&
            AudioManager.IsSupportedCue("footstep_snow") &&
            AudioManager.IsSupportedCue("footstep_mud") &&
            AudioManager.IsSupportedCue("footstep_ash") &&
            AudioManager.IsSupportedCue("dialogue_advance") &&
            AudioManager.IsSupportedCue("dialogue_reveal") &&
            AudioManager.IsSupportedCue("transformation") &&
            AudioManager.IsSupportedCue("boss_telegraph") &&
            AudioManager.IsSupportedCue("weather_rain") &&
            AudioManager.IsSupportedCue("weather_snow") &&
            AudioManager.IsSupportedCue("weather_blizzard") &&
            AudioManager.IsSupportedCue("weather_ash") &&
            AudioManager.IsSupportedCue("weather_rift_storm") &&
            AudioManager.IsSupportedCue("weather_eclipse") &&
            AudioManager.IsSupportedCue("weather_fog") &&
            AudioManager.IsSupportedCue("weather_toxic_mist") &&
            AudioManager.IsSupportedCue("weather_wind") &&
            AudioManager.IsSupportedCue("weather_heat_haze") &&
            AudioManager.IsSupportedCue("weather_clear"),
            "original_procedural_audio_engine_builds_adaptive_score_with_separate_dialogue_cue_channel");
        Check(audioManager is not null &&
            audioManager.SpatialVoicePoolSize == 12 &&
            audioManager.AvailableSpatialCueCount == audioManager.AvailableCueCount &&
            audioManager.PlaySpatialCue("hit", GameState.Instance.PlayerPosition, .4f),
            "android_spatial_audio_uses_cached_16bit_wav_cues_and_a_bounded_3d_voice_pool");
        Check(audioManager is not null &&
            audioManager.PlaySpatialCue(
                "dialogue_reveal", GameState.Instance.PlayerPosition, .35f,
                maxDistance: 22f, bus: "Dialogue"),
            "spatial_npc_dialogue_keeps_its_independent_dialogue_bus");
        var acousticProbeParent = new Node3D { Name = "AudioAcceptanceProbeParent" };
        AddChild(acousticProbeParent);
        Vector3 acousticProbeCenter = new(4.5f, 2.1f, -3.2f);
        Area3D? acousticProbe = audioManager?.CreateInteriorReverbZone(
            acousticProbeParent, acousticProbeCenter, new Vector3(4f, 2.5f, 3f),
            wetAmount: .3f, uniformity: .7f, zoneName: "AudioAcceptanceProbeZone");
        bool acousticZoneReady = acousticProbe is not null &&
            acousticProbe.IsInsideTree() &&
            acousticProbe.Name == "AudioAcceptanceProbeZone" &&
            acousticProbe.ReverbBusEnabled &&
            acousticProbe.ReverbBusName == "InteriorReverb" &&
            acousticProbe.Position.DistanceTo(acousticProbeParent.ToLocal(acousticProbeCenter)) < .001f &&
            acousticProbe.GetChildCount() == 1 &&
            acousticProbe.GetChild(0) is CollisionShape3D acousticShape &&
            acousticShape.Shape is BoxShape3D acousticBox &&
            acousticBox.Size.DistanceTo(new Vector3(4f, 2.5f, 3f)) < .001f;
        Check(acousticZoneReady,
            "interior_reverb_zone_enters_tree_with_local_transform_and_box_volume");
        acousticProbeParent.QueueFree();

        ArrayOccluder3D mireOcclusionProbe = WorldBuilder.BuildDrownedMireInteriorOccluder();
        Check(ProjectSettings.GetSetting(
                "rendering/occlusion_culling/use_occlusion_culling").AsBool() &&
            mireOcclusionProbe.Vertices.Length == 240 &&
            mireOcclusionProbe.Indices.Length == 360 &&
            WorldBuilder.HasClearDrownedMireDoorAndWindowOpenings(mireOcclusionProbe),
            "android_static_occlusion_uses_one_60_panel_array_without_sealing_hut_doors_or_windows");
        mireOcclusionProbe.Dispose();

        bool mirroredMireChunkPaths =
            RegionSceneCatalog.TryGetChunkScenePath(
                "drowned_mire", 1, 1, out string villageLeftChunk) &&
            villageLeftChunk.EndsWith("_Chunk_X1_Y2.tscn", StringComparison.Ordinal) &&
            RegionSceneCatalog.TryGetChunkScenePath(
                "drowned_mire", 3, 3, out string reedwaterFarChunk) &&
            reedwaterFarChunk.EndsWith("_Chunk_X3_Y0.tscn", StringComparison.Ordinal) &&
            RegionSceneCatalog.GetSourceBlenderCellY(0) == 3 &&
            RegionSceneCatalog.GetSourceBlenderCellY(3) == 0;
        Check(mirroredMireChunkPaths,
            "blender_positive_y_chunk_rows_are_mirrored_to_negative_godot_z_streaming_rows");

        Vector2I[] mireCellKeys =
        [
            new(1, 1), new(2, 1), new(3, 2), new(3, 3)
        ];
        var mireRegionSpace = new Node3D { Name = "MireRegionCoordinateProbe" };
        AddChild(mireRegionSpace);
        var mireProbeChunks = new Dictionary<Vector2I, Node3D>();
        int totalBoundMireCaches = 0;
        int totalBoundMireStations = 0;
        foreach (Vector2I cellKey in mireCellKeys)
        {
            Vector2 cellCenter = RegionalEnvironmentChunkStreamer.GetCellCenter(
                cellKey.X, cellKey.Y);
            var chunk = new Node3D
            {
                Name = $"MireMergedChunkProbe_{cellKey.X}_{cellKey.Y}",
                Position = new Vector3(cellCenter.X, 0f, cellCenter.Y)
            };
            mireRegionSpace.AddChild(chunk);
            mireProbeChunks[cellKey] = chunk;

            DrownedMireHutBindingSummary summary =
                DrownedMireHutGameplayComposer.BindChunk(
                    chunk, mireRegionSpace, "drowned_mire", cellKey.X, cellKey.Y);
            GD.Print(
                $"[EOTR][MIRE_ACCEPT] cell={cellKey}, regionInTree={mireRegionSpace.IsInsideTree()}, " +
                $"chunkInTree={chunk.IsInsideTree()}, globalOrigin={chunk.GlobalPosition}, " +
                $"caches={summary.TreasureCaches}, stations={summary.CraftingStations}.");
            totalBoundMireCaches += summary.TreasureCaches;
            totalBoundMireStations += summary.CraftingStations;
        }

        WorldInteractable[] boundMireCaches = mireProbeChunks.Values
            .SelectMany(chunk => chunk.GetChildren().OfType<WorldInteractable>())
            .Where(interactable => interactable.Kind == WorldInteractable.InteractableKind.Chest)
            .ToArray();
        string[] expectedMireCacheIds = DrownedMireHutGameplayComposer.GetStableCacheIds();
        bool allMireCachesBound = totalBoundMireCaches == 10 &&
            boundMireCaches.Length == 10 &&
            boundMireCaches.Select(cache => cache.Identifier)
                .Distinct(StringComparer.Ordinal).Count() == 10 &&
            boundMireCaches.All(cache =>
                GameCatalog.Items.ContainsKey(cache.ItemId) &&
                GameCatalog.Items.ContainsKey(cache.BonusItemId)) &&
            expectedMireCacheIds.All(id => boundMireCaches.Any(cache => cache.Identifier == id));

        bool mireCachePositionsCorrect = true;
        for (int cacheIndex = 0; cacheIndex < expectedMireCacheIds.Length; cacheIndex++)
        {
            Vector3 regionPosition =
                DrownedMireHutGameplayComposer.GetChestRegionPosition(cacheIndex);
            Vector3 expectedGlobalPosition = mireRegionSpace.ToGlobal(regionPosition);
            Vector2I expectedCell = DrownedMireHutGameplayComposer.GetChestCellKey(cacheIndex);
            WorldInteractable? cache = boundMireCaches.SingleOrDefault(
                item => item.Identifier == expectedMireCacheIds[cacheIndex]);
            bool cachePositionMatches =
                cache is not null &&
                mireProbeChunks.TryGetValue(expectedCell, out Node3D? expectedParent) &&
                cache.GetParent() == expectedParent &&
                cache.GlobalPosition.DistanceTo(expectedGlobalPosition) < .02f;
            if (!cachePositionMatches)
                GD.PrintErr(
                    $"[EOTR][MIRE_ACCEPT] cache={expectedMireCacheIds[cacheIndex]}, " +
                    $"key={expectedCell}, found={cache is not null}, " +
                    $"actual={(cache is null ? Vector3.Zero : cache.GlobalPosition)}, " +
                    $"expected={expectedGlobalPosition}, " +
                    $"parent={(cache?.GetParent()?.Name.ToString() ?? "null")}.");
            mireCachePositionsCorrect &= cachePositionMatches;
        }

        Node3D firstVillageChunk = mireProbeChunks[new Vector2I(1, 1)];
        WorldInteractable? mireCraftingStation =
            firstVillageChunk.GetNodeOrNull<WorldInteractable>("MireHutCraftingStationInteraction");
        Vector3 workTableRegionPosition =
            DrownedMireHutGameplayComposer.GetWorkTableRegionPosition();
        bool mireCraftingStationBound = totalBoundMireStations == 1 &&
            mireCraftingStation is not null &&
            mireCraftingStation.Kind == WorldInteractable.InteractableKind.CraftingStation &&
            mireCraftingStation.GlobalPosition.DistanceTo(
                mireRegionSpace.ToGlobal(workTableRegionPosition)) < .02f;

        WorldObjectSnapshot mireWorldBeforeRebind = WorldPersistentState.Instance.Capture();
        const string mirePersistentCacheId = "cache.drowned_mire.village.0";
        WorldPersistentState.Instance.MarkCacheOpened(mirePersistentCacheId);
        Vector2 firstCellCenter = RegionalEnvironmentChunkStreamer.GetCellCenter(1, 1);
        var mireReloadProbeChunk = new Node3D
        {
            Name = "MireMergedCacheReloadProbe",
            Position = new Vector3(firstCellCenter.X, 0f, firstCellCenter.Y)
        };
        mireRegionSpace.AddChild(mireReloadProbeChunk);
        DrownedMireHutBindingSummary reloadedMireBinding =
            DrownedMireHutGameplayComposer.BindChunk(
                mireReloadProbeChunk, mireRegionSpace, "drowned_mire", 1, 1);
        WorldInteractable? reloadedMireCache =
            mireReloadProbeChunk.GetNodeOrNull<WorldInteractable>(
                "MireTreasureCacheInteraction_00");
        CollisionShape3D? reloadedMireHitbox =
            reloadedMireCache?.GetNodeOrNull<CollisionShape3D>("InteractionShape");
        bool mireOpenedStateRestored = reloadedMireBinding.TreasureCaches == 3 &&
            reloadedMireCache is not null &&
            !reloadedMireCache.CanInteract(null!) &&
            reloadedMireHitbox is not null && reloadedMireHitbox.Disabled;

        var cacheFxProbe = new WorldInteractable
        {
            Name = "CacheOpenFeedbackAcceptanceProbe",
            Kind = WorldInteractable.InteractableKind.Chest
        };
        mireRegionSpace.AddChild(cacheFxProbe);
        bool cacheOpenFeedbackCreated =
            DrownedMireHutGameplayComposer.CreateCacheOpenFeedback(cacheFxProbe);
        GpuParticles3D? cacheSparkBurst =
            cacheFxProbe.GetNodeOrNull<GpuParticles3D>("CacheOpenSparkBurst");
        OmniLight3D? cacheGoldGlow =
            cacheFxProbe.GetNodeOrNull<OmniLight3D>("CacheOpenGoldGlow");
        bool cacheFeedbackBounded =
            cacheOpenFeedbackCreated &&
            cacheSparkBurst is not null &&
            cacheSparkBurst.Amount == 14 &&
            cacheSparkBurst.OneShot &&
            cacheSparkBurst.Lifetime <= .6f &&
            cacheGoldGlow is not null &&
            cacheGoldGlow.LightEnergy > 0f &&
            !cacheGoldGlow.ShadowEnabled;
        cacheFxProbe.QueueFree();

        WorldPersistentState.Instance.Restore(mireWorldBeforeRebind);
        GD.Print(
            $"[EOTR][MIRE_ACCEPT] totals: caches={totalBoundMireCaches}, " +
            $"boundNodes={boundMireCaches.Length}, positions={mireCachePositionsCorrect}, " +
            $"stations={totalBoundMireStations}/{mireCraftingStationBound}, " +
            $"openedRestore={mireOpenedStateRestored}.");
        mireRegionSpace.QueueFree();

        Check(allMireCachesBound && mireCachePositionsCorrect &&
            mireCraftingStationBound && mireOpenedStateRestored,
            "ten_blender_hut_chests_and_original_worktable_bind_at_exact_merged_fbx_positions_and_restore_saved_open_state");
        Check(cacheFeedbackBounded,
            "cache_open_uses_a_bounded_gpu_gold_burst_and_non_shadowing_fading_omni_light");

        Check(new[]
            {
                "footstep_grass", "footstep_stone", "footstep_wood",
                "footstep_snow", "footstep_mud", "footstep_ash"
            }.All(AudioManager.IsSupportedCue) &&
            PlayerCharacter.ResolveFootstepCue("verdant_reach", Vector3.Zero) == "footstep_grass" &&
            PlayerCharacter.ResolveFootstepCue("ember_scar", Vector3.Zero) == "footstep_ash" &&
            PlayerCharacter.ResolveFootstepCue("frostveil", Vector3.Zero) == "footstep_snow" &&
            PlayerCharacter.ResolveFootstepCue("hollow_citadel", Vector3.Zero) == "footstep_stone" &&
            PlayerCharacter.ResolveFootstepCue("drowned_mire", Vector3.Zero) == "footstep_mud" &&
            PlayerCharacter.ComputeFootstepInterval(8.5f, 5.2f, 8.5f) <
                PlayerCharacter.ComputeFootstepInterval(5.2f, 5.2f, 8.5f) &&
            PlayerCharacter.ComputeFootstepHapticIntensity("footstep_stone") >
                PlayerCharacter.ComputeFootstepHapticIntensity("footstep_grass") &&
            PlayerCharacter.ComputeFootstepHapticIntensity("unknown") == 0f,
            "six_surface_footsteps_use_region_materials_speed_scaled_cadence_and_opt_in_haptics");

        int activeSfxBeforeDialogueCue = audioManager?.ActiveSoundVoices ?? 0;
        audioManager?.PlayDialogueCue("dialogue_reveal", .5f);
        Check(audioManager is not null &&
            audioManager.ActiveDialogueVoices == 1 &&
            audioManager.ActiveSoundVoices == activeSfxBeforeDialogueCue,
            "dialogue_one_shots_use_an_independent_voice_pool_not_the_sfx_pool");

        var audioSettingsProbe = new GameState
        {
            MasterVolume = .31f,
            MusicVolume = .42f,
            DialogueVolume = .53f,
            EffectsVolume = .64f,
            AmbienceVolume = .75f
        };
        PlayerSnapshot audioSettingsSnapshot = audioSettingsProbe.Capture();
        audioSettingsProbe.DialogueVolume = 0f;
        audioSettingsProbe.Restore(audioSettingsSnapshot);
        bool audioChannelsPersist =
            Math.Abs(audioSettingsProbe.MasterVolume - .31f) < .001f &&
            Math.Abs(audioSettingsProbe.MusicVolume - .42f) < .001f &&
            Math.Abs(audioSettingsProbe.DialogueVolume - .53f) < .001f &&
            Math.Abs(audioSettingsProbe.EffectsVolume - .64f) < .001f &&
            Math.Abs(audioSettingsProbe.AmbienceVolume - .75f) < .001f;
        audioSettingsProbe.Free();
        Check(audioChannelsPersist,
            "master_music_dialogue_sfx_and_ambience_settings_survive_player_snapshot_round_trip");

        Check(new[] { "menu", "opening", "explore", "dialogue", "combat", "boss", "transformation" }
            .All(AudioManager.IsSupportedMusicState),
            "adaptive_music_supports_every_presentation_and_gameplay_state");

        string[] musicRegionIds =
        [
            "verdant_reach", "ember_scar", "frostveil", "drowned_mire", "hollow_citadel"
        ];
        int[] musicTempos = musicRegionIds
            .Select(AudioManager.GetRegionalMusicTempo).ToArray();
        string[] harmonicPaths = musicRegionIds.Select(region =>
        {
            string roots = string.Join(",", Enumerable.Range(0, 4)
                .Select(index => AudioManager.GetRegionalChordRootOffset(region, index)));
            string voicing = string.Join(",", Enumerable.Range(0, 4)
                .Select(index => AudioManager.GetRegionalChordToneOffset(region, index)));
            return roots + "|" + voicing;
        }).ToArray();
        string[] melodicContours = musicRegionIds.Select(region =>
            string.Join(",", Enumerable.Range(0, 8)
                .Select(index => AudioManager.GetRegionalMotifDegree(region, index))))
            .ToArray();
        string[] leadPhrases = musicRegionIds.Select(region =>
            string.Join(",", Enumerable.Range(0, 8)
                .Select(index => AudioManager.GetRegionalLeadDegree(region, index))))
            .ToArray();
        int[] leadGateMasks = musicRegionIds
            .Select(AudioManager.GetRegionalLeadGateMask).ToArray();
        float[] leadDecays = musicRegionIds
            .Select(AudioManager.GetRegionalLeadDecay).ToArray();
        bool regionalLeadLayerDistinct = leadPhrases.Distinct(StringComparer.Ordinal).Count() == 5 &&
            leadGateMasks.Distinct().Count() == 5 &&
            leadDecays.Distinct().Count() == 5 &&
            musicRegionIds.All(region =>
            {
                int mask = AudioManager.GetRegionalLeadGateMask(region);
                int activeNotes = Convert.ToString(mask, 2).Count(bit => bit == '1');
                return activeNotes is >= 4 and <= 7 &&
                    AudioManager.GetRegionalLeadAccent(region, 0) > .5f &&
                    AudioManager.GetRegionalLeadDecay(region) is >= 2f and <= 6f;
            });
        bool allRegionsHaveDistinctMusic =
            musicTempos.Distinct().Count() == 5 &&
            harmonicPaths.Distinct(StringComparer.Ordinal).Count() == 5 &&
            melodicContours.Distinct(StringComparer.Ordinal).Count() == 5 &&
            regionalLeadLayerDistinct &&
            musicRegionIds.All(region =>
                AudioManager.GetRegionalMotifAccent(region, 0) > .5f &&
                AudioManager.GetRegionalBassAccent(region, 0) > .5f) &&
            AudioManager.GetRegionalChordRootOffset("verdant_reach", -1) ==
                AudioManager.GetRegionalChordRootOffset("verdant_reach", 3);
        Check(allRegionsHaveDistinctMusic,
            "five_world_regions_have_distinct_procedural_music_tempo_harmony_melody_lead_gates_and_bass_signatures");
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
        bool lowConfigured =
            MobilePerformanceProfile.ConfigurePreset(performanceProfileProbe, "low") &&
            performanceProfileProbe.QualityPreset == "low" &&
            Math.Abs(performanceProfileProbe.RenderScale - .68f) < .001f &&
            !performanceProfileProbe.ShadowsEnabled &&
            performanceProfileProbe.ShadowQuality == 0 &&
            performanceProfileProbe.AntiAliasingMode == 0;
        bool mediumConfigured =
            MobilePerformanceProfile.ConfigurePreset(performanceProfileProbe, "medium") &&
            performanceProfileProbe.QualityPreset == "medium" &&
            Math.Abs(performanceProfileProbe.RenderScale - .82f) < .001f &&
            performanceProfileProbe.ShadowsEnabled &&
            performanceProfileProbe.ShadowQuality == 1 &&
            performanceProfileProbe.AntiAliasingMode == 1;
        bool highConfigured =
            MobilePerformanceProfile.ConfigurePreset(performanceProfileProbe, "high") &&
            Math.Abs(performanceProfileProbe.RenderScale - .94f) < .001f &&
            performanceProfileProbe.ShadowQuality == 1 &&
            performanceProfileProbe.AntiAliasingMode == 2 &&
            performanceProfileProbe.AnisotropicFilteringLevel == 3 &&
            performanceProfileProbe.TargetFrameRate == 90;
        bool ultraConfigured =
            MobilePerformanceProfile.ConfigurePreset(performanceProfileProbe, "ultra") &&
            Math.Abs(performanceProfileProbe.RenderScale - 1f) < .001f &&
            performanceProfileProbe.ShadowQuality == 2 &&
            performanceProfileProbe.AntiAliasingMode == 3 &&
            performanceProfileProbe.AnisotropicFilteringLevel == 4 &&
            performanceProfileProbe.TargetFrameRate == 90;
        bool legacyAliasesPreserved =
            MobilePerformanceProfile.ConfigurePreset(performanceProfileProbe, "performance") &&
            performanceProfileProbe.QualityPreset == "low" &&
            MobilePerformanceProfile.ConfigurePreset(performanceProfileProbe, "balanced") &&
            performanceProfileProbe.QualityPreset == "medium";
        bool invalidPresetRejected =
            !MobilePerformanceProfile.ConfigurePreset(performanceProfileProbe, "cinematic");
        performanceProfileProbe.Free();
        Check(lowConfigured && mediumConfigured && highConfigured && ultraConfigured &&
            legacyAliasesPreserved && invalidPresetRejected,
            "four_mobile_quality_tiers_apply_distinct_render_shadow_aa_texture_and_anisotropic_profiles_and_preserve_fps_cap");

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
        Rect2 phoneSafeArea = UI.PremiumCanvasUIFactory.CalculateSafeAreaRect(
            new Rect2I(60, 30, 2280, 1020),
            new Vector2I(2400, 1080),
            new Vector2(1920, 864));
        Rect2 tabletSafeArea = UI.PremiumCanvasUIFactory.CalculateSafeAreaRect(
            new Rect2I(0, 32, 2560, 1536),
            new Vector2I(2560, 1600),
            new Vector2(1600, 1000));
        Rect2 invalidSafeArea = UI.PremiumCanvasUIFactory.CalculateSafeAreaRect(
            new Rect2I(0, 0, 0, 0),
            new Vector2I(0, 0),
            new Vector2(1600, 900));
        bool safeAreaScalesPhysicalPixels =
            phoneSafeArea.Position.DistanceTo(new Vector2(48, 24)) < .01f &&
            phoneSafeArea.Size.DistanceTo(new Vector2(1824, 816)) < .01f &&
            tabletSafeArea.Position.DistanceTo(new Vector2(0, 20)) < .01f &&
            tabletSafeArea.Size.DistanceTo(new Vector2(1600, 960)) < .01f &&
            invalidSafeArea.Position == Vector2.Zero &&
            invalidSafeArea.Size == new Vector2(1600, 900);
        Check(safeAreaScalesPhysicalPixels,
            "android_safe_area_maps_physical_notch_pixels_to_phone_and_tablet_viewports");

        UI.SafeAreaLayoutController? safeAreaLayout =
            factoryRoot.GetNodeOrNull<UI.SafeAreaLayoutController>("SafeAreaLayoutController");
        safeAreaLayout?.RefreshNow();
        Check(factoryCanvas.Layer == 4 && factoryRoot.GetParent() == factoryCanvas &&
            safeArea.GetParent() == factoryRoot &&
            safeAreaLayout is not null &&
            safeAreaLayout.IsConfigured &&
            safeAreaLayout.IsMonitoringDisplayChanges &&
            safeAreaLayout.RefreshCount >= 2,
            "premium_ui_factory_builds_canvas_with_live_resize_and_focus_safe_area_controller");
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

        float foliageFadeInside = World.RegionalWeatherFx.ComputeCameraFoliageFadeAlpha(0f, 1.4f, .9f, .84f);
        float foliageFadeNear = World.RegionalWeatherFx.ComputeCameraFoliageFadeAlpha(1.8f, 1.4f, .9f, .84f);
        float foliageFadeOutside = World.RegionalWeatherFx.ComputeCameraFoliageFadeAlpha(3f, 1.4f, .9f, .84f);
        float foliageFadeDisabled = World.RegionalWeatherFx.ComputeCameraFoliageFadeAlpha(0f, 1.4f, .9f, 0f);
        Check(foliageFadeInside < foliageFadeNear &&
            foliageFadeNear < foliageFadeOutside &&
            Math.Abs(foliageFadeOutside - 1f) < .001f &&
            Math.Abs(foliageFadeDisabled - 1f) < .001f,
            "camera_adjacent_foliage_fades_smoothly_without_disabling_distant_canopies");

        WeatherSurfaceState clearSurface = WorldAtmosphere.ResolveWeatherSurfaceState("clear");
        WeatherSurfaceState rainSurface = WorldAtmosphere.ResolveWeatherSurfaceState("rain");
        WeatherSurfaceState snowSurface = WorldAtmosphere.ResolveWeatherSurfaceState("snow", "frostveil");
        WeatherSurfaceState blizzardSurface = WorldAtmosphere.ResolveWeatherSurfaceState("blizzard", "frostveil");
        WeatherSurfaceState emberAsh = WorldAtmosphere.ResolveWeatherSurfaceState("volcanic_ash", "ember_scar");
        WeatherSurfaceState verdantAsh = WorldAtmosphere.ResolveWeatherSurfaceState("volcanic_ash", "verdant_reach");
        WeatherSurfaceState stormSurface = WorldAtmosphere.ResolveWeatherSurfaceState("rift_storm");
        WeatherSurfaceState rainTransition = WorldAtmosphere.SmoothWeatherSurfaceState(
            clearSurface, rainSurface, .25f);
        Check(rainSurface.Wetness > clearSurface.Wetness &&
            rainSurface.WaterDisturbance > clearSurface.WaterDisturbance &&
            snowSurface.SnowCoverage > .5f &&
            blizzardSurface.SnowCoverage > snowSurface.SnowCoverage &&
            emberAsh.AshCoverage > .8f && verdantAsh.AshCoverage < emberAsh.AshCoverage &&
            stormSurface.WaterDisturbance > rainSurface.WaterDisturbance &&
            rainTransition.Wetness > clearSurface.Wetness &&
            rainTransition.Wetness < rainSurface.Wetness,
            "rain_snow_ash_and_rift_storm_drive_distinct_smoothed_mobile_surface_states");

        float clearCloud = WorldAtmosphere.GetTargetCloudCoverage("clear");
        float rainCloud = WorldAtmosphere.GetTargetCloudCoverage("rain");
        float firstBlend = WorldAtmosphere.SmoothWeatherParameter(clearCloud, rainCloud, .25f);
        float secondBlend = WorldAtmosphere.SmoothWeatherParameter(firstBlend, rainCloud, .25f);
        float settledBlend = secondBlend;
        // Simulate ordinary rendered frames. A single long delta is intentionally
        // clamped after Android resume so it cannot snap the entire atmosphere.
        for (int frame = 0; frame < 300; frame++)
            settledBlend = WorldAtmosphere.SmoothWeatherParameter(
                settledBlend, rainCloud, 1f / 60f);

        float fogTarget = WorldAtmosphere.GetTargetWeatherFogMultiplier("fog");
        float fogFirstBlend = WorldAtmosphere.SmoothWeatherParameter(1f, fogTarget, .25f);
        Check(clearCloud < firstBlend && firstBlend < secondBlend &&
            secondBlend < rainCloud && Math.Abs(settledBlend - rainCloud) < .0015f &&
            fogFirstBlend > 1f && fogFirstBlend < fogTarget &&
            WorldAtmosphere.SmoothWeatherParameter(1f, fogTarget, 10f) < fogTarget &&
            WorldAtmosphere.GetTargetCloudCoverage("rift_storm") >
                WorldAtmosphere.GetTargetCloudCoverage("rain"),
            "weather_cloud_and_fog_profiles_transition_smoothly_without_visual_pops");
        bool lightingCatalogValid = RegionalLightingCatalog.Validate(out string[] lightingIssues) &&
            RegionalLightingCatalog.All.Count == 5 &&
            RegionalLightingCatalog.Get("verdant_reach").DaySunColor !=
                RegionalLightingCatalog.Get("frostveil").DaySunColor;
        float clearSun = RegionalLightingCatalog.GetWeatherSunVisibility("clear");
        float rainSun = RegionalLightingCatalog.GetWeatherSunVisibility("rain");
        float stormSun = RegionalLightingCatalog.GetWeatherSunVisibility("rift_storm");
        float eclipseSun = RegionalLightingCatalog.GetWeatherSunVisibility("eclipse");
        Color[] dialogueRegionAccents = RegionalLightingCatalog.All
            .Select(profile => NpcDialogueController.ResolveDialogueRegionAccent(profile.RegionId))
            .ToArray();
        bool dialogueRegionAccentsUnique = dialogueRegionAccents.Distinct().Count() == 5;
        Check(dialogueRegionAccentsUnique,
            "npc_dialogue_panel_portrait_and_speaker_accents_follow_all_five_regions");
        Check(lightingCatalogValid && clearSun > rainSun && rainSun > stormSun &&
            stormSun > eclipseSun && eclipseSun >= .1f &&
            WorldAtmosphere.SmoothWeatherParameter(clearSun, stormSun, .25f) < clearSun,
            "five_regions_have_distinct_dynamic_sun_tints_and_weather_dims_direct_sunlight_smoothly");
        if (lightingIssues.Length > 0)
            GD.PushError("[EOTR][REGIONAL_LIGHTING] " + string.Join(" | ", lightingIssues));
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

        var numericResourceProbe = new GameState
        {
            MaxHealth = 100f,
            Health = 65f,
            MaxEnergy = 100f,
            Energy = 40f,
            MaxStamina = 100f,
            Stamina = 70f
        };
        bool nonFiniteMutationsRejected =
            !numericResourceProbe.SpendEnergy(float.NaN) &&
            !numericResourceProbe.SpendEnergy(float.PositiveInfinity) &&
            !numericResourceProbe.SpendEnergy(float.NegativeInfinity) &&
            !numericResourceProbe.SpendStamina(float.NaN) &&
            !numericResourceProbe.SpendStamina(float.PositiveInfinity);
        numericResourceProbe.RestoreEnergy(float.NaN);
        numericResourceProbe.RestoreEnergy(float.PositiveInfinity);
        numericResourceProbe.Heal(float.NaN);
        numericResourceProbe.ApplyDamage(float.PositiveInfinity);
        numericResourceProbe.Health = float.NaN;
        numericResourceProbe.MaxEnergy = float.PositiveInfinity;
        numericResourceProbe.Energy = float.NaN;
        numericResourceProbe.MaxStamina = float.NegativeInfinity;
        numericResourceProbe.Stamina = float.PositiveInfinity;
        Check(nonFiniteMutationsRejected &&
            Mathf.IsEqualApprox(numericResourceProbe.Health, 65f) &&
            Mathf.IsEqualApprox(numericResourceProbe.MaxEnergy, 100f) &&
            Mathf.IsEqualApprox(numericResourceProbe.Energy, 40f) &&
            Mathf.IsEqualApprox(numericResourceProbe.MaxStamina, 100f) &&
            Mathf.IsEqualApprox(numericResourceProbe.Stamina, 70f),
            "unity_energy_stamina_and_health_numeric_safety_rejects_nan_and_infinity");
        numericResourceProbe.SetMaximumEnergy(200f);
        bool energyMaximumPreservesRatio =
            Mathf.IsEqualApprox(numericResourceProbe.MaxEnergy, 200f) &&
            Mathf.IsEqualApprox(numericResourceProbe.Energy, 80f) &&
            Mathf.IsEqualApprox(numericResourceProbe.NormalizedEnergy, .4f);
        numericResourceProbe.SetCurrentEnergy(60f);
        bool energySetCurrentAndCanSpend =
            Mathf.IsEqualApprox(numericResourceProbe.Energy, 60f) &&
            Mathf.IsEqualApprox(numericResourceProbe.NormalizedEnergy, .3f) &&
            numericResourceProbe.CanSpendEnergy(0f) &&
            !numericResourceProbe.CanSpendEnergy(-1f) &&
            numericResourceProbe.CanSpendEnergy(59f);

        numericResourceProbe.SetMaximumStamina(200f);
        bool staminaMaximumPreservesRatio =
            Mathf.IsEqualApprox(numericResourceProbe.MaxStamina, 200f) &&
            Mathf.IsEqualApprox(numericResourceProbe.Stamina, 140f) &&
            Mathf.IsEqualApprox(numericResourceProbe.NormalizedStamina, .7f);
        numericResourceProbe.SetCurrentStamina(100f);
        bool staminaSetCurrentAndCanSpend =
            Mathf.IsEqualApprox(numericResourceProbe.Stamina, 100f) &&
            Mathf.IsEqualApprox(numericResourceProbe.NormalizedStamina, .5f) &&
            !numericResourceProbe.IsStaminaExhausted &&
            numericResourceProbe.CanSpendStamina(0f) &&
            !numericResourceProbe.CanSpendStamina(-1f) &&
            numericResourceProbe.CanSpendStamina(99f) &&
            numericResourceProbe.SpendStamina(0f);
        numericResourceProbe.SetMaximumEnergy(.5f);
        bool energyMinimumMaximumClamps =
            Mathf.IsEqualApprox(numericResourceProbe.MaxEnergy, 1f) &&
            Mathf.IsEqualApprox(numericResourceProbe.Energy, .3f);
        numericResourceProbe.SetMaximumEnergy(200f);
        numericResourceProbe.SetCurrentEnergy(60f);

        numericResourceProbe.SetMaximumStamina(.5f);
        bool staminaMinimumMaximumClamps =
            Mathf.IsEqualApprox(numericResourceProbe.MaxStamina, 1f) &&
            Mathf.IsEqualApprox(numericResourceProbe.Stamina, .5f);
        numericResourceProbe.SetMaximumStamina(200f);
        numericResourceProbe.SetCurrentStamina(100f);
        numericResourceProbe.SpendStamina(0f);
        numericResourceProbe._Process(GameState.StaminaRegenerationDelay);
        float staminaBeforeOneSecondRegen = numericResourceProbe.Stamina;
        for (int frame = 0; frame < 10; frame++)
            numericResourceProbe._Process(.1d);
        float expectedStaminaAfterOneSecond =
            staminaBeforeOneSecondRegen +
            GameState.StaminaRegenerationRate *
            numericResourceProbe.ProgressionStaminaRegenerationMultiplier;
        bool staminaRegeneratesContinuously =
            Mathf.IsEqualApprox(numericResourceProbe.Stamina, expectedStaminaAfterOneSecond);

        numericResourceProbe.SetCurrentStamina(100f);
        numericResourceProbe.RestoreStamina(10f);
        numericResourceProbe._Process(GameState.StaminaRegenerationDelay);
        float staminaAfterRestoreDelay = numericResourceProbe.Stamina;
        for (int frame = 0; frame < 10; frame++)
            numericResourceProbe._Process(.1d);
        bool staminaRestoreDoesNotRestartDelay =
            Mathf.IsEqualApprox(numericResourceProbe.Stamina,
                staminaAfterRestoreDelay +
                GameState.StaminaRegenerationRate *
                numericResourceProbe.ProgressionStaminaRegenerationMultiplier);

        Check(energyMaximumPreservesRatio && energySetCurrentAndCanSpend &&
            staminaMaximumPreservesRatio && staminaSetCurrentAndCanSpend &&
            energyMinimumMaximumClamps && staminaMinimumMaximumClamps &&
            staminaRegeneratesContinuously && staminaRestoreDoesNotRestartDelay,
            "unity_energy_and_stamina_contracts_include_minimum_maximum_ratio_zero_cost_and_continuous_regeneration");
        numericResourceProbe.Free();



        Check(typeof(IDamageable).IsAssignableFrom(typeof(Actors.PlayerCharacter)) &&
            typeof(IDamageable).IsAssignableFrom(typeof(Actors.EnemyCharacter)) &&
            typeof(IDamageable).IsAssignableFrom(typeof(World.WorldDestructible)),
            "player_enemy_and_destructible_implement_shared_damage_contract");

        var disabledRiftBlockout = new Validation.ProceduralRiftCreatureBlockout();
        var disabledWarriorBlockout = new Validation.ProceduralStickWarriorBlockout();
        Check(!disabledRiftBlockout.Enabled && !disabledRiftBlockout.IsBuilt &&
            !disabledWarriorBlockout.Enabled && !disabledWarriorBlockout.IsBuilt,
            "procedural_art_blockouts_are_disabled_by_default");
        // These off-tree validation objects are real Nodes even when disabled;
        // release both immediately instead of relying on the SceneTree fixture sweep.
        disabledRiftBlockout.Free();
        disabledWarriorBlockout.Free();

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

        Check(await TestGeneratedRegionArt("res://scenes/generated/regions/EOTR_EmberScar_AAA_Art.tscn", "ember_scar"),
            "generated_ember_scar_keeps_far_hlod_and_streams_near_lod0");
        Check(await TestGeneratedRegionArt("res://scenes/generated/regions/EOTR_Frostveil_AAA_Art.tscn", "frostveil"),
            "generated_frostveil_keeps_far_hlod_and_streams_near_lod0");
        Check(await TestGeneratedRegionArt("res://scenes/generated/regions/EOTR_DrownedMire_AAA_Art.tscn", "drowned_mire"),
            "generated_drowned_mire_keeps_far_hlod_and_streams_near_lod0");
        Check(await TestGeneratedRegionArt("res://scenes/generated/regions/EOTR_HollowCitadel_AAA_Art.tscn", "hollow_citadel"),
            "generated_hollow_citadel_keeps_far_hlod_and_streams_near_lod0");

        Vector2 lowerLeftCellCenter = RegionalEnvironmentChunkStreamer.GetCellCenter(0, 0);
        Vector2 upperRightCellCenter = RegionalEnvironmentChunkStreamer.GetCellCenter(3, 3);
        bool canopyBudgetScalesAcrossAndroidTiers =
            GameCatalog.Regions.All(region =>
                World.RegionalCanopyStreamer.GetTreeBudget(region.Id, "low", 0) >= 0 &&
                World.RegionalCanopyStreamer.GetTreeBudget(region.Id, "ultra", 0) >=
                    World.RegionalCanopyStreamer.GetTreeBudget(region.Id, "low", 0)) &&
            World.RegionalCanopyStreamer.GetTreeBudget("verdant_reach", "ultra", 0) >
                World.RegionalCanopyStreamer.GetTreeBudget("verdant_reach", "low", 0) &&
            World.RegionalCanopyStreamer.GetTreeBudget("verdant_reach", "ultra", 4) == 0 &&
            World.RegionalCanopyStreamer.GetCanopyClusterCount("frostveil") == 4 &&
            World.RegionalCanopyStreamer.GetCanopyClusterCount("verdant_reach") == 6 &&
            World.RegionalCanopyStreamer.GetCanopyClusterCount("drowned_mire") == 6 &&
            World.RegionalCanopyStreamer.GetCanopyClusterCount("ember_scar") == 4 &&
            World.RegionalCanopyStreamer.GetCanopyClusterCount("hollow_citadel") == 4 &&
            World.RegionalCanopyStreamer.GetBranchCount("verdant_reach") == 6 &&
            World.RegionalCanopyStreamer.GetBranchCount("frostveil") == 6 &&
            World.RegionalCanopyStreamer.GetBranchCount("drowned_mire") == 5 &&
            World.RegionalCanopyStreamer.GetBranchCount("ember_scar") == 4 &&
            World.RegionalCanopyStreamer.GetBranchCount("hollow_citadel") == 4 &&
            World.RegionalCanopyStreamer.ValidateLayeredBroadleafCanopyMesh();
        Check(canopyBudgetScalesAcrossAndroidTiers,
            "biome_canopy_streaming_uses_quality_scaled_tree_budgets_and_species_cluster_profiles");

        bool ambientWildlifeBudgetsScaleAcrossAndroidTiers =
            GameCatalog.Regions.All(region =>
                RegionalWildlifeStreamer.GetBirdBudget(region.Id, "low") >= 2 &&
                RegionalWildlifeStreamer.GetBirdBudget(region.Id, "ultra") >=
                    RegionalWildlifeStreamer.GetBirdBudget(region.Id, "low")) &&
            RegionalWildlifeStreamer.GetBirdBudget("verdant_reach", "ultra") >
                RegionalWildlifeStreamer.GetBirdBudget("verdant_reach", "low") &&
            RegionalWildlifeStreamer.GetBiomeBirdColor("frostveil") !=
                RegionalWildlifeStreamer.GetBiomeBirdColor("hollow_citadel");
        Check(ambientWildlifeBudgetsScaleAcrossAndroidTiers,
            "ambient_bird_flocks_use_biome_species_colors_and_android_quality_budgets");

        bool chunkCoordinateMathIsCorrect =
            lowerLeftCellCenter.DistanceTo(new Vector2(-42f, -42f)) < .001f &&
            upperRightCellCenter.DistanceTo(new Vector2(42f, 42f)) < .001f &&
            RegionalEnvironmentChunkStreamer.GetCellKey(new Vector2(-56f, -56f)) == new Vector2I(0, 0) &&
            RegionalEnvironmentChunkStreamer.GetCellKey(Vector2.Zero) == new Vector2I(2, 2) &&
            RegionalEnvironmentChunkStreamer.GetCellKey(new Vector2(56f, 56f)) == new Vector2I(3, 3) &&
            Mathf.IsEqualApprox(
                RegionalEnvironmentChunkStreamer.DistanceSquaredToCellBounds(
                    new Vector2(-28f, -28f), 0, 0), 0f) &&
            Mathf.IsEqualApprox(
                RegionalEnvironmentChunkStreamer.DistanceSquaredToCellBounds(
                    new Vector2(-27f, -28f), 0, 0), 1f);
        Check(chunkCoordinateMathIsCorrect,
            "regional_lod0_streaming_grid_uses_four_by_four_cell_centres_and_edge_distance_hysteresis");

        string[] streamedRegionIds = ["ember_scar", "frostveil", "drowned_mire", "hollow_citadel"];
        bool allSixtyFourChunkScenesImported = streamedRegionIds.All(regionId =>
            World.RegionSceneCatalog.HasSpatialChunks(regionId) &&
            Enumerable.Range(0, World.RegionSceneCatalog.SpatialChunksPerAxis).All(cellY =>
                Enumerable.Range(0, World.RegionSceneCatalog.SpatialChunksPerAxis).All(cellX =>
                    World.RegionSceneCatalog.TryGetChunkScenePath(
                        regionId, cellX, cellY, out string chunkPath) &&
                    ResourceLoader.Exists(chunkPath, "PackedScene"))));
        Check(allSixtyFourChunkScenesImported,
            "all_sixty_four_additive_lod0_region_chunk_scenes_import_as_streamable_packed_scenes");

        Check(TestRegionalSettlementScenes(),
            "all_five_playable_region_scenes_contain_three_settlement_lods_and_native_static_building_collision");

        Check(World.ActorSceneCatalog.AllProductionActorsAvailable() &&
            World.ActorSceneCatalog.GetMissingProductionActors().Length == 0 &&
            World.RegionPopulationCatalog.AllMerchantIds.Count == 5 &&
            World.RegionPopulationCatalog.AllMerchantIds.All(World.ActorSceneCatalog.HasMerchant),
            "all_33_original_rigged_actor_scenes_including_five_merchants_are_imported_and_registered");
        Check(TestProductionActorFacialRigs(),
            "all_33_imported_actor_skeletons_have_seven_face_bones_and_three_expression_clips");
        Check(GameCatalog.Enemies.Count == 10 && GameCatalog.Bosses.Count == 5 &&
            GameCatalog.NpcById.Count == 13 &&
            World.RegionPopulationCatalog.TotalEnemySpawns == 38 &&
            World.RegionPopulationCatalog.TotalNpcSpawns == 13 &&
            World.RegionPopulationCatalog.TotalShopkeeperSpawns == 5,
            "all_five_regions_have_catalogued_enemy_boss_and_npc_population");

        bool merchantRoutineCatalogValid = World.MerchantRoutineCatalog.Validate(
            out string[] merchantRoutineIssues);
        Check(merchantRoutineCatalogValid &&
            World.MerchantRoutineCatalog.All.Count == 5 &&
            World.RegionPopulationCatalog.AllMerchantIds.Count == 5,
            "all_five_regional_merchants_have_valid_dawn_work_evening_and_night_routines" +
            (merchantRoutineIssues.Length > 0 ? "_issues_" + string.Join("_", merchantRoutineIssues) : ""));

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

            World.AmbientMerchantRoutineBehaviour[] merchantRoutines =
                FindDescendants<World.AmbientMerchantRoutineBehaviour>(populationHost).ToArray();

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
            bool everyMerchantHasDailyRoutine =
                merchantRoutines.Length == spawnedShopkeepers.Length &&
                spawnedShopkeepers.All(merchant =>
                {
                    World.AmbientMerchantRoutineBehaviour? routine =
                        FindDescendants<World.AmbientMerchantRoutineBehaviour>(merchant).FirstOrDefault();
                    return routine is not null &&
                        routine.MerchantId == merchant.MerchantId &&
                        routine.HasFourPeriodRoutes &&
                        routine.HasNavigationAgent &&
                        routine.UsesDynamicAvoidance;
                });
            OmniLight3D[] merchantInteriorFillLights = FindDescendants<OmniLight3D>(populationHost)
                .Where(light => light.Name.ToString().StartsWith(
                    "ShopkeeperInteriorFillLight_", StringComparison.Ordinal))
                .ToArray();
            bool everyMerchantHasShopInteriorFill =
                merchantInteriorFillLights.Length == spawnedShopkeepers.Length &&
                spawnedShopkeepers.All(merchant =>
                {
                    string expectedName = "ShopkeeperInteriorFillLight_" +
                        merchant.MerchantId.Replace('.', '_');
                    OmniLight3D? light = merchantInteriorFillLights.FirstOrDefault(
                        item => item.Name.ToString() == expectedName);
                    return light is not null && !light.ShadowEnabled &&
                        Mathf.IsEqualApprox(light.LightEnergy, .32f) &&
                        Mathf.IsEqualApprox(light.OmniRange, 4.75f) &&
                        light.Position.DistanceTo(
                            merchant.Position + new Vector3(0f, 2.65f, 0f)) < .01f;
                });

            Check(populationMatches && everyActorUsesOriginalRig &&
                everyMerchantHasShopAnimations && everyMerchantHasShopInteriorFill &&
                everyMerchantHasDailyRoutine,
                "live_region_population_spawns_rigged_enemy_boss_npc_and_shopkeeper_actors_" + region.Id +
                (!everyMerchantHasShopInteriorFill ? "_merchant_interior_fill_missing" : "") +
                (!everyMerchantHasDailyRoutine ? "_merchant_daily_routine_missing" : "") +
                (string.IsNullOrWhiteSpace(populationFailure) ? "" : "_failure_" + populationFailure.Replace(' ', '_')));

            // These production actors own CharacterBody3D/CollisionShape3D,
            // skinned meshes and AnimationPlayers. Queue deletion, then let both
            // SceneTree and physics servers process it before constructing the
            // next region population; immediate Free() bypasses that lifecycle.
            ReleaseAnimationCaches(populationHost);
            populationHost.QueueFree();
            await ToSignal(GetTree(), SceneTree.SignalName.ProcessFrame);
            await ToSignal(GetTree(), SceneTree.SignalName.PhysicsFrame);
            await ToSignal(GetTree(), SceneTree.SignalName.ProcessFrame);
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
            Check(await TestOriginalRiggedActorScene(
                World.ActorSceneCatalog.EnemyScenePath(enemyId), enemyClips),
                "original_enemy_rig_skin_and_combat_clips_" + enemyId);
        }
        foreach (BossDefinition bossDefinition in GameCatalog.Bosses)
        {
            Check(await TestOriginalRiggedActorScene(
                World.ActorSceneCatalog.BossScenePath(bossDefinition.Id), bossClips),
                "original_boss_rig_skin_and_signature_clips_" + bossDefinition.Id.Replace('.', '_'));
        }
        foreach (string npcId in GameCatalog.NpcById.Keys.OrderBy(value => value, StringComparer.Ordinal))
        {
            Check(await TestOriginalRiggedActorScene(
                World.ActorSceneCatalog.NpcScenePath(npcId), npcClips),
                "original_npc_rig_skin_and_dialogue_clips_" + npcId.Replace('.', '_'));
        }
        foreach (string merchantId in World.RegionPopulationCatalog.AllMerchantIds)
        {
            Check(await TestOriginalRiggedActorScene(
                World.ActorSceneCatalog.MerchantScenePath(merchantId),
                ["Idle", "Walk", "Talk", "Trade", "Present_Goods", "Restock"]),
                "original_merchant_rig_skin_and_shop_clips_" + merchantId.Replace('.', '_'));
        }
        Check(GameCatalog.NpcById.Keys.All(World.NpcDialogueController.HasOriginalNpcPortrait),
            "every_dialogue_character_has_an_original_rigged_3d_portrait_scene");

        Check(await TestFinalBossWaitsForAllFiveCampaignDecisions(),
            "rift_sovereign_remains_sealed_and_immune_until_the_fifth_permanent_decision_then_awakens_with_the_final_campaign_profile");

        Check(TestCampaignEndingUnlockRequiresFinalBossVictory(),
            "all_five_decisions_alone_do_not_unlock_the_ending_until_rift_sovereign_is_defeated_and_the_presented_flag_prevents_duplicate_endings");

        Check(await TestCampaignEndingCinematicStage(),
            "each_campaign_ending_reuses_the_original_selected_hero_rift_sovereign_and_citadel_models_in_a_route_tinted_mobile_3d_epilogue");

        Check(Math.Abs(Actors.PlayerCharacter.GetCameraImpactScale(true) - .42f) < .001f &&
            Math.Abs(Actors.PlayerCharacter.GetCameraImpactScale(false) - 1f) < .001f,
            "camera_impact_respects_reduced_camera_shake_accessibility_setting");

        float idleFov = Actors.PlayerCharacter.ComputeDynamicCameraFov(70f, 0f, 8.5f, true, false);
        float walkFov = Actors.PlayerCharacter.ComputeDynamicCameraFov(70f, 5.2f, 8.5f, false, false);
        float sprintFov = Actors.PlayerCharacter.ComputeDynamicCameraFov(70f, 8.5f, 8.5f, true, false);
        float dodgeFov = Actors.PlayerCharacter.ComputeDynamicCameraFov(70f, 8.5f, 8.5f, true, true);
        Check(Math.Abs(idleFov - 70f) < .001f &&
            walkFov > idleFov && sprintFov > walkFov &&
            dodgeFov > sprintFov && dodgeFov <= 77.2f,
            "dynamic_camera_fov_smoothly_scales_with_walk_sprint_and_dodge_without_idle_zoom");

        Check(Math.Abs((float)Systems.CombatHitStopController.SanitizeDuration(.001) - .012f) < .001f &&
            Math.Abs((float)Systems.CombatHitStopController.SanitizeDuration(2.0) - .095f) < .001f &&
            Math.Abs((float)Systems.CombatHitStopController.SanitizeDuration(double.NaN) - .035f) < .001f,
            "combat_hitstop_duration_is_bounded_and_non_finite_values_are_sanitized");
        Check(Math.Abs(Systems.CombatHitStopController.SanitizeTimeScale(.01f) - .055f) < .001f &&
            Math.Abs(Systems.CombatHitStopController.SanitizeTimeScale(1f) - .32f) < .001f &&
            Math.Abs(Systems.CombatHitStopController.SanitizeTimeScale(float.NaN) - .11f) < .001f,
            "combat_hitstop_time_scale_is_bounded_and_non_finite_values_are_sanitized");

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
        damageTestParent.Free();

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
        Check(TestTransformationMilestoneUnlockParity(),
            "unity_transformation_milestones_unlock_only_the_matching_form_once_and_restore_without_notifications");
        Check(TestUnityCombatHitWindowPort(),
            "unity_active_attack_window_accepts_entering_targets_deduplicates_colliders_and_resets_per_swing");
        Check(TestUnityTransformationVisualSetPort(),
            "unity_transformation_visual_set_keeps_one_original_rig_visible_and_preserves_current_rig_on_missing_form");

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
        Check(Math.Abs(Actors.BossTuning.TelegraphMultiplier(0) - 1f) < .001f &&
            Math.Abs(Actors.BossTuning.TelegraphMultiplier(1) - .94f) < .001f &&
            Math.Abs(Actors.BossTuning.TelegraphMultiplier(2) - .86f) < .001f &&
            Math.Abs(Actors.BossTuning.RecoveryMultiplier(1) - .92f) < .001f &&
            Math.Abs(Actors.BossTuning.RecoveryMultiplier(2) - .84f) < .001f,
            "boss_telegraph_and_recovery_windows_escalate_without_removing_escape_time");
        Check(Actors.BossTuning.ResolvePhaseIndex(1f, .68f, .32f) == 0 &&
            Actors.BossTuning.ResolvePhaseIndex(.68f, .68f, .32f) == 1 &&
            Actors.BossTuning.ResolvePhaseIndex(.32f, .68f, .32f) == 2 &&
            Actors.BossTuning.ResolvePhaseIndex(.1f, .68f, .32f) == 2,
            "boss_health_thresholds_resolve_three_non_repeating_phases");
        Check(Actors.BossTuning.AttackPatternWeight(
                2, BossAttackStyle.RiftProjectile) >
            Actors.BossTuning.AttackPatternWeight(
                0, BossAttackStyle.RiftProjectile) &&
            Actors.BossTuning.AttackPatternWeight(
                1, BossAttackStyle.GroundShockwave) >
            Actors.BossTuning.AttackPatternWeight(
                0, BossAttackStyle.GroundShockwave),
            "boss_attack_mix_prioritizes_area_denial_and_rift_patterns_in_later_phases");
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
        Check(GameCatalog.Bosses.All(b => b.AttackPatterns.Count == 3),
            "three_original_attack_patterns_per_boss");
        Check(GameCatalog.Bosses.All(b =>
            Math.Abs(b.SecondPhaseThreshold - .68f) < .001f &&
            Math.Abs(b.FinalPhaseThreshold - .32f) < .001f),
            "original_boss_phase_thresholds");
        Check(GameCatalog.Bosses.SelectMany(b => b.AttackPatterns)
            .Select(p => p.Style).Distinct().Count() == 3,
            "original_boss_sweep_shockwave_projectile_styles");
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

        MapLocationDefinition safeTravelLocation = MapLocationDefinition.CreateSafe(
            "loc.test.shrine",
            "EmberScar",
            "مزار الاختبار",
            "Test Shrine",
            MapLocationKind.Shrine,
            new Vector3(1f, 2f, 3f),
            new Vector3(4f, 5f, 6f),
            new Vector3(0f, 72f, 0f),
            supportsFastTravel: true);
        Check(safeTravelLocation.RegionId == "ember_scar" &&
            safeTravelLocation.SupportsFastTravel &&
            safeTravelLocation.SafeTravelRotation.IsEqualApprox(
                Quaternion.FromEuler(new Vector3(0f, Mathf.DegToRad(72f), 0f))),
            "unity_world_map_location_definition_preserves_region_marker_travel_position_and_euler_rotation");
        Check(GameCatalog.MapLocations
            .Where(location => location.SupportsFastTravel)
            .All(location => location.SafeTravelRotation.IsEqualApprox(Quaternion.Identity)),
            "unity_zero_euler_shrine_rotation_maps_to_identity_in_godot");

        var spawnConfigureProbe = new World.RegionSpawnPoint();
        spawnConfigureProbe.Configure("EmberScar");
        bool spawnConfigurationParity = spawnConfigureProbe.RegionId == "ember_scar";
        spawnConfigureProbe.Free();
        var regionDiscoveryConfigureProbe = new World.RegionDiscoveryTrigger();
        regionDiscoveryConfigureProbe.Configure("Frostveil");
        bool regionTriggerConfigurationParity = regionDiscoveryConfigureProbe.RegionId == "frostveil";
        regionDiscoveryConfigureProbe.Free();
        MapLocationDefinition? configuredMapLocation = GameCatalog.MapLocations.FirstOrDefault();
        var mapDiscoveryConfigureProbe = new World.WorldLocationTrigger();
        mapDiscoveryConfigureProbe.Configure(configuredMapLocation);
        bool mapTriggerConfigurationParity = configuredMapLocation is not null &&
            mapDiscoveryConfigureProbe.LocationId == configuredMapLocation.Id;
        mapDiscoveryConfigureProbe.Free();

        var explicitMapDiscoveryConfigureProbe = new World.WorldLocationTrigger();
        explicitMapDiscoveryConfigureProbe.Configure(configuredMapLocation, WorldService.Instance);
        bool explicitMapTriggerConfigurationParity = configuredMapLocation is not null &&
            explicitMapDiscoveryConfigureProbe.LocationId == configuredMapLocation.Id;
        explicitMapDiscoveryConfigureProbe.Free();
        Check(spawnConfigurationParity && regionTriggerConfigurationParity &&
            mapTriggerConfigurationParity && explicitMapTriggerConfigurationParity,
            "unity_region_spawn_and_discovery_components_preserve_runtime_configure_contracts");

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

        Check(UI.MobileControls.ApplyRadialDeadZone(new Vector2(.08f, .04f)).LengthSquared() == 0f &&
            UI.MobileControls.ApplyRadialDeadZone(Vector2.Right * .55f).X > .45f &&
            UI.MobileControls.ApplyRadialDeadZone(Vector2.Right * .55f).Length() <= 1.001f &&
            UI.MobileControls.ComputeTouchTargetRadius(15f, .7f) >= 24f &&
            UI.MobileControls.ComputeTouchTargetRadius(15f, 1f) >= 24f &&
            UI.MobileControls.ComputeTouchTargetRadius(15f, 1.5f) >= 36f &&
            UI.MobileControls.ComputeTouchTargetRadius(32f, 1f) >= 32f,
            "mobile_controls_apply_scaled_48px_minimum_hit_targets_and_smooth_radial_deadzone");
        Check(TestMobileMultitouchPointerLifecycle(),
            "mobile_controls_route_simultaneous_move_camera_pinch_pointers_and_cancel_cleanly");
        Check(Actors.PlayerCharacter.ComputeDynamicCameraFov(70f, 0f, 8.5f, false, false) == 70f &&
            Actors.PlayerCharacter.ComputeDynamicCameraFov(70f, 8.5f, 8.5f, true, true) <= 77.3f,
            "mobile_camera_inertia_and_dynamic_fov_keep_bounded_camera_response");

        Check(TestPlayerSceneDependencies(),
            "player_scene_contains_every_required_runtime_component");
        Check(await TestHeroAssetImport("res://art/characters/EOTR_Hero_RiftAwakening.fbx", "Technique_RiftBlast"),
            "blender_rift_awakening_has_original_rig_and_clips");
        Check(await TestHeroAssetImport("res://art/characters/EOTR_Hero_WildheartAscension.fbx", "Finisher_Wildheart"),
            "blender_wildheart_has_original_rig_and_unique_finisher");
        Check(await TestHeroAssetImport("res://art/characters/EOTR_Hero_AstralAscendant.fbx", "Technique_CelestialSpear"),
            "blender_astral_has_original_rig_and_unique_technique");
        Check(await TestHeroAssetImport("res://art/characters/EOTR_Hero_RiftSovereign.fbx", "Ultimate_VoidImpact"),
            "blender_sovereign_has_original_rig_and_unique_ultimate");
        Check(await TestOriginalHeroFormVisualSwitching(),
            "unity_transformation_visual_set_contract_preserved_by_original_godot_hero_rig_scene_switching");
        Check(await TestStaticModelImport("res://art/verdant_reach/EOTR_VerdantReach_Environment_LOD0.fbx"),
            "original_verdant_environment_lod0_imports");
        Check(await TestOriginalEnvironmentShaderImport("res://art/verdant_reach/EOTR_VerdantReach_Environment_LOD0.fbx"),
            "original_blender_river_and_foliage_receive_mobile_water_and_wind_shaders");
        Check(await TestStaticModelImport("res://art/verdant_reach/EOTR_VerdantReach_Environment_LOD1.fbx"),
            "original_verdant_environment_lod1_imports");
        Check(await TestStaticModelImport("res://art/verdant_reach/EOTR_VerdantReach_Environment_LOD2.fbx"),
            "original_verdant_environment_lod2_imports");
        Check(await TestStaticModelImport("res://art/verdant_reach/EOTR_VerdantReach_TerrainCollision.fbx"),
            "original_verdant_terrain_collision_mesh_imports");
        Check(await TestMireHutArchitectureCollisionImport(),
            "drowned_mire_village_huts_platforms_open_doors_and_boardwalks_have_static_collision");
        Check(await TestExpandedRegionArchitectureCollisionImports(),
            "all_four_expanded_regions_have_biome_specific_static_architecture_collision");
        Check(World.WorldBuilder.ValidateRegionalLandmarkOccluder("ember_scar") &&
            World.WorldBuilder.ValidateRegionalLandmarkOccluder("frostveil") &&
            World.WorldBuilder.ValidateRegionalLandmarkOccluder("hollow_citadel") &&
            World.WorldBuilder.BuildRegionalLandmarkOccluder("verdant_reach").GetVertices().Length == 0 &&
            World.WorldBuilder.BuildRegionalLandmarkOccluder("drowned_mire").GetVertices().Length == 0,
            "expanded_region_static_occluders_cover_only_authored_roofs_and_sealed_doors_without_culling_open_approaches");

        Check(TestGeneratedHeroScene("res://scenes/generated/characters/EOTR_Hero_RiftAwakening.tscn"),
            "generated_rift_awakening_scene_is_loadable");
        Check(TestGeneratedHeroScene("res://scenes/generated/characters/EOTR_Hero_WildheartAscension.tscn"),
            "generated_wildheart_scene_is_loadable");
        Check(TestGeneratedHeroScene("res://scenes/generated/characters/EOTR_Hero_AstralAscendant.tscn"),
            "generated_astral_scene_is_loadable");
        Check(TestGeneratedHeroScene("res://scenes/generated/characters/EOTR_Hero_RiftSovereign.tscn"),
            "generated_sovereign_scene_is_loadable");
        Check(await TestGeneratedRegionArt(
                "res://scenes/generated/regions/EOTR_VerdantReach_Art.tscn",
                "verdant_reach", streamedLod0Expected: false),
            "generated_verdant_scene_keeps_resident_lod0_lod1_lod2_and_original_collision");
        WeaponDefinition defaultTimingWeapon = WeaponDefinition.CreateSafe(
            "weapon.defaults", "سلاح افتراضي", "Default Weapon", "single_sword",
            12f, 25f, 1.25f, 1.45f, 6f, 150, 60);
        Check(Mathf.IsEqualApprox(defaultTimingWeapon.LightWindup, .12f) &&
            Mathf.IsEqualApprox(defaultTimingWeapon.HeavyWindup, .28f) &&
            Mathf.IsEqualApprox(defaultTimingWeapon.LightActive, .13f) &&
            Mathf.IsEqualApprox(defaultTimingWeapon.HeavyActive, .18f) &&
            Mathf.IsEqualApprox(defaultTimingWeapon.LightRecovery, .34f) &&
            Mathf.IsEqualApprox(defaultTimingWeapon.HeavyRecovery, .62f),
            "unity_weapon_definition_uses_original_default_attack_timing_values");
        WeaponDefinition safeWeapon = WeaponDefinition.CreateSafe(
            "weapon.test", "رمح اختبار", "Test Spear", "spear",
            -1f, -2f, 0f, 0f, -5f, -10, 0,
            lightWindupSeconds: float.NaN, heavyWindupSeconds: 8f,
            lightActiveDuration: .001f, heavyActiveDuration: .9f,
            lightRecoverySeconds: -1f, heavyRecoverySeconds: float.PositiveInfinity);
        Check(safeWeapon.Id == "weapon.test" &&
            safeWeapon.Category == "spear" &&
            Mathf.IsEqualApprox(safeWeapon.LightDamage, .1f) &&
            Mathf.IsEqualApprox(safeWeapon.HeavyDamage, .1f) &&
            Mathf.IsEqualApprox(safeWeapon.AttackRadius, .2f) &&
            Mathf.IsEqualApprox(safeWeapon.AttackReach, .1f) &&
            Mathf.IsEqualApprox(safeWeapon.EnergyPerHit, 0f) &&
            safeWeapon.UnlockCost == 0 && safeWeapon.UpgradeCostBase == 1 &&
            Mathf.IsEqualApprox(safeWeapon.LightWindup, .12f) &&
            Mathf.IsEqualApprox(safeWeapon.HeavyWindup, 2f) &&
            Mathf.IsEqualApprox(safeWeapon.LightActive, .02f) &&
            Mathf.IsEqualApprox(safeWeapon.HeavyActive, .75f) &&
            Mathf.IsEqualApprox(safeWeapon.LightRecovery, 0f) &&
            Mathf.IsEqualApprox(safeWeapon.HeavyRecovery, .62f),
            "unity_weapon_definition_invalid_configuration_is_clamped_in_godot_data_factory");

        QuestDefinition safeQuest = QuestDefinition.CreateSafe(
            "quest.test", "مهمة اختبار", "وصف", null,
            -50, -10, "Test Quest", "Description");
        Check(safeQuest.Id == "quest.test" &&
            safeQuest.Objectives.Count == 0 &&
            safeQuest.ExperienceReward == 0 &&
            safeQuest.CurrencyReward == 0,
            "unity_quest_definition_null_objectives_and_negative_rewards_are_safely_normalized");

        QuestDefinition safeMultiObjectiveQuest = QuestDefinition.CreateSafe(
            "  quest.multi_test  ", "مهمة متعددة الأهداف", "وصف عربي كامل",
            [
                new QuestObjectiveDefinition("objective.first", "signal.first",
                    "الهدف الأول", "First objective", 0),
                new QuestObjectiveDefinition("", "signal.invalid",
                    "هدف غير صالح", "Invalid objective", 4),
                new QuestObjectiveDefinition("objective.second", "signal.second",
                    "الهدف الثاني", "Second objective", 3)
            ],
            140, 25, "Multi Objective Quest", "Full English description");
        Check(safeMultiObjectiveQuest.Id == "quest.multi_test" &&
            safeMultiObjectiveQuest.NameAr == "مهمة متعددة الأهداف" &&
            safeMultiObjectiveQuest.NameEn == "Multi Objective Quest" &&
            safeMultiObjectiveQuest.DescriptionAr == "وصف عربي كامل" &&
            safeMultiObjectiveQuest.DescriptionEn == "Full English description" &&
            safeMultiObjectiveQuest.Objectives.Count == 2 &&
            safeMultiObjectiveQuest.Objectives[0].RequiredCount == 1 &&
            safeMultiObjectiveQuest.Objectives[1].RequiredCount == 3 &&
            safeMultiObjectiveQuest.Objectives[0].DescriptionAr == "الهدف الأول" &&
            safeMultiObjectiveQuest.Objectives[0].DescriptionEn == "First objective" &&
            safeMultiObjectiveQuest.Goal == 4 &&
            safeMultiObjectiveQuest.ExperienceReward == 140 &&
            safeMultiObjectiveQuest.CurrencyReward == 25,
            "unity_quest_definition_preserves_valid_bilingual_multi_objectives_and_normalizes_required_counts");

        FormDefinition safeForm = FormDefinition.CreateSafe(
            "form.test", "UnityTestForm", "تحول اختبار", "Test Form",
            float.NaN, float.PositiveInfinity, float.NaN,
            float.NegativeInfinity, float.NaN, "boss.test",
            new Color(float.NaN, float.PositiveInfinity, -.5f, float.NegativeInfinity));
        Check(Mathf.IsEqualApprox(safeForm.Duration, 25f) &&
            Mathf.IsEqualApprox(safeForm.EnergyCost, 35f) &&
            Mathf.IsEqualApprox(safeForm.DamageMultiplier, 1f) &&
            Mathf.IsEqualApprox(safeForm.SpeedMultiplier, 1f) &&
            Mathf.IsEqualApprox(safeForm.DefenseMultiplier, 1f) &&
            Mathf.IsEqualApprox(safeForm.AuraColor.R, .15f) &&
            Mathf.IsEqualApprox(safeForm.AuraColor.G, .9f) &&
            Mathf.IsEqualApprox(safeForm.AuraColor.B, 0f) &&
            Mathf.IsEqualApprox(safeForm.AuraColor.A, 1f),
            "unity_transformation_definition_nonfinite_stats_and_aura_channels_are_sanitized");

        var defaultPlayerSave = new PlayerSnapshot();
        var defaultInventorySave = new InventorySnapshot();
        var defaultEquipmentSave = new EquipmentSnapshot();
        var defaultQuestSave = new QuestSnapshot();
        var defaultWorldSave = new WorldSnapshot();
        var defaultWorldObjectsSave = new WorldObjectSnapshot();
        Check(defaultPlayerSave.UnlockedForms is not null &&
            defaultPlayerSave.Position is { Length: 3 } &&
            defaultPlayerSave.Rotation is { Length: 4 } &&
            defaultPlayerSave.TargetFrameRate == 60 &&
            defaultInventorySave.Items is not null &&
            defaultEquipmentSave.UnlockedWeapons is not null &&
            defaultEquipmentSave.UnlockedArmours is not null &&
            defaultEquipmentSave.WeaponUpgrades is not null &&
            defaultEquipmentSave.ArmourUpgrades is not null &&
            defaultQuestSave.ActiveQuests is not null &&
            defaultQuestSave.CompletedQuests is not null &&
            defaultWorldSave.DiscoveredRegions is not null &&
            defaultWorldSave.DiscoveredLocations is not null &&
            defaultWorldObjectsSave.OpenedCacheIds is not null &&
            defaultWorldObjectsSave.OpenedDoorIds is not null &&
            defaultWorldObjectsSave.ActivatedMechanismIds is not null,
            "unity_save_data_safe_collection_defaults_and_mobile_target_frame_rate_are_preserved");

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

        Check(GameCatalog.GetRegion("verdant_reach").Kind == RegionKind.EnchantedForest &&
            GameCatalog.GetRegion("verdant_reach").SceneName == "VerdantReach" &&
            GameCatalog.GetRegion("verdant_reach").DefaultWeather == WorldWeather.Clear &&
            GameCatalog.GetRegion("ember_scar").Kind == RegionKind.VolcanicWastes &&
            GameCatalog.GetRegion("ember_scar").SceneName == "EmberScar" &&
            GameCatalog.GetRegion("ember_scar").DefaultWeather == WorldWeather.VolcanicAsh &&
            GameCatalog.GetRegion("frostveil").Kind == RegionKind.FrozenHighlands &&
            GameCatalog.GetRegion("frostveil").DefaultWeather == WorldWeather.Snow &&
            GameCatalog.GetRegion("drowned_mire").Kind == RegionKind.CursedSwamp &&
            GameCatalog.GetRegion("drowned_mire").DefaultWeather == WorldWeather.Fog &&
            GameCatalog.GetRegion("hollow_citadel").Kind == RegionKind.RiftCitadel &&
            GameCatalog.GetRegion("hollow_citadel").DefaultWeather == WorldWeather.RiftStorm,
            "unity_world_region_definition_kind_scene_unlock_and_default_weather_values_are_preserved");

        RegionDefinition safeRegion = RegionDefinition.CreateSafe(
            "Frostveil", "ستار الصقيع", "Frostveil", "Frostveil",
            RegionKind.FrozenHighlands, 0,
            new Color(float.NaN, 2f, -.5f, 1f),
            new Color(.4f, .5f, .6f, 1f),
            WorldWeather.Snow, float.NaN,
            ["snow", "blizzard", "snow"]);
        Check(safeRegion.Id == "frostveil" &&
            safeRegion.SceneName == "Frostveil" &&
            safeRegion.UnlockLevel == 1 &&
            safeRegion.Kind == RegionKind.FrozenHighlands &&
            safeRegion.DefaultWeatherId == "snow" &&
            safeRegion.Weather.SequenceEqual(["snow", "blizzard"]) &&
            Mathf.IsEqualApprox(safeRegion.FogColor.R, .20f) &&
            Mathf.IsEqualApprox(safeRegion.FogColor.G, 1f) &&
            Mathf.IsEqualApprox(safeRegion.FogColor.B, 0f) &&
            Mathf.IsEqualApprox(safeRegion.FogDensity, .006f),
            "unity_world_region_definition_configure_sanitizes_ids_colors_density_and_weather_profiles");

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

        var configuredCache = new World.WorldInteractable { Kind = World.WorldInteractable.InteractableKind.Chest };
        configuredCache.ConfigureTreasureCache(
            "test.configured_cache", "item.rift_shard", 2, 18,
            "item.ancient_key", 1, startsOpened: true);
        Check(configuredCache.Identifier == "test.configured_cache" &&
            configuredCache.ItemId == "item.rift_shard" &&
            configuredCache.ItemQuantity == 2 &&
            configuredCache.CurrencyReward == 18 &&
            configuredCache.BonusItemId == "item.ancient_key" &&
            configuredCache.BonusItemQuantity == 1 &&
            configuredCache.StartsOpened &&
            !configuredCache.CanInteract(null!) &&
            string.IsNullOrEmpty(configuredCache.GetPrompt()),
            "unity_treasure_cache_configure_preserves_reward_and_starts_opened_contract");
        configuredCache.Free();

        var configuredResource = new World.WorldInteractable { Kind = World.WorldInteractable.InteractableKind.Resource };
        configuredResource.ConfigureResource(
            "item.frost_essence", "جوهر الصقيع", "Frost Essence",
            3, respawnSeconds: 165f, stableId: "frost.resource.crystal",
            objectiveSignalId: "quest.frost.crystal_gathered");
        Check(configuredResource.ItemId == "item.frost_essence" &&
            configuredResource.ResourceNameArabic == "جوهر الصقيع" &&
            configuredResource.ResourceNameEnglish == "Frost Essence" &&
            configuredResource.ItemQuantity == 3 &&
            Math.Abs(configuredResource.ResourceRespawnSeconds - 165f) < .001f &&
            configuredResource.PersistentWorldDrop &&
            configuredResource.Identifier == "frost.resource.crystal" &&
            configuredResource.AdditionalQuestSignalId == "quest.frost.crystal_gathered",
            "unity_resource_node_configure_preserves_locale_quantity_persistence_and_extra_quest_signal");
        configuredResource.Free();

        var configuredDestructible = new World.WorldDestructible();
        configuredDestructible.Configure(
            "item.ember_core", "قلب الجمر", "Ember Core", 2,
            "ember.prop.forge_crystal");
        Check(configuredDestructible.LootItemId == "item.ember_core" &&
            configuredDestructible.LootNameArabic == "قلب الجمر" &&
            configuredDestructible.LootNameEnglish == "Ember Core" &&
            configuredDestructible.LootQuantity == 2 &&
            configuredDestructible.PersistentId == "ember.prop.forge_crystal",
            "unity_destructible_world_object_configure_preserves_loot_and_stable_identity");
        configuredDestructible.Free();

        var startedOpenedCache = new World.WorldInteractable
        {
            Name = "StartsOpenedCacheParityTest",
            Kind = World.WorldInteractable.InteractableKind.Chest,
            StartsOpened = true
        };
        AddChild(startedOpenedCache);
        Check(!startedOpenedCache.CanInteract(null!) &&
            string.IsNullOrEmpty(startedOpenedCache.GetPrompt()),
            "unity_treasure_cache_starts_opened_disables_interaction_without_a_persistent_id");
        startedOpenedCache.Free();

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
        bool hazardDefaultInterval = Math.Abs(hazardDefaults.TickInterval - .75f) < .001f;
        hazardDefaults.Configure(8f, .75f);
        bool unityHazardConfiguration = Math.Abs(hazardDefaults.DamagePerTick - 8f) < .001f &&
            Math.Abs(hazardDefaults.TickInterval - .75f) < .001f &&
            hazardDefaults.CollisionLayer == 0 && hazardDefaults.CollisionMask == 1;
        hazardDefaults.Configure(-5f, .01f);
        bool invalidHazardConfigurationClamped =
            Math.Abs(hazardDefaults.DamagePerTick) < .001f &&
            Math.Abs(hazardDefaults.TickInterval - .1f) < .001f;
        hazardDefaults.Configure(float.NaN, float.PositiveInfinity);
        bool nonFiniteHazardConfigurationSanitized =
            Math.Abs(hazardDefaults.DamagePerTick) < .001f &&
            Math.Abs(hazardDefaults.TickInterval - .75f) < .001f;
        hazardDefaults.Free();
        Check(hazardDefaultInterval && unityHazardConfiguration &&
            invalidHazardConfigurationClamped && nonFiniteHazardConfigurationSanitized,
            "environmental_hazard_matches_unity_entry_tick_configuration_trigger_layers_and_numeric_clamps");
        Check(TestPoolReuse(), "runtime_pool_reuses_scene_and_renews_lease");
        Check(TestPooledEnergyProjectileReuse(),
            "unity_pool_reuses_projectile_component_and_restores_collision_activation_state");
        Check(await TestDelayedPoolReleaseDoesNotReturnReusedLease(),
            "unity_delayed_pool_release_does_not_return_a_newer_reused_lease");
        Check(SaveService.SlotCount == 3 && SaveService.CurrentSchemaVersion == 3,
            "unity_save_service_preserves_three_slots_and_current_schema_contract");
        Check(TestTransformationSaveIdentityAndInvalidValues(),
            "unity_transformation_save_uses_form_identity_ignores_invalid_values_and_keeps_introductory_form_unlocked");
        int activeSlotBeforeInvalidSelection = SaveService.Instance.ActiveSlot;
        Check(!SaveService.Instance.SelectSlot(0) &&
            !SaveService.Instance.SelectSlot(4) &&
            !SaveService.Instance.SaveSlot(0) &&
            !SaveService.Instance.LoadSlot(4) &&
            !SaveService.Instance.HasSlot(0) &&
            SaveService.Instance.ActiveSlot == activeSlotBeforeInvalidSelection,
            "unity_save_service_rejects_invalid_slots_without_mutating_the_active_slot");
        Check(TestQuestProgressSaturatesAndClaimsRewardOnce(),
            "unity_quest_save_integrity_saturates_int_max_progress_and_grants_reward_once");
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

        WorldSnapshot villageBenefitWorldBefore = WorldService.Instance.Capture();
        string villageBenefitRegionBefore = GameState.Instance.CurrentRegion;
        GameState.Instance.CurrentRegion = "verdant_reach";
        foreach (RegionDefinition region in GameCatalog.Regions)
            WorldService.Instance.SetPersistentFlag(
                RegionalActivityCatalog.VillageProtectedFlag(region.Id));
        bool allFiveVillageDiscounts = GameCatalog.Regions.All(region =>
            RegionalVillageBenefits.GetTradeDiscountPercent(region.Id) == 10 &&
            RegionalVillageBenefits.GetDiscountedPrice(100, region.Id) == 90);
        bool unprotectedVillageHasNoDiscount =
            RegionalVillageBenefits.GetTradeDiscountPercent("unknown_region") == 0 &&
            RegionalVillageBenefits.GetDiscountedPrice(100, "unknown_region") == 100;
        bool discountShopOpened = ShopService.Instance.OpenShop(
            ShopService.ShopRole.Herbalist, "Willowhaven Herbalist");
        int displayedHerbPrice = discountShopOpened
            ? ShopService.Instance.GetStockPrice("item.healing_herb")
            : -1;
        int discountedSwordPrice =
            EquipmentService.Instance.GetWeaponUnlockPrice("weapon.single_sword");
        int expectedSwordPrice = RegionalVillageBenefits.GetDiscountedPrice(
            GameCatalog.Weapons["weapon.single_sword"].UnlockCost, "verdant_reach");
        int discountedArmourPrice =
            EquipmentService.Instance.GetArmourUnlockPrice("armour.rootguard");
        int expectedArmourPrice = RegionalVillageBenefits.GetDiscountedPrice(
            GameCatalog.Armours["armour.rootguard"].UnlockCost, "verdant_reach");
        int discountedWeaponUpgradePrice =
            EquipmentService.Instance.GetEquippedWeaponUpgradePrice();
        int discountedArmourUpgradePrice =
            EquipmentService.Instance.GetEquippedArmourUpgradePrice();
        bool discountPricesStayConsistent =
            displayedHerbPrice == RegionalVillageBenefits.GetDiscountedPrice(18, "verdant_reach") &&
            discountedSwordPrice == expectedSwordPrice &&
            discountedArmourPrice == expectedArmourPrice &&
            discountedWeaponUpgradePrice == RegionalVillageBenefits.GetDiscountedPrice(
                GameCatalog.Weapons[GameCatalog.NormalizeWeaponId(GameState.Instance.EquippedWeapon)].UpgradeCostBase *
                    (EquipmentService.Instance.WeaponUpgrades.GetValueOrDefault(
                        GameCatalog.NormalizeWeaponId(GameState.Instance.EquippedWeapon)) + 1),
                "verdant_reach") &&
            discountedArmourUpgradePrice == RegionalVillageBenefits.GetDiscountedPrice(
                GameCatalog.Armours[GameCatalog.NormalizeArmourId(GameState.Instance.EquippedArmour)].UpgradeCostBase *
                    (EquipmentService.Instance.ArmourUpgrades.GetValueOrDefault(
                        GameCatalog.NormalizeArmourId(GameState.Instance.EquippedArmour)) + 1),
                "verdant_reach");
        if (ShopService.Instance.IsOpen)
            ShopService.Instance.CloseShop();
        WorldService.Instance.Restore(villageBenefitWorldBefore);
        GameState.Instance.CurrentRegion = villageBenefitRegionBefore;
        Check(allFiveVillageDiscounts && unprotectedVillageHasNoDiscount &&
            discountPricesStayConsistent,
            "defending_each_village_unlocks_a_persistent_ten_percent_local_merchant_and_blacksmith_discount");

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
        QuestDefinition firstEchoesDefinition = GameCatalog.Quests["quest.first_echoes"];
        IReadOnlyList<string> arabicQuestJournal = QuestService.Instance.GetJournalLines(english: false);
        IReadOnlyList<string> englishQuestJournal = QuestService.Instance.GetJournalLines(english: true);
        Check(arabicQuestJournal.Contains(firstEchoesDefinition.NameAr) &&
            arabicQuestJournal.Contains(firstEchoesDefinition.DescriptionAr) &&
            arabicQuestJournal.Any(line => line.Contains(
                firstEchoesDefinition.Objectives[0].DescriptionAr, StringComparison.Ordinal) &&
                line.Contains("(0/2)", StringComparison.Ordinal)) &&
            englishQuestJournal.Contains(firstEchoesDefinition.NameEn) &&
            englishQuestJournal.Contains(firstEchoesDefinition.DescriptionEn) &&
            englishQuestJournal.Any(line => line.Contains(
                firstEchoesDefinition.Objectives[0].DescriptionEn, StringComparison.Ordinal) &&
                line.Contains("(0/2)", StringComparison.Ordinal)),
            "unity_quest_log_journal_renders_arabic_and_english_titles_descriptions_and_objectives");
        Check(QuestService.Instance.AddProgressBySignal("combat.enemy_defeated") == 1,
            "quest_first_objective_signal");
        Check(QuestService.Instance.AddProgressBySignal("combat.enemy_defeated") == 1,
            "quest_first_objective_second_kill");
        Check(QuestService.Instance.AddProgressBySignal("world.treasure_opened") == 1,
            "quest_second_objective_signal");
        Check(!QuestService.Instance.ActiveQuests.ContainsKey("quest.first_echoes") &&
            QuestService.Instance.CompletedQuests.Contains("quest.first_echoes"),
            "multi_objective_completion_auto_claims_and_persists_completed_quest");
        IReadOnlyList<string> completedArabicJournal = QuestService.Instance.GetJournalLines(english: false);
        IReadOnlyList<string> completedEnglishJournal = QuestService.Instance.GetJournalLines(english: true);
        Check(completedArabicJournal.Any(line =>
                line.Contains(firstEchoesDefinition.NameAr, StringComparison.Ordinal) &&
                line.Contains("مكتملة", StringComparison.Ordinal)) &&
            completedEnglishJournal.Any(line =>
                line.Contains(firstEchoesDefinition.NameEn, StringComparison.Ordinal) &&
                line.Contains("Completed", StringComparison.Ordinal)),
            "unity_quest_log_journal_lists_completed_quests_in_arabic_and_english");
        Check(TestEmptyQuestJournalState(),
            "unity_quest_log_displays_bilingual_empty_state_without_active_or_completed_quests");
        Check(!QuestService.Instance.ClaimReward("quest.first_echoes"),
            "unity_quest_log_rejects_a_second_manual_reward_claim");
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
                ["world.location_discovered.loc.citadel.ashen_archive", "world.mechanism_activated"])
        };

        bool sideQuestDataIsComplete = regionalSideQuests.All(entry =>
            GameCatalog.NpcById.TryGetValue(entry.NpcId, out NpcDefinition? npc) &&
            npc.QuestId == entry.QuestId &&
            GameCatalog.Quests.TryGetValue(entry.QuestId, out QuestDefinition? quest) &&
            quest.Objectives.Count == 2 &&
            quest.Objectives.Select(objective => objective.SignalId)
                .SequenceEqual(entry.Signals) &&
            quest.ExperienceReward > 0 && quest.CurrencyReward > 0);
        Check(GameCatalog.Quests.Count == 18 && sideQuestDataIsComplete,
            "five_bilingual_regional_side_quests_are_bound_to_real_npcs_and_world_signals_and_five_weather_story_quests_are_registered");

        bool alenCavernWasDiscoveredEarly =
            WorldService.Instance.DiscoverLocation("loc.verdant.rootbound_cavern");
        bool alenQuestAccepted = QuestService.Instance.Accept("quest.verdant.roots_that_remember");
        bool priorDiscoveryWasReconciled =
            QuestService.Instance.ActiveQuests.TryGetValue(
                "quest.verdant.roots_that_remember", out QuestProgress? alenInitialProgress) &&
            alenInitialProgress.ObjectiveProgress.GetValueOrDefault("alen.find_cavern") == 1;
        int alenCurrencyBeforeReward = GameState.Instance.Currency;
        int herbsGathered = QuestService.Instance.AddProgressBySignal(
            "world.resource_gathered.item.healing_herb", 2);
        int cavernDiscovered = QuestService.Instance.AddProgressBySignal(
            "world.location_discovered.loc.verdant.rootbound_cavern");
        bool alenQuestCompletedAndAutoClaimed =
            QuestService.Instance.CompletedQuests.Contains("quest.verdant.roots_that_remember") &&
            !QuestService.Instance.ActiveQuests.ContainsKey("quest.verdant.roots_that_remember");
        int alenExpectedCurrencyReward =
            GameCatalog.Quests["quest.verdant.roots_that_remember"].CurrencyReward;
        bool alenQuestRewardGranted =
            GameState.Instance.Currency == alenCurrencyBeforeReward + alenExpectedCurrencyReward;
        Check(alenCavernWasDiscoveredEarly && alenQuestAccepted && priorDiscoveryWasReconciled &&
            herbsGathered == 1 && cavernDiscovered == 0 &&
            alenQuestCompletedAndAutoClaimed && alenQuestRewardGranted,
            "regional_side_quest_progresses_from_real_resource_and_discovery_signals_and_auto_claims_reward");

        bool CompleteRegionalQuest(string questId, params Action[] worldEvents)
        {
            if (!GameCatalog.Quests.TryGetValue(questId, out QuestDefinition? definition))
                return false;
            int currencyBeforeReward = GameState.Instance.Currency;
            if (!QuestService.Instance.Accept(questId)) return false;
            foreach (Action worldEvent in worldEvents)
                worldEvent();
            return QuestService.Instance.CompletedQuests.Contains(questId) &&
                !QuestService.Instance.ActiveQuests.ContainsKey(questId) &&
                GameState.Instance.Currency == currencyBeforeReward + definition.CurrencyReward;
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
            () => WorldService.Instance.DiscoverLocation("loc.citadel.ashen_archive"));
        GameState.Instance.CurrentRegion = previousRegionForQuestTests;

        Check(baranQuestCompleted && heliaQuestCompleted && sadaQuestCompleted &&
            orinQuestCompleted && GameCatalog.Quests.Count == 18,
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
        Check(RegionalFoliageStreamer.SampleTerrainHeight("verdant_reach", 0f, 0f) >= -1f &&
            RegionalFoliageStreamer.SampleTerrainHeight("frostveil", -13f, 0f) >
                RegionalFoliageStreamer.SampleTerrainHeight("frostveil", 0f, 0f) &&
            RegionalFoliageStreamer.IsFoliagePointValid("verdant_reach", 0f, 0f) &&
            !RegionalFoliageStreamer.IsFoliagePointValid("verdant_reach", -4.6f, 0f) &&
            !RegionalFoliageStreamer.IsFoliagePointValid("frostveil", -18f, -17f) &&
            !RegionalFoliageStreamer.IsFoliagePointValid("drowned_mire", -18f, -17f) &&
            !RegionalFoliageStreamer.IsFoliagePointValid("hollow_citadel", -18f, -18f) &&
            !RegionalFoliageStreamer.IsFoliagePointValid("ember_scar", 24f, 23f) &&
            !RegionalFoliageStreamer.IsFoliagePointValid("ember_scar", 38f, 34f) &&
            !RegionalFoliageStreamer.IsFoliagePointValid("ember_scar", -40f, 34f) &&
            RegionalFoliageStreamer.IsFoliagePointValid("ember_scar", 5f, 45f) &&
            !RegionalFoliageStreamer.IsFoliagePointValid("frostveil", -27f, 26f) &&
            !RegionalFoliageStreamer.IsFoliagePointValid("frostveil", -39f, 36f) &&
            !RegionalFoliageStreamer.IsFoliagePointValid("frostveil", 39f, -36f) &&
            !RegionalFoliageStreamer.IsFoliagePointValid("drowned_mire", 27f, -26f) &&
            !RegionalFoliageStreamer.IsFoliagePointValid("drowned_mire", 39f, -36f) &&
            !RegionalFoliageStreamer.IsFoliagePointValid("drowned_mire", -40f, 36f) &&
            !RegionalFoliageStreamer.IsFoliagePointValid("hollow_citadel", 27f, 24f) &&
            RegionalFoliageStreamer.IsFoliagePointValid("hollow_citadel", 5f, 40f) &&
            !RegionalFoliageStreamer.IsFoliagePointValid("hollow_citadel", -40f, -36f) &&
            !RegionalFoliageStreamer.IsFoliagePointValid("hollow_citadel", 39f, 36f) &&
            !RegionalFoliageStreamer.IsFoliagePointValid("hollow_citadel", 18f, 36f) &&
            RegionalFoliageStreamer.GetRegionHalfExtent("hollow_citadel") == 56f &&
            RegionalFoliageStreamer.GetGrassBudget("verdant_reach", "ultra", 0) >
                RegionalFoliageStreamer.GetGrassBudget("verdant_reach", "low", 0) &&
            RegionalFoliageStreamer.GetGrassBudget("verdant_reach", "high", 3) == 0 &&
            new[] { "verdant_reach", "ember_scar", "frostveil", "drowned_mire", "hollow_citadel" }
                .All(region => RegionalFoliageStreamer.GetUnderstoryDetailBudget(region, "medium", 0) > 0) &&
            new[] { "verdant_reach", "ember_scar", "frostveil", "drowned_mire", "hollow_citadel" }
                .Select(RegionalFoliageStreamer.GetUnderstoryColor)
                .Select(color => color.ToHtml())
                .Distinct(StringComparer.OrdinalIgnoreCase).Count() == 5,
            "five_biome_foliage_streamer_uses_deterministic_terrain_path_masks_and_tiered_mobile_budgets");
        Check(await TestRegionalFoliageRuntimeStreaming(),
            "regional_multimesh_foliage_streamer_builds_live_cells_and_releases_worker_and_scene_resources");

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
        Check(await TestWorkerThreadSaveRoundTrip(),
            "worker_thread_autosave_serializes_off_thread_and_roundtrips_a_checksum_verified_slot");
        Check(TestUnityLegacySaveV8Migration(),
            "unity_schema_v8_real_save_file_migrates_all_progression_inventory_quest_world_and_mobile_settings_without_losing_source");

        // Explicitly release the generated player/playback objects while the
        // AudioManager is still inside the SceneTree; _ExitTree repeats this as
        // a safety fallback for normal application shutdown.
        AudioManager.Instance.ShutdownAudioResources();
        Check(AudioManager.Instance.AudioResourcesReleased,
            "all_generator_playback_and_spatial_wav_players_are_freed_before_engine_shutdown");

        GD.Print($"GODOT_TESTS_PASSED={_passed} GODOT_TESTS_FAILED={_failed}");

        // Release imported AnimationMixer target caches while every rig is
        // still addressable, then let scene/physics/render servers process teardown.
        ReleaseAnimationCaches(this);

        // Flush queued nodes, physics shapes and renderer instances before the
        // headless test process exits. Short-lived presentation used by an assertion
        // is freed explicitly immediately after that assertion.
        GetTree().CreateTimer(.12).Timeout += FinishTestRunnerAfterCleanup;
    }

    private async void FinishTestRunnerAfterCleanup()
    {
        SceneTree tree = GetTree();
        Node[] fixtures = GetChildren().ToArray();
        ReleaseAnimationCaches(this);
        foreach (Node fixture in fixtures)
        {
            if (GodotObject.IsInstanceValid(fixture) && !fixture.IsQueuedForDeletion())
                fixture.QueueFree();
        }

        await ToSignal(tree, SceneTree.SignalName.ProcessFrame);
        await ToSignal(tree, SceneTree.SignalName.PhysicsFrame);
        await ToSignal(tree, SceneTree.SignalName.ProcessFrame);

        // These are explicit process-local caches, not global scene resources.
        // Once every test fixture has exited, drop their references so texture,
        // shader and image RIDs can be reclaimed before the headless process quits.
        global::EchoesOfTheRift.Editor.EotrProceduralPbrTextureFactory.ClearCache();
        World.RegionalInteriorComposer.ClearRuntimeShaderCache();
        await ToSignal(tree, SceneTree.SignalName.ProcessFrame);

        global::System.GC.Collect();
        global::System.GC.WaitForPendingFinalizers();
        global::System.GC.Collect();
        await ToSignal(tree, SceneTree.SignalName.ProcessFrame);

        long managedMemoryBytes = global::System.GC.GetTotalMemory(false);
        GD.Print($"[EOTR][TEST_CLEANUP] queued={fixtures.Length}; " +
            $"remaining={GetChildCount()}; managedMemory={managedMemoryBytes} bytes.");
        ReportDetachedNodeAudit(tree);
        tree.Quit(_failed == 0 ? 0 : 1);
    }

    private async Task<bool> TestWorkerThreadSaveRoundTrip()
    {
        const int slot = 2;
        GameState state = GameState.Instance;
        PlayerSnapshot original = state.Capture();
        string saveDirectory = Path.Combine(OS.GetUserDataDir(), "saves");
        string primaryPath = Path.Combine(saveDirectory, $"slot_{slot}.json");
        string backupPath = primaryPath + ".bak";
        string[] savePaths =
        [
            primaryPath,
            backupPath,
            primaryPath + ".tmp",
            backupPath + ".tmp"
        ];

        var originalFiles = new Dictionary<string, byte[]>(StringComparer.Ordinal);
        foreach (string path in savePaths)
            if (File.Exists(path))
                originalFiles[path] = File.ReadAllBytes(path);

        Vector3 firstPosition = new(44f, 2.5f, -36f);
        Vector3 secondPosition = new(-28f, 3.5f, 41f);

        try
        {
            state.PlayerPosition = firstPosition;
            if (!SaveService.Instance.QueueSaveSlot(slot))
                return false;

            for (int frame = 0; frame < 120 && SaveService.Instance.IsAsyncSavePending; frame++)
                await ToSignal(GetTree(), SceneTree.SignalName.ProcessFrame);

            if (SaveService.Instance.IsAsyncSavePending ||
                !SaveService.Instance.HasSlot(slot) ||
                !File.Exists(primaryPath))
                return false;

            // Commit a second valid primary so the first worker save becomes the
            // backup. Corrupt only the primary to emulate power loss / truncation.
            state.PlayerPosition = secondPosition;
            if (!SaveService.Instance.SaveSlot(slot) || !File.Exists(backupPath))
                return false;

            File.WriteAllText(primaryPath, "{ interrupted-save");
            state.PlayerPosition = Vector3.Zero;
            if (!SaveService.Instance.LoadSlot(slot))
                return false;

            return state.PlayerPosition.IsEqualApprox(firstPosition);
        }
        finally
        {
            state.Restore(original);
            foreach (string path in savePaths)
            {
                if (File.Exists(path))
                    File.Delete(path);
                if (originalFiles.TryGetValue(path, out byte[]? bytes))
                    File.WriteAllBytes(path, bytes);
            }
        }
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

    private async Task<bool> TestOriginalHeroFormVisualSwitching()
    {
        PackedScene? packed = LoadUncachedTestScene("res://scenes/actors/player.tscn");
        if (packed is null || !packed.CanInstantiate())
            return false;

        Actors.PlayerCharacter? player = packed.Instantiate<Actors.PlayerCharacter>();
        if (player is null)
            return false;

        PlayerSnapshot stateSnapshot = GameState.Instance.Capture();
        AddChild(player);
        await ToSignal(GetTree(), SceneTree.SignalName.ProcessFrame);

        Node3D visual = player.GetNode<Node3D>("Visual");
        Actors.HeroAnimationDriver driver =
            player.GetNode<Actors.HeroAnimationDriver>("HeroAnimationDriver");

        bool originalBaseRigIsActive = HasSingleImportedHero(visual, "RiftAwakening") &&
            driver.HasAnimationTree &&
            driver.AvailableClips.Contains("Idle") &&
            driver.AvailableClips.Contains("Walk") &&
            driver.AvailableClips.Contains("Run");

        string[] forms =
        [
            "wildheart_ascension",
            "astral_ascendant",
            "rift_sovereign",
            "rift_awakening"
        ];
        string[] suffixes =
        [
            "WildheartAscension",
            "AstralAscendant",
            "RiftSovereign",
            "RiftAwakening"
        ];
        string[] uniqueClips =
        [
            "Finisher_Wildheart",
            "Technique_CelestialSpear",
            "Ultimate_VoidImpact",
            "Technique_RiftBlast"
        ];

        bool everySwitchUsesOneOriginalRig = true;
        bool everyFormHasItsOwnLayeredPbrArmour = true;
        for (int index = 0; index < forms.Length; index++)
        {
            player.ApplyFormVisual(forms[index]);
            await ToSignal(GetTree(), SceneTree.SignalName.ProcessFrame);

            bool correctModel = HasSingleImportedHero(visual, suffixes[index]);
            bool correctAnimationTree = driver.HasAnimationTree &&
                driver.AvailableClips.Contains("Idle") &&
                driver.AvailableClips.Contains("Walk") &&
                driver.AvailableClips.Contains(uniqueClips[index]);
            Skeleton3D? activeSkeleton = FindDescendants<Skeleton3D>(visual)
                .OrderByDescending(skeleton => skeleton.GetBoneCount())
                .FirstOrDefault();
            MeshInstance3D[] armourDetails = FindDescendants<MeshInstance3D>(visual)
                .Where(mesh => mesh.IsInGroup("hero_armor_detail"))
                .ToArray();
            bool armourUsesImportedMobilePbr = activeSkeleton is not null &&
                activeSkeleton.HasMeta("eotr_aaa_armor_layer") &&
                activeSkeleton.GetMeta("eotr_aaa_armor_form", "").ToString() == forms[index] &&
                armourDetails.Length >= 10 &&
                armourDetails.All(mesh =>
                    mesh.MaterialOverride is ShaderMaterial material &&
                    material.Shader?.ResourcePath == "res://shaders/eotr_character_pbr_mobile.gdshader" &&
                    material.GetShaderParameter("vertex_tint_strength").As<float>() > .6f);
            everyFormHasItsOwnLayeredPbrArmour &= armourUsesImportedMobilePbr;
            bool invalidFormIsNonDestructive = true;
            if (index == 0)
            {
                player.ApplyFormVisual("form.invalid");
                await ToSignal(GetTree(), SceneTree.SignalName.ProcessFrame);
                invalidFormIsNonDestructive =
                    HasSingleImportedHero(visual, suffixes[index]) &&
                    driver.HasAnimationTree &&
                    driver.AvailableClips.Contains(uniqueClips[index]);
            }
            everySwitchUsesOneOriginalRig &= correctModel &&
                correctAnimationTree && invalidFormIsNonDestructive;
        }

        player.QueueFree();
        await ToSignal(GetTree(), SceneTree.SignalName.ProcessFrame);
        GameState.Instance.Restore(stateSnapshot);
        return originalBaseRigIsActive && everySwitchUsesOneOriginalRig &&
            everyFormHasItsOwnLayeredPbrArmour;
    }

    private static PackedScene? LoadUncachedTestScene(string path)
    {
        // Acceptance fixtures must not populate ResourceLoader's process-wide
        // deep cache with FBX skins, animation libraries, meshes and materials.
        // Production scene loading remains unchanged; this helper is test-only.
        return ResourceLoader.Load<PackedScene>(
            path, "PackedScene", ResourceLoader.CacheMode.IgnoreDeep);
    }

    private static bool HasSingleImportedHero(Node3D visual, string expectedSuffix)
    {
        Node[] imported = visual.GetChildren()
            .Where(child => child.Name.ToString().StartsWith(
                "ImportedForm_", StringComparison.Ordinal))
            .ToArray();
        return imported.Length == 1 &&
            imported[0].Name.ToString() == "ImportedForm_" + expectedSuffix &&
            imported[0] is Node3D;
    }

    private bool TestRegionalGatePortalVisuals()
    {
        string[] destinationRegions =
        [
            "ember_scar",
            "frostveil",
            "drowned_mire",
            "hollow_citadel"
        ];
        var auraColors = new HashSet<Color>();
        bool allPortalsComplete = true;

        foreach (string destination in destinationRegions)
        {
            var portal = new RegionGatePortalVisual
            {
                Name = "RegionalPortalVisualAcceptance_" + destination
            };
            portal.Configure(destination);
            AddChild(portal);

            try
            {
                MeshInstance3D? leftPillar =
                    portal.GetNodeOrNull<MeshInstance3D>("Portal_LeftPillar");
                MeshInstance3D? rightPillar =
                    portal.GetNodeOrNull<MeshInstance3D>("Portal_RightPillar");
                MeshInstance3D? lintel =
                    portal.GetNodeOrNull<MeshInstance3D>("Portal_UpperLintel");
                MeshInstance3D? outerRing =
                    portal.GetNodeOrNull<MeshInstance3D>("Portal_OuterEnergyRing");
                MeshInstance3D? innerRing =
                    portal.GetNodeOrNull<MeshInstance3D>("Portal_OrbitingEnergyRing");
                MeshInstance3D? membrane =
                    portal.GetNodeOrNull<MeshInstance3D>("Portal_RiftMembrane");
                OmniLight3D? glow =
                    portal.GetNodeOrNull<OmniLight3D>("Portal_RiftGlow");
                ShaderMaterial? material = membrane?.MaterialOverride as ShaderMaterial;
                Shader? shader = material?.Shader;

                bool frameComplete =
                    leftPillar?.Mesh is BoxMesh &&
                    rightPillar?.Mesh is BoxMesh &&
                    lintel?.Mesh is BoxMesh &&
                    portal.GetNodeOrNull<MeshInstance3D>("Portal_LeftFoot")?.Mesh is BoxMesh &&
                    portal.GetNodeOrNull<MeshInstance3D>("Portal_RightFoot")?.Mesh is BoxMesh;
                bool energyComplete =
                    outerRing?.Mesh is TorusMesh &&
                    innerRing?.Mesh is TorusMesh &&
                    membrane?.Mesh is PlaneMesh &&
                    shader is not null &&
                    shader.Code.Contains("TIME", StringComparison.Ordinal) &&
                    !shader.Code.Contains("SCREEN_TEXTURE", StringComparison.Ordinal) &&
                    !shader.Code.Contains("DEPTH_TEXTURE", StringComparison.Ordinal) &&
                    glow is not null && glow.LightEnergy > 0f && !glow.ShadowEnabled;
                bool configured =
                    material is not null &&
                    Math.Abs(material.GetShaderParameter("flow_speed").As<float>() - 1.35f) < .001f &&
                    Math.Abs(material.GetShaderParameter("glow_strength").As<float>() - 1.8f) < .001f;
                if (configured)
                    auraColors.Add(material!.GetShaderParameter("portal_color").AsColor());

                allPortalsComplete &= frameComplete && energyComplete && configured &&
                    portal.GetChildCount() >= 10 &&
                    portal.IsProcessing();
            }
            finally
            {
                if (GodotObject.IsInstanceValid(portal) && portal.IsInsideTree())
                    portal.Free();
            }
        }

        return allPortalsComplete && auraColors.Count == destinationRegions.Length;
    }

    private async Task<bool> TestCombatImpactFeedback()
    {
        var parent = new Node3D { Name = "CombatImpactFeedbackAcceptanceRoot" };
        AddChild(parent);

        int cacheCountBefore = CombatImpactFeedback.CachedStyleResourceSetCount;
        bool normalSpawned = CombatImpactFeedback.Spawn(
            parent, new Vector3(2f, 1f, -3f), Vector3.Forward, "spear");
        Node3D? normal = parent.GetChildCount() > 0
            ? parent.GetChild(0) as Node3D
            : null;
        int cacheCountAfterFirst = CombatImpactFeedback.CachedStyleResourceSetCount;
        bool normalReady = normalSpawned && normal is not null &&
            normal.GetNodeOrNull<MeshInstance3D>("ImpactFlash")?.Mesh is SphereMesh &&
            normal.GetNodeOrNull<MeshInstance3D>("ImpactEnergyRing")?.Mesh is TorusMesh &&
            normal.GetNodeOrNull<GpuParticles3D>("ImpactSparks") is GpuParticles3D normalSparks &&
            normalSparks.OneShot && normalSparks.Amount == 8;

        bool repeatedSpawned = CombatImpactFeedback.Spawn(
            parent, new Vector3(2.2f, 1f, -3f), Vector3.Forward, "spear");
        Node3D? repeated = parent.GetChildCount() > 1
            ? parent.GetChild(1) as Node3D
            : null;
        MeshInstance3D? normalFlash = normal?.GetNodeOrNull<MeshInstance3D>("ImpactFlash");
        MeshInstance3D? repeatedFlash = repeated?.GetNodeOrNull<MeshInstance3D>("ImpactFlash");
        int cacheCountAfterRepeated = CombatImpactFeedback.CachedStyleResourceSetCount;
        bool resourceCacheReused = repeatedSpawned &&
            normalFlash?.Mesh is not null && repeatedFlash?.Mesh is not null &&
            normalFlash.Mesh.GetInstanceId() == repeatedFlash.Mesh.GetInstanceId() &&
            normalFlash.MaterialOverride is not null && repeatedFlash.MaterialOverride is not null &&
            normalFlash.MaterialOverride.GetInstanceId() == repeatedFlash.MaterialOverride.GetInstanceId() &&
            cacheCountAfterRepeated == cacheCountAfterFirst &&
            cacheCountAfterFirst >= cacheCountBefore &&
            cacheCountAfterFirst <= cacheCountBefore + 1;

        bool criticalSpawned = CombatImpactFeedback.Spawn(
            parent, new Vector3(2f, 1.4f, -3f), Vector3.Forward, "greatsword", critical: true);
        Node3D? critical = parent.GetChildCount() > 2
            ? parent.GetChild(2) as Node3D
            : null;
        int cacheCountAfterCritical = CombatImpactFeedback.CachedStyleResourceSetCount;
        bool criticalReady = criticalSpawned && critical is not null &&
            critical.GetNodeOrNull<GpuParticles3D>("ImpactSparks") is GpuParticles3D criticalSparks &&
            criticalSparks.OneShot && criticalSparks.Amount == 12;

        Color criticalColor = CombatImpactFeedback.ResolveImpactColor("spear", critical: true);
        bool criticalColorCorrect = criticalColor.IsEqualApprox(new Color(1f, .72f, .20f, 1f));

        bool astralSpawned = CombatImpactFeedback.Spawn(
            parent, new Vector3(2.4f, 1.2f, -3f), Vector3.Forward,
            "spear", formId: "astral_ascendant");
        Node3D? astral = parent.GetChildCount() > 3
            ? parent.GetChild(parent.GetChildCount() - 1) as Node3D
            : null;
        StandardMaterial3D? astralFlashMaterial =
            astral?.GetNodeOrNull<MeshInstance3D>("ImpactFlash")?.MaterialOverride as StandardMaterial3D;
        Color astralImpact = CombatImpactFeedback.ResolveImpactColor(
            "spear", critical: false, formId: "astral_ascendant");
        Color sovereignImpact = CombatImpactFeedback.ResolveImpactColor(
            "spear", critical: false, formId: "rift_sovereign");
        bool formImpactMatches = astralSpawned && astral is not null &&
            astral.HasMeta("eotr_impact_form_id") &&
            astral.GetMeta("eotr_impact_form_id").AsString() == "astral_ascendant" &&
            astralFlashMaterial is not null &&
            astralFlashMaterial.AlbedoColor.IsEqualApprox(astralImpact) &&
            !astralImpact.IsEqualApprox(sovereignImpact);

        Check(normalReady, "weapon_impact_creates_flash_energy_ring_and_eight_one_shot_sparks");
        Check(formImpactMatches,
            "weapon_impact_flash_ring_and_sparks_use_the_active_transformation_palette");

        Color astralProjectile = EnergyProjectile.ResolveProjectileColor(
            "spear", "astral_ascendant");
        Color sovereignProjectile = EnergyProjectile.ResolveProjectileColor(
            "spear", "rift_sovereign");
        Color hostileProjectile = EnergyProjectile.ResolveProjectileColor(
            "spear", "astral_ascendant", hostile: true);
        bool projectilePaletteMatches =
            !astralProjectile.IsEqualApprox(sovereignProjectile) &&
            hostileProjectile.IsEqualApprox(new Color(.05f, .45f, 1f, .82f));
        Check(projectilePaletteMatches,
            "player_projectile_materials_follow_form_identity_and_hostile_projectiles_keep_enemy_palette");

        Color astralDamageNumber =
            EnemyCharacter.ResolveDamageNumberColor(false, "astral_ascendant");
        Color sovereignDamageNumber =
            EnemyCharacter.ResolveDamageNumberColor(false, "rift_sovereign");
        Color criticalDamageNumber =
            EnemyCharacter.ResolveDamageNumberColor(true, "astral_ascendant");
        bool damageNumbersFollowForm =
            !astralDamageNumber.IsEqualApprox(sovereignDamageNumber) &&
            criticalDamageNumber.IsEqualApprox(new Color(1f, .78f, .20f, 1f));
        Check(damageNumbersFollowForm,
            "damage_numbers_follow_the_active_hero_palette_while_critical_numbers_stay_gold");
        Check(resourceCacheReused,
            "repeated_weapon_impacts_reuse_cached_mesh_material_and_particle_resources");
        bool criticalCacheStable = cacheCountAfterCritical == cacheCountAfterFirst ||
            cacheCountAfterCritical == cacheCountAfterFirst + 1;
        Check(criticalReady && criticalColorCorrect && criticalCacheStable,
            "critical_weapon_impact_uses_gold_color_and_twelve_one_shot_sparks");

        await ToSignal(GetTree().CreateTimer(.36), SceneTreeTimer.SignalName.Timeout);
        await ToSignal(GetTree(), SceneTree.SignalName.ProcessFrame);
        await ToSignal(GetTree(), SceneTree.SignalName.ProcessFrame);
        bool effectsCleaned = parent.GetChildCount() == 0;
        GD.Print($"[EOTR][IMPACT_FEEDBACK_TEST] cache={cacheCountBefore}->{cacheCountAfterFirst}->{cacheCountAfterRepeated}->{cacheCountAfterCritical}; " +
            $"normal={normalReady}; reuse={resourceCacheReused}; critical={criticalReady}; " +
            $"gold={criticalColorCorrect}; formPalette={formImpactMatches}; " +
            $"childrenAfterLifetime={parent.GetChildCount()}; cleaned={effectsCleaned}.");
        parent.QueueFree();
        await ToSignal(GetTree(), SceneTree.SignalName.ProcessFrame);
        return normalReady && resourceCacheReused && criticalReady &&
            criticalColorCorrect && formImpactMatches &&
            projectilePaletteMatches && effectsCleaned;
    }

    private static HashSet<string> GetSkinBoundBoneNames(
        MeshInstance3D mesh, Skeleton3D skeleton)
    {
        var result = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        Skin? skin = mesh.Skin;
        if (mesh.Mesh is null || skin is null)
            return result;

        for (int bindIndex = 0; bindIndex < skin.GetBindCount(); bindIndex++)
        {
            string bindName = skin.GetBindName(bindIndex).ToString();
            if (string.IsNullOrWhiteSpace(bindName))
            {
                int boneIndex = skin.GetBindBone(bindIndex);
                if (boneIndex >= 0 && boneIndex < skeleton.GetBoneCount())
                    bindName = skeleton.GetBoneName(boneIndex).ToString();
            }

            if (!string.IsNullOrWhiteSpace(bindName))
                result.Add(bindName);
        }

        return result;
    }

    private static bool WeaponMeshBindsToHands(
        Node3D heroRoot, Skeleton3D skeleton,
        string weaponStyle, params string[] requiredHands)
    {
        MeshInstance3D? mesh = FindDescendants<MeshInstance3D>(heroRoot)
            .SingleOrDefault(item => item.Mesh is not null &&
                item.Name.ToString().EndsWith(
                    "_WeaponVisual_" + weaponStyle, StringComparison.OrdinalIgnoreCase));
        if (mesh is null || mesh.Skin is null || mesh.Skin.GetBindCount() == 0)
            return false;

        HashSet<string> boundNames = GetSkinBoundBoneNames(mesh, skeleton);
        return requiredHands.All(boundNames.Contains);
    }

    private static bool TestProductionActorFacialRigs()
    {
        var scenes = new List<(string Id, string Path)>();
        scenes.AddRange(GameCatalog.Enemies.Keys.Select(id =>
            ("enemy:" + id, World.ActorSceneCatalog.EnemyScenePath(id))));
        scenes.AddRange(GameCatalog.Bosses.Select(boss =>
            ("boss:" + boss.Id, World.ActorSceneCatalog.BossScenePath(boss.Id))));
        scenes.AddRange(GameCatalog.NpcById.Keys.Select(id =>
            ("npc:" + id, World.ActorSceneCatalog.NpcScenePath(id))));
        scenes.AddRange(World.RegionPopulationCatalog.AllMerchantIds.Select(id =>
            ("merchant:" + id, World.ActorSceneCatalog.MerchantScenePath(id))));

        string[] requiredBones =
        [
            "Jaw", "Eye_L", "Eye_R", "Brow_L", "Brow_R", "Eyelid_L", "Eyelid_R"
        ];
        string[] requiredExpressions =
        [
            "Facial_Blink", "Facial_Anger", "Facial_Surprise"
        ];
        if (scenes.Count != 33)
            return false;

        var failures = new List<string>();
        foreach ((string id, string path) in scenes)
        {
            // This acceptance sweep visits all 33 authored actor FBXs. Do not
            // populate the process-wide deep cache while validating streamed assets.
            PackedScene? packed = LoadUncachedTestScene(path);
            Node? root = packed?.Instantiate();
            if (root is null)
            {
                failures.Add(id + ":scene");
                continue;
            }

            try
            {
                Skeleton3D? skeleton =
                    FindDescendants<Skeleton3D>(root).FirstOrDefault();
                AnimationPlayer? animationPlayer =
                    FindDescendants<AnimationPlayer>(root).FirstOrDefault();
                if (skeleton is null || animationPlayer is null)
                {
                    failures.Add(id + ":skeleton_or_animation_player");
                    continue;
                }

                HashSet<string> bones = Enumerable.Range(0, skeleton.GetBoneCount())
                    .Select(index => skeleton.GetBoneName(index).ToString())
                    .ToHashSet(StringComparer.Ordinal);
                HashSet<string> clips = animationPlayer.GetAnimationList()
                    .Select(CanonicalClipName)
                    .ToHashSet(StringComparer.OrdinalIgnoreCase);

                string[] missingBones = requiredBones
                    .Where(name => !bones.Contains(name)).ToArray();
                string[] missingClips = requiredExpressions
                    .Where(name => !clips.Contains(name)).ToArray();
                if (missingBones.Length > 0 || missingClips.Length > 0)
                {
                    failures.Add(
                        id + ":bones=[" + string.Join(",", missingBones) +
                        "];clips=[" + string.Join(",", missingClips) + "]");
                }
            }
            finally
            {
                if (GodotObject.IsInstanceValid(root))
                    root.Free();
            }
        }

        if (failures.Count > 0)
        {
            GD.PushError("[EOTR][ACTOR_FACE_TEST] " + string.Join(" | ", failures.Take(12)));
            return false;
        }
        return true;
    }

    private static bool TestRegionalSettlementScenes()
    {
        int acceptedRegions = 0;
        foreach (RegionDefinition region in GameCatalog.Regions)
        {
            if (!World.RegionSceneCatalog.TryGetArtScenePath(
                    region.Id, out string artScenePath))
                return false;

            PackedScene? packed = LoadUncachedTestScene(artScenePath);
            Node? instance = packed?.Instantiate();
            if (instance is not Node3D root)
            {
                instance?.Free();
                return false;
            }

            try
            {
                MeshInstance3D[] meshes = FindDescendants<MeshInstance3D>(root)
                    .Where(mesh => mesh.Mesh is not null)
                    .ToArray();
                bool allLodsPresent = Enumerable.Range(0, 3).All(lod =>
                {
                    string markerName = $"SettlementLOD{lod}_Original";
                    string meshPrefix = $"SettlementLOD{lod}_";
                    MeshInstance3D[] lodMeshes = meshes
                        .Where(mesh => mesh.Name.ToString().StartsWith(
                            meshPrefix, StringComparison.Ordinal))
                        .ToArray();
                    Node3D? marker = root.GetNodeOrNull<Node3D>(markerName);
                    float expectedBegin = lod switch
                    {
                        0 => 0f,
                        1 => 42f,
                        _ => 90f
                    };
                    float expectedEnd = lod switch
                    {
                        0 => 42f,
                        1 => 90f,
                        _ => 190f
                    };
                    return marker is not null && lodMeshes.Length > 0 &&
                        lodMeshes.All(mesh =>
                            Mathf.IsEqualApprox(mesh.VisibilityRangeBegin, expectedBegin) &&
                            Mathf.IsEqualApprox(mesh.VisibilityRangeEnd, expectedEnd));
                });

                string collisionPrefix =
                    "Settlement_" + region.Id.Replace('.', '_') + "_";
                int settlementBodies = FindDescendants<StaticBody3D>(root)
                    .Count(body =>
                        body.Name.ToString().StartsWith(
                            collisionPrefix, StringComparison.Ordinal) &&
                        FindDescendants<CollisionShape3D>(body)
                            .Any(shape => shape.Shape is not null && !shape.Disabled));
                bool collisionReady =
                    root.GetNodeOrNull<Node3D>("OriginalSettlementCollision") is not null &&
                    settlementBodies > 0;
                bool lightmapReady = TestRegionalSettlementLightmapRig(
                    root, region.Id, out string lightmapFailure);
                if (!allLodsPresent || !collisionReady || !lightmapReady)
                {
                    GD.PushError(
                        $"[EOTR][TEST][SETTLEMENT] {region.Id}: " +
                        $"lods={allLodsPresent}; bodies={settlementBodies}; " +
                        $"lightmapReady={lightmapReady}; lightmapFailure={lightmapFailure}; " +
                        $"collisionMarker={root.GetNodeOrNull<Node3D>("OriginalSettlementCollision") is not null}.");
                    return false;
                }
                acceptedRegions++;
            }
            finally
            {
                if (GodotObject.IsInstanceValid(root))
                    root.Free();
            }
        }

        return acceptedRegions == GameCatalog.Regions.Count && acceptedRegions == 5;
    }

    private static bool TestRegionalSettlementLightmapRig(
        Node3D root,
        string regionId,
        out string failure)
    {
        failure = "";
        LightmapGI? lightmap = FindDescendants<LightmapGI>(root)
            .SingleOrDefault(node => node.Name == "SettlementLightmapGI");
        if (lightmap is null)
        {
            failure = "missing SettlementLightmapGI node";
            return false;
        }

        string bakeStatus = lightmap.HasMeta("eotr_lightmap_bake_status")
            ? lightmap.GetMeta("eotr_lightmap_bake_status").AsString()
            : "";
        if (bakeStatus is not ("uv2-ready-not-baked" or "baked-preserved" or "bake-invalidated"))
        {
            failure = "invalid bake status: " + bakeStatus;
            return false;
        }

        MeshInstance3D[] staticCandidates = FindDescendants<MeshInstance3D>(root)
            .Where(mesh => mesh.HasMeta("eotr_lightmap_static_candidate"))
            .ToArray();
        if (staticCandidates.Length == 0)
        {
            failure = "no imported static settlement meshes";
            return false;
        }

        int validUv2SurfaceCount = 0;
        foreach (MeshInstance3D mesh in staticCandidates)
        {
            if (mesh.Mesh is null || mesh.Get("gi_mode").AsInt32() != 1)
            {
                failure = "static LOD0 mesh is missing or not GI_MODE_STATIC: " + mesh.Name;
                return false;
            }

            for (int surface = 0; surface < mesh.Mesh.GetSurfaceCount(); surface++)
            {
                Godot.Collections.Array arrays = mesh.Mesh.SurfaceGetArrays(surface);
                if (arrays.Count <= (int)Mesh.ArrayType.TexUV2)
                {
                    failure = "imported static mesh has no UV2 surface array: " + mesh.Name;
                    return false;
                }

                Vector2[] uv2 = arrays[(int)Mesh.ArrayType.TexUV2].AsVector2Array();
                if (uv2.Length == 0 || uv2.Any(value =>
                    !float.IsFinite(value.X) || !float.IsFinite(value.Y) ||
                    value.X < -.001f || value.X > 1.001f ||
                    value.Y < -.001f || value.Y > 1.001f))
                {
                    failure = "imported static mesh has invalid UV2 coordinates: " + mesh.Name;
                    return false;
                }

                validUv2SurfaceCount++;
            }
        }

        ReflectionProbe[] interiorProbes = FindDescendants<ReflectionProbe>(root)
            .Where(probe => probe.Name.ToString().StartsWith(
                "SettlementInteriorReflection_", StringComparison.Ordinal))
            .ToArray();
        OmniLight3D[] interiorBakeLights = FindDescendants<OmniLight3D>(root)
            .Where(light => light.Name.ToString().StartsWith(
                "SettlementInteriorBakeLight_", StringComparison.Ordinal))
            .ToArray();

        if (interiorProbes.Length != 5 ||
            interiorProbes.Any(probe => !probe.Get("box_projection").AsBool() ||
                probe.UpdateMode != ReflectionProbe.UpdateModeEnum.Once) ||
            interiorBakeLights.Length != 15 ||
            interiorBakeLights.Any(light => light.Get("light_bake_mode").AsInt32() != 1))
        {
            failure = $"expected five box-reflection probes and fifteen BAKE_STATIC lights; " +
                $"probes={interiorProbes.Length}; lights={interiorBakeLights.Length}.";
            return false;
        }

        GD.Print(
            $"[EOTR][LIGHTMAP_ACCEPTANCE] {regionId}: " +
            $"staticMeshes={staticCandidates.Length}; uv2Surfaces={validUv2SurfaceCount}; " +
            $"interiorProbes={interiorProbes.Length}; staticBakeLights={interiorBakeLights.Length}; " +
            $"bakeStatus={bakeStatus}; editorBakeStillRequired={bakeStatus != "baked-preserved"}.");
        return true;
    }

    private async Task<bool> TestRegionalWorldActivityComposition()
    {
        var parent = new Node3D { Name = "RegionalActivityCompositionAcceptanceRoot" };
        AddChild(parent);

        bool everyInteriorComposed = true;
        bool everyInteriorHasBakedStaticLighting = true;
        int bakedInteriorSurfaceCount = 0;
        int interiorCount = 0;
        bool everyRegionComposed = true;
        int composedCount = 0;
        foreach (RegionDefinition region in GameCatalog.Regions)
        {
            if (!RegionalInteriorComposer.TryCompose(
                parent, region, out int createdInteriors, out string interiorFailure))
            {
                everyInteriorComposed = false;
                GD.PushError("[EOTR][TEST][INTERIOR] " + interiorFailure);
            }
            else
            {
                interiorCount += createdInteriors;
            }

            if (!RegionalActivityComposer.TryCompose(
                parent, region, out int created, out string failure))
            {
                everyRegionComposed = false;
                GD.PushError("[EOTR][TEST][WORLD_ACTIVITY] " + failure);
                continue;
            }
            composedCount += created;
        }

        RegionalNavigationBuilder[] interiorNavigationBuilders =
            FindDescendants<RegionalNavigationBuilder>(parent)
                .Where(builder => builder.IsInGroup("regional_interior_navigation_builders"))
                .ToArray();
        for (int frame = 0; frame < 600 &&
            interiorNavigationBuilders.Any(builder =>
                !builder.IsReady && string.IsNullOrWhiteSpace(builder.Failure)); frame++)
            await ToSignal(GetTree(), SceneTree.SignalName.PhysicsFrame);

        bool interiorNavigationReady =
            interiorNavigationBuilders.Length == RegionalInteriorCatalog.All.Count &&
            interiorNavigationBuilders.All(builder =>
                builder.IsReady && builder.PolygonCount > 0 &&
                string.IsNullOrWhiteSpace(builder.Failure));
        Check(interiorNavigationReady,
            "all_twelve_enterable_interiors_bake_and_register_queryable_recast_floor_corridor_navigation");

        bool allInteriorChamberPathsReachable = interiorNavigationReady;
        bool everyInteriorHasArchitecturalDetails = true;
        var interiorArchitectureReports = new List<string>();
        var interiorPathReports = new List<string>();
        foreach (RegionalInteriorDefinition definition in RegionalInteriorCatalog.All)
        {
            Node3D? interiorRoot = RegionalInteriorComposer.FindInterior(
                parent, definition.LocationId);
            if (interiorRoot is null)
            {
                allInteriorChamberPathsReachable = false;
                everyInteriorHasBakedStaticLighting = false;
                everyInteriorHasArchitecturalDetails = false;
                interiorArchitectureReports.Add(definition.LocationId + ": missing root");
                interiorPathReports.Add(definition.LocationId + ": missing root");
                continue;
            }

            MeshInstance3D[] roomMeshes = FindDescendants<MeshInstance3D>(interiorRoot).ToArray();
            HashSet<string> roomMeshNames = roomMeshes
                .Select(mesh => mesh.Name.ToString())
                .ToHashSet(StringComparer.Ordinal);
            bool roomHasDetailedArchitecture = Enumerable.Range(0, definition.ChamberCount)
                .All(chamber =>
                {
                    string[] requiredMeshes =
                    [
                        $"WallRelief_Backplate_{chamber}_-1",
                        $"WallRelief_Backplate_{chamber}_1",
                        $"WallSconce_Crystal_{chamber}_-1",
                        $"WallSconce_Crystal_{chamber}_1",
                        $"CeilingPendant_Crystal_{chamber}",
                        $"FloorCompass_Ring_{chamber}",
                        $"FloorCompass_NorthSouth_{chamber}"
                    ];
                    return requiredMeshes.All(name => roomMeshNames.Contains(name)) &&
                        requiredMeshes.All(name => roomMeshes.Any(mesh =>
                            mesh.Name.ToString() == name &&
                            mesh.MaterialOverride is ShaderMaterial material &&
                            material.Shader?.ResourcePath ==
                                "res://shaders/eotr_interior_surface_mobile.gdshader"));
                });
            everyInteriorHasArchitecturalDetails &= roomHasDetailedArchitecture;
            if (!roomHasDetailedArchitecture)
            {
                string[] missingMeshes = Enumerable.Range(0, definition.ChamberCount)
                    .SelectMany(chamber => new[]
                    {
                        $"WallRelief_Backplate_{chamber}_-1",
                        $"WallRelief_Backplate_{chamber}_1",
                        $"WallSconce_Crystal_{chamber}_-1",
                        $"WallSconce_Crystal_{chamber}_1",
                        $"CeilingPendant_Crystal_{chamber}",
                        $"FloorCompass_Ring_{chamber}",
                        $"FloorCompass_NorthSouth_{chamber}"
                    })
                    .Where(name => !roomMeshNames.Contains(name))
                    .ToArray();
                interiorArchitectureReports.Add(
                    $"{definition.LocationId}: missing={string.Join(",", missingMeshes)}");
            }

            MeshInstance3D[] interiorPbrSurfaces = FindDescendants<MeshInstance3D>(interiorRoot)
                .Where(mesh => mesh.MaterialOverride is ShaderMaterial material &&
                    material.Shader?.ResourcePath == "res://shaders/eotr_interior_surface_mobile.gdshader")
                .ToArray();
            int bakeEnabledCount = 0;
            int bakeTextureCount = 0;
            int bakeStrengthCount = 0;
            var failedBakeSurfaces = new List<string>();
            foreach (MeshInstance3D mesh in interiorPbrSurfaces)
            {
                var material = (ShaderMaterial)mesh.MaterialOverride!;
                bool enabled = material.GetShaderParameter("use_baked_lightmap").As<bool>();
                Texture2D? lightMap = material.GetShaderParameter("baked_lightmap_texture").As<Texture2D>();
                float strength = material.GetShaderParameter("baked_light_strength").As<float>();
                if (enabled) bakeEnabledCount++;
                if (lightMap is not null && GodotObject.IsInstanceValid(lightMap)) bakeTextureCount++;
                if (strength >= .5f) bakeStrengthCount++;
                if (!enabled || lightMap is null || strength < .5f)
                    failedBakeSurfaces.Add(
                        $"{mesh.Name}:enabled={enabled};texture={lightMap is not null};strength={strength:F2}");
            }

            bool interiorStaticBakeReady =
                interiorPbrSurfaces.Length >= definition.ChamberCount * 12 &&
                bakeEnabledCount == interiorPbrSurfaces.Length &&
                bakeTextureCount == interiorPbrSurfaces.Length &&
                bakeStrengthCount == interiorPbrSurfaces.Length;
            if (!interiorStaticBakeReady)
                GD.PushWarning($"[EOTR][INTERIOR_BAKED_LIGHT_FAIL] {definition.LocationId}: " +
                    $"surfaces={interiorPbrSurfaces.Length}; enabled={bakeEnabledCount}; " +
                    $"textures={bakeTextureCount}; strength={bakeStrengthCount}; " +
                    $"examples={string.Join(" | ", failedBakeSurfaces.Take(5))}.");
            everyInteriorHasBakedStaticLighting &= interiorStaticBakeReady;
            bakedInteriorSurfaceCount += interiorPbrSurfaces.Length;

            Rid interiorMap = interiorRoot.GetWorld3D().NavigationMap;
            Vector3 requestedStart = interiorRoot.ToGlobal(
                new Vector3(0f, .15f, 1.0f));
            Vector3 requestedEnd = interiorRoot.ToGlobal(
                new Vector3(0f, .15f, -(definition.ChamberCount - 1) * 17f));
            Vector3 mapStart = NavigationServer3D.MapGetClosestPoint(
                interiorMap, requestedStart);
            Vector3 mapEnd = NavigationServer3D.MapGetClosestPoint(
                interiorMap, requestedEnd);
            Vector3[] chamberPath = NavigationServer3D.MapGetPath(
                interiorMap, mapStart, mapEnd,
                optimize: true, navigationLayers: 1);
            bool connected = mapStart.DistanceTo(requestedStart) <= 1.5f &&
                mapEnd.DistanceTo(requestedEnd) <= 1.5f &&
                chamberPath.Length >= 2 &&
                chamberPath.Select((point, index) => index == 0
                    ? 0f
                    : point.DistanceTo(chamberPath[index - 1])).Sum() >=
                    16f * (definition.ChamberCount - 1);
            allInteriorChamberPathsReachable &= connected;
            interiorPathReports.Add(
                $"{definition.LocationId}: chambers={definition.ChamberCount}; " +
                $"pathPoints={chamberPath.Length}; connected={connected}");
        }

        Check(allInteriorChamberPathsReachable,
            "all_twelve_cave_and_dungeon_navigation_paths_connect_entry_to_the_final_relic_chamber");
        Check(everyInteriorHasArchitecturalDetails,
            "all_twelve_interiors_have_pbr_wall_reliefs_crystal_sconces_ceiling_pendants_and_floor_compasses");
        if (!everyInteriorHasArchitecturalDetails)
            GD.PushError("[EOTR][TEST][INTERIOR_ART] " +
                string.Join(" | ", interiorArchitectureReports));
        if (!allInteriorChamberPathsReachable)
            GD.PushError("[EOTR][TEST][INTERIOR_PATH] " +
                string.Join(" | ", interiorPathReports));

        RegionalWorldActivityInteractable[] activities =
            FindDescendants<RegionalWorldActivityInteractable>(parent).ToArray();
        Node3D[] interiors = parent.GetChildren().OfType<Node3D>()
            .Where(node => node.IsInGroup("regional_interiors")).ToArray();
        bool eachInteriorHasPlayableContent = interiors.Length == interiorCount &&
            interiorCount == RegionalInteriorCatalog.All.Count &&
            interiors.All(interior =>
                interior.IsInsideTree() &&
                interior.GetNodeOrNull<StaticBody3D>("ArchitectureCollision") is
                    { CollisionLayer: 1, CollisionMask: 1 } &&
                interior.GetNodeOrNull<WorldInteractable>("InteriorReturnPortal") is not null &&
                interior.GetNodeOrNull<WorldInteractable>("InteriorRelicCache") is not null &&
                interior.GetNodeOrNull<Node3D>("InteriorRelicCache/InteriorCacheChestVisual") is not null &&
                HasValidInteriorRunePuzzle(interior) &&
                FindDescendants<CollisionShape3D>(interior).Count() >= 20);
        int interiorActivityCount = activities.Count(activity =>
            activity.GetParent() is Node parentNode &&
            parentNode.IsInGroup("regional_interiors"));
        bool bakedLightmapCacheReady =
            RegionalInteriorComposer.CachedBakedInteriorLightMapCount >= 5;
        GD.Print($"[EOTR][INTERIOR_BAKED_LIGHT] ready={everyInteriorHasBakedStaticLighting}; " +
            $"surfaces={bakedInteriorSurfaceCount}; textures=" +
            $"{RegionalInteriorComposer.CachedBakedInteriorLightMapCount}.");
        Check(everyInteriorComposed && eachInteriorHasPlayableContent &&
            interiorNavigationReady && interiorActivityCount == interiorCount &&
            everyInteriorHasBakedStaticLighting && bakedLightmapCacheReady,
            "all_twelve_cave_dungeon_and_secret_pois_build_enterable_pbr_chambers_ordered_rune_puzzles_sealed_relic_caches_return_portals_and_baked_static_lightmaps");
        bool interactionSitesReady = everyRegionComposed &&
            composedCount == RegionalActivityCatalog.Total &&
            activities.Length == RegionalActivityCatalog.Total &&
            activities.All(activity =>
                activity.IsInsideTree() &&
                activity.CollisionLayer == WorldInteractionLayers.Interactable &&
                activity.GetNodeOrNull<CollisionShape3D>("ActivityInteractionRadius")?
                    .Shape is SphereShape3D &&
                activity.WaveCount >= 2);

        bool presentationSpawned = RegionalActivityPresentation.Spawn(
            parent, parent.GlobalPosition, new Color(.32f, .84f, .53f, 1f),
            completed: false, title: "Regional Challenge");
        Node3D? cinematic = parent.GetChildren().OfType<Node3D>()
            .FirstOrDefault(node => node.Name == "RegionalActivityStartCinematic");
        bool cinematicReady = presentationSpawned && cinematic is not null &&
            cinematic.GetNodeOrNull<MeshInstance3D>("ActivityOuterSigil")?.Mesh is TorusMesh &&
            cinematic.GetNodeOrNull<MeshInstance3D>("ActivityInnerSigil")?.Mesh is TorusMesh &&
            cinematic.GetNodeOrNull<MeshInstance3D>("ActivityRiftColumn")?.Mesh is CylinderMesh &&
            cinematic.GetNodeOrNull<GpuParticles3D>("ActivityRiftSparks") is
                { OneShot: true, Amount: 18 } &&
            cinematic.GetNodeOrNull<OmniLight3D>("ActivityPresentationLight") is
                { ShadowEnabled: false } &&
            cinematic.GetNodeOrNull<Label3D>("ActivityCinematicTitle") is not null;

        bool cinematicLifetimeBounded =
            RegionalActivityPresentation.StartLifetimeSeconds <= 1.0 &&
            RegionalActivityPresentation.CompletionLifetimeSeconds <= 1.5;

        Check(interactionSitesReady && composedCount == 24,
            "all_five_regions_compose_nineteen_exploration_sites_and_five_village_crisis_events");
        Check(cinematicReady && cinematicLifetimeBounded,
            "regional_activity_start_uses_mobile_sigils_gpu_sparks_and_unshadowed_light_with_bounded_lifetime");

        RegionalWorldActivityInteractable? liveActivity = activities.FirstOrDefault(
            activity => activity.ActivityId == "activity.loc.verdant.bridge");
        bool activityCanStart = liveActivity is not null && liveActivity.CanInteract(null!);
        bool activityStarted = activityCanStart && liveActivity!.Interact(null!);
        RegionalActivityDefinition? liveDefinition =
            RegionalActivityCatalog.All.FirstOrDefault(item =>
                item.Id == "activity.loc.verdant.bridge");
        EnemyCharacter[] firstWaveActors = parent.GetChildren()
            .OfType<EnemyCharacter>()
            .Where(actor => actor.IsInGroup("regional_activity_enemies"))
            .ToArray();
        bool firstWaveSpawned = activityStarted && liveActivity!.IsActive &&
            liveActivity.ActiveWave == 1 && liveDefinition is not null &&
            firstWaveActors.Length == liveDefinition.Waves[0].Length &&
            firstWaveActors.All(actor =>
                actor.IsInsideTree() && actor.HasOriginalActorVisual);

        Check(firstWaveSpawned,
            "interacting_with_a_regional_site_starts_its_first_wave_with_original_enemy_rigs");

        string previousWeather = WorldService.Instance.CurrentWeather;
        RegionDefinition currentRegion = WorldService.Instance.CurrentRegion;
        RegionalActivityDefinition? weatherEvent = RegionalActivityCatalog
            .ForRegion(currentRegion.Id)
            .FirstOrDefault(item => item.Type == RegionalActivityType.WeatherCrisis);
        string? activeWeather = weatherEvent?.RequiredWeatherIds?.FirstOrDefault();
        string? inactiveWeather = currentRegion.Weather.FirstOrDefault(weather =>
            weatherEvent?.RequiredWeatherIds?.Contains(weather, StringComparer.Ordinal) != true);
        RegionalWorldActivityInteractable? weatherSite = weatherEvent is null
            ? null
            : activities.FirstOrDefault(item => item.ActivityId == weatherEvent.Id);

        bool weatherGateClosed = weatherEvent is not null &&
            inactiveWeather is not null && weatherSite is not null;
        bool weatherGateOpened = false;
        bool weatherEventStarted = false;
        bool weatherEventWaveSpawned = false;
        int startSignalBefore = QuestService.Instance.SignalHistory.GetValueOrDefault(
            "world.regional_event.started");
        WorldSnapshot weatherWorldSnapshot = WorldService.Instance.Capture();
        QuestSnapshot weatherQuestSnapshot = QuestService.Instance.Capture();
        PlayerSnapshot weatherPlayerSnapshot = GameState.Instance.Capture();
        InventorySnapshot weatherInventorySnapshot = InventoryService.Instance.Capture();
        ProgressionSnapshot weatherProgressionSnapshot = ProgressionService.Instance.Capture();

        if (weatherGateClosed)
        {
            WorldService.Instance.SetWeather(inactiveWeather!);
            weatherGateClosed = !weatherSite!.IsWeatherAvailable &&
                !weatherSite.CanInteract(null!);
            WorldService.Instance.SetWeather(activeWeather!);
            weatherGateOpened = weatherSite!.IsWeatherAvailable &&
                weatherSite.CanInteract(null!);
            weatherEventStarted = weatherGateOpened && weatherSite.Interact(null!);
            string actorPrefix = "ActivityEnemy_" + weatherEvent!.Id.Replace('.', '_');
            EnemyCharacter[] eventActors = parent.GetChildren()
                .OfType<EnemyCharacter>()
                .Where(actor => actor.Name.ToString().StartsWith(
                    actorPrefix, StringComparison.Ordinal))
                .ToArray();
            weatherEventWaveSpawned = weatherEventStarted &&
                weatherSite!.IsActive && weatherSite.ActiveWave == 1 &&
                eventActors.Length == weatherEvent.Waves[0].Length &&
                eventActors.All(actor => actor.IsInsideTree() && actor.HasOriginalActorVisual);
        }

        WorldService.Instance.SetWeather(previousWeather);
        bool eventSignalPublished =
            QuestService.Instance.SignalHistory.GetValueOrDefault("world.regional_event.started") ==
            startSignalBefore + (weatherEventStarted ? 1 : 0);
        bool linkedQuestActivated = weatherEventStarted && weatherEvent is not null &&
            QuestService.Instance.ActiveQuests.TryGetValue(
                weatherEvent.LinkedQuestId, out QuestProgress? linkedQuestProgress) &&
            linkedQuestProgress.ObjectiveProgress.Any(pair => pair.Value > 0);

        bool linkedQuestCompletedAndRewarded = false;
        if (linkedQuestActivated && weatherEvent is not null &&
            GameCatalog.Quests.TryGetValue(weatherEvent.LinkedQuestId, out QuestDefinition? linkedQuestDefinition))
        {
            int currencyBeforeEventReward = GameState.Instance.Currency;
            long experienceBeforeEventReward = GameState.Instance.Experience;
            string villageProtectedSignal =
                RegionalActivityCatalog.VillageProtectedFlag(weatherEvent.RegionId);
            WorldService.Instance.SetPersistentFlag(villageProtectedSignal);
            QuestSignalBus.Publish(villageProtectedSignal, 1);
            linkedQuestCompletedAndRewarded =
                QuestService.Instance.CompletedQuests.Contains(weatherEvent.LinkedQuestId) &&
                !QuestService.Instance.ActiveQuests.ContainsKey(weatherEvent.LinkedQuestId) &&
                GameState.Instance.Currency == currencyBeforeEventReward +
                    linkedQuestDefinition.CurrencyReward &&
                GameState.Instance.Experience == experienceBeforeEventReward +
                    linkedQuestDefinition.ExperienceReward &&
                !QuestService.Instance.ClaimReward(weatherEvent.LinkedQuestId);
        }

        Check(weatherGateClosed && weatherGateOpened && weatherEventWaveSpawned &&
            eventSignalPublished && linkedQuestActivated && linkedQuestCompletedAndRewarded,
            "regional_village_event_starts_its_linked_quest_and_village_protection_completes_it_and_grants_reward_once");

        WorldService.Instance.Restore(weatherWorldSnapshot);
        QuestService.Instance.Restore(weatherQuestSnapshot);
        GameState.Instance.Restore(weatherPlayerSnapshot);
        InventoryService.Instance.Restore(weatherInventorySnapshot);
        ProgressionService.Instance.Restore(weatherProgressionSnapshot);
        ulong[] compositionNodeIds = FindDescendants<Node>(parent)
            .Select(node => node.GetInstanceId())
            .ToArray();
        parent.QueueFree();
        await ToSignal(GetTree(), SceneTree.SignalName.ProcessFrame);
        await ToSignal(GetTree(), SceneTree.SignalName.PhysicsFrame);
        await ToSignal(GetTree(), SceneTree.SignalName.ProcessFrame);
        bool parentReleased = !GodotObject.IsInstanceValid(parent);
        int survivingCompositionNodes = compositionNodeIds.Count(GodotObject.IsInstanceIdValid);
        bool composedDescendantsReleased = survivingCompositionNodes == 0;
        GD.Print($"[EOTR][COMPOSITION_TEARDOWN] nodes={compositionNodeIds.Length}; " +
            $"survivors={survivingCompositionNodes}; parentReleased={parentReleased}.");
        Check(composedDescendantsReleased,
            "regional_interiors_and_activity_subtrees_release_every_node_after_region_composition_test");
        return interactionSitesReady && cinematicReady &&
            cinematicLifetimeBounded && firstWaveSpawned && weatherGateClosed &&
            weatherGateOpened && weatherEventWaveSpawned && eventSignalPublished &&
            linkedQuestActivated && parentReleased && composedDescendantsReleased;
    }

    private async Task<bool> TestBossPhaseTransitionFeedback()
    {
        var parent = new Node3D { Name = "BossPhaseTransitionAcceptanceRoot" };
        AddChild(parent);

        bool phaseTwoSpawned = BossPhaseTransitionDirector.Spawn(
            parent, new Vector3(1f, 0f, -2f), phaseNumber: 2);
        Node3D? phaseTwo = parent.GetChildCount() > 0
            ? parent.GetChild(0) as Node3D
            : null;
        GpuParticles3D? phaseTwoSparks =
            phaseTwo?.GetNodeOrNull<GpuParticles3D>("PhaseRiftSparkBurst");
        OmniLight3D? phaseTwoLight =
            phaseTwo?.GetNodeOrNull<OmniLight3D>("PhaseTransitionLight");
        bool phaseTwoReady = phaseTwoSpawned && phaseTwo is not null &&
            phaseTwo.GetNodeOrNull<MeshInstance3D>("PhaseWavePrimaryRing")?.Mesh is TorusMesh &&
            phaseTwo.GetNodeOrNull<MeshInstance3D>("PhaseWaveSecondaryRing")?.Mesh is TorusMesh &&
            phaseTwo.GetNodeOrNull<MeshInstance3D>("PhaseEnergyColumn")?.Mesh is CylinderMesh &&
            phaseTwoSparks is not null && phaseTwoSparks.OneShot &&
            phaseTwoSparks.Amount == 24 &&
            phaseTwoLight is not null && !phaseTwoLight.ShadowEnabled;

        bool phaseThreeSpawned = BossPhaseTransitionDirector.Spawn(
            parent, new Vector3(-1f, 0f, -2f), phaseNumber: 3);
        Node3D? phaseThree = parent.GetChildCount() > 1
            ? parent.GetChild(1) as Node3D
            : null;
        GpuParticles3D? phaseThreeSparks =
            phaseThree?.GetNodeOrNull<GpuParticles3D>("PhaseRiftSparkBurst");
        OmniLight3D? phaseThreeLight =
            phaseThree?.GetNodeOrNull<OmniLight3D>("PhaseTransitionLight");
        bool phaseThreeReady = phaseThreeSpawned && phaseThree is not null &&
            phaseThree.Name == "BossFinalPhaseTransition" &&
            phaseThreeSparks is not null && phaseThreeSparks.OneShot &&
            phaseThreeSparks.Amount == 36 &&
            phaseThreeLight is not null && !phaseThreeLight.ShadowEnabled;

        bool phaseProfilesDistinct =
            !BossPhaseTransitionDirector.ResolvePrimaryColor(2).IsEqualApprox(
                BossPhaseTransitionDirector.ResolvePrimaryColor(3)) &&
            BossPhaseTransitionDirector.ResolveLifetime(3) >
                BossPhaseTransitionDirector.ResolveLifetime(2);

        Check(phaseTwoReady,
            "boss_phase_two_creates_double_energy_rings_column_and_24_unshadowed_gpu_sparks");
        Check(phaseThreeReady && phaseProfilesDistinct,
            "boss_final_phase_uses_distinct_rift_palette_longer_lifetime_and_36_gpu_sparks");

        await ToSignal(GetTree().CreateTimer(1.35), SceneTreeTimer.SignalName.Timeout);
        bool transitionsCleaned = parent.GetChildCount() == 0;
        parent.QueueFree();
        await ToSignal(GetTree(), SceneTree.SignalName.ProcessFrame);
        Check(transitionsCleaned,
            "boss_phase_transition_vfx_nodes_are_released_after_their_presentation_lifetime");
        return phaseTwoReady && phaseThreeReady && phaseProfilesDistinct &&
            transitionsCleaned;
    }

    private async Task<bool> TestHeroAssetImport(string resourcePath, string uniqueClip)
    {
        PackedScene? packed = LoadUncachedTestScene(resourcePath);
        if (packed is null)
        {
            GD.PushError("Original Blender hero FBX did not import as a PackedScene: " + resourcePath);
            return false;
        }

        Node model = packed.Instantiate();
        bool modelAcceptancePassed = false;
        bool modelHierarchyReleased = true;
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
                "Jump", "Fall", "Land", "Interact", "Cast", "Victory", "Defeat",
                "Cinematic_RiftAwakening",
                "Cinematic_Transform_RiftAwakening",
                "Cinematic_Transform_WildheartAscension",
                "Cinematic_Transform_AstralAscendant",
                "Cinematic_Transform_RiftSovereign"
            ];
            string[] requiredWeaponClips =
            [
                "Attack_Sword_Light_1", "Attack_Sword_Light_2", "Attack_Sword_Light_3",
                "Attack_Sword_Heavy",
                "Attack_Dual_Light_1", "Attack_Dual_Light_2", "Attack_Dual_Light_3",
                "Attack_Dual_Heavy",
                "Attack_Greatsword_Light", "Attack_Greatsword_Heavy",
                "Attack_Spear_Light", "Attack_Spear_Heavy",
                "Attack_Bow_Light", "Attack_Bow_Heavy",
                "Attack_Energy_Light", "Attack_Energy_Heavy"
            ];

            bool completeLocomotionAndCombat = requiredBaseClips.All(required =>
                clips.Contains(required, StringComparer.OrdinalIgnoreCase));
            bool completeWeaponClipSet = requiredWeaponClips.All(required =>
                clips.Contains(required, StringComparer.OrdinalIgnoreCase));
            bool weaponResolversMatch =
                Actors.HeroAnimationDriver.ResolveWeaponAttackClip("single_sword", false, 1) == "Attack_Sword_Light_1" &&
                Actors.HeroAnimationDriver.ResolveWeaponAttackClip("single_sword", false, 3) == "Attack_Sword_Light_3" &&
                Actors.HeroAnimationDriver.ResolveWeaponAttackClip("single_sword", true, 1) == "Attack_Sword_Heavy" &&
                Actors.HeroAnimationDriver.ResolveWeaponAttackClip("dual_blades", false, 2) == "Attack_Dual_Light_2" &&
                Actors.HeroAnimationDriver.ResolveWeaponAttackClip("dual_blades", true, 1) == "Attack_Dual_Heavy" &&
                Actors.HeroAnimationDriver.ResolveWeaponAttackClip("greatsword", false, 1) == "Attack_Greatsword_Light" &&
                Actors.HeroAnimationDriver.ResolveWeaponAttackClip("greatsword", true, 1) == "Attack_Greatsword_Heavy" &&
                Actors.HeroAnimationDriver.ResolveWeaponAttackClip("spear", false, 1) == "Attack_Spear_Light" &&
                Actors.HeroAnimationDriver.ResolveWeaponAttackClip("spear", true, 1) == "Attack_Spear_Heavy" &&
                Actors.HeroAnimationDriver.ResolveWeaponAttackClip("bow", false, 1) == "Attack_Bow_Light" &&
                Actors.HeroAnimationDriver.ResolveWeaponAttackClip("bow", true, 1) == "Attack_Bow_Heavy" &&
                Actors.HeroAnimationDriver.ResolveWeaponAttackClip("energy_weapon", false, 1) == "Attack_Energy_Light" &&
                Actors.HeroAnimationDriver.ResolveWeaponAttackClip("energy_weapon", true, 1) == "Attack_Energy_Heavy";
            bool hasUniqueClip = clips.Contains(uniqueClip, StringComparer.OrdinalIgnoreCase);
            Skeleton3D? heroSkeleton = skeletons
                .OrderByDescending(skeleton => skeleton.GetBoneCount())
                .FirstOrDefault();
            bool hasHumanoidRig = heroSkeleton is not null &&
                heroSkeleton.GetBoneCount() >= 27;
            bool hasClipLibrary = players.Count > 0 && clips.Length >= 44;
            MeshInstance3D[] characterMeshes = FindDescendants<MeshInstance3D>(model).ToArray();
            bool HasCharacterMaterial(string category) =>
                characterMeshes.Any(mesh =>
                    Enumerable.Range(0, mesh.Mesh?.GetSurfaceCount() ?? 0)
                        .Select(index => mesh.GetSurfaceOverrideMaterial(index))
                        .OfType<ShaderMaterial>()
                        .Any(material =>
                            material.Shader?.ResourcePath ==
                                "res://shaders/eotr_character_pbr_mobile.gdshader" &&
                            material.ResourceName.StartsWith(
                                "EOTR_Character_" + category + "_", StringComparison.Ordinal)));
            bool hasBodyPbr = HasCharacterMaterial("Body");
            bool HasCompleteHeroPbrMaps(ShaderMaterial material) =>
                material.GetShaderParameter("use_albedo_texture").AsBool() &&
                material.GetShaderParameter("use_orm_texture").AsBool() &&
                material.GetShaderParameter("use_normal_texture").AsBool();
            int authoredStandardSurfaceCount = characterMeshes.Sum(mesh =>
                Enumerable.Range(0, mesh.Mesh?.GetSurfaceCount() ?? 0)
                    .Count(index => mesh.Mesh!.SurfaceGetMaterial(index) is StandardMaterial3D));
            int convertedMobilePbrSurfaceCount = characterMeshes.Sum(mesh =>
                Enumerable.Range(0, mesh.Mesh?.GetSurfaceCount() ?? 0)
                    .Count(index => mesh.GetSurfaceOverrideMaterial(index) is ShaderMaterial material &&
                        material.Shader?.ResourcePath == "res://shaders/eotr_character_pbr_mobile.gdshader"));
            bool allOriginalSurfacesUseMobilePbr =
                authoredStandardSurfaceCount > 0 &&
                convertedMobilePbrSurfaceCount == authoredStandardSurfaceCount;
            int heroPbrSurfaceCount = characterMeshes.Sum(mesh =>
                Enumerable.Range(0, mesh.Mesh?.GetSurfaceCount() ?? 0)
                    .Count(index => mesh.GetSurfaceOverrideMaterial(index) is ShaderMaterial material &&
                        material.Shader?.ResourcePath == "res://shaders/eotr_character_pbr_mobile.gdshader" &&
                        HasCompleteHeroPbrMaps(material)));
            bool allHeroSurfacesHaveAlbedoOrmAndNormalMaps =
                heroPbrSurfaceCount == convertedMobilePbrSurfaceCount;

            bool animationTreeReady = false;
            if (model is Node3D heroRoot)
            {
                AddChild(heroRoot);
                var animationDriver = new Actors.HeroAnimationDriver
                {
                    Name = "AnimationTreeAcceptanceDriver"
                };
                heroRoot.AddChild(animationDriver);
                animationDriver.BindOriginalHero(heroRoot);
                bool hasOriginalTree = animationDriver.HasOriginalAnimationRig &&
                    animationDriver.HasAnimationTree;
                bool hasLocomotionBlend = animationDriver.HasLocomotionBlendSpace;
                bool hasUpperBodyLayer = animationDriver.HasUpperBodyLayer &&
                    animationDriver.UpperBodyFilterTrackCount >= 12 &&
                    animationDriver.HasRequiredUpperBodyTrackCoverage;
                bool hasRequiredStates = animationDriver.AnimationStateCount >= 12;
                bool hasBaseClips = animationDriver.HasClip("Idle") &&
                    animationDriver.HasClip("Walk") && animationDriver.HasClip("Run");
                bool hasOriginalFootIk = animationDriver.HasFootPlacementIK &&
                    animationDriver.FootIkChainCount == 2;
                bool hasHandPlacementIK = animationDriver.HasHandPlacementIK &&
                    animationDriver.HandIkChainCount == 2;
                bool hasFacialRig = animationDriver.HasFacialEyeRig;
                string[] requiredFacialClips =
                [
                    "Dialogue_Talk", "Facial_Blink", "Facial_Anger", "Facial_Surprise"
                ];
                bool hasCompleteFacialClipSet =
                    requiredFacialClips.All(animationDriver.HasClip);
                bool hasCinematicAwakeningClip =
                    animationDriver.HasClip("Cinematic_RiftAwakening");
                string[] weaponVisualStyles =
                [
                    "single_sword", "dual_blades", "greatsword",
                    "spear", "bow", "energy_weapon"
                ];
                MeshInstance3D[] importedWeaponMeshes = FindDescendants<MeshInstance3D>(heroRoot)
                    .Where(mesh => mesh.Name.ToString().Contains(
                        "_WeaponVisual_", StringComparison.OrdinalIgnoreCase))
                    .ToArray();
                bool everyWeaponVisualIsSkinned =
                    importedWeaponMeshes.Length == weaponVisualStyles.Length &&
                    importedWeaponMeshes.All(mesh => mesh.Mesh is not null &&
                        mesh.Skin is not null && mesh.Skin.GetBindCount() > 0);
                bool weaponSkinBoneBindingsMatch = heroSkeleton is not null &&
                    WeaponMeshBindsToHands(heroRoot, heroSkeleton, "single_sword", "RightHand") &&
                    WeaponMeshBindsToHands(heroRoot, heroSkeleton, "dual_blades", "LeftHand", "RightHand") &&
                    WeaponMeshBindsToHands(heroRoot, heroSkeleton, "greatsword", "LeftHand", "RightHand") &&
                    WeaponMeshBindsToHands(heroRoot, heroSkeleton, "spear", "RightHand") &&
                    WeaponMeshBindsToHands(heroRoot, heroSkeleton, "bow", "LeftHand", "RightHand") &&
                    WeaponMeshBindsToHands(heroRoot, heroSkeleton, "energy_weapon", "LeftHand", "RightHand");
                bool hasCompleteWeaponVisualSet =
                    animationDriver.HasCompleteWeaponVisualSet &&
                    animationDriver.AvailableWeaponVisualCount == weaponVisualStyles.Length &&
                    everyWeaponVisualIsSkinned && weaponSkinBoneBindingsMatch;
                bool everyWeaponVisualCanBeEquipped = hasCompleteWeaponVisualSet &&
                    weaponVisualStyles.All(style =>
                        animationDriver.ApplyWeaponVisual(style) &&
                        animationDriver.VisibleWeaponVisualCount == 1 &&
                        animationDriver.ActiveWeaponVisualStyle == style);
                bool defaultWeaponVisualRestored =
                    animationDriver.ApplyWeaponVisual("single_sword") &&
                    animationDriver.VisibleWeaponVisualCount == 1 &&
                    animationDriver.ActiveWeaponVisualStyle == "single_sword";
                bool attackActionStarts = animationDriver.PlayAction("Attack_Light");
                if (attackActionStarts)
                {
                    // State-machine requests are evaluated by the physics AnimationMixer.
                    // Wait for that real processing boundary instead of reading the "Start"
                    // state synchronously in the same _Ready callback.
                    await ToSignal(GetTree(), SceneTree.SignalName.PhysicsFrame);
                    await ToSignal(GetTree(), SceneTree.SignalName.PhysicsFrame);
                }
                bool attackStateReached =
                    animationDriver.CurrentAnimationState == "Attack_Light";
                bool attackLockHeld = animationDriver.IsActionLocked &&
                    animationDriver.IsUpperBodyActionActive;
                animationDriver.UpdateLocomotion(grounded: true,
                    horizontalSpeed: 6.0f, verticalSpeed: 0f);
                bool locomotionContinuesDuringAttack =
                    animationDriver.CurrentLocomotionBlendPosition.X > .65f;
                animationDriver.ReleaseActionLock();
                await ToSignal(GetTree(), SceneTree.SignalName.PhysicsFrame);
                await ToSignal(GetTree(), SceneTree.SignalName.PhysicsFrame);
                bool locomotionRestored =
                    animationDriver.CurrentAnimationState == "Locomotion" &&
                    !animationDriver.IsActionLocked;
                bool hasCompleteWeaponTrailSet =
                    animationDriver.HasCompleteWeaponTrailSet &&
                    animationDriver.WeaponTrailCount == 2;
                bool weaponAnimationStarts =
                    animationDriver.PlayWeaponAttack(
                        "spear", heavy: false, comboStep: 2,
                        windupSeconds: .20f, activeSeconds: .18f);
                if (weaponAnimationStarts)
                {
                    await ToSignal(GetTree(), SceneTree.SignalName.PhysicsFrame);
                    await ToSignal(GetTree(), SceneTree.SignalName.PhysicsFrame);
                }
                bool weaponStateReached =
                    animationDriver.CurrentAnimationState == "Attack_Spear_Light";
                bool weaponTrailWaitsForWindup =
                    animationDriver.IsWeaponTrailPending &&
                    !animationDriver.IsRightWeaponTrailEmitting &&
                    !animationDriver.IsLeftWeaponTrailEmitting;
                await ToSignal(GetTree().CreateTimer(.21), SceneTreeTimer.SignalName.Timeout);
                bool spearTrailUsesRightHandOnly =
                    animationDriver.IsRightWeaponTrailEmitting &&
                    !animationDriver.IsLeftWeaponTrailEmitting;
                animationDriver.ReleaseActionLock();
                bool dualBladeTrailAttackStarts =
                    animationDriver.PlayWeaponAttack(
                        "dual_blades", heavy: false, comboStep: 1,
                        windupSeconds: 0f, activeSeconds: .12f);
                if (dualBladeTrailAttackStarts)
                    await ToSignal(GetTree(), SceneTree.SignalName.PhysicsFrame);
                bool dualBladeTrailsUseBothHands =
                    animationDriver.IsRightWeaponTrailEmitting &&
                    animationDriver.IsLeftWeaponTrailEmitting;
                await ToSignal(GetTree().CreateTimer(.15), SceneTreeTimer.SignalName.Timeout);
                bool weaponTrailsStopAfterActiveWindow =
                    !animationDriver.IsRightWeaponTrailEmitting &&
                    !animationDriver.IsLeftWeaponTrailEmitting;
                animationDriver.ReleaseActionLock();
                await ToSignal(GetTree(), SceneTree.SignalName.PhysicsFrame);
                await ToSignal(GetTree(), SceneTree.SignalName.PhysicsFrame);

                bool cinematicActionStarts = hasCinematicAwakeningClip &&
                    animationDriver.PlayAction("Cinematic_RiftAwakening");
                if (cinematicActionStarts)
                {
                    await ToSignal(GetTree(), SceneTree.SignalName.PhysicsFrame);
                    await ToSignal(GetTree(), SceneTree.SignalName.PhysicsFrame);
                }
                bool cinematicActionUsesFullBodyLayer = cinematicActionStarts &&
                    animationDriver.CurrentAnimationState == "Cinematic_RiftAwakening" &&
                    animationDriver.IsActionLocked &&
                    !animationDriver.IsUpperBodyActionActive;
                animationDriver.ReleaseActionLock();
                await ToSignal(GetTree(), SceneTree.SignalName.PhysicsFrame);
                await ToSignal(GetTree(), SceneTree.SignalName.PhysicsFrame);

                bool angerExpressionStarts = hasCompleteFacialClipSet &&
                    animationDriver.PlayFacialExpression("Facial_Anger");
                if (angerExpressionStarts)
                {
                    await ToSignal(GetTree(), SceneTree.SignalName.PhysicsFrame);
                    await ToSignal(GetTree(), SceneTree.SignalName.PhysicsFrame);
                }
                bool angerExpressionUsesFacialLayer = angerExpressionStarts &&
                    animationDriver.CurrentAnimationState == "Facial_Anger" &&
                    animationDriver.IsUpperBodyActionActive;
                animationDriver.ReleaseActionLock();
                await ToSignal(GetTree(), SceneTree.SignalName.PhysicsFrame);
                await ToSignal(GetTree(), SceneTree.SignalName.PhysicsFrame);

                bool surpriseExpressionStarts =
                    animationDriver.PlayFacialExpression("Facial_Surprise");
                if (surpriseExpressionStarts)
                {
                    await ToSignal(GetTree(), SceneTree.SignalName.PhysicsFrame);
                    await ToSignal(GetTree(), SceneTree.SignalName.PhysicsFrame);
                }
                bool surpriseExpressionUsesFacialLayer = surpriseExpressionStarts &&
                    animationDriver.CurrentAnimationState == "Facial_Surprise" &&
                    animationDriver.IsUpperBodyActionActive;
                animationDriver.ReleaseActionLock();
                await ToSignal(GetTree(), SceneTree.SignalName.PhysicsFrame);
                await ToSignal(GetTree(), SceneTree.SignalName.PhysicsFrame);

                bool eyeGazeRespondsAndRestores = false;
                bool manualBlinkMovesBothEyelids = false;
                bool manualBlinkReturnsToRest = false;
                if (hasFacialRig && heroSkeleton is not null)
                {
                    int headBone = heroSkeleton.FindBone("Head");
                    int leftEyeBone = heroSkeleton.FindBone("Eye_L");
                    int rightEyeBone = heroSkeleton.FindBone("Eye_R");
                    if (headBone >= 0 && leftEyeBone >= 0 && rightEyeBone >= 0)
                    {
                        Quaternion leftEyeRest = heroSkeleton.GetBonePoseRotation(leftEyeBone);
                        Quaternion rightEyeRest = heroSkeleton.GetBonePoseRotation(rightEyeBone);
                        Vector3 headWorld = (heroSkeleton.GlobalTransform *
                            heroSkeleton.GetBoneGlobalPose(headBone)).Origin;
                        var gazeTarget = new Node3D { Name = "HeroGazeAcceptanceTarget" };
                        AddChild(gazeTarget);
                        gazeTarget.GlobalPosition = headWorld + new Vector3(2.2f, .15f, -2.8f);
                        animationDriver.SetLookTarget(gazeTarget);
                        for (int frame = 0; frame < 10; frame++)
                            await ToSignal(GetTree(), SceneTree.SignalName.PhysicsFrame);
                        bool gazeBlendsInSmoothly =
                            animationDriver.FacialGazeWeight > .2f &&
                            animationDriver.FacialGazeWeight < .99f;

                        Quaternion leftEyeLook = heroSkeleton.GetBonePoseRotation(leftEyeBone);
                        Quaternion rightEyeLook = heroSkeleton.GetBonePoseRotation(rightEyeBone);
                        float leftGazeAngle = leftEyeRest.AngleTo(leftEyeLook);
                        float rightGazeAngle = rightEyeRest.AngleTo(rightEyeLook);
                        bool bothEyesFollowTarget =
                            leftGazeAngle > .01f && leftGazeAngle < .55f &&
                            rightGazeAngle > .01f && rightGazeAngle < .55f;

                        animationDriver.SetLookTarget(null);
                        bool gazeFadesOutSmoothly = false;
                        for (int frame = 0; frame < 42; frame++)
                        {
                            await ToSignal(GetTree(), SceneTree.SignalName.PhysicsFrame);
                            if (frame == 2)
                                gazeFadesOutSmoothly =
                                    animationDriver.FacialGazeWeight > .01f &&
                                    animationDriver.FacialGazeWeight < .95f;
                        }
                        bool eyesReturnToRest =
                            animationDriver.FacialGazeWeight < .01f &&
                            leftEyeRest.AngleTo(heroSkeleton.GetBonePoseRotation(leftEyeBone)) < .04f &&
                            rightEyeRest.AngleTo(heroSkeleton.GetBonePoseRotation(rightEyeBone)) < .04f;
                        eyeGazeRespondsAndRestores =
                            gazeBlendsInSmoothly && bothEyesFollowTarget &&
                            gazeFadesOutSmoothly && eyesReturnToRest;

                        bool blinkStarts = animationDriver.TriggerBlink(.40f);
                        int leftLidBone = heroSkeleton.FindBone("Eyelid_L");
                        int rightLidBone = heroSkeleton.FindBone("Eyelid_R");
                        Quaternion leftLidRest = leftLidBone >= 0
                            ? heroSkeleton.GetBonePoseRotation(leftLidBone)
                            : Quaternion.Identity;
                        Quaternion rightLidRest = rightLidBone >= 0
                            ? heroSkeleton.GetBonePoseRotation(rightLidBone)
                            : Quaternion.Identity;
                        for (int frame = 0; frame < 7; frame++)
                            await ToSignal(GetTree(), SceneTree.SignalName.PhysicsFrame);
                        manualBlinkMovesBothEyelids = blinkStarts && animationDriver.IsBlinking &&
                            leftLidBone >= 0 && rightLidBone >= 0 &&
                            leftLidRest.AngleTo(heroSkeleton.GetBonePoseRotation(leftLidBone)) > .01f &&
                            rightLidRest.AngleTo(heroSkeleton.GetBonePoseRotation(rightLidBone)) > .01f;
                        for (int frame = 0; frame < 32; frame++)
                            await ToSignal(GetTree(), SceneTree.SignalName.PhysicsFrame);
                        manualBlinkReturnsToRest = !animationDriver.IsBlinking &&
                            leftLidBone >= 0 && rightLidBone >= 0 &&
                            leftLidRest.AngleTo(heroSkeleton.GetBonePoseRotation(leftLidBone)) < .04f &&
                            rightLidRest.AngleTo(heroSkeleton.GetBonePoseRotation(rightLidBone)) < .04f;
                        gazeTarget.QueueFree();
                    }
                }

                Check(manualBlinkMovesBothEyelids && manualBlinkReturnsToRest,
                    "hero_manual_cinematic_blink_moves_both_original_eyelids_and_restores_pose");

                bool cinematicFacialExpressionOverlaysLockedBodyAnimation = false;
                bool cinematicFacialExpressionRestoresPose = false;
                if (hasCinematicAwakeningClip && hasFacialRig && heroSkeleton is not null)
                {
                    int leftBrowBone = heroSkeleton.FindBone("Brow_L");
                    int rightBrowBone = heroSkeleton.FindBone("Brow_R");
                    int jawBone = heroSkeleton.FindBone("Jaw");
                    if (leftBrowBone >= 0 && rightBrowBone >= 0 && jawBone >= 0)
                    {
                        Quaternion leftBrowRest = heroSkeleton.GetBonePoseRotation(leftBrowBone);
                        Quaternion rightBrowRest = heroSkeleton.GetBonePoseRotation(rightBrowBone);
                        Quaternion jawRest = heroSkeleton.GetBonePoseRotation(jawBone);
                        bool bodyCinematicStarted =
                            animationDriver.PlayAction("Cinematic_RiftAwakening");
                        bool facialOverlayStarted =
                            animationDriver.ApplyCinematicFacialExpression("Facial_Surprise");
                        for (int frame = 0; frame < 5; frame++)
                            await ToSignal(GetTree(), SceneTree.SignalName.PhysicsFrame);
                        cinematicFacialExpressionOverlaysLockedBodyAnimation =
                            bodyCinematicStarted && facialOverlayStarted &&
                            animationDriver.IsActionLocked &&
                            animationDriver.CurrentAnimationState == "Cinematic_RiftAwakening" &&
                            animationDriver.ActiveCinematicFacialExpression == "Facial_Surprise" &&
                            leftBrowRest.AngleTo(heroSkeleton.GetBonePoseRotation(leftBrowBone)) > .005f &&
                            rightBrowRest.AngleTo(heroSkeleton.GetBonePoseRotation(rightBrowBone)) > .005f &&
                            jawRest.AngleTo(heroSkeleton.GetBonePoseRotation(jawBone)) > .005f;
                        animationDriver.ClearCinematicFacialExpression();
                        animationDriver.ReleaseActionLock();
                        await ToSignal(GetTree(), SceneTree.SignalName.PhysicsFrame);
                        await ToSignal(GetTree(), SceneTree.SignalName.PhysicsFrame);
                        cinematicFacialExpressionRestoresPose =
                            leftBrowRest.AngleTo(heroSkeleton.GetBonePoseRotation(leftBrowBone)) < .06f &&
                            rightBrowRest.AngleTo(heroSkeleton.GetBonePoseRotation(rightBrowBone)) < .06f &&
                            jawRest.AngleTo(heroSkeleton.GetBonePoseRotation(jawBone)) < .06f;
                    }
                }
                Check(cinematicFacialExpressionOverlaysLockedBodyAnimation &&
                    cinematicFacialExpressionRestoresPose,
                    "transformation_facial_cues_overlay_the_full_body_cinematic_and_restore_brow_jaw_pose");

                bool handIkTargetsDriveBothArms = false;
                bool handIkMotionProbeDrivesBothArms = false;
                bool handIkClearsWithoutResidualInfluence = false;
                if (heroSkeleton is not null)
                {
                    int leftHandBone = heroSkeleton.FindBone("LeftHand");
                    int rightHandBone = heroSkeleton.FindBone("RightHand");
                    TwoBoneIK3D? leftHandModifier = FindDescendants<TwoBoneIK3D>(heroRoot)
                        .FirstOrDefault(item => item.Name == "leftHandTwoBoneIK");
                    TwoBoneIK3D? rightHandModifier = FindDescendants<TwoBoneIK3D>(heroRoot)
                        .FirstOrDefault(item => item.Name == "rightHandTwoBoneIK");
                    if (leftHandBone >= 0 && rightHandBone >= 0 &&
                        leftHandModifier is not null && rightHandModifier is not null)
                    {
                        // Let the freshly-created AnimationTree finish its initial
                        // idle transition before measuring the IK-only displacement.
                        // Influence 0 keeps the modifier active but leaves the animated
                        // arm pose untouched while the baseline is sampled.
                        animationDriver.SetHandIkTarget("left", Vector3.Zero, 0f);
                        animationDriver.SetHandIkTarget("right", Vector3.Zero, 0f);
                        await ToSignal(GetTree(), SceneTree.SignalName.PhysicsFrame);
                        await ToSignal(GetTree(), SceneTree.SignalName.PhysicsFrame);
                        Vector3 leftHandBefore = (heroSkeleton.GlobalTransform *
                            heroSkeleton.GetBoneGlobalPose(leftHandBone)).Origin;
                        Vector3 rightHandBefore = (heroSkeleton.GlobalTransform *
                            heroSkeleton.GetBoneGlobalPose(rightHandBone)).Origin;
                        // Match PlayerCharacter.SetDialoguePresentation exactly:
                        // both targets are authored in the actor's local facing space.
                        Vector3 leftHandGoal = heroRoot.GlobalTransform *
                            new Vector3(-.31f, .94f, -.12f);
                        Vector3 rightHandGoal = heroRoot.GlobalTransform *
                            new Vector3(.27f, 1.16f, -.12f);
                        Vector3 leftHandAfter = leftHandBefore;
                        Vector3 rightHandAfter = rightHandBefore;
                        bool leftModifierProcessed = false;
                        bool rightModifierProcessed = false;
                        Callable leftModifierProcessedCallback = Callable.From(() =>
                        {
                            leftHandAfter = (heroSkeleton.GlobalTransform *
                                heroSkeleton.GetBoneGlobalPose(leftHandBone)).Origin;
                            leftModifierProcessed = true;
                        });
                        Callable rightModifierProcessedCallback = Callable.From(() =>
                        {
                            rightHandAfter = (heroSkeleton.GlobalTransform *
                                heroSkeleton.GetBoneGlobalPose(rightHandBone)).Origin;
                            rightModifierProcessed = true;
                        });
                        leftHandModifier.Connect(
                            SkeletonModifier3D.SignalName.ModificationProcessed,
                            leftModifierProcessedCallback);
                        rightHandModifier.Connect(
                            SkeletonModifier3D.SignalName.ModificationProcessed,
                            rightModifierProcessedCallback);

                        bool leftTargetAccepted =
                            animationDriver.SetHandIkTarget("left", leftHandGoal, .10f);
                        bool rightTargetAccepted =
                            animationDriver.SetHandIkTarget("right", rightHandGoal, .24f);
                        Node3D? leftHandTarget = FindDescendants<Node3D>(heroRoot)
                            .FirstOrDefault(item => item.Name == "leftHandTarget");
                        Node3D? rightHandTarget = FindDescendants<Node3D>(heroRoot)
                            .FirstOrDefault(item => item.Name == "rightHandTarget");
                        NodePath leftConfiguredTargetPath = leftHandModifier.GetTargetNode(0);
                        NodePath rightConfiguredTargetPath = rightHandModifier.GetTargetNode(0);
                        bool leftConfiguredTargetResolves =
                            leftHandModifier.GetNodeOrNull<Node3D>(leftConfiguredTargetPath) == leftHandTarget;
                        bool rightConfiguredTargetResolves =
                            rightHandModifier.GetNodeOrNull<Node3D>(rightConfiguredTargetPath) == rightHandTarget;
                        for (int frame = 0; frame < 4 &&
                            (!leftModifierProcessed || !rightModifierProcessed); frame++)
                            await ToSignal(GetTree(), SceneTree.SignalName.PhysicsFrame);
                        leftHandModifier.Disconnect(
                            SkeletonModifier3D.SignalName.ModificationProcessed,
                            leftModifierProcessedCallback);
                        rightHandModifier.Disconnect(
                            SkeletonModifier3D.SignalName.ModificationProcessed,
                            rightModifierProcessedCallback);
                        Node3D? leftElbowPole = FindDescendants<Node3D>(heroRoot)
                            .FirstOrDefault(item => item.Name == "leftElbowPole");
                        Node3D? rightElbowPole = FindDescendants<Node3D>(heroRoot)
                            .FirstOrDefault(item => item.Name == "rightElbowPole");
                        bool targetNodesMatch =
                            leftHandTarget is not null && rightHandTarget is not null &&
                            leftHandTarget.GlobalPosition.DistanceTo(leftHandGoal) < .001f &&
                            rightHandTarget.GlobalPosition.DistanceTo(rightHandGoal) < .001f;
                        bool poleNodesResolve =
                            leftElbowPole is not null && rightElbowPole is not null &&
                            leftHandModifier.GetNodeOrNull<Node3D>(
                                leftHandModifier.GetPoleNode(0)) == leftElbowPole &&
                            rightHandModifier.GetNodeOrNull<Node3D>(
                                rightHandModifier.GetPoleNode(0)) == rightElbowPole;
                        bool influenceMatchesLiveDialogueGesture =
                            Mathf.Abs(leftHandModifier.Influence - .10f) < .001f &&
                            Mathf.Abs(rightHandModifier.Influence - .24f) < .001f;
                        bool handModifiersUseMeasuredSkeleton =
                            leftHandModifier.GetParent() == heroSkeleton &&
                            rightHandModifier.GetParent() == heroSkeleton;
                        // Keep AnimationTree active so normal locomotion and the
                        // AnimationMixer -> SkeletonModifier ordering remain intact.
                        // Freeze only the driver's moving-pole update while the solver
                        // is measured, avoiding a test-only pole chase.
                        // Leave the real AnimationTree and driver update loop active:
                        // this acceptance probe must exercise the production moving pole
                        // logic and native TwoBoneIK3D together, not a frozen test rig.
                        await ToSignal(GetTree(), SceneTree.SignalName.PhysicsFrame);
                        await ToSignal(GetTree(), SceneTree.SignalName.PhysicsFrame);
                        int leftShoulderBone = heroSkeleton.FindBone("LeftUpperArm");
                        int rightShoulderBone = heroSkeleton.FindBone("RightUpperArm");
                        int leftElbowBone = heroSkeleton.FindBone("LeftLowerArm");
                        int rightElbowBone = heroSkeleton.FindBone("RightLowerArm");
                        Vector3 leftMotionBefore = (heroSkeleton.GlobalTransform *
                            heroSkeleton.GetBoneGlobalPose(leftHandBone)).Origin;
                        Vector3 rightMotionBefore = (heroSkeleton.GlobalTransform *
                            heroSkeleton.GetBoneGlobalPose(rightHandBone)).Origin;
                        Vector3 leftShoulderWorld = (heroSkeleton.GlobalTransform *
                            heroSkeleton.GetBoneGlobalPose(leftShoulderBone)).Origin;
                        Vector3 rightShoulderWorld = (heroSkeleton.GlobalTransform *
                            heroSkeleton.GetBoneGlobalPose(rightShoulderBone)).Origin;
                        Vector3 leftElbowWorld = (heroSkeleton.GlobalTransform *
                            heroSkeleton.GetBoneGlobalPose(leftElbowBone)).Origin;
                        Vector3 rightElbowWorld = (heroSkeleton.GlobalTransform *
                            heroSkeleton.GetBoneGlobalPose(rightElbowBone)).Origin;
                        float leftReachMin = Mathf.Abs(
                            leftShoulderWorld.DistanceTo(leftElbowWorld) -
                            leftElbowWorld.DistanceTo(leftMotionBefore)) + .025f;
                        float rightReachMin = Mathf.Abs(
                            rightShoulderWorld.DistanceTo(rightElbowWorld) -
                            rightElbowWorld.DistanceTo(rightMotionBefore)) + .025f;
                        float leftReachMax = leftShoulderWorld.DistanceTo(leftElbowWorld) +
                            leftElbowWorld.DistanceTo(leftMotionBefore) - .025f;
                        float rightReachMax = rightShoulderWorld.DistanceTo(rightElbowWorld) +
                            rightElbowWorld.DistanceTo(rightMotionBefore) - .025f;
                        float leftProbeDistance = Mathf.Lerp(leftReachMin, leftReachMax, .60f);
                        float rightProbeDistance = Mathf.Lerp(rightReachMin, rightReachMax, .60f);
                        Vector3 leftArmDirection = (leftMotionBefore - leftShoulderWorld).Normalized();
                        Vector3 rightArmDirection = (rightMotionBefore - rightShoulderWorld).Normalized();
                        Vector3 leftMotionGoal = leftShoulderWorld + leftArmDirection * leftProbeDistance;
                        Vector3 rightMotionGoal = rightShoulderWorld + rightArmDirection * rightProbeDistance;
                        // Both poles are driven by the production bind-pose solution
                        // in HeroAnimationDriver; no test-only pole repositioning.
                        bool leftArmChainIsDirect =
                            heroSkeleton.GetBoneParent(leftElbowBone) == leftShoulderBone &&
                            heroSkeleton.GetBoneParent(leftHandBone) == leftElbowBone;
                        bool rightArmChainIsDirect =
                            heroSkeleton.GetBoneParent(rightElbowBone) == rightShoulderBone &&
                            heroSkeleton.GetBoneParent(rightHandBone) == rightElbowBone;
                        Vector3 leftMotionAfter = leftMotionBefore;
                        Vector3 rightMotionAfter = rightMotionBefore;
                        bool leftMotionModifierProcessed = false;
                        bool rightMotionModifierProcessed = false;
                        Callable leftMotionCallback = Callable.From(() =>
                        {
                            leftMotionAfter = (heroSkeleton.GlobalTransform *
                                heroSkeleton.GetBoneGlobalPose(leftHandBone)).Origin;
                            leftMotionModifierProcessed = true;
                        });
                        Callable rightMotionCallback = Callable.From(() =>
                        {
                            rightMotionAfter = (heroSkeleton.GlobalTransform *
                                heroSkeleton.GetBoneGlobalPose(rightHandBone)).Origin;
                            rightMotionModifierProcessed = true;
                        });
                        leftHandModifier.Connect(
                            SkeletonModifier3D.SignalName.ModificationProcessed, leftMotionCallback);
                        rightHandModifier.Connect(
                            SkeletonModifier3D.SignalName.ModificationProcessed, rightMotionCallback);
                        bool leftMotionTargetAccepted =
                            animationDriver.SetHandIkTarget("left", leftMotionGoal, .65f);
                        bool rightMotionTargetAccepted =
                            animationDriver.SetHandIkTarget("right", rightMotionGoal, .65f);
                        // Require sustained solver output, not a one-frame success.
                        // Some imported animation rigs settle their pole plane over
                        // several modifier callbacks; sample the final skeleton pose
                        // after eight complete physics/modifier passes.
                        const int handIkStabilityFrames = 8;
                        for (int frame = 0; frame < handIkStabilityFrames; frame++)
                            await ToSignal(GetTree(), SceneTree.SignalName.PhysicsFrame);
                        // The latest ModificationProcessed callbacks above hold
                        // the final post-IK pose. ForceUpdateAllBoneTransforms is an
                        // internal base-pose refresh and would discard modifier output.

                        leftHandModifier.Disconnect(
                            SkeletonModifier3D.SignalName.ModificationProcessed, leftMotionCallback);
                        rightHandModifier.Disconnect(
                            SkeletonModifier3D.SignalName.ModificationProcessed, rightMotionCallback);
                        bool bothHandsMoveTowardTheirTargets =
                            leftMotionAfter.DistanceTo(leftMotionGoal) <
                                leftMotionBefore.DistanceTo(leftMotionGoal) - .012f &&
                            rightMotionAfter.DistanceTo(rightMotionGoal) <
                                rightMotionBefore.DistanceTo(rightMotionGoal) - .012f;
                        handIkMotionProbeDrivesBothArms =
                            leftMotionTargetAccepted && rightMotionTargetAccepted &&
                            leftMotionModifierProcessed && rightMotionModifierProcessed &&
                            leftArmChainIsDirect && rightArmChainIsDirect &&
                            handModifiersUseMeasuredSkeleton &&
                            bothHandsMoveTowardTheirTargets;

                        // Restore the exact production dialogue placement/weights
                        // and AnimationTree process state before leaving the probe.
                        bool dialogueIkRestored =
                            animationDriver.SetHandIkTarget("left", leftHandGoal, .10f) &&
                            animationDriver.SetHandIkTarget("right", rightHandGoal, .24f);
                        bool dialogueWeightsRestored = dialogueIkRestored &&
                            Mathf.Abs(leftHandModifier.Influence - .10f) < .001f &&
                            Mathf.Abs(rightHandModifier.Influence - .24f) < .001f;
                        animationDriver.PlayLocomotionClip("Idle");
                        await ToSignal(GetTree(), SceneTree.SignalName.PhysicsFrame);
                        await ToSignal(GetTree(), SceneTree.SignalName.PhysicsFrame);

                        handIkTargetsDriveBothArms = leftTargetAccepted && rightTargetAccepted &&
                            targetNodesMatch && poleNodesResolve && influenceMatchesLiveDialogueGesture &&
                            leftConfiguredTargetResolves && rightConfiguredTargetResolves &&
                            leftModifierProcessed && rightModifierProcessed &&
                            dialogueWeightsRestored && handIkMotionProbeDrivesBothArms;
                        GD.Print($"[EOTR][IK_TEST] leftAccepted={leftTargetAccepted}; " +
                            $"rightAccepted={rightTargetAccepted}; targetNodes={targetNodesMatch}; " +
                            $"poleNodes={poleNodesResolve}; " +
                            $"poles=({leftElbowPole?.GlobalPosition})/({rightElbowPole?.GlobalPosition}); " +
                            $"paths={leftConfiguredTargetResolves}/{rightConfiguredTargetResolves}; " +
                            $"modifierSignals={leftModifierProcessed}/{rightModifierProcessed}; " +
                            $"dialogueInfluence={leftHandModifier.Influence:F3}/{rightHandModifier.Influence:F3}; " +
                            $"leftDistance={leftHandBefore.DistanceTo(leftHandGoal):F4}->{leftHandAfter.DistanceTo(leftHandGoal):F4}; " +
                            $"rightDistance={rightHandBefore.DistanceTo(rightHandGoal):F4}->{rightHandAfter.DistanceTo(rightHandGoal):F4}; " +
                            $"motionProbe={handIkMotionProbeDrivesBothArms}; " +
                            $"motionDistance={leftMotionBefore.DistanceTo(leftMotionGoal):F4}->" +
                            $"{leftMotionAfter.DistanceTo(leftMotionGoal):F4}/" +
                            $"{rightMotionBefore.DistanceTo(rightMotionGoal):F4}->" +
                            $"{rightMotionAfter.DistanceTo(rightMotionGoal):F4}; " +
                            $"motionProcessed={leftMotionModifierProcessed}/{rightMotionModifierProcessed}; " +
                            $"stabilityFrames={handIkStabilityFrames}; " +
                            $"chainDirect={leftArmChainIsDirect}/{rightArmChainIsDirect}; " +
                            $"modifierSkeletonMatches={handModifiersUseMeasuredSkeleton}; " +
                            $"modifierParents=({SafeNodePath(leftHandModifier.GetParent())})/" +
                            $"({SafeNodePath(rightHandModifier.GetParent())}); " +
                            $"measuredSkeleton={SafeNodePath(heroSkeleton)}; " +
                            $"bindPosePole=true; " +
                            $"poleSigns={animationDriver.GetHandIkPoleSign("left"):F0}/" +
                            $"{animationDriver.GetHandIkPoleSign("right"):F0}; " +
                            $"reach={leftReachMin:F3}-{leftReachMax:F3}/{rightReachMin:F3}-{rightReachMax:F3}; " +
                            $"probeDistance={leftProbeDistance:F3}/{rightProbeDistance:F3}; " +
                            $"dialogueWeightsRestored={dialogueWeightsRestored}; " +
                            $"goals=({leftHandGoal})/({rightHandGoal}); " +
                            $"after=({leftHandAfter})/({rightHandAfter}); " +
                            $"configuredPaths=({leftConfiguredTargetPath})/({rightConfiguredTargetPath}).");

                        animationDriver.ClearHandIkTarget("left");
                        animationDriver.ClearHandIkTarget("right");
                        await ToSignal(GetTree(), SceneTree.SignalName.PhysicsFrame);
                        await ToSignal(GetTree(), SceneTree.SignalName.PhysicsFrame);
                        handIkClearsWithoutResidualInfluence =
                            Mathf.Abs(leftHandModifier.Influence) < .001f &&
                            Mathf.Abs(rightHandModifier.Influence) < .001f;
                    }
                }

                SpringBoneSimulator3D? hairSpringSimulator =
                    FindDescendants<SpringBoneSimulator3D>(heroRoot)
                        .FirstOrDefault(item => item.Name == "EOTR_AAA_HairSpringSimulator");
                bool hairSpringChainsConfigured = animationDriver.HasHairSecondaryMotion &&
                    hairSpringSimulator is not null &&
                    hairSpringSimulator.GetCenterBoneName(0) == "Head" &&
                    hairSpringSimulator.GetCenterBoneName(1) == "Head";
                bool hairSpringRespondsToExternalForce = false;
                if (hairSpringChainsConfigured && hairSpringSimulator is not null &&
                    heroSkeleton is not null)
                {
                    int leftSpringBone = heroSkeleton.FindBone("Hair_Back_L_02");
                    int rightSpringBone = heroSkeleton.FindBone("Hair_Back_R_02");
                    if (leftSpringBone >= 0 && rightSpringBone >= 0)
                    {
                        // Isolate the spring response probe from animation writes.
                        // Restore the exact previous tree state before cinematic tests.
                        AnimationTree? springProbeTree = FindDescendants<AnimationTree>(heroRoot)
                            .FirstOrDefault();
                        ProcessModeEnum springProbeProcessMode =
                            springProbeTree?.ProcessMode ?? ProcessModeEnum.Inherit;
                        if (springProbeTree is not null)
                            springProbeTree.ProcessMode = ProcessModeEnum.Disabled;
                        await ToSignal(GetTree(), SceneTree.SignalName.PhysicsFrame);
                        await ToSignal(GetTree(), SceneTree.SignalName.PhysicsFrame);

                        // SkeletonModifier3D writes its final pose after AnimationMixer.
                        // Read the final global pose from the simulator's own processed
                        // callback, rather than the pre-modifier local animation pose.
                        Quaternion leftSpringBefore =
                            heroSkeleton.GetBoneGlobalPose(leftSpringBone).Basis.GetRotationQuaternion();
                        Quaternion rightSpringBefore =
                            heroSkeleton.GetBoneGlobalPose(rightSpringBone).Basis.GetRotationQuaternion();
                        Quaternion leftSpringAfter = leftSpringBefore;
                        Quaternion rightSpringAfter = rightSpringBefore;
                        bool springModifierProcessed = false;
                        Callable springProcessedCallback = Callable.From(() =>
                        {
                            leftSpringAfter = heroSkeleton.GetBoneGlobalPose(leftSpringBone)
                                .Basis.GetRotationQuaternion();
                            rightSpringAfter = heroSkeleton.GetBoneGlobalPose(rightSpringBone)
                                .Basis.GetRotationQuaternion();
                            springModifierProcessed = true;
                        });
                        hairSpringSimulator.Connect(
                            SkeletonModifier3D.SignalName.ModificationProcessed,
                            springProcessedCallback);
                        // External force is temporary and only used to prove that the
                        // imported hair chains are actively simulated by the engine.
                        hairSpringSimulator.ExternalForce = new Vector3(.35f, .03f, .18f);
                        for (int frame = 0; frame < 18; frame++)
                            await ToSignal(GetTree(), SceneTree.SignalName.PhysicsFrame);
                        hairSpringSimulator.Disconnect(
                            SkeletonModifier3D.SignalName.ModificationProcessed,
                            springProcessedCallback);
                        float leftSpringAngle = leftSpringBefore.AngleTo(leftSpringAfter);
                        float rightSpringAngle = rightSpringBefore.AngleTo(rightSpringAfter);
                        hairSpringRespondsToExternalForce = springModifierProcessed &&
                            leftSpringAngle > .002f && rightSpringAngle > .002f &&
                            leftSpringAngle < .85f && rightSpringAngle < .85f;
                        hairSpringSimulator.ExternalForce = Vector3.Zero;
                        hairSpringSimulator.Reset();
                        if (springProbeTree is not null)
                            springProbeTree.ProcessMode = springProbeProcessMode;
                        await ToSignal(GetTree(), SceneTree.SignalName.PhysicsFrame);
                        await ToSignal(GetTree(), SceneTree.SignalName.PhysicsFrame);
                        animationDriver.PlayLocomotionClip("Idle");
                        bool springProbeRestoredAnimationTree =
                            animationDriver.HasOriginalAnimationRig;
                        GD.Print($"[EOTR][HAIR_SPRING_TEST] configured={hairSpringChainsConfigured}; " +
                            $"treeRestored={springProbeRestoredAnimationTree}; " +
                            $"probeForce={hairSpringSimulator.ExternalForce}; " +
                            $"modifierProcessed={springModifierProcessed}; " +
                            $"leftAngle={leftSpringAngle:F4}; rightAngle={rightSpringAngle:F4}; " +
                            $"jointCounts={hairSpringSimulator.GetJointCount(0)}/" +
                            $"{hairSpringSimulator.GetJointCount(1)}.");
                    }
                }

                string[] formTransformationClips =
                [
                    "Cinematic_Transform_RiftAwakening",
                    "Cinematic_Transform_WildheartAscension",
                    "Cinematic_Transform_AstralAscendant",
                    "Cinematic_Transform_RiftSovereign"
                ];
                bool hasFormSpecificTransformationClipSet =
                    formTransformationClips.All(animationDriver.HasClip);
                bool everyTransformationEntryIsHeldByTheCinematic =
                    formTransformationClips.All(Actors.HeroAnimationDriver.IsHeldActionState);
                bool formTransformationsUseFullBodyLayer =
                    hasFormSpecificTransformationClipSet &&
                    everyTransformationEntryIsHeldByTheCinematic;
                bool transformationLockSurvivesImportedClipEnd = false;
                foreach (string transformationClip in formTransformationClips)
                {
                    bool transformationActionStarts =
                        animationDriver.PlayAction(transformationClip);
                    if (transformationActionStarts)
                    {
                        await ToSignal(GetTree(), SceneTree.SignalName.PhysicsFrame);
                        await ToSignal(GetTree(), SceneTree.SignalName.PhysicsFrame);
                    }
                    formTransformationsUseFullBodyLayer &= transformationActionStarts &&
                        animationDriver.CurrentAnimationState == transformationClip &&
                        animationDriver.IsActionLocked &&
                        !animationDriver.IsUpperBodyActionActive &&
                        Actors.HeroAnimationDriver.IsHeldActionState(transformationClip);

                    if (transformationClip == formTransformationClips[0] &&
                        transformationActionStarts)
                    {
                        float fullEntryClipLength = animationDriver.GetClipLength(
                            transformationClip, fallbackSeconds: .75f);
                        await ToSignal(
                            GetTree().CreateTimer(Math.Max(.25f, fullEntryClipLength + .08f)),
                            SceneTreeTimer.SignalName.Timeout);
                        transformationLockSurvivesImportedClipEnd =
                            animationDriver.IsActionLocked &&
                            !animationDriver.IsUpperBodyActionActive &&
                            animationDriver.CurrentAnimationState == transformationClip;
                    }

                    animationDriver.ReleaseActionLock();
                    await ToSignal(GetTree(), SceneTree.SignalName.PhysicsFrame);
                    await ToSignal(GetTree(), SceneTree.SignalName.PhysicsFrame);
                }

                bool hasWindDrivenVisualDetailLayer =
                    animationDriver.VisualDetailPieceCount >= 5;
                bool hasLayeredPbrArmour =
                    animationDriver.VisualArmorPieceCount >= 16;

                animationTreeReady = hasOriginalTree && hasLocomotionBlend &&
                    hasUpperBodyLayer && hasRequiredStates && hasBaseClips && hasOriginalFootIk &&
                    hasHandPlacementIK && hasFacialRig && hasCompleteFacialClipSet &&
                    angerExpressionUsesFacialLayer && surpriseExpressionUsesFacialLayer &&
                    eyeGazeRespondsAndRestores &&
                    manualBlinkMovesBothEyelids && manualBlinkReturnsToRest &&
                    handIkTargetsDriveBothArms && handIkMotionProbeDrivesBothArms &&
                    handIkClearsWithoutResidualInfluence &&
                    hasCinematicAwakeningClip && cinematicActionUsesFullBodyLayer &&
                    hasFormSpecificTransformationClipSet && formTransformationsUseFullBodyLayer &&
                    transformationLockSurvivesImportedClipEnd &&
                    hasWindDrivenVisualDetailLayer && hasLayeredPbrArmour &&
                    hairSpringChainsConfigured && hairSpringRespondsToExternalForce &&
                    completeWeaponClipSet && weaponResolversMatch && hasCompleteWeaponVisualSet &&
                    everyWeaponVisualCanBeEquipped && defaultWeaponVisualRestored &&
                    hasCompleteWeaponTrailSet && weaponTrailWaitsForWindup &&
                    spearTrailUsesRightHandOnly && dualBladeTrailAttackStarts &&
                    dualBladeTrailsUseBothHands && weaponTrailsStopAfterActiveWindow &&
                    hasBodyPbr && allOriginalSurfacesUseMobilePbr &&
                    allHeroSurfacesHaveAlbedoOrmAndNormalMaps &&
                    attackActionStarts && attackStateReached && attackLockHeld &&
                    locomotionContinuesDuringAttack && locomotionRestored &&
                    weaponAnimationStarts && weaponStateReached;
                GD.Print($"[EOTR][ANIMATION_TREE] rig={hasOriginalTree}; " +
                    $"root={animationDriver.AnimationTreeRootType}; " +
                    $"locomotion={animationDriver.LocomotionNodeType}; " +
                    $"blendPoints={animationDriver.LocomotionBlendPointCount}; " +
                    $"states={animationDriver.AnimationStateCount}; " +
                    $"clips={hasBaseClips}; weaponClips={completeWeaponClipSet}/{weaponResolversMatch}; " +
                    $"faceRig={hasFacialRig}; faceClips={hasCompleteFacialClipSet}; " +
                    $"anger={angerExpressionUsesFacialLayer}; surprise={surpriseExpressionUsesFacialLayer}; " +
                    $"eyeGaze={eyeGazeRespondsAndRestores}; handIkTargets={handIkTargetsDriveBothArms}; " +
                    $"handIkClear={handIkClearsWithoutResidualInfluence}; " +
                    $"cinematicClip={hasCinematicAwakeningClip}; " +
                    $"cinematicFullBody={cinematicActionUsesFullBodyLayer}; " +
                    $"formTransformClips={hasFormSpecificTransformationClipSet}; " +
                    $"formTransformFullBody={formTransformationsUseFullBodyLayer}; " +
                    $"windClothPieces={animationDriver.VisualDetailPieceCount}; " +
                    $"layeredArmourMeshes={animationDriver.VisualArmorPieceCount}; " +
                    $"hairSpring={hairSpringChainsConfigured}/{hairSpringRespondsToExternalForce}; " +
                    $"handIk={hasHandPlacementIK}/{animationDriver.HandIkChainCount}; " +
                    $"weaponVisuals={hasCompleteWeaponVisualSet}/{animationDriver.AvailableWeaponVisualCount}; " +
                    $"weaponMeshesSkinned={everyWeaponVisualIsSkinned}/{importedWeaponMeshes.Length}; " +
                    $"weaponSkinHands={weaponSkinBoneBindingsMatch}; " +
                    $"weaponSwap={everyWeaponVisualCanBeEquipped}/{defaultWeaponVisualRestored}; " +
                    $"weaponTrails={hasCompleteWeaponTrailSet}/{animationDriver.WeaponTrailCount}; " +
                    $"trailTiming={weaponTrailWaitsForWindup}/{spearTrailUsesRightHandOnly}; " +
                    $"dualTrail={dualBladeTrailsUseBothHands}/{weaponTrailsStopAfterActiveWindow}; " +
                    $"characterPbr=body:{hasBodyPbr}; " +
                    $"originalPbrSurfaces={convertedMobilePbrSurfaceCount}/{authoredStandardSurfaceCount}; " +
                    $"heroPbrMaps={heroPbrSurfaceCount}/{convertedMobilePbrSurfaceCount}; " +
                    $"footIk={hasOriginalFootIk}/{animationDriver.FootIkChainCount}; " +
                    $"upperBodyTracks={animationDriver.UpperBodyFilterTrackCount}/12; " +
                    $"upperBones={animationDriver.MatchedUpperBodyBoneNames}; attackRequest={attackActionStarts}; " +
                    $"attackReached={attackStateReached}; lockHeld={attackLockHeld}; " +
                    $"movingDuringAttack={locomotionContinuesDuringAttack}; restored={locomotionRestored}; " +
                    $"weaponClip={weaponAnimationStarts}; weaponState={weaponStateReached}; " +
                    $"current={animationDriver.CurrentAnimationState}");
                if (!animationTreeReady)
                    GD.PushError($"AnimationTree/BlendSpace2D acceptance failed for {resourcePath}.");
            }

            GD.Print($"[EOTR][FBX] {resourcePath}: skeletons={skeletons.Count}, " +
                $"maxBones={skeletons.Select(s => s.GetBoneCount()).DefaultIfEmpty(0).Max()}, " +
                $"animationClips={clips.Length}, unique={hasUniqueClip}, animationTree={animationTreeReady}");

            modelAcceptancePassed = hasHumanoidRig && hasClipLibrary && completeLocomotionAndCombat &&
                completeWeaponClipSet && weaponResolversMatch &&
                hasUniqueClip && animationTreeReady;
        }
        finally
        {
            // Release each driver while its imported AnimationPlayer and Skeleton3D
            // are still inside the live SceneTree. Node exit notifications then run
            // as a safe, idempotent fallback when the owning FBX root is freed.
            Actors.HeroAnimationDriver[] heroDrivers =
                FindDescendants<Actors.HeroAnimationDriver>(model).ToArray();
            foreach (Actors.HeroAnimationDriver driver in heroDrivers)
            {
                if (GodotObject.IsInstanceValid(driver))
                    driver.ReleaseBoundHeroResources();
            }

            ulong[] modelNodeIds = FindDescendants<Node>(model)
                .Select(node => node.GetInstanceId())
                .ToArray();
            string[] modelNodeTypes = FindDescendants<Node>(model)
                .Select(node => node.GetType().Name)
                .ToArray();
            bool heroBindingsReleased = heroDrivers.All(driver =>
                !GodotObject.IsInstanceValid(driver) || !driver.HasOriginalAnimationRig);
            GD.Print($"[EOTR][HERO_BINDING_RELEASE] asset={resourcePath}; " +
                $"drivers={heroDrivers.Length}; playerReleased={heroBindingsReleased}.");
            model.Free();
            await ToSignal(GetTree(), SceneTree.SignalName.ProcessFrame);
            await ToSignal(GetTree(), SceneTree.SignalName.PhysicsFrame);
            int modelSurvivors = modelNodeIds.Count(GodotObject.IsInstanceIdValid);
            modelHierarchyReleased = modelSurvivors == 0;
            GD.Print($"[EOTR][HERO_SCENE_TEARDOWN] asset={resourcePath}; " +
                $"nodes={modelNodeIds.Length}; survivors={modelSurvivors}; " +
                $"types={string.Join(",", modelNodeTypes.GroupBy(type => type).Select(group => group.Key + ':' + group.Count()))}.");
            if (!modelHierarchyReleased)
                GD.PushError($"Hero scene '{resourcePath}' left {modelSurvivors} nodes alive after disposal.");
        }

        return modelAcceptancePassed && modelHierarchyReleased;
    }

    private bool TestPlayerSceneDependencies()
    {
        PackedScene? packed = LoadUncachedTestScene("res://scenes/actors/player.tscn");
        if (packed is null)
        {
            GD.PushError("Original player gameplay scene did not load.");
            return false;
        }

        Node instance = packed.Instantiate();
        ulong[] instanceNodeIds = FindDescendants<Node>(instance)
            .Select(node => node.GetInstanceId())
            .ToArray();
        bool dependenciesValid = false;
        try
        {
            bool hasActor = instance is Actors.PlayerCharacter;
            bool hasCombat = instance.GetNodeOrNull<CombatController>("CombatController") is not null;
            bool hasTransformation = instance.GetNodeOrNull<TransformationController>("TransformationController") is not null;
            bool hasAnimation = instance.GetNodeOrNull<Actors.HeroAnimationDriver>("HeroAnimationDriver") is not null;
            bool hasTargetLock = instance.GetNodeOrNull<TargetLockController>("TargetLockController") is not null;
            bool hasInteractor = instance.GetNodeOrNull<World.PlayerInteractor>("PlayerInteractor") is not null;
            GD.Print($"[EOTR][PLAYER] actor={hasActor}, combat={hasCombat}, transform={hasTransformation}, animation={hasAnimation}, targetLock={hasTargetLock}, interactor={hasInteractor}");
            dependenciesValid = hasActor && hasCombat && hasTransformation && hasAnimation && hasTargetLock && hasInteractor;
        }
        finally
        {
            // This fixture was instantiated off-tree; QueueFree has no active
            // SceneTree boundary to process here, so release it immediately.
            instance.Free();
        }

        int playerSceneSurvivors = instanceNodeIds.Count(GodotObject.IsInstanceIdValid);
        GD.Print($"[EOTR][PLAYER_SCENE_TEARDOWN] nodes={instanceNodeIds.Length}; survivors={playerSceneSurvivors}.");
        Check(playerSceneSurvivors == 0,
            "off_tree_player_scene_dependency_fixture_releases_every_node_immediately");
        return dependenciesValid && playerSceneSurvivors == 0;
    }

    private async Task<bool> TestOriginalEnvironmentShaderImport(string resourcePath)
    {
        PackedScene? packed = LoadUncachedTestScene(resourcePath);
        if (packed is null)
            return false;

        Node model = packed.Instantiate();
        bool accepted = false;
        bool hierarchyReleased = false;
        try
        {
            await AttachImportedFixtureForPhysics(model);
            MeshInstance3D[] meshes = FindDescendants<MeshInstance3D>(model).ToArray();
            bool HasShaderSurface(MeshInstance3D mesh, string shaderPath, string nameToken)
            {
                if (mesh.Mesh is null)
                    return false;

                for (int surface = 0; surface < mesh.Mesh.GetSurfaceCount(); surface++)
                {
                    Material? material = mesh.GetSurfaceOverrideMaterial(surface);
                    if (material is ShaderMaterial shaderMaterial &&
                        shaderMaterial.Shader?.ResourcePath == shaderPath &&
                        (shaderMaterial.ResourceName.Contains(nameToken, StringComparison.OrdinalIgnoreCase) ||
                         mesh.Name.ToString().Contains(nameToken, StringComparison.OrdinalIgnoreCase)))
                        return true;
                }
                return false;
            }

            bool water = meshes.Any(mesh =>
                HasShaderSurface(mesh, "res://shaders/eotr_water.gdshader", "River"));
            bool foliage = meshes.Any(mesh =>
                HasShaderSurface(mesh, "res://shaders/eotr_foliage_wind.gdshader", "Canopy") ||
                HasShaderSurface(mesh, "res://shaders/eotr_foliage_wind.gdshader", "Fern") ||
                HasShaderSurface(mesh, "res://shaders/eotr_foliage_wind.gdshader", "Foliage"));

            string surfaceReport = string.Join(" | ", meshes.SelectMany(mesh =>
                Enumerable.Range(0, mesh.Mesh?.GetSurfaceCount() ?? 0).Select(surface =>
                    $"{mesh.Name}/{mesh.Mesh!.SurfaceGetMaterial(surface)?.ResourceName ?? "no-source-material"}/" +
                    $"{(mesh.GetSurfaceOverrideMaterial(surface) as ShaderMaterial)?.ResourceName ?? "no-shader"}")));
            GD.Print($"[EOTR][NATURE_SHADER] water={water}; foliage={foliage}; " +
                $"sourceMeshes={meshes.Length}; surfaces={surfaceReport}");
            accepted = water && foliage;
        }
        finally
        {
            hierarchyReleased = await ReleaseAttachedImportedFixture(model);
        }

        return accepted && hierarchyReleased;
    }

    private async Task<bool> TestExpandedRegionArchitectureCollisionImports()
    {
        (string Id, string ShortName, int Minimum)[] regions =
        [
            ("ember_scar", "EmberScar", 50),
            ("frostveil", "Frostveil", 70),
            ("drowned_mire", "DrownedMire", 100),
            ("hollow_citadel", "HollowCitadel", 80)
        ];

        bool allAccepted = true;
        foreach ((string id, string shortName, int expectedMinimum) in regions)
        {
            string path = $"res://art/regions_aaa/{id}/EOTR_{shortName}_AAA_TerrainCollision.fbx";
            PackedScene? packed = LoadUncachedTestScene(path);
            if (packed is null)
            {
                GD.PushError($"[EOTR][REGION_COLLISION] {id} collider did not import: {path}");
                allAccepted = false;
                continue;
            }

            SceneState sceneState = packed.GetState();
            int staticBodies = 0;
            int collisionShapes = 0;
            for (int index = 0; index < sceneState.GetNodeCount(); index++)
            {
                string nodeType = sceneState.GetNodeType(index).ToString();
                if (nodeType == nameof(StaticBody3D))
                    staticBodies++;
                else if (nodeType == nameof(CollisionShape3D))
                    collisionShapes++;
            }

            Node root = packed.Instantiate();
            bool regionAccepted = false;
            bool hierarchyReleased = false;
            try
            {
                await AttachImportedFixtureForPhysics(root);
                int components = root.HasMeta("eotr_region_architecture_collision_components")
                    ? root.GetMeta("eotr_region_architecture_collision_components").AsInt32()
                    : 0;
                int minimum = root.HasMeta("eotr_region_architecture_collision_minimum")
                    ? root.GetMeta("eotr_region_architecture_collision_minimum").AsInt32()
                    : 0;
                bool accepted = root.HasMeta("eotr_region_architecture_collision_present") &&
                    root.GetMeta("eotr_region_architecture_collision_present").AsBool();
                regionAccepted = components >= expectedMinimum &&
                    minimum == expectedMinimum && accepted &&
                    staticBodies > 0 && collisionShapes > 0;

                GD.Print($"[EOTR][REGION_COLLISION] {id}: metadata={components}/{minimum}, " +
                    $"sceneNodes={sceneState.GetNodeCount()}, StaticBody3D={staticBodies}, " +
                    $"CollisionShape3D={collisionShapes}, accepted={regionAccepted}.");
            }
            finally
            {
                hierarchyReleased = await ReleaseAttachedImportedFixture(root);
            }

            allAccepted &= regionAccepted && hierarchyReleased;
        }

        return allAccepted;
    }

    private async Task<bool> TestMireHutArchitectureCollisionImport()
    {
        const string path =
            "res://art/regions_aaa/drowned_mire/EOTR_DrownedMire_AAA_TerrainCollision.fbx";
        PackedScene? packed = LoadUncachedTestScene(path);
        if (packed is null)
        {
            GD.PushError("Drowned Mire terrain/settlement collider did not import as a PackedScene.");
            return false;
        }

        Node root = packed.Instantiate();
        bool accepted = false;
        bool hierarchyReleased = false;
        try
        {
            await AttachImportedFixtureForPhysics(root);
            int architectureComponents = root.HasMeta(
                "eotr_mire_hut_architecture_collision_components")
                ? root.GetMeta("eotr_mire_hut_architecture_collision_components").AsInt32()
                : 0;
            int staticBodies = FindDescendants<StaticBody3D>(root).Count();
            int shapes = FindDescendants<CollisionShape3D>(root)
                .Count(shape => shape.Shape is not null && !shape.Disabled);
            bool metadataAccepted = root.HasMeta(
                    "eotr_mire_hut_architecture_collision_present") &&
                root.GetMeta("eotr_mire_hut_architecture_collision_present").AsBool();

            GD.Print(
                $"[EOTR][MIRE_COLLISION] components={architectureComponents}, " +
                $"staticBodies={staticBodies}, shapes={shapes}.");
            accepted = architectureComponents >= 100 &&
                metadataAccepted &&
                staticBodies > 0 &&
                shapes > 0;
        }
        finally
        {
            hierarchyReleased = await ReleaseAttachedImportedFixture(root);
        }

        return accepted && hierarchyReleased;
    }

    private async Task<bool> TestStaticModelImport(string resourcePath)
    {
        PackedScene? packed = LoadUncachedTestScene(resourcePath);
        if (packed is null)
        {
            GD.PushError("Original Blender environment FBX did not import as a PackedScene: " + resourcePath);
            return false;
        }

        Node model = packed.Instantiate();
        bool modelAccepted = false;
        bool hierarchyReleased = false;
        try
        {
            await AttachImportedFixtureForPhysics(model);
            int meshCount = FindDescendants<MeshInstance3D>(model).Count();
            GD.Print($"[EOTR][FBX] {resourcePath}: meshInstances={meshCount}");
            modelAccepted = meshCount > 0;
        }
        finally
        {
            hierarchyReleased = await ReleaseAttachedImportedFixture(model);
        }

        return modelAccepted && hierarchyReleased;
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

    private bool TestRegionTransitionRequestsAreTransactional()
    {
        WorldService world = WorldService.Instance;
        GameState state = GameState.Instance;
        string originalRegion = state.CurrentRegion;
        Vector3 originalPosition = state.PlayerPosition;
        Quaternion originalRotation = state.PlayerRotation;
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
        Quaternion requestedRotation = Quaternion.Identity;
        bool authoredSpawnWasRequested = true;
        Action<string, Vector3, Quaternion, bool> observer =
            (region, position, rotation, useAuthoredSpawnPoint) =>
            {
                requestedRegion = region;
                requestedPosition = position;
                requestedRotation = rotation;
                authoredSpawnWasRequested = useAuthoredSpawnPoint;
            };

        world.RegionTransitionRequested += observer;
        Vector3 destination = new(17, 2, -9);
        Quaternion destinationRotation =
            Quaternion.FromEuler(new Vector3(0, Mathf.DegToRad(73f), 0));
        bool accepted = world.FastTravel("verdant_reach", destination, destinationRotation);
        world.RegionTransitionRequested -= observer;
        world.ActivatedShrines.Remove(shrine.Id);

        bool requestWasRaised = accepted &&
            requestedRegion == "verdant_reach" &&
            requestedPosition.IsEqualApprox(destination) &&
            requestedRotation.IsEqualApprox(destinationRotation) &&
            !authoredSpawnWasRequested;
        bool saveStateWasNotMutated = state.CurrentRegion == originalRegion &&
            state.PlayerPosition.IsEqualApprox(originalPosition) &&
            state.PlayerRotation.IsEqualApprox(originalRotation) &&
            world.CurrentWeather == originalWeather &&
            Mathf.IsEqualApprox((float)world.WorldTimeHours, (float)originalTime);

        return requestWasRaised && saveStateWasNotMutated;
    }

    private bool TestRegionEntryRequestsAuthoredSpawnPoint()
    {
        WorldService world = WorldService.Instance;
        GameState state = GameState.Instance;
        WorldSnapshot originalWorld = world.Capture();
        QuestSnapshot originalQuests = QuestService.Instance.Capture();
        int originalLevel = state.Level;
        string originalRegion = state.CurrentRegion;
        Vector3 originalPosition = state.PlayerPosition;
        Quaternion originalRotation = state.PlayerRotation;
        string originalWeather = world.CurrentWeather;

        var authoredMarker = new World.RegionSpawnPoint
        {
            Name = "RotatedAuthoredSpawnPointParityTest",
            RegionId = "EmberScar",
            Position = new Vector3(4.5f, 2.25f, 7.75f),
            RotationDegrees = new Vector3(0f, 67f, 0f)
        };
        AddChild(authoredMarker);

        state.Level = Math.Max(originalLevel, GameCatalog.GetRegion("ember_scar").UnlockLevel);
        // The new campaign gate must accept this transition only after the
        // Verdant boss and its main-story choice have both been recorded.
        world.CompletedBosses.Add("boss.verdant_guardian");
        QuestService.Instance.CompletedQuests.Add("quest.verdant.roots_that_remember");
        QuestService.Instance.StoryChoices["choice.verdant.root_memory"] = "preserve_roots";
        string requestedRegion = "";
        Vector3 requestedPosition = Vector3.Zero;
        Quaternion requestedRotation = Quaternion.Identity;
        bool useAuthoredSpawnPoint = false;
        Action<string, Vector3, Quaternion, bool> observer =
            (region, position, rotation, useAuthored) =>
            {
                requestedRegion = region;
                requestedPosition = position;
                requestedRotation = rotation;
                useAuthoredSpawnPoint = useAuthored;
            };

        Transform3D authoredTransform = world.RegionSpawnTransform("ember_scar");
        world.RegionTransitionRequested += observer;
        bool accepted = world.EnterRegion("ember_scar");
        world.RegionTransitionRequested -= observer;

        state.Level = originalLevel;
        authoredMarker.Free();
        world.Restore(originalWorld);
        QuestService.Instance.Restore(originalQuests);

        Quaternion expectedRotation = authoredTransform.Basis.GetRotationQuaternion();
        bool requestWasRaised = accepted &&
            requestedRegion == "ember_scar" &&
            useAuthoredSpawnPoint &&
            requestedPosition.IsEqualApprox(authoredTransform.Origin) &&
            requestedRotation.IsEqualApprox(expectedRotation);
        bool saveStateWasNotMutated = state.CurrentRegion == originalRegion &&
            state.PlayerPosition.IsEqualApprox(originalPosition) &&
            state.PlayerRotation.IsEqualApprox(originalRotation) &&
            world.CurrentWeather == originalWeather;

        return requestWasRaised && saveStateWasNotMutated;
    }

    private async Task<bool> TestCampaignEndingCinematicStage()
    {
        const string formId = "wildheart_ascension";
        if (!UI.CampaignEndingCinematicStage.HasOriginalAssets(formId))
        {
            GD.PushError("[EOTR][ENDING_STAGE_TEST] A required original hero, boss or Citadel FBX is missing.");
            return false;
        }

        var stage = new UI.CampaignEndingCinematicStage
        {
            Name = "CampaignEndingCinematicRuntimeAcceptance",
            Modulate = Colors.White
        };
        stage.Configure(CampaignEndingRoute.Restoration, formId);
        AddChild(stage);

        try
        {
            await ToSignal(GetTree(), SceneTree.SignalName.ProcessFrame);
            await ToSignal(GetTree(), SceneTree.SignalName.ProcessFrame);

            SubViewportContainer? container =
                stage.GetNodeOrNull<SubViewportContainer>("EndingStageViewportContainer");
            SubViewport? viewport = container?.GetNodeOrNull<SubViewport>("EndingStageWorld");
            Node3D? world = viewport?.GetNodeOrNull<Node3D>("CampaignEpilogueWorld");
            bool stageStructureReady = stage.IsStageReady &&
                stage.Route == CampaignEndingRoute.Restoration &&
                stage.HeroFormId == formId &&
                stage.HeroAssetPath.EndsWith("EOTR_Hero_WildheartAscension.fbx", StringComparison.Ordinal) &&
                stage.BossAssetPath.EndsWith("EOTR_Boss_boss_rift_sovereign.fbx", StringComparison.Ordinal) &&
                container is { Stretch: true, StretchShrink: 2 } &&
                viewport is { OwnWorld3D: true, RenderTargetUpdateMode: SubViewport.UpdateMode.Always } &&
                stage.StageCamera is { Current: true } &&
                world is not null;

            bool allOriginalModelsLoaded = stage.HasOriginalHeroRig &&
                stage.HasOriginalBossRig &&
                stage.HasOriginalCitadelBackdrop &&
                FindDescendants<Node3D>(stage).Any(node => node.Name == "EndingHero_wildheart_ascension") &&
                FindDescendants<Node3D>(stage).Any(node => node.Name == "EndingRiftSovereign") &&
                FindDescendants<Node3D>(stage).Any(node => node.Name == "OriginalHollowCitadelEpilogueBackdrop");

            Color restoration = UI.CampaignEndingCinematicStage.GetRouteAccent(CampaignEndingRoute.Restoration);
            Color balance = UI.CampaignEndingCinematicStage.GetRouteAccent(CampaignEndingRoute.Balance);
            Color containment = UI.CampaignEndingCinematicStage.GetRouteAccent(CampaignEndingRoute.Containment);
            bool routesHaveDistinctEnergy = restoration != balance &&
                restoration != containment && balance != containment &&
                stage.RouteAccent == restoration;

            bool originalStagePresentation = stage.ParticleBudget == 36 &&
                FindDescendants<MeshInstance3D>(stage).Any(mesh => mesh.Name == "CampaignRiftConvergenceRing") &&
                FindDescendants<MeshInstance3D>(stage).Any(mesh => mesh.Name == "CampaignRouteGroundSigil") &&
                FindDescendants<MeshInstance3D>(stage).Any(mesh => mesh.Name == "EpilogueObsidianStageFloor") &&
                FindDescendants<GpuParticles3D>(stage).Any(particles =>
                    particles.Name == "CampaignEpilogueMotes" && particles.Amount == 36) &&
                FindDescendants<OmniLight3D>(stage).Any(light =>
                    light.Name == "CampaignRouteCoreLight" && !light.ShadowEnabled);
            MeshInstance3D[] endingMeshes = FindDescendants<MeshInstance3D>(stage).ToArray();
            AnimationPlayer[] activeEndingAnimations = FindDescendants<AnimationPlayer>(stage)
                .Where(player => player.IsPlaying())
                .ToArray();
            bool originalRigPerformances = stage.HeroPerformanceClip == "Victory" &&
                stage.BossPerformanceClip == "Defeat" &&
                activeEndingAnimations.Length >= 2;
            bool endingScoreReady = AudioManager.Instance is { } endingAudio &&
                GodotObject.IsInstanceValid(endingAudio) &&
                endingAudio.CurrentMusicState == "ending" &&
                endingAudio.CurrentEndingRoute == CampaignEndingRoute.Restoration &&
                endingAudio.HasCue("ending_restoration") &&
                AudioManager.GetEndingMusicTempo(CampaignEndingRoute.Restoration) == 76 &&
                AudioManager.GetEndingMotifDegree(CampaignEndingRoute.Restoration, 0) == 12;
            bool routeLandmarksReady = Enumerable.Range(0, 4).All(index =>
                    endingMeshes.Any(mesh => mesh.Name == $"EpilogueRoutePillar_{index}") &&
                    endingMeshes.Any(mesh => mesh.Name == $"EpilogueRestorationLeaf_{index}") &&
                    endingMeshes.Any(mesh => mesh.Name == $"EpilogueRoutePillarRing_{index}")) &&
                UI.CampaignEndingCinematicStage.GetHeroEndingPerformanceClip(
                    CampaignEndingRoute.Containment) == "Cast" &&
                UI.CampaignEndingCinematicStage.GetHeroEndingPerformanceClip(
                    CampaignEndingRoute.Balance) == "Victory";

            bool accepted = stageStructureReady && allOriginalModelsLoaded &&
                routesHaveDistinctEnergy && originalStagePresentation &&
                originalRigPerformances && endingScoreReady && routeLandmarksReady;
            Check(accepted,
                "campaign_epilogue_loads_original_selected_hero_sovereign_and_hollow_citadel_with_three_distinct_mobile_route_stages");
            if (!accepted)
                GD.PushError(
                    $"[EOTR][ENDING_STAGE_TEST] structure={stageStructureReady}; " +
                    $"originalModels={allOriginalModelsLoaded}; routes={routesHaveDistinctEnergy}; " +
                    $"presentation={originalStagePresentation}; performances={originalRigPerformances}; " +
                    $"endingScore={endingScoreReady}; routeLandmarks={routeLandmarksReady}; heroClip={stage.HeroPerformanceClip}; " +
                    $"bossClip={stage.BossPerformanceClip}; hero={stage.HeroAssetPath}; " +
                    $"route={stage.Route}; particles={stage.ParticleBudget}.");
            return accepted;
        }
        finally
        {
            if (GodotObject.IsInstanceValid(stage) && stage.IsInsideTree())
                stage.QueueFree();
            await ToSignal(GetTree(), SceneTree.SignalName.ProcessFrame);
            await ToSignal(GetTree(), SceneTree.SignalName.PhysicsFrame);
        }
    }

    private async Task<bool> TestFinalBossWaitsForAllFiveCampaignDecisions()
    {
        QuestService quests = QuestService.Instance;
        WorldService world = WorldService.Instance;
        QuestSnapshot originalQuests = quests.Capture();
        WorldSnapshot originalWorld = world.Capture();
        BossCharacter? boss = null;
        int readyEvents = 0;
        Action<BossCharacter> readyObserver = candidate =>
        {
            if (boss is not null && candidate == boss)
                readyEvents++;
        };
        BossCharacter.BossReady += readyObserver;

        try
        {
            // Stage the first four valid chapter choices, but deliberately leave
            // the Citadel's "erased names" decision unresolved.
            var stagedChoices = new Dictionary<string, string>(StringComparer.Ordinal);
            quests.CompletedQuests = NarrativeChoiceCatalog.Choices
                .Where(choice => choice.Id != "choice.citadel.erased_names")
                .Select(choice => choice.UnlockQuestId)
                .ToHashSet(StringComparer.Ordinal);
            foreach (NarrativeChoiceDefinition choice in NarrativeChoiceCatalog.Choices)
            {
                if (choice.Id == "choice.citadel.erased_names")
                    continue;
                stagedChoices[choice.Id] = choice.First.Id;
            }

            quests.StoryChoices = stagedChoices;
            world.CompletedBosses.Remove("boss.rift_sovereign");

            PackedScene? bossScene = LoadUncachedTestScene(
                "res://scenes/actors/boss.tscn");
            if (bossScene is null)
            {
                GD.PushError("[EOTR][CAMPAIGN_TEST] Original boss controller scene is missing.");
                return false;
            }

            boss = bossScene.Instantiate<BossCharacter>();
            if (boss is null)
                return false;

            boss.BossId = "boss.rift_sovereign";
            boss.Name = "RiftSovereignFinalDecisionAcceptance";
            AddChild(boss);

            float sealedHealth = boss.Health;
            Node3D? seal = boss.GetNodeOrNull<Node3D>("RiftSovereignCampaignSeal");
            bool sealVisible = seal is not null && seal.IsInsideTree() &&
                seal.GetNodeOrNull<MeshInstance3D>("SovereignSealOuterRing")?.Mesh is TorusMesh &&
                seal.GetNodeOrNull<MeshInstance3D>("SovereignSealInnerRing")?.Mesh is TorusMesh &&
                seal.GetNodeOrNull<Label3D>("SovereignSealRequirement") is not null;

            bool sealedCorrectly = boss.IsInsideTree() &&
                boss.HasOriginalActorVisual &&
                boss.IsCampaignSealed &&
                !boss.IsInGroup("enemies") &&
                !boss.IsInGroup("bosses") &&
                boss.CollisionLayer == 0 &&
                boss.CollisionMask == 0 &&
                sealVisible &&
                readyEvents == 0;

            boss.TakeDamage(800f, Vector3.Zero);
            boss.ApplyStagger(2f);
            bool sealedBossCannotBeDamaged = boss.IsCampaignSealed &&
                Math.Abs(boss.Health - sealedHealth) < .001f &&
                boss.CampaignRoute == CampaignEndingRoute.Unresolved;

            NarrativeChoiceDefinition finalChoice = NarrativeChoiceCatalog.Choices
                .Single(choice => choice.Id == "choice.citadel.erased_names");
            bool stillSealedWithoutFifthQuest = !quests.HasAllCompletedCampaignDecisions;
            quests.CompletedQuests.Add(finalChoice.UnlockQuestId);
            quests.StoryChoices[finalChoice.Id] = finalChoice.First.Id;
            bool published = quests.NotifyStoryChoiceRecorded(
                finalChoice.Id, finalChoice.First.Id);

            bool awakenedWithRestorationRoute = published &&
                !boss.IsCampaignSealed &&
                boss.IsInGroup("enemies") &&
                boss.IsInGroup("bosses") &&
                boss.CollisionLayer > 0 &&
                boss.CollisionMask > 0 &&
                quests.HasAllCompletedCampaignDecisions &&
                boss.CampaignRoute == CampaignEndingRoute.Restoration &&
                Math.Abs(boss.CampaignProfile.HealthMultiplier - .94f) < .001f &&
                Math.Abs(boss.CampaignProfile.DamageMultiplier - .88f) < .001f &&
                Math.Abs(boss.MaxHealth - boss.Definition!.Health * .94f) < .01f &&
                readyEvents == 1;

            Check(sealedCorrectly && sealedBossCannotBeDamaged && stillSealedWithoutFifthQuest,
                "rift_sovereign_is_sealed_until_the_fifth_chapter_quest_and_choice_are_both_complete");
            Check(awakenedWithRestorationRoute,
                "recording_the_citadel_choice_removes_the_seal_restores_boss_collision_and_applies_the_five_choice_restoration_profile");

            return sealedCorrectly && sealedBossCannotBeDamaged &&
                awakenedWithRestorationRoute;
        }
        catch (Exception exception)
        {
            GD.PushError("[EOTR][CAMPAIGN_TEST] Final boss seal test failed: " + exception);
            return false;
        }
        finally
        {
            BossCharacter.BossReady -= readyObserver;
            if (boss is not null && GodotObject.IsInstanceValid(boss))
                boss.QueueFree();

            quests.Restore(originalQuests);
            world.Restore(originalWorld);
            await ToSignal(GetTree(), SceneTree.SignalName.ProcessFrame);
        }
    }

    private async Task<bool> TestOriginalRiggedActorScene(
        string resourcePath,
        IReadOnlyList<string> requiredClips)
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

        bool facialPerformanceAccepted = false;
        if (valid)
        {
            Skeleton3D? faceSkeleton = FindDescendants<Skeleton3D>(visual).FirstOrDefault();
            int jawIndex = faceSkeleton?.FindBone("Jaw") ?? -1;
            int browIndex = faceSkeleton?.FindBone("Brow_L") ?? -1;
            if (faceSkeleton is not null && jawIndex >= 0 && browIndex >= 0)
            {
                string[] expressions =
                [
                    "Facial_Anger", "Facial_Surprise", "Facial_Happy",
                    "Facial_Sad", "Facial_Fear", "Facial_Concern"
                ];
                bool allExpressionsSupported = true;
                bool everyBrowPoseResponded = true;
                bool everyEmotionReturnedToRest = true;

                foreach (string expression in expressions)
                {
                    visual.SetTalking(false);
                    visual.ClearFacialExpression();
                    await ToSignal(GetTree(), SceneTree.SignalName.ProcessFrame);
                    Quaternion browRest = faceSkeleton.GetBonePoseRotation(browIndex);
                    bool cueAccepted = visual.SetFacialExpression(expression, 1.25f);
                    allExpressionsSupported &= cueAccepted;
                    await ToSignal(GetTree(), SceneTree.SignalName.ProcessFrame);
                    await ToSignal(GetTree(), SceneTree.SignalName.ProcessFrame);

                    Quaternion browEmoted = faceSkeleton.GetBonePoseRotation(browIndex);
                    bool browMoved = !browEmoted.IsEqualApprox(browRest);
                    everyBrowPoseResponded &= browMoved;
                    visual.ClearFacialExpression();
                    await ToSignal(GetTree(), SceneTree.SignalName.ProcessFrame);
                    Quaternion browReturned = faceSkeleton.GetBonePoseRotation(browIndex);
                    everyEmotionReturnedToRest &= browReturned.IsEqualApprox(browRest);
                }

                // Speech must animate the jaw with no emotion overlay active.
                visual.ClearFacialExpression();
                Quaternion jawRest = faceSkeleton.GetBonePoseRotation(jawIndex);
                visual.SetTalking(true);
                await ToSignal(GetTree(), SceneTree.SignalName.ProcessFrame);
                await ToSignal(GetTree(), SceneTree.SignalName.ProcessFrame);
                Quaternion jawTalking = faceSkeleton.GetBonePoseRotation(jawIndex);
                bool jawMovesWithoutEmotion = !jawTalking.IsEqualApprox(jawRest);
                visual.SetTalking(false);
                await ToSignal(GetTree(), SceneTree.SignalName.ProcessFrame);
                Quaternion jawReturned = faceSkeleton.GetBonePoseRotation(jawIndex);
                bool jawReturnsToRest = jawReturned.IsEqualApprox(jawRest);

                facialPerformanceAccepted = allExpressionsSupported &&
                    everyBrowPoseResponded && everyEmotionReturnedToRest &&
                    jawMovesWithoutEmotion && jawReturnsToRest;
                GD.Print($"[EOTR][ACTOR_FACE_PERFORMANCE] {resourcePath}: " +
                    $"expressions={allExpressionsSupported}/{expressions.Length}; " +
                    $"browResponses={everyBrowPoseResponded}; " +
                    $"emotionRestores={everyEmotionReturnedToRest}; " +
                    $"jawTalkWithoutEmotion={jawMovesWithoutEmotion}; " +
                    $"jawRestored={jawReturnsToRest}.");
            }
        }

        valid &= facialPerformanceAccepted;
        if (!valid)
        {
            GD.PushError($"Original actor runtime acceptance failed: {resourcePath}; " +
                $"loaded={loaded}; meshes={visual.MeshCount}; skins={visual.SkinCount}; " +
                $"clips={visual.AnimationCount}; missing=[{string.Join(", ", requiredClips.Where(name => !visual.HasClip(name)))}].");
        }

        // Track only native instance IDs so the test does not retain managed
        // Node wrappers. Stop animation caches, then let the owning parent
        // destroy the imported FBX hierarchy in one native SceneTree operation.
        var ownedNodes = FindDescendants<Node>(host)
            .Select(node =>
            {
                Node? parent = node.GetParent();
                Node? owner = node.Owner;
                return (
                    Id: node.GetInstanceId(),
                    Type: node.GetType().Name,
                    Name: node.Name.ToString(),
                    ParentId: parent?.GetInstanceId() ?? 0UL,
                    ParentName: parent?.Name.ToString() ?? "<none>",
                    OwnerId: owner?.GetInstanceId() ?? 0UL,
                    OwnerName: owner?.Name.ToString() ?? "<none>",
                    Path: node.IsInsideTree() ? node.GetPath().ToString() : "<outside-tree>");
            })
            .ToArray();

        // The adapter owns one complete imported FBX subtree. Clear the
        // AnimationMixer caches, detach and free that topmost root once, then
        // verify its native ObjectDB IDs are gone before removing the adapter.
        Node3D? importedRoot = visual.GetNodeOrNull<Node3D>("ImportedOriginalRig");
        ulong importedRootId = importedRoot?.GetInstanceId() ?? 0;
        bool importedRigHierarchyInsideTree = importedRoot is not null &&
            FindDescendants<Node>(importedRoot).All(node => node.IsInsideTree());
        bool hasNestedOriginalRigWrapper =
            importedRoot?.GetNodeOrNull<Node3D>("OriginalRiggedVisual") is not null;

        visual.ReleaseOriginalScene(immediate: true);
        bool importedRootReleasedImmediately =
            importedRootId != 0 && !GodotObject.IsInstanceIdValid(importedRootId);

        await ToSignal(GetTree(), SceneTree.SignalName.ProcessFrame);
        await ToSignal(GetTree(), SceneTree.SignalName.PhysicsFrame);
        await ToSignal(GetTree(), SceneTree.SignalName.ProcessFrame);

        host.QueueFree();
        await ToSignal(GetTree(), SceneTree.SignalName.ProcessFrame);
        await ToSignal(GetTree(), SceneTree.SignalName.PhysicsFrame);
        await ToSignal(GetTree(), SceneTree.SignalName.ProcessFrame);

        var survivors = ownedNodes
            .Where(node => GodotObject.IsInstanceIdValid(node.Id))
            .ToArray();
        if (survivors.Length > 0)
        {
            string detail = string.Join(" | ", survivors
                .Select(node =>
                    $"{node.Type}:{node.Name} parent={node.ParentName}#{node.ParentId} " +
                    $"owner={node.OwnerName}#{node.OwnerId} path={node.Path}"));
            GD.PushWarning(
                $"[EOTR][ACTOR_FIXTURE_RELEASE] asset={resourcePath}; " +
                $"captured={ownedNodes.Length}; survivors={survivors.Length}; {detail}");
        }

        return valid &&
            importedRigHierarchyInsideTree &&
            !hasNestedOriginalRigWrapper &&
            importedRootReleasedImmediately &&
            survivors.Length == 0;
    }

    private bool TestGeneratedHeroScene(string resourcePath)
    {
        PackedScene? packed = ResourceLoader.Load<PackedScene>(
            resourcePath, "PackedScene", ResourceLoader.CacheMode.IgnoreDeep);
        if (packed is null)
        {
            GD.PushError("Source-derived hero scene could not be loaded: " + resourcePath);
            return false;
        }

        SceneState state = packed.GetState();
        int nodeCount = state.GetNodeCount();
        string expectedSuffix = resourcePath.Contains("WildheartAscension", StringComparison.Ordinal)
            ? "WildheartAscension"
            : resourcePath.Contains("AstralAscendant", StringComparison.Ordinal)
                ? "AstralAscendant"
                : resourcePath.Contains("RiftSovereign", StringComparison.Ordinal)
                    ? "RiftSovereign"
                    : "RiftAwakening";
        HeroPresentationProfile expected = HeroPresentationProfiles.Get(expectedSuffix);
        Node3D? instance = packed.Instantiate<Node3D>();
        if (instance is null)
        {
            GD.PushError("Source-derived hero scene could not instantiate: " + resourcePath);
            return false;
        }

        try
        {
            int profiledSurfaces = 0;
            int accentMatchedSurfaces = 0;
            int biomeTextureMatchedSurfaces = 0;
            bool allSurfacesMatch = true;
            foreach (MeshInstance3D mesh in FindDescendants<MeshInstance3D>(instance))
            {
                if (mesh.Mesh is null)
                    continue;
                for (int surface = 0; surface < mesh.Mesh.GetSurfaceCount(); surface++)
                {
                    if (mesh.GetSurfaceOverrideMaterial(surface) is not ShaderMaterial material ||
                        material.Shader?.ResourcePath != "res://shaders/eotr_character_pbr_mobile.gdshader")
                        continue;

                    profiledSurfaces++;
                    Color accent = material.GetShaderParameter("form_accent_color").AsColor();
                    double accentStrength = material.GetShaderParameter("form_accent_strength").AsDouble();
                    Texture2D? albedo = material.GetShaderParameter("albedo_texture")
                        .AsGodotObject() as Texture2D;
                    string albedoResourceName = albedo?.ResourceName ?? "";
                    bool biomeTextureMatches = albedoResourceName.Contains(
                        expected.TextureBiome, StringComparison.OrdinalIgnoreCase);
                    bool accentMatches =
                        Math.Abs(accent.R - expected.PrimaryAccent.R) < .002 &&
                        Math.Abs(accent.G - expected.PrimaryAccent.G) < .002 &&
                        Math.Abs(accent.B - expected.PrimaryAccent.B) < .002 &&
                        accentStrength > 0d;
                    accentMatchedSurfaces += accentMatches ? 1 : 0;
                    biomeTextureMatchedSurfaces += biomeTextureMatches ? 1 : 0;
                    allSurfacesMatch &= accentMatches && biomeTextureMatches;
                }
            }

            // Import metadata is useful diagnostics, but the actual shader uniform
            // and texture resource are the acceptance source of truth. Godot's
            // imported PackedScene may legitimately omit transient Resource metadata.
            bool rootFormMatches = !instance.HasMeta("eotr_hero_form_id") ||
                instance.GetMeta("eotr_hero_form_id").AsString() == expected.FormId;
            bool rootBiomeMatches = !instance.HasMeta("eotr_hero_pbr_biome") ||
                instance.GetMeta("eotr_hero_pbr_biome").AsString() == expected.TextureBiome;
            bool rootCountMatches = !instance.HasMeta("eotr_hero_material_surface_count") ||
                instance.GetMeta("eotr_hero_material_surface_count").AsInt32() == profiledSurfaces;
            bool heroSceneNotCached = !ResourceLoader.HasCached(resourcePath);
            GD.Print($"[EOTR][DERIVED_HERO] {expected.FormId}: packedNodes={nodeCount}, " +
                $"PBRProfiledSurfaces={profiledSurfaces}, accentMatched={accentMatchedSurfaces}, " +
                $"biomeTextureMatched={biomeTextureMatchedSurfaces}, biome={expected.TextureBiome}, " +
                $"accent={expected.PrimaryAccent.ToHtml()}, deepCacheDisabled={heroSceneNotCached}.");

            return nodeCount >= 2 && profiledSurfaces > 0 &&
                accentMatchedSurfaces == profiledSurfaces &&
                biomeTextureMatchedSurfaces == profiledSurfaces &&
                allSurfacesMatch && rootFormMatches && rootBiomeMatches && rootCountMatches &&
                heroSceneNotCached;
        }
        finally
        {
            if (GodotObject.IsInstanceValid(instance) && instance.GetParent() is null)
                instance.Free();
        }
    }

    private async Task<bool> TestGeneratedRegionArt(
        string path, string regionId, bool streamedLod0Expected = true)
    {
        PackedScene? packed = LoadUncachedTestScene(path);
        if (packed is null || !packed.CanInstantiate())
        {
            GD.PushError("Source-derived AAA region art scene was not generated: " + path);
            return false;
        }

        // Near-field LOD0 is deliberately split into 16 streamed PackedScenes per
        // expanded region. The resident region root must therefore contain only
        // HLOD1/HLOD2 plus the authored terrain collision, not the old monolithic LOD0.
        SceneState state = packed.GetState();
        int geometryCount = 0;
        int staticBodyCount = 0;
        int collisionShapeCount = 0;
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

        bool hasSpatialLod0 = World.RegionSceneCatalog.HasSpatialChunks(regionId);
        Node? runtimeInstance = packed.Instantiate();
        bool collisionBodiesIndependentOfHiddenMeshes = false;
        bool runtimeHierarchyReleased = false;
        int validatedLeaves = 0;
        if (runtimeInstance is not null)
        {
            try
            {
                validatedLeaves = runtimeInstance is Node3D spatial
                    ? WorldBuilder.ValidateImportedArtHierarchy(spatial)
                    : 0;
                await AttachImportedFixtureForPhysics(runtimeInstance);
                collisionBodiesIndependentOfHiddenMeshes =
                    FindDescendants<StaticBody3D>(runtimeInstance).All(body =>
                    {
                        Node? ancestor = body.GetParent();
                        while (ancestor is not null && ancestor != runtimeInstance)
                        {
                            if (ancestor is MeshInstance3D)
                                return false;
                            ancestor = ancestor.GetParent();
                        }
                        return true;
                    });
            }
            finally
            {
                runtimeHierarchyReleased = await ReleaseAttachedImportedFixture(runtimeInstance) &&
                    validatedLeaves >= 3;
            }
        }

        bool lod0Accepted = streamedLod0Expected
            ? !lod0 && hasSpatialLod0
            : lod0 && !hasSpatialLod0;
        GD.Print($"[EOTR][DERIVED_REGION] {regionId}: nodes={state.GetNodeCount()}, " +
            $"geometry={geometryCount}, staticBodies={staticBodyCount}, " +
            $"collisionShapes={collisionShapeCount}, collisionBodiesIndependent={collisionBodiesIndependentOfHiddenMeshes}, " +
            $"residentLod0={lod0}, " +
            $"residentLod1={lod1}, residentLod2={lod2}, streamedLod0={hasSpatialLod0}");

        int minimumResidentGeometry = streamedLod0Expected ? 2 : 3;
        return geometryCount >= minimumResidentGeometry &&
            staticBodyCount > 0 && collisionShapeCount > 0 &&
            collisionBodiesIndependentOfHiddenMeshes && runtimeHierarchyReleased &&
            lod0Accepted && lod1 && lod2;
    }

    private static void ReleaseAnimationCaches(Node root)
    {
        var actorAnimationPlayerIds = new HashSet<ulong>();
        foreach (Actors.OriginalActorVisual visual in
            FindDescendants<Actors.OriginalActorVisual>(root).ToArray())
        {
            if (!GodotObject.IsInstanceValid(visual))
                continue;

            visual.ReleaseAnimationTargets();
            if (visual.AnimationPlayer is AnimationPlayer player &&
                GodotObject.IsInstanceValid(player))
                actorAnimationPlayerIds.Add(player.GetInstanceId());
        }

        foreach (AnimationPlayer player in FindDescendants<AnimationPlayer>(root).ToArray())
        {
            if (!GodotObject.IsInstanceValid(player) ||
                actorAnimationPlayerIds.Contains(player.GetInstanceId()))
                continue;

            player.Stop();
            player.ClearQueue();
            player.ClearCaches();
        }
    }

    private Node3D? _importedFixtureHost;

    private async Task AttachImportedFixtureForPhysics(Node root)
    {
        if (_importedFixtureHost is not null && GodotObject.IsInstanceValid(_importedFixtureHost))
            throw new InvalidOperationException("Only one imported fixture can be active at a time.");

        var host = new Node3D { Name = "ImportedFixturePhysicsHost" };
        _importedFixtureHost = host;
        AddChild(host);
        host.AddChild(root);
        // Let imported StaticBody3D/CollisionShape3D nodes enter the real SceneTree
        // and register with Jolt before the fixture is released.
        await ToSignal(GetTree(), SceneTree.SignalName.ProcessFrame);
        await ToSignal(GetTree(), SceneTree.SignalName.PhysicsFrame);
    }

    private async Task<bool> ReleaseAttachedImportedFixture(Node root)
    {
        Node3D? host = _importedFixtureHost;
        _importedFixtureHost = null;
        if (host is null || !GodotObject.IsInstanceValid(host))
            return false;

        ulong[] fixtureIds = FindDescendants<Node>(root)
            .Select(node => node.GetInstanceId())
            .ToArray();
        bool released = root is Node3D spatial
            ? WorldBuilder.ReleaseImportedArtHierarchy(spatial, host)
            : ReleaseNonSpatialFixture(root, host);

        await ToSignal(GetTree(), SceneTree.SignalName.ProcessFrame);
        await ToSignal(GetTree(), SceneTree.SignalName.PhysicsFrame);
        await ToSignal(GetTree(), SceneTree.SignalName.ProcessFrame);

        int remaining = fixtureIds.Count(GodotObject.IsInstanceIdValid);
        bool hostValid = GodotObject.IsInstanceValid(host);
        if (hostValid && host.IsInsideTree())
            host.Free();
        await ToSignal(GetTree(), SceneTree.SignalName.ProcessFrame);

        GD.Print($"[EOTR][IMPORTED_FIXTURE_RELEASE] nodes={fixtureIds.Length}; " +
            $"remaining={remaining}; released={released}; hostReleased={!GodotObject.IsInstanceValid(host)}.");
        return released && remaining == 0 && !GodotObject.IsInstanceValid(host);
    }

    private static bool ReleaseNonSpatialFixture(Node root, Node expectedParent)
    {
        if (!GodotObject.IsInstanceValid(root) || root.GetParent() != expectedParent)
            return false;
        expectedParent.RemoveChild(root);
        root.Free();
        return true;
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

    private async Task<bool> TestDelayedPoolReleaseDoesNotReturnReusedLease()
    {
        var template = new Node3D { Name = "DelayedPoolLeaseTest" };
        var packed = new PackedScene();
        Error packResult = packed.Pack(template);
        template.Free();
        if (packResult != Error.Ok)
            return false;

        var parent = new Node3D { Name = "DelayedPoolLeaseParent" };
        AddChild(parent);
        RuntimeObjectPool pool = RuntimeObjectPool.Instance;
        Node3D? first = pool.Rent<Node3D>("tests/old-lease-safe", packed, parent);
        if (first is null)
        {
            parent.QueueFree();
            return false;
        }

        ulong originalId = first.GetInstanceId();
        int originalLease = pool.GetLeaseId(first);
        Task<bool> staleRelease = pool.ReturnAfterAsync(first, .08);
        bool released = pool.Return(first);
        Node3D? reused = pool.Rent<Node3D>("tests/old-lease-safe", packed, parent);
        if (reused is null)
        {
            parent.QueueFree();
            return false;
        }

        int newLease = pool.GetLeaseId(reused);
        bool sameInstanceAndNewLease =
            reused.GetInstanceId() == originalId &&
            newLease > 0 && newLease != originalLease;

        bool staleReleaseResult = await staleRelease;
        bool currentLeaseStillActive =
            GodotObject.IsInstanceValid(reused) &&
            pool.GetLeaseId(reused) == newLease &&
            reused.GetParent() == parent &&
            pool.ActiveCount > 0;

        pool.Return(reused);
        parent.QueueFree();
        return released && sameInstanceAndNewLease &&
            !staleReleaseResult && currentLeaseStillActive;
    }

    private bool TestUnityCombatHitWindowPort()
    {
        Vector3 origin = Vector3.Zero;
        Vector3 forward = Vector3.Forward;
        bool targetStartsOutside = !CombatController.IsWithinAttackWindow(
            new Vector3(0f, 0f, -4f), origin, forward,
            attackRange: 2f, attackRadius: .65f,
            radialPulse: false, wideGreatswordSweep: false, spearThrust: false);
        bool targetCanEnterDuringActiveWindow = CombatController.IsWithinAttackWindow(
            new Vector3(0f, 0f, -1f), origin, forward,
            attackRange: 2f, attackRadius: .65f,
            radialPulse: false, wideGreatswordSweep: false, spearThrust: false);
        bool rearTargetIsRejected = !CombatController.IsWithinAttackWindow(
            new Vector3(0f, 0f, 1f), origin, forward,
            attackRange: 2f, attackRadius: .65f,
            radialPulse: false, wideGreatswordSweep: false, spearThrust: false);
        bool radialPulseUsesItsOwnRadius = CombatController.IsWithinAttackWindow(
            new Vector3(1f, 0f, 0f), origin, forward,
            attackRange: .1f, attackRadius: 1.5f,
            radialPulse: true, wideGreatswordSweep: false, spearThrust: false);

        var firstWindow = new HashSet<ulong>();
        bool firstColliderHits = CombatController.TryRegisterHitTarget(firstWindow, 42);
        bool secondColliderForSameActorRejected =
            !CombatController.TryRegisterHitTarget(firstWindow, 42);
        bool aSecondActorMayBeHit = CombatController.TryRegisterHitTarget(firstWindow, 43);
        firstWindow.Clear();
        bool nextSwingMayHitSameActor = CombatController.TryRegisterHitTarget(firstWindow, 42);
        bool invalidInstanceRejected = !CombatController.TryRegisterHitTarget(firstWindow, 0);

        return targetStartsOutside && targetCanEnterDuringActiveWindow &&
            rearTargetIsRejected && radialPulseUsesItsOwnRadius &&
            firstColliderHits && secondColliderForSameActorRejected &&
            aSecondActorMayBeHit && nextSwingMayHitSameActor && invalidInstanceRejected;
    }

    private bool TestUnityTransformationVisualSetPort()
    {
        var root = new Node3D { Name = "TransformationVisualSetPortTest" };
        AddChild(root);

        var body = new MeshInstance3D { Name = "BodyMesh" };
        var head = new MeshInstance3D { Name = "Head" };
        root.AddChild(body);
        root.AddChild(head);

        var baseHero = new Node3D { Name = "ImportedForm_RiftAwakening" };
        bool baseActivated = Actors.PlayerCharacter.CommitExclusiveImportedForm(root, baseHero);
        bool placeholdersHidden = !body.Visible && !head.Visible;
        bool baseRigIsExclusive = baseActivated &&
            baseHero.Visible &&
            Actors.PlayerCharacter.CountVisibleImportedForms(root) == 1;

        var wildheart = new Node3D { Name = "ImportedForm_WildheartAscension" };
        bool wildheartActivated = Actors.PlayerCharacter.CommitExclusiveImportedForm(root, wildheart);
        bool oldRigHidden = !baseHero.Visible;
        bool selectedRigExclusive = wildheartActivated && wildheart.Visible &&
            Actors.PlayerCharacter.CountVisibleImportedForms(root) == 1;

        bool missingFormLeavesCurrentRig =
            !Actors.PlayerCharacter.CommitExclusiveImportedForm(root, null) &&
            wildheart.Visible &&
            Actors.PlayerCharacter.CountVisibleImportedForms(root) == 1;

        bool alreadyParentedModelRejected =
            !Actors.PlayerCharacter.CommitExclusiveImportedForm(root, wildheart) &&
            wildheart.Visible;

        root.QueueFree();
        return baseRigIsExclusive && placeholdersHidden &&
            oldRigHidden && selectedRigExclusive &&
            missingFormLeavesCurrentRig && alreadyParentedModelRejected;
    }

    private bool TestTransformationSaveIdentityAndInvalidValues()
    {
        GameState state = GameState.Instance;
        PlayerSnapshot original = state.Capture();
        int notifications = 0;
        void OnFormUnlocked(string _) => notifications++;

        try
        {
            state.FormUnlocked += OnFormUnlocked;

            PlayerSnapshot reordered = state.Capture();
            reordered.UnlockedForms =
            [
                "rift_sovereign",
                "wildheart_ascension",
                "astral_ascendant"
            ];
            state.Restore(reordered);
            bool identitySurvivesOrderIndependentRestore = state.UnlockedForms.SetEquals(
                ["rift_sovereign", "wildheart_ascension", "astral_ascendant", "rift_awakening"]);

            PlayerSnapshot corrupt = state.Capture();
            corrupt.UnlockedForms =
            [
                "form.invalid",
                "99",
                "rift_awakening"
            ];
            state.Restore(corrupt);
            bool invalidSavedFormsIgnored =
                state.UnlockedForms.SetEquals(["rift_awakening"]);
            PlayerSnapshot noBaseForm = state.Capture();
            noBaseForm.UnlockedForms = ["astral_ascendant"];
            state.Restore(noBaseForm);
            bool missingBaseFormIsReconciled =
                state.UnlockedForms.SetEquals(["rift_awakening", "astral_ascendant"]);
            bool invalidFormUnlockRejected = !state.UnlockForm("form.invalid");
            bool restoreEmitsNoMilestoneNotification = notifications == 0;

            PlayerSnapshot roundTrip = state.Capture();
            state.Restore(roundTrip);
            bool introductoryFormAlwaysUnlocked =
                state.UnlockedForms.Contains("rift_awakening");

            return identitySurvivesOrderIndependentRestore &&
                invalidSavedFormsIgnored && missingBaseFormIsReconciled &&
                invalidFormUnlockRejected && restoreEmitsNoMilestoneNotification &&
                introductoryFormAlwaysUnlocked;
        }
        finally
        {
            state.FormUnlocked -= OnFormUnlocked;
            state.Restore(original);
        }
    }

    private bool TestTransformationMilestoneUnlockParity()
    {
        GameState state = GameState.Instance;
        WorldService world = WorldService.Instance;
        QuestSnapshot questSnapshot = QuestService.Instance.Capture();
        PlayerSnapshot playerSnapshot = state.Capture();
        WorldSnapshot worldSnapshot = world.Capture();

        int unlockedNotifications = 0;
        string lastUnlockedForm = "";
        void OnFormUnlocked(string formId)
        {
            unlockedNotifications++;
            lastUnlockedForm = formId;
        }

        try
        {
            state.UnlockedForms = new HashSet<string>(StringComparer.Ordinal)
            {
                "rift_awakening"
            };
            world.Restore(new WorldSnapshot
            {
                DiscoveredRegions = ["verdant_reach"],
                CompletedBosses = [],
                WorldTimeHours = 9
            });
            state.FormUnlocked += OnFormUnlocked;

            bool guardianRecorded = world.MarkBossDefeated("boss.verdant_guardian");
            bool guardianDuplicateRejected = !world.MarkBossDefeated("boss.verdant_guardian");
            bool onlyWildheartUnlocked =
                state.UnlockedForms.SetEquals(["rift_awakening", "wildheart_ascension"]);
            bool oneUnlockNotification = unlockedNotifications == 1 &&
                lastUnlockedForm == "wildheart_ascension";

            state.UnlockedForms = new HashSet<string>(StringComparer.Ordinal)
            {
                "rift_awakening"
            };
            world.Restore(new WorldSnapshot
            {
                DiscoveredRegions = ["verdant_reach"],
                CompletedBosses = ["boss.frost_warden"],
                WorldTimeHours = 9
            });
            bool modernSaveReconcilesBossMilestone =
                state.UnlockedForms.SetEquals(["rift_awakening", "astral_ascendant"]);
            bool modernRestoreEmitsNoUnlockNotification = unlockedNotifications == 1;

            state.UnlockedForms = new HashSet<string>(StringComparer.Ordinal)
            {
                "rift_awakening"
            };
            world.RestoreLegacy(["VerdantReach"], [], ["boss.mire_oracle"]);
            bool unityLegacySaveReconcilesBossMilestone =
                state.UnlockedForms.SetEquals(["rift_awakening", "rift_sovereign"]);
            bool legacyRestoreEmitsNoUnlockNotification = unlockedNotifications == 1;

            return guardianRecorded && guardianDuplicateRejected &&
                onlyWildheartUnlocked && oneUnlockNotification &&
                modernSaveReconcilesBossMilestone && modernRestoreEmitsNoUnlockNotification &&
                unityLegacySaveReconcilesBossMilestone && legacyRestoreEmitsNoUnlockNotification;
        }
        finally
        {
            state.FormUnlocked -= OnFormUnlocked;
            world.Restore(worldSnapshot);
            state.Restore(playerSnapshot);
            QuestService.Instance.Restore(questSnapshot);
        }
    }

    private bool TestQuestProgressSaturatesAndClaimsRewardOnce()
    {
        QuestService quests = QuestService.Instance;
        GameState state = GameState.Instance;
        InventoryService inventory = InventoryService.Instance;
        QuestSnapshot questSnapshot = quests.Capture();
        PlayerSnapshot playerSnapshot = state.Capture();
        InventorySnapshot inventorySnapshot = inventory.Capture();
        ProgressionSnapshot progressionSnapshot = ProgressionService.Instance.Capture();

        try
        {
            const string questId = "quest.rift_hunt";
            const string objectiveId = "rift_hunt.defeat_stalkers";
            // The legacy Unity save can contain the same quest under a short alias
            // and its canonical ID. The first valid record must win, not throw.
            quests.Restore(new QuestSnapshot
            {
                ActiveQuests = new(StringComparer.Ordinal)
                {
                    ["rift_hunt"] = new QuestProgress
                    {
                        ObjectiveProgress = new(StringComparer.Ordinal) { [objectiveId] = 0 }
                    },
                    [questId] = new QuestProgress
                    {
                        ObjectiveProgress = new(StringComparer.Ordinal) { [objectiveId] = 1 }
                    }
                },
                CompletedQuests = [],
                SignalHistory = new()
            });

            bool duplicateRecordsSafelyDeduplicated =
                quests.ActiveQuests.Count == 1 && quests.ActiveQuests.ContainsKey(questId);

            int currencyBefore = state.Currency;
            long experienceBefore = state.Experience;
            int changed = quests.AddProgressBySignal("combat.enemy_defeated", int.MaxValue);
            QuestDefinition definition = GameCatalog.Quests[questId];
            bool saturated = quests.SignalHistory.GetValueOrDefault("combat.enemy_defeated") == 100_000 &&
                quests.CompletedQuests.Contains(questId) &&
                !quests.ActiveQuests.ContainsKey(questId);

            bool rewardAutomaticallyGrantedOnce =
                state.Currency == currencyBefore + definition.CurrencyReward &&
                state.Experience == experienceBefore + definition.ExperienceReward;
            bool duplicateClaimRejected = !quests.ClaimReward(questId);
            bool furtherProgressRejected = quests.AddProgressBySignal(
                "combat.enemy_defeated", int.MaxValue) == 0;

            return duplicateRecordsSafelyDeduplicated && changed == 1 &&
                saturated && rewardAutomaticallyGrantedOnce &&
                duplicateClaimRejected && furtherProgressRejected;
        }
        finally
        {
            quests.Restore(questSnapshot);
            inventory.Restore(inventorySnapshot);
            ProgressionService.Instance.Restore(progressionSnapshot);
            state.Restore(playerSnapshot);
        }
    }

    private bool TestPooledEnergyProjectileReuse()
    {
        var parent = new Node3D { Name = "PooledEnergyProjectileParityTest" };
        AddChild(parent);

        // Keep this lifecycle-only fixture outside the authored gameplay world.
        // A real ground/enemy overlap would legitimately despawn the projectile
        // before the test can inspect its first rented lease.
        Vector3 isolatedOrigin = new(10000f, 10000f, 10000f);
        Actors.EnergyProjectile.Spawn(
            parent, isolatedOrigin, Vector3.Forward,
            10f, 12f, .22f, range: 20f, lifetime: 2f,
            impactStyle: "spear", impactFormId: "astral_ascendant");
        Actors.EnergyProjectile? first = parent.GetChildren()
            .OfType<Actors.EnergyProjectile>().SingleOrDefault();
        if (first is null)
        {
            parent.QueueFree();
            return false;
        }

        RuntimeObjectPool pool = RuntimeObjectPool.Instance;
        ulong firstId = first.GetInstanceId();
        int firstLease = pool.GetLeaseId(first);
        StandardMaterial3D? firstProjectileMaterial =
            (first.GetChild(0) as MeshInstance3D)?.MaterialOverride as StandardMaterial3D;
        Color firstExpectedColor = EnergyProjectile.ResolveProjectileColor(
            "spear", "astral_ascendant");
        bool firstPaletteApplied = firstProjectileMaterial is not null &&
            firstProjectileMaterial.AlbedoColor.IsEqualApprox(firstExpectedColor);
        bool originalSceneReady = first.GetChildCount() == 2 &&
            first.Monitoring && first.Monitorable &&
            first.CollisionMask != 0 &&
            first.IsInGroup("projectiles");
        int availableBeforeReturn = pool.AvailableCount;
        bool returned = pool.Return(first);
        int availableAfterReturn = pool.AvailableCount;

        Actors.EnergyProjectile.Spawn(
            parent, isolatedOrigin + Vector3.Right * 2f, Vector3.Back,
            17f, 15f, .28f, range: 25f, pierceCount: 1,
            lifetime: 3f, knockback: 2f,
            impactStyle: "greatsword", impactFormId: "wildheart_ascension");
        Actors.EnergyProjectile[] rentedChildren = parent.GetChildren()
            .OfType<Actors.EnergyProjectile>().ToArray();
        Actors.EnergyProjectile? reused = rentedChildren.Length == 1
            ? rentedChildren[0]
            : null;
        int availableAfterRent = pool.AvailableCount;
        int reusedLease = pool.GetLeaseId(reused);

        // The pool uses FIFO queues and may already contain older projectile leases
        // from preceding combat tests. The next Spawn must consume one retained
        // instance, but it need not be the exact object returned by this fixture.
        bool poolQueueConsumed = returned &&
            availableAfterReturn == availableBeforeReturn + 1 &&
            availableAfterRent == availableAfterReturn - 1 &&
            reused is not null && reusedLease > 0;
        StandardMaterial3D? reusedProjectileMaterial =
            (reused?.GetChild(0) as MeshInstance3D)?.MaterialOverride as StandardMaterial3D;
        Color reusedExpectedColor = EnergyProjectile.ResolveProjectileColor(
            "greatsword", "wildheart_ascension");
        bool reusedPaletteReassigned = reusedProjectileMaterial is not null &&
            reusedProjectileMaterial.AlbedoColor.IsEqualApprox(reusedExpectedColor) &&
            !reusedProjectileMaterial.AlbedoColor.IsEqualApprox(firstExpectedColor);
        bool componentAndActivationRestored = reused is not null &&
            reused.GetChildCount() == 2 &&
            reused.Monitoring && reused.Monitorable &&
            reused.CollisionMask != 0 &&
            reused.IsInGroup("projectiles");

        GD.Print($"[EOTR][PROJECTILE_POOL_TEST] first={firstId}; firstLease={firstLease}; " +
            $"rented={(reused is null ? 0UL : reused.GetInstanceId())}; lease={reusedLease}; " +
            $"children={rentedChildren.Length}; available={availableBeforeReturn}->" +
            $"{availableAfterReturn}->{availableAfterRent}; active={pool.ActiveCount}; " +
            $"retained={pool.RetainedCount}; returned={returned}; " +
            $"queueConsumed={poolQueueConsumed}; activationRestored={componentAndActivationRestored}; " +
            $"firstPalette={firstPaletteApplied}; reusedPalette={reusedPaletteReassigned}.");

        foreach (Actors.EnergyProjectile projectile in parent.GetChildren()
            .OfType<Actors.EnergyProjectile>().ToArray())
            pool.Return(projectile);
        parent.QueueFree();

        return originalSceneReady && poolQueueConsumed &&
            componentAndActivationRestored && firstPaletteApplied &&
            reusedPaletteReassigned;
    }

    private async Task<bool> TestNavigationMeshBakingAndPathfinding()
    {
        var navigationMesh = new NavigationMesh
        {
            // Recast values are exact multiples of their voxel dimensions;
            // avoiding silent ceil/floor quantization keeps the test deterministic.
            AgentRadius = .5f,
            AgentHeight = 2.0f,
            AgentMaxClimb = .25f,
            AgentMaxSlope = 45f,
            CellSize = .5f,
            CellHeight = .25f,
            RegionMinSize = 1f,
            RegionMergeSize = 8f,
            GeometryCollisionMask = 1
        };
        navigationMesh.Set("geometry_parsed_geometry_type", 1);
        navigationMesh.Set("geometry_source_geometry_mode", 0);

        var region = new NavigationRegion3D
        {
            Name = "NavigationBakeAcceptanceRegion",
            NavigationMesh = navigationMesh,
            NavigationLayers = 1,
            Enabled = true
        };
        var floor = new StaticBody3D
        {
            Name = "NavigationBakeAcceptanceFloor",
            CollisionLayer = 1,
            CollisionMask = 1,
            Position = new Vector3(0f, -.25f, 0f)
        };
        floor.AddChild(new CollisionShape3D
        {
            Name = "NavigationBakeAcceptanceFloorShape",
            Shape = new BoxShape3D { Size = new Vector3(24f, .5f, 24f) }
        });
        region.AddChild(floor);
        AddChild(region);
        Rid expectedWorldMap = region.GetWorld3D().NavigationMap;
        uint mapIterationBeforeBake = NavigationServer3D.MapGetIterationId(expectedWorldMap);
        NavigationServer3D.MapSetCellSize(expectedWorldMap, navigationMesh.CellSize);
        NavigationServer3D.MapSetCellHeight(expectedWorldMap, navigationMesh.CellHeight);
        NavigationServer3D.MapSetActive(expectedWorldMap, true);
        region.SetNavigationMap(expectedWorldMap);
        NavigationServer3D.RegionSetNavigationLayers(region.GetRid(), 1);
        NavigationServer3D.RegionSetEnabled(region.GetRid(), true);
        uint regionIterationBeforeBake =
            NavigationServer3D.RegionGetIterationId(region.GetRid());

        try
        {
            region.BakeNavigationMesh(onThread: false);
            bool bakedPolygonsExist = navigationMesh.GetPolygonCount() > 0;
            if (!bakedPolygonsExist)
                return false;

            // Wait for a new post-bake server update and prove the merged map
            // can resolve a sample point from this region back to its owner RID.
            Rid synchronizedMap = region.GetNavigationMap();
            bool regionRegistered = false;
            bool serverSynchronized = false;
            bool mapOwnsRegionSample = false;
            Vector3 regionSample = Vector3.Zero;
            Vector3 mapSample = Vector3.Zero;
            Rid mapSampleOwner = default;
            uint mapIteration = 0;
            uint regionIteration = 0;
            int mapRegionCount = 0;
            Vector3 requestedStart = new(-6f, .2f, 0f);
            Vector3 requestedEnd = new(6f, .2f, 0f);
            Vector3 mapStart = Vector3.Zero;
            Vector3 mapEnd = Vector3.Zero;
            Vector3 regionStart = Vector3.Zero;
            Vector3 regionEnd = Vector3.Zero;
            Vector3 randomPoint = Vector3.Zero;
            Vector3 regionRandomPoint = Vector3.Zero;
            Rid closestStartOwnerPoint = default;
            Vector3 mapUp = Vector3.Up;
            bool mapActive = false;
            bool regionEnabled = false;
            uint regionLayers = 0;
            float mapCellSize = 0f;
            float mapCellHeight = 0f;
            Vector3[] path = [];

            for (int frame = 0; frame < 120; frame++)
            {
                await ToSignal(GetTree(), SceneTree.SignalName.PhysicsFrame);
                synchronizedMap = region.GetNavigationMap();
                mapIteration = NavigationServer3D.MapGetIterationId(synchronizedMap);
                regionIteration = NavigationServer3D.RegionGetIterationId(region.GetRid());
                serverSynchronized =
                    mapIteration > mapIterationBeforeBake &&
                    regionIteration > regionIterationBeforeBake;

                // The NavigationServer reports errors when geometry queries run
                // before its first synchronization. Never ask for regions, points,
                // or a path until both map and region have advanced beyond baselines.
                if (!serverSynchronized)
                    continue;

                Rid[] registeredRegions =
                    NavigationServer3D.MapGetRegions(synchronizedMap).ToArray();
                mapRegionCount = registeredRegions.Length;
                regionRegistered = registeredRegions.Contains(region.GetRid());
                if (!regionRegistered)
                    continue;

                regionSample = NavigationServer3D.RegionGetRandomPoint(
                    region.GetRid(), 1, uniformly: false);
                mapSample = NavigationServer3D.MapGetClosestPoint(
                    synchronizedMap, regionSample);
                mapSampleOwner = NavigationServer3D.MapGetClosestPointOwner(
                    synchronizedMap, regionSample);
                mapOwnsRegionSample =
                    regionSample.LengthSquared() > .001f &&
                    mapSampleOwner == region.GetRid() &&
                    mapSample.DistanceTo(regionSample) <= .75f;
                if (!mapOwnsRegionSample)
                    continue;

                mapStart = NavigationServer3D.MapGetClosestPoint(
                    synchronizedMap, requestedStart);
                mapEnd = NavigationServer3D.MapGetClosestPoint(
                    synchronizedMap, requestedEnd);
                regionStart = NavigationServer3D.RegionGetClosestPoint(
                    region.GetRid(), requestedStart);
                regionEnd = NavigationServer3D.RegionGetClosestPoint(
                    region.GetRid(), requestedEnd);
                randomPoint = NavigationServer3D.MapGetRandomPoint(
                    synchronizedMap, 1, uniformly: true);
                regionRandomPoint = NavigationServer3D.RegionGetRandomPoint(
                    region.GetRid(), 1, uniformly: true);
                closestStartOwnerPoint = NavigationServer3D.MapGetClosestPointOwner(
                    synchronizedMap, requestedStart);
                mapUp = NavigationServer3D.MapGetUp(synchronizedMap);
                mapActive = NavigationServer3D.MapIsActive(synchronizedMap);
                regionEnabled = NavigationServer3D.RegionGetEnabled(region.GetRid());
                regionLayers = NavigationServer3D.RegionGetNavigationLayers(region.GetRid());
                mapCellSize = NavigationServer3D.MapGetCellSize(synchronizedMap);
                mapCellHeight = NavigationServer3D.MapGetCellHeight(synchronizedMap);
                path = NavigationServer3D.MapGetPath(
                    synchronizedMap,
                    mapStart,
                    mapEnd,
                    optimize: true,
                    navigationLayers: 1);
                break;
            }

            var navigationAgentHost = new Node3D
            {
                Name = "NavigationAgentAcceptanceHost",
                Position = mapStart
            };
            AddChild(navigationAgentHost);
            var navigationAgent = new NavigationAgent3D
            {
                Name = "NavigationAgentAcceptance",
                NavigationLayers = 1,
                PathDesiredDistance = .3f,
                TargetDesiredDistance = .4f,
                PathMaxDistance = 1.2f,
                AvoidanceEnabled = false
            };
            navigationAgentHost.AddChild(navigationAgent);
            navigationAgent.SetNavigationMap(synchronizedMap);
            navigationAgent.TargetPosition = mapEnd;
            Vector3[] agentPath = [];
            Vector3 agentNextPosition = Vector3.Zero;
            for (int frame = 0; frame < 8; frame++)
            {
                await ToSignal(GetTree(), SceneTree.SignalName.PhysicsFrame);
                // NavigationAgent3D computes/advances its path only when this
                // method is called from the physics cadence after target setup.
                agentNextPosition = navigationAgent.GetNextPathPosition();
                agentPath = navigationAgent.GetCurrentNavigationPath();
                if (agentPath.Length >= 2)
                    break;
            }
            bool navigationAgentPathValid = agentPath.Length >= 2 &&
                agentPath[0].DistanceTo(agentPath[^1]) >= 8f &&
                agentNextPosition.DistanceTo(mapStart) > .05f;
            navigationAgentHost.QueueFree();
            await ToSignal(GetTree(), SceneTree.SignalName.ProcessFrame);

            GD.Print(
                $"[EOTR][NAV_TEST] polygons={navigationMesh.GetPolygonCount()}, " +
                $"mapIteration={mapIteration}/{mapIterationBeforeBake}, " +
                $"regionIteration={regionIteration}/{regionIterationBeforeBake}, " +
                $"serverSynchronized={serverSynchronized}, mapOwnsRegionSample={mapOwnsRegionSample}, " +
                $"sampleOwnerMatches={mapSampleOwner == region.GetRid()}, sample={regionSample}, mapSample={mapSample}, " +
                $"regionRegistered={regionRegistered}, mapRegionCount={mapRegionCount}, " +
                $"worldMapMatches={synchronizedMap == expectedWorldMap}, " +
                $"mapActive={mapActive}, regionEnabled={regionEnabled}, regionLayers={regionLayers}, " +
                $"mapCellSize={mapCellSize:F2}, mapCellHeight={mapCellHeight:F2}, " +
                $"mapStart={mapStart}, mapEnd={mapEnd}, regionStart={regionStart}, " +
                $"regionEnd={regionEnd}, regionRandom={regionRandomPoint}, " +
                $"closestOwner={closestStartOwnerPoint}, mapUp={mapUp}, randomPoint={randomPoint}, " +
                $"pathPoints={path.Length}, " +
                $"agentPathPoints={agentPath.Length}, agentNext={agentNextPosition}, " +
                $"agentPathValid={navigationAgentPathValid}, " +
                $"pathDistance={(path.Length >= 2 ? path[0].DistanceTo(path[^1]) : 0f):F2}.");

            return regionRegistered &&
                serverSynchronized &&
                mapOwnsRegionSample &&
                mapStart.DistanceTo(requestedStart) < 1f &&
                mapEnd.DistanceTo(requestedEnd) < 1f &&
                path.Length >= 2 &&
                path[0].DistanceTo(path[^1]) >= 8f &&
                navigationAgentPathValid;
        }
        finally
        {
            if (GodotObject.IsInstanceValid(region) && region.IsInsideTree())
            {
                // Unregister the baked navigation surface and remove the
                // test floor from Jolt before the owning region exits.
                region.Enabled = false;
                region.NavigationMesh = null;
                foreach (CollisionShape3D shape in FindDescendants<CollisionShape3D>(region))
                    shape.Disabled = true;
                foreach (StaticBody3D body in FindDescendants<StaticBody3D>(region))
                {
                    body.CollisionLayer = 0;
                    body.CollisionMask = 0;
                }
                region.QueueFree();
                await ToSignal(GetTree(), SceneTree.SignalName.ProcessFrame);
                await ToSignal(GetTree(), SceneTree.SignalName.PhysicsFrame);
                await ToSignal(GetTree(), SceneTree.SignalName.ProcessFrame);
            }
        }
    }

    private async Task<bool> TestFiveAuthoredRegionNavigationBakes()
    {
        int acceptedRegions = 0;
        foreach (RegionDefinition region in GameCatalog.Regions)
        {
            if (!RegionSceneCatalog.TryGetArtScenePath(region.Id, out string artScenePath) ||
                !ResourceLoader.Exists(artScenePath, "PackedScene"))
            {
                GD.PushError($"[EOTR][NAV_REGION_TEST] Missing authored art scene for '{region.Id}'.");
                return false;
            }

            PackedScene? packed = LoadUncachedTestScene(artScenePath);
            Node? instance = packed?.Instantiate();
            if (instance is not Node3D artRoot)
            {
                instance?.Free();
                GD.PushError($"[EOTR][NAV_REGION_TEST] Art scene for '{region.Id}' did not instantiate as Node3D.");
                return false;
            }

            ulong artRootInstanceId = artRoot.GetInstanceId();
            int validatedLeaves = WorldBuilder.ValidateImportedArtHierarchy(artRoot);
            var host = new Node3D
            {
                Name = "NavigationRegionAcceptance_" + region.Id
            };
            AddChild(host);
            host.AddChild(artRoot);

            var builder = new RegionalNavigationBuilder
            {
                Name = "NavigationBuilderAcceptance_" + region.Id
            };
            builder.Configure(artRoot, region.Id);
            host.AddChild(builder);
            ulong hostInstanceId = host.GetInstanceId();
            ulong builderInstanceId = builder.GetInstanceId();

            // Exercise the production asynchronous bake, NavigationServer map
            // synchronization, region registration and merged-map sample query.
            // IsReady is only raised by RegionalNavigationBuilder after all of
            // those checks pass, not merely because the NavigationMesh has polygons.
            for (int frame = 0; frame < 300 &&
                !builder.IsReady &&
                string.IsNullOrWhiteSpace(builder.Failure); frame++)
                await ToSignal(GetTree(), SceneTree.SignalName.PhysicsFrame);

            bool accepted = builder.IsReady && builder.PolygonCount > 0 &&
                validatedLeaves >= 3;
            Check(validatedLeaves >= 3,
                $"authored_region_art_hierarchy_validated_before_tree_entry_{region.Id}");
            bool navigationSourceReferencesReleased = builder.HasReleasedSourceReferences;
            Check(navigationSourceReferencesReleased,
                $"regional_navigation_builder_releases_imported_source_references_{region.Id}");
            accepted &= navigationSourceReferencesReleased;
            var regionNodes = FindDescendants<Node>(host)
                .Select(node =>
                {
                    Node? parentNode = node.GetParent();
                    Node? ownerNode = node.Owner;
                    int depth = 0;
                    for (Node? current = node; current is not null && current != host; current = current.GetParent())
                        depth++;
                    return (
                        Id: node.GetInstanceId(),
                        Type: node.GetType().Name,
                        Name: node.Name.ToString(),
                        Depth: depth,
                        ParentId: parentNode?.GetInstanceId() ?? 0UL,
                        ParentName: parentNode?.Name.ToString() ?? "<none>",
                        Path: SafeNodePath(node),
                        OwnerId: ownerNode?.GetInstanceId() ?? 0UL,
                        OwnerName: ownerNode?.Name.ToString() ?? "<none>");
                })
                .ToArray();
            Dictionary<string, int> regionNodeTypes = regionNodes
                .GroupBy(node => node.Type)
                .ToDictionary(group => group.Key, group => group.Count(), StringComparer.Ordinal);
            GD.Print($"[EOTR][NAV_REGION_TEST] region={region.Id}; " +
                $"scene={artScenePath}; ready={builder.IsReady}; " +
                $"polygons={builder.PolygonCount}; failure={builder.Failure}.");

            bool navigationSurfaceDetached = builder.PrepareForRelease();
            Check(navigationSurfaceDetached,
                $"regional_navigation_surface_detaches_before_art_disposal_{region.Id}");
            accepted &= navigationSurfaceDetached;
            ulong[] importedArtNodeIds = FindDescendants<Node>(artRoot)
                .Select(node => node.GetInstanceId())
                .ToArray();
            // Match the production unload path: after NavigationServer and Jolt
            // detach, synchronously release every imported LOD/collision child
            // deepest-first before freeing its generated wrapper.
            bool importedArtHierarchyReleased =
                WorldBuilder.ReleaseImportedArtHierarchy(artRoot, host);
            for (int frame = 0; frame < 30 &&
                importedArtNodeIds.Any(GodotObject.IsInstanceIdValid); frame++)
                await ToSignal(GetTree(), SceneTree.SignalName.ProcessFrame);
            var survivingImportedArtNodes = regionNodes
                .Where(node => importedArtNodeIds.Contains(node.Id) &&
                    GodotObject.IsInstanceIdValid(node.Id))
                .ToArray();
            int remainingImportedArtNodes = survivingImportedArtNodes.Length;
            GD.Print($"[EOTR][NAV_ART_ROOT_TEARDOWN] region={region.Id}; " +
                $"nodes={importedArtNodeIds.Length}; remaining={remainingImportedArtNodes}; " +
                $"released={importedArtHierarchyReleased}.");
            foreach (var survivor in survivingImportedArtNodes)
                GD.PushWarning($"[EOTR][NAV_ART_ROOT_SURVIVOR] id={survivor.Id}; " +
                    $"type={survivor.Type}; name={survivor.Name}; parent={survivor.ParentName}#{survivor.ParentId}; " +
                    $"parentValid={GodotObject.IsInstanceIdValid(survivor.ParentId)}; " +
                    $"owner={survivor.OwnerName}#{survivor.OwnerId}; " +
                    $"ownerValid={GodotObject.IsInstanceIdValid(survivor.OwnerId)}; path={survivor.Path}.");
            Check(importedArtHierarchyReleased && remainingImportedArtNodes == 0,
                $"authored_region_art_root_releases_all_lod_and_collision_children_{region.Id}");
            accepted &= importedArtHierarchyReleased && remainingImportedArtNodes == 0;
            if (GodotObject.IsInstanceValid(host) && host.IsInsideTree())
                host.QueueFree();
            await ToSignal(GetTree(), SceneTree.SignalName.ProcessFrame);
            await ToSignal(GetTree(), SceneTree.SignalName.PhysicsFrame);
            await ToSignal(GetTree(), SceneTree.SignalName.ProcessFrame);
            int remainingRegionNodes = regionNodes.Count(node =>
                GodotObject.IsInstanceIdValid(node.Id));
            bool hostStillValid = GodotObject.IsInstanceIdValid(hostInstanceId);
            bool artRootStillValid = GodotObject.IsInstanceIdValid(artRootInstanceId);
            bool builderStillValid = GodotObject.IsInstanceIdValid(builderInstanceId);
            GD.Print($"[EOTR][NAV_SCENE_TEARDOWN] region={region.Id}; " +
                $"nodes={regionNodes.Length}; remaining={remainingRegionNodes}; " +
                $"hostValid={hostStillValid}; artRootValid={artRootStillValid}; " +
                $"builderValid={builderStillValid}; " +
                $"types={string.Join(",", regionNodeTypes.Select(pair => pair.Key + ':' + pair.Value))}.");
            Check(remainingRegionNodes == 0,
                $"authored_region_navigation_fixture_{region.Id}_releases_all_imported_nodes");
            accepted &= remainingRegionNodes == 0;

            if (!accepted)
                return false;
            acceptedRegions++;
        }

        return acceptedRegions == GameCatalog.Regions.Count;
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

    private async Task<bool> TestRegionalFoliageRuntimeStreaming()
    {
        GameState state = GameState.Instance;
        string previousRegion = state.CurrentRegion;
        string previousPreset = state.QualityPreset;
        RegionalFoliageStreamer? streamer = null;

        try
        {
            state.CurrentRegion = "verdant_reach";
            state.QualityPreset = "low";

            streamer = new RegionalFoliageStreamer { Name = "FoliageRuntimeIntegrationTest" };
            streamer.ConfigureRegion("verdant_reach");
            AddChild(streamer);

            // Low quality requests a compact 3x3 neighborhood. The worker pool
            // must produce and upload its center cell without blocking the scene.
            for (int frame = 0; frame < 24 && streamer.LoadedChunkCount == 0; frame++)
                await ToSignal(GetTree(), SceneTree.SignalName.ProcessFrame);

            bool cellWasBuilt = streamer.LoadedChunkCount > 0;
            int lowDensityInstances = streamer.ActiveGrassInstanceCount;
            int lowUnderstoryInstances = streamer.ActiveUnderstoryInstanceCount;
            bool instancesWereUploaded = lowDensityInstances >= 100 &&
                lowUnderstoryInstances > 0;

            state.QualityPreset = "ultra";
            state.NotifySettingsChanged();
            for (int frame = 0; frame < 120 && streamer.ActiveGrassInstanceCount < 500; frame++)
                await ToSignal(GetTree(), SceneTree.SignalName.ProcessFrame);

            bool qualityDensityChanged = streamer.ActiveGrassInstanceCount >= 500 &&
                streamer.ActiveGrassInstanceCount > lowDensityInstances &&
                streamer.ActiveUnderstoryInstanceCount >= lowUnderstoryInstances;
            return cellWasBuilt && instancesWereUploaded && qualityDensityChanged;
        }
        finally
        {
            if (streamer is not null && GodotObject.IsInstanceValid(streamer) &&
                streamer.IsInsideTree())
            {
                // _ExitTree waits for all outstanding WorkerThreadPool jobs; freeing
                // the parent then recursively releases every uploaded MultiMesh cell.
                streamer.Free();
            }

            state.CurrentRegion = previousRegion;
            state.QualityPreset = previousPreset;
            state.NotifySettingsChanged();
        }
    }

    private bool TestCampaignEndingUnlockRequiresFinalBossVictory()
    {
        WorldService world = WorldService.Instance;
        QuestService quests = QuestService.Instance;
        WorldSnapshot originalWorld = world.Capture();
        QuestSnapshot originalQuests = quests.Capture();

        int endingEvents = 0;
        CampaignConsequenceOutcome? announcedOutcome = null;
        Action<CampaignConsequenceOutcome> observer = outcome =>
        {
            endingEvents++;
            announcedOutcome = outcome;
        };
        quests.CampaignEndingUnlocked += observer;

        try
        {
            quests.StoryChoices = NarrativeChoiceCatalog.Choices.ToDictionary(
                choice => choice.Id,
                choice => choice.First.Id,
                StringComparer.Ordinal);
            quests.CompletedQuests = new HashSet<string>(StringComparer.Ordinal);
            world.CompletedBosses = new HashSet<string>(StringComparer.Ordinal);
            world.PersistentFlags = new Dictionary<string, bool>(StringComparer.Ordinal);

            // Choice values without their five completed main quests are not a
            // valid campaign route and cannot unseal the Sovereign or ending.
            quests.NotifyFinalBossDefeated();
            bool choicesWithoutQuestsStayInvalid =
                !quests.HasAllCompletedCampaignDecisions &&
                endingEvents == 0 &&
                !world.HasPersistentFlag("campaign.ending.unlocked");

            quests.CompletedQuests = NarrativeChoiceCatalog.Choices
                .Select(choice => choice.UnlockQuestId)
                .ToHashSet(StringComparer.Ordinal);

            // Five completed decisions describe the ending route, but they do
            // not finish the campaign while the Sovereign survives.
            quests.NotifyFinalBossDefeated();
            bool sealedUntilFinalBoss =
                choicesWithoutQuestsStayInvalid &&
                endingEvents == 0 &&
                !world.HasPersistentFlag("campaign.ending.unlocked") &&
                !world.HasPersistentFlag("campaign.route.restoration");

            world.CompletedBosses.Add("boss.rift_sovereign");
            quests.NotifyFinalBossDefeated();
            bool finalVictoryPublishesEnding =
                quests.HasAllCompletedCampaignDecisions &&
                endingEvents == 1 &&
                announcedOutcome is { HasAllFiveDecisions: true, Route: CampaignEndingRoute.Restoration } &&
                world.HasPersistentFlag("campaign.route.restoration") &&
                world.HasPersistentFlag("campaign.ending.unlocked");

            // Once the HUD records that the ending was presented, re-checking
            // the defeated boss must not publish a duplicate ending event.
            world.SetPersistentFlag("campaign.ending.presented");
            quests.NotifyFinalBossDefeated();
            bool presentedEndingIsNotRepeated =
                endingEvents == 1 &&
                world.HasPersistentFlag("campaign.ending.presented");

            return sealedUntilFinalBoss &&
                finalVictoryPublishesEnding &&
                presentedEndingIsNotRepeated;
        }
        catch (Exception exception)
        {
            GD.PushError("[EOTR][CAMPAIGN_TEST] Final ending unlock contract failed: " + exception);
            return false;
        }
        finally
        {
            quests.CampaignEndingUnlocked -= observer;
            quests.Restore(originalQuests);
            world.Restore(originalWorld);
        }
    }

    private bool TestEndToEndCampaignChapterProgression()
    {
        WorldService world = WorldService.Instance;
        QuestService quests = QuestService.Instance;
        GameState state = GameState.Instance;
        WorldSnapshot originalWorld = world.Capture();
        QuestSnapshot originalQuests = quests.Capture();
        PlayerSnapshot originalPlayer = state.Capture();

        try
        {
            world.DiscoveredRegions = new HashSet<string>(
                ["verdant_reach"], StringComparer.Ordinal);
            world.CompletedBosses = new HashSet<string>(StringComparer.Ordinal);
            quests.CompletedQuests = new HashSet<string>(StringComparer.Ordinal);
            quests.StoryChoices = new Dictionary<string, string>(StringComparer.Ordinal);
            state.CurrentRegion = "verdant_reach";
            state.Level = GameCatalog.GetRegion("verdant_reach").UnlockLevel;

            bool campaignStartsAtFirstRegion = world.CanEnterRegion("verdant_reach");
            bool everyChapterRequiresBossAndDecision = campaignStartsAtFirstRegion;

            foreach (RegionGateDefinition gate in RegionGateCatalog.Gates)
            {
                RegionDefinition destination = GameCatalog.GetRegion(gate.DestinationRegionId);
                NarrativeChoiceDefinition? choice =
                    NarrativeChoiceCatalog.Choices.FirstOrDefault(item =>
                        item.Id == gate.RequiredChoiceId);

                state.Level = Math.Max(state.Level, destination.UnlockLevel);

                bool lockedBeforeBoss = !world.CanEnterRegion(destination.Id);
                world.CompletedBosses.Add(gate.RequiredBossId);
                bool lockedBeforeDecision = !world.CanEnterRegion(destination.Id);

                bool recorded = false;
                if (choice is not null)
                {
                    // The main chapter quest must be complete before the saved
                    // dialogue choice is published to the live campaign systems.
                    quests.CompletedQuests.Add(choice.UnlockQuestId);
                    quests.StoryChoices[choice.Id] = choice.First.Id;
                    recorded = quests.NotifyStoryChoiceRecorded(choice.Id, choice.First.Id);
                }

                bool openedAfterBothRequirements = world.CanEnterRegion(destination.Id);
                everyChapterRequiresBossAndDecision &= choice is not null &&
                    lockedBeforeBoss && lockedBeforeDecision &&
                    recorded && openedAfterBothRequirements;

                if (!openedAfterBothRequirements)
                    break;

                world.DiscoveredRegions.Add(destination.Id);
                state.CurrentRegion = destination.Id;
            }

            NarrativeChoiceDefinition? finalChoice =
                NarrativeChoiceCatalog.Choices.FirstOrDefault(choice =>
                    choice.Id == "choice.citadel.erased_names");
            bool finalDecisionRecorded = false;
            if (finalChoice is not null)
            {
                quests.CompletedQuests.Add(finalChoice.UnlockQuestId);
                quests.StoryChoices[finalChoice.Id] = finalChoice.First.Id;
                finalDecisionRecorded = quests.NotifyStoryChoiceRecorded(
                    finalChoice.Id, finalChoice.First.Id);
            }

            CampaignConsequenceOutcome ending =
                CampaignConsequenceCatalog.Resolve(quests.StoryChoices);
            IReadOnlyList<string> recap =
                CampaignConsequenceCatalog.GetDecisionRecapLines(
                    quests.StoryChoices, english: true);

            bool completeRestorationCampaign = everyChapterRequiresBossAndDecision &&
                state.CurrentRegion == "hollow_citadel" &&
                world.DiscoveredRegions.Contains("hollow_citadel") &&
                finalDecisionRecorded &&
                ending.HasAllFiveDecisions &&
                ending.Route == CampaignEndingRoute.Restoration &&
                recap.Count == 5;

            return completeRestorationCampaign;
        }
        catch (Exception exception)
        {
            GD.PushError("[EOTR][CAMPAIGN_TEST] End-to-end chapter progression failed: " + exception);
            return false;
        }
        finally
        {
            quests.Restore(originalQuests);
            world.Restore(originalWorld);
            state.Restore(originalPlayer);
            LocaleService.Instance.SetLanguage(GameState.Instance.Language);
            AudioManager.Instance.ApplySavedVolumes();
        }
    }

    private static bool TestCampaignChoiceRoutes()
    {
        IReadOnlyList<NarrativeChoiceDefinition> choices = NarrativeChoiceCatalog.Choices;
        if (choices.Count != 5)
            return false;

        var restoration = choices.ToDictionary(
            choice => choice.Id, choice => choice.First.Id, StringComparer.Ordinal);
        var containment = choices.ToDictionary(
            choice => choice.Id, choice => choice.Second.Id, StringComparer.Ordinal);
        var mixed = new Dictionary<string, string>(StringComparer.Ordinal);
        for (int index = 0; index < choices.Count; index++)
            mixed[choices[index].Id] = index < 3
                ? choices[index].First.Id
                : choices[index].Second.Id;
        var partial = choices.Take(4).ToDictionary(
            choice => choice.Id, choice => choice.First.Id, StringComparer.Ordinal);

        IReadOnlyList<string> restorationRecap =
            CampaignConsequenceCatalog.GetDecisionRecapLines(restoration, english: true);
        IReadOnlyList<string> containmentRecap =
            CampaignConsequenceCatalog.GetDecisionRecapLines(containment, english: false);
        IReadOnlyList<string> partialRecap =
            CampaignConsequenceCatalog.GetDecisionRecapLines(partial, english: true);
        bool actualFiveChoicesAreRecapped =
            restorationRecap.Count == 5 &&
            restorationRecap[0].Contains("The Memory of Roots", StringComparison.Ordinal) &&
            restorationRecap[0].Contains("Preserve the Root Heart", StringComparison.Ordinal) &&
            containmentRecap.Count == 5 &&
            containmentRecap[0].Contains("ذاكرة الجذور", StringComparison.Ordinal) &&
            containmentRecap[0].Contains("استخرج القلب لإنقاذ القرية", StringComparison.Ordinal) &&
            partialRecap.Count == 4 &&
            partialRecap.All(line => !string.IsNullOrWhiteSpace(line));

        CampaignFinalBossProfile restoredBoss =
            CampaignConsequenceCatalog.GetFinalBossProfile(CampaignEndingRoute.Restoration);
        CampaignFinalBossProfile balancedBoss =
            CampaignConsequenceCatalog.GetFinalBossProfile(CampaignEndingRoute.Balance);
        CampaignFinalBossProfile containedBoss =
            CampaignConsequenceCatalog.GetFinalBossProfile(CampaignEndingRoute.Containment);

        return CampaignConsequenceCatalog.Resolve(restoration).Route == CampaignEndingRoute.Restoration &&
            CampaignConsequenceCatalog.Resolve(containment).Route == CampaignEndingRoute.Containment &&
            CampaignConsequenceCatalog.Resolve(mixed).Route == CampaignEndingRoute.Balance &&
            CampaignConsequenceCatalog.Resolve(partial).Route == CampaignEndingRoute.Unresolved &&
            !CampaignConsequenceCatalog.Resolve(partial).HasAllFiveDecisions &&
            restoredBoss.HealthMultiplier < balancedBoss.HealthMultiplier &&
            restoredBoss.DamageMultiplier < balancedBoss.DamageMultiplier &&
            containedBoss.HealthMultiplier > balancedBoss.HealthMultiplier &&
            containedBoss.DamageMultiplier > balancedBoss.DamageMultiplier &&
            restoredBoss.AttackCooldownMultiplier > containedBoss.AttackCooldownMultiplier &&
            actualFiveChoicesAreRecapped;
    }

    private bool TestCampaignHudObjectives()
    {
        QuestService quests = QuestService.Instance;
        WorldService world = WorldService.Instance;
        GameState state = GameState.Instance;

        Dictionary<string, QuestProgress> originalActive = quests.ActiveQuests;
        HashSet<string> originalCompleted = quests.CompletedQuests;
        Dictionary<string, string> originalChoices = quests.StoryChoices;
        HashSet<string> originalBosses = world.CompletedBosses;
        HashSet<string> originalRegions = world.DiscoveredRegions;
        string originalRegion = state.CurrentRegion;
        int originalLevel = state.Level;

        try
        {
            state.Level = Math.Max(12, originalLevel);
            state.CurrentRegion = "verdant_reach";
            world.DiscoveredRegions = new HashSet<string>(
                ["verdant_reach"], StringComparer.Ordinal);
            world.CompletedBosses = new HashSet<string>(StringComparer.Ordinal);
            quests.ActiveQuests = new Dictionary<string, QuestProgress>(StringComparer.Ordinal)
            {
                ["quest.verdant.roots_that_remember"] = new QuestProgress
                {
                    ObjectiveProgress = new Dictionary<string, int>(StringComparer.Ordinal)
                    {
                        ["alen.gather_herbs"] = 1,
                        ["alen.find_cavern"] = 0
                    }
                }
            };
            quests.CompletedQuests = new HashSet<string>(StringComparer.Ordinal);
            quests.StoryChoices = new Dictionary<string, string>(StringComparer.Ordinal);

            IReadOnlyList<string> gathering = CampaignChapterJournal.BuildHudObjectiveLines(
                quests, english: true);
            bool displaysCurrentMainObjective =
                gathering.Count == 2 &&
                gathering[0].Contains("CHAPTER 1/5", StringComparison.Ordinal) &&
                gathering[1].Contains("Gather two healing herbs", StringComparison.Ordinal) &&
                gathering[1].Contains("1/2", StringComparison.Ordinal);

            quests.ActiveQuests.Clear();
            quests.CompletedQuests.Add("quest.verdant.roots_that_remember");
            IReadOnlyList<string> bossObjective = CampaignChapterJournal.BuildHudObjectiveLines(
                quests, english: true);
            bool displaysRegionalBoss =
                bossObjective.Count == 2 &&
                bossObjective[1].Contains("Defeat the regional boss: Guardian of Ancient Roots",
                    StringComparison.Ordinal);

            world.CompletedBosses.Add("boss.verdant_guardian");
            IReadOnlyList<string> choiceObjective = CampaignChapterJournal.BuildHudObjectiveLines(
                quests, english: true);
            bool displaysRegionalDecision =
                choiceObjective.Count == 2 &&
                choiceObjective[1].Contains("Speak with Alen", StringComparison.Ordinal) &&
                choiceObjective[1].Contains("The Memory of Roots", StringComparison.Ordinal);

            quests.StoryChoices["choice.verdant.root_memory"] = "preserve_roots";
            IReadOnlyList<string> gateObjective = CampaignChapterJournal.BuildHudObjectiveLines(
                quests, english: true);
            bool displaysNextGate = gateObjective.Count == 2 &&
                gateObjective[1].Contains("cross the rift gate to Ember Scar",
                    StringComparison.Ordinal);

            state.CurrentRegion = "hollow_citadel";
            quests.CompletedQuests.Clear();
            quests.CompletedQuests.Add("quest.citadel.names_in_ash");
            world.CompletedBosses = new HashSet<string>(StringComparer.Ordinal)
            {
                "boss.verdant_guardian",
                "boss.ember_tyrant",
                "boss.frost_warden",
                "boss.mire_oracle"
            };
            quests.StoryChoices = new Dictionary<string, string>(StringComparer.Ordinal)
            {
                ["choice.verdant.root_memory"] = "preserve_roots",
                ["choice.ember.kiln_future"] = "restore_kiln",
                ["choice.frost.watcher_record"] = "reveal_record",
                ["choice.mire.last_lantern"] = "follow_lantern"
            };
            IReadOnlyList<string> finalChoiceObjective =
                CampaignChapterJournal.BuildHudObjectiveLines(quests, english: true);
            bool finalBossRemainsSealedUntilDecision =
                finalChoiceObjective.Count == 2 &&
                finalChoiceObjective[1].Contains("record the final decision",
                    StringComparison.Ordinal) &&
                finalChoiceObjective[1].Contains("Orin", StringComparison.Ordinal);

            quests.StoryChoices["choice.citadel.erased_names"] = "restore_names";
            IReadOnlyList<string> finalBossObjective =
                CampaignChapterJournal.BuildHudObjectiveLines(quests, english: true);
            bool awakensAfterFifthChoice =
                finalBossObjective.Count == 2 &&
                finalBossObjective[1].Contains("Defeat the regional boss: Rift Sovereign",
                    StringComparison.Ordinal);

            world.CompletedBosses.Add("boss.rift_sovereign");
            IReadOnlyList<string> endingObjective =
                CampaignChapterJournal.BuildHudObjectiveLines(quests, english: true);
            bool finalRouteIsShown =
                endingObjective.Count == 2 &&
                endingObjective[1].Contains("The five memories converge",
                    StringComparison.Ordinal);

            return displaysCurrentMainObjective && displaysRegionalBoss &&
                displaysRegionalDecision && displaysNextGate &&
                finalBossRemainsSealedUntilDecision && awakensAfterFifthChoice &&
                finalRouteIsShown;
        }
        finally
        {
            quests.ActiveQuests = originalActive;
            quests.CompletedQuests = originalCompleted;
            quests.StoryChoices = originalChoices;
            world.CompletedBosses = originalBosses;
            world.DiscoveredRegions = originalRegions;
            state.CurrentRegion = originalRegion;
            state.Level = originalLevel;
        }
    }

    private bool TestNarrativeChoiceSnapshotPersistence()
    {
        QuestService quests = QuestService.Instance;
        QuestSnapshot previous = quests.Capture();
        IReadOnlyList<NarrativeChoiceDefinition> choices = NarrativeChoiceCatalog.Choices;
        if (choices.Count < 2)
            return false;

        NarrativeChoiceDefinition unlocked = choices[0];
        NarrativeChoiceDefinition locked = choices[1];
        try
        {
            quests.Restore(new QuestSnapshot
            {
                ActiveQuests = new(StringComparer.Ordinal),
                CompletedQuests = [unlocked.UnlockQuestId],
                SignalHistory = new(StringComparer.Ordinal),
                StoryChoices = new(StringComparer.Ordinal)
                {
                    [unlocked.Id] = unlocked.First.Id,
                    [locked.Id] = locked.Second.Id,
                    ["choice.invalid"] = "not_an_option"
                }
            });

            bool prerequisiteFilteringWorks =
                quests.StoryChoices.Count == 1 &&
                quests.StoryChoices.TryGetValue(unlocked.Id, out string? savedOption) &&
                savedOption == unlocked.First.Id;

            QuestSnapshot roundTrip = quests.Capture();
            quests.StoryChoices.Clear();
            quests.Restore(roundTrip);
            IReadOnlyList<string> journal = quests.GetJournalLines(english: false);
            bool savedChoiceAppearsInJournal =
                journal.Any(line => line.Contains(unlocked.NameAr, StringComparison.Ordinal) &&
                    line.Contains(unlocked.First.LabelAr, StringComparison.Ordinal)) &&
                journal.Any(line => line.Contains("1/5", StringComparison.Ordinal));

            return prerequisiteFilteringWorks &&
                quests.StoryChoices.Count == 1 &&
                quests.StoryChoices.GetValueOrDefault(unlocked.Id) == unlocked.First.Id &&
                savedChoiceAppearsInJournal;
        }
        finally
        {
            quests.Restore(previous);
        }
    }

    private async Task<bool> TestGameplayVerticalSliceScene()
    {
        GameState state = GameState.Instance;
        WorldService world = WorldService.Instance;
        QuestService quests = QuestService.Instance;
        WorldPersistentState persistent = WorldPersistentState.Instance;
        PlayerSnapshot stateBefore = state.Capture();
        WorldSnapshot worldBefore = world.Capture();
        QuestSnapshot questsBefore = quests.Capture();
        WorldObjectSnapshot persistentBefore = persistent.Capture();
        InventorySnapshot inventoryBefore = InventoryService.Instance.Capture();
        ProgressionSnapshot progressionBefore = ProgressionService.Instance.Capture();
        string musicBefore = AudioManager.Instance.CurrentMusicState;
        int maxFpsBefore = Engine.MaxFps;
        double timeScaleBefore = Engine.TimeScale;
        bool pausedBefore = GetTree().Paused;
        EchoesOfTheRift.GameplayController? gameplay = null;
        (ulong Id, string Type, string Name, string Parent, ulong ParentId, string Owner, ulong OwnerId, string Path)[] gameplayNodeAudit = [];
        bool sliceAccepted = false;
        bool sceneReleased = true;
        bool transformationCommitted = false;
        bool meleeAttackLanded = false;
        bool secondWeaponAttackLanded = false;
        bool earthbreakerDamagedBoss = false;
        bool bossSecondPhaseAccepted = false;
        bool bossThirdPhaseAccepted = false;
        bool bossTransitionVfxReleased = false;
        bool npcDialogueOpenedAndClosed = false;
        bool campaignChoicePresented = false;
        bool campaignChoiceRecorded = false;
        bool campaignChoiceAftermathPresented = false;
        bool campaignChoiceDialogueClosed = false;
        bool campaignChoiceLandmarkApplied = false;
        bool merchantShopOpenedAndClosed = false;

        try
        {
            // Start a deterministic first-chapter session in memory only.
            // Initial region loading does not commit a region transition or write a save.
            GetTree().Paused = false;
            Engine.TimeScale = 1f;
            state.Health = state.MaxHealth;
            state.Energy = state.MaxEnergy;
            state.Stamina = state.MaxStamina;
            state.CurrentRegion = "verdant_reach";
            state.PlayerPosition = new Vector3(0f, 1.2f, 0f);
            state.PlayerRotation = Quaternion.Identity;
            state.ActiveForm = "";
            state.UnlockedForms.Add("rift_awakening");
            world.DiscoveredRegions.Add("verdant_reach");
            world.CompletedBosses.Remove("boss.verdant_guardian");
            world.PersistentFlags.Remove("campaign.ending.unlocked");
            world.PersistentFlags.Remove("campaign.ending.presented");

            PackedScene? packed = LoadUncachedTestScene("res://scenes/gameplay.tscn");
            if (packed is null)
            {
                GD.PushError("[EOTR][VERTICAL_SLICE] Gameplay scene is missing.");
                return false;
            }

            Node? instance = packed.Instantiate();
            if (instance is not EchoesOfTheRift.GameplayController controller)
            {
                instance?.Free();
                GD.PushError("[EOTR][VERTICAL_SLICE] Gameplay scene root is not GameplayController.");
                return false;
            }

            gameplay = controller;
            AddChild(gameplay);
            WorldRegionLoader? loader = gameplay.GetNodeOrNull<WorldRegionLoader>(
                "WorldRegionLoader");
            if (loader is null)
            {
                GD.PushError("[EOTR][VERTICAL_SLICE] GameplayController did not create WorldRegionLoader.");
                return false;
            }

            WorldBuilder? activeWorld = null;
            for (int frame = 0; frame < 1800; frame++)
            {
                await ToSignal(GetTree(), SceneTree.SignalName.PhysicsFrame);
                activeWorld = FindDescendants<WorldBuilder>(gameplay).FirstOrDefault();
                if (loader.ActiveRegionId == "verdant_reach" &&
                    activeWorld?.EnvironmentReady == true)
                    break;
                if (!loader.IsLoading && string.IsNullOrWhiteSpace(loader.ActiveRegionId))
                    break;
            }

            PlayerCharacter? player = FindDescendants<PlayerCharacter>(gameplay).FirstOrDefault();
            if (player is not null && activeWorld is not null)
            {
                Actors.EnemyCharacter[] combatActors =
                    FindDescendants<Actors.EnemyCharacter>(activeWorld).ToArray();
                Actors.BossCharacter[] bossActors =
                    FindDescendants<Actors.BossCharacter>(activeWorld).ToArray();
                foreach (Actors.EnemyCharacter actor in combatActors)
                {
                    actor.SetProcess(false);
                    actor.SetPhysicsProcess(false);
                }
                foreach (Actors.BossCharacter actor in bossActors)
                {
                    actor.SetProcess(false);
                    actor.SetPhysicsProcess(false);
                }

                // Cinematic and interaction acceptance is not a survival test.
                // Keep the original enemies, boss, collision and imported visuals,
                // but suspend autonomous attacks so the player cannot be defeated
                // while four full-length transformation timelines are running.
                state.Health = state.MaxHealth;
                state.Energy = state.MaxEnergy;
                state.Stamina = state.MaxStamina;
                GetTree().Paused = false;
                Engine.TimeScale = 1f;
                GD.Print($"[EOTR][VERTICAL_SLICE_SETUP] enemyAiDisabled={combatActors.Length}; " +
                    $"bossAiDisabled={bossActors.Length}; playerHealth={state.Health:0.0}/" +
                    $"{state.MaxHealth:0.0}; treePaused={GetTree().Paused}; timeScale={Engine.TimeScale:0.00}.");
            }
            UI.GameplayHud? hud = FindDescendants<UI.GameplayHud>(gameplay).FirstOrDefault();
            UI.MobileControls? mobileControls = hud is null
                ? null
                : FindDescendants<UI.MobileControls>(hud).FirstOrDefault();
            MeshInstance3D[] heroMeshes = player is null
                ? []
                : FindDescendants<MeshInstance3D>(player)
                    .Where(mesh => mesh.Mesh is not null && mesh.Mesh.GetSurfaceCount() > 0)
                    .ToArray();
            bool originalHeroReady = player is not null &&
                heroMeshes.Any(mesh => mesh.Skin is not null) &&
                FindDescendants<Skeleton3D>(player).Any() &&
                FindDescendants<Actors.HeroAnimationDriver>(player).Any();

            MeshInstance3D[] worldMeshes = activeWorld is null
                ? []
                : FindDescendants<MeshInstance3D>(activeWorld)
                    .Where(mesh => mesh.Mesh is not null && mesh.Mesh.GetSurfaceCount() > 0)
                    .ToArray();
            int enemyCount = activeWorld is null
                ? 0
                : FindDescendants<Actors.EnemyCharacter>(activeWorld)
                    .Count(enemy => !enemy.IsBoss && enemy.HasOriginalActorVisual);
            int bossCount = activeWorld is null
                ? 0
                : FindDescendants<Actors.BossCharacter>(activeWorld)
                    .Count(boss => boss.HasOriginalActorVisual);
            int npcCount = activeWorld is null
                ? 0
                : FindDescendants<NpcDialogueController>(activeWorld)
                    .Count(npc => npc.HasOriginalActorVisual);
            int shopkeeperCount = activeWorld is null
                ? 0
                : FindDescendants<ShopkeeperInteractable>(activeWorld)
                    .Count(shopkeeper => shopkeeper.HasOriginalActorVisual &&
                        shopkeeper.HasCompleteShopAnimationLibrary);
            int interactableCount = activeWorld is null
                ? 0
                : FindDescendants<Node>(activeWorld)
                    .Count(node => node is IWorldInteractable);
            Camera3D? gameplayCamera = player is null
                ? null
                : FindDescendants<Camera3D>(player).FirstOrDefault();

            bool sceneReady = loader.ActiveRegionId == "verdant_reach" &&
                activeWorld is not null && activeWorld.EnvironmentReady &&
                player is not null && originalHeroReady &&
                gameplayCamera is not null && gameplayCamera.Current &&
                worldMeshes.Length > 0 && activeWorld.MobileReflectionProbeCount == 7 &&
                enemyCount >= 4 && bossCount >= 1 && npcCount >= 1 &&
                shopkeeperCount >= 1 && interactableCount >= 10 &&
                hud is not null && mobileControls is not null &&
                (bossCount > 0
                    ? AudioManager.Instance.CurrentMusicState == "boss"
                    : AudioManager.Instance.CurrentMusicState == "explore");

            if (sceneReady && player is not null && activeWorld is not null)
            {
                // Run all four production cinematic timelines to their natural
                // completion. If one stalls, skip it only to restore the camera/input;
                // that form still fails acceptance and cannot be counted as complete.
                // Rift Awakening is already the introductory rig loaded when
                // the player scene enters the tree. Run the three ascendant forms
                // first, then return through the full Rift Awakening cinematic so
                // every timeline performs an actual exclusive imported-rig switch.
                string[] transformationForms =
                [
                    "wildheart_ascension",
                    "astral_ascendant",
                    "rift_sovereign",
                    "rift_awakening"
                ];
                transformationCommitted = true;
                float originalCameraFov = gameplayCamera?.Fov ?? 0f;
                foreach (string testForm in transformationForms)
                {
                    bool treeUnpausedBefore = !GetTree().Paused;
                    if (!treeUnpausedBefore)
                        GD.PushError($"[EOTR][VERTICAL_SLICE_TRANSFORM] Tree paused before '{testForm}'.");
                    GetTree().Paused = false;
                    Engine.TimeScale = 1f;
                    state.UnlockedForms.Add(testForm);
                    state.ActiveForm = testForm;
                    player.BeginTransformationSequence(testForm);
                    Actors.TransformationCinematicDirector? director =
                        FindDescendants<Actors.TransformationCinematicDirector>(player).FirstOrDefault();
                    bool started = director?.IsRunning == true;
                    // The timeline is tween-driven, not frame-count-driven.
                    // Allow slower headless runners to finish naturally; a bounded
                    // timeout still fails the form rather than silently skipping it.
                    for (int frame = 0; frame < 900 &&
                         director is not null && director.IsRunning; frame++)
                        await ToSignal(GetTree(), SceneTree.SignalName.ProcessFrame);

                    bool completedNaturally = started && director is not null && !director.IsRunning;
                    if (!completedNaturally)
                        player.SkipTransformationCinematic();

                    await ToSignal(GetTree(), SceneTree.SignalName.ProcessFrame);
                    await ToSignal(GetTree(), SceneTree.SignalName.PhysicsFrame);
                    Node3D? heroVisualRoot = player.GetNodeOrNull<Node3D>("Visual");
                    int visibleFormCount = heroVisualRoot is null
                        ? 0
                        : Actors.PlayerCharacter.CountVisibleImportedForms(heroVisualRoot);
                    int visibleSkinnedMeshCount = FindDescendants<MeshInstance3D>(player)
                        .Count(mesh => mesh.Visible && mesh.Skin is not null);
                    int skeletonCount = FindDescendants<Skeleton3D>(player).Count();
                    bool oneOriginalRigVisible = visibleFormCount == 1 &&
                        visibleSkinnedMeshCount > 0 && skeletonCount > 0;
                    string expectedExitClip =
                        Actors.TransformationCinematicDirector.GetProfile(testForm).ExitClip;
                    bool exitClipPlayed = player.LastTransformationExitClipPlayed &&
                        player.LastTransformationExitClip == expectedExitClip;
                    bool cameraRestored = gameplayCamera is not null &&
                        Mathf.Abs(gameplayCamera.Fov - originalCameraFov) < .05f;
                    bool treeUnpausedAfter = !GetTree().Paused;
                    bool playerAliveAfter = state.Health > 0f;
                    bool formAccepted = completedNaturally &&
                        state.ActiveForm == testForm &&
                        oneOriginalRigVisible &&
                        exitClipPlayed &&
                        cameraRestored &&
                        treeUnpausedBefore &&
                        treeUnpausedAfter &&
                        playerAliveAfter;
                    transformationCommitted &= formAccepted;
                    GD.Print($"[EOTR][VERTICAL_SLICE_TRANSFORM] form={testForm}; " +
                        $"completedNaturally={completedNaturally}; exitClip={player.LastTransformationExitClip}; " +
                        $"exitPlayed={exitClipPlayed}; visibleForms={visibleFormCount}; " +
                        $"visibleSkinnedMeshes={visibleSkinnedMeshCount}; skeletons={skeletonCount}; " +
                        $"cameraRestored={cameraRestored}; " +
                        $"treeUnpaused={treeUnpausedBefore}->{treeUnpausedAfter}; " +
                        $"playerHealth={state.Health:0.0}; timeScale={Engine.TimeScale:0.00}; " +
                        $"accepted={formAccepted}.");
                }

                // Put a real imported enemy inside the selected melee weapon's hit
                // envelope. CombatController must advance windup/active frames and
                // reduce its health through the regular enemy damage contract.
                CombatController? combat = FindDescendants<CombatController>(player).FirstOrDefault();
                Actors.EnemyCharacter? combatTarget = FindDescendants<Actors.EnemyCharacter>(activeWorld)
                    .FirstOrDefault(enemy => !enemy.IsBoss && enemy.IsAlive);
                WeaponDefinition? meleeWeapon = GameCatalog.Weapons.Values
                    .Where(weapon => weapon.Style != "bow" && weapon.AttackReach > 1f)
                    .OrderByDescending(weapon => weapon.AttackReach)
                    .FirstOrDefault();
                bool attackStarted = false;
                bool targetInAttackWindow = false;
                float attackForwardDot = -1f;
                float healthBeforeAttack = 0f;
                float healthAfterAttack = 0f;
                float attackTargetDistance = -1f;
                if (combat is not null && combatTarget is not null && meleeWeapon is not null)
                {
                    GetTree().Paused = false;
                    Engine.TimeScale = 1f;
                    state.EquippedWeapon = meleeWeapon.Id;
                    combatTarget.AddToGroup("enemies");
                    // Freeze only this acceptance target's autonomous movement so
                    // the measured strike exercises the normal CombatController
                    // hit scan instead of racing a patrol/aggro update.
                    combatTarget.SetTarget(null);
                    combatTarget.SetProcess(false);
                    combatTarget.SetPhysicsProcess(false);

                    Vector3 attackForward = -player.GlobalBasis.Z;
                    player.LookAt(player.GlobalPosition + attackForward, Vector3.Up);
                    attackForward = -player.GlobalBasis.Z;
                    combatTarget.GlobalPosition =
                        player.GlobalPosition + attackForward * .78f;
                    combatTarget.Velocity = Vector3.Zero;
                    await ToSignal(GetTree(), SceneTree.SignalName.PhysicsFrame);
                    // Reapply the close-range point after the physics sync, then
                    // begin immediately so no AI or navigation tick moves it away.
                    combatTarget.GlobalPosition =
                        player.GlobalPosition + attackForward * .78f;
                    attackTargetDistance = player.GlobalPosition.DistanceTo(
                        combatTarget.GlobalPosition);
                    attackForwardDot = attackForward.Normalized().Dot(
                        (combatTarget.GlobalPosition - player.GlobalPosition).Normalized());
                    targetInAttackWindow = CombatController.IsWithinAttackWindow(
                        combatTarget.GlobalPosition,
                        player.GlobalPosition,
                        attackForward,
                        meleeWeapon.AttackReach,
                        meleeWeapon.AttackRadius,
                        radialPulse: false,
                        wideGreatswordSweep: meleeWeapon.Style == "greatsword",
                        spearThrust: meleeWeapon.Style == "spear");
                    healthBeforeAttack = combatTarget.Health;
                    attackStarted = combat.StartAttack(heavy: false);
                    for (int frame = 0; frame < 120 &&
                         GodotObject.IsInstanceValid(combatTarget) &&
                         combatTarget.Health >= healthBeforeAttack - .001f; frame++)
                        await ToSignal(GetTree(), SceneTree.SignalName.PhysicsFrame);
                    healthAfterAttack = GodotObject.IsInstanceValid(combatTarget)
                        ? combatTarget.Health
                        : 0f;
                    meleeAttackLanded = attackStarted &&
                        GodotObject.IsInstanceValid(combatTarget) &&
                        combatTarget.Health < healthBeforeAttack - .001f;
                }
                GD.Print($"[EOTR][VERTICAL_SLICE_COMBAT] weapon={meleeWeapon?.Id ?? "none"}; " +
                    $"targetGroup={combatTarget?.IsInGroup("enemies") ?? false}; " +
                    $"targetInWindow={targetInAttackWindow}; forwardDot={attackForwardDot:0.00}; " +
                    $"attackStarted={attackStarted}; distance={attackTargetDistance:0.00}; " +
                    $"health={healthBeforeAttack:0.0}->{healthAfterAttack:0.0}; " +
                    $"treePaused={GetTree().Paused}; timeScale={Engine.TimeScale:0.00}; " +
                    $"attackLanded={meleeAttackLanded}.");

                // Prove a second, mechanically distinct weapon uses the production
                // state machine. The greatsword must land its wider sweep against an
                // original imported enemy after the previous spear recovery finishes.
                bool secondWeaponAttackStarted = false;
                bool secondWeaponTargetInWindow = false;
                float secondWeaponHealthBefore = 0f;
                float secondWeaponHealthAfter = 0f;
                float secondWeaponDistance = -1f;
                GameCatalog.Weapons.TryGetValue("weapon.greatsword", out WeaponDefinition? greatsword);
                Actors.EnemyCharacter? secondWeaponTarget = FindDescendants<Actors.EnemyCharacter>(activeWorld)
                    .Where(enemy => !enemy.IsBoss && enemy.IsAlive && enemy != combatTarget)
                    .OrderByDescending(enemy => enemy.MaxHealth)
                    .FirstOrDefault() ?? combatTarget;
                if (combat is not null && greatsword is not null &&
                    secondWeaponTarget is not null && GodotObject.IsInstanceValid(secondWeaponTarget) &&
                    secondWeaponTarget.IsAlive)
                {
                    GetTree().Paused = false;
                    Engine.TimeScale = 1f;
                    for (int frame = 0; frame < 180 && !combat.IsAttackIdle; frame++)
                        await ToSignal(GetTree(), SceneTree.SignalName.ProcessFrame);

                    state.EquippedWeapon = greatsword.Id;
                    secondWeaponTarget.AddToGroup("enemies");
                    secondWeaponTarget.SetTarget(null);
                    secondWeaponTarget.SetProcess(false);
                    secondWeaponTarget.SetPhysicsProcess(false);

                    Vector3 greatswordForward = -player.GlobalBasis.Z;
                    player.LookAt(player.GlobalPosition + greatswordForward, Vector3.Up);
                    greatswordForward = -player.GlobalBasis.Z;
                    secondWeaponTarget.GlobalPosition =
                        player.GlobalPosition + greatswordForward * 1.05f;
                    secondWeaponTarget.Velocity = Vector3.Zero;
                    await ToSignal(GetTree(), SceneTree.SignalName.PhysicsFrame);
                    secondWeaponTarget.GlobalPosition =
                        player.GlobalPosition + greatswordForward * 1.05f;
                    secondWeaponDistance = player.GlobalPosition.DistanceTo(
                        secondWeaponTarget.GlobalPosition);
                    secondWeaponTargetInWindow = CombatController.IsWithinAttackWindow(
                        secondWeaponTarget.GlobalPosition,
                        player.GlobalPosition,
                        greatswordForward,
                        greatsword.AttackReach,
                        greatsword.AttackRadius,
                        radialPulse: false,
                        wideGreatswordSweep: true,
                        spearThrust: false);
                    secondWeaponHealthBefore = secondWeaponTarget.Health;
                    secondWeaponAttackStarted = combat.StartAttack(heavy: false);
                    for (int frame = 0; frame < 150 &&
                         GodotObject.IsInstanceValid(secondWeaponTarget) &&
                         secondWeaponTarget.Health >= secondWeaponHealthBefore - .001f; frame++)
                        await ToSignal(GetTree(), SceneTree.SignalName.PhysicsFrame);
                    secondWeaponHealthAfter = GodotObject.IsInstanceValid(secondWeaponTarget)
                        ? secondWeaponTarget.Health
                        : 0f;
                    secondWeaponAttackLanded = secondWeaponAttackStarted &&
                        secondWeaponTargetInWindow &&
                        GodotObject.IsInstanceValid(secondWeaponTarget) &&
                        secondWeaponHealthAfter < secondWeaponHealthBefore - .001f;
                }
                GD.Print($"[EOTR][VERTICAL_SLICE_GREAT_SWORD] weapon={greatsword?.Id ?? "missing"}; " +
                    $"target={secondWeaponTarget?.ArchetypeId ?? "missing"}; " +
                    $"targetInWindow={secondWeaponTargetInWindow}; distance={secondWeaponDistance:0.00}; " +
                    $"attackStarted={secondWeaponAttackStarted}; " +
                    $"health={secondWeaponHealthBefore:0.0}->{secondWeaponHealthAfter:0.0}; " +
                    $"accepted={secondWeaponAttackLanded}.");

                // Exercise the production Earthbreaker area query against the
                // original Verdant Guardian, then cross both authored health
                // thresholds and verify their actual animated phase VFX roots.
                Actors.BossCharacter? verdantGuardian = FindDescendants<Actors.BossCharacter>(activeWorld)
                    .FirstOrDefault(boss => boss.BossId == "boss.verdant_guardian" &&
                        boss.IsAlive && boss.CurrentPhase == 1);
                bool earthbreakerCast = false;
                bool guardianInShockwave = false;
                float energyBeforeEarthbreaker = 0f;
                float energyAfterEarthbreaker = 0f;
                float guardianHealthBeforeEarthbreaker = 0f;
                float guardianHealthAfterEarthbreaker = 0f;
                float guardianShockwaveDistance = -1f;
                float bossSecondHealthFraction = 0f;
                float bossThirdHealthFraction = 0f;
                bool secondPhaseVfxComplete = false;
                bool thirdPhaseVfxComplete = false;
                Node? secondTransitionRoot = null;
                Node? finalTransitionRoot = null;

                if (combat is not null && verdantGuardian is not null &&
                    verdantGuardian.IsInsideTree() &&
                    GameCatalog.Abilities.TryGetValue("earthbreaker", out AbilityDefinition? earthbreaker))
                {
                    GetTree().Paused = false;
                    Engine.TimeScale = 1f;
                    for (int frame = 0; frame < 180 && !combat.IsAttackIdle; frame++)
                        await ToSignal(GetTree(), SceneTree.SignalName.ProcessFrame);

                    verdantGuardian.SetTarget(player);
                    verdantGuardian.SetProcess(false);
                    verdantGuardian.SetPhysicsProcess(false);
                    state.Energy = state.MaxEnergy;

                    Vector3 earthbreakerForward = -player.GlobalBasis.Z;
                    player.LookAt(player.GlobalPosition + earthbreakerForward, Vector3.Up);
                    earthbreakerForward = -player.GlobalBasis.Z;
                    verdantGuardian.GlobalPosition =
                        player.GlobalPosition + earthbreakerForward * 4.2f;
                    verdantGuardian.Velocity = Vector3.Zero;
                    await ToSignal(GetTree(), SceneTree.SignalName.PhysicsFrame);
                    verdantGuardian.GlobalPosition =
                        player.GlobalPosition + earthbreakerForward * 4.2f;

                    Vector3 shockwaveCenter =
                        player.GlobalPosition + earthbreakerForward * earthbreaker.ForwardOffset;
                    shockwaveCenter.Y =
                        player.GlobalPosition.Y + AbilityTuning.GroundShockwaveHeightOffset;
                    guardianShockwaveDistance =
                        verdantGuardian.GlobalPosition.DistanceTo(shockwaveCenter);
                    guardianInShockwave = verdantGuardian.IsInGroup("enemies") &&
                        guardianShockwaveDistance <= earthbreaker.Radius;
                    energyBeforeEarthbreaker = state.Energy;
                    guardianHealthBeforeEarthbreaker = verdantGuardian.Health;
                    earthbreakerCast = combat.CastAbility("earthbreaker");
                    energyAfterEarthbreaker = state.Energy;
                    guardianHealthAfterEarthbreaker = verdantGuardian.Health;
                    earthbreakerDamagedBoss = earthbreakerCast &&
                        guardianInShockwave &&
                        energyAfterEarthbreaker < energyBeforeEarthbreaker &&
                        guardianHealthAfterEarthbreaker < guardianHealthBeforeEarthbreaker;

                    float secondThreshold =
                        verdantGuardian.Definition?.SecondPhaseThreshold ?? .68f;
                    float secondTargetFraction = Math.Clamp(secondThreshold - .05f, .1f, .9f);
                    float damageToSecondPhase = Math.Max(
                        0f, verdantGuardian.Health -
                        verdantGuardian.MaxHealth * secondTargetFraction) + .25f;
                    verdantGuardian.TakeDamage(damageToSecondPhase, player.GlobalPosition);
                    bossSecondHealthFraction = verdantGuardian.HealthFraction;
                    secondTransitionRoot = GetTree().Root.FindChild(
                        "BossSecondPhaseTransition", true, false);
                    secondPhaseVfxComplete = secondTransitionRoot is not null &&
                        FindDescendants<MeshInstance3D>(secondTransitionRoot)
                            .Any(mesh => mesh.Name == "PhaseWavePrimaryRing" && mesh.Mesh is TorusMesh) &&
                        FindDescendants<GpuParticles3D>(secondTransitionRoot)
                            .Any(particles => particles.Name == "PhaseRiftSparkBurst");
                    bossSecondPhaseAccepted = verdantGuardian.CurrentPhase == 2 &&
                        !verdantGuardian.IsDefeated && verdantGuardian.Health > 0f &&
                        secondPhaseVfxComplete;

                    float finalThreshold =
                        verdantGuardian.Definition?.FinalPhaseThreshold ?? .32f;
                    float finalTargetFraction = Math.Clamp(finalThreshold - .04f, .05f, .85f);
                    float damageToThirdPhase = Math.Max(
                        0f, verdantGuardian.Health -
                        verdantGuardian.MaxHealth * finalTargetFraction) + .25f;
                    verdantGuardian.TakeDamage(damageToThirdPhase, player.GlobalPosition);
                    bossThirdHealthFraction = verdantGuardian.HealthFraction;
                    finalTransitionRoot = GetTree().Root.FindChild(
                        "BossFinalPhaseTransition", true, false);
                    thirdPhaseVfxComplete = finalTransitionRoot is not null &&
                        FindDescendants<MeshInstance3D>(finalTransitionRoot)
                            .Any(mesh => mesh.Name == "PhaseWavePrimaryRing" && mesh.Mesh is TorusMesh) &&
                        FindDescendants<GpuParticles3D>(finalTransitionRoot)
                            .Any(particles => particles.Name == "PhaseRiftSparkBurst");
                    bossThirdPhaseAccepted = verdantGuardian.CurrentPhase == 3 &&
                        !verdantGuardian.IsDefeated && verdantGuardian.Health > 0f &&
                        thirdPhaseVfxComplete;
                }

                GD.Print($"[EOTR][VERTICAL_SLICE_EARTHBREAKER] ability=earthbreaker; " +
                    $"cast={earthbreakerCast}; inGroup={verdantGuardian?.IsInGroup("enemies") ?? false}; " +
                    $"inArea={guardianInShockwave}; distance={guardianShockwaveDistance:0.00}; " +
                    $"energy={energyBeforeEarthbreaker:0.0}->{energyAfterEarthbreaker:0.0}; " +
                    $"bossHealth={guardianHealthBeforeEarthbreaker:0.0}->{guardianHealthAfterEarthbreaker:0.0}; " +
                    $"accepted={earthbreakerDamagedBoss}.");
                GD.Print($"[EOTR][VERTICAL_SLICE_BOSS_PHASES] boss={verdantGuardian?.BossId ?? "missing"}; " +
                    $"phase={verdantGuardian?.CurrentPhase ?? 0}; " +
                    $"phase2Health={bossSecondHealthFraction:P1}; phase2Vfx={secondPhaseVfxComplete}; " +
                    $"phase2Accepted={bossSecondPhaseAccepted}; " +
                    $"phase3Health={bossThirdHealthFraction:P1}; phase3Vfx={thirdPhaseVfxComplete}; " +
                    $"phase3Accepted={bossThirdPhaseAccepted}.");

                // Both phase effects are short-lived and must release their
                // temporary nodes before this smoke test exits its owning scene.
                for (int frame = 0; frame < 120; frame++)
                {
                    bool secondAlive = secondTransitionRoot is not null &&
                        GodotObject.IsInstanceValid(secondTransitionRoot);
                    bool finalAlive = finalTransitionRoot is not null &&
                        GodotObject.IsInstanceValid(finalTransitionRoot);
                    if (!secondAlive && !finalAlive)
                        break;
                    await ToSignal(GetTree(), SceneTree.SignalName.ProcessFrame);
                }
                bossTransitionVfxReleased =
                    (secondTransitionRoot is null || !GodotObject.IsInstanceValid(secondTransitionRoot)) &&
                    (finalTransitionRoot is null || !GodotObject.IsInstanceValid(finalTransitionRoot));

                // Open the first real imported NPC dialogue session, prove its
                // pause-safe presentation is active, then close and restore gameplay.
                NpcDialogueController? dialogueNpc = FindDescendants<NpcDialogueController>(activeWorld)
                    .FirstOrDefault(npc => npc.NpcId == "npc.mira" &&
                        npc.HasOriginalActorVisual);
                bool dialogueTreeWasPaused = GetTree().Paused;
                bool dialogueCanInteract = dialogueNpc?.CanInteract(player) == true;
                bool dialogueOpened = dialogueNpc is not null && dialogueNpc.Interact(player);
                bool dialoguePresented = dialogueOpened &&
                    dialogueNpc!.IsDialogueActive && GetTree().Paused;
                if (dialogueOpened && dialogueNpc is not null)
                    dialogueNpc.CloseDialogue();
                npcDialogueOpenedAndClosed = dialoguePresented &&
                    dialogueNpc is not null && !dialogueNpc.IsDialogueActive &&
                    !GetTree().Paused;
                GD.Print($"[EOTR][VERTICAL_SLICE_DIALOGUE] npc={dialogueNpc?.NpcId ?? "missing"}; " +
                    $"treePausedBefore={dialogueTreeWasPaused}; canInteract={dialogueCanInteract}; " +
                    $"opened={dialogueOpened}; presented={dialoguePresented}; " +
                    $"activeAfter={dialogueNpc?.IsDialogueActive ?? false}; " +
                    $"treePausedAfter={GetTree().Paused}; accepted={npcDialogueOpenedAndClosed}.");
                // Let the previous NPC dialogue CanvasLayer complete deferred
                // deletion before opening the next real speaker session.
                await ToSignal(GetTree(), SceneTree.SignalName.ProcessFrame);
                await ToSignal(GetTree(), SceneTree.SignalName.ProcessFrame);

                // Complete Alen's chapter quest in the isolated in-memory session,
                // then walk the real branching dialogue UI to its permanent choice.
                // Selecting the option must save the decision and rebuild the
                // Verdant Reach landmark through the live world-choice event.
                const string alenQuestId = "quest.verdant.roots_that_remember";
                const string alenChoiceId = "choice.verdant.root_memory";
                world.PersistentFlags.Remove("story.alen.rootbound_herbs");
                quests.ActiveQuests.Remove(alenQuestId);
                quests.CompletedQuests.Add(alenQuestId);
                quests.StoryChoices.Remove(alenChoiceId);

                NpcDialogueController? alen = FindDescendants<NpcDialogueController>(activeWorld)
                    .FirstOrDefault(npc => npc.NpcId == "npc.verdant.alen" &&
                        npc.HasOriginalActorVisual);
                bool alenCanInteract = alen?.CanInteract(player) == true;
                bool alenDialogueOpened = alen is not null && alen.Interact(player);
                CanvasLayer? alenDialogueLayer = alenDialogueOpened && alen is not null
                    ? GetTree().Root.GetChildren().OfType<CanvasLayer>()
                        .FirstOrDefault(layer =>
                            layer.HasMeta("eotr_dialogue_npc_id") &&
                            layer.GetMeta("eotr_dialogue_npc_id").AsString() == alen.NpcId)
                    : null;
                // A completed chapter quest deliberately shows the NPC's
                // authored completion dialogue before offering its permanent
                // campaign decision. Advance that real dialogue sequence rather
                // than replaying the first-encounter quest promise node.
                bool completionDialogueAdvanced = false;
                // Godot sanitizes periods in Node.Name into underscores when
                // assigning a Button name; match the actual runtime node identity.
                const string preserveButtonName =
                    "CampaignChoice_choice_verdant_root_memory_preserve_roots";
                if (alenDialogueLayer is not null && alenDialogueOpened)
                {
                    for (int frame = 0; frame < 24; frame++)
                    {
                        Button[] visibleButtons = FindDescendants<Button>(alenDialogueLayer)
                            .Where(button => button.Visible)
                            .ToArray();
                        Label? currentLine = FindDescendants<Label>(alenDialogueLayer)
                            .FirstOrDefault(label => label.Name == "DialogueLine");
                        GD.Print($"[EOTR][ALEN_DIALOGUE_STEP] frame={frame}; " +
                            $"line='{currentLine?.Text ?? "<missing>"}'; " +
                            $"visibleCharacters={currentLine?.VisibleCharacters ?? -1}; " +
                            $"buttons={string.Join("|", visibleButtons.Select(button => button.Name + ":" + button.Text))}.");

                        Button? preserveButton = visibleButtons.FirstOrDefault(button =>
                            button.Name == preserveButtonName);
                        if (preserveButton is not null)
                        {
                            campaignChoicePresented = true;
                            preserveButton.EmitSignal(BaseButton.SignalName.Pressed);
                            await ToSignal(GetTree(), SceneTree.SignalName.ProcessFrame);
                            break;
                        }

                        Button? continueButton = visibleButtons.FirstOrDefault(button =>
                            button.Text is "التالي" or "Next" or "متابعة" or "Continue");
                        if (continueButton is null)
                            break;

                        continueButton.EmitSignal(BaseButton.SignalName.Pressed);
                        completionDialogueAdvanced = true;
                        await ToSignal(GetTree(), SceneTree.SignalName.ProcessFrame);
                    }
                }

                campaignChoiceRecorded = quests.StoryChoices.TryGetValue(
                    alenChoiceId, out string? recordedAlenOption) &&
                    recordedAlenOption == "preserve_roots";
                NarrativeChoiceDefinition? alenChoice = NarrativeChoiceCatalog.Choices
                    .FirstOrDefault(choice => choice.Id == alenChoiceId);
                bool englishChoice = LocaleService.Instance.CurrentLocale == "en";
                string expectedAlenAftermath = alenChoice is null
                    ? ""
                    : englishChoice
                        ? alenChoice.First.AftermathEn
                        : alenChoice.First.AftermathAr;
                Label? alenDialogueLine = alenDialogueLayer is null
                    ? null
                    : FindDescendants<Label>(alenDialogueLayer)
                        .FirstOrDefault(label => label.Name == "DialogueLine");
                campaignChoiceAftermathPresented = campaignChoiceRecorded &&
                    alenDialogueLine is not null &&
                    alenDialogueLine.Text == expectedAlenAftermath;

                if (alenDialogueLayer is not null && campaignChoiceRecorded)
                {
                    Button? closeChoiceButton = FindDescendants<Button>(alenDialogueLayer)
                        .FirstOrDefault(button => button.Visible &&
                            (button.Text is "إغلاق" or "Close"));
                    if (closeChoiceButton is not null)
                        closeChoiceButton.EmitSignal(BaseButton.SignalName.Pressed);
                    await ToSignal(GetTree(), SceneTree.SignalName.ProcessFrame);
                }

                if (alen is not null && alen.IsDialogueActive)
                    alen.CloseDialogue();
                campaignChoiceDialogueClosed = alenDialogueOpened &&
                    alen is not null && !alen.IsDialogueActive && !GetTree().Paused;

                Node? alenLandmark = activeWorld.GetNodeOrNull<Node>(
                    "CampaignChoiceLandmark_verdant_reach");
                campaignChoiceLandmarkApplied = campaignChoiceRecorded &&
                    alenLandmark is not null &&
                    FindDescendants<MeshInstance3D>(alenLandmark).Count() >= 7 &&
                    alenLandmark.GetNodeOrNull<MeshInstance3D>("EnergyRing") is not null;

                GD.Print($"[EOTR][VERTICAL_SLICE_CAMPAIGN_CHOICE] npc={alen?.NpcId ?? "missing"}; " +
                    $"canInteract={alenCanInteract}; opened={alenDialogueOpened}; " +
                    $"completionDialogueAdvanced={completionDialogueAdvanced}; presented={campaignChoicePresented}; " +
                    $"recorded={campaignChoiceRecorded}; aftermath={campaignChoiceAftermathPresented}; " +
                    $"dialogueClosed={campaignChoiceDialogueClosed}; " +
                    $"landmark={campaignChoiceLandmarkApplied}; paused={GetTree().Paused}.");

                // Exercise the real merchant -> ShopService path and verify pause
                // restoration, rather than merely counting a populated shopkeeper.
                ShopkeeperInteractable? merchant = FindDescendants<ShopkeeperInteractable>(activeWorld)
                    .FirstOrDefault(shopkeeper => shopkeeper.HasOriginalActorVisual &&
                        shopkeeper.HasCompleteShopAnimationLibrary);
                bool shopTreeWasPaused = GetTree().Paused;
                World.AmbientMerchantRoutineBehaviour? merchantRoutine = merchant is null
                    ? null
                    : FindDescendants<World.AmbientMerchantRoutineBehaviour>(merchant).FirstOrDefault();
                bool merchantRoutineReady = merchantRoutine is not null &&
                    merchantRoutine.HasFourPeriodRoutes &&
                    merchantRoutine.HasNavigationAgent &&
                    merchantRoutine.UsesDynamicAvoidance;
                bool merchantCanInteract = merchant?.CanInteract(player) == true;
                bool shopOpened = merchant is not null && merchant.Interact(player);
                bool shopPresented = shopOpened &&
                    ShopService.Instance.IsOpen && GetTree().Paused;
                if (shopOpened)
                    await ToSignal(GetTree(), SceneTree.SignalName.PhysicsFrame);
                bool merchantRoutinePausesWhileTrading = shopOpened &&
                    merchant is not null && merchant.IsAmbientRoutinePaused &&
                    merchantRoutine is not null && !merchantRoutine.IsMoving;
                if (shopOpened)
                    ShopService.Instance.CloseShop();
                // ProcessFrame is emitted immediately before node _Process.
                // Wait until ShopkeeperInteractable has observed the closed
                // ShopService and cleared its short-lived _talking state.
                for (int frame = 0; frame < 4 && merchant is not null &&
                    GodotObject.IsInstanceValid(merchant) && merchant.IsAmbientRoutinePaused; frame++)
                    await ToSignal(GetTree(), SceneTree.SignalName.ProcessFrame);
                bool merchantRoutineResumesAfterTrading = merchant is not null &&
                    GodotObject.IsInstanceValid(merchant) &&
                    merchantRoutine is not null && GodotObject.IsInstanceValid(merchantRoutine) &&
                    !merchant.IsAmbientRoutinePaused && !ShopService.Instance.IsOpen &&
                    merchantRoutine.HasNavigationAgent;
                merchantShopOpenedAndClosed = shopPresented &&
                    merchantRoutineReady && merchantRoutinePausesWhileTrading &&
                    merchantRoutineResumesAfterTrading &&
                    !ShopService.Instance.IsOpen && !GetTree().Paused;
                GD.Print($"[EOTR][VERTICAL_SLICE_SHOP] merchant={merchant?.MerchantId ?? "missing"}; " +
                    $"treePausedBefore={shopTreeWasPaused}; canInteract={merchantCanInteract}; " +
                    $"routineReady={merchantRoutineReady}; routinePausedWhileTrading={merchantRoutinePausesWhileTrading}; " +
                    $"routineResumedAfterTrading={merchantRoutineResumesAfterTrading}; " +
                    $"routineHasNavigation={merchantRoutine?.HasNavigationAgent ?? false}; " +
                    $"routineAvoidance={merchantRoutine?.UsesDynamicAvoidance ?? false}; " +
                    $"merchantPausedAfter={merchant?.IsAmbientRoutinePaused ?? true}; " +
                    $"opened={shopOpened}; presented={shopPresented}; " +
                    $"shopOpenAfter={ShopService.Instance.IsOpen}; treePausedAfter={GetTree().Paused}; " +
                    $"accepted={merchantShopOpenedAndClosed}.");
            }

            bool gameplayLoopAccepted = transformationCommitted &&
                meleeAttackLanded && secondWeaponAttackLanded &&
                earthbreakerDamagedBoss && bossSecondPhaseAccepted &&
                bossThirdPhaseAccepted && bossTransitionVfxReleased &&
                npcDialogueOpenedAndClosed && campaignChoicePresented &&
                campaignChoiceRecorded && campaignChoiceAftermathPresented &&
                campaignChoiceDialogueClosed && campaignChoiceLandmarkApplied &&
                merchantShopOpenedAndClosed;
            sceneReady &= gameplayLoopAccepted;

            if (gameplay is not null)
                gameplayNodeAudit = FindDescendants<Node>(gameplay)
                    .Select(node =>
                    {
                        Node? parent = node.GetParent();
                        return (
                            Id: node.GetInstanceId(),
                            Type: node.GetType().Name,
                            Name: node.Name.ToString(),
                            Parent: parent is null ? "<none>" : $"{parent.GetType().Name}/{parent.Name}",
                            ParentId: parent?.GetInstanceId() ?? 0UL,
                            Owner: node.Owner is null ? "<none>" : $"{node.Owner.GetType().Name}/{node.Owner.Name}",
                            OwnerId: node.Owner?.GetInstanceId() ?? 0UL,
                            Path: node.IsInsideTree() ? node.GetPath().ToString() : "<outside-tree>");
                    })
                    .ToArray();

            GD.Print($"[EOTR][VERTICAL_SLICE] region={loader.ActiveRegionId}; " +
                $"environmentReady={activeWorld?.EnvironmentReady ?? false}; " +
                $"worldMeshes={worldMeshes.Length}; heroMeshes={heroMeshes.Length}; " +
                $"heroRig={originalHeroReady}; enemies={enemyCount}; bosses={bossCount}; " +
                $"npcs={npcCount}; shopkeepers={shopkeeperCount}; " +
                $"interactables={interactableCount}; mobileControls={mobileControls is not null}; " +
                $"music={AudioManager.Instance.CurrentMusicState}; " +
                $"transform={transformationCommitted}; spearHit={meleeAttackLanded}; " +
                $"greatswordHit={secondWeaponAttackLanded}; earthbreaker={earthbreakerDamagedBoss}; " +
                $"bossPhase2={bossSecondPhaseAccepted}; bossPhase3={bossThirdPhaseAccepted}; " +
                $"bossFxReleased={bossTransitionVfxReleased}; " +
                $"dialogue={npcDialogueOpenedAndClosed}; campaignChoice={campaignChoicePresented}/" +
                $"{campaignChoiceRecorded}/{campaignChoiceAftermathPresented}/" +
                $"{campaignChoiceDialogueClosed}; campaignLandmark={campaignChoiceLandmarkApplied}; " +
                $"shop={merchantShopOpenedAndClosed}; " +
                $"accepted={sceneReady}.");
            sliceAccepted = sceneReady;
        }
        catch (Exception exception)
        {
            GD.PushError("[EOTR][VERTICAL_SLICE] Gameplay smoke test threw: " + exception);
            sliceAccepted = false;
        }
        finally
        {
            if (gameplay is not null &&
                GodotObject.IsInstanceValid(gameplay) &&
                gameplay.IsInsideTree())
                gameplay.QueueFree();

            // Wait for player, HUD, regional worker jobs, navigation and Jolt
            // teardown before restoring persistent in-memory service snapshots.
            for (int frame = 0; frame < 30 &&
                gameplayNodeAudit.Any(node => GodotObject.IsInstanceIdValid(node.Id)); frame++)
                await ToSignal(GetTree(), SceneTree.SignalName.ProcessFrame);

            var survivingGameplayNodes = gameplayNodeAudit
                .Where(node => GodotObject.IsInstanceIdValid(node.Id))
                .ToArray();
            GD.Print($"[EOTR][VERTICAL_SLICE_TEARDOWN] nodes={gameplayNodeAudit.Length}; " +
                $"remaining={survivingGameplayNodes.Length}.");
            foreach (var survivor in survivingGameplayNodes)
                GD.PushWarning($"[EOTR][VERTICAL_SLICE_SURVIVOR] id={survivor.Id}; " +
                    $"type={survivor.Type}; name={survivor.Name}; " +
                    $"parent={survivor.Parent}#{survivor.ParentId}; " +
                    $"parentValid={GodotObject.IsInstanceIdValid(survivor.ParentId)}; " +
                    $"owner={survivor.Owner}#{survivor.OwnerId}; " +
                    $"ownerValid={GodotObject.IsInstanceIdValid(survivor.OwnerId)}; path={survivor.Path}.");
            sceneReleased = survivingGameplayNodes.Length == 0;

            world.Restore(worldBefore);
            quests.Restore(questsBefore);
            persistent.Restore(persistentBefore);
            state.Restore(stateBefore);
            // The real campaign choice grants currency, XP and inventory items.
            // Keep that reward inside this isolated vertical-slice fixture so
            // later crafting/shop tests and the user's live in-memory profile
            // always begin from the exact captured inventory/skill state.
            InventoryService.Instance.Restore(inventoryBefore);
            ProgressionService.Instance.Restore(progressionBefore);
            AudioManager.Instance.SetRegion(state.CurrentRegion);
            AudioManager.Instance.SetMusicState(musicBefore, .4f);
            Engine.MaxFps = maxFpsBefore;
            Engine.TimeScale = timeScaleBefore;
            GetTree().Paused = pausedBefore;
        }

        Check(transformationCommitted && meleeAttackLanded &&
            npcDialogueOpenedAndClosed && merchantShopOpenedAndClosed,
            "integrated_vertical_slice_completes_transform_melee_hit_npc_dialogue_and_merchant_shop_loops");
        Check(secondWeaponAttackLanded && earthbreakerDamagedBoss &&
            bossSecondPhaseAccepted && bossThirdPhaseAccepted && bossTransitionVfxReleased,
            "integrated_vertical_slice_tests_greatsword_earthbreaker_and_two_boss_phase_transitions");
        Check(campaignChoicePresented && campaignChoiceRecorded &&
            campaignChoiceAftermathPresented && campaignChoiceDialogueClosed &&
            campaignChoiceLandmarkApplied,
            "integrated_campaign_choice_flows_through_alen_dialogue_and_updates_verdant_landmark");
        Check(sceneReleased,
            "gameplay_vertical_slice_releases_player_hud_population_navigation_and_region_nodes");
        return sliceAccepted && sceneReleased;
    }

    private async Task<bool> TestCinematicMainMenuScene()
    {
        PackedScene? packed = LoadUncachedTestScene("res://scenes/main_menu.tscn");
        if (packed is null)
        {
            GD.PushError("[EOTR][MENU_STAGE] Main menu PackedScene is missing.");
            return false;
        }

        Node? instance = packed.Instantiate();
        if (instance is not UI.MainMenuBackdrop backdrop)
        {
            instance?.Free();
            GD.PushError("[EOTR][MENU_STAGE] Main menu root does not use the original cinematic backdrop.");
            return false;
        }

        AddChild(backdrop);
        bool menuSceneAccepted = false;
        ulong[] menuSceneNodeIds = [];
        try
        {
            // Let the scene and its original FBX actors enter the tree, bind the
            // hero AnimationTree and complete the first menu-frame warm-up.
            for (int frame = 0; frame < 4; frame++)
                await ToSignal(GetTree(), SceneTree.SignalName.ProcessFrame);

            menuSceneNodeIds = FindDescendants<Node>(backdrop)
                .Select(node => node.GetInstanceId())
                .ToArray();
            Node3D? originalWorld = backdrop.GetNodeOrNull<Node3D>(
                "OriginalVerdantReachMenuEnvironment");
            Node3D? originalHero = backdrop.GetNodeOrNull<Node3D>(
                "OriginalRiftAwakeningHero");
            Camera3D? camera = FindDescendants<Camera3D>(backdrop).FirstOrDefault();
            WorldEnvironment? environment =
                FindDescendants<WorldEnvironment>(backdrop).FirstOrDefault();
            GpuParticles3D? motes = backdrop.GetNodeOrNull<GpuParticles3D>(
                "AetherForestMotes");
            Actors.HeroAnimationDriver? heroDriver = backdrop.GetNodeOrNull<Actors.HeroAnimationDriver>(
                "MenuHeroAnimationDriver");
            Control? menuUi = backdrop.GetNodeOrNull<Control>("CanvasLayer/MenuUI");

            MeshInstance3D[] worldMeshes = originalWorld is null
                ? []
                : FindDescendants<MeshInstance3D>(originalWorld)
                    .Where(mesh => mesh.Mesh is not null && mesh.Mesh.GetSurfaceCount() > 0)
                    .ToArray();
            MeshInstance3D[] heroMeshes = originalHero is null
                ? []
                : FindDescendants<MeshInstance3D>(originalHero)
                    .Where(mesh => mesh.Mesh is not null && mesh.Mesh.GetSurfaceCount() > 0)
                    .ToArray();
            bool heroIsOriginalRig = heroMeshes.Length > 0 &&
                heroMeshes.Any(mesh => mesh.Skin is not null) &&
                FindDescendants<Skeleton3D>(originalHero!).Any() &&
                FindDescendants<AnimationPlayer>(originalHero!).Any();

            string[] requiredButtons =
            [
                "continue", "new_game", "load", "save_slot",
                "settings", "language", "credits", "exit"
            ];
            Dictionary<string, Button> buttons = menuUi is null
                ? new(StringComparer.Ordinal)
                : FindDescendants<Button>(menuUi)
                    .ToDictionary(button => button.Name.ToString(), StringComparer.Ordinal);
            bool controlsComplete = menuUi is not null &&
                requiredButtons.All(buttons.ContainsKey) &&
                FindDescendants<Label>(menuUi).Any(label => label.Name == "GameTitle") &&
                FindDescendants<Label>(menuUi).Any(label => label.Name == "Subtitle");

            int sourceOrbs = FindDescendants<MeshInstance3D>(backdrop)
                .Count(mesh => mesh.Name.ToString().StartsWith(
                    "AncientSourceOrb_", StringComparison.Ordinal));
            bool filmicEnvironmentReady = environment?.Environment is Godot.Environment activeEnvironment &&
                activeEnvironment.FogEnabled &&
                activeEnvironment.GlowEnabled &&
                activeEnvironment.TonemapMode == Godot.Environment.ToneMapper.Filmic;
            bool filmicStageReady =
                originalWorld is not null && worldMeshes.Length > 0 &&
                originalHero is not null && heroIsOriginalRig &&
                camera is not null && camera.Current &&
                filmicEnvironmentReady &&
                sourceOrbs == 5 &&
                motes is not null && motes.Emitting && motes.Amount == 54;
            bool heroAnimationBound = heroDriver is not null &&
                heroDriver.AnimationStateCount >= 20 &&
                !string.IsNullOrWhiteSpace(heroDriver.CurrentAnimationState);
            bool assetsAvailable = UI.MainMenuBackdrop.HasCinematicMenuAssets();
            bool menuMusicSelected = AudioManager.Instance.CurrentMusicState == "menu";

            GD.Print($"[EOTR][MENU_STAGE] originalWorldMeshes={worldMeshes.Length}; " +
                $"originalHeroMeshes={heroMeshes.Length}; heroRig={heroIsOriginalRig}; " +
                $"animationStates={heroDriver?.AnimationStateCount ?? 0}; " +
                $"cameraCurrent={camera?.Current ?? false}; sourceOrbs={sourceOrbs}; " +
                $"motes={motes?.Amount ?? 0}; buttons={buttons.Count}; " +
                $"music={AudioManager.Instance.CurrentMusicState}.");

            menuSceneAccepted = assetsAvailable && filmicStageReady && heroAnimationBound &&
                controlsComplete && menuMusicSelected;
        }
        finally
        {
            if (GodotObject.IsInstanceValid(backdrop) && backdrop.IsInsideTree())
                backdrop.QueueFree();
            await ToSignal(GetTree(), SceneTree.SignalName.ProcessFrame);
            await ToSignal(GetTree(), SceneTree.SignalName.PhysicsFrame);
            await ToSignal(GetTree(), SceneTree.SignalName.ProcessFrame);
            int remainingMenuNodes = menuSceneNodeIds.Count(GodotObject.IsInstanceIdValid);
            GD.Print($"[EOTR][MENU_STAGE_TEARDOWN] nodes={menuSceneNodeIds.Length}; " +
                $"remaining={remainingMenuNodes}.");
            Check(remainingMenuNodes == 0,
                "cinematic_main_menu_releases_original_world_hero_camera_and_ui_scene_nodes");
        }

        return menuSceneAccepted;
    }

    private async Task<bool> TestOpeningCinematicScene()
    {
        PackedScene? packed = LoadUncachedTestScene("res://scenes/opening_cinematic.tscn");
        if (packed is null)
        {
            GD.PushError("[EOTR][OPENING] Opening cinematic PackedScene is missing.");
            return false;
        }

        Node? instance = packed.Instantiate();
        if (instance is not UI.OpeningCinematic cinematic)
        {
            instance?.Free();
            GD.PushError("[EOTR][OPENING] Opening scene root is not the cinematic director.");
            return false;
        }

        AddChild(cinematic);
        ulong[] nodeIds = [];
        bool accepted = false;
        try
        {
            for (int frame = 0; frame < 5; frame++)
                await ToSignal(GetTree(), SceneTree.SignalName.ProcessFrame);

            nodeIds = FindDescendants<Node>(cinematic)
                .Select(node => node.GetInstanceId())
                .ToArray();

            MeshInstance3D[] meshes = FindDescendants<MeshInstance3D>(cinematic).ToArray();
            MeshInstance3D? portal = meshes.FirstOrDefault(mesh =>
                mesh.Name == "CinematicRiftPortal");
            MeshInstance3D? rim = meshes.FirstOrDefault(mesh =>
                mesh.Name == "CinematicRiftOuterRim");
            OmniLight3D? pulseLight = FindDescendants<OmniLight3D>(cinematic)
                .FirstOrDefault(light => light.Name == "CinematicRiftPulseLight");
            ShaderMaterial? portalMaterial = portal?.MaterialOverride as ShaderMaterial;
            Node3D? originalWorld = FindDescendants<Node3D>(cinematic)
                .FirstOrDefault(node => node.Name == "OriginalVerdantReach");
            Node3D? originalHero = FindDescendants<Node3D>(cinematic)
                .FirstOrDefault(node => node.Name == "OriginalHeroOpeningRig");
            GpuParticles3D? motes = FindDescendants<GpuParticles3D>(cinematic)
                .FirstOrDefault(particles => particles.Name == "AetherMotes");

            bool originalHeroRig = originalHero is not null &&
                FindDescendants<MeshInstance3D>(originalHero)
                    .Any(mesh => mesh.Mesh is not null && mesh.Skin is not null) &&
                FindDescendants<Skeleton3D>(originalHero).Any() &&
                FindDescendants<AnimationPlayer>(originalHero).Any();
            bool riftStageReady = portal is not null &&
                portal.Mesh is PlaneMesh &&
                portalMaterial?.Shader?.ResourcePath == "res://shaders/eotr_rift_portal.gdshader" &&
                rim is not null && pulseLight is not null &&
                !portal.Visible && !rim.Visible &&
                Mathf.IsZeroApprox(pulseLight.LightEnergy);
            bool worldStageReady = originalWorld is not null &&
                FindDescendants<MeshInstance3D>(originalWorld)
                    .Any(mesh => mesh.Mesh is not null && mesh.Mesh.GetSurfaceCount() > 0);
            bool particleStageReady = motes is not null && motes.Emitting && motes.Amount == 42;

            GD.Print($"[EOTR][OPENING] world={worldStageReady}; heroRig={originalHeroRig}; " +
                $"rift={riftStageReady}; motes={motes?.Amount ?? 0}.");
            accepted = UI.OpeningCinematic.HasOriginalCinematicAssets() &&
                worldStageReady && originalHeroRig && riftStageReady && particleStageReady;
        }
        finally
        {
            if (GodotObject.IsInstanceValid(cinematic) && cinematic.IsInsideTree())
                cinematic.QueueFree();

            await ToSignal(GetTree(), SceneTree.SignalName.ProcessFrame);
            await ToSignal(GetTree(), SceneTree.SignalName.PhysicsFrame);
            await ToSignal(GetTree(), SceneTree.SignalName.ProcessFrame);
            int survivors = nodeIds.Count(GodotObject.IsInstanceIdValid);
            Check(survivors == 0,
                "opening_cinematic_releases_original_world_hero_portal_and_particle_nodes");
        }

        return accepted;
    }

    private async Task<bool> TestMainMenuControllerRuntime()
    {
        LocaleService locale = LocaleService.Instance;
        string previousLocale = locale.CurrentLocale;
        var menu = new EchoesOfTheRift.UI.MainMenuController
        {
            Name = "MainMenuRuntimeAcceptance"
        };
        AddChild(menu);
        try
        {
            await ToSignal(GetTree(), SceneTree.SignalName.ProcessFrame);
            string[] requiredButtons =
            [
                "continue", "new_game", "load", "save_slot",
                "settings", "language", "credits", "exit"
            ];
            Dictionary<string, Button> buttons = FindDescendants<Button>(menu)
                .ToDictionary(button => button.Name.ToString(), StringComparer.Ordinal);
            bool allControlsExist = requiredButtons.All(buttons.ContainsKey) &&
                menu.GetNodeOrNull<Label>("") is null &&
                FindDescendants<Label>(menu).Any(label => label.Name == "GameTitle") &&
                FindDescendants<Label>(menu).Any(label => label.Name == "Subtitle") &&
                FindDescendants<Label>(menu).Any(label => label.Name == "BuildInfo") &&
                buttons["continue"].Disabled == !SaveService.Instance.HasAnySave();
            if (!allControlsExist)
                return false;

            string originalLanguageText = buttons["language"].Text;
            locale.ToggleLanguage();
            await ToSignal(GetTree(), SceneTree.SignalName.ProcessFrame);
            bool languageRefreshWorks =
                locale.CurrentLocale != previousLocale &&
                buttons["language"].Text != originalLanguageText;
            bool localizedLayoutWorks = menu.LayoutDirection ==
                (locale.IsRtl ? Control.LayoutDirectionEnum.Rtl : Control.LayoutDirectionEnum.Ltr);

            locale.ToggleLanguage();
            await ToSignal(GetTree(), SceneTree.SignalName.ProcessFrame);
            return languageRefreshWorks && localizedLayoutWorks &&
                locale.CurrentLocale == previousLocale &&
                buttons["language"].Text == originalLanguageText;
        }
        finally
        {
            if (GodotObject.IsInstanceValid(menu) && menu.IsInsideTree())
                menu.Free();
            if (locale.CurrentLocale != previousLocale)
                locale.SetLanguage(previousLocale);
        }
    }

    private async Task<bool> TestEmbeddedArabicFontAndBidi()
    {
        // The editor pipeline replaces the initial source theme with its final
        // premium mobile theme. Verify the effective theme the game actually uses,
        // not the bootstrap theme that is superseded during import.
        string configuredThemePath =
            ProjectSettings.GetSetting("gui/theme/custom").AsString();
        Theme? theme = GD.Load<Theme>(configuredThemePath);
        FontFile? embeddedArabicFont =
            GD.Load<FontFile>("res://fonts/NotoSansArabic-Variable.ttf");
        Font? font = theme?.DefaultFont;
        if (theme is null || embeddedArabicFont is null || font is null ||
            configuredThemePath != "res://ui/themes/eotr_mobile_theme.tres" ||
            font.GetInstanceId() != embeddedArabicFont.GetInstanceId())
            return false;

        const string arabicSample = "أصداء الصدع — العربية والعراق ١٢٣";
        const string mixedSample = "المستوى 12 — RIFT LEVEL 02";
        string supportedCharacters = font.GetSupportedChars();
        bool arabicGlyphsPresent = arabicSample
            .Where(char.IsLetterOrDigit)
            .All(character => supportedCharacters.Contains(character));
        bool latinAndDigitsPresent = mixedSample
            .Where(char.IsLetterOrDigit)
            .All(character => supportedCharacters.Contains(character));
        Vector2 arabicBounds = font.GetStringSize(
            arabicSample, HorizontalAlignment.Left, -1f, 30);
        Vector2 mixedBounds = font.GetStringSize(
            mixedSample, HorizontalAlignment.Left, -1f, 26);

        LocaleService locale = LocaleService.Instance;
        string previousLocale = locale.CurrentLocale;
        var root = new VBoxContainer
        {
            Name = "NotoArabicBidiAcceptanceRoot",
            Theme = theme
        };
        var label = new Label
        {
            Name = "NotoArabicBidiAcceptanceLabel",
            Text = arabicSample
        };
        var richText = new RichTextLabel
        {
            Name = "NotoArabicBidiAcceptanceRichText",
            Text = arabicSample
        };
        var button = new Button
        {
            Name = "NotoArabicBidiAcceptanceButton",
            Text = arabicSample
        };
        var lineEdit = new LineEdit
        {
            Name = "NotoArabicBidiAcceptanceLineEdit",
            Text = arabicSample
        };
        var textEdit = new TextEdit
        {
            Name = "NotoArabicBidiAcceptanceTextEdit",
            Text = arabicSample
        };
        root.AddChild(label);
        root.AddChild(richText);
        root.AddChild(button);
        root.AddChild(lineEdit);
        root.AddChild(textEdit);
        AddChild(root);
        try
        {
            locale.SetLanguage("ar");
            locale.ApplyDirection(root);
            await ToSignal(GetTree(), SceneTree.SignalName.ProcessFrame);
            bool rtl = new Control[]
            {
                label, richText, button, lineEdit, textEdit
            }.All(control => control.LayoutDirection == Control.LayoutDirectionEnum.Rtl);
            bool rtlText = label.TextDirection == Control.TextDirection.Rtl &&
                richText.TextDirection == Control.TextDirection.Rtl &&
                button.TextDirection == Control.TextDirection.Rtl &&
                lineEdit.TextDirection == Control.TextDirection.Rtl &&
                textEdit.TextDirection == Control.TextDirection.Rtl;
            bool fontApplied = label.GetThemeFont("font").GetInstanceId() == font.GetInstanceId();

            label.Text = mixedSample;
            richText.Text = mixedSample;
            button.Text = mixedSample;
            lineEdit.Text = mixedSample;
            textEdit.Text = mixedSample;
            locale.SetLanguage("en");
            locale.ApplyDirection(root);
            await ToSignal(GetTree(), SceneTree.SignalName.ProcessFrame);
            bool ltr = new Control[]
            {
                label, richText, button, lineEdit, textEdit
            }.All(control => control.LayoutDirection == Control.LayoutDirectionEnum.Ltr);
            bool ltrText = label.TextDirection == Control.TextDirection.Ltr &&
                richText.TextDirection == Control.TextDirection.Ltr &&
                button.TextDirection == Control.TextDirection.Ltr &&
                lineEdit.TextDirection == Control.TextDirection.Ltr &&
                textEdit.TextDirection == Control.TextDirection.Ltr;

            bool customThemeApplied =
                theme.ResourceName == "EOTR Premium Mobile Theme" &&
                theme.DefaultFont?.GetInstanceId() == embeddedArabicFont.GetInstanceId();
            GD.Print($"[EOTR][ARABIC_BIDI] activeTheme={configuredThemePath}; " +
                $"themeName={theme.ResourceName}; embeddedDefaultFont={customThemeApplied}; " +
                $"glyphs={arabicGlyphsPresent}/{latinAndDigitsPresent}; " +
                $"bounds={arabicBounds}/{mixedBounds}; rtl={rtl}/{rtlText}; " +
                $"ltr={ltr}/{ltrText}; fontApplied={fontApplied}; " +
                $"fontId={font.GetInstanceId()}; labelFontId={label.GetThemeFont("font").GetInstanceId()}; " +
                $"layout={label.LayoutDirection}/{richText.LayoutDirection}/{button.LayoutDirection}/" +
                $"{lineEdit.LayoutDirection}/{textEdit.LayoutDirection}; " +
                $"text={label.TextDirection}/{richText.TextDirection}/{button.TextDirection}/" +
                $"{lineEdit.TextDirection}/{textEdit.TextDirection}; theme={customThemeApplied}.");
            return arabicGlyphsPresent && latinAndDigitsPresent &&
                arabicBounds.X > 20f && arabicBounds.Y > 20f &&
                mixedBounds.X > 20f && mixedBounds.Y > 20f &&
                rtl && rtlText && ltr && ltrText && fontApplied && customThemeApplied;
        }
        finally
        {
            locale.SetLanguage(previousLocale);
            if (GodotObject.IsInstanceValid(root) && root.IsInsideTree())
                root.Free();
        }
    }

    private bool TestMobileMultitouchPointerLifecycle()
    {
        var controls = new UI.MobileControls
        {
            Name = "MobileMultitouchAcceptance",
            Size = new Vector2(1000f, 600f)
        };
        AddChild(controls);
        try
        {
            // Finger 1 reserves the left virtual stick.
            controls._Input(new InputEventScreenTouch
            {
                Index = 1,
                Position = new Vector2(130f, 500f),
                Pressed = true
            });
            // Fingers 2 and 3 independently control camera orbit and pinch zoom.
            controls._Input(new InputEventScreenTouch
            {
                Index = 2,
                Position = new Vector2(800f, 300f),
                Pressed = true
            });
            controls._Input(new InputEventScreenTouch
            {
                Index = 3,
                Position = new Vector2(900f, 300f),
                Pressed = true
            });
            bool threeFingerRolesAreIndependent =
                controls.HasMovePointer &&
                controls.HasCameraPointer &&
                controls.HasPinchPointer &&
                controls.ActiveTouchPointerCount == 2;

            controls._Input(new InputEventScreenDrag
            {
                Index = 2,
                Position = new Vector2(790f, 310f),
                Relative = new Vector2(-10f, 10f)
            });
            controls._Input(new InputEventScreenDrag
            {
                Index = 3,
                Position = new Vector2(920f, 330f),
                Relative = new Vector2(20f, 30f)
            });
            bool pinchPositionsAreTracked = controls.ActiveTouchPointerCount == 2;

            controls._Input(new InputEventScreenTouch
            {
                Index = 3,
                Position = new Vector2(920f, 330f),
                Pressed = false
            });
            bool pinchReleaseRetainsCamera =
                !controls.HasPinchPointer && controls.HasCameraPointer &&
                controls.ActiveTouchPointerCount == 1;

            controls._Input(new InputEventScreenTouch
            {
                Index = 4,
                Position = new Vector2(950f, 340f),
                Pressed = true
            });
            bool focusOutClearsEveryPointer = controls.ActiveTouchPointerCount == 2;
            controls._Notification(2017);
            focusOutClearsEveryPointer &= !controls.HasMovePointer &&
                !controls.HasCameraPointer && !controls.HasPinchPointer &&
                controls.ActiveActionPointerCount == 0 &&
                controls.ActiveTouchPointerCount == 0;

            return threeFingerRolesAreIndependent &&
                pinchPositionsAreTracked && pinchReleaseRetainsCamera &&
                focusOutClearsEveryPointer;
        }
        finally
        {
            if (GodotObject.IsInstanceValid(controls) && controls.IsInsideTree())
                controls.Free();
        }
    }

    private bool TestEmptyQuestJournalState()
    {
        QuestService quests = QuestService.Instance;
        Dictionary<string, QuestProgress> previousActive = quests.ActiveQuests;
        HashSet<string> previousCompleted = quests.CompletedQuests;
        Dictionary<string, int> previousSignals = quests.SignalHistory;
        Dictionary<string, string> previousChoices = quests.StoryChoices;
        try
        {
            // Swap only the managed journal collections for this isolated query.
            // Do not restore the complete campaign snapshot or invoke save/autosave
            // services while testing the empty presentation state.
            quests.ActiveQuests = new(StringComparer.Ordinal);
            quests.CompletedQuests = new(StringComparer.Ordinal);
            quests.SignalHistory = new(StringComparer.Ordinal);
            quests.StoryChoices = new(StringComparer.Ordinal);
            IReadOnlyList<string> arabic = quests.GetJournalLines(english: false);
            IReadOnlyList<string> english = quests.GetJournalLines(english: true);
            return arabic.Contains("لا توجد مهام بعد. تحدث مع شخصيات العالم لقبول المهام.") &&
                english.Contains("No quests yet. Speak to the people of the world to accept quests.") &&
                arabic.FirstOrDefault()?.Contains("الحملة الرئيسية") == true &&
                english.FirstOrDefault()?.Contains("MAIN CAMPAIGN") == true &&
                CampaignChapterJournal.Chapters.Count == 5;
        }
        finally
        {
            quests.ActiveQuests = previousActive;
            quests.CompletedQuests = previousCompleted;
            quests.SignalHistory = previousSignals;
            quests.StoryChoices = previousChoices;
        }
    }

    private void StartDetachedNodeAudit(SceneTree tree)
    {
        _nodeAddedAuditCallable = Callable.From<Node>(OnAuditedNodeAdded);
        _nodeRemovedAuditCallable = Callable.From<Node>(OnAuditedNodeRemoved);
        tree.Connect(SceneTree.SignalName.NodeAdded, _nodeAddedAuditCallable);
        tree.Connect(SceneTree.SignalName.NodeRemoved, _nodeRemovedAuditCallable);
    }

    private void OnAuditedNodeAdded(Node node)
    {
        _trackedNodeEntries++;
        _detachedNodeAudit.Remove(node.GetInstanceId());
    }

    private void OnAuditedNodeRemoved(Node node)
    {
        _trackedNodeExits++;
        Node? parent = node.GetParent();
        _detachedNodeAudit[node.GetInstanceId()] =
            $"{node.GetType().Name}:{node.Name}; parent={parent?.GetType().Name ?? "<none>"}/" +
            $"{parent?.Name.ToString() ?? "<none>"}; queued={node.IsQueuedForDeletion()}";
    }

    private void ReportDetachedNodeAudit(SceneTree tree)
    {
        if (tree.IsConnected(SceneTree.SignalName.NodeAdded, _nodeAddedAuditCallable))
            tree.Disconnect(SceneTree.SignalName.NodeAdded, _nodeAddedAuditCallable);
        if (tree.IsConnected(SceneTree.SignalName.NodeRemoved, _nodeRemovedAuditCallable))
            tree.Disconnect(SceneTree.SignalName.NodeRemoved, _nodeRemovedAuditCallable);

        var survivors = _detachedNodeAudit
            .Where(item => GodotObject.IsInstanceIdValid(item.Key))
            .OrderBy(item => item.Key)
            .ToArray();
        GD.Print($"[EOTR][DETACHED_NODE_AUDIT] entered={_trackedNodeEntries}; " +
            $"exited={_trackedNodeExits}; stillValid={survivors.Length}");
        foreach (var survivor in survivors)
            GD.PushWarning($"[EOTR][DETACHED_NODE_SURVIVOR] id={survivor.Key}; {survivor.Value}");
        _detachedNodeAudit.Clear();
    }

    private static bool HasValidInteriorRunePuzzle(Node3D interior)
    {
        WorldInteractable[] runes = FindDescendants<WorldInteractable>(interior)
            .Where(item => item.Kind == WorldInteractable.InteractableKind.RunePedestal)
            .OrderBy(item => item.RuneSequenceIndex)
            .ToArray();
        WorldInteractable? cache = interior.GetNodeOrNull<WorldInteractable>("InteriorRelicCache");
        if (cache is null || runes.Length < 2)
            return false;

        string puzzleId = runes[0].RunePuzzleId;
        int runeCount = runes.Length;
        return !string.IsNullOrWhiteSpace(puzzleId) &&
            runes[0].RuneSequenceLength == runeCount &&
            runes.Select((rune, index) =>
                rune.IsInsideTree() &&
                rune.RunePuzzleId == puzzleId &&
                rune.RuneSequenceLength == runeCount &&
                rune.RuneSequenceIndex == index &&
                rune.Identifier == $"{puzzleId}.step.{index}" &&
                rune.GetNodeOrNull<CollisionShape3D>("RuneInteractionShape")?.Shape is CylinderShape3D)
                .All(valid => valid) &&
            cache.RequiredRunePuzzleId == puzzleId &&
            cache.RequiredRuneCount == runeCount;
    }

    private static string SafeNodePath(Node? node)    {
        return node is not null &&
            GodotObject.IsInstanceValid(node) &&
            node.IsInsideTree()
                ? node.GetPath().ToString()
                : "<outside-tree>";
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
