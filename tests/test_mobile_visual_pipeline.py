import json
import unittest
from pathlib import Path

ROOT = Path(__file__).resolve().parents[1]


def read(relative):
    return (ROOT / relative).read_text(encoding="utf-8")


class MobileVisualPipelineTests(unittest.TestCase):
    def test_terrain_collision_bodies_are_independent_of_hidden_render_meshes(self):
        importer = read("godot/addons/eotr_art_pipeline/EotrScenePostImportPlugin.cs")
        plugin = read("godot/addons/eotr_art_pipeline/EotrArtPipelinePlugin.cs")
        runtime = read("godot/Scripts/Tests/TestRunner.cs")
        self.assertIn("GetTransformRelativeToRoot(mesh", importer)
        self.assertIn("eotr_navigation_collision_source", importer)
        self.assertIn("root.AddChild(body)", importer)
        self.assertNotIn("mesh.AddChild(body)", importer)
        self.assertIn("ComposeSourceTransform(mesh, sourceRoot)", plugin)
        self.assertIn("eotr_navigation_collision_source", plugin)
        self.assertIn("sceneOwner.AddChild(body)", plugin)
        self.assertNotIn("RemoveChild(", plugin)
        self.assertNotIn("Reparent(", plugin)
        self.assertIn("collisionBodiesIndependentOfHiddenMeshes", runtime)
        self.assertIn("ancestor is MeshInstance3D", runtime)


    def test_regenerated_hero_fbx_manifest_contains_full_body_facial_and_weapon_animation_suites(self):
        manifest = json.loads(read("godot/art/EOTR_Godot_Art_Manifest.json"))
        heroes = [item for item in manifest["assets"] if item.get("type") == "skinned-character"]
        required = {
            "Spine", "Chest", "Neck", "Head",
            "LeftShoulder", "LeftUpperArm", "LeftLowerArm", "LeftHand",
            "RightShoulder", "RightUpperArm", "RightLowerArm", "RightHand",
        }
        moving = {"Neck", "Head", "LeftHand", "RightHand"}
        facial_bones = {
            "Jaw", "Eye_L", "Eye_R", "Brow_L", "Brow_R", "Eyelid_L", "Eyelid_R",
        }
        facial_clips = {
            "Dialogue_Talk", "Facial_Blink", "Facial_Anger", "Facial_Surprise",
        }
        common_clips = {
            "Idle", "Walk", "Run", "Attack_Light", "Attack_Heavy", "Dodge",
            "Transform", "Transform_End", "Block", "Parry", "HitReact",
            "Jump", "Fall", "Land", "Interact", "Cast", "Victory", "Defeat",
            "Cinematic_RiftAwakening",
            "Cinematic_Transform_RiftAwakening",
            "Cinematic_Transform_WildheartAscension",
            "Cinematic_Transform_AstralAscendant",
            "Cinematic_Transform_RiftSovereign",
        }
        weapon_clips = {
            "Attack_Sword_Light_1", "Attack_Sword_Light_2", "Attack_Sword_Light_3",
            "Attack_Sword_Heavy",
            "Attack_Dual_Light_1", "Attack_Dual_Light_2", "Attack_Dual_Light_3",
            "Attack_Dual_Heavy",
            "Attack_Greatsword_Light", "Attack_Greatsword_Heavy",
            "Attack_Spear_Light", "Attack_Spear_Heavy",
            "Attack_Bow_Light", "Attack_Bow_Heavy",
            "Attack_Energy_Light", "Attack_Energy_Heavy",
        }
        unique_finisher = {
            "RiftAwakening": "Technique_RiftBlast",
            "WildheartAscension": "Finisher_Wildheart",
            "AstralAscendant": "Technique_CelestialSpear",
            "RiftSovereign": "Ultimate_VoidImpact",
        }
        self.assertEqual(len(heroes), 4)
        for hero in heroes:
            self.assertGreaterEqual(hero["bones"], 33)
            self.assertGreaterEqual(hero["deforming_bones"], 32)
            expected_hair_spring_bones = {
                "Hair_Back_L_01", "Hair_Back_L_02", "Hair_Back_L_03",
                "Hair_Back_R_01", "Hair_Back_R_02", "Hair_Back_R_03",
            }
            self.assertTrue(expected_hair_spring_bones.issubset(set(hero["rig_bones"])))
            self.assertEqual(set(hero["hair_spring_bones"]), expected_hair_spring_bones)
            clips = set(hero["animation_clips"])
            self.assertEqual(len(clips), 44)
            self.assertTrue(common_clips.issubset(clips), (hero["form"], clips))
            hair_parts = set(hero["hair_detail_parts"])
            self.assertEqual(hero["hair_detail_count"], len(hair_parts))
            self.assertGreaterEqual(len(hair_parts), 12)
            self.assertTrue({
                "Hair_ScalpCap", "Hair_CrownSweep",
                "Hair_Fringe_Left", "Hair_Fringe_Center", "Hair_Fringe_Right",
                "Hair_SideLock_L", "Hair_SideLock_R",
                "Hair_BackLock_L", "Hair_BackLock_R",
                "Hair_BackLock_L_Mid", "Hair_BackLock_L_Tip",
                "Hair_BackLock_R_Mid", "Hair_BackLock_R_Tip",
                "Hair_TempleClip_L", "Hair_TempleClip_R",
            }.issubset(hair_parts))
            expected_hair_styles = {
                "RiftAwakening": "rift_swept",
                "WildheartAscension": "wildheart_leaf_crown",
                "AstralAscendant": "astral_star_crown",
                "RiftSovereign": "sovereign_void_spires",
            }
            self.assertEqual(hero["hair_style"], expected_hair_styles[hero["form"]])
            self.assertTrue({
                "Hair_BackLock_L_Mid", "Hair_BackLock_L_Tip",
                "Hair_BackLock_R_Mid", "Hair_BackLock_R_Tip",
            }.issubset(hair_parts))
            self.assertTrue(facial_clips.issubset(clips), (hero["form"], clips))
            self.assertTrue(weapon_clips.issubset(clips), (hero["form"], clips))
            self.assertEqual(
                clips - common_clips - facial_clips - weapon_clips,
                {unique_finisher[hero["form"]]},
            )
            rig_bones = set(hero["rig_bones"])
            self.assertTrue(required.issubset(rig_bones), (hero["form"], rig_bones))
            self.assertTrue(facial_bones.issubset(rig_bones), (hero["form"], rig_bones))
            weapon_visuals = hero["weapon_visuals"]
            expected_weapon_hands = {
                "single_sword": {"RightHand"},
                "dual_blades": {"LeftHand", "RightHand"},
                "greatsword": {"LeftHand", "RightHand"},
                "spear": {"RightHand"},
                "bow": {"LeftHand", "RightHand"},
                "energy_weapon": {"LeftHand", "RightHand"},
            }
            expected_weapon_styles = set(expected_weapon_hands)
            self.assertEqual(len(weapon_visuals), 6)
            self.assertEqual(
                {item["style"] for item in weapon_visuals},
                expected_weapon_styles,
            )
            self.assertEqual(len({item["name"] for item in weapon_visuals}), 6)
            for item in weapon_visuals:
                self.assertEqual(
                    set(item["hand_bones"]),
                    expected_weapon_hands[item["style"]],
                    (hero["form"], item),
                )
            for item in weapon_visuals:
                self.assertTrue(
                    item["name"].endswith("_WeaponVisual_" + item["style"]),
                    (hero["form"], item),
                )
                self.assertGreaterEqual(item["vertices"], 32, (hero["form"], item))
            for clip in clips:
                self.assertEqual(hero["animation_curve_counts"][clip], hero["bones"] * 3)
                tracks = set(hero["animation_bone_tracks"][clip])
                self.assertEqual(tracks, rig_bones, (hero["form"], clip, tracks))
                self.assertTrue(moving.issubset(tracks), (hero["form"], clip, tracks))
                self.assertTrue(facial_bones.issubset(tracks), (hero["form"], clip, tracks))

    def test_four_transformations_route_to_unique_blender_authored_full_body_cinematics(self):
        generator = read("godot/art/source/generate_eotr_assets.py")
        director = read("godot/Scripts/Actors/TransformationCinematicDirector.cs")
        player = read("godot/Scripts/Actors/PlayerCharacter.cs")
        workflow = read(".github/workflows/blender-godot-hero-animation.yml")

        clips = (
            "Cinematic_Transform_RiftAwakening",
            "Cinematic_Transform_WildheartAscension",
            "Cinematic_Transform_AstralAscendant",
            "Cinematic_Transform_RiftSovereign",
        )
        for clip in clips:
            self.assertIn(clip, generator)
            self.assertIn(clip, director)
            self.assertIn(clip, workflow)
        self.assertIn('PlayAction(profile.EntryClip, "Transform", "Awaken")', player)
        self.assertIn('profiles.Select(profile => profile.EntryClip).Distinct(StringComparer.Ordinal).Count() == 4', director)
        self.assertIn("len(clips) >= 44", workflow)
        self.assertIn("hasFormSpecificTransformationClipSet", read("godot/Scripts/Tests/TestRunner.cs"))
        self.assertIn("formTransformationsUseFullBodyLayer", read("godot/Scripts/Tests/TestRunner.cs"))

    def test_hero_animation_graph_layers_upper_body_attacks_over_live_locomotion(self):
        driver = read("godot/Scripts/Actors/HeroAnimationDriver.cs")
        runner = read("godot/Scripts/Tests/TestRunner.cs")
        self.assertIn("AnimationNodeBlendTree", driver)
        self.assertIn("AnimationNodeBlend2", driver)
        self.assertIn("SetFilterPath(path, true)", driver)
        self.assertIn("trackText.Split(':', StringSplitOptions.RemoveEmptyEntries)", driver)
        self.assertIn("requiredUpperBones.Contains(boneName)", driver)
        self.assertIn("MatchedUpperBodyBoneNames", driver)
        self.assertIn("ConfigureUpperBodyTrackFilter", driver)
        self.assertIn("UpperBodyFilterTrackCount >= 12", runner)
        self.assertIn("upperBones={animationDriver.MatchedUpperBodyBoneNames}", runner)
        self.assertIn("HasRequiredUpperBodyTrackCoverage", runner)
        for bone in ("Neck", "Head", "LeftHand", "RightHand"):
            self.assertIn(f'"{bone}"', driver)
        self.assertIn("RequiredUpperBodyTrackBones.All(_upperBodyMatchedBoneNames.Contains)", driver)
        self.assertIn("LeftUpperArm", driver)
        self.assertIn("RightLowerArm", driver)
        self.assertIn("FILTER_DIAGNOSTIC", driver)
        self.assertIn("if (_boundSkeleton is not { } boundSkeleton", driver)
        self.assertIn("HeroVisualDetailLayer.Apply(\n            boundSkeleton", driver)
        self.assertIn("trackText.Split(':', StringSplitOptions.RemoveEmptyEntries)", driver)
        self.assertIn("GetBoneName", driver)
        self.assertIn("UpperActions", driver)
        self.assertIn("UpperBodyLayer", driver)
        self.assertIn('graph.ConnectNode("UpperBodyLayer", 0, "Base")', driver)
        self.assertIn('graph.ConnectNode("UpperBodyLayer", 1, "UpperActions")', driver)
        self.assertIn('graph.ConnectNode("output", 0, "UpperBodyLayer")', driver)
        self.assertIn("IsFullBodyAction(stateName)", driver)
        self.assertIn("parameters/Base/Locomotion/blend_position", driver)
        self.assertIn("locomotionContinuesDuringAttack", runner)
        self.assertIn("hasUpperBodyLayer", runner)
        self.assertIn("locomotionContinuesDuringAttack && locomotionRestored", runner)

    def test_project_validator_protects_original_unity_art_but_allows_godot_art_derivatives(self):
        validator = read("godot/tools/validate_project.py")

        self.assertIn('"Assets/EchoesOfTheRift/Art/Generated/Characters/EOTR_Hero_RiftAwakening.fbx"', validator)
        self.assertIn('"Tools/Blender/Generated/Source/EOTR_Art_Source.blend"', validator)
        self.assertIn("repository_root = ROOT.parent", validator)
        self.assertIn("required_godot_derivatives", validator)
        self.assertIn("Godot-derived art output exists:", validator)
        self.assertNotIn('"art/characters/EOTR_Hero_RiftAwakening.fbx": "48f17baadbcc565779c2aefd06ca147d54c4b2c5"', validator)

    def test_blender_hero_animation_keyframes_are_applied_after_frame_evaluation(self):
        generator = read("godot/art/source/generate_eotr_assets.py")
        original_generator = read("Tools/Blender/generate_eotr_assets.py")

        frame_evaluation = generator.index("bpy.context.scene.frame_set(frame)")
        pose_application = generator.index(
            "animated_pose = apply_secondary_upper_body_motion(pose, name, frame)",
            frame_evaluation)
        pose_commit = generator.index("set_pose(rig, animated_pose)", pose_application)
        key_insert = generator.index("pose_bone.keyframe_insert(", pose_commit)
        self.assertLess(frame_evaluation, pose_application)
        self.assertLess(pose_application, pose_commit)
        self.assertLess(pose_commit, key_insert)
        for bone in (
            '"LeftUpperArm"', '"RightUpperArm"', '"LeftLowerArm"',
            '"RightLowerArm"', '"LeftHand"', '"RightHand"'
        ):
            self.assertIn(bone, generator)
        self.assertIn('"upper_body_animation_bones"', generator)
        self.assertIn("set_pose(rig, pose)", original_generator)
        original_pose = original_generator.index("set_pose(rig, pose)")
        original_frame = original_generator.index("bpy.context.scene.frame_set(frame)", original_pose)
        self.assertLess(original_pose, original_frame)

        self.assertIn("action_slot = action.slots.new(id_type=\"OBJECT\", name=rig.name)", generator)
        self.assertIn("animation_data.action_slot = action_slot", generator)
        self.assertIn("strip.action_slot = action_slot", generator)
        self.assertIn("animation_data.action = None", generator)
        self.assertNotIn("animation_data.action_slot = None", generator)
        self.assertIn("def action_curves_for_slot(action, action_slot):", generator)
        self.assertIn("def apply_secondary_upper_body_motion(pose, action_name, frame):", generator)
        self.assertIn('add_rotation("Neck"', generator)
        self.assertIn('add_rotation("Head"', generator)
        self.assertIn('add_rotation("LeftHand"', generator)
        self.assertIn('add_rotation("RightHand"', generator)
        self.assertIn("animated_pose = apply_secondary_upper_body_motion(pose, name, frame)", generator)
        self.assertIn("action_strip.channelbag(action_slot)", generator)
        self.assertIn("pose_bone.path_from_id(\"rotation_euler\")", generator)
        self.assertIn("incomplete XYZ channels", generator)
        self.assertIn('action["eotr_curve_count"] = len(curves)', generator)
        self.assertIn('"animation_curve_counts": animation_curve_counts', generator)
        self.assertIn('"animation_bone_tracks": animation_bone_tracks', generator)

        workflow = read(".github/workflows/blender-godot-hero-animation.yml")
        self.assertIn('hero["animation_curve_counts"][clip] == hero["bones"] * 3', workflow)
        self.assertIn('set(hero["animation_bone_tracks"][clip]) == rig_bones', workflow)

    def test_android_mobile_water_uses_dielectric_pbr_depth_absorption_and_bounded_refraction(self):
        shader = read("godot/shaders/eotr_water.gdshader")
        importer = read("godot/addons/eotr_art_pipeline/EotrScenePostImportPlugin.cs")

        self.assertIn("hint_depth_texture", shader)
        self.assertIn("hint_screen_texture", shader)
        self.assertIn("VIEWPORT_SIZE", shader)
        self.assertNotIn("SCREEN_PIXEL_SIZE", shader)
        self.assertIn("INV_PROJECTION_MATRIX", shader)
        self.assertIn("water_thickness", shader)
        self.assertIn("exp(-water_thickness * depth_absorption_density)", shader)
        self.assertIn("shore_foam_distance", shader)
        self.assertIn("refraction_strength", shader)
        self.assertIn("ALPHA = mix(water_opacity, 1.0, foam)", shader)
        self.assertIn('SetShaderParameter("water_metallic", 0.0f)', importer)
        self.assertIn('SetShaderParameter("refraction_strength", .085f)', importer)
        self.assertIn('SetShaderParameter("shore_foam_distance", 1.35f)', importer)

    def test_all_four_hero_forms_have_head_weighted_authored_hair_silhouettes(self):
        generator = read("godot/art/source/generate_eotr_assets.py")
        workflow = read(".github/workflows/blender-godot-hero-animation.yml")

        for part in (
            "Hair_ScalpCap", "Hair_CrownSweep",
            "Hair_Fringe_Left", "Hair_Fringe_Center", "Hair_Fringe_Right",
            "Hair_SideLock_L", "Hair_SideLock_R",
            "Hair_BackLock_L", "Hair_BackLock_R",
            "Hair_TempleClip_L", "Hair_TempleClip_R",
        ):
            self.assertIn(part, generator)
        self.assertIn('def hair_piece(name, loc, scale, material, *, faceted=False, tilt=0.0, bone="Head")', generator)
        self.assertIn('add_sphere(full_name, loc, scale, material, bone', generator)
        self.assertIn('add_ico(full_name, loc, scale, material, 2, bone)', generator)
        self.assertIn('bone="Hair_Back_L_01"', generator)
        self.assertIn('bone="Hair_Back_R_01"', generator)
        self.assertIn('"eotr_hair_detail_parts"', generator)
        self.assertIn('"hair_detail_parts"', generator)
        self.assertIn("wildheart_leaf_crown", generator)
        self.assertIn("astral_star_crown", generator)
        self.assertIn("sovereign_void_spires", generator)
        self.assertIn("required_hair_parts.issubset(hair_parts)", workflow)
        self.assertIn('hero.get("hair_style")', workflow)

    def test_original_hero_exports_native_godot_secondary_hair_motion_chains(self):
        generator = read("godot/art/source/generate_eotr_assets.py")
        workflow = read(".github/workflows/blender-godot-hero-animation.yml")
        driver = read("godot/Scripts/Actors/HeroAnimationDriver.cs")
        runner = read("godot/Scripts/Tests/TestRunner.cs")

        for bone in (
            "Hair_Back_L_01", "Hair_Back_L_02", "Hair_Back_L_03",
            "Hair_Back_R_01", "Hair_Back_R_02", "Hair_Back_R_03",
        ):
            self.assertIn(bone, generator)
            self.assertIn(bone, workflow)
        self.assertIn("hair_spring_bones", generator)
        self.assertIn("SpringBoneSimulator3D", driver)
        self.assertIn("SetRootBoneName", driver)
        self.assertIn("SetEndBoneName", driver)
        self.assertIn('SetCenterBoneName(index, "Head")', driver)
        self.assertIn("SetStiffness(index, 1.10f)", driver)
        self.assertIn("SetDrag(index, .62f)", driver)
        self.assertIn("HasHairSecondaryMotion", driver)
        self.assertIn("hairSpringRespondsToExternalForce", runner)
        self.assertIn("hairSpringSimulator.ExternalForce", runner)
        self.assertIn("hairSpringSimulator.Reset()", runner)

    def test_hero_import_builds_dedicated_skin_armour_and_energy_pbr_maps(self):
        factory = read("godot/addons/eotr_art_pipeline/EotrProceduralPbrTextureFactory.cs")
        importer = read("godot/addons/eotr_art_pipeline/EotrScenePostImportPlugin.cs")

        self.assertIn('"skin" => (.91f, .72f, .015f, .035f)', factory)
        self.assertIn('"cloth" => (.85f, .88f, .01f, .075f)', factory)
        self.assertIn('"skin" or "cloth"', factory)
        self.assertIn('string textureBiome = heroProfile?.TextureBiome ?? "verdant_reach";', importer)
        self.assertIn('EotrProceduralPbrTextureFactory.Get(textureBiome, textureFamily, 512)', importer)
        self.assertIn("HeroPresentationProfiles.Get(heroForm)", importer)
        self.assertIn('isBody ? "skin" : isEnergy ? "crystal" : "metal"', importer)
        for channel in ("albedo_texture", "orm_texture", "normal_texture"):
            self.assertIn(f'SetShaderParameter("{channel}"', importer)
        for flag in ("use_albedo_texture", "use_orm_texture", "use_normal_texture"):
            self.assertIn(f'SetShaderParameter("{flag}", true)', importer)
        self.assertIn('SetMeta("eotr_orm_channel_layout", "R=AO;G=Roughness;B=Metallic")', importer)

    def test_mobile_touch_targets_deadzone_and_camera_inertia_are_bounded(self):
        mobile = read("godot/Scripts/UI/MobileControls.cs")
        player = read("godot/Scripts/Actors/PlayerCharacter.cs")
        runner = read("godot/Scripts/Tests/TestRunner.cs")

        self.assertIn("MinimumTouchTargetDiameter = 48f", mobile)
        self.assertIn("Math.Max(1f, safeScale)", mobile)
        self.assertIn("ComputeTouchTargetRadius", mobile)
        self.assertIn("ApplyRadialDeadZone", mobile)
        self.assertIn("JoystickDeadZone = .10f", mobile)
        self.assertIn("hitRadius = ComputeTouchTargetRadius", mobile)
        self.assertIn("_mobileCameraInertia", player)
        self.assertIn("Mathf.Exp(-10.5f * delta)", player)
        self.assertIn("LimitLength(720f)", player)
        self.assertIn("CancelMobileCameraInertia", mobile)
        self.assertIn("mobile_controls_apply_scaled_48px_minimum_hit_targets_and_smooth_radial_deadzone", runner)

    def test_procedural_day_night_sky_contains_day_twilight_cloud_and_star_layers(self):
        shader = read("godot/shaders/eotr_procedural_sky.gdshader")
        atmosphere = read("godot/Scripts/World/WorldAtmosphere.cs")
        builder = read("godot/Scripts/World/WorldBuilder.cs")
        for uniform in (
            "day_zenith_color", "night_zenith_color", "twilight_color",
            "sun_direction", "daylight", "twilight", "cloud_coverage",
            "cloud_opacity", "star_intensity",
        ):
            self.assertIn(uniform, shader)
            self.assertIn(uniform, atmosphere)
        self.assertIn("BackgroundMode = skyMaterial is null", builder)
        self.assertIn("Godot.Environment.BGMode.Sky", builder)
        self.assertIn("new Sky { SkyMaterial = skyMaterial }", builder)
        self.assertIn('GD.Load<Shader>("res://shaders/eotr_procedural_sky.gdshader")', builder)
        self.assertIn("shader_type sky", shader)
        self.assertIn("void sky()", shader)

    def test_regional_weather_clouds_and_fog_use_frame_rate_independent_smoothing(self):
        atmosphere = read("godot/Scripts/World/WorldAtmosphere.cs")
        runner = read("godot/Scripts/Tests/TestRunner.cs")
        self.assertIn("SmoothWeatherParameter(", atmosphere)
        self.assertIn("UpdateWeatherTransition((float)delta)", atmosphere)
        self.assertIn("GetTargetCloudCoverage(", atmosphere)
        self.assertIn("GetTargetWeatherFogMultiplier(", atmosphere)
        self.assertIn("_smoothedCloudCoverage", atmosphere)
        self.assertIn("_smoothedWeatherFog", atmosphere)
        self.assertNotIn("float weatherFog = WorldService.Instance.CurrentWeather switch", atmosphere)
        self.assertNotIn("float cloudCoverage = weather switch", atmosphere)
        self.assertIn("weather_cloud_and_fog_profiles_transition_smoothly_without_visual_pops", runner)

    def test_android_app_focus_pause_resume_and_low_memory_use_durable_save_and_audio_lifecycle(self):
        save = read("godot/Scripts/Systems/SaveService.cs")
        audio = read("godot/Scripts/Systems/AudioManager.cs")

        self.assertIn("if (what == 2017)", save)
        self.assertIn("QueueSaveSlot(ActiveSlot)", save)
        self.assertIn("what is 1006 or 1007 or 2015 or 2009", save)
        self.assertIn("CompletePendingAsyncSave(wait: true, notify: true)", save)
        self.assertIn("bool pendingWriteSucceeded", save)
        self.assertIn("return succeeded;", save)
        self.assertIn("what is 2017 or 2015", audio)
        self.assertIn("what is 2016 or 2014", audio)
        self.assertIn("SuspendApplicationAudio()", audio)
        self.assertIn("ResumeApplicationAudio()", audio)
        self.assertIn("AudioServer.SetBusMute(master, true)", audio)
        self.assertIn("ApplySavedVolumes()", audio)

    def test_autosave_captures_on_main_thread_and_serializes_with_worker_thread_durable_replace(self):
        save = read("godot/Scripts/Systems/SaveService.cs")
        runner = read("godot/Scripts/Tests/TestRunner.cs")

        self.assertIn("public bool QueueSaveSlot(int slot)", save)
        self.assertIn("SavePayload payload = CapturePayload()", save)
        self.assertIn("WorkerThreadPool.AddTask", save)
        self.assertIn("CompletePendingAsyncSave(wait: false, notify: true)", save)
        self.assertIn("CompletePendingAsyncSave(wait: true, notify: false)", save)
        self.assertIn("WorkerThreadPool.WaitForTaskCompletion", save)
        self.assertIn("JsonSerializer.Serialize(payload, JsonOptions)", save)
        self.assertIn("SHA256.HashData", save)
        self.assertIn("FileStreamOptions", save)
        self.assertIn("FileOptions.WriteThrough", save)
        self.assertIn("System.IO.FileAccess.Write", save)
        self.assertIn("Flush(flushToDisk: true)", save)
        self.assertIn('string backupTemporary = backup + ".tmp"', save)
        self.assertIn("File.Move(temporary, destination, overwrite: true)", save)
        self.assertIn("SaveCompleted?.Invoke(slot, succeeded, message)", save)
        self.assertIn("TestWorkerThreadSaveRoundTrip", runner)
        self.assertIn("SaveService.Instance.QueueSaveSlot(slot)", runner)
        self.assertIn('File.WriteAllText(primaryPath, "{ interrupted-save")', runner)
        self.assertIn("File.Exists(backupPath)", runner)
        self.assertIn("state.PlayerPosition.IsEqualApprox(firstPosition)", runner)

    def test_mobile_regions_use_bounded_once_only_reflection_probes(self):
        builder = read("godot/Scripts/World/WorldBuilder.cs")
        quality = read("godot/Scripts/Systems/MobilePerformanceProfile.cs")
        self.assertIn("CreateMobileReflectionProbes()", builder)
        self.assertIn("ReflectionProbe.UpdateModeEnum.Once", builder)
        self.assertIn('probe.AddToGroup("world_reflection_probe")', builder)
        self.assertIn("MobileReflectionProbeCount", builder)
        self.assertIn("world_reflection_probe", quality)
        self.assertIn("bool reflectionsEnabled = preset != \"low\"", quality)
        self.assertIn("probe.Visible = reflectionsEnabled", quality)
        self.assertIn("new Vector3(18f, 9f, 18f)", builder)

    def test_original_environment_material_surfaces_receive_water_foliage_and_pbr_shaders(self):
        importer = read("godot/addons/eotr_art_pipeline/EotrScenePostImportPlugin.cs")
        water = read("godot/shaders/eotr_water.gdshader")
        foliage = read("godot/shaders/eotr_foliage_wind.gdshader")
        pbr = read("godot/shaders/eotr_triplanar_pbr.gdshader")
        terrain = read("godot/shaders/eotr_biome_terrain_mobile.gdshader")
        for shader_path in (
            "eotr_water.gdshader",
            "eotr_foliage_wind.gdshader",
            "eotr_triplanar_pbr.gdshader",
            "eotr_biome_terrain_mobile.gdshader",
        ):
            self.assertIn(shader_path, importer)
        self.assertIn("River_Enamel", importer)
        self.assertIn("Deep_Foliage", importer)
        self.assertIn("Forest_Canopy", importer)
        self.assertIn("Fern_Green", importer)
        self.assertIn("EOTR_River_MobileWater", importer)
        self.assertIn("EOTR_WindFoliage", importer)
        self.assertIn("EOTR_PBR_", importer)
        for source_map in ("AlbedoTexture", "OrmTexture", "NormalTexture"):
            self.assertIn(source_map, importer)
        for channel in ("METALLIC", "ROUGHNESS", "AO", "NORMAL_MAP"):
            self.assertIn(channel, pbr)
        self.assertIn("triplanar_noise", pbr)
        self.assertIn("rock_weight", terrain)
        self.assertIn("cover_weight", terrain)
        self.assertIn("NORMAL_MAP = blended_normal", terrain)
        self.assertIn('Shader = terrainProjection ? terrainShader : pbrShader', importer)
        self.assertIn("wave_amplitude", water)
        self.assertIn("wind_strength", foliage)
        for uniform in (
            "wind_direction", "player_world_position",
            "player_bend_radius", "player_bend_strength",
        ):
            self.assertIn(uniform, foliage)
        self.assertIn('mesh.AddToGroup("world_foliage", true)', importer)
        self.assertIn('GetNodesInGroup("world_foliage")', read("godot/Scripts/World/RegionalWeatherFx.cs"))
        for uniform in (
            '"wind_direction"', '"wind_strength"', '"player_world_position"',
            '"player_bend_radius"', '"player_bend_strength"',
        ):
            self.assertIn(uniform, read("godot/Scripts/World/RegionalWeatherFx.cs"))

    def test_android_project_stays_on_mobile_renderer_and_never_enables_forward_plus_only_features(self):
        project = read("godot/project.godot")
        profile = read("godot/Scripts/Systems/MobilePerformanceProfile.cs")
        self.assertIn('renderer/rendering_method="mobile"', project)
        self.assertIn('renderer/rendering_method.mobile="mobile"', project)
        self.assertIn("occlusion_culling/use_occlusion_culling=true", project)
        self.assertIn("selective static interior occlusion culling enabled for Android Mobile",
            read("godot/tools/validate_project.py"))
        self.assertIn("msaa_3d", profile)
        self.assertIn("screen_space_aa", profile)
        self.assertIn("anisotropic_filtering_level", profile)
        for unsupported_setting in (
            "ssao_enabled", "ssil_enabled", "sdfgi_enabled",
            "voxel_gi", "volumetric_fog_enabled", "ssr_enabled",
        ):
            self.assertNotIn(unsupported_setting, profile)

    def test_aaa_region_environment_uses_separate_import_and_scene_paths(self):
        plugin = read("godot/addons/eotr_art_pipeline/EotrArtPipelinePlugin.cs")
        importer = read("godot/addons/eotr_art_pipeline/EotrScenePostImportPlugin.cs")
        catalog = read("godot/Scripts/World/RegionSceneCatalog.cs")
        workflow = read(".github/workflows/blender-region-expansion.yml")
        generator = read("Tools/Blender/generate_aaa_region_expansions.py")
        self.assertIn("res://art/regions_aaa/ember_scar/", plugin)
        self.assertIn("EOTR_{0}_AAA_Environment_LOD0.fbx", plugin)
        self.assertIn("res://art/regions_aaa/", importer)
        for region in ("EmberScar", "Frostveil", "DrownedMire", "HollowCitadel"):
            self.assertIn(f"EOTR_{region}_AAA_Art.tscn", catalog)
            self.assertIn(f"EOTR_{region}_AAA", catalog)
        self.assertIn("RegionsAAA", workflow)
        self.assertIn("godot/art/regions_aaa", workflow)
        self.assertIn('default="Assets/EchoesOfTheRift/Art/Generated/RegionsAAA"', generator)
        self.assertIn('asset_prefix=f"EOTR_{short_name}_AAA"', generator)

    def test_aaa_region_art_builds_streamed_lod0_chunk_scenes_and_keeps_global_hlod_collision(self):
        plugin = read("godot/addons/eotr_art_pipeline/EotrArtPipelinePlugin.cs")
        catalog = read("godot/Scripts/World/RegionSceneCatalog.cs")
        builder = read("godot/Scripts/World/WorldBuilder.cs")

        self.assertIn("BuildAdditionalRegionChunkScenes(region)", plugin)
        self.assertIn("for (int index = 1; index < 3; index++)", plugin)
        self.assertIn("ApplyLodRange(sourceChunk, 0f, 42f)", plugin)
        self.assertIn("AppendFlattenedGeometry(", plugin)
        self.assertIn("sourceChunk, chunk,", plugin)
        self.assertIn("built != 16", plugin)
        self.assertIn("SpatialChunksPerAxis = 4", catalog)
        self.assertIn("TryGetChunkScenePath", catalog)
        self.assertIn("HasSpatialChunks", catalog)
        self.assertIn("Environment_LOD1", catalog)
        self.assertIn("Environment_LOD2", catalog)
        self.assertIn("RegionalEnvironmentChunkStreamer", builder)

    def test_mobile_cinematic_environment_uses_aces_glow_and_tiered_cascaded_shadows(self):
        builder = read("godot/Scripts/World/WorldBuilder.cs")
        profile = read("godot/Scripts/Systems/MobilePerformanceProfile.cs")
        self.assertIn("ToneMapper.Aces", builder)
        self.assertIn("environment.TonemapMode = Godot.Environment.ToneMapper.Aces", profile)
        self.assertIn("environment.GlowEnabled = preset != \"low\"", profile)
        self.assertIn("environment.GlowHdrThreshold = .9f", profile)
        self.assertIn("environment.GlowIntensity = 1.5f", profile)
        self.assertIn("environment.GlowBloom", profile)
        for setting in (
            "DirectionalShadowSplit1", "DirectionalShadowSplit2",
            "DirectionalShadowSplit3", "DirectionalShadowFadeStart",
            "DirectionalShadowPancakeSize", "ShadowBias", "ShadowNormalBias",
        ):
            self.assertIn(setting, profile)
        self.assertIn("DirectionalLight3D.ShadowMode.Parallel4Splits", profile)
        self.assertIn("sun.DirectionalShadowBlendSplits = false", profile)

    def test_all_authored_biomes_receive_generated_tileable_astc_pbr_and_packed_orm_maps(self):
        factory = read("godot/addons/eotr_art_pipeline/EotrProceduralPbrTextureFactory.cs")
        importer = read("godot/addons/eotr_art_pipeline/EotrScenePostImportPlugin.cs")
        shader = read("godot/shaders/eotr_triplanar_pbr.gdshader")
        terrain = read("godot/shaders/eotr_biome_terrain_mobile.gdshader")
        foliage = read("godot/shaders/eotr_foliage_wind.gdshader")
        for biome in ("verdant_reach", "ember_scar", "frostveil", "drowned_mire", "hollow_citadel"):
            self.assertIn(f'"{biome}"', importer + factory)
        for family in ("terrain", "stone", "bark", "foliage", "metal", "crystal"):
            self.assertIn(f'"{family}"', factory)
        for contract in (
            "ImageTexture.CreateFromImage",
            "GenerateMipmaps",
            "Image.CompressMode.Astc",
            "Image.CompressMode.Etc2",
            "Image.CompressProfile.MaxQuality",
            "Image.CompressProfile.Compressed",
            "Roughness=G",
            "Metallic=B",
        ):
            self.assertIn(contract, factory)
        self.assertIn("ResolvePbrTextureResolution(profile)", importer)
        self.assertIn('"environment_lod0" or "region_lod0" or "region_chunk_lod0" => 512', importer)
        self.assertIn('"environment_lod1" or "region_lod1" => 384', importer)
        self.assertIn('_ => 256', importer)
        self.assertIn("EotrProceduralPbrTextureFactory.Get(biomeId, family, textureResolution)", importer)
        self.assertIn('EotrProceduralPbrTextureFactory.Get(biomeId, "foliage", textureResolution)', importer)
        self.assertIn("ultraFineFrequency", factory)
        self.assertIn("normalSlopeScale", factory)
        self.assertIn('private static int NormalizeResolution(int requested)', factory)
        self.assertIn('SetShaderParameter("use_triplanar", false)', importer)
        self.assertIn('EotrProceduralPbrTextureFactory.Get(biomeId, "stone", textureResolution)', importer)
        self.assertIn('EotrProceduralPbrTextureFactory.Get(biomeId, coverFamily, textureResolution)', importer)
        self.assertIn('SetShaderParameter("world_uv_scale"', importer)
        self.assertIn("rock_slope_start", terrain)
        self.assertIn("snow_coverage", terrain)
        self.assertIn("use_triplanar", shader)
        self.assertIn("texture_scale", shader)
        self.assertIn("tri_weights", shader)
        self.assertIn("use_orm_texture", shader)
        self.assertIn("use_normal_texture", shader)
        self.assertIn("use_orm_texture", foliage)
        self.assertIn("NORMAL_MAP", foliage)
        self.assertIn("ORM(AO=R/Roughness=G/Metallic=B)", factory)
        workflow = read(".github/workflows/godot-source-validation.yml")
        self.assertIn('"verdant_reach", "ember_scar", "frostveil"', workflow)
        self.assertIn('"drowned_mire", "hollow_citadel"', workflow)
        self.assertIn("Generated {biome}/{family}", workflow)
        self.assertIn("normal=ASTC-4x4 normal", workflow)
        self.assertIn("orm=ASTC-6x6", workflow)

    def test_four_secondary_regions_expand_to_112m_with_outer_pois_and_live_population(self):
        generator = read("Tools/Blender/generate_aaa_region_expansions.py")
        streamer = read("godot/Scripts/World/RegionalFoliageStreamer.cs")
        population = read("godot/Scripts/World/RegionPopulationCatalog.cs")
        runner = read("godot/Scripts/Tests/TestRunner.cs")

        self.assertIn("resolution=160, extent=112.0", generator)
        self.assertIn("resolution=168, extent=112.0", generator)
        for landmark in (
            "Ember_Ashwatch_Platform", "Ember_ObsidianMine_Foundation",
            "Frostveil_WindwardMonastery_Court", "Frostveil_WindwardObservatory_Base",
            "Mire_ReedwaterLanding_MainDock", "Mire_SunkenFerry_Hull",
            "Citadel_OuterOssuary_Court", "Citadel_OuterWatch_Foundation",
        ):
            self.assertIn(landmark, generator)
        self.assertIn("56f", streamer)
        self.assertIn("GetRegionHalfExtent", streamer)
        self.assertIn("TotalEnemySpawns == 38", runner)
        self.assertIn("new(38, 6, 34)", population)
        self.assertIn("new(-40, 6, 34)", population)
        self.assertIn("new(39, 5, -36)", population)
        self.assertIn("new(39, 6, 36)", population)
        catalog = read("godot/Scripts/Core/GameCatalog.cs")
        for point in (
            "loc.ember.ashwatch_outpost", "loc.frost.windward_monastery",
            "loc.mire.outer_reedwater_landing", "loc.citadel.outer_ossuary",
            "loc.citadel.outer_watch",
        ):
            self.assertIn(point, catalog)
        self.assertIn('new(-40,.45f,34)', catalog)
        self.assertIn('new(39,.45f,-36)', catalog)
        self.assertIn("Math.Abs(Math.Abs(x) - 18f) < 1.4f", streamer)

    def test_blender_region_pipeline_exports_sixteen_nonoverlapping_lod0_spatial_chunks_per_biome(self):
        generator = read("Tools/Blender/generate_aaa_region_expansions.py")
        workflow = read(".github/workflows/blender-region-expansion.yml")
        godot_workflow = read(".github/workflows/godot-source-validation.yml")

        self.assertIn("def build_spatial_chunk_mesh(", generator)
        self.assertIn("def export_region_spatial_chunks(", generator)
        self.assertIn("cell_size = 28.0", generator)
        self.assertIn("for cell_y in range(4)", generator)
        self.assertIn("for cell_x in range(4)", generator)
        self.assertIn('"type": "spatial-chunk"', generator)
        self.assertIn('"cell_x": cell_x', generator)
        self.assertIn('"cell_y": cell_y', generator)
        self.assertIn('if len(spatial_chunks) != 64:', generator)
        self.assertIn('if len(records) != 80:', generator)
        self.assertIn('assert len(manifest["assets"]) == 80', workflow)
        self.assertIn('item["type"] == "spatial-chunk"', workflow)
        self.assertIn('item["cell_x"]', workflow)
        self.assertIn('item["cell_y"]', workflow)
        self.assertIn('(x, y) for x in range(4) for y in range(4)', workflow)
        self.assertIn("Chunk_X", godot_workflow)

    def test_outer_biome_foliage_respects_blender_authored_routes_and_landmark_footprints(self):
        streamer = read("godot/Scripts/World/RegionalFoliageStreamer.cs")
        runner = read("godot/Scripts/Tests/TestRunner.cs")
        for coordinate in (
            "(24f, 23f)", "(38f, 34f)", "(-40f, 34f)",
            "(-27f, 26f)", "(-39f, 36f)", "(39f, -36f)",
            "(27f, -26f)", "(-28f, 27f)", "(39f, 36f)", "(-40f, -36f)",
        ):
            self.assertIn(coordinate, streamer)
        self.assertIn("WithinRadius(x, z, 39f, -36f, 14.0f)", streamer)
        self.assertIn("WithinRadius(x, z, -40f, 36f, 7.5f)", streamer)
        self.assertIn("WithinRadius(x, z, 39f, 36f, 12.0f)", streamer)
        self.assertIn('IsFoliagePointValid("hollow_citadel", 39f, 36f)', runner)
        self.assertIn('IsFoliagePointValid("drowned_mire", 39f, -36f)', runner)

    def test_all_five_biomes_stream_multimesh_ground_cover_through_worker_thread_pool(self):
        streamer = read("godot/Scripts/World/RegionalFoliageStreamer.cs")
        builder = read("godot/Scripts/World/WorldBuilder.cs")
        weather = read("godot/Scripts/World/RegionalWeatherFx.cs")
        shader = read("godot/shaders/eotr_foliage_wind.gdshader")

        self.assertIn("RegionalFoliageStreamer", builder)
        self.assertIn("if (!IsCommittedRegion)", streamer)
        self.assertIn("DeactivateStreamingRegion()", streamer)
        self.assertIn("_queue.Clear()", streamer)
        self.assertIn("RefreshDesiredChunks(force: true)", streamer)
        self.assertIn("GameState.Instance.SettingsChanged += OnSettingsChanged", streamer)
        self.assertIn("GameState.Instance.SettingsChanged -= OnSettingsChanged", streamer)
        self.assertIn("job.Request.Generation != _streamGeneration", streamer)
        self.assertIn("_qualityRebuildPending", streamer)
        runner = read("godot/Scripts/Tests/TestRunner.cs")
        self.assertIn("TestRegionalFoliageRuntimeStreaming", runner)
        self.assertIn("streamer.LoadedChunkCount > 0", runner)
        self.assertIn("lowDensityInstances >= 100", runner)
        self.assertIn('state.QualityPreset = "ultra"', runner)
        self.assertIn("state.NotifySettingsChanged()", runner)
        self.assertIn("qualityDensityChanged", runner)
        self.assertIn("WorkerThreadPool.AddTask", streamer)
        self.assertIn("WorkerThreadPool.IsTaskCompleted", streamer)
        self.assertIn("WorkerThreadPool.WaitForTaskCompletion", streamer)
        self.assertEqual(streamer.count("private static MultiMeshInstance3D CreateMultiMeshInstance("), 1)
        self.assertIn("DistanceToPolyline", streamer)
        self.assertIn("MultiMeshInstance3D", streamer)
        self.assertIn("UseCustomData = true", streamer)
        self.assertIn("world_foliage", streamer)
        self.assertIn("ApplyWindParameters", weather)
        self.assertIn("foliage_instance_data = INSTANCE_CUSTOM", shader)
        self.assertIn("foliage_instance_data.x", shader)
        self.assertIn("foliage_instance_data.y", shader)
        self.assertIn("foliage_instance_data.z", shader)
        self.assertIn("clamp(foliage_instance_data.z", shader)
        fragment = shader.split("void fragment()", 1)[1]
        self.assertNotIn("INSTANCE_CUSTOM", fragment)
        self.assertIn("foliage_translucency", shader)
        self.assertIn("SampleTerrainHeight", streamer)
        self.assertIn("IsFoliagePointValid", streamer)
        for biome in ("verdant_reach", "ember_scar", "frostveil", "drowned_mire", "hollow_citadel"):
            self.assertIn(f'"{biome}"', streamer)

    def test_hollow_citadel_authors_and_imports_a_mobile_animated_rift_portal(self):
        generator = read("Tools/Blender/generate_aaa_region_expansions.py")
        importer = read("godot/addons/eotr_art_pipeline/EotrScenePostImportPlugin.cs")
        shader = read("godot/shaders/eotr_rift_portal.gdshader")
        for marker in (
            "EOTR_HollowCitadel_RiftPortal",
            "Citadel_RiftGate_PortalSurface",
            "primitive_plane_add(",
        ):
            self.assertIn(marker, generator)
        self.assertIn("props.append(portal_surface)", generator)
        self.assertIn("objects=[terrain]+props", generator)
        self.assertIn('GD.Load<Shader>("res://shaders/eotr_rift_portal.gdshader")', importer)
        self.assertIn('identity.Contains("RiftPortal"', importer)
        self.assertIn('"world_rift_portal"', importer)
        self.assertIn('"eotr_rift_portal_surface_count"', importer)
        self.assertIn('portalExpected && riftPortalSurfaces == 0', importer)
        self.assertIn('!terrainCollisionAsset', importer)
        self.assertIn('importedRootName.Contains("TerrainCollision"', importer)
        for uniform in (
            "portal_color", "core_color", "rim_color", "portal_intensity",
            "vortex_speed", "swirl_scale", "distortion_strength",
        ):
            self.assertIn(uniform, shader)
        self.assertIn("TIME", shader)
        self.assertIn("blend_add", shader)
        self.assertIn("depth_draw_never", shader)
        self.assertNotIn("sampler2D", shader)

    def test_hollow_citadel_portal_material_survives_all_three_exported_lods(self):
        import json

        manifest_path = (
            ROOT / "Assets/EchoesOfTheRift/Art/Generated/RegionsAAA/"
            "EOTR_Region_Expansion_Manifest.json"
        )
        manifest = json.loads(manifest_path.read_text(encoding="utf-8"))
        portal_lods = [
            asset for asset in manifest["assets"]
            if asset.get("region") == "hollow_citadel"
            and asset.get("type") == "static-environment"
        ]
        self.assertEqual({asset.get("lod") for asset in portal_lods}, {"LOD0", "LOD1", "LOD2"})
        self.assertEqual(len(portal_lods), 3)
        for asset in portal_lods:
            self.assertIn("EOTR_HollowCitadel_RiftPortal", asset.get("materials", []))
            self.assertTrue(asset.get("sha256"))

    def test_hollow_citadel_blender_source_authors_a_monumental_broken_rift_gate(self):
        generator = read("Tools/Blender/generate_aaa_region_expansions.py")
        for contract in (
            "Citadel_RiftGate_BasaltArc_",
            "Citadel_RiftGate_RuneArc_",
            "Citadel_RiftGate_Anchor_",
            "Citadel_RiftGate_EnergyLoop_",
            "Citadel_RiftGate_Heart",
            "Citadel_RiftGate_FloatingDebris_",
            "Citadel_RiftMonolith_",
            "Citadel_RiftBrazier_",
        ):
            self.assertIn(contract, generator)
        self.assertIn("portal_centre = Vector((0.0, -3.2, 9.0))", generator)
        self.assertIn("if index in {3, 4, 11, 18, 19, 25}", generator)

    def test_aaa_region_generator_declares_unique_asset_prefix_before_collision_and_exports_named_lods(self):
        generator = read("Tools/Blender/generate_aaa_region_expansions.py")
        workflow = read(".github/workflows/blender-region-expansion.yml")
        plugin = read("godot/addons/eotr_art_pipeline/EotrArtPipelinePlugin.cs")
        self.assertLess(
            generator.index('asset_prefix=f"EOTR_{short_name}_AAA"'),
            generator.index('collision.name=f"{asset_prefix}_TerrainCollision"'),
        )
        self.assertIn('filename=f"{asset_prefix}_Environment_{lod_name}.fbx"', generator)
        self.assertIn('collision_path=region_dir/f"{asset_prefix}_TerrainCollision.fbx"', generator)
        self.assertIn("--output-dir Assets/EchoesOfTheRift/Art/Generated/RegionsAAA", workflow)
        self.assertIn('destination_root = Path("godot/art/regions_aaa")', workflow)
        self.assertIn('new("ember_scar", "EmberScar", "res://art/regions_aaa/ember_scar/")', plugin)
        self.assertIn('"EOTR_{0}_AAA_Environment_LOD0.fbx"', plugin)
        self.assertIn('"EOTR_{0}_AAA_TerrainCollision.fbx"', plugin)

    def test_godot_resource_import_waits_for_all_aaa_fbx_sources_and_builds_matching_scene_names(self):
        workflow = read(".github/workflows/godot-source-validation.yml")
        plugin = read("godot/addons/eotr_art_pipeline/EotrArtPipelinePlugin.cs")
        catalog = read("godot/Scripts/World/RegionSceneCatalog.cs")
        self.assertIn('id: region-art', workflow)
        self.assertIn('output.write(f"ready={\'true\' if ready else \'false\'}\\n")', workflow)
        self.assertNotIn('output.write(f"ready={\'true\' if ready else \'false\'}\\\\n")', workflow)
        self.assertIn("godot/art/regions_aaa", workflow)
        self.assertIn("if: steps.region-art.outputs.ready == 'true'", workflow)
        self.assertIn("if: steps.region-art.outputs.ready != 'true'", workflow)
        for region in ("EmberScar", "Frostveil", "DrownedMire", "HollowCitadel"):
            self.assertIn(f"EOTR_{region}_AAA_Art.tscn", workflow)
            self.assertIn(f"EOTR_{region}_AAA_Art.tscn", catalog)
        self.assertIn("private static bool _regionAssetsWaitLogged", plugin)
        self.assertIn("static bool AllOriginalSourcesImported()", plugin)
        self.assertIn("Waiting for the additive AAA FBX import batch", plugin)
        self.assertNotIn("Original FBX source batch is incomplete for required region", plugin)
        runner = read("godot/Scripts/Tests/TestRunner.cs")
        for scene_name in (
            "EOTR_EmberScar_AAA_Art.tscn",
            "EOTR_Frostveil_AAA_Art.tscn",
            "EOTR_DrownedMire_AAA_Art.tscn",
            "EOTR_HollowCitadel_AAA_Art.tscn",
        ):
            self.assertIn(scene_name, runner)

    def test_aaa_region_generator_writes_a_new_source_without_replacing_original_region_blend(self):
        generator = read("Tools/Blender/generate_aaa_region_expansions.py")
        workflow = read(".github/workflows/blender-region-expansion.yml")
        self.assertIn('source_dir/"EOTR_AAA_Region_Expansion_Source.blend"', generator)
        self.assertIn('"path":"Tools/Blender/Generated/Source/EOTR_AAA_Region_Expansion_Source.blend"', generator)
        self.assertNotIn('source_dir/"EOTR_Region_Expansion_Source.blend"', generator)
        self.assertIn("EOTR_AAA_Region_Expansion_Source.blend", workflow)
        self.assertIn("EOTR_Region_Expansion_Source.blend", workflow)
        self.assertIn("IMMUTABLE SOURCE CHANGED", workflow)

    def test_new_region_sources_export_semantic_mobile_water_and_wind_foliage_materials(self):
        generator = read("Tools/Blender/generate_aaa_region_expansions.py")
        importer = read("godot/addons/eotr_art_pipeline/EotrScenePostImportPlugin.cs")
        workflow = read(".github/workflows/blender-region-expansion.yml")
        for material in (
            "EOTR_EmberScar_Foliage",
            "EOTR_Frostveil_Foliage",
            "EOTR_DrownedMire_Water",
            "EOTR_DrownedMire_Foliage",
            "EOTR_HollowCitadel_Foliage",
        ):
            self.assertIn(material, generator)
        self.assertIn('identity.Contains("Foliage"', importer)
        self.assertIn("bool waterExpected", importer)
        self.assertIn('Contains("DrownedMire"', importer)
        self.assertIn("feature/aaa-animation-tree-and-four-tier-mobile-quality", workflow)

    def test_original_character_surfaces_receive_mobile_pbr_and_preserve_channels(self):
        importer = read("godot/addons/eotr_art_pipeline/EotrScenePostImportPlugin.cs")
        shader = read("godot/shaders/eotr_character_pbr_mobile.gdshader")
        test_runner = read("godot/Scripts/Tests/TestRunner.cs")

        self.assertIn("ApplyOriginalCharacterMaterials(scene)", importer)
        self.assertIn("eotr_character_pbr_mobile.gdshader", importer)
        self.assertIn('string materialCategory = isBody ? "Body" : isEnergy ? "Energy" : "Armour"', importer)
        self.assertIn('$"EOTR_Character_{materialCategory}_{sourceMaterialName}"', importer)
        for source_channel in ("AlbedoTexture", "OrmTexture", "NormalTexture"):
            self.assertIn(source_channel, importer)
        self.assertIn("BACKLIGHT = backlight_color.rgb * backlight_strength", shader)
        self.assertIn("RIM_TINT", shader)
        self.assertIn("METALLIC = clamp(orm.b", shader)
        self.assertIn("emission_pulse", shader)
        self.assertNotIn("SSS_STRENGTH", shader)
        self.assertIn("hasBodyPbr", test_runner)
        self.assertIn("authoredStandardSurfaceCount", test_runner)
        self.assertIn("convertedMobilePbrSurfaceCount", test_runner)
        self.assertIn("allOriginalSurfacesUseMobilePbr", test_runner)
        self.assertIn("convertedMobilePbrSurfaceCount == authoredStandardSurfaceCount", test_runner)

    def test_unity_quest_signal_bus_has_a_public_godot_event_bridge_and_saved_history(self):
        unity_bus = read("Assets/EchoesOfTheRift/Runtime/Quests/QuestSignalBus.cs")
        godot_bus = read("godot/Scripts/Systems/QuestSignalBus.cs")
        quest_service = read("godot/Scripts/Systems/QuestService.cs")
        runner = read("godot/Scripts/Tests/TestRunner.cs")

        for contract in ("SignalPublished", "void Publish(string signalId, int amount = 1)"):
            self.assertIn(contract, unity_bus)
            self.assertIn(contract, godot_bus)
        self.assertIn("string.IsNullOrWhiteSpace(signalId)", godot_bus)
        self.assertIn("amount <= 0", godot_bus)
        self.assertIn("QuestSignalBus.SignalPublished += OnSignalPublished", quest_service)
        self.assertIn("QuestSignalBus.SignalPublished -= OnSignalPublished", quest_service)
        self.assertIn("OnSignalPublished(string signalId, int amount)", quest_service)
        self.assertIn("AddProgressBySignal(signalId, amount)", quest_service)
        self.assertIn("SignalHistory = new(SignalHistory, StringComparer.Ordinal)", quest_service)
        self.assertIn("questBusHistoryRestored", runner)
        self.assertIn("unity_quest_signal_bus_publish_routes_through_quest_service_and_survives_snapshot_restore", runner)

    def test_bilingual_npc_dialogue_graphs_are_conditional_and_persistent(self):
        catalog = read("godot/Scripts/Core/GameCatalog.cs")
        controller = read("godot/Scripts/World/NpcDialogueController.cs")
        world = read("godot/Scripts/Systems/WorldService.cs")
        runner = read("godot/Scripts/Tests/TestRunner.cs")

        for contract in (
            "DialogueConditionType", "DialogueEffectType",
            "DialogueChoiceDefinition", "DialogueNodeDefinition",
            "MiraDialogueGraph", "SaharDialogueGraph", "OrinDialogueGraph",
            "RamiDialogueGraph", "NabilDialogueGraph", "MarekDialogueGraph",
            "EiraDialogueGraph", "SalimDialogueGraph", "VeyraDialogueGraph",
            "AlenDialogueGraph", "BaranDialogueGraph", "HeliaDialogueGraph",
            "SadaDialogueGraph", "BuildQuestDialogueGraph", "GetDialogueGraphIssues",
        ):
            self.assertIn(contract, catalog)

        npc_graphs = (
            "MiraDialogueGraph", "SaharDialogueGraph", "OrinDialogueGraph",
            "RamiDialogueGraph", "NabilDialogueGraph", "MarekDialogueGraph",
            "EiraDialogueGraph", "SalimDialogueGraph", "VeyraDialogueGraph",
            "AlenDialogueGraph", "BaranDialogueGraph", "HeliaDialogueGraph",
            "SadaDialogueGraph",
        )
        for npc_graph in npc_graphs:
            self.assertIn(npc_graph, catalog)
        npc_definitions = catalog[catalog.index("public static readonly IReadOnlyList<NpcDefinition> Npcs"):catalog.index("public static readonly IReadOnlyList<MapLocationDefinition>")]
        self.assertEqual(npc_definitions.count("DialogueGraph, "), 13)
        self.assertEqual(npc_definitions.count("DialogueGraph, \""), 13)

        for condition in (
            "PersistentFlagSet", "PersistentFlagNotSet", "QuestActive",
            "QuestCompleted", "HasItem", "LevelAtLeast", "RegionDiscovered",
            "LocationDiscovered", "BossDefeated", "FormUnlocked",
        ):
            self.assertIn(condition, catalog)
            self.assertIn("DialogueConditionType." + condition, controller)

        for effect in (
            "SetPersistentFlag", "ClearPersistentFlag", "GiveItem",
            "RemoveItem", "AddCurrency", "AcceptQuest", "DiscoverLocation",
        ):
            self.assertIn(effect, catalog)
            self.assertIn("DialogueEffectType." + effect, controller)

        self.assertIn("RefreshBranchingDialogue", controller)
        self.assertIn("RebuildDialogueChoices", controller)
        self.assertIn("SelectDialogueChoice", controller)
        self.assertIn("CanApplyDialogueEffects", controller)
        self.assertIn("AdvanceGraphDialogue", controller)
        self.assertIn("mira_trusted_return", controller)
        self.assertIn("Completed-quest epilogues take priority", controller)
        self.assertIn("HasPersistentFlag", world)
        self.assertIn("SetPersistentFlag", world)
        self.assertIn("PersistentFlags = new(PersistentFlags)", world)
        self.assertIn("GetDialogueGraphIssues", runner)
        self.assertIn("dialogueStoryFlagRestored", runner)

    def test_android_texture_import_uses_etc2_astc_and_has_export_validation(self):
        project = read("godot/project.godot")
        validator = read("godot/addons/eotr_art_pipeline/MobileProjectConfigurationValidator.cs")
        android_workflow = read(".github/workflows/godot-android.yml")

        self.assertIn("textures/vram_compression/import_etc2_astc=true", project)
        self.assertIn("rendering/textures/vram_compression/import_etc2_astc", validator)
        self.assertIn("ETC2/ASTC mobile texture import compression is not enabled", validator)
        self.assertIn("Enforce complete-game release gates before any Android toolchain setup", android_workflow)

    def test_unity_data_contract_factories_and_mobile_save_defaults_are_ported(self):
        catalog = read("godot/Scripts/Core/GameCatalog.cs")
        runner = read("godot/Scripts/Tests/TestRunner.cs")

        self.assertIn("public static WeaponDefinition CreateSafe", catalog)
        self.assertIn("public static QuestDefinition CreateSafe", catalog)
        self.assertIn("public static FormDefinition CreateSafe", catalog)
        self.assertIn("Safe(lightDamage, .1f, .1f)", catalog)
        self.assertIn("Safe(attackRadius, .2f, .2f)", catalog)
        self.assertIn("objectives ?? Array.Empty<QuestObjectiveDefinition>()", catalog)
        self.assertIn("Math.Max(0, experienceReward)", catalog)
        self.assertIn("Safe(duration, 25f, 1f, 180f)", catalog)
        self.assertIn("Safe(energyCost, 35f, 0f, 1000f)", catalog)
        self.assertIn("Safe(auraColor.R, .15f, 0f, 1f)", catalog)
        for check in (
            "unity_weapon_definition_invalid_configuration_is_clamped_in_godot_data_factory",
            "unity_quest_definition_null_objectives_and_negative_rewards_are_safely_normalized",
            "unity_transformation_definition_nonfinite_stats_and_aura_channels_are_sanitized",
            "unity_save_data_safe_collection_defaults_and_mobile_target_frame_rate_are_preserved",
        ):
            self.assertIn(check, runner)

    def test_unity_combat_window_and_transformation_visual_set_contracts_are_ported(self):
        combat = read("godot/Scripts/Systems/CombatController.cs")
        player = read("godot/Scripts/Actors/PlayerCharacter.cs")
        runner = read("godot/Scripts/Tests/TestRunner.cs")

        self.assertIn("TryRegisterHitTarget", combat)
        self.assertIn("IsWithinAttackWindow", combat)
        self.assertIn("_hitTargets.Clear()", combat)
        self.assertIn("IsWithinAttackWindow(", combat[combat.index("private bool IsWithinCurrentAttack"):])
        self.assertIn("CommitExclusiveImportedForm", player)
        self.assertIn("CountVisibleImportedForms", player)
        self.assertIn('childName is "BodyMesh" or "Head"', player)
        self.assertIn("RestoreBaseVisual() => ApplyFormVisual", player)
        self.assertIn("current visual is preserved", player)
        for check in (
            "unity_active_attack_window_accepts_entering_targets_deduplicates_colliders_and_resets_per_swing",
            "unity_transformation_visual_set_keeps_one_original_rig_visible_and_preserves_current_rig_on_missing_form",
        ):
            self.assertIn(check, runner)

    def test_unity_edit_play_mode_test_sources_are_inventoried_and_ported_to_godot(self):
        import json

        manifest = json.loads(read("godot/metadata/unity_source_parity.json"))
        release = json.loads(read("Documentation/GODOT_RELEASE_ACCEPTANCE.json"))
        validator = read("godot/tools/validate_source_parity.py")
        runner = read("godot/Scripts/Tests/TestRunner.cs")
        game_state = read("godot/Scripts/Core/GameState.cs")
        quest_service = read("godot/Scripts/Systems/QuestService.cs")
        inventory = read("godot/Scripts/Systems/InventoryService.cs")

        group = next((item for item in manifest["source_groups"] if item["id"] == "unity_tests"), None)
        self.assertIsNotNone(group)
        self.assertEqual(group["expected_count"], 7)
        self.assertEqual(len(group["items"]), 7)
        self.assertEqual(manifest["counts"]["unity_tests_cs"], 7)
        self.assertEqual(sum(len(item["original_test_cases"]) for item in group["items"]), 31)

        for item in group["items"]:
            self.assertTrue(item["source"].startswith("Assets/EchoesOfTheRift/Tests/"))
            self.assertEqual(item["status"], "partial")
            self.assertTrue(item["godot_targets"])
            self.assertTrue(item["next_action"])
            self.assertTrue(item["parity_note"])
            for target in item["godot_targets"]:
                self.assertTrue((ROOT / target).is_file())

        self.assertIn("unity_test_source_parity", release["gates"])
        self.assertFalse(release["gates"]["unity_test_source_parity"]["passed"])
        self.assertIn("unity_tests_cs", validator)
        self.assertIn("tests_open", validator)

        self.assertIn("unity_energy_stamina_and_health_numeric_safety_rejects_nan_and_infinity", runner)
        self.assertIn("unity_save_service_rejects_invalid_slots_without_mutating_the_active_slot", runner)
        self.assertIn("unity_quest_save_integrity_saturates_int_max_progress_and_grants_reward_once", runner)
        self.assertIn("unity_delayed_pool_release_does_not_return_a_newer_reused_lease", runner)
        self.assertIn("private async Task<bool> TestDelayedPoolReleaseDoesNotReturnReusedLease", runner)
        self.assertIn("private bool TestQuestProgressSaturatesAndClaimsRewardOnce", runner)

        self.assertIn("!IsFinite(amount)", game_state)
        self.assertIn("return IsFinite(adjustedCost) &&", game_state)
        self.assertIn("float.IsFinite(value)", game_state)
        self.assertIn("long accumulated = (long)before + amount", quest_service)
        self.assertIn("(long)GameState.Instance.Currency + amount", inventory)
        self.assertIn("(long)price * quantity", inventory)
        self.assertIn("restored.ContainsKey(id)", quest_service)
        self.assertIn("ClaimReward(id)", quest_service)
        self.assertIn("ReconcileBossTransformationUnlocks", read("godot/Scripts/Systems/WorldService.cs"))
        self.assertIn("public bool UnlockForm(string formId)", game_state)
        self.assertIn("FormUnlocked?.Invoke(id)", game_state)
        self.assertIn("unity_transformation_milestones_unlock_only_the_matching_form_once_and_restore_without_notifications", runner)

    def test_unity_map_location_travel_rotation_is_preserved_through_async_android_scene_swap(self):
        catalog = read("godot/Scripts/Core/GameCatalog.cs")
        world = read("godot/Scripts/Systems/WorldService.cs")
        loader = read("godot/Scripts/World/WorldRegionLoader.cs")
        hud = read("godot/Scripts/UI/GameplayHud.cs")
        runner = read("godot/Scripts/Tests/TestRunner.cs")

        self.assertIn("Quaternion TravelRotation = default", catalog)
        self.assertIn("Quaternion SafeTravelRotation", catalog)
        self.assertIn("Quaternion.FromEuler(safeEulerRadians)", catalog)
        self.assertIn("Mathf.DegToRad(safeEuler.Y)", catalog)
        self.assertIn("TravelRotation.Normalized()", catalog)
        self.assertIn("RegionTransitionRequested.Invoke(id, spawnPosition, NormalizeRotation(spawnRotation), false)", world.replace("\n", " "))
        self.assertIn("FastTravel(MapLocationDefinition location)", world)
        self.assertIn("location.SafeTravelRotation", world)
        self.assertIn("!DiscoveredLocations.Add(locationId)", world)
        self.assertIn("ActivatedShrines.Add(locationId)", world)
        self.assertIn("ResolveCandidateSpawnTransform", loader)
        self.assertIn("requestedRotation: spawnRotation", loader)
        self.assertIn("_pendingPlayerRotation", loader)
        normalized_loader = " ".join(loader.split())
        self.assertIn("CommitRegionTransition( destinationRegion, destinationPosition, destinationRotation)", normalized_loader)
        self.assertIn("_player.GlobalBasis = new Basis(WorldService.NormalizeRotation(rotation))", loader)
        self.assertIn("WorldService.Instance.FastTravel(selected)", hud)
        self.assertIn("unity_world_map_location_definition_preserves_region_marker_travel_position_and_euler_rotation", runner)
        self.assertIn("unity_zero_euler_shrine_rotation_maps_to_identity_in_godot", runner)
        self.assertIn("requestedRotation.IsEqualApprox(destinationRotation)", runner)
        self.assertIn("requestedRotation.IsEqualApprox(expectedRotation)", runner)

    def test_unity_world_interaction_components_and_async_region_commit_are_ported(self):
        interactor = read("godot/Scripts/World/PlayerInteractor.cs")
        interactable = read("godot/Scripts/World/WorldInteractable.cs")
        destructible = read("godot/Scripts/World/WorldDestructible.cs")
        loader = read("godot/Scripts/World/WorldRegionLoader.cs")
        world = read("godot/Scripts/Systems/WorldService.cs")
        hud = read("godot/Scripts/UI/GameplayHud.cs")
        runner = read("godot/Scripts/Tests/TestRunner.cs")

        self.assertIn("InteractionOriginPath", interactor)
        self.assertIn("Configure(Node3D? origin, float radius = 2.4f", interactor)
        self.assertIn("ClearTarget()", interactor)
        self.assertIn("PromptChanged?.Invoke(_currentPrompt)", interactor)
        self.assertIn("InputMap and MobileControls dispatch into PlayerCharacter", interactor)

        for configure in (
            "ConfigureRegionGate", "ConfigureShrine", "ConfigureTreasureCache",
            "ConfigureResource", "ConfigurePersistentDoor", "ConfigureLever",
            "ConfigureCampfire",
        ):
            self.assertIn(configure, interactable)
        self.assertIn("Configure(RegionDefinition destination)", interactable)
        self.assertIn("Configure(MapLocationDefinition location)", interactable)
        self.assertIn("public event Action? CacheOpened", interactable)
        self.assertIn("StartsOpened ||", interactable)
        self.assertIn("_cacheOpened = true", interactable)
        self.assertIn("RegionLoader is not null", interactable)
        self.assertIn("!RegionTransitionInProgress", interactable)
        self.assertIn("public void Configure(", destructible)
        self.assertIn("LootQuantity = Math.Clamp(quantity, 1, 99)", destructible)

        self.assertIn('AddToGroup("world_region_loaders")', loader)
        self.assertIn("RegionTransitionRequested += OnRegionTransitionRequested", loader)
        self.assertIn("ResourceLoader.LoadThreadedRequest", loader)
        self.assertIn("WorldService.Instance.CommitRegionTransition", loader)
        self.assertIn("WorldRegionLoader owns the asynchronous handoff", interactable)
        enter_region = interactable[interactable.index("private bool EnterRegion"):interactable.index("private bool UseShrine")]
        self.assertNotIn("TeleportTo", enter_region)
        map_travel = hud[hud.index("private void OpenWorldMapForRegion"):hud.index("private void OpenPauseSettings")]
        self.assertNotIn("_player.TeleportTo(selected.TravelPosition)", map_travel)
        self.assertIn("if (WorldService.Instance.FastTravel(selected))", map_travel)

        self.assertIn("unity_treasure_cache_configure_preserves_reward_and_starts_opened_contract", runner)
        self.assertIn("unity_resource_node_configure_preserves_locale_quantity_persistence_and_extra_quest_signal", runner)
        self.assertIn("unity_destructible_world_object_configure_preserves_loot_and_stable_identity", runner)
        self.assertIn("unity_treasure_cache_starts_opened_disables_interaction_without_a_persistent_id", runner)

    def test_android_diagnostics_reports_streaming_audio_hitstop_and_quality_budgets(self):
        overlay = read("godot/Scripts/UI/PerformanceDiagnosticsOverlay.cs")
        streamer = read("godot/Scripts/World/RegionActorStreamingManager.cs")
        audio = read("godot/Scripts/Systems/AudioManager.cs")
        hitstop = read("godot/Scripts/Systems/CombatHitStopController.cs")

        for metric in (
            "LastTrackedActorCount", "LastVisibleActorCount", "LastSimulatedActorCount",
            "ActiveSoundVoices", "ActiveDialogueVoices", "MusicUnderruns",
            "AmbienceUnderruns", "SfxUnderruns", "DialogueUnderruns",
            "CombatHitStopController.Instance", "GC.GetTotalMemory",
            "GameState.Instance.QualityPreset", "GameState.Instance.TargetFrameRate",
        ):
            self.assertIn(metric, overlay)
        self.assertIn('"region_actor_streamers"', overlay)
        self.assertIn('AddToGroup("region_actor_streamers")', streamer)
        self.assertIn("IsActiveRegion", streamer)
        self.assertIn("RestoreTimeScale", hitstop)
        self.assertIn("DialogueUnderruns", audio)

    def test_original_procedural_audio_has_weather_specific_ambience_and_transition_cues(self):
        audio = read("godot/Scripts/Systems/AudioManager.cs")
        runner = read("godot/Scripts/Tests/TestRunner.cs")

        for weather in (
            "clear", "rain", "snow", "blizzard", "volcanic_ash",
            "rift_storm", "eclipse", "fog", "toxic_mist", "wind", "heat_haze",
        ):
            self.assertIn(f'"{weather}"', audio)
        for cue in (
            "weather_clear", "weather_rain", "weather_snow", "weather_blizzard",
            "weather_ash", "weather_rift_storm", "weather_eclipse",
            "weather_fog", "weather_toxic_mist", "weather_wind", "weather_heat_haze",
        ):
            self.assertIn(f'_cueSamples["{cue}"]', audio)
            self.assertIn(f'AudioManager.IsSupportedCue("{cue}")', runner)

        self.assertIn("float weatherLayer = _weatherId switch", audio)
        self.assertIn("FillAmbienceBuffer", audio)
        self.assertIn('SetBusVolume("Ambience"', audio)
        self.assertIn("audioManager.AvailableCueCount == 45", runner)
        for cue in (
            "transform_rift_awakening", "transform_wildheart",
            "transform_astral", "transform_sovereign",
            "transform_reveal_rift_awakening", "transform_reveal_wildheart",
            "transform_reveal_astral", "transform_reveal_sovereign",
        ):
            self.assertIn(f'_cueSamples["{cue}"]', audio)
            self.assertIn(f'audioManager.HasCue("{cue}")', runner)
        self.assertIn('AudioManager.IsSupportedCue("footstep_grass")', runner)
        self.assertIn('AudioManager.IsSupportedCue("footstep_stone")', runner)
        self.assertIn('AudioManager.IsSupportedCue("footstep_wood")', runner)
        self.assertIn('AudioManager.IsSupportedCue("footstep_snow")', runner)
        self.assertIn('AudioManager.IsSupportedCue("footstep_mud")', runner)
        self.assertIn('AudioManager.IsSupportedCue("footstep_ash")', runner)

    def test_combat_hitstop_is_bounded_overlap_safe_and_restores_on_real_time(self):
        hitstop = read("godot/Scripts/Systems/CombatHitStopController.cs")
        project = read("godot/project.godot")
        player = read("godot/Scripts/Actors/PlayerCharacter.cs")
        enemy = read("godot/Scripts/Actors/EnemyCharacter.cs")
        runner = read("godot/Scripts/Tests/TestRunner.cs")

        self.assertIn("CombatHitStopController", project)
        self.assertIn("ProcessModeEnum.Always", hitstop)
        self.assertIn("Time.GetTicksUsec()", hitstop)
        self.assertIn("Math.Max(_restoreAtMicroseconds, requestedDeadline)", hitstop)
        self.assertIn("Engine.TimeScale = Math.Min(_previousTimeScale, requestedScale)", hitstop)
        self.assertIn("Engine.TimeScale = _previousTimeScale", hitstop)
        self.assertIn("if (_active)\n            RestoreTimeScale();", hitstop)
        self.assertIn("RequestHitStop(.046", player)
        self.assertIn("RequestHitStop(", enemy)
        self.assertIn("SanitizeDuration", runner)
        self.assertIn("SanitizeTimeScale", runner)

    def test_mobile_third_person_camera_has_collision_zoom_and_dynamic_fov(self):
        player = read("godot/Scripts/Actors/PlayerCharacter.cs")
        scene = read("godot/scenes/actors/player.tscn")
        runner = read("godot/Scripts/Tests/TestRunner.cs")

        self.assertIn("SpringArm3D", scene)
        self.assertIn("collision_mask = 1", scene)
        self.assertIn("SetMobileZoomDelta", player)
        self.assertIn("SpringLength = Mathf.Clamp", player)
        self.assertIn("ComputeDynamicCameraFov", player)
        self.assertIn("Mathf.Exp(-8.5f", player)
        self.assertIn("horizontalSpeed", player)
        self.assertIn("sprintExpansion", player)
        self.assertIn("dodgeExpansion", player)
        self.assertIn("camera_impact_respects_reduced_camera_shake_accessibility_setting", runner)
        self.assertIn("dynamic_camera_fov_smoothly_scales_with_walk_sprint_and_dodge_without_idle_zoom", runner)

    def test_npc_day_night_routines_move_the_interactable_and_original_animation_rig(self):
        routine = read("godot/Scripts/World/AmbientVillagerWanderBehaviour.cs")
        npc = read("godot/Scripts/World/NpcDialogueController.cs")
        composer = read("godot/Scripts/World/RegionPopulationComposer.cs")
        streaming = read("godot/Scripts/World/RegionActorStreamingManager.cs")

        self.assertIn("_mover = GetParent() as Node3D ?? this", routine)
        self.assertIn("_npc = GetParent() as NpcDialogueController", routine)
        self.assertIn("_mover.GlobalPosition = next", routine)
        self.assertIn("WorldService.Instance.WorldTimeHours", routine)
        self.assertIn("ResolveSchedulePeriod", routine)
        self.assertIn("hour >= 20f || hour < 5f", routine)
        self.assertIn("hour >= 5f && hour < 8f", routine)
        self.assertIn("hour >= 17f", routine)
        self.assertIn("DawnWaypoints", routine)
        self.assertIn("EveningWaypoints", routine)
        self.assertIn("NightWaypoints", routine)
        self.assertIn("_npc.IsDialogueActive", routine)
        self.assertIn('_npc.SetAmbientRoutineAnimation(clip)', routine)
        self.assertIn('"Walk"', routine)
        self.assertIn("NpcRoutineCatalog.GetAmbientAnimation", routine)
        self.assertIn('if (!_actorVisual.HasClip(clip))', npc)
        self.assertIn('_actorVisual.Play(clip, restart: false)', npc)
        self.assertIn('_ambientRoutineClip', npc)
        self.assertIn("NpcRoutineCatalog.TryGet(spec.NpcId", composer)
        self.assertIn("dawnRoute:", composer)
        self.assertIn("eveningRoute:", composer)
        self.assertIn("nightRoute:", composer)
        self.assertIn("npc.AddChild(routine)", composer)
        self.assertIn("IsActiveRegion", routine)
        self.assertIn("IsActiveRegion", streaming)

    def test_worker_thread_actor_distance_streaming_preserves_interactive_actors(self):
        manager = read("godot/Scripts/World/RegionActorStreamingManager.cs")
        interface = read("godot/Scripts/World/IRegionStreamable.cs")
        enemy = read("godot/Scripts/Actors/EnemyCharacter.cs")
        npc = read("godot/Scripts/World/NpcDialogueController.cs")
        merchant = read("godot/Scripts/World/ShopkeeperInteractable.cs")
        builder = read("godot/Scripts/World/WorldBuilder.cs")

        self.assertIn("WorkerThreadPool.AddTask", manager)
        self.assertIn("private long _workerTaskId", manager)
        self.assertNotIn(".DistanceSquared(", manager)
        self.assertIn("WorkerThreadPool.IsTaskCompleted", manager)
        self.assertIn("WorkerThreadPool.WaitForTaskCompletion", manager)
        self.assertIn("CalculateDistanceBudget", manager)
        self.assertIn("immutable value data", manager)
        self.assertIn("InstanceId", manager)
        self.assertIn("IRegionStreamable", interface)
        self.assertIn("SetStreamingState(bool visible, bool simulationEnabled)", interface)
        self.assertIn("KeepStreamActive => IsBoss", enemy)
        self.assertIn('AddToGroup("npcs")', npc)
        self.assertIn("KeepStreamActive => IsDialogueActive", npc)
        self.assertIn('AddToGroup("shopkeepers")', merchant)
        self.assertIn("KeepStreamActive => _talking || ShopService.Instance.IsOpen", merchant)
        self.assertIn("CollisionLayer = simulationEnabled ? _streamCollisionLayer : 0u", enemy)
        self.assertIn("ProcessModeEnum.Disabled", enemy)
        self.assertIn("RegionActorStreamingManager", builder)
        self.assertIn("FullSimulationRadius = 38f", builder)
        self.assertIn("VisibilityRadius = 72f", builder)
        self.assertIn("_managedInstanceIds", manager)
        self.assertIn("streamable.SetStreamingState(true, true)", manager)
        exit_body = manager[manager.index("public override void _ExitTree"):]
        self.assertIn("foreach (ulong instanceId in _managedInstanceIds)", exit_body)
        self.assertNotIn('GetNodesInGroup(group)', exit_body)

    def test_in_game_pause_menu_exposes_full_mobile_settings_and_remains_paused(self):
        hud = read("godot/Scripts/UI/GameplayHud.cs")

        self.assertIn("OpenPauseSettings", hud)
        self.assertIn('Text = LocaleService.Instance.Text("settings")', hud)
        self.assertIn("settings.Pressed += OpenPauseSettings", hud)
        self.assertIn("ClosePauseSettings", hud)
        self.assertIn("The parent Pause menu remains open; never resume the world here.", hud)
        self.assertIn("GetTree().Paused = true;", hud[hud.index("private void ClosePauseSettings"):hud.index("private void TogglePause")])

        for setting in (
            "Master volume", "Music", "Dialogue", "Sound effects", "Ambience",
            "3D render scale", "Shadow quality", "Shadow distance",
            "Anti-aliasing", "Texture mipmap bias", "Anisotropic filtering",
            "Target FPS", "Camera sensitivity", "Touch control size",
            "Left-handed layout", "Haptic feedback", "Reduced camera shake",
        ):
            self.assertIn(setting, hud)

        self.assertIn("MobilePerformanceProfile.ConfigurePreset", hud)
        self.assertIn("GameState.Instance.NotifySettingsChanged()", hud)
        self.assertIn('AudioManager.Instance.SetVolume("Dialogue"', hud)
        self.assertIn("SaveService.Instance.RequestAutosave()", hud)
        self.assertIn("if (GetTree().Paused) GetTree().Paused = false;", hud)

    def test_main_menu_contains_continue_new_load_settings_credits_and_exit(self):
        menu = read("godot/Scripts/UI/MainMenuController.cs")
        locale = read("godot/Scripts/Core/LocaleService.cs")
        for action in (
            'AddButton("continue"', 'AddButton("new_game"', 'AddButton("load"',
            'AddButton("settings"', 'AddButton("credits"', 'AddButton("exit"',
        ):
            self.assertIn(action, menu)
        self.assertIn("OpenLoadSelection", menu)
        self.assertIn("SaveService.Instance.LoadSlot(selectedSlot)", menu)
        self.assertIn('GetTree().ChangeSceneToFile("res://scenes/gameplay.tscn")', menu)
        self.assertIn('["load"]="تحميل لعبة"', locale)
        self.assertIn('["exit"]="خروج"', locale)
        self.assertIn('["load"]="Load Game"', locale)
        self.assertIn('["exit"]="Exit"', locale)


    def test_android_spatial_audio_uses_cached_pcm_and_bounded_3d_voice_pool(self):
        audio = read("godot/Scripts/Systems/AudioManager.cs")
        combat = read("godot/Scripts/Systems/CombatController.cs")
        player = read("godot/Scripts/Actors/PlayerCharacter.cs")

        self.assertIn("AudioStreamPlayer3D", audio)
        self.assertIn("AudioStreamWav.FormatEnum.Format16Bits", audio)
        self.assertIn("BinaryPrimitives.WriteInt16LittleEndian", audio)
        self.assertIn("private const int SpatialVoiceCount = 12", audio)
        self.assertIn("CreateSpatialVoicePool()", audio)
        self.assertIn("BuildSpatialCueStreamBank()", audio)
        self.assertIn("public bool PlaySpatialCue(", audio)
        self.assertIn("AreaMask = 1", audio)
        self.assertIn('ReverbBusName = "InteriorReverb"', audio)
        self.assertIn("new AudioEffectReverb", audio)
        self.assertIn("PlaySpatialCue(", combat)
        self.assertIn("PlaySpatialCue(", player)
        self.assertIn('string bus = "SFX"', audio)
        self.assertIn('"Dialogue" => GameState.Instance.DialogueVolume', audio)
        self.assertIn("selected.Bus = bus", audio)
        self.assertIn('bus: "Dialogue"', read("godot/Scripts/World/NpcDialogueController.cs"))
        self.assertIn("PlaySpatialCue(", read("godot/Scripts/Actors/EnemyCharacter.cs"))
        self.assertIn("PlaySpatialCue(", read("godot/Scripts/World/WorldInteractable.cs"))
        self.assertIn("CreateDrownedMireInteriorAcoustics()", read("godot/Scripts/World/WorldBuilder.cs"))
        self.assertIn("private static float[] CreateFootstep(", audio)
        self.assertIn('"footstep_grass"', audio)
        self.assertIn('"footstep_stone"', audio)
        self.assertIn('"footstep_wood"', audio)
        self.assertIn('"footstep_snow"', audio)
        self.assertIn('"footstep_mud"', audio)
        self.assertIn('"footstep_ash"', audio)
        self.assertIn("UpdateFootstepAudio(delta)", player)
        self.assertIn("ComputeFootstepInterval(", player)
        self.assertIn("ResolveFootstepCue(", player)
        self.assertIn("zone.Position = parent.ToLocal(worldCenter)", audio)
        self.assertNotIn("zone.GlobalPosition = worldCenter", audio)
        self.assertIn("ComputeFootstepHapticIntensity(", player)
        self.assertIn("TriggerHapticFeedback(hapticIntensity, .02f)", player)
        self.assertIn("DisplayServer.GetDisplaySafeArea()", read("godot/Scripts/UI/PremiumCanvasUIFactory.cs"))
        self.assertIn("DisplayServer.ScreenGetSize()", read("godot/Scripts/UI/PremiumCanvasUIFactory.cs"))
        self.assertNotIn("DisplayServer.WindowGetSize()", read("godot/Scripts/UI/PremiumCanvasUIFactory.cs"))
        self.assertIn("CalculateSafeAreaRect(", read("godot/Scripts/UI/MobileControls.cs"))
        self.assertIn("DisplayServer.ScreenGetSize()", read("godot/Scripts/UI/MobileControls.cs"))
        safe_area_controller = read("godot/Scripts/UI/SafeAreaLayoutController.cs")
        self.assertIn("_viewport.SizeChanged += OnDisplayMetricsChanged", safe_area_controller)
        self.assertIn("_window.SizeChanged += OnDisplayMetricsChanged", safe_area_controller)
        self.assertIn("if (what == 2016)", safe_area_controller)
        self.assertIn("PremiumCanvasUIFactory.ApplySafeArea(_target)", safe_area_controller)
        self.assertIn("safeAreaLayout.Configure(safeArea)", read("godot/Scripts/UI/PremiumCanvasUIFactory.cs"))
        self.assertIn("RefreshCount >= 2", read("godot/Scripts/Tests/TestRunner.cs"))
        self.assertIn("permissions/vibrate=true", read("godot/export_presets.cfg"))
        self.assertIn("android_safe_area_maps_physical_notch_pixels_to_phone_and_tablet_viewports", read("godot/Scripts/Tests/TestRunner.cs"))
        self.assertIn("six_surface_footsteps_use_region_materials_speed_scaled_cadence_and_opt_in_haptics", read("godot/Scripts/Tests/TestRunner.cs"))

    def test_camera_adjacent_foliage_fade_tracks_the_live_mobile_camera(self):
        shader = read("godot/shaders/eotr_foliage_wind.gdshader")
        weather = read("godot/Scripts/World/RegionalWeatherFx.cs")
        runner = read("godot/Scripts/Tests/TestRunner.cs")

        self.assertIn("varying vec3 foliage_world_position", shader)
        self.assertIn("camera_world_position", shader)
        self.assertIn("camera_fade_radius", shader)
        self.assertIn("camera_fade_softness", shader)
        self.assertIn("camera_fade_strength", shader)
        self.assertIn("mix(1.0, camera_fade, clamp(camera_fade_strength", shader)
        self.assertIn("GetViewport().GetCamera3D()", weather)
        self.assertIn('SetShaderParameter("camera_world_position"', weather)
        self.assertIn("ComputeCameraFoliageFadeAlpha(", weather)
        self.assertIn("camera_adjacent_foliage_fades_smoothly_without_disabling_distant_canopies", runner)

