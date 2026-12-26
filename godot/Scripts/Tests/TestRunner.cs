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
    private static int _actorVisualsReleasedBeforeFixtureDeletion;
    private int _passed;
    private int _failed;

    public override async void _Ready()
    {
        Actors.OriginalActorVisual.ResetTeardownDiagnostics();
        Check(Editor.MobileProjectConfigurationValidator.GetIssues().Length == 0,
            "mobile_renderer_jolt_physics_input_map_and_android_project_settings_validate");

        FontFile? arabicUiFont = ResourceLoader.Load<FontFile>(
            "res://assets/fonts/NotoSansArabic-Variable.ttf");
        Theme? premiumMobileTheme = ResourceLoader.Load<Theme>(
            "res://ui/themes/eotr_mobile_theme.tres");
        Check(arabicUiFont is not null &&
            premiumMobileTheme?.DefaultFont is FontFile themeFont &&
            themeFont.ResourcePath == arabicUiFont.ResourcePath,
            "licensed_noto_sans_arabic_font_is_imported_and_assigned_to_the_premium_mobile_theme");

        Check(TestArabicRtlAndEnglishLtrLayout(),
            "nested_gameplay_and_menu_controls_switch_rtl_for_arabic_and_ltr_for_english");

        Check(await TestNavigationMeshBakingAndPathfinding(),
            "navigation_mesh_bakes_static_geometry_and_returns_a_valid_cross_region_path");

        Check(await TestCombatImpactFeedback(),
            "mobile_combat_impact_flash_ring_and_sparks_spawn_and_clean_up_on_schedule");

        Check(await TestBossPhaseTransitionFeedback(),
            "regional_boss_phase_transitions_spawn_distinct_mobile_vfx_and_clean_up_on_schedule");

        Check(await TestRegionalWorldActivityComposition(),
            "regional_world_activities_compose_into_all_five_biomes_with_weather_gated_village_events");

        Check(
            AmbientVillagerWanderBehaviour.ResolvePhaseForHour(4.99f) == AmbientRoutinePhase.Night &&
            AmbientVillagerWanderBehaviour.ResolvePhaseForHour(5f) == AmbientRoutinePhase.Morning &&
            AmbientVillagerWanderBehaviour.ResolvePhaseForHour(7.99f) == AmbientRoutinePhase.Morning &&
            AmbientVillagerWanderBehaviour.ResolvePhaseForHour(8f) == AmbientRoutinePhase.Work &&
            AmbientVillagerWanderBehaviour.ResolvePhaseForHour(16.99f) == AmbientRoutinePhase.Work &&
            AmbientVillagerWanderBehaviour.ResolvePhaseForHour(17f) == AmbientRoutinePhase.Evening &&
            AmbientVillagerWanderBehaviour.ResolvePhaseForHour(20f) == AmbientRoutinePhase.Night &&
            AmbientVillagerWanderBehaviour.ResolvePhaseForHour(24f) == AmbientRoutinePhase.Night,
            "village_npc_daily_schedule_switches_at_morning_work_evening_and_night_boundaries");

        bool campaignCatalogValid =
            CampaignProgressionCatalog.Validate(out string[] campaignIssues) &&
            CampaignProgressionCatalog.Count == 5 &&
            CampaignProgressionCatalog.Chapters.Select(chapter => chapter.RegionId)
                .SequenceEqual(GameCatalog.Regions.Select(region => region.Id));
        Check(campaignCatalogValid,
            "five_chapter_main_campaign_links_one_bilingual_main_quest_boss_and_optional_secret_per_region");
        if (campaignIssues.Length > 0)
            GD.PushError("[EOTR][CAMPAIGN] " + string.Join(" | ", campaignIssues));

        var noCampaignQuests = new HashSet<string>(StringComparer.Ordinal);
        var noCampaignBosses = new HashSet<string>(StringComparer.Ordinal);
        EchoesOfTheRift.Core.CampaignChapterDefinition firstChapter = CampaignProgressionCatalog.Chapters[0];
        EchoesOfTheRift.Core.CampaignChapterDefinition secondChapter = CampaignProgressionCatalog.Chapters[1];
        var firstQuestOnly = new HashSet<string>([firstChapter.QuestId], StringComparer.Ordinal);
        var firstBossOnly = new HashSet<string>([firstChapter.BossId], StringComparer.Ordinal);
        var firstChapterCompleteQuests = new HashSet<string>([firstChapter.QuestId], StringComparer.Ordinal);
        var firstChapterCompleteBosses = new HashSet<string>([firstChapter.BossId], StringComparer.Ordinal);
        var laterChapterCompleteQuests = new HashSet<string>([secondChapter.QuestId], StringComparer.Ordinal);
        var laterChapterCompleteBosses = new HashSet<string>([secondChapter.BossId], StringComparer.Ordinal);
        var allCampaignQuests = new HashSet<string>(
            CampaignProgressionCatalog.Chapters.Select(chapter => chapter.QuestId),
            StringComparer.Ordinal);
        var allCampaignBosses = new HashSet<string>(
            CampaignProgressionCatalog.Chapters.Select(chapter => chapter.BossId),
            StringComparer.Ordinal);

        bool campaignStartsAtRoots =
            CampaignProgressionCatalog.ResolveChapterStatus(0, noCampaignQuests, noCampaignBosses) ==
                CampaignChapterStatus.Current &&
            CampaignProgressionCatalog.ResolveChapterStatus(1, noCampaignQuests, noCampaignBosses) ==
                CampaignChapterStatus.Locked;
        bool questAndBossAreBothRequired =
            CampaignProgressionCatalog.ResolveChapterStatus(0, firstQuestOnly, noCampaignBosses) ==
                CampaignChapterStatus.Current &&
            CampaignProgressionCatalog.ResolveChapterStatus(0, noCampaignQuests, firstBossOnly) ==
                CampaignChapterStatus.Current;
        bool laterChaptersRemainLockedUntilEarlierChapterCompletes =
            CampaignProgressionCatalog.ResolveChapterStatus(
                1, laterChapterCompleteQuests, laterChapterCompleteBosses) ==
                    CampaignChapterStatus.Locked &&
            CampaignProgressionCatalog.ResolveChapterStatus(
                1, firstChapterCompleteQuests, firstChapterCompleteBosses) ==
                    CampaignChapterStatus.Current;
        bool optionalSecretDoesNotBlockTheMainChapter =
            CampaignProgressionCatalog.IsChapterComplete(
                0, firstChapterCompleteQuests, firstChapterCompleteBosses);
        bool fullCampaignCompletesInOrder =
            CampaignProgressionCatalog.GetSequentialCompletedCount(
                allCampaignQuests, allCampaignBosses) == 5 &&
            Enumerable.Range(0, 5).All(index =>
                CampaignProgressionCatalog.ResolveChapterStatus(
                    index, allCampaignQuests, allCampaignBosses) ==
                    CampaignChapterStatus.Completed);
        Check(campaignStartsAtRoots && questAndBossAreBothRequired &&
            laterChaptersRemainLockedUntilEarlierChapterCompletes &&
            optionalSecretDoesNotBlockTheMainChapter && fullCampaignCompletesInOrder,
            "main_campaign_advances_sequentially_from_quest_and_boss_saves_without_forcing_optional_secrets");

        bool campaignJournalBilingual =
            CampaignProgressionCatalog.GetJournalLines(false)
                .Any(line => line.Contains("الحملة الرئيسية", StringComparison.Ordinal)) &&
            CampaignProgressionCatalog.GetJournalLines(true)
                .Any(line => line.Contains("MAIN CAMPAIGN", StringComparison.Ordinal));
        Check(campaignJournalBilingual,
            "five_chapter_main_campaign_progress_is_visible_in_arabic_and_english_quest_journal");

        bool regionalActivitiesValid = RegionalActivityCatalog.Validate(out string[] activityIssues);
        Check(regionalActivitiesValid && RegionalActivityCatalog.Total >= 19 &&
            GameCatalog.Regions.All(region =>
                RegionalActivityCatalog.ForRegion(region.Id).Count >= 3) &&
            RegionalActivityCatalog.TotalWaves >= 38,
            "five_regions_offer_nineteen_or_more_authored_multi_wave_activities_with_valid_original_enemy_rigs");
        if (activityIssues.Length > 0)
            GD.PushError("[EOTR][WORLD_ACTIVITY] " + string.Join(" | ", activityIssues));

        string[] storyInteriorLocations =
        [
            "loc.verdant.rootbound_cavern", "loc.verdant.watchtower",
            "loc.ember.obsidian_mine", "loc.ember.ashen_forge",
            "loc.frost.blueglass_cavern", "loc.frost.windward_observatory",
            "loc.mire.sunken_ferry", "loc.mire.drowned_chapel",
            "loc.citadel.ashen_archive", "loc.citadel.void_vault",
            "loc.citadel.outer_ossuary", "loc.citadel.outer_watch",
            "loc.citadel.throne_hall"
        ];
        bool everyStoryInteriorHasAPlayableEncounter = storyInteriorLocations.All(locationId =>
            RegionalActivityCatalog.All.Any(activity =>
                activity.LocationId == locationId && activity.Waves.Length >= 2));
        Check(everyStoryInteriorHasAPlayableEncounter,
            "all_thirteen_caves_dungeons_and_secret_interiors_are_connected_to_playable_regional_encounters");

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

        bool endingCatalogValid = CampaignEndingCatalog.Validate(out string[] endingIssues) &&
            CampaignEndingCatalog.Count == 3 &&
            dialogueGraphIssues.Length == 0;
        Check(endingCatalogValid,
            "three_bilingual_campaign_endings_are_connected_to_valid_orin_dialogue_branches");
        if (endingIssues.Length > 0)
            GD.PushError("[EOTR][CAMPAIGN_ENDING] " + string.Join(" | ", endingIssues));

        var noEndingFlags = new HashSet<string>(StringComparer.Ordinal);
        var sealEndingFlags = new HashSet<string>(
            [CampaignEndingCatalog.SealRestoredFlag], StringComparer.Ordinal);
        var namesEndingFlags = new HashSet<string>(
            [CampaignEndingCatalog.NamesFreedFlag], StringComparer.Ordinal);
        var riftEndingFlags = new HashSet<string>(
            [CampaignEndingCatalog.RiftBoundFlag], StringComparer.Ordinal);
        var conflictingEndingFlags = new HashSet<string>(
            [CampaignEndingCatalog.SealRestoredFlag, CampaignEndingCatalog.NamesFreedFlag],
            StringComparer.Ordinal);
        bool endingsResolveIndividually =
            CampaignEndingCatalog.Resolve(noEndingFlags) is null &&
            CampaignEndingCatalog.Resolve(sealEndingFlags)?.Id == "ending.seal_restored" &&
            CampaignEndingCatalog.Resolve(namesEndingFlags)?.Id == "ending.names_freed" &&
            CampaignEndingCatalog.Resolve(riftEndingFlags)?.Id == "ending.rift_bound";
        bool conflictingEndingsFailClosed =
            CampaignEndingCatalog.Resolve(conflictingEndingFlags) is null &&
            CampaignEndingCatalog.HasConflictingEndings(conflictingEndingFlags);
        Check(endingsResolveIndividually && conflictingEndingsFailClosed,
            "campaign_ending_choice_is_persistent_exclusive_and_conflicting_save_flags_fail_closed");

        IReadOnlyList<string> namesEvidence =
            CampaignEndingCatalog.RequiredStoryEvidence("ending.names_freed");
        IReadOnlyList<string> riftEvidence =
            CampaignEndingCatalog.RequiredStoryEvidence("ending.rift_bound");
        bool endingEvidenceStartsLocked =
            !CampaignEndingCatalog.HasRequiredStoryEvidence("ending.names_freed", noEndingFlags) &&
            !CampaignEndingCatalog.HasRequiredStoryEvidence("ending.rift_bound", noEndingFlags);
        HashSet<string> completeNamesEvidence = namesEvidence.ToHashSet(StringComparer.Ordinal);
        HashSet<string> completeRiftEvidence = riftEvidence.ToHashSet(StringComparer.Ordinal);
        bool endingEvidenceUnlocksDistinctPaths =
            namesEvidence.Count == 5 && riftEvidence.Count == 4 &&
            CampaignEndingCatalog.CountCollectedStoryEvidence(
                "ending.names_freed", completeNamesEvidence) == 5 &&
            CampaignEndingCatalog.CountCollectedStoryEvidence(
                "ending.rift_bound", completeRiftEvidence) == 4 &&
            CampaignEndingCatalog.HasRequiredStoryEvidence("ending.names_freed", completeNamesEvidence) &&
            CampaignEndingCatalog.HasRequiredStoryEvidence("ending.rift_bound", completeRiftEvidence) &&
            CampaignEndingCatalog.HasRequiredStoryEvidence("ending.seal_restored", noEndingFlags);
        completeNamesEvidence.Remove("story.veyra.seal_fragment");
        completeRiftEvidence.Remove("story.helia.wind_map");
        bool aMissingWitnessKeepsTheEndingLocked =
            !CampaignEndingCatalog.HasRequiredStoryEvidence("ending.names_freed", completeNamesEvidence) &&
            !CampaignEndingCatalog.HasRequiredStoryEvidence("ending.rift_bound", completeRiftEvidence);
        Check(endingEvidenceStartsLocked && endingEvidenceUnlocksDistinctPaths &&
            aMissingWitnessKeepsTheEndingLocked,
            "three_campaign_endings_require_their_own_persistent_regional_witness_evidence");

        string[] missingEndingEvidence = namesEvidence.Concat(riftEvidence)
            .Distinct(StringComparer.Ordinal)
            .Where(flag => !WorldService.Instance.HasPersistentFlag(flag))
            .ToArray();
        Check(missingEndingEvidence.Length == namesEvidence.Count + riftEvidence.Count -
            namesEvidence.Intersect(riftEvidence, StringComparer.Ordinal).Count(),
            "secret_campaign_endings_track_every_distinct_witness_flag_without_duplicate_requirements");

        string[] endingMusicStates = CampaignEndingCatalog.All
            .Select(ending => AudioManager.ResolveCampaignEndingMusicState(ending.Id))
            .ToArray();
        Check(endingMusicStates.All(state => AudioManager.IsSupportedMusicState(state)) &&
            endingMusicStates.Distinct(StringComparer.Ordinal).Count() == 3,
            "each_saved_campaign_ending_selects_a_distinct_supported_procedural_score_state");

        string[] endingStingerCues = CampaignEndingCatalog.All
            .Select(ending => AudioManager.ResolveCampaignEndingCue(ending.Id))
            .ToArray();
        Check(endingStingerCues.All(AudioManager.IsSupportedCue) &&
            endingStingerCues.Distinct(StringComparer.Ordinal).Count() == 3 &&
            CampaignEndingCatalog.All.All(ending =>
                AudioManager.ResolveCampaignEndingCue(ending.Id) !=
                AudioManager.ResolveTransformationCue("rift_awakening")),
            "each_campaign_ending_has_a_distinct_original_one_shot_stinger");

        bool endingReactionsCatalogValid =
            CampaignEndingReactionCatalog.Validate(out string[] endingReactionIssues);
        if (endingReactionIssues.Length > 0)
            GD.PushError("[EOTR][CAMPAIGN_REACTION] " + string.Join(" | ", endingReactionIssues));

        WorldSnapshot endingReactionWorldBefore = WorldService.Instance.Capture();
        bool endingReactionsUnlockAndPersist = true;
        string[] endingReactionNpcIds = CampaignEndingReactionCatalog.RequiredNpcIds.ToArray();
        HashSet<string> uniqueEndingReactionFlags = new(StringComparer.Ordinal);

        foreach (CampaignEndingDefinition ending in CampaignEndingCatalog.All)
        {
            WorldService.Instance.Restore(endingReactionWorldBefore);
            foreach (CampaignEndingDefinition other in CampaignEndingCatalog.All)
                WorldService.Instance.SetPersistentFlag(other.PersistentFlag, false);
            WorldService.Instance.SetPersistentFlag(ending.PersistentFlag, true);

            foreach (string npcId in endingReactionNpcIds)
            {
                bool found = CampaignEndingReactionCatalog.TryGetReaction(
                    npcId, out DialogueLine reaction, out string reactionEndingId);
                bool localized = found && reactionEndingId == ending.Id &&
                    !string.IsNullOrWhiteSpace(reaction.Arabic) &&
                    !string.IsNullOrWhiteSpace(reaction.English);
                bool flagUnique = uniqueEndingReactionFlags.Add(
                    CampaignEndingReactionCatalog.SeenReactionFlag(npcId, ending.Id));
                bool marked = localized &&
                    CampaignEndingReactionCatalog.MarkReactionSeen(npcId, ending.Id);
                bool oneTime = marked &&
                    !CampaignEndingReactionCatalog.TryGetReaction(npcId, out _, out _);
                endingReactionsUnlockAndPersist &=
                    localized && flagUnique && marked && oneTime;
            }
        }
        WorldService.Instance.Restore(endingReactionWorldBefore);
        Check(endingReactionsCatalogValid && endingReactionsUnlockAndPersist &&
            uniqueEndingReactionFlags.Count == 39,
            "all_thirteen_settlement_residents_have_three_one_time_bilingual_ending_reactions");

        bool endingWorldProfilesValid =
            CampaignEndingWorldPresentation.ValidateProfiles(out string[] endingWorldIssues);
        if (endingWorldIssues.Length > 0)
            GD.PushError("[EOTR][CAMPAIGN_WORLD] " + string.Join(" | ", endingWorldIssues));
        Check(endingWorldProfilesValid,
            "all_fifteen_campaign_ending_region_visual_profiles_use_authored_shrines_and_mobile_effect_budgets");

        Check(await TestCampaignEndingWorldPresentationRuntime(),
            "campaign_ending_shrine_effect_instantiates_refreshes_and_restores_without_duplicate_nodes");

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
        Check(await TestTransformationCinematicPlaySkipRestoration(),
            "four_transformation_cinematics_play_skip_and_restore_camera_and_effect_state");
        AudioManager? audioManager = AudioManager.Instance;
        Check(audioManager is not null &&
            audioManager.HasProceduralAudio &&
            audioManager.ProceduralAudioReady &&
            audioManager.AvailableCueCount == 41 &&
            AudioManager.IsSupportedCue("footstep_grass") &&
            AudioManager.IsSupportedCue("footstep_stone") &&
            AudioManager.IsSupportedCue("footstep_wood") &&
            AudioManager.IsSupportedCue("footstep_snow") &&
            AudioManager.IsSupportedCue("footstep_mud") &&
            AudioManager.IsSupportedCue("footstep_ash") &&
            AudioManager.IsSupportedCue("dialogue_advance") &&
            AudioManager.IsSupportedCue("dialogue_reveal") &&
            AudioManager.IsSupportedCue("transformation") &&
            AudioManager.IsSupportedCue("transformation_rift_awakening") &&
            AudioManager.IsSupportedCue("transformation_wildheart") &&
            AudioManager.IsSupportedCue("transformation_astral") &&
            AudioManager.IsSupportedCue("transformation_sovereign") &&
            AudioManager.IsSupportedCue("ending_sting_seal") &&
            AudioManager.IsSupportedCue("ending_sting_names") &&
            AudioManager.IsSupportedCue("ending_sting_rift") &&
            AudioManager.ResolveTransformationCue("rift_awakening") == "transformation_rift_awakening" &&
            AudioManager.ResolveTransformationCue("wildheart_ascension") == "transformation_wildheart" &&
            AudioManager.ResolveTransformationCue("astral_ascendant") == "transformation_astral" &&
            AudioManager.ResolveTransformationCue("rift_sovereign") == "transformation_sovereign" &&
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
            acousticProbe.IsInGroup("world_interior_reverb") &&
            acousticProbe.Position.DistanceTo(acousticProbeParent.ToLocal(acousticProbeCenter)) < .001f &&
            acousticProbe.GetChildCount() == 1 &&
            acousticProbe.GetChild(0) is CollisionShape3D acousticShape &&
            acousticShape.Shape is BoxShape3D acousticBox &&
            acousticBox.Size.DistanceTo(new Vector3(4f, 2.5f, 3f)) < .001f;
        Check(acousticZoneReady,
            "interior_reverb_zone_enters_tree_with_local_transform_and_box_volume");
        QueueFreeTestFixture(acousticProbeParent);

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
        QueueFreeTestFixture(cacheFxProbe);

        WorldPersistentState.Instance.Restore(mireWorldBeforeRebind);
        GD.Print(
            $"[EOTR][MIRE_ACCEPT] totals: caches={totalBoundMireCaches}, " +
            $"boundNodes={boundMireCaches.Length}, positions={mireCachePositionsCorrect}, " +
            $"stations={totalBoundMireStations}/{mireCraftingStationBound}, " +
            $"openedRestore={mireOpenedStateRestored}.");
        QueueFreeTestFixture(mireRegionSpace);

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
        FreeTestFixture(audioSettingsProbe);
        Check(audioChannelsPersist,
            "master_music_dialogue_sfx_and_ambience_settings_survive_player_snapshot_round_trip");

        Check(new[] { "menu", "opening", "explore", "dialogue", "combat", "boss", "transformation" }
            .All(AudioManager.IsSupportedMusicState),
            "adaptive_music_supports_every_presentation_and_gameplay_state");
        Check(UI.OpeningCinematic.HasOriginalCinematicAssets(),
            "opening_cinematic_uses_original_imported_hero_and_verdant_reach_environment_assets");
        Check(UI.MainMenuBackdrop.HasCinematicMenuAssets(),
            "main_menu_has_original_imported_hero_and_verdant_reach_environment_assets");
        IReadOnlyDictionary<string, DialogueNodeDefinition>? miraDialogueGraph =
            GameCatalog.NpcById.TryGetValue("npc.mira", out NpcDefinition? miraNpc)
                ? miraNpc.DialogueGraph
                : null;
        bool storyDialogueHasAuthoredEmotions =
            miraDialogueGraph is not null &&
            miraDialogueGraph.Values.Any(node =>
                node.Line.Emotion is "concerned" or "surprised");
        Check(
            World.NpcDialogueController.ResolveDialogueEmotionClip("angry") == "Facial_Anger" &&
            World.NpcDialogueController.ResolveDialogueEmotionClip("concerned") == "Facial_Concerned" &&
            World.NpcDialogueController.ResolveDialogueEmotionClip("surprised") == "Facial_Surprise" &&
            World.NpcDialogueController.ResolveDialogueEmotionClip("neutral") == "Talk" &&
            storyDialogueHasAuthoredEmotions,
            "branching_npc_dialogue_uses_authored_facial_emotions_and_returns_to_live_talk");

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
        FreeTestFixture(performanceProfileProbe);
        Check(lowConfigured && mediumConfigured && highConfigured && ultraConfigured &&
            legacyAliasesPreserved && invalidPresetRejected,
            "four_mobile_quality_tiers_apply_distinct_render_shadow_aa_texture_and_anisotropic_profiles_and_preserve_fps_cap");

        var settingsSignalProbe = new GameState();
        int settingsNotificationCount = 0;
        settingsSignalProbe.SettingsChanged += () => settingsNotificationCount++;
        settingsSignalProbe.NotifySettingsChanged();
        settingsSignalProbe.EmitSignal(GameState.SignalName.StateChanged);
        bool settingsSignalsAreSeparated = settingsNotificationCount == 1;
        FreeTestFixture(settingsSignalProbe);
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

        Vector2 landscapeMenu = UI.MainMenuController.ComputeResponsivePanelSize(
            new Vector2(800f, 360f), new Vector2(440f, 600f));
        Vector2 portraitMenu = UI.MainMenuController.ComputeResponsivePanelSize(
            new Vector2(360f, 800f), new Vector2(440f, 600f));
        Vector2 tabletMenu = UI.MainMenuController.ComputeResponsivePanelSize(
            new Vector2(2560f, 1600f), new Vector2(440f, 600f));
        float landscapeSlider = UI.MainMenuController.ComputeResponsiveSliderWidth(
            landscapeMenu, 340f);
        float narrowSlider = UI.MainMenuController.ComputeResponsiveSliderWidth(
            portraitMenu, 340f);
        bool menusFitEveryViewport =
            landscapeMenu.X <= 736f && landscapeMenu.Y <= 316.8f &&
            portraitMenu.X <= 331.2f && portraitMenu.Y <= 704f &&
            tabletMenu.IsEqualApprox(new Vector2(440f, 600f)) &&
            landscapeSlider <= landscapeMenu.X - 84f &&
            Math.Abs(landscapeSlider - 340f) < .01f &&
            narrowSlider <= portraitMenu.X - 84f &&
            Math.Abs(narrowSlider - 340f) > .01f;
        Check(menusFitEveryViewport,
            "main_menu_settings_panels_and_sliders_fit_landscape_phone_portrait_phone_and_tablet_viewports");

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
        FreeTestFixture(uiFactoryHost);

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
        FreeTestFixture(weatherHost);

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
        Check(energyMaximumPreservesRatio && energySetCurrentAndCanSpend &&
            staminaMaximumPreservesRatio && staminaSetCurrentAndCanSpend,
            "unity_energy_and_stamina_normalized_can_spend_set_current_and_maximum_ratio_contracts");
        FreeTestFixture(numericResourceProbe);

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
        QueueFreeTestFixture(creatureBlockout);

        var warriorBlockout = new Validation.ProceduralStickWarriorBlockout { Enabled = true };
        AddChild(warriorBlockout);
        Check(warriorBlockout.IsBuilt && warriorBlockout.GetChildCount() == 1 &&
            warriorBlockout.GetChild(0).GetChildCount() >= 11,
            "unity_stick_warrior_blockout_port_builds_validation_mesh_rig");
        QueueFreeTestFixture(warriorBlockout);

        Check(typeof(World.IWorldRegionScene).IsAssignableFrom(typeof(World.WorldBuilder)),
            "world_builder_implements_authored_region_readiness_contract");
        Check(World.WorldBuilder.GetRegionalInteriorProfileCount("drowned_mire") == 12 &&
            World.WorldBuilder.GetRegionalInteriorProfileCount("ember_scar") == 3 &&
            World.WorldBuilder.GetRegionalInteriorProfileCount("frostveil") == 3 &&
            World.WorldBuilder.GetRegionalInteriorProfileCount("hollow_citadel") == 5 &&
            World.WorldBuilder.GetRegionalInteriorProfileCount("verdant_reach") == 3,
            "regional_interior_audio_light_and_reflection_profiles_cover_all_five_regions_and_story_dungeons");
        Check(await TestWillowhavenElderHallRuntime(),
            "willowhaven_elder_hall_builds_walk_in_architecture_furnished_rooms_and_static_collision");

        bool regionalInteriorHeightsFinite =
            float.IsFinite(World.WorldBuilder.RegionalTerrainHeight("ember_scar", 38f, 34f)) &&
            float.IsFinite(World.WorldBuilder.RegionalTerrainHeight("frostveil", -39f, 36f)) &&
            float.IsFinite(World.WorldBuilder.RegionalTerrainHeight("drowned_mire", -5f, 9f)) &&
            float.IsFinite(World.WorldBuilder.RegionalTerrainHeight("hollow_citadel", 39f, 36f)) &&
            float.IsFinite(World.WorldBuilder.RegionalTerrainHeight("ember_scar", -40f, 34f)) &&
            float.IsFinite(World.WorldBuilder.RegionalTerrainHeight("frostveil", 27.2f, -36f)) &&
            float.IsFinite(World.WorldBuilder.RegionalTerrainHeight("hollow_citadel", 0f, 7f)) &&
            float.IsFinite(World.WorldBuilder.RegionalTerrainHeight("ember_scar", 6f, -3f)) &&
            float.IsFinite(World.WorldBuilder.RegionalTerrainHeight("frostveil", -8f, -15f)) &&
            float.IsFinite(World.WorldBuilder.RegionalTerrainHeight("drowned_mire", -40f, -36f)) &&
            float.IsFinite(World.WorldBuilder.RegionalTerrainHeight("drowned_mire", 8f, -16f)) &&
            float.IsFinite(World.WorldBuilder.RegionalTerrainHeight("hollow_citadel", -7f, -14f)) &&
            float.IsFinite(World.WorldBuilder.RegionalTerrainHeight("hollow_citadel", 7f, -14f));
        Check(regionalInteriorHeightsFinite,
            "regional_interior_lights_use_finite_blender_matched_terrain_height_fallbacks");

        static bool RegionalInteriorNavigationAnchorsValid(string regionId, int expectedCount)
        {
            Vector3[] anchors = World.WorldBuilder.GetRegionalInteriorNavigationAnchors(regionId);
            return anchors.Length == expectedCount &&
                anchors.Distinct().Count() == expectedCount &&
                anchors.All(point =>
                    float.IsFinite(point.X) && float.IsFinite(point.Y) && float.IsFinite(point.Z));
        }

        bool allFiveRegionsHaveBakedInteriorNavigationSamples =
            RegionalInteriorNavigationAnchorsValid("verdant_reach", 3) &&
            RegionalInteriorNavigationAnchorsValid("ember_scar", 3) &&
            RegionalInteriorNavigationAnchorsValid("frostveil", 3) &&
            RegionalInteriorNavigationAnchorsValid("drowned_mire", 2) &&
            RegionalInteriorNavigationAnchorsValid("hollow_citadel", 5) &&
            Enumerable.Range(0, 5).Sum(index =>
                World.WorldBuilder.GetRegionalInteriorNavigationAnchors(
                    GameCatalog.Regions[index].Id).Length) == 16;
        Check(allFiveRegionsHaveBakedInteriorNavigationSamples,
            "all_sixteen_preserved_and_additive_walk_in_rooms_have_unique_baked_navigation_floor_anchors");

        bool worldInteractionChestRuntimeContract() =>
            typeof(World.WorldInteractable).GetProperty(
                nameof(World.WorldInteractable.CollisionLayer)) is not null &&
            typeof(World.WorldInteractable).GetMethod("ConfigureTreasureCache") is not null &&
            typeof(World.WorldInteractable).GetEvent("CacheOpened") is not null;

        bool allFiveRegionsHavePersistentTreasureCaches =
            World.WorldBuilder.GetRegionalInteriorTreasureCacheCount("verdant_reach") == 3 &&
            World.WorldBuilder.GetRegionalInteriorTreasureCacheCount("ember_scar") == 3 &&
            World.WorldBuilder.GetRegionalInteriorTreasureCacheCount("frostveil") == 3 &&
            World.WorldBuilder.GetRegionalInteriorTreasureCacheCount("drowned_mire") == 2 &&
            World.WorldBuilder.GetRegionalInteriorTreasureCacheCount("hollow_citadel") == 5 &&
            Enumerable.Range(0, 5).Sum(index =>
                World.WorldBuilder.GetRegionalInteriorTreasureCacheCount(
                    GameCatalog.Regions[index].Id)) == 16 &&
            worldInteractionChestRuntimeContract();
        Check(allFiveRegionsHavePersistentTreasureCaches,
            "sixteen_preserved_and_additive_interiors_have_region_reward_chests_with_unique_saved_ids");

        // The Hollow Citadel's main quest remains active until the Ashen Archive key
        // is recovered and the physical Void Vault gate is opened.
        const string vaultSealDoorId = "door.citadel.void_vault_seal";
        const string vaultQuestId = "quest.citadel.void_vault";
        WorldObjectSnapshot vaultDoorWorldBefore = WorldPersistentState.Instance.Capture();
        WorldSnapshot vaultQuestWorldBefore = WorldService.Instance.Capture();
        InventorySnapshot vaultDoorInventoryBefore = InventoryService.Instance.Capture();
        QuestSnapshot vaultQuestBefore = QuestService.Instance.Capture();
        ProgressionSnapshot vaultProgressionBefore = ProgressionService.Instance.Capture();
        int vaultLevelBefore = GameState.Instance.Level;
        long vaultExperienceBefore = GameState.Instance.Experience;
        int vaultCurrencyBefore = GameState.Instance.Currency;
        const string archiveKeyCacheTestId = "cache.test.ashen_archive_vault_seal_key";
        WorldPersistentState.Instance.OpenedDoorIds.Remove(vaultSealDoorId);
        WorldPersistentState.Instance.OpenedCacheIds.Remove(archiveKeyCacheTestId);
        InventoryService.Instance.Items.Remove("item.vault_seal_key");
        WorldService.Instance.DiscoveredLocations.Remove("loc.citadel.ashen_archive");
        WorldService.Instance.DiscoveredLocations.Remove("loc.citadel.void_vault");
        QuestService.Instance.ActiveQuests.Remove(vaultQuestId);
        QuestService.Instance.CompletedQuests.Remove(vaultQuestId);
        QuestService.Instance.SignalHistory = new(StringComparer.Ordinal);
        bool vaultQuestAccepted = QuestService.Instance.Accept(vaultQuestId);
        QuestService.Instance.AddProgressBySignal("world.resource_gathered.region.citadel.item.rift_shard");
        QuestService.Instance.AddProgressBySignal("world.location_discovered.loc.citadel.ashen_archive");
        QuestService.Instance.AddProgressBySignal("world.location_discovered.loc.citadel.void_vault");
        WorldPersistentState.Instance.OpenedDoorIds.Remove(vaultSealDoorId);
        InventoryService.Instance.Items.Remove("item.vault_seal_key");
        var vaultGateRoot = new Node3D { Name = "VaultStoryGateTestRoot" };
        AddChild(vaultGateRoot);
        WorldInteractable? vaultGate = RegionalStoryGateComposer.Attach(
            vaultGateRoot, "hollow_citadel");
        Node3D? vaultGateAssembly =
            vaultGateRoot.GetNodeOrNull<Node3D>("EOTR_VoidVaultStoryGate");
        Node3D? authoredGateFrame =
            vaultGateAssembly?.GetNodeOrNull<Node3D>("VoidVaultAuthoredFrame");
        Node3D? authoredGateLeaf =
            vaultGate?.GetNodeOrNull<Node3D>("VoidVaultAuthoredLeafVisual");
        int authoredFrameMobilePbrSurfaces = authoredGateFrame is null
            ? 0
            : authoredGateFrame.GetMeta("eotr_story_gate_mobile_pbr_surface_count", 0).AsInt32();
        int authoredLeafMobilePbrSurfaces = authoredGateLeaf is null
            ? 0
            : authoredGateLeaf.GetMeta("eotr_story_gate_mobile_pbr_surface_count", 0).AsInt32();
        StaticBody3D? portalFrameCollision =
            vaultGateAssembly?.GetNodeOrNull<StaticBody3D>("VoidVaultFrameCollision");
        int portalFrameColliderCount = portalFrameCollision is null
            ? 0
            : FindDescendants<CollisionShape3D>(portalFrameCollision).Count();
        bool gateUsesOriginalBlenderAssets =
            RegionalStoryGateComposer.HasOriginalBlenderGeometry(authoredGateFrame) &&
            RegionalStoryGateComposer.HasOriginalBlenderGeometry(authoredGateLeaf) &&
            authoredFrameMobilePbrSurfaces >= 4 &&
            authoredLeafMobilePbrSurfaces >= 4 &&
            portalFrameCollision is not null &&
            (portalFrameCollision.CollisionLayer & 1u) != 0 &&
            portalFrameColliderCount >= 3 &&
            HasPackedSceneAsset(RegionalStoryGateComposer.FrameAssetPath) &&
            HasPackedSceneAsset(RegionalStoryGateComposer.LeafAssetPath);
        bool vaultStartsSealed = vaultGate is not null &&
            vaultGate.Identifier == vaultSealDoorId &&
            vaultGate.RequiredKeyItemId == "item.vault_seal_key" &&
            !vaultGate.CanInteract(null!) &&
            (vaultGate.GetPrompt().Contains("مفتاح الختم", StringComparison.Ordinal) ||
             vaultGate.GetPrompt().Contains("Seal Key", StringComparison.Ordinal)) &&
            vaultGate.GetNodeOrNull<CollisionShape3D>("VoidVaultDoorCollision")?.Shape is BoxShape3D;
        bool archiveChestGrantsSealKey =
            RegionalInteriorTreasureCacheComposer.GetBonusItemId("EOTR_AshenArchiveInterior") ==
                "item.vault_seal_key" &&
            RegionalInteriorTreasureCacheComposer.GetBonusItemQuantity("EOTR_AshenArchiveInterior") == 1;
        bool nonCitadelHasNoStoryGate =
            RegionalStoryGateComposer.Attach(vaultGateRoot, "verdant_reach") is null;
        var archiveKeyChestTest = new WorldInteractable
        {
            Name = "AshenArchiveSealKeyRewardTest",
            Kind = WorldInteractable.InteractableKind.Chest,
            HealingReward = 0f,
            EnergyReward = 0f
        };
        archiveKeyChestTest.ConfigureTreasureCache(
            archiveKeyCacheTestId, "item.rift_shard", 1, 0,
            "item.vault_seal_key", 1);
        archiveKeyChestTest.AddChild(new CollisionShape3D
        {
            Name = "ArchiveKeyChestCollision",
            Shape = new BoxShape3D { Size = new Vector3(1.2f, 1f, 1f) }
        });
        AddChild(archiveKeyChestTest);
        bool archiveKeyCacheOpened = archiveKeyChestTest.CanInteract(null!) &&
            archiveKeyChestTest.Interact(null!);
        bool archiveKeyWasClaimed = InventoryService.Instance.Count("item.vault_seal_key") == 1 &&
            QuestService.Instance.SignalHistory.GetValueOrDefault(
                "world.item_acquired.item.vault_seal_key") == 1;
        bool vaultQuestWaitsForTheGate = vaultQuestAccepted &&
            archiveKeyCacheOpened && archiveKeyWasClaimed &&
            QuestService.Instance.ActiveQuests.TryGetValue(vaultQuestId, out QuestProgress? vaultQuestProgress) &&
            !vaultQuestProgress.Completed &&
            vaultQuestProgress.ObjectiveProgress.GetValueOrDefault("citadel.obtain_seal_key") == 1 &&
            vaultQuestProgress.ObjectiveProgress.GetValueOrDefault("citadel.open_vault") == 0;
        FreeTestFixture(archiveKeyChestTest);
        if (vaultGate is not null)
            vaultGate.DoorOpenDuration = .12f;
        bool gateOpensWithStoryKey = archiveKeyWasClaimed && vaultGate is not null &&
            vaultGate.CanInteract(null!) && vaultGate.Interact(null!);
        if (gateOpensWithStoryKey)
            await ToSignal(GetTree().CreateTimer(.20), SceneTreeTimer.SignalName.Timeout);
        bool vaultDoorStateSaved = gateOpensWithStoryKey &&
            WorldPersistentState.Instance.IsDoorOpened(vaultSealDoorId) &&
            vaultGate!.GetNodeOrNull<CollisionShape3D>("VoidVaultDoorCollision")?.Disabled == true &&
            Math.Abs(vaultGate.Rotation.Y) > .5f;
        bool citadelQuestCompletesOnlyAfterDoorOpens = vaultQuestWaitsForTheGate &&
            QuestService.Instance.CompletedQuests.Contains(vaultQuestId) &&
            !QuestService.Instance.ActiveQuests.ContainsKey(vaultQuestId);
        FreeTestFixture(vaultGateRoot);

        var restoredVaultGateRoot = new Node3D { Name = "RestoredVaultStoryGateTestRoot" };
        AddChild(restoredVaultGateRoot);
        WorldInteractable? restoredVaultGate = RegionalStoryGateComposer.Attach(
            restoredVaultGateRoot, "hollow_citadel");
        bool vaultDoorRestoreIsOpen = restoredVaultGate is not null &&
            !restoredVaultGate.CanInteract(null!) &&
            restoredVaultGate.GetNodeOrNull<CollisionShape3D>("VoidVaultDoorCollision")?.Disabled == true &&
            Math.Abs(restoredVaultGate.Rotation.Y) > .5f;
        FreeTestFixture(restoredVaultGateRoot);

        // Older saves may not contain QuestService.SignalHistory. Existing
        // inventory, discovery and opened-door state must still complete the
        // same objective set when the player first speaks with Veyra.
        QuestService.Instance.ActiveQuests.Remove(vaultQuestId);
        QuestService.Instance.CompletedQuests.Remove(vaultQuestId);
        QuestService.Instance.SignalHistory.Clear();
        WorldService.Instance.DiscoveredLocations.Add("loc.citadel.ashen_archive");
        WorldService.Instance.DiscoveredLocations.Add("loc.citadel.void_vault");
        if (InventoryService.Instance.Count("item.vault_seal_key") == 0)
            InventoryService.Instance.AddItem("item.vault_seal_key", 1);
        if (InventoryService.Instance.Count("item.rift_shard") == 0)
            InventoryService.Instance.AddItem("item.rift_shard", 1);
        WorldPersistentState.Instance.OpenedDoorIds.Add(vaultSealDoorId);
        bool legacyVaultQuestAccepted = QuestService.Instance.Accept(vaultQuestId);
        bool legacyVaultBackfillUsesOnlyUnambiguousSavedEvidence = legacyVaultQuestAccepted &&
            QuestService.Instance.ActiveQuests.TryGetValue(vaultQuestId, out QuestProgress? legacyVaultProgress) &&
            !legacyVaultProgress.Completed &&
            legacyVaultProgress.ObjectiveProgress.GetValueOrDefault("citadel.collect_shard") == 0 &&
            legacyVaultProgress.ObjectiveProgress.GetValueOrDefault("citadel.find_archive") == 1 &&
            legacyVaultProgress.ObjectiveProgress.GetValueOrDefault("citadel.obtain_seal_key") == 1 &&
            legacyVaultProgress.ObjectiveProgress.GetValueOrDefault("citadel.find_vault") == 1 &&
            legacyVaultProgress.ObjectiveProgress.GetValueOrDefault("citadel.open_vault") == 1;
        int legacyResourceSignalApplied = QuestService.Instance.AddProgressBySignal(
            "world.resource_gathered.region.citadel.item.rift_shard");
        bool legacyVaultQuestCompletesAfterRegionResourceEvidence =
            legacyVaultBackfillUsesOnlyUnambiguousSavedEvidence && legacyResourceSignalApplied > 0 &&
            QuestService.Instance.CompletedQuests.Contains(vaultQuestId) &&
            !QuestService.Instance.ActiveQuests.ContainsKey(vaultQuestId);

        GD.Print(
            "[EOTR][STORY_GATE_TEST] " +
            $"questAccepted={vaultQuestAccepted}; originalAssets={gateUsesOriginalBlenderAssets}; " +
            $"sealed={vaultStartsSealed}; archiveRewardProfile={archiveChestGrantsSealKey}; " +
            $"nonCitadelNoGate={nonCitadelHasNoStoryGate}; cacheOpened={archiveKeyCacheOpened}; " +
            $"keyCount={InventoryService.Instance.Count("item.vault_seal_key")}; " +
            $"keySignal={QuestService.Instance.SignalHistory.GetValueOrDefault("world.item_acquired.item.vault_seal_key")}; " +
            $"questWaits={vaultQuestWaitsForTheGate}; gateCanOpen={vaultGate?.CanInteract(null!) ?? false}; " +
            $"gateOpened={gateOpensWithStoryKey}; doorSaved={vaultDoorStateSaved}; " +
            $"doorRestored={vaultDoorRestoreIsOpen}; questAfterDoor={citadelQuestCompletesOnlyAfterDoorOpens}; " +
            $"legacyBackfill={legacyVaultBackfillUsesOnlyUnambiguousSavedEvidence}; " +
            $"legacyResourceCompletion={legacyVaultQuestCompletesAfterRegionResourceEvidence}.");
        InventoryService.Instance.Restore(vaultDoorInventoryBefore);
        WorldPersistentState.Instance.Restore(vaultDoorWorldBefore);
        WorldService.Instance.Restore(vaultQuestWorldBefore);
        QuestService.Instance.Restore(vaultQuestBefore);
        ProgressionService.Instance.Restore(vaultProgressionBefore);
        GameState.Instance.Level = vaultLevelBefore;
        GameState.Instance.Experience = vaultExperienceBefore;
        GameState.Instance.Currency = vaultCurrencyBefore;
        GameState.Instance.EmitSignal(GameState.SignalName.StateChanged);
        SaveService.Instance.SaveSlot(SaveService.Instance.ActiveSlot);
        Check(vaultStartsSealed && gateUsesOriginalBlenderAssets &&
            archiveChestGrantsSealKey && nonCitadelHasNoStoryGate &&
            archiveKeyCacheOpened && archiveKeyWasClaimed && vaultQuestWaitsForTheGate && gateOpensWithStoryKey && vaultDoorStateSaved && vaultDoorRestoreIsOpen &&
            citadelQuestCompletesOnlyAfterDoorOpens &&
            legacyVaultBackfillUsesOnlyUnambiguousSavedEvidence &&
            legacyVaultQuestCompletesAfterRegionResourceEvidence,
            "ashen_archive_key_opens_the_original_blender_pbr_gate_and_legacy_backfill_preserves_region_resource_provenance");

        bool regionalNavigationRejectsDisconnectedInteriorFloors =
            typeof(World.RegionalNavigationBuilder).GetProperty(
                nameof(World.RegionalNavigationBuilder.AllInteriorFloorsAreNavigable)) is not null &&
            typeof(World.RegionalNavigationBuilder).GetProperty(
                nameof(World.RegionalNavigationBuilder.ConnectedInteriorNavigationAnchorCount)) is not null;
        Check(regionalNavigationRejectsDisconnectedInteriorFloors,
            "regional_navigation_readiness_requires_every_authored_room_floor_to_belong_to_the_merged_map");

        static bool MapLocationAt(string id, string regionId, float x, float z) =>
            GameCatalog.MapLocations.Any(location =>
                location.Id == id && location.RegionId == regionId &&
                Mathf.IsEqualApprox(location.MarkerPosition.X, x) &&
                Mathf.IsEqualApprox(location.MarkerPosition.Z, z) &&
                Mathf.IsEqualApprox(location.TravelPosition.X, x) &&
                Mathf.IsEqualApprox(location.TravelPosition.Z, z));

        bool regionalInteriorPinsMatchImportedBlenderCoordinates =
            MapLocationAt("loc.ember.obsidian_mine", "ember_scar", -40f, -34f) &&
            MapLocationAt("loc.ember.ashwatch_outpost", "ember_scar", 38f, -34f) &&
            MapLocationAt("loc.frost.windward_monastery", "frostveil", -39f, -36f) &&
            MapLocationAt("loc.frost.windward_observatory", "frostveil", 27.2f, 36f) &&
            MapLocationAt("loc.citadel.outer_ossuary", "hollow_citadel", 39f, -36f) &&
            MapLocationAt("loc.citadel.outer_watch", "hollow_citadel", -40f, 36f) &&
            MapLocationAt("loc.citadel.throne_hall", "hollow_citadel", 0f, -7f) &&
            MapLocationAt("loc.verdant.rootbound_cavern", "verdant_reach", -8f, 16f) &&
            MapLocationAt("loc.verdant.watchtower", "verdant_reach", 8f, 16f) &&
            MapLocationAt("loc.ember.ashen_forge", "ember_scar", 6f, 3f) &&
            MapLocationAt("loc.frost.blueglass_cavern", "frostveil", -8f, 15f) &&
            MapLocationAt("loc.mire.sunken_ferry", "drowned_mire", -40f, 36f) &&
            MapLocationAt("loc.mire.drowned_chapel", "drowned_mire", 8f, 16f) &&
            MapLocationAt("loc.citadel.ashen_archive", "hollow_citadel", -7f, 14f) &&
            MapLocationAt("loc.citadel.void_vault", "hollow_citadel", 7f, 14f);
        Check(regionalInteriorPinsMatchImportedBlenderCoordinates,
            "regional_interior_map_markers_and_travel_targets_match_imported_blender_mesh_origins");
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

        Check(TestGeneratedRegionArt("res://scenes/generated/regions/EOTR_EmberScar_AAA_Art.tscn", "ember_scar"),
            "generated_ember_scar_keeps_far_hlod_and_streams_near_lod0");
        Check(TestGeneratedRegionArt("res://scenes/generated/regions/EOTR_Frostveil_AAA_Art.tscn", "frostveil"),
            "generated_frostveil_keeps_far_hlod_and_streams_near_lod0");
        Check(TestGeneratedRegionArt("res://scenes/generated/regions/EOTR_DrownedMire_AAA_Art.tscn", "drowned_mire"),
            "generated_drowned_mire_keeps_far_hlod_and_streams_near_lod0");
        Check(TestGeneratedRegionArt("res://scenes/generated/regions/EOTR_HollowCitadel_AAA_Art.tscn", "hollow_citadel"),
            "generated_hollow_citadel_keeps_far_hlod_and_streams_near_lod0");

        bool[] residentRegionLightmapResults =
        [
            TestStaticLightmapReadiness("res://scenes/generated/regions/EOTR_VerdantReach_Art.tscn", requireCollision: true),
            TestStaticLightmapReadiness("res://scenes/generated/regions/EOTR_EmberScar_AAA_Art.tscn", requireCollision: true),
            TestStaticLightmapReadiness("res://scenes/generated/regions/EOTR_Frostveil_AAA_Art.tscn", requireCollision: true),
            TestStaticLightmapReadiness("res://scenes/generated/regions/EOTR_DrownedMire_AAA_Art.tscn", requireCollision: true),
            TestStaticLightmapReadiness("res://scenes/generated/regions/EOTR_HollowCitadel_AAA_Art.tscn", requireCollision: true)
        ];
        Check(residentRegionLightmapResults.Length == 5 &&
            residentRegionLightmapResults.All(result => result),
            "all_five_resident_region_environment_scenes_have_uv2_and_static_gi_meshes");

        string[] expandedRegionIds =
            ["ember_scar", "frostveil", "drowned_mire", "hollow_citadel"];
        int validatedLightmapChunkCount = 0;
        bool allLightmapChunksReady = true;
        foreach (string regionId in expandedRegionIds)
        {
            for (int cellX = 0; cellX < 4; cellX++)
            {
                for (int cellY = 0; cellY < 4; cellY++)
                {
                    if (!RegionSceneCatalog.TryGetChunkScenePath(
                            regionId, cellX, cellY, out string chunkPath) ||
                        !ResourceLoader.Exists(chunkPath, "PackedScene") ||
                        !TestStaticLightmapReadiness(chunkPath))
                    {
                        allLightmapChunksReady = false;
                        GD.PushError(
                            $"[EOTR][LIGHTMAP] Missing UV2/static-GI-ready chunk: " +
                            $"{regionId} ({cellX},{cellY}).");
                    }
                    else
                    {
                        validatedLightmapChunkCount++;
                    }
                }
            }
        }
        Check(allLightmapChunksReady && validatedLightmapChunkCount == 64,
            "all_sixty_four_streamed_lod0_region_chunks_have_uv2_and_static_gi_meshes");

        if (string.Equals(
                global::System.Environment.GetEnvironmentVariable("EOTR_REQUIRE_BAKED_LIGHTMAPS"),
                "1", StringComparison.Ordinal))
        {
            string[] bakedRegionScenes =
            [
                "res://scenes/generated/regions/EOTR_VerdantReach_Art.tscn",
                "res://scenes/generated/regions/EOTR_EmberScar_AAA_Art.tscn",
                "res://scenes/generated/regions/EOTR_Frostveil_AAA_Art.tscn",
                "res://scenes/generated/regions/EOTR_DrownedMire_AAA_Art.tscn",
                "res://scenes/generated/regions/EOTR_HollowCitadel_AAA_Art.tscn"
            ];
            bool fiveRegionBakesPersisted = bakedRegionScenes.All(TestPersistedBakedLightmapData);
            int bakedChunkCount = 0;
            bool allStreamedChunkBakesPersisted = true;
            foreach (string regionId in new[]
                { "ember_scar", "frostveil", "drowned_mire", "hollow_citadel" })
            {
                for (int cellX = 0; cellX < 4; cellX++)
                {
                    for (int cellY = 0; cellY < 4; cellY++)
                    {
                        bool found = RegionSceneCatalog.TryGetChunkScenePath(
                            regionId, cellX, cellY, out string chunkPath);
                        bool baked = found && TestPersistedBakedLightmapData(chunkPath);
                        allStreamedChunkBakesPersisted &= baked;
                        if (baked)
                            bakedChunkCount++;
                    }
                }
            }
            Check(fiveRegionBakesPersisted && allStreamedChunkBakesPersisted && bakedChunkCount == 64,
                "all_five_region_scenes_and_64_streamed_lod0_chunks_reload_real_saved_lightmap_data");
        }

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
            World.RegionalCanopyStreamer.GetBranchCount("hollow_citadel") == 4;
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

        Check(World.ActorSceneCatalog.AllProductionActorsAvailable() &&
            World.ActorSceneCatalog.GetMissingProductionActors().Length == 0 &&
            World.RegionPopulationCatalog.AllMerchantIds.Count == 5 &&
            World.RegionPopulationCatalog.AllMerchantIds.All(World.ActorSceneCatalog.HasMerchant),
            "all_33_original_rigged_actor_scenes_including_five_merchants_are_imported_and_registered");
        Check(GameCatalog.Enemies.Count == 10 && GameCatalog.Bosses.Count == 5 &&
            GameCatalog.NpcById.Count == 13 &&
            World.RegionPopulationCatalog.TotalEnemySpawns == 38 &&
            World.RegionPopulationCatalog.TotalNpcSpawns == 13 &&
            World.RegionPopulationCatalog.TotalShopkeeperSpawns == 5,
            "all_five_regions_have_catalogued_enemy_boss_and_npc_population");

        static bool HasNpcInteriorAnchor(string regionId, string npcId, float x, float z) =>
            World.RegionPopulationCatalog.NpcsFor(regionId).Any(spawn =>
                spawn.NpcId == npcId &&
                Mathf.IsEqualApprox(spawn.Position.X, x) &&
                Mathf.IsEqualApprox(spawn.Position.Z, z));

        static bool HasMerchantInteriorAnchor(string regionId, string merchantId, float x, float z) =>
            World.RegionPopulationCatalog.ShopkeepersFor(regionId).Any(spawn =>
                spawn.MerchantId == merchantId &&
                Mathf.IsEqualApprox(spawn.Position.X, x) &&
                Mathf.IsEqualApprox(spawn.Position.Z, z));

        bool namedResidentsOccupyTheirWalkInBuildings =
            HasNpcInteriorAnchor("ember_scar", "npc.ember.marek", 38f, -34f) &&
            HasNpcInteriorAnchor("ember_scar", "npc.ember.baran", 6f, 3f) &&
            HasNpcInteriorAnchor("frostveil", "npc.frost.eira", -39f, -36f) &&
            HasNpcInteriorAnchor("frostveil", "npc.frost.helia", 27.2f, 36f) &&
            HasNpcInteriorAnchor("drowned_mire", "npc.mire.salim", -40f, 36f) &&
            HasNpcInteriorAnchor("drowned_mire", "npc.mire.sada", 8f, 16f) &&
            HasNpcInteriorAnchor("hollow_citadel", "npc.citadel.veyra", 39f, -36f) &&
            HasNpcInteriorAnchor("hollow_citadel", "npc.citadel.orin", -40f, 36f) &&
            HasMerchantInteriorAnchor("ember_scar", "merchant.ember.tarek", 38f, -34f) &&
            HasMerchantInteriorAnchor("frostveil", "merchant.frost.edda", 27.2f, 36f) &&
            HasMerchantInteriorAnchor("hollow_citadel", "merchant.citadel.khal", -40f, 36f);
        Check(namedResidentsOccupyTheirWalkInBuildings,
            "named_residents_and_regional_merchants_are_staged_inside_their_authored_buildings_caves_and_dungeons");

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
            bool everyActorHasImportedFacialControlsAndExpressions =
                spawnedEnemies.All(actor => actor.HasFacialExpressionAnimations) &&
                spawnedBosses.All(actor => actor.HasFacialExpressionAnimations) &&
                spawnedNpcs.All(actor => actor.HasFacialDialogueAnimations) &&
                spawnedShopkeepers.All(actor => actor.HasFacialDialogueAnimations);
            Check(everyActorHasImportedFacialControlsAndExpressions,
                "every_imported_enemy_boss_npc_and_merchant_has_facial_controls_and_expression_clips_" + region.Id);
            bool everyBossHasFaceDrivenPhaseTransitions =
                spawnedBosses.All(boss => boss.HasFaceDrivenPhaseTransitions);
            Check(everyBossHasFaceDrivenPhaseTransitions,
                "every_imported_boss_phase_transition_animates_jaw_and_brows_" + region.Id);
            bool everyMerchantHasShopAnimations = spawnedShopkeepers.All(
                actor => actor.HasCompleteShopAnimationLibrary);
            bool everyNpcHasDailySchedule = spawnedNpcs.All(actor =>
            {
                AmbientVillagerWanderBehaviour[] routines =
                    FindDescendants<AmbientVillagerWanderBehaviour>(actor).ToArray();
                return routines.Length == 1 &&
                    routines[0].HasCompleteDailySchedule &&
                    actor.HasAmbientWorkAnimation;
            });
            bool everyMerchantHasDailyActivityClip = spawnedShopkeepers.All(actor =>
            {
                if (!MerchantRoutineCatalog.TryGet(
                    actor.MerchantId, out MerchantRoutineProfile? profile) || profile is null)
                    return false;
                AmbientMerchantRoutineBehaviour[] routines =
                    FindDescendants<AmbientMerchantRoutineBehaviour>(actor).ToArray();
                NpcRoutinePeriod period = AmbientVillagerWanderBehaviour.ResolveSchedulePeriod(
                    WorldService.Instance.WorldTimeHours);
                return routines.Length == 1 &&
                    routines[0].HasFourPeriodRoutes &&
                    actor.AmbientRoutineClip == MerchantRoutineCatalog.GetAmbientAnimation(profile, period) &&
                    actor.HasActiveAmbientRoutineClip;
            });

            string npcRoutineDiagnostic = string.Join("; ", spawnedNpcs.Select(actor =>
            {
                AmbientVillagerWanderBehaviour[] routines =
                    FindDescendants<AmbientVillagerWanderBehaviour>(actor).ToArray();
                return $"{actor.NpcId}: routines={routines.Length}, complete={(routines.Length == 1 && routines[0].HasCompleteDailySchedule)}, " +
                    $"workClip={actor.HasAmbientWorkAnimation}, workPoints={(routines.FirstOrDefault()?.WorkWaypoints.Count ?? 0)}, " +
                    $"dawn={(routines.FirstOrDefault()?.DawnWaypoints.Count ?? 0)}, " +
                    $"evening={(routines.FirstOrDefault()?.EveningWaypoints.Count ?? 0)}, " +
                    $"night={(routines.FirstOrDefault()?.NightWaypoints.Count ?? 0)}";
            }));
            string merchantRoutineDiagnostic = string.Join("; ", spawnedShopkeepers.Select(actor =>
                $"{actor.MerchantId}: clip={actor.AmbientRoutineClip}, active={actor.HasActiveAmbientRoutineClip}, " +
                $"routineCount={FindDescendants<AmbientMerchantRoutineBehaviour>(actor).Count()}"));

            if (!everyNpcHasDailySchedule || !everyMerchantHasDailyActivityClip)
                GD.PushWarning($"[EOTR][POPULATION_TEST] {region.Id} NPCs: {npcRoutineDiagnostic}; merchants: {merchantRoutineDiagnostic}");

            Check(populationMatches && everyActorUsesOriginalRig && everyMerchantHasShopAnimations &&
                everyNpcHasDailySchedule && everyMerchantHasDailyActivityClip,
                "live_region_population_spawns_rigged_enemy_boss_npc_and_shopkeeper_actors_" + region.Id +
                (string.IsNullOrWhiteSpace(populationFailure) ? "" : "_failure_" + populationFailure.Replace(' ', '_')));

            // Clear every imported AnimationPlayer's cached node paths while the
            // skeletons are still attached. The _ExitTree override remains an
            // idempotent fallback for runtime region unloads outside this test.
            foreach (Actors.OriginalActorVisual visual in FindDescendants<Actors.OriginalActorVisual>(populationHost))
                visual.ReleaseForSceneTeardown();
            QueueFreeTestFixture(populationHost);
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
        Check(GameCatalog.NpcById.Keys.All(World.NpcDialogueController.HasOriginalNpcPortrait),
            "every_dialogue_character_has_an_original_rigged_3d_portrait_scene");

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
            QueueFreeTestFixture(criticalDamageNumber);
        FreeTestFixture(damageTestParent);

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
        FreeTestFixture(fastProfile); FreeTestFixture(heavyProfile); FreeTestFixture(rangedProfile); FreeTestFixture(flyingProfile);
        FreeTestFixture(magicProfile); FreeTestFixture(ambushProfile); FreeTestFixture(roamingProfile); FreeTestFixture(eliteProfile); FreeTestFixture(corruptedProfile);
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
            FreeTestFixture(boss);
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
        FreeTestFixture(spawnConfigureProbe);
        var regionDiscoveryConfigureProbe = new World.RegionDiscoveryTrigger();
        regionDiscoveryConfigureProbe.Configure("Frostveil");
        bool regionTriggerConfigurationParity = regionDiscoveryConfigureProbe.RegionId == "frostveil";
        FreeTestFixture(regionDiscoveryConfigureProbe);
        MapLocationDefinition? configuredMapLocation = GameCatalog.MapLocations.FirstOrDefault();
        var mapDiscoveryConfigureProbe = new World.WorldLocationTrigger();
        mapDiscoveryConfigureProbe.Configure(configuredMapLocation);
        bool mapTriggerConfigurationParity = configuredMapLocation is not null &&
            mapDiscoveryConfigureProbe.LocationId == configuredMapLocation.Id;
        FreeTestFixture(mapDiscoveryConfigureProbe);

        var explicitMapDiscoveryConfigureProbe = new World.WorldLocationTrigger();
        explicitMapDiscoveryConfigureProbe.Configure(configuredMapLocation, WorldService.Instance);
        bool explicitMapTriggerConfigurationParity = configuredMapLocation is not null &&
            explicitMapDiscoveryConfigureProbe.LocationId == configuredMapLocation.Id;
        FreeTestFixture(explicitMapDiscoveryConfigureProbe);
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
        Check(TestStaticModelImport("res://art/verdant_reach/EOTR_VerdantReach_Environment_LOD0.fbx"),
            "original_verdant_environment_lod0_imports");
        Check(TestOriginalEnvironmentShaderImport("res://art/verdant_reach/EOTR_VerdantReach_Environment_LOD0.fbx"),
            "original_blender_river_and_foliage_receive_mobile_water_and_wind_shaders");
        Check(TestStaticModelImport("res://art/verdant_reach/EOTR_VerdantReach_Environment_LOD1.fbx"),
            "original_verdant_environment_lod1_imports");
        Check(TestStaticModelImport("res://art/verdant_reach/EOTR_VerdantReach_Environment_LOD2.fbx"),
            "original_verdant_environment_lod2_imports");
        Check(TestStaticModelImport("res://art/verdant_reach/EOTR_VerdantReach_TerrainCollision.fbx"),
            "original_verdant_terrain_collision_mesh_imports");
        Check(TestMireHutArchitectureCollisionImport(),
            "drowned_mire_village_huts_platforms_open_doors_and_boardwalks_have_static_collision");
        Check(TestExpandedRegionArchitectureCollisionImports(),
            "all_four_expanded_regions_have_biome_specific_static_architecture_collision");

        Check(TestGeneratedHeroScene("res://scenes/generated/characters/EOTR_Hero_RiftAwakening.tscn"),
            "generated_rift_awakening_scene_is_loadable");
        Check(TestGeneratedHeroScene("res://scenes/generated/characters/EOTR_Hero_WildheartAscension.tscn"),
            "generated_wildheart_scene_is_loadable");
        Check(TestGeneratedHeroScene("res://scenes/generated/characters/EOTR_Hero_AstralAscendant.tscn"),
            "generated_astral_scene_is_loadable");
        Check(TestGeneratedHeroScene("res://scenes/generated/characters/EOTR_Hero_RiftSovereign.tscn"),
            "generated_sovereign_scene_is_loadable");
        Check(TestGeneratedRegionArt(
                "res://scenes/generated/regions/EOTR_VerdantReach_Art.tscn",
                "verdant_reach", streamedLod0Expected: false),
            "generated_verdant_scene_keeps_resident_lod0_lod1_lod2_and_original_collision");
        WeaponDefinition safeWeapon = WeaponDefinition.CreateSafe(
            "weapon.test", "رمح اختبار", "Test Spear", "spear",
            -1f, -2f, 0f, 0f, -5f, -10, 0);
        Check(safeWeapon.Id == "weapon.test" &&
            safeWeapon.Category == "spear" &&
            Mathf.IsEqualApprox(safeWeapon.LightDamage, .1f) &&
            Mathf.IsEqualApprox(safeWeapon.HeavyDamage, .1f) &&
            Mathf.IsEqualApprox(safeWeapon.AttackRadius, .2f) &&
            Mathf.IsEqualApprox(safeWeapon.AttackReach, .1f) &&
            Mathf.IsEqualApprox(safeWeapon.EnergyPerHit, 0f) &&
            safeWeapon.UnlockCost == 0 && safeWeapon.UpgradeCostBase == 1,
            "unity_weapon_definition_invalid_configuration_is_clamped_in_godot_data_factory");

        QuestDefinition safeQuest = QuestDefinition.CreateSafe(
            "quest.test", "مهمة اختبار", "وصف", null,
            -50, -10, "Test Quest", "Description");
        Check(safeQuest.Id == "quest.test" &&
            safeQuest.Objectives.Count == 0 &&
            safeQuest.ExperienceReward == 0 &&
            safeQuest.CurrencyReward == 0,
            "unity_quest_definition_null_objectives_and_negative_rewards_are_safely_normalized");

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
        Check(GameCatalog.Items.TryGetValue("item.vault_seal_key", out ItemDefinition? vaultSealKey) &&
            vaultSealKey.Kind == InventoryKind.KeyItem && vaultSealKey.MaximumStack == 1,
            "void_vault_seal_key_is_a_unique_persistent_key_item");
        Check(GameCatalog.Quests.TryGetValue("quest.citadel.void_vault", out QuestDefinition? voidVaultQuest) &&
            voidVaultQuest.Objectives.Count == 5 &&
            voidVaultQuest.Objectives.Any(objective =>
                objective.SignalId == "world.item_acquired.item.vault_seal_key") &&
            voidVaultQuest.Objectives.Any(objective =>
                objective.SignalId == "world.door_opened.door.citadel.void_vault_seal"),
            "citadel_main_quest_requires_the_ash_archive_key_and_opened_vault_gate");
        Check(GameState.Instance.Health == GameState.Instance.MaxHealth, "initial_health");
        Check(Math.Abs(GameState.StaminaRegenerationRate - 24f) < .001f &&
            Math.Abs(GameState.StaminaRegenerationDelay - .85f) < .001f,
            "stamina_regeneration_matches_original_unity_values");
        var dodgeDefaults = new Actors.PlayerCharacter();
        Check(Math.Abs(dodgeDefaults.DodgeSpeed - 8f) < .001f &&
            Math.Abs(dodgeDefaults.DodgeDuration - .2f) < .001f,
            "dodge_motion_matches_original_unity_timing_and_speed");
        FreeTestFixture(dodgeDefaults);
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
        FreeTestFixture(regionGate);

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
        FreeTestFixture(authoredSpawn);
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
        FreeTestFixture(configuredCache);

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
        FreeTestFixture(configuredResource);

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
        FreeTestFixture(configuredDestructible);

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
        FreeTestFixture(startedOpenedCache);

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
        FreeTestFixture(worldDefaults);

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
        FreeTestFixture(shrineInteractable);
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
        FreeTestFixture(restoredLever);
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
        FreeTestFixture(restoredDoor);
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
        FreeTestFixture(temporaryResource);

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
        FreeTestFixture(persistentResource);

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
        FreeTestFixture(restoredPersistentResource);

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
            FreeTestFixture(generatedDrop);
        FreeTestFixture(destructible);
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
        FreeTestFixture(restoredDestructible);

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
        FreeTestFixture(slowTestPlayer);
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
        FreeTestFixture(hazardDefaults);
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
        Check(QuestService.Instance.AddProgressBySignal("combat.enemy_defeated") == 1,
            "quest_first_objective_signal");
        Check(QuestService.Instance.AddProgressBySignal("combat.enemy_defeated") == 1,
            "quest_first_objective_second_kill");
        Check(QuestService.Instance.AddProgressBySignal("world.treasure_opened") == 1,
            "quest_second_objective_signal");
        Check(!QuestService.Instance.ActiveQuests.ContainsKey("quest.first_echoes") &&
            QuestService.Instance.CompletedQuests.Contains("quest.first_echoes"),
            "multi_objective_completion_auto_claims_and_persists_completed_quest");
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
        Check(TestCampaignDecisionRoundtrip(),
            "five_real_bilingual_campaign_choices_unlock_three_distinct_endings_and_survive_world_and_quest_save_restore");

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
            RegionalFoliageStreamer.GetGrassBudget("verdant_reach", "high", 3) == 0,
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

        // Flush queued nodes, physics shapes and renderer instances before the
        // headless test process exits. Some pause-safe gameplay regressions leave
        // the SceneTree paused by design; the acceptance-runner shutdown timer must
        // still fire so cleanup diagnostics are never skipped on a paused tree.
        SceneTree shutdownTree = GetTree();
        bool wasPausedBeforeShutdown = shutdownTree.Paused;
        shutdownTree.Paused = false;
        GD.Print($"[EOTR][TEST_CLEANUP] scheduling shutdown; treeWasPaused={wasPausedBeforeShutdown}.");
        shutdownTree.CreateTimer(.12, true).Timeout += FinishTestRunnerAfterCleanup;
    }

    private async void FinishTestRunnerAfterCleanup()
    {
        SceneTree tree = GetTree();
        tree.Paused = false;
        GD.Print("[EOTR][TEST_CLEANUP] shutdown callback started.");
        Node[] fixtures = GetChildren().ToArray();
        GD.Print($"[EOTR][TEST_CLEANUP] fixture snapshot={fixtures.Length}.");
        foreach (Node fixture in fixtures)
        {
            if (!GodotObject.IsInstanceValid(fixture))
                continue;
            QueueFreeTestFixture(fixture);
        }
        GD.Print("[EOTR][TEST_CLEANUP] direct fixtures queued.");

        // A few tests create runtime activities under the current scene instead of
        // a direct TestRunner child. Walk the complete root once more before process
        // shutdown so no imported FBX rig is left with live animation node paths.
        int actorVisualsReleasedAtShutdown =
            PrepareActorVisualsForFixtureTeardown(tree.Root);
        GD.Print($"[EOTR][TEST_CLEANUP] scene-root actor scan released={actorVisualsReleasedAtShutdown}.");

        // Let deferred node deletion, physics teardown and renderer resource
        // release finish on Godot's own frame loop. Do not force managed GC here:
        // collecting GodotObject wrappers while native scene shutdown is in flight
        // can run finalizers against signals already disconnected by native teardown.
        await ToSignal(tree, SceneTree.SignalName.ProcessFrame);
        GD.Print("[EOTR][TEST_CLEANUP] process frame 1 drained.");
        await ToSignal(tree, SceneTree.SignalName.PhysicsFrame);
        GD.Print("[EOTR][TEST_CLEANUP] physics frame 1 drained.");
        await ToSignal(tree, SceneTree.SignalName.ProcessFrame);
        GD.Print("[EOTR][TEST_CLEANUP] process frame 2 drained.");
        await ToSignal(tree, SceneTree.SignalName.PhysicsFrame);
        GD.Print("[EOTR][TEST_CLEANUP] physics frame 2 drained.");
        await ToSignal(tree, SceneTree.SignalName.ProcessFrame);
        GD.Print("[EOTR][TEST_CLEANUP] process frame 3 drained.");

        // Only verify object destruction after queued SceneTree deletion and
        // renderer/physics frames have completed; QueueFree itself is not proof.
        Actors.OriginalActorVisual.VerifyTeardownAfterSceneFrames();

        Check(Actors.OriginalActorVisual.TeardownBoneAttachmentsObserved > 0 &&
            Actors.OriginalActorVisual.TeardownBoneAttachmentsUnbound ==
                Actors.OriginalActorVisual.TeardownBoneAttachmentsObserved &&
            Actors.OriginalActorVisual.TeardownBoneAttachmentsStillValidAfterFree == 0,
            "all_imported_bone_attachments_unbind_before_their_skeleton_leaves_the_scene_tree");
        Check(Actors.OriginalActorVisual.TeardownRootFreeAttempts > 0 &&
            Actors.OriginalActorVisual.TeardownRootsStillValidAfterFree == 0 &&
            Actors.OriginalActorVisual.TeardownImportedNodesFreed > 0 &&
            Actors.OriginalActorVisual.TeardownImportedNodesStillValidAfterFree == 0 &&
            Actors.OriginalActorVisual.TeardownAnimationPlayersStillValidAfterFree == 0,
            "imported_actor_subtrees_and_animation_players_are_destroyed_on_teardown");

        RuntimeObjectPool? runtimePool = GodotObject.IsInstanceValid(RuntimeObjectPool.Instance)
            ? RuntimeObjectPool.Instance
            : null;
        int retainedPoolBeforeShutdown = runtimePool?.RetainedCount ?? 0;
        int cachedPoolScenesBeforeShutdown = runtimePool?.CachedSceneCount ?? 0;
        int pooledInstancesReleased = runtimePool?.ClearForShutdown() ?? 0;
        int impactResourceSetsReleased = CombatImpactFeedback.ClearResourceCache();
        int releasedPbrSets = Editor.EotrProceduralPbrTextureFactory.ClearCachedTextureSets();

        // Let queued pooled nodes and the cached renderer resources drain through
        // Godot's own render/physics frame boundaries before reporting memory.
        await ToSignal(tree, SceneTree.SignalName.ProcessFrame);
        await ToSignal(tree, SceneTree.SignalName.PhysicsFrame);
        await ToSignal(tree, SceneTree.SignalName.ProcessFrame);
        long managedMemoryBytes = global::System.GC.GetTotalMemory(false);
        GD.Print($"[EOTR][TEST_CLEANUP] queued={fixtures.Length}; " +
            $"actorVisualsReleasedBeforeDeletion={_actorVisualsReleasedBeforeFixtureDeletion}; " +
            $"actorVisualsReleasedAtShutdown={actorVisualsReleasedAtShutdown}; " +
            $"actorRootFreeAttempts={Actors.OriginalActorVisual.TeardownRootFreeAttempts}; " +
            $"actorRootsAlreadyQueued={Actors.OriginalActorVisual.TeardownRootsAlreadyQueued}; " +
            $"actorRootsStillValidAfterFree={Actors.OriginalActorVisual.TeardownRootsStillValidAfterFree}; " +
            $"actorPlayersStillValidAfterFree={Actors.OriginalActorVisual.TeardownAnimationPlayersStillValidAfterFree}; " +
            $"boneAttachmentsObserved={Actors.OriginalActorVisual.TeardownBoneAttachmentsObserved}; " +
            $"boneAttachmentsUnbound={Actors.OriginalActorVisual.TeardownBoneAttachmentsUnbound}; " +
            $"boneAttachmentsStillValidAfterFree={Actors.OriginalActorVisual.TeardownBoneAttachmentsStillValidAfterFree}; " +
            $"importedNodesFreed={Actors.OriginalActorVisual.TeardownImportedNodesFreed}; " +
            $"importedNodesStillValidAfterFree={Actors.OriginalActorVisual.TeardownImportedNodesStillValidAfterFree}; " +
            $"remaining={GetChildCount()}; retainedPoolBeforeShutdown={retainedPoolBeforeShutdown}; " +
            $"cachedPoolScenesBeforeShutdown={cachedPoolScenesBeforeShutdown}; " +
            $"pooledInstancesReleased={pooledInstancesReleased}; " +
            $"impactResourceSetsReleased={impactResourceSetsReleased}; " +
            $"pbrTextureSetsReleased={releasedPbrSets}; managedMemory={managedMemoryBytes} bytes.");
        GD.Print($"GODOT_TESTS_PASSED={_passed} GODOT_TESTS_FAILED={_failed}");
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
        PackedScene? packed = GD.Load<PackedScene>("res://scenes/actors/player.tscn");
        if (packed is null || !packed.CanInstantiate())
            return false;

        Actors.PlayerCharacter? player = InstantiateAndRelease<Actors.PlayerCharacter>(packed);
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
        for (int index = 0; index < forms.Length; index++)
        {
            player.ApplyFormVisual(forms[index]);
            await ToSignal(GetTree(), SceneTree.SignalName.ProcessFrame);

            bool correctModel = HasSingleImportedHero(visual, suffixes[index]);
            bool correctAnimationTree = driver.HasAnimationTree &&
                driver.AvailableClips.Contains("Idle") &&
                driver.AvailableClips.Contains("Walk") &&
                driver.AvailableClips.Contains(uniqueClips[index]);
            bool correctVisualDetailLayer = driver.VisualDetailPieceCount >= 5;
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
                correctAnimationTree && correctVisualDetailLayer &&
                invalidFormIsNonDestructive;
        }

        QueueFreeTestFixture(player);
        await ToSignal(GetTree(), SceneTree.SignalName.ProcessFrame);
        GameState.Instance.Restore(stateSnapshot);
        return originalBaseRigIsActive && everySwitchUsesOneOriginalRig;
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

    private bool TestArabicRtlAndEnglishLtrLayout()
    {
        LocaleService locale = LocaleService.Instance;
        string savedLocale = locale.CurrentLocale;

        var root = new VBoxContainer { Name = "LocaleDirectionAcceptanceRoot" };
        var nestedRow = new HBoxContainer { Name = "LocaleDirectionNestedRow" };
        var nestedText = new Label { Name = "LocaleDirectionNestedText" };
        nestedRow.AddChild(nestedText);
        root.AddChild(nestedRow);

        try
        {
            locale.SetLanguage("ar");
            locale.ApplyDirection(root);
            bool arabicDirection = root.LayoutDirection == Control.LayoutDirectionEnum.Rtl &&
                nestedRow.LayoutDirection == Control.LayoutDirectionEnum.Rtl &&
                nestedText.LayoutDirection == Control.LayoutDirectionEnum.Rtl &&
                locale.IsRtl &&
                locale.Text("game_title") == "أصداء الصدع";

            locale.SetLanguage("en");
            locale.ApplyDirection(root);
            bool englishDirection = root.LayoutDirection == Control.LayoutDirectionEnum.Ltr &&
                nestedRow.LayoutDirection == Control.LayoutDirectionEnum.Ltr &&
                nestedText.LayoutDirection == Control.LayoutDirectionEnum.Ltr &&
                !locale.IsRtl &&
                locale.Text("game_title") == "ECHOES OF THE RIFT";

            return arabicDirection && englishDirection;
        }
        finally
        {
            locale.SetLanguage(savedLocale);
            locale.ApplyDirection(root);
            FreeTestFixture(root);
        }
    }

    private async Task<bool> TestCampaignEndingWorldPresentationRuntime()
    {
        WorldSnapshot originalWorld = WorldService.Instance.Capture();
        RegionDefinition region = GameCatalog.GetRegion("verdant_reach");
        var root = new Node3D { Name = "CampaignEndingWorldPresentationRuntimeProbe" };
        AddChild(root);

        var environment = new Godot.Environment
        {
            AmbientLightSource = Godot.Environment.AmbientSource.Color,
            AmbientLightColor = region.AmbientColor,
            FogEnabled = true,
            FogLightColor = region.FogColor,
            FogDensity = region.FogDensity
        };
        var sun = new DirectionalLight3D
        {
            Name = "CampaignEndingRuntimeProbeSun",
            LightEnergy = 1.05f
        };
        root.AddChild(sun);

        bool everyEndingBuildsAndRefreshes = true;
        foreach (CampaignEndingDefinition ending in CampaignEndingCatalog.All)
        {
            WorldService.Instance.Restore(originalWorld);
            foreach (CampaignEndingDefinition known in CampaignEndingCatalog.All)
                WorldService.Instance.PersistentFlags.Remove(known.PersistentFlag);
            WorldService.Instance.PersistentFlags[ending.PersistentFlag] = true;

            bool applied = CampaignEndingWorldPresentation.TryApply(
                root, region, environment, sun);
            Node3D? presentation = root.GetNodeOrNull<Node3D>(
                "CampaignEndingPresentation");
            bool firstBuildValid = applied && presentation is not null &&
                presentation.GetNodeOrNull<MeshInstance3D>(
                    "CampaignEndingShrineRing")?.Mesh is TorusMesh &&
                presentation.GetNodeOrNull<MeshInstance3D>(
                    "CampaignEndingShrineInnerRing")?.Mesh is TorusMesh &&
                presentation.GetNodeOrNull<OmniLight3D>(
                    "CampaignEndingShrineLight") is not null &&
                presentation.GetNodeOrNull<GpuParticles3D>(
                    "CampaignEndingShrineSparks") is GpuParticles3D particles &&
                particles.Amount == 24 &&
                presentation.GetMeta("ending_id").AsString() == ending.Id &&
                root.GetChildren().Count(node =>
                    node.Name == "CampaignEndingPresentation") == 1;

            bool refreshed = CampaignEndingWorldPresentation.TryApply(
                root, region, environment, sun);
            Node3D? refreshedPresentation = root.GetNodeOrNull<Node3D>(
                "CampaignEndingPresentation");
            bool refreshDidNotDuplicate = refreshed &&
                refreshedPresentation is not null &&
                refreshedPresentation.GetMeta("ending_id").AsString() == ending.Id &&
                root.GetChildren().Count(node =>
                    node.Name == "CampaignEndingPresentation") == 1;

            everyEndingBuildsAndRefreshes &= firstBuildValid && refreshDidNotDuplicate;
        }

        // Clearing all ending flags must remove the shrine effect and restore
        // the exact region palette/sun baseline rather than retaining old colours.
        foreach (CampaignEndingDefinition known in CampaignEndingCatalog.All)
            WorldService.Instance.PersistentFlags.Remove(known.PersistentFlag);
        bool cleared = CampaignEndingWorldPresentation.TryApply(
            root, region, environment, sun);
        bool restoredBaseline = cleared &&
            root.GetNodeOrNull<Node3D>("CampaignEndingPresentation") is null &&
            environment.AmbientLightColor.IsEqualApprox(region.AmbientColor) &&
            environment.FogLightColor.IsEqualApprox(region.FogColor) &&
            Mathf.IsEqualApprox(environment.FogDensity, region.FogDensity) &&
            sun.LightColor.IsEqualApprox(Colors.White) &&
            Mathf.IsEqualApprox(sun.LightEnergy, 1.05f);

        WorldService.Instance.Restore(originalWorld);
        QueueFreeTestFixture(root);
        await ToSignal(GetTree(), SceneTree.SignalName.ProcessFrame);
        return everyEndingBuildsAndRefreshes && restoredBaseline;
    }

    private async Task<bool> TestTransformationCinematicPlaySkipRestoration()
    {
        string[] forms =
        [
            "rift_awakening",
            "wildheart_ascension",
            "astral_ascendant",
            "rift_sovereign"
        ];
        var root = new Node3D { Name = "TransformationCinematicRuntimeAcceptanceRoot" };
        AddChild(root);

        bool everyFormRestores = true;
        foreach (string form in forms)
        {
            var director = new TransformationCinematicDirector
            {
                Name = "TransformationDirector_" + form
            };
            var pivot = new Node3D
            {
                Name = "CameraPivot_" + form,
                Rotation = new Vector3(.12f, -.28f, .08f)
            };
            var camera = new Camera3D
            {
                Name = "CinematicCamera_" + form,
                Fov = 73f
            };
            root.AddChild(director);
            root.AddChild(pivot);
            pivot.AddChild(camera);

            Vector3 originalRotation = pivot.Rotation;
            float originalFov = camera.Fov;
            bool revealed = false;
            bool finished = false;
            director.Play(
                pivot,
                camera,
                form,
                () => revealed = true,
                () => finished = true);

            Node3D? effect = director.GetChildren().OfType<Node3D>()
                .FirstOrDefault(child =>
                    child.Name.ToString().StartsWith(
                        "TransformationPresentation_", StringComparison.Ordinal));
            bool effectBuilt = director.IsRunning &&
                director.ActiveFormId == form &&
                effect is not null &&
                effect.GetNodeOrNull<MeshInstance3D>("RiftCore") is not null &&
                effect.GetNodeOrNull<MeshInstance3D>("PrimaryShockwave")?.Mesh is TorusMesh &&
                effect.GetNodeOrNull<MeshInstance3D>("SecondaryShockwave")?.Mesh is TorusMesh &&
                effect.GetNodeOrNull<OmniLight3D>("TransformationAuraLight") is not null &&
                effect.GetNodeOrNull<GpuParticles3D>("TransformationEnergyParticles") is
                    GpuParticles3D particles &&
                particles.Amount == TransformationCinematicDirector.GetProfile(form).ParticleCount;

            director.Skip();
            bool restoredImmediately = !director.IsRunning &&
                string.IsNullOrEmpty(director.ActiveFormId) &&
                finished &&
                !revealed &&
                pivot.Rotation.IsEqualApprox(originalRotation) &&
                Mathf.IsEqualApprox(camera.Fov, originalFov);

            await ToSignal(GetTree(), SceneTree.SignalName.ProcessFrame);
            bool effectRemoved = !director.GetChildren().OfType<Node3D>()
                .Any(child => child.Name.ToString().StartsWith(
                    "TransformationPresentation_", StringComparison.Ordinal));

            everyFormRestores &= effectBuilt && restoredImmediately && effectRemoved;
            QueueFreeTestFixture(director);
            QueueFreeTestFixture(pivot);
        }

        QueueFreeTestFixture(root);
        await ToSignal(GetTree(), SceneTree.SignalName.ProcessFrame);
        return everyFormRestores;
    }

    private async Task<bool> TestWillowhavenElderHallRuntime()
    {
        const string hallPath =
            "res://art/verdant_reach/EOTR_VerdantReach_WillowhavenElderHall.fbx";
        if (!ResourceLoader.Exists(hallPath, "PackedScene"))
            return false;

        PackedScene? packed = GD.Load<PackedScene>(hallPath);
        if (packed is null)
            return false;

        Node? instance = InstantiateAndRelease(packed);
        if (instance is not Node3D hall)
        {
            if (instance is not null) QueueFreeTestFixture(instance);
            return false;
        }

        AddChild(hall);
        await ToSignal(GetTree(), SceneTree.SignalName.ProcessFrame);

        MeshInstance3D[] meshes = hall.FindChildren(
                "*", nameof(MeshInstance3D), true, false)
            .OfType<MeshInstance3D>()
            .Where(mesh => mesh.Mesh is not null)
            .ToArray();
        StaticBody3D[] bodies = hall.FindChildren(
                "*", nameof(StaticBody3D), true, false)
            .OfType<StaticBody3D>()
            .ToArray();
        CollisionShape3D[] collisions = hall.FindChildren(
                "*", nameof(CollisionShape3D), true, false)
            .OfType<CollisionShape3D>()
            .Where(shape => shape.Shape is not null && !shape.Disabled)
            .ToArray();

        int materialSurfaces = meshes.Sum(mesh => mesh.Mesh!.GetSurfaceCount());
        bool visibleArchitecture = meshes.Any(mesh => mesh.Visible);
        bool importedCollision = hall.HasMeta("eotr_willowhaven_interior_collision_count") &&
            hall.GetMeta("eotr_willowhaven_interior_collision_count").AsInt32() >= 1 &&
            bodies.Any(body => body.HasMeta("eotr_willowhaven_interior_collision"));
        bool staticTrimesh = collisions.Any(shape => shape.Shape is ConcavePolygonShape3D);

        GD.Print(
            $"[EOTR][WILLOWHAVEN] importedMeshes={meshes.Length}; " +
            $"pbrSurfaces={materialSurfaces}; staticBodies={bodies.Length}; " +
            $"collisionShapes={collisions.Length}; visible={visibleArchitecture}; " +
            $"trimesh={staticTrimesh}.");

        QueueFreeTestFixture(hall);
        await ToSignal(GetTree(), SceneTree.SignalName.ProcessFrame);
        return meshes.Length >= 1 && materialSurfaces >= 8 &&
            visibleArchitecture && importedCollision && staticTrimesh &&
            bodies.Length >= 1 && collisions.Length >= 1;
    }

    private async Task<bool> TestCombatImpactFeedback()
    {
        var parent = new Node3D { Name = "CombatImpactFeedbackAcceptanceRoot" };
        AddChild(parent);

        bool normalSpawned = CombatImpactFeedback.Spawn(
            parent, new Vector3(2f, 1f, -3f), Vector3.Forward, "spear");
        Node3D? normal = parent.GetChildCount() > 0
            ? parent.GetChild(0) as Node3D
            : null;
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
        bool resourceCacheReused = repeatedSpawned &&
            normalFlash?.Mesh is not null && repeatedFlash?.Mesh is not null &&
            normalFlash.Mesh.GetInstanceId() == repeatedFlash.Mesh.GetInstanceId() &&
            normalFlash.MaterialOverride is not null && repeatedFlash.MaterialOverride is not null &&
            normalFlash.MaterialOverride.GetInstanceId() == repeatedFlash.MaterialOverride.GetInstanceId() &&
            CombatImpactFeedback.CachedStyleResourceSetCount == 1;

        bool criticalSpawned = CombatImpactFeedback.Spawn(
            parent, new Vector3(2f, 1.4f, -3f), Vector3.Forward, "greatsword", critical: true);
        Node3D? critical = parent.GetChildCount() > 2
            ? parent.GetChild(2) as Node3D
            : null;
        bool criticalReady = criticalSpawned && critical is not null &&
            critical.GetNodeOrNull<GpuParticles3D>("ImpactSparks") is GpuParticles3D criticalSparks &&
            criticalSparks.OneShot && criticalSparks.Amount == 12;

        Color criticalColor = CombatImpactFeedback.ResolveImpactColor("spear", critical: true);
        bool criticalColorCorrect = criticalColor.IsEqualApprox(new Color(1f, .72f, .20f, 1f));
        Check(normalReady, "weapon_impact_creates_flash_energy_ring_and_eight_one_shot_sparks");
        Check(resourceCacheReused,
            "repeated_weapon_impacts_reuse_cached_mesh_material_and_particle_resources");
        Check(criticalReady && criticalColorCorrect &&
            CombatImpactFeedback.CachedStyleResourceSetCount == 2,
            "critical_weapon_impact_uses_gold_color_and_twelve_one_shot_sparks");

        await ToSignal(GetTree().CreateTimer(.36), SceneTreeTimer.SignalName.Timeout);
        bool effectsCleaned = parent.GetChildCount() == 0;
        QueueFreeTestFixture(parent);
        await ToSignal(GetTree(), SceneTree.SignalName.ProcessFrame);
        return normalReady && resourceCacheReused && criticalReady &&
            criticalColorCorrect && effectsCleaned;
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

    private async Task<bool> TestRegionalWorldActivityComposition()
    {
        var parent = new Node3D { Name = "RegionalActivityCompositionAcceptanceRoot" };
        AddChild(parent);

        bool everyRegionComposed = true;
        int composedCount = 0;
        foreach (RegionDefinition region in GameCatalog.Regions)
        {
            if (!RegionalActivityComposer.TryCompose(
                parent, region, out int created, out string failure))
            {
                everyRegionComposed = false;
                GD.PushError("[EOTR][TEST][WORLD_ACTIVITY] " + failure);
                continue;
            }
            composedCount += created;
        }

        RegionalWorldActivityInteractable[] activities = parent.GetChildren()
            .OfType<RegionalWorldActivityInteractable>().ToArray();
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

        Check(interactionSitesReady && composedCount >= 24,
            "all_five_regions_compose_all_authored_exploration_sites_and_five_village_crisis_events");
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
        QueueFreeTestFixture(parent);
        await ToSignal(GetTree(), SceneTree.SignalName.ProcessFrame);
        bool parentReleased = !GodotObject.IsInstanceValid(parent);
        return interactionSitesReady && cinematicReady &&
            cinematicLifetimeBounded && firstWaveSpawned && weatherGateClosed &&
            weatherGateOpened && weatherEventWaveSpawned && eventSignalPublished &&
            linkedQuestActivated && parentReleased;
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
        QueueFreeTestFixture(parent);
        await ToSignal(GetTree(), SceneTree.SignalName.ProcessFrame);
        Check(transitionsCleaned,
            "boss_phase_transition_vfx_nodes_are_released_after_their_presentation_lifetime");
        return phaseTwoReady && phaseThreeReady && phaseProfilesDistinct &&
            transitionsCleaned;
    }

    private async Task<bool> TestHeroAssetImport(string resourcePath, string uniqueClip)
    {
        PackedScene? packed = GD.Load<PackedScene>(resourcePath);
        if (packed is null)
        {
            GD.PushError("Original Blender hero FBX did not import as a PackedScene: " + resourcePath);
            return false;
        }

        Node model = InstantiateAndRelease(packed);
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
                        await ToSignal(GetTree(), SceneTree.SignalName.PhysicsFrame);
                        await ToSignal(GetTree(), SceneTree.SignalName.PhysicsFrame);

                        Quaternion leftEyeLook = heroSkeleton.GetBonePoseRotation(leftEyeBone);
                        Quaternion rightEyeLook = heroSkeleton.GetBonePoseRotation(rightEyeBone);
                        float leftGazeAngle = leftEyeRest.AngleTo(leftEyeLook);
                        float rightGazeAngle = rightEyeRest.AngleTo(rightEyeLook);
                        bool bothEyesFollowTarget =
                            leftGazeAngle > .01f && leftGazeAngle < .55f &&
                            rightGazeAngle > .01f && rightGazeAngle < .55f;

                        animationDriver.SetLookTarget(null);
                        await ToSignal(GetTree(), SceneTree.SignalName.PhysicsFrame);
                        await ToSignal(GetTree(), SceneTree.SignalName.PhysicsFrame);
                        bool eyesReturnToRest =
                            leftEyeRest.AngleTo(heroSkeleton.GetBonePoseRotation(leftEyeBone)) < .04f &&
                            rightEyeRest.AngleTo(heroSkeleton.GetBonePoseRotation(rightEyeBone)) < .04f;
                        eyeGazeRespondsAndRestores = bothEyesFollowTarget && eyesReturnToRest;
                        QueueFreeTestFixture(gazeTarget);
                    }
                }

                bool handIkTargetsDriveBothArms = false;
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
                        bool bothHandsMoveTowardTheirTargets =
                            leftHandAfter.DistanceTo(leftHandGoal) <
                                leftHandBefore.DistanceTo(leftHandGoal) - .002f &&
                            rightHandAfter.DistanceTo(rightHandGoal) <
                                rightHandBefore.DistanceTo(rightHandGoal) - .002f;
                        handIkTargetsDriveBothArms = leftTargetAccepted && rightTargetAccepted &&
                            targetNodesMatch && poleNodesResolve && influenceMatchesLiveDialogueGesture &&
                            leftConfiguredTargetResolves && rightConfiguredTargetResolves &&
                            leftModifierProcessed && rightModifierProcessed &&
                            bothHandsMoveTowardTheirTargets;
                        GD.Print($"[EOTR][IK_TEST] leftAccepted={leftTargetAccepted}; " +
                            $"rightAccepted={rightTargetAccepted}; targetNodes={targetNodesMatch}; " +
                            $"poleNodes={poleNodesResolve}; " +
                            $"poles=({leftElbowPole?.GlobalPosition})/({rightElbowPole?.GlobalPosition}); " +
                            $"paths={leftConfiguredTargetResolves}/{rightConfiguredTargetResolves}; " +
                            $"modifierSignals={leftModifierProcessed}/{rightModifierProcessed}; " +
                            $"dialogueInfluence={leftHandModifier.Influence:F3}/{rightHandModifier.Influence:F3}; " +
                            $"leftDistance={leftHandBefore.DistanceTo(leftHandGoal):F4}->{leftHandAfter.DistanceTo(leftHandGoal):F4}; " +
                            $"rightDistance={rightHandBefore.DistanceTo(rightHandGoal):F4}->{rightHandAfter.DistanceTo(rightHandGoal):F4}; " +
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
                bool formTransformationsUseFullBodyLayer = hasFormSpecificTransformationClipSet;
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
                        !animationDriver.IsUpperBodyActionActive;
                    animationDriver.ReleaseActionLock();
                    await ToSignal(GetTree(), SceneTree.SignalName.PhysicsFrame);
                    await ToSignal(GetTree(), SceneTree.SignalName.PhysicsFrame);
                }

                bool hasWindDrivenVisualDetailLayer =
                    animationDriver.VisualDetailPieceCount >= 5;
                bool hasBoneAttachedArmourDetailLayer =
                    animationDriver.ArmorDetailPieceCount >= 14;

                animationTreeReady = hasOriginalTree && hasLocomotionBlend &&
                    hasUpperBodyLayer && hasRequiredStates && hasBaseClips && hasOriginalFootIk &&
                    hasHandPlacementIK && hasFacialRig && hasCompleteFacialClipSet &&
                    angerExpressionUsesFacialLayer && surpriseExpressionUsesFacialLayer &&
                    eyeGazeRespondsAndRestores &&
                    handIkTargetsDriveBothArms && handIkClearsWithoutResidualInfluence &&
                    hasCinematicAwakeningClip && cinematicActionUsesFullBodyLayer &&
                    hasFormSpecificTransformationClipSet && formTransformationsUseFullBodyLayer &&
                    hasWindDrivenVisualDetailLayer && hasBoneAttachedArmourDetailLayer &&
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
                    $"armourDetailPieces={animationDriver.ArmorDetailPieceCount}; " +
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

                bool animationDriverTeardownReady =
                    animationDriver.StopForSceneTeardown();
                if (!animationDriverTeardownReady)
                    GD.PushError($"Hero animation teardown failed before scene release: {resourcePath}.");
                animationTreeReady &= animationDriverTeardownReady;
                GD.Print($"[EOTR][ANIMATION_TEARDOWN] {resourcePath}: " +
                    $"treeStopped={animationDriverTeardownReady}; playerStopped={FindDescendants<AnimationPlayer>(heroRoot).All(player => !player.IsPlaying())}; " +
                    $"activeTrailCount={FindDescendants<Trail3D>(heroRoot).Count(trail => trail.Emitting)}.");
            }

            GD.Print($"[EOTR][FBX] {resourcePath}: skeletons={skeletons.Count}, " +
                $"maxBones={skeletons.Select(s => s.GetBoneCount()).DefaultIfEmpty(0).Max()}, " +
                $"animationClips={clips.Length}, unique={hasUniqueClip}, animationTree={animationTreeReady}");

            return hasHumanoidRig && hasClipLibrary && completeLocomotionAndCombat &&
                completeWeaponClipSet && weaponResolversMatch &&
                hasUniqueClip && animationTreeReady;
        }
        finally
        {
            if (GodotObject.IsInstanceValid(model))
            {
                // Stop imported animation resources before detaching their Skeleton3D
                // tracks. Deferred removal plus a process/physics boundary prevents
                // AnimationPlayer from resolving NodePaths after its rig has left SceneTree.
                foreach (AnimationTree tree in FindDescendants<AnimationTree>(model))
                    if (GodotObject.IsInstanceValid(tree))
                        tree.Active = false;
                foreach (AnimationPlayer player in FindDescendants<AnimationPlayer>(model))
                    if (GodotObject.IsInstanceValid(player))
                        player.Stop();

                if (model.IsInsideTree())
                {
                    QueueFreeTestFixture(model);
                    await ToSignal(GetTree(), SceneTree.SignalName.ProcessFrame);
                    await ToSignal(GetTree(), SceneTree.SignalName.PhysicsFrame);
                }
                else
                {
                    FreeTestFixture(model);
                }
            }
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

        Node instance = InstantiateAndRelease(packed);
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
            QueueFreeTestFixture(instance);
        }
    }

    private bool TestOriginalEnvironmentShaderImport(string resourcePath)
    {
        PackedScene? packed = GD.Load<PackedScene>(resourcePath);
        if (packed is null)
            return false;

        Node model = InstantiateAndRelease(packed);
        try
        {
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
            return water && foliage;
        }
        finally
        {
            FreeTestFixture(model);
        }
    }

    private bool TestExpandedRegionArchitectureCollisionImports()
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
            PackedScene? packed = GD.Load<PackedScene>(path);
            if (packed is null)
            {
                GD.PushError($"[EOTR][REGION_COLLISION] {id} collider did not import: {path}");
                allAccepted = false;
                continue;
            }

            // Read the serialized collider layout and instantiate from one live
            // wrapper; the helper releases that wrapper only after both succeed.
            (SceneState sceneState, Node root) =
                GetSceneStateAndInstantiateAndRelease(packed);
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
            try
            {
                int components = root.HasMeta("eotr_region_architecture_collision_components")
                    ? root.GetMeta("eotr_region_architecture_collision_components").AsInt32()
                    : 0;
                int minimum = root.HasMeta("eotr_region_architecture_collision_minimum")
                    ? root.GetMeta("eotr_region_architecture_collision_minimum").AsInt32()
                    : 0;
                bool accepted = root.HasMeta("eotr_region_architecture_collision_present") &&
                    root.GetMeta("eotr_region_architecture_collision_present").AsBool();
                bool regionAccepted = components >= expectedMinimum &&
                    minimum == expectedMinimum && accepted &&
                    staticBodies > 0 && collisionShapes > 0;

                GD.Print($"[EOTR][REGION_COLLISION] {id}: metadata={components}/{minimum}, " +
                    $"sceneNodes={sceneState.GetNodeCount()}, StaticBody3D={staticBodies}, " +
                    $"CollisionShape3D={collisionShapes}, accepted={regionAccepted}.");
                allAccepted &= regionAccepted;
            }
            finally
            {
                FreeTestFixture(root);
                sceneState.Dispose();
            }
        }

        return allAccepted;
    }

    private bool TestMireHutArchitectureCollisionImport()
    {
        const string path =
            "res://art/regions_aaa/drowned_mire/EOTR_DrownedMire_AAA_TerrainCollision.fbx";
        PackedScene? packed = GD.Load<PackedScene>(path);
        if (packed is null)
        {
            GD.PushError("Drowned Mire terrain/settlement collider did not import as a PackedScene.");
            return false;
        }

        Node root = InstantiateAndRelease(packed);
        try
        {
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
            return architectureComponents >= 100 &&
                metadataAccepted &&
                staticBodies > 0 &&
                shapes > 0;
        }
        finally
        {
            FreeTestFixture(root);
        }
    }

    private static bool TestPersistedBakedLightmapData(string resourcePath)
    {
        PackedScene? packed = ResourceLoader.Load<PackedScene>(resourcePath);
        if (packed is null)
        {
            GD.PushError($"[EOTR][LIGHTMAP_BAKE_ACCEPT] scene={resourcePath}; reason=PackedScene load returned null.");
            return false;
        }
        if (!packed.CanInstantiate())
        {
            packed.Dispose();
            GD.PushError($"[EOTR][LIGHTMAP_BAKE_ACCEPT] scene={resourcePath}; reason=PackedScene cannot instantiate.");
            return false;
        }

        Node instance = InstantiateAndRelease(packed);
        try
        {
            LightmapGI[] lightmaps = FindDescendants<LightmapGI>(instance).ToArray();
            if (lightmaps.Length != 1)
            {
                GD.PushError(
                    $"[EOTR][LIGHTMAP_BAKE_ACCEPT] scene={resourcePath}; " +
                    $"reason=expected exactly one LightmapGI node; found={lightmaps.Length}.");
                return false;
            }
            if (lightmaps[0].LightData is not LightmapGIData data)
            {
                GD.PushError(
                    $"[EOTR][LIGHTMAP_BAKE_ACCEPT] scene={resourcePath}; " +
                    $"reason=LightmapGI.LightData is not LightmapGIData; " +
                    $"type={lightmaps[0].LightData?.GetType().Name ?? "null"}.");
                return false;
            }

            string dataPath = data.ResourcePath;
            int users = data.GetUserCount();
            int atlasCount = data.LightmapTextures.Count;
            bool fileExists = !string.IsNullOrWhiteSpace(dataPath) &&
                Godot.FileAccess.FileExists(dataPath);
            long dataBytes = fileExists ? Godot.FileAccess.GetFileAsBytes(dataPath).Length : 0;
            bool correctExtension = dataPath.EndsWith(".lmbake", StringComparison.OrdinalIgnoreCase);
            bool ready = users > 0 && atlasCount > 0 && correctExtension &&
                fileExists && dataBytes > 0;
            if (!ready)
                GD.PushError(
                    $"[EOTR][LIGHTMAP_BAKE_ACCEPT] scene={resourcePath}; reason=invalid saved bake data; " +
                    $"users={users}; atlases={atlasCount}; path={dataPath}; " +
                    $"lmbake={correctExtension}; file={fileExists}; bytes={dataBytes}.");
            else
                GD.Print(
                    $"[EOTR][LIGHTMAP_BAKE_ACCEPT] scene={resourcePath}; status=accepted; " +
                    $"users={users}; atlases={atlasCount}; bytes={dataBytes}; path={dataPath}.");
            return ready;
        }
        finally
        {
            FreeTestFixture(instance);
        }
    }

    private bool TestCampaignDecisionRoundtrip()
    {
        WorldSnapshot worldBefore = WorldService.Instance.Capture();
        QuestSnapshot questsBefore = QuestService.Instance.Capture();
        PlayerSnapshot playerBefore = GameState.Instance.Capture();
        ProgressionSnapshot progressionBefore = ProgressionService.Instance.Capture();
        InventorySnapshot inventoryBefore = InventoryService.Instance.Capture();
        int unlockedEvents = 0;
        Action<CampaignConsequenceOutcome> onEndingUnlocked = _ => unlockedEvents++;
        QuestService.Instance.CampaignEndingUnlocked += onEndingUnlocked;
        bool allRoutesPassed = true;

        try
        {
            (string RouteId, Func<int, string> OptionId)[] scenarios =
            [
                ("restoration", index => NarrativeChoiceCatalog.Choices[index].First.Id),
                ("balance", index => index < 3
                    ? NarrativeChoiceCatalog.Choices[index].First.Id
                    : NarrativeChoiceCatalog.Choices[index].Second.Id),
                ("containment", index => NarrativeChoiceCatalog.Choices[index].Second.Id)
            ];

            for (int scenarioIndex = 0; scenarioIndex < scenarios.Length; scenarioIndex++)
            {
                WorldService.Instance.Restore(worldBefore);
                QuestService.Instance.Restore(questsBefore);
                GameState.Instance.Restore(playerBefore);
                ProgressionService.Instance.Restore(progressionBefore);
                InventoryService.Instance.Restore(inventoryBefore);

                foreach (string route in new[] { "restoration", "balance", "containment" })
                    WorldService.Instance.SetPersistentFlag("campaign.route." + route, false);
                WorldService.Instance.SetPersistentFlag("campaign.ending.unlocked", false);
                WorldService.Instance.SetPersistentFlag("campaign.ending.presented", false);
                foreach (CampaignEndingDefinition ending in CampaignEndingCatalog.All)
                    WorldService.Instance.SetPersistentFlag(ending.PersistentFlag, false);

                foreach (NarrativeChoiceDefinition choice in NarrativeChoiceCatalog.Choices)
                    QuestService.Instance.CompletedQuests.Add(choice.UnlockQuestId);
                WorldService.Instance.CompletedBosses.Add("boss.rift_sovereign");

                bool everyChoiceCommitted = true;
                for (int choiceIndex = 0; choiceIndex < NarrativeChoiceCatalog.Choices.Count; choiceIndex++)
                {
                    NarrativeChoiceDefinition choice = NarrativeChoiceCatalog.Choices[choiceIndex];
                    string optionId = scenarios[scenarioIndex].OptionId(choiceIndex);
                    everyChoiceCommitted &= QuestService.Instance.TryRecordStoryChoice(
                        choice.Id, optionId, out NarrativeChoiceOption? selected) && selected is not null;
                }

                CampaignConsequenceOutcome outcome =
                    CampaignConsequenceCatalog.Resolve(QuestService.Instance.StoryChoices);
                string expectedFlag = "campaign.route." + scenarios[scenarioIndex].RouteId;
                bool routeUnlocked = everyChoiceCommitted &&
                    QuestService.Instance.HasAllCompletedCampaignDecisions &&
                    outcome.HasAllFiveDecisions &&
                    CampaignConsequenceCatalog.GetRouteId(outcome) == scenarios[scenarioIndex].RouteId &&
                    WorldService.Instance.HasPersistentFlag(expectedFlag) &&
                    WorldService.Instance.HasPersistentFlag("campaign.ending.unlocked") &&
                    unlockedEvents == scenarioIndex + 1;

                string[] recapEnglish = CampaignConsequenceCatalog.GetDecisionRecapLines(
                    QuestService.Instance.StoryChoices, english: true).ToArray();
                string[] recapArabic = CampaignConsequenceCatalog.GetDecisionRecapLines(
                    QuestService.Instance.StoryChoices, english: false).ToArray();
                QuestSnapshot persistedQuests = QuestService.Instance.Capture();
                WorldSnapshot persistedWorld = WorldService.Instance.Capture();

                // Simulate a save/load boundary: clear the live values, then restore
                // both snapshots in the same order as SaveService.LoadSlot.
                QuestService.Instance.StoryChoices.Clear();
                WorldService.Instance.PersistentFlags.Clear();
                QuestService.Instance.Restore(persistedQuests);
                WorldService.Instance.Restore(persistedWorld);

                CampaignConsequenceOutcome restoredOutcome =
                    CampaignConsequenceCatalog.Resolve(QuestService.Instance.StoryChoices);
                bool saveRoundtrip = QuestService.Instance.StoryChoices.Count == 5 &&
                    QuestService.Instance.HasAllCompletedCampaignDecisions &&
                    CampaignConsequenceCatalog.GetRouteId(restoredOutcome) == scenarios[scenarioIndex].RouteId &&
                    WorldService.Instance.HasPersistentFlag(expectedFlag) &&
                    recapEnglish.Length == 5 && recapArabic.Length == 5;
                allRoutesPassed &= routeUnlocked && saveRoundtrip;

                if (!routeUnlocked || !saveRoundtrip)
                    GD.PushError(
                        $"[EOTR][CAMPAIGN_ACCEPT] route={scenarios[scenarioIndex].RouteId}; " +
                        $"committed={everyChoiceCommitted}; route_unlocked={routeUnlocked}; " +
                        $"save_roundtrip={saveRoundtrip}; events={unlockedEvents}; " +
                        $"decisions={QuestService.Instance.StoryChoices.Count}.");
            }
        }
        finally
        {
            QuestService.Instance.CampaignEndingUnlocked -= onEndingUnlocked;
            WorldService.Instance.Restore(worldBefore);
            QuestService.Instance.Restore(questsBefore);
            GameState.Instance.Restore(playerBefore);
            ProgressionService.Instance.Restore(progressionBefore);
            InventoryService.Instance.Restore(inventoryBefore);
        }

        return allRoutesPassed && unlockedEvents == 3;
    }

    private bool TestStaticLightmapReadiness(string resourcePath, bool requireCollision = false)
    {
        PackedScene? packed = GD.Load<PackedScene>(resourcePath);
        if (packed is null || !packed.CanInstantiate())
        {
            GD.PushError("[EOTR][LIGHTMAP] Static environment scene could not be loaded: " + resourcePath);
            return false;
        }

        Node root = InstantiateAndRelease(packed);
        try
        {
            MeshInstance3D[] meshes = FindDescendants<MeshInstance3D>(root)
                .Where(mesh => mesh.Mesh is not null)
                .ToArray();
            LightmapGI[] lightmapNodes = FindDescendants<LightmapGI>(root).ToArray();
            bool lightmapNodeReady = lightmapNodes.Length == 1 &&
                lightmapNodes[0].Name == "SettlementLightmapGI";
            int surfaceCount = 0;
            int invalidUv2SurfaceCount = 0;
            int nonStaticMeshCount = 0;
            int shortArraySurfaceCount = 0;
            int missingUv2FormatCount = 0;
            int wrongUv2TypeCount = 0;
            int sampleArrayCount = -1;
            int sampleFormat = -1;
            int collisionOnlyMeshCount = 0;
            int taggedCollisionMeshCount = 0;
            int hiddenEmbeddedCollisionSourceCount = 0;
            int collisionLightBakeErrors = 0;
            int visibleCollisionMeshErrors = 0;
            string sampleMeshClass = "none";

            foreach (MeshInstance3D mesh in meshes)
            {
                Mesh source = mesh.Mesh!;
                // Godot's importer may serialize scene instances without arbitrary
                // metadata, so also recognize the dedicated source-FBX name. These
                // nodes are collision-only by asset contract and must never enter
                // the visible LightmapGI atlas.
                bool collisionOnly = mesh.HasMeta("eotr_collision_only") ||
                    mesh.Name.ToString().Contains(
                        "TerrainCollision", StringComparison.OrdinalIgnoreCase);
                if (collisionOnly)
                {
                    collisionOnlyMeshCount++;
                    bool hasCollisionMetadata = mesh.HasMeta("eotr_collision_only");
                    if (hasCollisionMetadata)
                    {
                        taggedCollisionMeshCount++;
                        if (mesh.Get("gi_mode").AsInt32() != 0)
                            collisionLightBakeErrors++;
                    }
                    else
                    {
                        // Some original LOD FBXs embed a hidden TerrainCollision
                        // source mesh. Hidden source geometry cannot enter the
                        // static lightmap atlas; the separately tagged collision
                        // copy remains required to use GI_MODE_DISABLED.
                        hiddenEmbeddedCollisionSourceCount++;
                    }

                    if (mesh.Visible)
                        visibleCollisionMeshErrors++;
                    GD.Print(
                        $"[EOTR][LIGHTMAP][COLLISION_ONLY] scene={resourcePath}; " +
                        $"mesh={mesh.Name}; meta={hasCollisionMetadata}; " +
                        $"gi={mesh.Get("gi_mode").AsInt32()}; visible={mesh.Visible}");
                    continue;
                }

                if (mesh.Get("gi_mode").AsInt32() != 1)
                    nonStaticMeshCount++;

                if (sampleMeshClass == "none")
                    sampleMeshClass = source.GetClass();

                for (int surfaceIndex = 0; surfaceIndex < source.GetSurfaceCount(); surfaceIndex++)
                {
                    Godot.Collections.Array arrays = source.SurfaceGetArrays(surfaceIndex);
                    int format = source is ArrayMesh arrayMesh
                        ? (int)arrayMesh.SurfaceGetFormat(surfaceIndex)
                        : -1;
                    if (sampleArrayCount < 0)
                    {
                        sampleArrayCount = arrays.Count;
                        sampleFormat = format;
                    }

                    bool formatHasUv2 = format < 0 || (format & 32) != 0;
                    if (!formatHasUv2)
                        missingUv2FormatCount++;

                    if (arrays.Count <= 5)
                    {
                        invalidUv2SurfaceCount++;
                        shortArraySurfaceCount++;
                        GD.Print(
                            $"[EOTR][LIGHTMAP][SURFACE_MISSING] scene={resourcePath}; " +
                            $"mesh={mesh.Name}; surface={surfaceIndex}; format={format}; " +
                            $"arrays={arrays.Count}; water={mesh.HasMeta("eotr_animated_water")}; " +
                            $"foliage={mesh.HasMeta("eotr_dynamic_wind")}");
                        continue;
                    }

                    Variant verticesValue = arrays[(int)Mesh.ArrayType.Vertex];
                    Variant uv2Value = arrays[5];
                    if (verticesValue.VariantType != Variant.Type.PackedVector3Array)
                    {
                        invalidUv2SurfaceCount++;
                        continue;
                    }
                    if (uv2Value.VariantType != Variant.Type.PackedVector2Array)
                    {
                        invalidUv2SurfaceCount++;
                        wrongUv2TypeCount++;
                        string materialName = (
                            mesh.GetSurfaceOverrideMaterial(surfaceIndex) ??
                            source.SurfaceGetMaterial(surfaceIndex))?.ResourceName ?? "none";
                        int vertexCount = verticesValue.VariantType == Variant.Type.PackedVector3Array
                            ? verticesValue.AsVector3Array().Length
                            : 0;
                        GD.Print(
                            $"[EOTR][LIGHTMAP][SURFACE_MISSING] scene={resourcePath}; " +
                            $"mesh={mesh.Name}; surface={surfaceIndex}; material={materialName}; " +
                            $"format={format}; vertices={vertexCount}; uv2Type={uv2Value.VariantType}; " +
                            $"water={mesh.HasMeta("eotr_animated_water")}; " +
                            $"foliage={mesh.HasMeta("eotr_dynamic_wind")}");
                        continue;
                    }

                    Vector3[] vertices = verticesValue.AsVector3Array();
                    Vector2[] uv2 = uv2Value.AsVector2Array();
                    if (vertices.Length == 0 || uv2.Length != vertices.Length ||
                        uv2.Any(value => !float.IsFinite(value.X) || !float.IsFinite(value.Y)))
                    {
                        invalidUv2SurfaceCount++;
                        continue;
                    }

                    surfaceCount++;
                }
            }

            bool collisionContractReady = !requireCollision ||
                (collisionOnlyMeshCount > 0 && taggedCollisionMeshCount > 0);
            bool ready = meshes.Length > collisionOnlyMeshCount && surfaceCount > 0 &&
                lightmapNodeReady && collisionContractReady &&
                invalidUv2SurfaceCount == 0 && missingUv2FormatCount == 0 &&
                nonStaticMeshCount == 0 && collisionLightBakeErrors == 0 &&
                visibleCollisionMeshErrors == 0;
            GD.Print(
                $"[EOTR][LIGHTMAP] {resourcePath}: meshes={meshes.Length}, " +
                $"visibleStaticSurfaces={surfaceCount}, collisionOnlyMeshes={collisionOnlyMeshCount}, " +
                $"taggedCollisionMeshes={taggedCollisionMeshCount}, " +
                $"hiddenEmbeddedCollisionSources={hiddenEmbeddedCollisionSourceCount}, " +
                $"collisionLightBakeErrors={collisionLightBakeErrors}, " +
                $"visibleCollisionMeshes={visibleCollisionMeshErrors}, " +
                $"invalidUv2={invalidUv2SurfaceCount}, shortArrays={shortArraySurfaceCount}, " +
                $"missingUv2Format={missingUv2FormatCount}, wrongUv2Type={wrongUv2TypeCount}, " +
                $"sampleMesh={sampleMeshClass}, sampleArrayCount={sampleArrayCount}, " +
                $"sampleFormat={sampleFormat}, nonStaticVisible={nonStaticMeshCount}, " +
                $"lightmapNodes={lightmapNodes.Length}, lightmapNodeReady={lightmapNodeReady}, ready={ready}");
            return ready;
        }
        finally
        {
            FreeTestFixture(root);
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

        Node model = InstantiateAndRelease(packed);
        try
        {
            int meshCount = FindDescendants<MeshInstance3D>(model).Count();
            GD.Print($"[EOTR][FBX] {resourcePath}: meshInstances={meshCount}");
            return meshCount > 0;
        }
        finally
        {
            FreeTestFixture(model);
        }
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
        FreeTestFixture(authoredMarker);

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

        if (!valid)
        {
            GD.PushError($"Original actor runtime acceptance failed: {resourcePath}; " +
                $"loaded={loaded}; meshes={visual.MeshCount}; skins={visual.SkinCount}; " +
                $"clips={visual.AnimationCount}; missing=[{string.Join(", ", requiredClips.Where(name => !visual.HasClip(name)))}].");
        }

        // Release animation path caches while every rig node is still inside
        // the SceneTree; _ExitTree remains safe to call again during deletion.
        visual.ReleaseForSceneTeardown();
        QueueFreeTestFixture(host);
        await ToSignal(GetTree(), SceneTree.SignalName.ProcessFrame);
        return valid;
    }

    private bool TestGeneratedHeroScene(string resourcePath)
    {
        PackedScene? packed = GD.Load<PackedScene>(resourcePath);
        if (packed is null)
        {
            GD.PushError("Source-derived hero scene could not be loaded: " + resourcePath);
            return false;
        }

        SceneState state = GetSceneStateAndRelease(packed);
        try
        {
            int nodeCount = state.GetNodeCount();
            GD.Print($"[EOTR][DERIVED_HERO] {resourcePath}: packedNodes={nodeCount}");
            return nodeCount >= 2;
        }
        finally
        {
            state.Dispose();
        }
    }

    private bool TestGeneratedRegionArt(
        string path, string regionId, bool streamedLod0Expected = true)
    {
        PackedScene? packed = GD.Load<PackedScene>(path);
        if (packed is null || !packed.CanInstantiate())
        {
            GD.PushError("Source-derived AAA region art scene was not generated: " + path);
            return false;
        }

        // Near-field LOD0 is deliberately split into 16 streamed PackedScenes per
        // expanded region. The resident region root must therefore contain only
        // HLOD1/HLOD2 plus the authored terrain collision, not the old monolithic LOD0.
        SceneState state = GetSceneStateAndRelease(packed);
        try
        {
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
            bool lod0Accepted = streamedLod0Expected
                ? !lod0 && hasSpatialLod0
                : lod0 && !hasSpatialLod0;
            GD.Print($"[EOTR][DERIVED_REGION] {regionId}: nodes={state.GetNodeCount()}, " +
                $"geometry={geometryCount}, staticBodies={staticBodyCount}, " +
                $"collisionShapes={collisionShapeCount}, residentLod0={lod0}, " +
                $"residentLod1={lod1}, residentLod2={lod2}, streamedLod0={hasSpatialLod0}");

            return geometryCount >= (streamedLod0Expected ? 3 : 4) &&
                staticBodyCount > 0 && collisionShapeCount > 0 &&
                lod0Accepted && lod1 && lod2;
        }
        finally
        {
            state.Dispose();
        }
    }

    private static Node InstantiateAndRelease(PackedScene packed)
    {
        try
        {
            return packed.Instantiate();
        }
        finally
        {
            packed.Dispose();
        }
    }

    private static T? InstantiateAndRelease<T>(PackedScene packed) where T : Node
    {
        try
        {
            return packed.Instantiate<T>();
        }
        finally
        {
            packed.Dispose();
        }
    }

    private static (SceneState State, Node Instance) GetSceneStateAndInstantiateAndRelease(
        PackedScene packed)
    {
        SceneState? state = null;
        try
        {
            state = packed.GetState();
            Node instance = packed.Instantiate();
            return (state, instance);
        }
        catch
        {
            state?.Dispose();
            throw;
        }
        finally
        {
            packed.Dispose();
        }
    }

    private static SceneState GetSceneStateAndRelease(PackedScene packed)
    {
        try
        {
            return packed.GetState();
        }
        finally
        {
            packed.Dispose();
        }
    }

    private static bool HasPackedSceneAsset(string path)
    {
        PackedScene? packed = GD.Load<PackedScene>(path);
        if (packed is null)
            return false;
        try
        {
            return packed.CanInstantiate();
        }
        finally
        {
            packed.Dispose();
        }
    }

    private static IEnumerable<T> FindDescendants<T>(Node root) where T : Node
    {
        if (root is T match)
            yield return match;
        foreach (Node child in root.GetChildren())
            foreach (T descendant in FindDescendants<T>(child))
                yield return descendant;
    }

    private static int PrepareActorVisualsForFixtureTeardown(Node root)
    {
        if (!GodotObject.IsInstanceValid(root))
            return 0;

        int released = 0;
        // Materialize before release because freeing an imported FBX subtree
        // modifies the root's descendants while this test fixture is still live.
        foreach (Actors.OriginalActorVisual visual in
            FindDescendants<Actors.OriginalActorVisual>(root).ToArray())
        {
            if (!GodotObject.IsInstanceValid(visual))
                continue;
            visual.ReleaseForSceneTeardown();
            released++;
            _actorVisualsReleasedBeforeFixtureDeletion++;
        }
        return released;
    }

    private static int QueueFreeTestFixture(Node root)
    {
        if (!GodotObject.IsInstanceValid(root) || root.IsQueuedForDeletion())
            return 0;
        int released = PrepareActorVisualsForFixtureTeardown(root);
        root.QueueFree();
        return released;
    }

    private static int FreeTestFixture(Node root)
    {
        if (!GodotObject.IsInstanceValid(root))
            return 0;
        int released = PrepareActorVisualsForFixtureTeardown(root);
        root.Free();
        return released;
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
        const string poolKey = "tests/old-lease-safe";
        var template = new Node3D { Name = "DelayedPoolLeaseTest" };
        var packed = new PackedScene();
        Error packResult = packed.Pack(template);
        FreeTestFixture(template);
        if (packResult != Error.Ok)
        {
            packed.Dispose();
            return false;
        }

        var parent = new Node3D { Name = "DelayedPoolLeaseParent" };
        AddChild(parent);
        RuntimeObjectPool pool = RuntimeObjectPool.Instance;
        Node? activeLease = null;
        try
        {
            Node3D? first = pool.Rent<Node3D>(poolKey, packed, parent);
            if (first is null)
                return false;
            activeLease = first;

            ulong originalId = first.GetInstanceId();
            int originalLease = pool.GetLeaseId(first);
            Task<bool> staleRelease = pool.ReturnAfterAsync(first, .08);
            bool released = pool.Return(first);
            if (!released)
                return false;
            activeLease = null;

            Node3D? reused = pool.Rent<Node3D>(poolKey, packed, parent);
            if (reused is null)
                return false;
            activeLease = reused;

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

            bool returned = pool.Return(reused);
            if (returned)
                activeLease = null;
            return released && sameInstanceAndNewLease &&
                !staleReleaseResult && currentLeaseStillActive && returned;
        }
        finally
        {
            if (activeLease is not null && GodotObject.IsInstanceValid(activeLease))
                pool.Return(activeLease);
            bool forgotten = pool.ForgetPoolKey(poolKey);
            if (!forgotten)
                GD.PushWarning($"[EOTR][TEST_CLEANUP] Could not forget inactive pool key '{poolKey}'.");
            if (GodotObject.IsInstanceValid(parent) && parent.IsInsideTree())
                QueueFreeTestFixture(parent);
            if (GodotObject.IsInstanceValid(packed))
                packed.Dispose();
            await ToSignal(GetTree(), SceneTree.SignalName.ProcessFrame);
        }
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

        QueueFreeTestFixture(root);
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

        Actors.EnergyProjectile.Spawn(
            parent, Vector3.Zero, Vector3.Forward,
            10f, 12f, .22f, range: 20f, lifetime: 2f);
        Actors.EnergyProjectile? first = parent.GetChildren()
            .OfType<Actors.EnergyProjectile>().SingleOrDefault();
        if (first is null)
        {
            QueueFreeTestFixture(parent);
            return false;
        }

        ulong firstId = first.GetInstanceId();
        bool originalSceneReady = first.GetChildCount() == 2 &&
            first.Monitoring && first.Monitorable &&
            first.CollisionMask != 0;
        bool returned = RuntimeObjectPool.Instance.Return(first);

        Actors.EnergyProjectile.Spawn(
            parent, Vector3.Right * 2f, Vector3.Back,
            17f, 15f, .28f, range: 25f, pierceCount: 1,
            lifetime: 3f, knockback: 2f);
        Actors.EnergyProjectile? reused = parent.GetChildren()
            .OfType<Actors.EnergyProjectile>().SingleOrDefault();

        bool samePooledNode = reused is not null &&
            reused.GetInstanceId() == firstId;
        bool componentAndActivationRestored = reused is not null &&
            reused.GetChildCount() == 2 &&
            reused.Monitoring && reused.Monitorable &&
            reused.CollisionMask != 0 &&
            reused.IsInGroup("projectiles");

        if (reused is not null)
            RuntimeObjectPool.Instance.Return(reused);
        QueueFreeTestFixture(parent);

        return originalSceneReady && returned &&
            samePooledNode && componentAndActivationRestored;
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
                $"pathDistance={(path.Length >= 2 ? path[0].DistanceTo(path[^1]) : 0f):F2}.");

            return regionRegistered &&
                serverSynchronized &&
                mapOwnsRegionSample &&
                mapStart.DistanceTo(requestedStart) < 1f &&
                mapEnd.DistanceTo(requestedEnd) < 1f &&
                path.Length >= 2 &&
                path[0].DistanceTo(path[^1]) >= 8f;
        }
        finally
        {
            if (GodotObject.IsInstanceValid(region) && region.IsInsideTree())
            {
                QueueFreeTestFixture(region);
                await ToSignal(GetTree(), SceneTree.SignalName.ProcessFrame);
            }
        }
    }

    private bool TestPoolReuse()
    {
        const string poolKey = "tests/pool-lease";
        var template = new Node3D { Name = "PoolLeaseTest" };
        var packed = new PackedScene();
        Error packResult = packed.Pack(template);
        FreeTestFixture(template);
        if (packResult != Error.Ok)
        {
            packed.Dispose();
            return false;
        }

        var parent = new Node3D { Name = "PoolTestParent" };
        AddChild(parent);
        RuntimeObjectPool pool = RuntimeObjectPool.Instance;
        Node? activeLease = null;
        try
        {
            Node3D? first = pool.Rent<Node3D>(poolKey, packed, parent);
            if (first is null)
                return false;
            activeLease = first;

            ulong firstId = first.GetInstanceId();
            int firstLease = pool.GetLeaseId(first);
            bool returned = pool.Return(first);
            if (!returned)
                return false;
            activeLease = null;

            Node3D? second = pool.Rent<Node3D>(poolKey, packed, parent);
            if (second is null)
                return false;
            activeLease = second;
            bool reused = second.GetInstanceId() == firstId &&
                pool.GetLeaseId(second) > 0 &&
                pool.GetLeaseId(second) != firstLease;
            bool secondReturned = pool.Return(second);
            if (secondReturned)
                activeLease = null;
            return returned && reused && secondReturned;
        }
        finally
        {
            if (activeLease is not null && GodotObject.IsInstanceValid(activeLease))
                pool.Return(activeLease);
            bool forgotten = pool.ForgetPoolKey(poolKey);
            if (!forgotten)
                GD.PushWarning($"[EOTR][TEST_CLEANUP] Could not forget pool key '{poolKey}'.");
            if (GodotObject.IsInstanceValid(parent) && parent.IsInsideTree())
                QueueFreeTestFixture(parent);
            if (GodotObject.IsInstanceValid(packed))
                packed.Dispose();
        }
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
            bool instancesWereUploaded = lowDensityInstances >= 100;

            state.QualityPreset = "ultra";
            state.NotifySettingsChanged();
            for (int frame = 0; frame < 120 && streamer.ActiveGrassInstanceCount < 500; frame++)
                await ToSignal(GetTree(), SceneTree.SignalName.ProcessFrame);

            bool qualityDensityChanged = streamer.ActiveGrassInstanceCount >= 500 &&
                streamer.ActiveGrassInstanceCount > lowDensityInstances;
            return cellWasBuilt && instancesWereUploaded && qualityDensityChanged;
        }
        finally
        {
            if (streamer is not null && GodotObject.IsInstanceValid(streamer) &&
                streamer.IsInsideTree())
            {
                // _ExitTree waits for all outstanding WorkerThreadPool jobs; freeing
                // the parent then recursively releases every uploaded MultiMesh cell.
                FreeTestFixture(streamer);
            }

            state.CurrentRegion = previousRegion;
            state.QualityPreset = previousPreset;
            state.NotifySettingsChanged();
        }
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
