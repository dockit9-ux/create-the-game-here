import hashlib
import json
import unittest
from pathlib import Path

ROOT = Path(__file__).resolve().parents[1]
GENERATED = ROOT / "Assets/EchoesOfTheRift/Art/Generated"


_MANIFEST_PATH = GENERATED / "EOTR_Art_Manifest.json"
_MANIFEST_DATA = json.loads(_MANIFEST_PATH.read_text(encoding="utf-8")) if _MANIFEST_PATH.is_file() else {}
_HERO_ASSETS = [
    item for item in _MANIFEST_DATA.get("assets", [])
    if item.get("type") == "skinned-character"
]
_REQUIRED_HERO_CLIPS = {
    "Idle", "Walk", "Run", "Attack_Light", "Attack_Heavy", "Dodge",
    "Transform", "Transform_End", "Block", "Parry", "HitReact",
    "Jump", "Fall", "Land", "Interact", "Cast", "Victory", "Defeat",
}
_HAS_TRANSFORM_EXIT_CLIPS = bool(_HERO_ASSETS) and all(
    _REQUIRED_HERO_CLIPS.issubset(set(item.get("animation_clips", [])))
    for item in _HERO_ASSETS
)
_HAS_TERRAIN_COLLIDER = any(
    item.get("type") == "terrain-collider"
    for item in _MANIFEST_DATA.get("assets", [])
)
_HAS_COMPLETE_ART_BATCH = (
    _HAS_TRANSFORM_EXIT_CLIPS
    and _HAS_TERRAIN_COLLIDER
    and len(_MANIFEST_DATA.get("assets", [])) == 8
)