if __name__ == "__main__":
    unittest.main()



def test_hero_eye_gaze_is_smoothed_and_manual_blinks_are_tested_on_the_imported_rig():
    driver = read("godot/Scripts/Actors/HeroAnimationDriver.cs")
    runner = read("godot/Scripts/Tests/TestRunner.cs")
    assert "FacialGazeResponse" in driver
    assert "FacialGazeWeight" in driver
    assert "MathF.Exp(-FacialGazeResponse" in driver
    assert "SetLookTarget(null)" in runner
    assert "gazeFadesOutSmoothly" in runner
    assert "TriggerBlink(.40f)" in runner
    assert "manualBlinkMovesBothEyelids" in runner
    assert "manualBlinkReturnsToRest" in runner
    assert "hero_manual_cinematic_blink_moves_both_original_eyelids_and_restores_pose" in runner



def test_hero_hand_ik_uses_separate_high_influence_solver_probe_and_restores_dialogue_weights():
    runner = read("godot/Scripts/Tests/TestRunner.cs")
    driver = read("godot/Scripts/Actors/HeroAnimationDriver.cs")
    assert "handIkMotionProbeDrivesBothArms" in runner
    assert "leftMotionTargetAccepted" in runner and "rightMotionTargetAccepted" in runner
    assert "SetHandIkTarget(\"left\", leftMotionGoal, .65f)" in runner
    assert "SetHandIkTarget(\"right\", rightMotionGoal, .65f)" in runner
    assert "dialogueWeightsRestored" in runner
    assert "SetHandIkTarget(\"left\", leftHandGoal, .10f)" in runner
    assert "SetHandIkTarget(\"right\", rightHandGoal, .24f)" in runner
    assert "UpdateHandIkPoles();" in driver




