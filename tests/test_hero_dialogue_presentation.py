import json
import unittest
from pathlib import Path

ROOT = Path(__file__).resolve().parents[1]


def read(path: str) -> str:
    return (ROOT / path).read_text(encoding="utf-8")


class HeroDialoguePresentationTests(unittest.TestCase):
    @classmethod
    def setUpClass(cls):
        cls.blender = read("godot/art/source/generate_eotr_assets.py")
        cls.driver = read("godot/Scripts/Actors/HeroAnimationDriver.cs")
        cls.player = read("godot/Scripts/Actors/PlayerCharacter.cs")
        cls.dialogue = read("godot/Scripts/World/NpcDialogueController.cs")
        cls.asset_workflow = read(".github/workflows/blender-godot-hero-animation.yml")

    def test_original_blender_rig_has_independent_facial_control_bones(self):
        for bone in (
            '"Jaw":', '"Eye_L":', '"Eye_R":', '"Brow_L":', '"Brow_R":',
            '"Eyelid_L":', '"Eyelid_R":'
        ):
            self.assertIn(bone, self.blender)

    def test_four_original_hero_forms_receive_talk_blink_anger_and_surprise_clips(self):
        for clip in (
            '"Dialogue_Talk"', '"Facial_Blink"', '"Facial_Anger"', '"Facial_Surprise"'
        ):
            self.assertIn("add_action(rig, " + clip, self.blender)
        self.assertIn("for spec in FORM_SPECS", self.blender)
        self.assertIn("form_name, object_name, base_color, aura_color, metal_color, style = spec", self.blender)
        self.assertIn("append_hero_asset(manifest, output, hero_dir, spec, \"skinned-character\")", self.blender)

    def test_facial_animation_tracks_are_included_in_animation_tree_filter(self):
        self.assertIn("IsFacialAnimationTrack(trackText)", self.driver)
        self.assertIn('text.Contains("brow", StringComparison.Ordinal)', self.driver)
        self.assertIn('text.Contains("eye", StringComparison.Ordinal)', self.driver)
        self.assertIn('text.Contains("jaw", StringComparison.Ordinal)', self.driver)

    def test_hero_has_two_bone_hand_ik_targets_for_both_arms(self):
        self.assertIn("SetupHandPlacementIK(originalModel)", self.driver)
        for bone in (
            '"LeftUpperArm"', '"LeftLowerArm"', '"LeftHand"',
            '"RightUpperArm"', '"RightLowerArm"', '"RightHand"'
        ):
            self.assertIn(bone, self.driver)
        self.assertIn("SetHandIkTarget", self.driver)
        self.assertIn("ClearHandIkTarget", self.driver)
        self.assertIn("HandIkChainCount", self.driver)

    def test_eye_gaze_is_bound_to_original_eye_bones_and_clamped(self):
        self.assertIn('"Eye_L", "Eye_R"', self.driver)
        self.assertIn("SetLookTarget", self.driver)
        self.assertIn("UpdateFacialEyeGaze", self.driver)
        self.assertIn("SetBonePoseRotation", self.driver)
        self.assertIn("-.34f, .34f", self.driver)
        self.assertIn("-.20f, .20f", self.driver)

    def test_automatic_blink_uses_original_eyelid_bones_and_restores_them(self):
        self.assertIn('"Eyelid_L", "Eyelid_R"', self.driver)
        self.assertIn("_eyelidRestRotations", self.driver)
        self.assertIn("UpdateAutomaticBlink", self.driver)
        self.assertIn("BlinkDurationSeconds = .18f", self.driver)
        self.assertIn("SmoothBlinkCurve", self.driver)
        self.assertIn("GD.Randf() * 2.6f", self.driver)
        self.assertIn("IsBlinking", self.driver)

    def test_authored_facial_expressions_are_playable_without_replacing_the_hero_rig(self):
        self.assertIn("PlayFacialExpression", self.driver)
        self.assertIn('"Facial_Anger"', self.driver)
        self.assertIn('"Facial_Surprise"', self.driver)
        expression = self.driver.split("public bool PlayFacialExpression", 1)[1].split(
            "private void UpdateFacialEyeGaze", 1
        )[0]
        self.assertNotIn("QueueFree", expression)

    def test_player_and_npc_dialogue_drive_pause_safe_hero_presentation(self):
        self.assertIn("SetDialoguePresentation(bool active, Node3D? interlocutor)", self.player)
        self.assertIn("_animationDriver.SetDialogueMode(active)", self.player)
        self.assertIn("_player.SetDialoguePresentation(true, this)", self.dialogue)
        self.assertIn("_player?.SetDialoguePresentation(false, null)", self.dialogue)
        self.assertIn("ProcessModeEnum.Always", self.driver)
        self.assertIn("new Vector3(.27f, 1.16f, -.12f)", self.player)

    def test_runtime_actor_acceptance_checks_imported_face_bones_expression_clips_and_npc_talk(self):
        visual = read("godot/Scripts/Actors/OriginalActorVisual.cs")
        enemy = read("godot/Scripts/Actors/EnemyCharacter.cs")
        npc = read("godot/Scripts/World/NpcDialogueController.cs")
        merchant = read("godot/Scripts/World/ShopkeeperInteractable.cs")
        runner = read("godot/Scripts/Tests/TestRunner.cs")
        self.assertIn("RequiredFacialBones", visual)
        self.assertIn("skeleton.FindBone(bone) >= 0", visual)
        self.assertIn("RequiredFacialClips", visual)
        self.assertIn("HasCompleteFacialPresentation", visual)
        self.assertIn("HasFacialExpressionAnimations", enemy)
        self.assertIn("HasFacialDialogueAnimations", npc)
        self.assertIn("HasFacialDialogueAnimations", merchant)
        self.assertIn("everyActorHasImportedFacialControlsAndExpressions", runner)
        self.assertIn('spawnedBosses.All(actor => actor.HasFacialExpressionAnimations)', runner)

    def test_branching_npc_dialogue_uses_emotional_face_clips_and_returns_to_talk(self):
        catalog = read("godot/Scripts/Core/GameCatalog.cs")
        dialogue = self.dialogue
        runner = read("godot/Scripts/Tests/TestRunner.cs")
        self.assertIn('string Emotion = "neutral"', catalog)
        self.assertIn('"concerned"', catalog)
        self.assertIn('"surprised"', catalog)
        self.assertIn("ResolveDialogueEmotionClip", dialogue)
        self.assertIn('_actorAnimationPlayer.AnimationFinished += OnActorAnimationFinished', dialogue)
        self.assertIn('_actorAnimationPlayer.AnimationFinished -= OnActorAnimationFinished', dialogue)
        self.assertIn('public override void _ExitTree()', dialogue)
        self.assertIn('emotion: line.Emotion', dialogue)
        self.assertIn('emotion: node.Line.Emotion', dialogue)
        self.assertIn('Play("Talk", restart: true)', dialogue)
        self.assertIn("branching_npc_dialogue_uses_authored_facial_emotions_and_returns_to_live_talk", runner)

    def test_runtime_acceptance_drives_both_hand_ik_chains_and_clears_targets(self):
        runner = read("godot/Scripts/Tests/TestRunner.cs")
        driver = read("godot/Scripts/Actors/HeroAnimationDriver.cs")
        for side in ("left", "right"):
            self.assertIn(f'SetHandIkTarget("{side}"', runner)
            self.assertIn(f'ClearHandIkTarget("{side}")', runner)
        self.assertIn('Name = side + "HandTwoBoneIK"', driver)
        self.assertIn('Name = side + "HandTarget"', driver)
        self.assertIn("bothHandsMoveTowardTheirTargets", runner)
        self.assertIn("influenceMatchesLiveDialogueGesture", runner)
        self.assertIn('SetHandIkTarget("left", leftHandGoal, .10f)', runner)
        self.assertIn('SetHandIkTarget("right", rightHandGoal, .24f)', runner)
        self.assertIn("new Vector3(.27f, 1.16f, -.12f)", runner)
        self.assertIn("poleNodesResolve", runner)
        self.assertIn("handIkClearsWithoutResidualInfluence", runner)

    def test_runtime_acceptance_runs_facial_expressions_and_eye_gaze_toward_a_live_target(self):
        runner = read("godot/Scripts/Tests/TestRunner.cs")
        for clip in ("Dialogue_Talk", "Facial_Blink", "Facial_Anger", "Facial_Surprise"):
            self.assertIn(f'"{clip}"', runner)
        self.assertIn('PlayFacialExpression("Facial_Anger")', runner)
        self.assertIn('PlayFacialExpression("Facial_Surprise")', runner)
        self.assertIn("SetLookTarget(gazeTarget)", runner)
        self.assertIn("bothEyesFollowTarget", runner)
        self.assertIn("eyesReturnToRest", runner)

    def test_original_hero_uses_native_spring_bone_simulator_for_weighted_nape_hair(self):
        generator = read("godot/art/source/generate_eotr_assets.py")
        driver = read("godot/Scripts/Actors/HeroAnimationDriver.cs")
        runner = read("godot/Scripts/Tests/TestRunner.cs")

        self.assertIn('"Hair_Back_L_02"', generator)
        self.assertIn('"Hair_Back_R_02"', generator)
        self.assertIn('bone="Hair_Back_L_01"', generator)
        self.assertIn('"Hair_BackLock_L_Mid"', generator)
        self.assertIn('"Hair_BackLock_R_Tip"', generator)
        self.assertIn("SpringBoneSimulator3D", driver)
        self.assertIn("SetupHairSecondaryMotion()", driver)
        self.assertIn("simulator.SetExtendEndBone(index, true)", driver)
        self.assertIn("simulator.SetEndBoneLength(index, .095f)", driver)
        self.assertIn("simulator.SetStiffness(index, 1.10f)", driver)
        self.assertIn("simulator.SetDrag(index, .62f)", driver)
        self.assertIn('simulator.Set("settings/" + index + "/center_from", 2)', driver)
        self.assertIn("hairSpringRespondsToExternalForce", runner)
        self.assertIn("ModificationProcessed", runner)
        self.assertIn("GetBoneGlobalPose(leftSpringBone)", runner)
        self.assertIn("springProbeTree.ProcessMode = ProcessModeEnum.Disabled", runner)
        self.assertIn("springProbeTree.ProcessMode = springProbeProcessMode", runner)
        self.assertIn('animationDriver.PlayLocomotionClip("Idle")', runner)
        self.assertIn("springProbeRestoredAnimationTree", runner)
        self.assertIn("ExternalForce = new Vector3(.35f, .03f, .18f)", runner)
        self.assertIn("leftSpringAngle > .002f && rightSpringAngle > .002f", runner)

    def test_enlarged_hero_fbx_files_are_tracked_as_derivatives_while_unity_sources_stay_immutable(self):
        manifest = json.loads(
            read("godot/metadata/GODOT_ASSET_TRANSFER.json")
        )
        transfer = manifest["verified_binary_assets"]["fbx"]
        heroes = [
            item for item in transfer["assets"]
            if item["godot_path"].startswith("godot/art/characters/EOTR_Hero_")
        ]
        self.assertEqual(len(heroes), 4)
        actor_manifest_path = ROOT / "godot/art/source/EOTR_Godot_Actor_Expansion_Manifest.json"
        expected_identical = 16 if actor_manifest_path.is_file() else 49
        expected_regenerated = 41 if actor_manifest_path.is_file() else 8
        self.assertEqual(transfer["byte_identical_count"], expected_identical)
        self.assertEqual(transfer["regenerated_derivative_count"], expected_regenerated)
        for hero in heroes:
            self.assertEqual(hero["transfer_mode"], "regenerated_godot_derivative")
            self.assertGreater(hero["godot_bytes"], hero["bytes"])
            self.assertTrue(hero["godot_git_blob_sha1"])
            # Unity's source size and blob hash remain independent of Godot output.
            self.assertGreater(hero["bytes"], 0)
            self.assertTrue(hero["git_blob_sha1"])

    def test_blender_pipeline_generates_additive_assets_without_overwriting_original_unity_art(self):
        self.assertIn("godot/art/source/generate_eotr_assets.py", self.asset_workflow)
        self.assertIn("sha256sum --check", self.asset_workflow)
        self.assertIn("git diff --exit-code -- Tools/Blender Assets/EchoesOfTheRift/Art/Generated",
                      self.asset_workflow)
        self.assertIn("git add godot/art/characters godot/art/verdant_reach", self.asset_workflow)


if __name__ == "__main__":
    unittest.main()
