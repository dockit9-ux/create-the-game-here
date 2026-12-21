import ast
import unittest
from pathlib import Path

ROOT=Path(__file__).resolve().parents[1]

class WeaponAnimationPipelineTests(unittest.TestCase):
    def test_runtime_selects_weapon_and_combo_specific_clips(self):
        driver=(ROOT/"godot/Scripts/Actors/HeroAnimationDriver.cs").read_text()
        player=(ROOT/"godot/Scripts/Actors/PlayerCharacter.cs").read_text()
        combat=(ROOT/"godot/Scripts/Systems/CombatController.cs").read_text()
        self.assertIn("BuildWeaponAttackClipName",driver)
        self.assertIn('["energy_weapon"] = "EnergyWeapon"',driver)
        self.assertIn("_animationDriver.PlayWeaponAttack(weaponStyle, heavy, comboStep)",player)
        self.assertIn("_owner.PlayCombatAction(weapon.Style, heavy, _comboStep)",combat)

    def test_godot_art_import_rejects_missing_weapon_clips(self):
        importer=(ROOT/"godot/addons/eotr_art_pipeline/EotrScenePostImportPlugin.cs").read_text()
        builder=(ROOT/"godot/addons/eotr_art_pipeline/EotrArtPipelinePlugin.cs").read_text()
        self.assertIn("RequiredWeaponClips",importer)
        self.assertIn("CombatHeroPrefix",importer)
        self.assertIn("hero_moveset:",importer)
        self.assertIn("CombatHeroFolder",builder)
        self.assertIn("ResolveHeroSourcePath",builder)
        self.assertIn("weaponMovesetClips",builder)
        self.assertIn("Weapon_{token}_Heavy",builder)

    def test_blender_generator_is_syntax_valid_and_preserves_source(self):
        source=(ROOT/"Tools/Blender/generate_weapon_movesets.py").read_text()
        ast.parse(source)
        for style in ("SingleSword","DualBlades","Greatsword","Spear","Bow","EnergyWeapon"):
            self.assertIn(style,source)
        self.assertIn("master_hash",source)
        self.assertIn("EOTR_WeaponMoveset_Source.blend",source)
        self.assertIn("len(clips)!=51",source.replace(" ",""))
        self.assertIn("expected_cinematic",source)
        self.assertIn("FORM_CINEMATIC_CLIPS",source)
        self.assertIn("for cinematic_form,(entry_clip,reveal_clip) in FORM_CINEMATIC_CLIPS.items()",source)
        self.assertIn("transformation_keyframes",source)

    def test_every_hero_import_requires_all_eight_transformation_cinematic_clips(self):
        importer=(ROOT/"godot/addons/eotr_art_pipeline/EotrScenePostImportPlugin.cs").read_text()
        builder=(ROOT/"godot/addons/eotr_art_pipeline/EotrArtPipelinePlugin.cs").read_text()
        runner=(ROOT/"godot/Scripts/Tests/TestRunner.cs").read_text()
        self.assertIn("RequiredFormCinematicClips",importer)
        self.assertIn("requiredClipList.AddRange(RequiredFormCinematicClips)",importer)
        self.assertIn("string[] formCinematicClips",builder)
        self.assertIn("string[] cinematicForms",runner)
        self.assertIn("formCinematics=",runner)
        self.assertIn("emptyFormCinematics.Length}/8",runner)
        self.assertIn('["RiftAwakening", "WildheartAscension", "AstralAscendant", "RiftSovereign"]',runner)
        self.assertIn('$"Transform_{cinematicForm}_Entry"',runner)
        self.assertIn('$"Transform_{cinematicForm}_Reveal"',runner)
        for form in ("RiftAwakening","WildheartAscension","AstralAscendant","RiftSovereign"):
            self.assertIn(f'"Transform_{form}_Entry"',importer)
            self.assertIn(f'"Transform_{form}_Reveal"',importer)
            self.assertIn(f'"Transform_{form}_Entry"',builder)
            self.assertIn(f'"Transform_{form}_Reveal"',builder)


    def test_every_hero_file_authors_all_eight_form_specific_transformation_clips(self):
        source=(ROOT/"Tools/Blender/generate_weapon_movesets.py").read_text()
        importer=(ROOT/"godot/addons/eotr_art_pipeline/EotrScenePostImportPlugin.cs").read_text()
        builder=(ROOT/"godot/addons/eotr_art_pipeline/EotrArtPipelinePlugin.cs").read_text()
        director=(ROOT/"godot/Scripts/Actors/TransformationCinematicDirector.cs").read_text()
        runner=(ROOT/"godot/Scripts/Tests/TestRunner.cs").read_text()
        self.assertIn('"form_cinematic_clip_count":8',source)
        self.assertIn('for cinematic_form,(entry_clip,reveal_clip) in FORM_CINEMATIC_CLIPS.items()',source)
        # Each hero export carries all four Entry/Reveal pairs, because any form
        # may be the source or destination of a transformation at runtime.
        self.assertIn("RequiredFormCinematicClips",importer)
        self.assertIn("requiredClipList.AddRange(RequiredFormCinematicClips)",importer)
        for form in ("RiftAwakening","WildheartAscension","AstralAscendant","RiftSovereign"):
            self.assertIn(f'"Transform_{form}_Entry"',importer)
            self.assertIn(f'"Transform_{form}_Reveal"',importer)
            self.assertIn(f"Transform_{form}_Entry",source)
            self.assertIn(f"Transform_{form}_Reveal",source)
            self.assertIn(f"Transform_{form}_Entry",director)
            self.assertIn(f"Transform_{form}_Reveal",director)
            self.assertIn(f"Transform_{form}_Entry",director)
            self.assertIn(f"Transform_{form}_Reveal",director)
            self.assertIn(f"Transform_{form}_Entry",source)
            self.assertIn(f"Transform_{form}_Reveal",source)
        # The runtime acceptance loop intentionally derives all eight names
        # from one four-form list; it must verify both tracks and nonzero clips
        # in every imported hero FBX without duplicating the names inline.
        self.assertIn('cinematicForms =',runner)
        self.assertIn('"RiftAwakening", "WildheartAscension", "AstralAscendant", "RiftSovereign"',runner)
        self.assertIn('"Transform_{cinematicForm}_Entry"',runner)
        self.assertIn('"Transform_{cinematicForm}_Reveal"',runner)
        self.assertIn('emptyFormCinematics',runner)
        self.assertIn('formCinematics=',runner)
        self.assertIn('requiredFormCinematics',runner)

    def test_godot_runtime_validates_real_imported_weapon_moveset_fbx_assets(self):
        runner=(ROOT/"godot/Scripts/Tests/TestRunner.cs").read_text()
        self.assertIn("TestHeroWeaponMovesetAssetImport",runner)
        self.assertIn("res://art/characters_combat/EOTR_Hero_",runner)
        self.assertIn("clip.GetTrackCount() == 0",runner)
        self.assertIn("weaponClips={required.Length - missing.Length - empty.Length}/24",runner)
        for form in ("RiftAwakening","WildheartAscension","AstralAscendant","RiftSovereign"):
            self.assertIn(form,runner)

    def test_all_six_weapon_styles_dispatch_distinct_original_audio_cues(self):
        audio=(ROOT/"godot/Scripts/Systems/AudioManager.cs").read_text()
        combat=(ROOT/"godot/Scripts/Systems/CombatController.cs").read_text()
        for cue in (
            "dual_blades_light", "dual_blades_heavy",
            "greatsword_light", "greatsword_heavy",
            "spear_thrust", "spear_heavy",
            "bow_release", "bow_heavy",
            "energy_weapon_light", "energy_weapon_heavy",
        ):
            self.assertIn(f'["{cue}"]',audio)
        for style in ("single_sword","dual_blades","greatsword","spear","bow","energy_weapon"):
            self.assertIn(f'("{style}", false)',audio)
            self.assertIn(f'("{style}", true)',audio)
        self.assertIn("AudioManager.Instance.PlayWeaponAttack(",combat)
        self.assertIn("weapon.Style, heavy, _comboStep",combat)

    def test_blender_hero_contract_checks_real_armature_skinning(self):
        source=(ROOT/"Tools/Blender/generate_weapon_movesets.py").read_text()
        self.assertIn('modifier.type=="ARMATURE"',source)
        self.assertIn("modifier.object==rig",source)
        self.assertNotIn('mesh.parent_type!="ARMATURE"',source)

    def test_runtime_uses_one_unified_two_bone_ik_rig_for_feet_and_weapon_support(self):
        controller=(ROOT/"godot/Scripts/Actors/HeroProceduralIkController.cs").read_text()
        driver=(ROOT/"godot/Scripts/Actors/HeroAnimationDriver.cs").read_text()
        player=(ROOT/"godot/Scripts/Actors/PlayerCharacter.cs").read_text()
        runner=(ROOT/"godot/Scripts/Tests/TestRunner.cs").read_text()
        for token in ("TwoBoneIK3D","SetRootBoneName","SetMiddleBoneName",
                      "SetEndBoneName","SetTargetNode","IntersectRay"):
            self.assertIn(token,controller)
        self.assertTrue(any(name in controller for name in (
            "MinimumGroundNormalDot", "MinimumWalkableNormalDot")))
        self.assertIn("normal.Dot(Vector3.Up)",controller)
        self.assertTrue(any(name in controller for name in (
            "MaximumStepHeight", "MaximumFootHeightCorrection")))
        self.assertIn("LeftFootTwoBoneIK",controller)
        self.assertIn("RightFootTwoBoneIK",controller)
        self.assertIn("SupportHandTwoBoneIK",controller)
        self.assertIn("HasRequiredHumanoidBones",controller)
        self.assertIn('new NodePath("../HeroProceduralIKTargets/" + target.Name)',controller)
        self.assertNotIn("GetPathTo(",controller)
        self.assertIn('_skeleton.AddChild(_targetRoot)',controller)
        self.assertIn("UpdateFootPlacement",controller)
        self.assertIn("HasProceduralFootIk",driver)
        self.assertIn("footIK={footIkBound}",runner)
        self.assertIn("supportHandIK={supportHandIkBound}",runner)
        self.assertIn("threeIkModifiersBound",runner)
        self.assertIn("BindOriginalHero(modelRoot)",runner)
        self.assertIn("_ikController.Bind(originalModel, GetParent() as CharacterBody3D)",driver)
        self.assertIn("_ikController?.SetWeaponStyle(weaponStyle)",driver)
        self.assertIn("_ikController?.UpdateFootPlacement(grounded, deltaSeconds)",driver)
        self.assertIn("HasRequiredHumanoidBones",runner)
        self.assertIn("UpdateLocomotion(IsOnFloor(), 0f, Velocity.Y, delta)",player)
        self.assertNotIn("HeroFootIkController",player)
        self.assertNotIn("_footIk",player)

    def test_ci_generates_checks_and_copies_additive_movesets(self):
        workflow=(ROOT/".github/workflows/blender-region-expansion.yml").read_text()
        self.assertIn("generate_weapon_movesets.py",workflow)
        self.assertIn("EOTR_WeaponMoveset_Manifest.json",workflow)
        self.assertIn("godot/art/characters_combat",workflow)
        self.assertIn("EOTR_WeaponMoveset_Source.blend",workflow)
        self.assertIn("EOTR_WEAPON_MOVESETS_OK",workflow)
        self.assertIn(".github/workflows/blender-region-expansion.yml",workflow)

if __name__=="__main__": unittest.main()