def test_hero_hand_ik_motion_probe_freezes_animation_tree_and_reads_processed_pose():
    runner = read("godot/Scripts/Tests/TestRunner.cs")
    assert "handIkProbeTree.Active = false" in runner
    assert "SkeletonModifier3D.SignalName.ModificationProcessed, leftMotionCallback" in runner
    assert "SkeletonModifier3D.SignalName.ModificationProcessed, rightMotionCallback" in runner
    assert "leftMotionModifierProcessed && rightMotionModifierProcessed" in runner
    assert "handIkProbeTree.Active = previousAnimationTreeActive" in runner



def test_hand_ik_poles_use_cached_bind_pose_bend_not_the_modified_elbow():
    driver = read("godot/Scripts/Actors/HeroAnimationDriver.cs")
    setup_start = driver.index("private void SetupHandPlacementIK")
    setup_end = driver.index("private void CacheFacialEyeRig", setup_start)
    update_start = driver.index("private void UpdateHandIkPoles")
    update_end = driver.index("private void SetupFootPlacementIK", update_start)
    setup = driver[setup_start:setup_end]
    update = driver[update_start:update_end]
    assert "_handIkRestBendDirections[side]" in setup
    assert "_handIkElbowAxisFractions[side]" in setup
    assert "elbowPose.Origin - projectedRestElbow" in setup
    assert "_handIkRestBendDirections.TryGetValue" in update
    assert "_handIkElbowAxisFractions.TryGetValue" in update
    assert "GetBoneGlobalPose(elbowIndex)" not in update
    assert "feeds the solver's own" in update



