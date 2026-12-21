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

    def test_godot_acceptance_checks_only_the_active_form_cinematic_pair(self):
        importer=(ROOT/"godot/addons/eotr_art_pipeline/EotrScenePostImportPlugin.cs").read_text()
        builder=(ROOT/"godot/addons/eotr_art_pipeline/EotrArtPipelinePlugin.cs").read_text()
        runner=(ROOT/"godot/Scripts/Tests/TestRunner.cs").read_text()
        self.assertIn('requiredClipList.Add($"Transform_{form}_Entry")',importer)
        self.assertIn('requiredClipList.Add($"Transform_{form}_Reveal")',importer)
        self.assertIn(' $"Transform_{form}_Entry"',builder)
        self.assertIn(' $"Transform_{form}_Reveal"',builder)
        self.assertIn(' $"Transform_{form}_Entry"',runner)
        self.assertIn(' $"Transform_{form}_Reveal"',runner)
        self.assertNotIn("RequiredFormCinematicClips",importer)

    def test_every_hero_file_authors_all_eight_form_specific_transformation_clips(self):
        source=(ROOT/"Tools/Blender/generate_weapon_movesets.py").read_text()
        importer=(ROOT/"godot/addons/eotr_art_pipeline/EotrScenePostImportPlugin.cs").read_text()
        builder=(ROOT/"godot/addons/eotr_art_pipeline/EotrArtPipelinePlugin.cs").read_text()
        director=(ROOT/"godot/Scripts/Actors/TransformationCinematicDirector.cs").read_text()
        runner=(ROOT/"godot/Scripts/Tests/TestRunner.cs").read_text()
        self.assertIn('"form_cinematic_clip_count":8',source)
        self.assertIn('for cinematic_form,(entry_clip,reveal_clip) in FORM_CINEMATIC_CLIPS.items()',source)
        self.assertIn('requiredClipList.Add($"Transform_{form}_Entry")',importer)
        self.assertIn('requiredClipList.Add($"Transform_{form}_Reveal")',importer)
        self.assertIn(' $"Transform_{form}_Entry"',builder)
        self.assertIn(' $"Transform_{form}_Reveal"',builder)
        self.assertIn(' $"Transform_{form}_Entry"',runner)
        self.assertIn(' $"Transform_{form}_Reveal"',runner)
        self.assertIn("formCinematics=",runner)
        self.assertIn("requiredFormCinematics",runner)
        for form in ("RiftAwakening","WildheartAscension","AstralAscendant","RiftSovereign"):
            self.assertIn(f"Transform_{form}_Entry",source)
            self.assertIn(f"Transform_{form}_Reveal",source)
            self.assertIn(f"Transform_{form}_Entry",director)
            self.assertIn(f"Transform_{form}_Reveal",director)

    def test_godot_runtime_validates_real_imported_weapon_moveset_fbx_assets(self):
        runner=(ROOT/"godot/Scripts/Tests/TestRunner.cs").read_text()
        self.assertIn("TestHeroWeaponMovesetAssetImport",runner)
        self.assertIn("res://art/characters_combat/EOTR_Hero_",runner)
        self.assertIn("clip.GetTrackCount() == 0",runner)
        self.assertIn("weaponClips={required.Length - missing.Length - empty.Length}/24",runner)
        for form in ("RiftAwakening","WildheartAscension","AstralAscendant","RiftSovereign"):
            self.assertIn(form,runner)

    def test_blender_hero_contract_checks_real_armature_skinning(self):
        source=(ROOT/"Tools/Blender/generate_weapon_movesets.py").read_text()
        self.assertIn('modifier.type=="ARMATURE"',source)
        self.assertIn("modifier.object==rig",source)
        self.assertNotIn('mesh.parent_type!="ARMATURE"',source)

    def test_runtime_uses_separate_two_bone_ik_rigs_for_feet_and_weapon_support(self):
        hand=(ROOT/"godot/Scripts/Actors/HeroProceduralIkController.cs").read_text()
        foot=(ROOT/"godot/Scripts/Actors/HeroFootIkController.cs").read_text()
        driver=(ROOT/"godot/Scripts/Actors/HeroAnimationDriver.cs").read_text()
        player=(ROOT/"godot/Scripts/Actors/PlayerCharacter.cs").read_text()

        # Weapon support is solved only on the off-hand arm chain.
        for contract in ("TwoBoneIK3D", "SetRootBoneName", "SetMiddleBoneName",
                         "SetEndBoneName", "SetTargetNode", "SupportHandTwoBoneIK",
                         "UpdateOffHandTarget", "HasRequiredSupportBones",
                         "ShouldUseSupportHandIk"):
            self.assertIn(contract, hand)
        self.assertNotIn("IntersectRay", hand)
        self.assertNotIn("LeftUpperLeg", hand)
        self.assertIn("_ikController.Bind(originalModel, GetParent() as CharacterBody3D)",driver)
        self.assertIn("_ikController?.SetWeaponStyle(weaponStyle)",driver)
        self.assertIn("_ikController?.SetActionLocked(true)",driver)

        # Ground placement uses two distinct raycasted leg chains with smoothed targets.
        for contract in ("PhysicsRayQueryParameters3D.Create", "IntersectRay",
                         "HasRequiredLegBones", "ResolveGroundTarget",
                         "PositionSharpness", "InfluenceOnGround", "LeftUpperLeg",
                         "LeftLowerLeg", "LeftFoot", "RightUpperLeg",
                         "RightLowerLeg", "RightFoot"):
            self.assertIn(contract, foot)
        self.assertIn("_footIk = new HeroFootIkController",player)
        self.assertIn("_footIk?.BindModel(model, this)",player)
        self.assertIn("_footIk?.Unbind()",player)
        self.assertIn("public int ActiveModifierCount",foot)
        self.assertIn("grounded ? InfluenceOnGround : 0f",foot)
        self.assertIn("normal.Dot(up) < .42f",foot)
        self.assertIn("query.Exclude = excluded",foot)

    def test_ci_generates_checks_and_copies_additive_movesets(self):
        workflow=(ROOT/".github/workflows/blender-region-expansion.yml").read_text()
        self.assertIn("generate_weapon_movesets.py",workflow)
        self.assertIn("EOTR_WeaponMoveset_Manifest.json",workflow)
        self.assertIn("godot/art/characters_combat",workflow)
        self.assertIn("EOTR_WeaponMoveset_Source.blend",workflow)
        self.assertIn("EOTR_WEAPON_MOVESETS_OK",workflow)
        self.assertIn(".github/workflows/blender-region-expansion.yml",workflow)

if __name__=="__main__": unittest.main()