class GeneratedArtPipelineTests(unittest.TestCase):
    @unittest.skipUnless(
        _HAS_COMPLETE_ART_BATCH,
        "Binary asset checks run after the Blender job has generated all eight committed exports."
    )
    def test_committed_blender_assets_have_verified_hashes_and_distinct_form_geometry(self):
        manifest_path = GENERATED / "EOTR_Art_Manifest.json"
        self.assertTrue(manifest_path.is_file(), "Blender-generated asset manifest is missing.")
        manifest = json.loads(manifest_path.read_text(encoding="utf-8"))
        self.assertTrue(manifest["blender_version"].startswith("5.2.5"))
        self.assertEqual(len(manifest["assets"]), 8)

        forms = [item for item in manifest["assets"] if item["type"] == "skinned-character"]
        environments = [item for item in manifest["assets"] if item["type"] == "static-environment"]
        colliders = [item for item in manifest["assets"] if item["type"] == "terrain-collider"]
        self.assertEqual(
            {item["form"] for item in forms},
            {"RiftAwakening", "WildheartAscension", "AstralAscendant", "RiftSovereign"},
        )
        self.assertEqual({item["lod"] for item in environments}, {"LOD0", "LOD1", "LOD2"})
        self.assertEqual(len(colliders), 1)
        self.assertGreaterEqual(colliders[0]["vertices"], 1500)
        self.assertGreaterEqual(colliders[0]["triangles"], 1500)

        form_geometry = set()
        for item in manifest["assets"]:
            asset_path = GENERATED / item["path"]
            self.assertTrue(asset_path.is_file(), asset_path)
            digest = hashlib.sha256(asset_path.read_bytes()).hexdigest()
            self.assertEqual(digest, item["sha256"], item["path"])

            if item["type"] == "skinned-character":
                self.assertGreaterEqual(item["bones"], 18)
                self.assertGreaterEqual(item["deforming_bones"], 17)
                self.assertIn("Idle", item["animation_clips"])
                self.assertIn("Walk", item["animation_clips"])
                self.assertIn("Run", item["animation_clips"])
                self.assertIn("Attack_Light", item["animation_clips"])
                self.assertIn("Attack_Heavy", item["animation_clips"])
                self.assertIn("Dodge", item["animation_clips"])
                for clip_name in _REQUIRED_HERO_CLIPS:
                    self.assertIn(clip_name, item["animation_clips"])
                form_geometry.add(item["vertices"])
            elif item["type"] == "terrain-collider":
                self.assertGreaterEqual(item["vertices"], 1500)
                self.assertGreaterEqual(item["triangles"], 1500)
            else:
                self.assertGreater(item["triangles"], 500)

        self.assertEqual(len(form_geometry), 4, "The four transformation forms must not share identical geometry.")

        source = ROOT / manifest["source_blend"]["path"]
        self.assertTrue(source.is_file())
        self.assertTrue(
            manifest["source_blend"]["path"].startswith("Tools/Blender/Generated/Source/")
        )
        source_digest = hashlib.sha256(source.read_bytes()).hexdigest()
        self.assertEqual(source_digest, manifest["source_blend"]["sha256"])

    def test_regional_interior_pipeline_authors_a_separate_lightmap_uv2_channel(self):
        source = (ROOT / "Tools/Blender/generate_region_expansions.py").read_text(encoding="utf-8")
        self.assertIn('def unwrap_interior_lightmap_uv(obj):', source)
        self.assertIn('data.uv_layers.new(name="LightmapUV")', source)
        self.assertIn("bpy.ops.uv.smart_project(", source)
        self.assertIn('obj["eotr_lightmap_uv_layer"] = "LightmapUV"', source)
        self.assertIn('unwrap_interior_lightmap_uv(room)', source)
        self.assertIn("eotr_lightmap_uv_overlap_policy", source)
        self.assertIn("eotr_lightmap_uv_bounds", source)

    def test_blender_generator_authors_a_distinct_exit_clip_for_each_form(self):
        source = (ROOT / "Tools/Blender/generate_eotr_assets.py").read_text(encoding="utf-8")
        for action_name in (
            "Transform_End", "Block", "Parry", "HitReact", "Jump",
            "Fall", "Land", "Interact", "Cast", "Victory", "Defeat",
        ):
            self.assertIn('add_action(rig, "' + action_name + '"', source)
        self.assertIn('"Block", "Parry", "HitReact"', (
            ROOT / ".github/workflows/blender-art-pipeline.yml"
        ).read_text(encoding="utf-8"))

    def test_unity_importer_builds_rigged_prefabs_animators_and_environment_lod_group(self):
        importer = (
            ROOT / "Assets/EchoesOfTheRift/Editor/GeneratedArtAssetPostprocessor.cs"
        ).read_text(encoding="utf-8")
        for contract in (
            "OnPreprocessModel()",
            "materialImportMode = isTerrainCollider",
            "ModelImporterMaterialImportMode.None",
            "ModelImporterMaterialImportMode.ImportStandard",
            "ModelImporterAnimationType.Generic",
            "ModelImporterAvatarSetup.CreateFromThisModel",
            "OnPostprocessModel(GameObject root)",
            "SkinnedMeshRenderer",
            "BuildHeroPrefab(form)",
            "AnimatorController.CreateAnimatorControllerAtPath",
            "BlendTreeType.Simple1D",
            '"Transform_End", "TransformEnd"',
            "root.AddComponent<LODGroup>()",
            "group.SetLODs",
            "EOTR_VerdantReach_Environment.prefab",
            '"Environment/Collision/EOTR_VerdantReach_TerrainCollision.fbx"',
            "importer.addCollider = isTerrainCollider",
            "MeshCollider",
            "terrainCollider",
        ):
            self.assertIn(contract, importer)
        self.assertNotIn("importer.importMaterials", importer)

    def test_generated_character_prefabs_are_wired_to_live_transformation_switching(self):
        visual_set = (
            ROOT / "Assets/EchoesOfTheRift/Runtime/Transformations/TransformationVisualSet.cs"
        ).read_text(encoding="utf-8")
        controller = (
            ROOT / "Assets/EchoesOfTheRift/Runtime/Transformations/TransformationController.cs"
        ).read_text(encoding="utf-8")
        scene = (
            ROOT / "Assets/EchoesOfTheRift/Editor/ValidationSceneBuilder.cs"
        ).read_text(encoding="utf-8")
        combat = (
            ROOT / "Assets/EchoesOfTheRift/Runtime/Player/PlayerCombatController.cs"
        ).read_text(encoding="utf-8")

        for contract in (
            "public Renderer[] ActivateForm(TransformationForm form)",
            "public Renderer[] RestoreBaseVisual()",
            "activeAnimator = activeEntry.VisualRoot.GetComponentInChildren<Animator>(true)",
            'activeAnimator.SetFloat("MoveSpeed"',
        ):
            self.assertIn(contract, visual_set)
        self.assertIn("visualSet.ActivateForm(definition.Form)", controller)
        self.assertIn("visualSet.RestoreBaseVisual()", controller)
        presentation = controller.split(
            "private void ResolvePresentationReferences()", 1
        )[1].split("private void PlayFormPresentation(", 1)[0]
        self.assertIn("if (visualSet != null)", presentation)
        self.assertIn("presentationAnimator = visualSet.ActiveAnimator", presentation)
        self.assertIn("else if (presentationAnimator == null)", presentation)

        # With a visual set present, only its currently active rig may drive presentation.
        # The legacy Animator lookup is valid solely for actors without a visual set.
        visual_set_branch = presentation.split("if (visualSet != null)", 1)[1].split(
            "else if (presentationAnimator == null)", 1
        )[0]
        self.assertNotIn("GetComponentInChildren<Animator>(true)", visual_set_branch)

        legacy_fallback = presentation.split(
            "else if (presentationAnimator == null)", 1
        )[1].split("if (presentationCamera == null)", 1)[0]
        self.assertIn("presentationAnimator = GetComponentInChildren<Animator>(true)", legacy_fallback)
        self.assertIn("CreateGeneratedTransformationVisualSet(player, warrior, motor)", scene)
        self.assertIn("EOTR_Hero_", scene)
        self.assertIn("visualSet.ActiveAnimator", combat)
        self.assertIn('activationTrigger = "Transform"', controller)

    def test_generated_animation_library_is_driven_by_real_combat_and_traversal_events(self):
        importer = (
            ROOT / "Assets/EchoesOfTheRift/Editor/GeneratedArtAssetPostprocessor.cs"
        ).read_text(encoding="utf-8")
        combat = (
            ROOT / "Assets/EchoesOfTheRift/Runtime/Player/PlayerCombatController.cs"
        ).read_text(encoding="utf-8")
        motor = (
            ROOT / "Assets/EchoesOfTheRift/Runtime/Player/ThirdPersonPlayerMotor.cs"
        ).read_text(encoding="utf-8")
        abilities = (
            ROOT / "Assets/EchoesOfTheRift/Runtime/Abilities/PlayerAbilityCaster.cs"
        ).read_text(encoding="utf-8")
        interaction = (
            ROOT / "Assets/EchoesOfTheRift/Runtime/World/PlayerInteractor.cs"
        ).read_text(encoding="utf-8")
        boss_progression = (
            ROOT / "Assets/EchoesOfTheRift/Runtime/Transformations/TransformationController.cs"
        ).read_text(encoding="utf-8")

        for parameter in (
            '"Block", AnimatorControllerParameterType.Bool',
            '"Falling", AnimatorControllerParameterType.Bool',
            '"Parry", AnimatorControllerParameterType.Trigger',
            '"HitReact", AnimatorControllerParameterType.Trigger',
            '"Jump", AnimatorControllerParameterType.Trigger',
            '"Land", AnimatorControllerParameterType.Trigger',
            '"Interact", AnimatorControllerParameterType.Trigger',
            '"Cast", AnimatorControllerParameterType.Trigger',
            '"Victory", AnimatorControllerParameterType.Trigger',
            '"Defeat", AnimatorControllerParameterType.Trigger',
        ):
            self.assertIn(parameter, importer)
        self.assertIn('AddBooleanState(machine, locomotionState, clips, "Block", "Block")', importer)
        self.assertIn('AddBooleanState(machine, locomotionState, clips, "Fall", "Falling")', importer)

        for contract in (
            "subscribedHealth.PerfectParried += HandlePerfectParry",
            "subscribedHealth.Damaged += HandlePlayerDamaged",
            "subscribedHealth.Died += HandlePlayerDied",
            "subscribedHealth.Damaged -= HandlePlayerDamaged",
            "subscribedHealth.Died -= HandlePlayerDied",
            'TriggerAnimation("Parry")',
            'TriggerAnimation("HitReact")',
            'TriggerAnimation("Defeat")',
            'SetBooleanAnimationParameter("Block", blocking)',
        ):
            self.assertIn(contract, combat)
        self.assertIn('TriggerAnimation("Jump")', motor)
        self.assertIn('TriggerAnimation("Land")', motor)
        self.assertIn('SetAnimationBool("Falling", falling)', motor)
        self.assertIn('"Signature"', abilities)
        self.assertIn('"Cast"', abilities)
        self.assertIn('targetAnimator.SetTrigger("Interact")', interaction)
        self.assertIn('SetAnimatorTriggerIfPresent(presentationAnimator, "Victory")', boss_progression)

    def test_verdant_reach_region_uses_the_generated_environment_when_it_is_available(self):
        region_builder = (
            ROOT / "Assets/EchoesOfTheRift/Editor/RegionGrayboxSceneBuilder.cs"
        ).read_text(encoding="utf-8")
        for contract in (
            "EOTR_VerdantReach_Environment.prefab",
            "RegionKind.EnchantedForest",
            "InstantiateGeneratedForestEnvironment",
            "if (!hasGeneratedForest)",
        ):
            self.assertIn(contract, region_builder)

    def test_transformation_model_switching_has_unity_play_mode_regressions(self):
        source = (
            ROOT / "Assets/EchoesOfTheRift/Tests/PlayMode/TransformationVisualSetPlayModeTests.cs"
        ).read_text(encoding="utf-8")
        for contract in (
            "Configure_UsesTheBaseHeroAndKeepsAllTransformationModelsHidden",
            "ActivateForm_ShowsOnlyTheSelectedRigAndReturnsItsRenderers",
            "SwitchingForms_HidesThePreviousRigWithoutDuplicatingVisibleCharacters",
            "RestoreBaseVisual_HidesEveryFormAndRestoresTheOriginalHero",
            "ActivateMissingForm_DoesNotHideTheCurrentCharacter",
            "ActivateForm_ExposesAnimatorFromOnlyTheCurrentlyActiveRig",
        ):
            self.assertIn(contract, source)



    def test_godot_import_rejects_missing_uv2_and_prepares_static_interior_lighting(self):
        importer = (
            ROOT / "godot/addons/eotr_art_pipeline/EotrScenePostImportPlugin.cs"
        ).read_text(encoding="utf-8")
        builder = (
            ROOT / "godot/addons/eotr_art_pipeline/EotrArtPipelinePlugin.cs"
        ).read_text(encoding="utf-8")
        for contract in (
            "HasValidLightmapUv2",
            "Mesh.ArrayType.TexUV2",
            "AsVector2Array()",
            "eotr_invalid_uv2_mesh_count",
            "eotr_interior_uv2_valid_room_count",
        ):
            self.assertIn(contract, importer)
        for contract in (
            "ConfigureInteriorStaticLighting",
            "new LightmapGI",
            'lightmap.SetMeta("eotr_bake_status", "pending_editor_gpu_bake")',
            'light.Set("light_bake_mode", 1)',
            "uv2ReadyRooms != expectedRooms",
            "gi_lightmap_texel_scale",
        ):
            self.assertIn(contract, builder)

    def test_static_region_art_generates_lightmap_uv2_and_is_marked_for_baking(self):
        generator = (
            ROOT / "Tools/Blender/generate_region_expansions.py"
        ).read_text(encoding="utf-8")
        importer = (
            ROOT / "godot/addons/eotr_art_pipeline/EotrScenePostImportPlugin.cs"
        ).read_text(encoding="utf-8")

        self.assertIn("def ensure_lightmap_uv2(objects", generator)
        self.assertIn('mesh.uv_layers.new(name="LightmapUV")', generator)
        self.assertIn("bpy.ops.uv.smart_project(", generator)
        self.assertIn("len(uv_values) != len(mesh.loops)", generator)
        self.assertIn('"lightmap_uv2":True', generator)
        self.assertIn('"lightmap_uv2_layer":"LightmapUV"', generator)
        self.assertIn('if filepath.stem.endswith("_Environment_LOD0")', generator)
        self.assertIn("ensure_lightmap_uv2([obj])", generator)
        self.assertNotIn("ensure_lightmap_uv2(meshes)", generator)
        self.assertIn("ApplyStaticLightmapCandidateProfile(scene, profile)", importer)
        self.assertIn('mesh.Set("gi_mode", 1)', importer)
        self.assertIn('mesh.SetMeta("eotr_expected_uv2_layer", "LightmapUV")', importer)
        self.assertIn('"eotr_lightmap_bake_required"', importer)



if __name__ == "__main__":
    unittest.main()