def test_four_hero_forms_share_distinct_biome_pbr_palettes_across_import_cloth_cinematics_and_combat():
    profiles = read("godot/Scripts/Actors/HeroPresentationProfiles.cs")
    importer = read("godot/addons/eotr_art_pipeline/EotrScenePostImportPlugin.cs")
    shader = read("godot/shaders/eotr_character_pbr_mobile.gdshader")
    cloth = read("godot/Scripts/Actors/HeroVisualDetailLayer.cs")
    driver = read("godot/Scripts/Actors/HeroAnimationDriver.cs")
    cinematic = read("godot/Scripts/Actors/TransformationCinematicDirector.cs")
    runner = read("godot/Scripts/Tests/TestRunner.cs")

    for form in (
        "rift_awakening", "wildheart_ascension",
        "astral_ascendant", "rift_sovereign",
    ):
        assert f'"{form}"' in profiles
    for biome in ("verdant_reach", "ember_scar", "frostveil", "hollow_citadel"):
        assert f'"{biome}"' in profiles

    assert "HeroPresentationProfiles.Get(formId)" in profiles
    assert "ResolveWeaponTrailColor(string? formId, string? weaponStyle)" in profiles
    assert "ApplyOriginalCharacterMaterials(scene, sourceForm)" in importer
    assert "Get(textureBiome, textureFamily, 512)" in importer
    assert 'SetShaderParameter("form_tint"' in importer
    assert 'SetShaderParameter("form_accent_color"' in importer
    assert 'SetMeta("eotr_hero_form_id"' in importer
    assert "uniform vec4 form_tint" in shader
    assert "uniform vec4 form_accent_color" in shader
    assert "HeroPresentationProfiles.Get(form)" in cloth
    assert "HeroPresentationProfiles.ResolveWeaponTrailColor(formId, weaponStyle)" in profiles
    assert "ResolveWeaponTrailColor(style, _activeHeroFormId)" in driver
    assert "HeroPresentationProfiles.Get(formId)" in cinematic
    assert "identity.PrimaryAccent" in cinematic
    assert "identity.SecondaryAccent" in cinematic
    assert "rootProfileMatches" in runner
    assert "allSurfacesMatch" in runner


