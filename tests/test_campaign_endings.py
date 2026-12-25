from pathlib import Path
import unittest


ROOT = Path(__file__).resolve().parents[1]


def read(relative: str) -> str:
    return (ROOT / relative).read_text(encoding="utf-8")


class CampaignEndingTests(unittest.TestCase):
    def test_three_bilingual_endings_have_unique_persistent_flags_and_epilogues(self):
        source = read("godot/Scripts/Core/CampaignEndingCatalog.cs")
        self.assertIn('public const string SealRestoredFlag = "campaign.ending.seal_restored"', source)
        self.assertIn('public const string NamesFreedFlag = "campaign.ending.names_freed"', source)
        self.assertIn('public const string RiftBoundFlag = "campaign.ending.rift_bound"', source)
        self.assertIn('"ending.seal_restored"', source)
        self.assertIn('"ending.names_freed"', source)
        self.assertIn('"ending.rift_bound"', source)
        self.assertIn("TitleArabic", source)
        self.assertIn("TitleEnglish", source)
        self.assertIn("EpilogueArabic", source)
        self.assertIn("EpilogueEnglish", source)
        self.assertIn("Definitions.Count != 3", source)

    def test_orin_unlocks_three_distinct_final_choices_after_the_last_boss(self):
        catalog = read("godot/Scripts/Core/GameCatalog.cs")
        start = catalog.index("private static readonly IReadOnlyDictionary<string, DialogueNodeDefinition> OrinDialogueGraph")
        end = catalog.index("private static IReadOnlyDictionary<string, DialogueNodeDefinition> BuildQuestDialogueGraph", start)
        orin = catalog[start:end]
        self.assertIn('new("orin_boss"', orin)
        self.assertIn("CampaignFinaleUnlockConditions()", orin)
        self.assertIn('DialogueConditionType.QuestCompleted, "quest.citadel.void_vault"', catalog)
        self.assertIn("CampaignFinaleUnlockConditions()", orin)
        for choice in ("orin_choose_seal", "orin_choose_names", "orin_choose_rift"):
            self.assertIn(f'new("{choice}"', orin)
        for outcome_flag in (
            "CampaignEndingCatalog.SealRestoredFlag",
            "CampaignEndingCatalog.NamesFreedFlag",
            "CampaignEndingCatalog.RiftBoundFlag",
        ):
            self.assertIn(outcome_flag, orin)
        self.assertIn('CampaignEndingChoiceConditions("ending.names_freed")', orin)
        self.assertIn('CampaignEndingChoiceConditions("ending.rift_bound")', orin)
        ending_source = read("godot/Scripts/Core/CampaignEndingCatalog.cs")
        self.assertIn("RequiredStoryEvidence", ending_source)
        for witness_flag in (
            "story.orin.shared_record",
            "story.sahar.sample_examined",
            "story.eira.blueglass_research",
            "story.salim.chapel_route",
            "story.veyra.seal_fragment",
            "story.orin.forbidden_ledger",
            "story.marek.forge_oath",
            "story.baran.ember_clay",
            "story.helia.wind_map",
        ):
            self.assertIn(witness_flag, ending_source)

    def test_each_ending_is_saved_and_the_matching_epilogue_can_be_revisited(self):
        catalog = read("godot/Scripts/Core/GameCatalog.cs")
        for node in ("orin_ending_seal", "orin_ending_names", "orin_ending_rift"):
            self.assertIn(f'new("{node}"', catalog)
        for method in ("CampaignEndingChoiceConditions", "RecordedCampaignEndingConditions"):
            self.assertIn(method, catalog)
        self.assertIn("DialogueConditionType.PersistentFlagNotSet", catalog)
        self.assertIn("DialogueConditionType.PersistentFlagSet", catalog)

    def test_campaign_journal_shows_the_saved_ending_in_arabic_and_english(self):
        campaign = read("godot/Scripts/Core/CampaignProgressionCatalog.cs")
        self.assertIn("CampaignEndingCatalog.Resolve(persistentFlags)", campaign)
        self.assertIn("ending.TitleArabic", campaign)
        self.assertIn("ending.TitleEnglish", campaign)
        self.assertIn("ending.EpilogueArabic", campaign)
        self.assertIn("ending.EpilogueEnglish", campaign)
        self.assertIn("Final choice unlocked: speak with Orin", campaign)

    def test_runtime_acceptance_checks_mutually_exclusive_ending_save_flags(self):
        runner = read("godot/Scripts/Tests/TestRunner.cs")
        self.assertIn("CampaignEndingCatalog.Validate", runner)
        self.assertIn("CampaignEndingCatalog.Resolve(conflictingEndingFlags) is null", runner)
        self.assertIn("campaign_ending_choice_is_persistent_exclusive_and_conflicting_save_flags_fail_closed", runner)


    def test_each_of_three_endings_has_five_bilingual_region_responses(self):
        source = read("godot/Scripts/World/CampaignEndingReactionCatalog.cs")
        for ending in ("ending.seal_restored", "ending.names_freed", "ending.rift_bound"):
            self.assertIn(ending, source)
        for npc in (
            "npc.mira", "npc.rami", "npc.sahar", "npc.nabil", "npc.verdant.alen",
            "npc.ember.marek", "npc.ember.baran",
            "npc.frost.eira", "npc.frost.helia",
            "npc.mire.salim", "npc.mire.sada",
            "npc.citadel.veyra", "npc.citadel.orin",
        ):
            self.assertIn(npc, source)
        self.assertIn("Reactions.Count == CampaignEndingCatalog.Count * NpcIds.Count", source)
        self.assertIn("Reaction.Arabic", source)
        self.assertIn("Reaction.English", source)

    def test_reactions_resolve_only_from_one_saved_outcome_and_have_unique_seen_flags(self):
        source = read("godot/Scripts/World/CampaignEndingReactionCatalog.cs")
        self.assertIn("CampaignEndingCatalog.Resolve(flags)", source)
        self.assertIn("SeenReactionFlag(npcId, ending.Id)", source)
        self.assertIn("SetPersistentFlag(", source)
        self.assertIn("TryGetReaction(", source)
        self.assertIn("MarkReactionSeen(", source)

    def test_npc_dialogue_prioritizes_one_time_ending_reaction_without_losing_quest_flow(self):
        source = read("godot/Scripts/World/NpcDialogueController.cs")
        self.assertIn("CampaignEndingReactionCatalog.TryGetReaction", source)
        self.assertIn("CampaignEndingReactionCatalog.MarkReactionSeen", source)
        self.assertIn("if (_campaignEndingReaction is not null)", source)
        self.assertIn("_campaignEndingReaction = null;", source)
        self.assertIn("CampaignEndingReactionCatalog", source)

    def test_runtime_smoke_tests_every_ending_reaction_and_save_flag_scope(self):
        runner = read("godot/Scripts/Tests/TestRunner.cs")
        self.assertIn("CampaignEndingReactionCatalog.Validate", runner)
        self.assertIn("CampaignEndingReactionCatalog.RequiredNpcIds", runner)
        self.assertIn("all_thirteen_settlement_residents_have_three_one_time_bilingual_ending_reactions", runner)
        self.assertIn("uniqueEndingReactionFlags.Count == 39", runner)

    def test_campaign_ending_visual_and_music_state_reconcile_on_save_restore(self):
        world = read("godot/Scripts/Systems/WorldService.cs")
        self.assertIn("private void RefreshCampaignEndingState(bool playStinger = false)", world)
        self.assertIn("RefreshCampaignEndingState();", world)
        self.assertIn("CampaignEndingCatalog.Resolve(savedEndingFlags)", world)
        self.assertIn("AudioManager.Instance?.SetCampaignEndingMusic(ending.Id)", world)
        self.assertIn('CurrentMusicState.StartsWith("ending"', world)

    def test_every_original_hero_form_receives_the_rig_attached_cloth_detail_layer(self):
        driver = read("godot/Scripts/Actors/HeroAnimationDriver.cs")
        runner = read("godot/Scripts/Tests/TestRunner.cs")
        detail = read("godot/Scripts/Actors/HeroVisualDetailLayer.cs")
        self.assertIn("VisualDetailPieceCount => _visualDetailPieceCount", driver)
        self.assertIn("HeroVisualDetailLayer.Apply(", driver)
        self.assertIn("correctVisualDetailLayer = driver.VisualDetailPieceCount >= 5", runner)
        self.assertIn("EOTR_AAA_Cloth_Chest", detail)
        self.assertIn("EOTR_AAA_Cloth_Hips", detail)

    def test_runtime_exercises_all_four_transformation_cinematics_and_skip_restore(self):
        runner = read("godot/Scripts/Tests/TestRunner.cs")
        director = read("godot/Scripts/Actors/TransformationCinematicDirector.cs")
        for form in (
            "rift_awakening",
            "wildheart_ascension",
            "astral_ascendant",
            "rift_sovereign",
        ):
            self.assertIn(f'"{form}"', runner)
            self.assertIn(f'"{form}"', director)
        self.assertIn("director.Play(", runner)
        self.assertIn("director.Skip()", runner)
        self.assertIn("pivot.Rotation.IsEqualApprox(originalRotation)", runner)
        self.assertIn("Mathf.IsEqualApprox(camera.Fov, originalFov)", runner)
        self.assertIn("effectRemoved", runner)
        self.assertIn("four_transformation_cinematics_play_skip_and_restore_camera_and_effect_state", runner)

    def test_campaign_endings_play_a_unique_one_shot_only_when_the_choice_is_committed(self):
        audio = read("godot/Scripts/Systems/AudioManager.cs")
        world = read("godot/Scripts/Systems/WorldService.cs")
        runner = read("godot/Scripts/Tests/TestRunner.cs")
        for ending, cue in (
            ("ending.seal_restored", "ending_sting_seal"),
            ("ending.names_freed", "ending_sting_names"),
            ("ending.rift_bound", "ending_sting_rift"),
        ):
            self.assertIn(f'"{ending}" => "{cue}"', audio)
            self.assertIn(f'_cueSamples["{cue}"]', audio)
        self.assertIn("PlayCampaignEndingStinger(ending.Id)", world)
        self.assertIn("RefreshCampaignEndingState(playStinger: value)", world)
        self.assertIn("private void RefreshCampaignEndingState(bool playStinger = false)", world)
        self.assertIn("ResolveCampaignEndingCue", runner)
        self.assertIn("each_campaign_ending_has_a_distinct_original_one_shot_stinger", runner)

    def test_campaign_endings_select_three_distinct_procedural_music_motifs(self):
        audio = read("godot/Scripts/Systems/AudioManager.cs")
        world = read("godot/Scripts/Systems/WorldService.cs")
        runner = read("godot/Scripts/Tests/TestRunner.cs")
        for ending, state in (
            ("ending.seal_restored", "ending_seal"),
            ("ending.names_freed", "ending_names"),
            ("ending.rift_bound", "ending_rift"),
        ):
            self.assertIn(f'"{ending}" => "{state}"', audio)
        for state in ("ScoreState.EndingSeal", "ScoreState.EndingNames", "ScoreState.EndingRift"):
            self.assertIn(state, audio)
        self.assertIn("SetCampaignEndingMusic(ending.Id)", world)
        self.assertIn("each_saved_campaign_ending_selects_a_distinct_supported_procedural_score_state", runner)

    def test_campaign_endings_have_region_specific_mobile_world_presentation_profiles(self):
        source = read("godot/Scripts/World/CampaignEndingWorldPresentation.cs")
        world_builder = read("godot/Scripts/World/WorldBuilder.cs")
        for ending in ("ending.seal_restored", "ending.names_freed", "ending.rift_bound"):
            self.assertIn(ending, source)
        self.assertIn("MapLocationKind.Shrine", source)
        self.assertIn("profile.ParticleCount", source)
        self.assertIn("GpuParticles3D", source)
        self.assertIn("CampaignEndingWorldPresentation.TryApply(this, _region, environment, sun)", world_builder)
        self.assertIn("RefreshCampaignEndingPresentation()", world_builder)
        self.assertIn('AddToGroup("world_region_builder")', world_builder)
        self.assertIn('flagId.StartsWith("campaign.ending."', read("godot/Scripts/Systems/WorldService.cs"))

    def test_runtime_exercises_shrine_effect_refresh_and_region_palette_restore(self):
        runner = read("godot/Scripts/Tests/TestRunner.cs")
        source = read("godot/Scripts/World/CampaignEndingWorldPresentation.cs")
        self.assertIn("TestCampaignEndingWorldPresentationRuntime()", runner)
        self.assertIn("CampaignEndingShrineRing", runner)
        self.assertIn("CampaignEndingShrineInnerRing", runner)
        self.assertIn("CampaignEndingShrineLight", runner)
        self.assertIn("CampaignEndingShrineSparks", runner)
        self.assertIn("root.GetChildren().Count(node =>", runner)
        self.assertIn("environment.AmbientLightColor = region.AmbientColor", source)
        self.assertIn("environment.FogLightColor = region.FogColor", source)

    def test_every_ending_region_world_profile_is_checked_for_mobile_bounds(self):
        source = read("godot/Scripts/World/CampaignEndingWorldPresentation.cs")
        runner = read("godot/Scripts/Tests/TestRunner.cs")
        self.assertIn("ValidateProfiles(out string[] issues)", source)
        self.assertIn("keys.Count == CampaignEndingCatalog.Count * GameCatalog.Regions.Count", source)
        self.assertIn("all_fifteen_campaign_ending_region_visual_profiles_use_authored_shrines_and_mobile_effect_budgets", runner)

if __name__ == "__main__":
    unittest.main()
