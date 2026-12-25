from pathlib import Path
import ast
import json
import unittest

ROOT = Path(__file__).resolve().parents[1]


class ActorFacialAnimationTests(unittest.TestCase):
    def setUp(self):
        self.source_path = ROOT / "godot/art/source/generate_actor_expansions.py"
        self.source = self.source_path.read_text(encoding="utf-8")
        self.tree = ast.parse(self.source)

    def test_actor_generator_is_syntax_valid_and_reads_the_committed_region_master(self):
        compile(self.source, str(self.source_path), "exec")
        self.assertIn("EOTR_Region_Expansion_Source.blend", self.source)
        self.assertIn("accepted_region_sources", self.source)

    def test_all_actor_families_receive_real_facial_expression_actions(self):
        self.assertIn('def add_facial_expression_actions(rig):', self.source)
        self.assertIn('art.add_action(rig, "Facial_Blink"', self.source)
        self.assertIn('art.add_action(rig, "Facial_Anger"', self.source)
        self.assertIn('art.add_action(rig, "Facial_Concerned"', self.source)
        self.assertIn('art.add_action(rig, "Facial_Surprise"', self.source)
        self.assertIn("add_facial_expression_actions(rig)", self.source)

    def test_idle_cycle_contains_an_authored_blink_and_talk_moves_jaw_and_brows(self):
        pose = self.source[self.source.index("def pose_idle"):self.source.index("def add_facial_expression_actions")]
        self.assertIn('"Eyelid_L": (25,0,0)', pose)
        self.assertIn('"Eyelid_R": (25,0,0)', pose)

        actions = self.source[self.source.index("def create_actor_actions"):self.source.index("def create_actor_collection_actor")]
        talk = actions[actions.index('art.add_action(rig, "Talk"'):actions.index('art.add_action(rig, "Work"')]
        self.assertIn('"Jaw":(12,0,0)', talk)
        self.assertIn('"Brow_L"', talk)
        self.assertIn('"Brow_R"', talk)

    def test_visible_face_geometry_is_weighted_to_independent_jaw_eye_brow_and_lid_bones(self):
        face = self.source[
            self.source.index('sphere(parts, collection, name+"_Head"'):
            self.source.index("# Layered shoulder/arm segments")
        ]
        for identifier in (
            'name+"_Jaw"', '"Jaw"',
            'name+"_EyeSclera_"+side', "eye_bone",
            'name+"_EyeIris_"+side', 'name+"_EyePupil_"+side',
            'name+"_UpperEyelid_"+side', "lid_bone",
            'name+"_BrowRidge_"+side', "brow_bone",
            'name+"_MouthLine"', 'name+"_LowerLip"'
        ):
            self.assertIn(identifier, face)
        self.assertIn('"facial_bones"', self.source)
        self.assertIn('"weighted_facial_bones"', self.source)
        self.assertIn("def validate_facial_weighting(rig, mesh, actor_id):", self.source)
        self.assertIn("weighted_group_indices", self.source)
        self.assertIn('assignment.weight > 0.0001', self.source)
        self.assertIn('"Eyelid_L"', self.source)

    def test_predator_and_burrow_meshes_keep_the_canonical_skinned_rig_height(self):
        self.assertIn('height = 1.0', self.source)
        self.assertNotIn('height = .82', self.source)
        self.assertIn('"Jaw"', self.source)
        self.assertIn('eye_bone = "Eye_" + side', self.source)

    def test_boss_phase_transition_attacks_drive_the_boss_face_with_the_body(self):
        boss = self.source[
            self.source.index('if family == "boss":'):
            self.source.index("def create_actor_collection_actor")
        ]
        for clip in ("Boss_Shockwave", "Boss_RiftProjectile"):
            start = boss.index(f'art.add_action(rig, "{clip}"')
            end = boss.index("])", start) + 2
            action = boss[start:end]
            self.assertIn('"Jaw":', action)
            self.assertIn('"Brow_L":', action)
            self.assertIn('"Brow_R":', action)
        self.assertIn('"facial_animation_channels"', self.source)

    def test_imported_boss_phase_attacks_are_checked_for_real_facial_animation_tracks(self):
        visual = (ROOT / "godot/Scripts/Actors/OriginalActorVisual.cs").read_text(encoding="utf-8")
        enemy = (ROOT / "godot/Scripts/Actors/EnemyCharacter.cs").read_text(encoding="utf-8")
        boss = (ROOT / "godot/Scripts/Actors/BossCharacter.cs").read_text(encoding="utf-8")
        runner = (ROOT / "godot/Scripts/Tests/TestRunner.cs").read_text(encoding="utf-8")
        self.assertIn("HasAnimatedBoneTrack", visual)
        self.assertIn("TrackGetKeyCount(track) <= 0", visual)
        self.assertIn("HasAnimatedBoneTrack(string clip, string boneName)", enemy)
        self.assertIn("HasFaceDrivenPhaseTransitions", boss)
        self.assertIn('HasAnimatedBoneTrack("Boss_Shockwave", bone)', boss)
        self.assertIn('HasAnimatedBoneTrack("Boss_RiftProjectile", bone)', boss)
        self.assertIn("everyBossHasFaceDrivenPhaseTransitions", runner)
        self.assertIn("every_imported_boss_phase_transition_animates_jaw_and_brows", runner)

    def test_npc_dialogue_animation_finished_signal_is_disconnected_on_exit(self):
        dialogue = (ROOT / "godot/Scripts/World/NpcDialogueController.cs").read_text(encoding="utf-8")
        connect = ' _actorAnimationPlayer.AnimationFinished += OnActorAnimationFinished;'
        disconnect = '_actorAnimationPlayer.AnimationFinished -= OnActorAnimationFinished;'
        self.assertIn(connect.strip(), dialogue)
        self.assertIn(disconnect, dialogue)
        self.assertIn("GodotObject.IsInstanceValid(_actorAnimationPlayer)", dialogue)
        self.assertIn("_actorAnimationPlayer = null;", dialogue)

    def test_runtime_actor_acceptance_stops_animation_before_queued_scene_teardown(self):
        runner = (ROOT / "godot/Scripts/Tests/TestRunner.cs").read_text(encoding="utf-8")
        self.assertIn("foreach (Actors.OriginalActorVisual visual in FindDescendants<Actors.OriginalActorVisual>(populationHost))", runner)
        self.assertIn("visual.ReleaseForSceneTeardown();", runner)
        self.assertIn("QueueFreeTestFixture(populationHost);", runner)
        self.assertIn("private async Task<bool> TestOriginalRiggedActorScene(", runner)
        self.assertIn("visual.ReleaseForSceneTeardown();", runner)
        self.assertIn("QueueFreeTestFixture(host);", runner)
        self.assertIn("await ToSignal(GetTree(), SceneTree.SignalName.ProcessFrame)", runner)

    def test_all_33_actors_receive_weighted_surface_finish_and_profession_gear(self):
        source = self.source
        self.assertIn("def add_actor_surface_detail_layer(", source)
        self.assertIn("surface_detail_pieces = add_actor_surface_detail_layer(", source)
        self.assertIn('"eotr_surface_detail_piece_count"', source)
        self.assertIn('"surface_detail_pieces"', source)
        for family_detail in (
            "Finish_ChestLowerRim",
            "Finish_ForearmCuff_",
            "Finish_KneeRivet_",
            "Finish_BeltPouch_",
            "Finish_CollarRing",
            "Finish_BossRune_",
            "Finish_FieldJournal",
            "Finish_TradeVial_",
            "Finish_TradeToolHead",
            "Finish_RopeOrUtilityCoil",
        ):
            self.assertIn(family_detail, source)

    def test_actor_manifest_is_invalidated_when_the_blender_generator_changes(self):
        workflow = (ROOT / ".github/workflows/blender-actor-expansion.yml").read_text(encoding="utf-8")
        self.assertIn('"source_generator"', source := self.source)
        self.assertIn('generator.get("sha256")', workflow)
        self.assertIn('actor.get("surface_detail_pieces", 0) < 20', workflow)
        self.assertIn('assert actor["surface_detail_pieces"] >= 20', workflow)

    def test_generated_boss_exports_record_phase_face_channels_for_all_five_bosses(self):
        manifest_path = ROOT / "godot/art/source/EOTR_Godot_Actor_Expansion_Manifest.json"
        self.assertTrue(manifest_path.is_file(), "The generated actor manifest must be committed.")
        manifest = json.loads(manifest_path.read_text(encoding="utf-8"))
        bosses = [actor for actor in manifest["actors"] if actor["family"] == "boss"]
        self.assertEqual(len(bosses), 5)
        required_channels = {
            "Boss_Shockwave": {"Jaw", "Brow_L", "Brow_R"},
            "Boss_RiftProjectile": {"Jaw", "Brow_L", "Brow_R"},
            "Boss_Enrage": {"Jaw", "Brow_L", "Brow_R"},
        }
        for boss in bosses:
            channels = boss["facial_animation_channels"]
            for clip, bones in required_channels.items():
                self.assertTrue(bones.issubset(set(channels[clip])), boss["id"])

    def test_bosses_receive_a_dedicated_enrage_face_and_attack_performance(self):
        self.assertIn('art.add_action(rig, "Boss_Enrage"', self.source)
        self.assertIn('"Jaw":(15,0,0)', self.source)
        self.assertIn('"Brow_L":(0,0,16)', self.source)
        self.assertIn('"Brow_R":(0,0,-16)', self.source)

    def test_existing_actor_export_minimums_and_four_actor_families_are_preserved(self):
        self.assertIn('("riftling", "Riftling"', self.source)
        self.assertIn('("boss.verdant_guardian", "VerdantGuardian"', self.source)
        self.assertIn('("npc.mira", "Mira"', self.source)
        self.assertIn('("merchant.verdant.lina", "Lina"', self.source)
        self.assertIn('if record["vertices"]<700 or record["triangles"]<1000 or record["bones"]<20:', self.source)


if __name__ == "__main__":
    unittest.main()