def test_live_weather_drives_mobile_terrain_pbr_foliage_and_water_materials_without_global_forward_plus_effects():
    atmosphere = read("godot/Scripts/World/WorldAtmosphere.cs")
    importer = read("godot/addons/eotr_art_pipeline/EotrScenePostImportPlugin.cs")
    triplanar = read("godot/shaders/eotr_triplanar_pbr.gdshader")
    terrain = read("godot/shaders/eotr_biome_terrain_mobile.gdshader")
    foliage = read("godot/shaders/eotr_foliage_wind.gdshader")
    water = read("godot/shaders/eotr_water.gdshader")
    runner = read("godot/Scripts/Tests/TestRunner.cs")

    for shader in (
        "eotr_biome_terrain_mobile.gdshader",
        "eotr_triplanar_pbr.gdshader",
        "eotr_foliage_wind.gdshader",
        "eotr_water.gdshader",
    ):
        assert shader in atmosphere
    assert "ResolveWeatherMaterialFamily" in atmosphere
    assert "GetSurfaceOverrideMaterial(surface)" in atmosphere
    for material_group in ("world_water", "world_pbr_surfaces"):
        assert f'AddToGroup("{material_group}"' in importer
    assert "builder.EnvironmentReady" in atmosphere
    assert "!IsActiveRegion" in atmosphere
    assert "_weatherMaterialsCached" in atmosphere
    assert "_weatherMaterials" in atmosphere
    assert "Persistent node groups are an optional diagnostic" in atmosphere
    assert "classify the actual ShaderMaterial resource" in atmosphere
    assert "_weatherMaterialUpdateRemaining = .14d" in atmosphere
    assert "_weatherMaterialRescanRemaining = 1.25d" in atmosphere
    assert "SmoothWeatherSurfaceState" in atmosphere
    assert "ResolveWeatherSurfaceState" in atmosphere

    for shader in (triplanar, terrain, foliage):
        for parameter in ("weather_wetness", "weather_snow_coverage", "weather_ash_coverage"):
            assert parameter in shader
    assert "weather_disturbance" in water
    assert "disturbance * 0.62" in water
    assert "stormFoam" in water

    assert "rain_snow_ash_and_rift_storm_drive_distinct_smoothed_mobile_surface_states" in runner
    assert "all_five_authored_region_scenes_bake_and_register_queryable_navigation_surfaces" in runner


def test_four_imported_hero_scenes_must_expose_their_actual_form_material_profile():
    runner = read("godot/Scripts/Tests/TestRunner.cs")
    importer = read("godot/addons/eotr_art_pipeline/EotrScenePostImportPlugin.cs")

    assert "private bool TestGeneratedHeroScene(string resourcePath)" in runner
    assert "packed.Instantiate<Node3D>()" in runner
    assert "eotr_hero_form_id" in runner
    assert "eotr_hero_pbr_biome" in runner
    assert "eotr_hero_material_surface_count" in runner
    assert "form_accent_color" in runner
    assert "profiledSurfaces > 0" in runner
    assert "allSurfacesMatch && rootProfileMatches" in runner
    assert "eotr_hero_material_profile_version" in importer



def test_melee_ability_and_projectile_impacts_follow_the_active_hero_transformation_palette():
    impact = read("godot/Scripts/Systems/CombatImpactFeedback.cs")
    combat = read("godot/Scripts/Systems/CombatController.cs")
    projectile = read("godot/Scripts/Actors/EnergyProjectile.cs")
    runner = read("godot/Scripts/Tests/TestRunner.cs")

    assert "HeroPresentationProfiles.ResolveWeaponTrailColor(identity.FormId, weaponStyle)" in impact
    assert "identity.PrimaryAccent" in impact
    assert "formKey" in impact
    assert 'SetMeta("eotr_impact_form_id"' in impact
    assert "formId: _owner.ActiveHeroFormId" in combat
    assert "impactFormId: _owner.ActiveHeroFormId" in combat
    assert "ResolveProjectileColor" in projectile
    assert "ResolveProjectileMaterial" in projectile
    assert "VisualMaterialCache" in projectile
    assert "_visual.MaterialOverride = ResolveProjectileMaterial(" in projectile
    assert "impactStyle: \"spear\", impactFormId: \"astral_ascendant\"" in runner
    assert "impactStyle: \"greatsword\", impactFormId: \"wildheart_ascension\"" in runner
    assert "reusedPaletteReassigned" in runner
    assert "source: _owner" in combat
    assert "telegraphAccent" in combat
    assert "formIdentity.SecondaryAccent" in combat
    assert "player_projectile_materials_follow_form_identity_and_hostile_projectiles_keep_enemy_palette" in runner
    assert "public string ActiveHeroFormId" in read("godot/Scripts/Actors/PlayerCharacter.cs")
    assert "private string _impactFormId" in projectile
    assert "formId: _impactFormId" in projectile
    assert "weapon_impact_flash_ring_and_sparks_use_the_active_transformation_palette" in runner
    assert 'formId: "astral_ascendant"' in runner



def test_enemy_damage_numbers_reuse_the_attacking_hero_form_palette_with_critical_gold_preserved():
    enemy = read("godot/Scripts/Actors/EnemyCharacter.cs")
    player = read("godot/Scripts/Actors/PlayerCharacter.cs")
    runner = read("godot/Scripts/Tests/TestRunner.cs")

    assert "ResolveDamageNumberColor(bool critical, string formId = \"\")" in enemy
    assert "damage.Source is PlayerCharacter attacker ? attacker.ActiveHeroFormId : \"\"" in enemy
    assert "HeroPresentationProfiles.Get(formId)" in enemy
    assert "identity.PrimaryAccent.Lightened(.18f)" in enemy
    assert "damage_numbers_follow_the_active_hero_palette_while_critical_numbers_stay_gold" in runner
    assert "public string ActiveHeroFormId" in player



def test_npc_dialogue_portrait_panel_and_speaker_name_follow_current_region_palette():
    dialogue = read("godot/Scripts/World/NpcDialogueController.cs")
    runner = read("godot/Scripts/Tests/TestRunner.cs")

    assert "ResolveDialogueRegionAccent(string regionId)" in dialogue
    assert "RegionalLightingCatalog.Get(regionId).TwilightSunColor" in dialogue
    assert 'SetMeta("eotr_dialogue_region_id", dialogueRegionId)' in dialogue
    assert 'SetMeta("eotr_dialogue_region_accent", regionAccent.ToHtml())' in dialogue
    assert "regionAccent.R, regionAccent.G, regionAccent.B, .95f" in dialogue
    assert '"font_color", regionAccent.Lightened(.18f)' in dialogue
    assert "portraitAccent.R, portraitAccent.G, portraitAccent.B, .88f" in dialogue
    assert "npc_dialogue_panel_portrait_and_speaker_accents_follow_all_five_regions" in runner

def test_all_five_biomes_stream_distinct_understory_detail_batches_with_mobile_budgeting():
    foliage = read("godot/Scripts/World/RegionalFoliageStreamer.cs")
    runner = read("godot/Scripts/Tests/TestRunner.cs")

    assert "BuildUnderstoryDetailMesh(_regionId)" in foliage
    assert "BiomeUnderstoryDetails" in foliage
    assert "GetUnderstoryDetailBudget(string regionId, string preset, int distance)" in foliage
    assert "GetUnderstoryColor(string regionId)" in foliage
    assert "Understory = understory.ToArray()" in foliage
    assert "UnderstoryCount = result.Understory.Length" in foliage
    assert "frostveil" in foliage and "drowned_mire" in foliage
    assert "hollow_citadel" in foliage and "ember_scar" in foliage
    assert "ActiveUnderstoryInstanceCount" in runner
    assert "GetUnderstoryDetailBudget(region, \"medium\", 0) > 0" in runner
    assert "Distinct(StringComparer.OrdinalIgnoreCase).Count() == 5" in runner


def test_new_game_opening_cinematic_has_a_timed_mobile_rift_tear_and_runtime_acceptance():
    cinematic = read("godot/Scripts/UI/OpeningCinematic.cs")
    shader = read("godot/shaders/eotr_rift_portal.gdshader")
    runner = read("godot/Scripts/Tests/TestRunner.cs")

    assert "res://shaders/eotr_rift_portal.gdshader" in cinematic
    assert "CinematicRiftPortal" in cinematic
    assert "CinematicRiftOuterRim" in cinematic
    assert "CinematicRiftPulseLight" in cinematic
    assert "UpdateRiftRevealPresentation" in cinematic
    assert 'SetShaderParameter("portal_intensity", intensity)' in cinematic
    assert "portalMaterial?.Shader?.ResourcePath" in runner
    assert "new_game_opening_cinematic_loads_original_hero_and_world_with_an_animated_rift_reveal_stage" in runner
    for parameter in ("vortex_speed", "swirl_scale", "distortion_strength"):
        assert parameter in shader

def test_regional_understory_visual_layer_and_opening_cinematic_rift_stage_are_wired_and_runtime_checked():
    foliage = read("godot/Scripts/World/RegionalFoliageStreamer.cs")
    opening = read("godot/Scripts/UI/OpeningCinematic.cs")
    runner = read("godot/Scripts/Tests/TestRunner.cs")
    portal_shader = read("godot/shaders/eotr_rift_portal.gdshader")

    assert "BuildUnderstoryDetailMesh(_regionId)" in foliage
    assert "BiomeUnderstoryDetails" in foliage
    assert "GetUnderstoryDetailBudget" in foliage
    assert "Understory = understory.ToArray()" in foliage
    assert "UnderstoryCount = result.Understory.Length" in foliage
    assert "new Color(.52f, .78f, .88f)" in foliage
    assert "new Color(.18f, .47f, .22f)" in foliage
    assert "new Color(.36f, .20f, .52f)" in foliage
    assert "new Color(.52f, .27f, .085f)" in foliage
    assert "ActiveUnderstoryInstanceCount" in runner
    assert "GetUnderstoryDetailBudget(region, \"medium\", 0) > 0" in runner

    assert "AddCinematicRift(worldRoot)" in opening
    assert "CinematicRiftPortal" in opening
    assert "CinematicRiftOuterRim" in opening
    assert "CinematicRiftPulseLight" in opening
    assert "UpdateRiftRevealPresentation" in opening
    assert 'SetShaderParameter("portal_intensity", intensity)' in opening
    assert "new_game_opening_cinematic_loads_original_hero_and_world_with_an_animated_rift_reveal_stage" in runner
    assert "portalMaterial?.Shader?.ResourcePath" in runner
    assert "float energy = 0.22 + spiral * 0.46" in portal_shader

def test_broadleaf_canopies_use_layered_leaf_cards_and_tapered_branches_instead_of_sphere_blobs():
    canopy = read("godot/Scripts/World/RegionalCanopyStreamer.cs")
    runner = read("godot/Scripts/Tests/TestRunner.cs")

    assert "BuildBroadleafCanopyMesh()" in canopy
    assert "EOTR_Instanced_Broadleaf_LeafCluster" in canopy
    assert "AddCanopyTriangle" in canopy
    assert "TopRadius = .035f" in canopy
    assert "BottomRadius = .105f" in canopy
    assert "_broadleafMesh = new SphereMesh" not in canopy
    assert "ValidateLayeredBroadleafCanopyMesh()" in canopy
    assert "ValidateLayeredBroadleafCanopyMesh()" in runner

def test_hero_forms_gain_articulated_layered_armour_from_the_original_imported_mobile_pbr_materials():
    detail = read("godot/Scripts/Actors/HeroVisualDetailLayer.cs")
    driver = read("godot/Scripts/Actors/HeroAnimationDriver.cs")
    shader = read("godot/shaders/eotr_character_pbr_mobile.gdshader")
    runner = read("godot/Scripts/Tests/TestRunner.cs")

    assert "Node3D originalModel" in detail
    assert "FindImportedCharacterMaterial(originalModel, \"Armour\")" in detail
    assert "CreateLayeredArmourMaterial(importedArmour, identity, form)" in detail
    assert "imported.Duplicate()" in detail
    assert "detail_normal_strength" not in detail
    assert "eotr_aaa_armor_layer" in detail
    assert "eotr_aaa_armor_piece_count" in detail
    assert "eotr_aaa_armor_form" in detail
    for piece in ("Chest", "Hips", "Shoulder_L", "Shoulder_R",
                  "Forearm_L", "Forearm_R", "Thigh_L", "Thigh_R",
                  "Greave_L", "Greave_R", "Crest"):
        assert f'"{piece}"' in detail
    assert "AddDiamondGem(surface" in detail
    assert "private static void AddDiamondGem(" in detail
    assert "SurfaceTool" in detail
    assert "vertex_tint_strength" in shader
    assert "vertex_emission_strength" in shader
    assert "COLOR.rgb" in shader and "COLOR.a" in shader
    assert "VisualArmorPieceCount" in driver
    assert "everyFormHasItsOwnLayeredPbrArmour" in runner
    assert "hasLayeredPbrArmour" in runner
    assert "hero_armor_detail" in runner


def test_hero_armor_detail_meshes_follow_the_original_skeleton_for_combat_and_cinematics():
    detail = read("godot/Scripts/Actors/HeroVisualDetailLayer.cs")
    driver = read("godot/Scripts/Actors/HeroAnimationDriver.cs")
    cinematic = read("godot/Scripts/Actors/TransformationCinematicDirector.cs")
    opening = read("godot/Scripts/UI/OpeningCinematic.cs")
    dialogue = read("godot/Scripts/World/NpcDialogueController.cs")

    assert 'CreateAttachment(skeleton, "Chest"' in detail
    assert 'CreateAttachment(skeleton, "Hips"' in detail
    assert '("LeftLowerArm", "Forearm_L", -1)' in detail
    assert '("RightLowerArm", "Forearm_R", 1)' in detail
    assert '("LeftLowerLeg", "Greave_L", -1)' in detail
    assert '("RightLowerLeg", "Greave_R", 1)' in detail
    assert "boundSkeleton, originalModel.Name.ToString(), originalModel" in driver
    assert "HeroAnimationDriver" in cinematic
    assert "HeroAnimationDriver" in opening
    # Dialogue keeps the original player actor in the scene; the same skeleton-bound
    # visual layer remains present while the separate original NPC portrait is shown.
    assert "HasOriginalActorVisual" in dialogue

    def test_campaign_ending_audio_has_three_original_route_scores_and_cues(self):
        audio = read("godot/Scripts/Systems/AudioManager.cs")
        runner = read("godot/Scripts/Tests/TestRunner.cs")
        for cue in ("ending_restoration", "ending_balance", "ending_containment"):
            self.assertIn(f'HasCue("{cue}")', runner)
            self.assertIn(f'IsSupportedCue("{cue}")', runner)
            self.assertIn(f'_cueSamples["{cue}"]', audio)
        self.assertIn("EndingTempo = [76, 82, 88]", audio)
        self.assertIn("ScoreState.Ending => EndingTempo[GetEndingRouteIndex(_endingRoute)]", audio)

