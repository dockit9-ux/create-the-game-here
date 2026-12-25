import unittest
from pathlib import Path

ROOT = Path(__file__).resolve().parents[1]


def read(path: str) -> str:
    return (ROOT / path).read_text(encoding="utf-8")


class GodotWeaponAnimationMappingTests(unittest.TestCase):
    @classmethod
    def setUpClass(cls):
        cls.generator = read("godot/art/source/generate_eotr_assets.py")
        cls.driver = read("godot/Scripts/Actors/HeroAnimationDriver.cs")
        cls.player = read("godot/Scripts/Actors/PlayerCharacter.cs")
        cls.combat = read("godot/Scripts/Systems/CombatController.cs")
        cls.projectile = read("godot/Scripts/Actors/EnergyProjectile.cs")
        cls.impact = read("godot/Scripts/Systems/CombatImpactFeedback.cs")
        cls.runner = read("godot/Scripts/Tests/TestRunner.cs")
        cls.equipment = read("godot/Scripts/Systems/EquipmentService.cs")
        cls.importer = read("godot/addons/eotr_art_pipeline/EotrScenePostImportPlugin.cs")
        cls.opening = read("godot/Scripts/UI/OpeningCinematic.cs")

    def test_blender_authors_distinct_light_and_heavy_clips_for_all_six_weapon_categories(self):
        required = (
            "Attack_Sword_Light_1", "Attack_Sword_Light_2", "Attack_Sword_Light_3",
            "Attack_Sword_Heavy",
            "Attack_Dual_Light_1", "Attack_Dual_Light_2", "Attack_Dual_Light_3",
            "Attack_Dual_Heavy",
            "Attack_Greatsword_Light", "Attack_Greatsword_Heavy",
            "Attack_Spear_Light", "Attack_Spear_Heavy",
            "Attack_Bow_Light", "Attack_Bow_Heavy",
            "Attack_Energy_Light", "Attack_Energy_Heavy",
        )
        for clip in required:
            self.assertIn('add_action(rig, "' + clip + '"', self.generator)
        self.assertIn("for form_name, object_name, base_color, aura_color, metal_color, style in FORM_SPECS",
                      self.generator)

    def test_animation_driver_resolves_every_weapon_category_and_sword_combo_step(self):
        mappings = (
            '"single_sword" => heavy ? "Attack_Sword_Heavy" : $"Attack_Sword_Light_{step}"',
            '"dual_blades" => heavy ? "Attack_Dual_Heavy" : $"Attack_Dual_Light_{step}"',
            '"greatsword" => heavy ? "Attack_Greatsword_Heavy" : "Attack_Greatsword_Light"',
            '"spear" => heavy ? "Attack_Spear_Heavy" : "Attack_Spear_Light"',
            '"bow" => heavy ? "Attack_Bow_Heavy" : "Attack_Bow_Light"',
            '"energy_weapon" => heavy ? "Attack_Energy_Heavy" : "Attack_Energy_Light"',
        )
        self.assertIn("ResolveWeaponAttackClip(", self.driver)
        self.assertIn("PlayWeaponAttack(", self.driver)
        for mapping in mappings:
            self.assertIn(mapping, self.driver)
        self.assertIn("Mathf.Clamp(comboStep, 1, 3)", self.driver)

    def test_combat_controller_uses_equipped_weapon_style_and_combo_step_without_changing_damage_windows(self):
        self.assertIn("visualStrikeWindow = (heavy ? weapon.HeavyActive : weapon.LightActive)", self.combat)
        self.assertIn("_owner.PlayCombatAction(", self.combat)
        self.assertIn("weapon.Style, heavy, _comboStep, (float)_phaseTimer, visualStrikeWindow", self.combat)
        self.assertIn("ScanAttackTargets()", self.combat)
        self.assertIn("_phase = AttackPhase.Windup", self.combat)
        self.assertIn("_phase = AttackPhase.Active", self.combat)
        self.assertIn("_phase = AttackPhase.Recovery", self.combat)
        self.assertIn("_attackDamage = baseDamage * comboMultiplier * chargeMultiplier * contextMultiplier *",
                      self.combat)

    def test_player_routes_weapon_actions_to_the_preserved_animation_tree(self):
        self.assertIn("_animationDriver.PlayWeaponAttack(", self.player)
        self.assertIn("weaponStyle, heavy, comboStep, windupSeconds, activeSeconds", self.player)
        self.assertIn("public void PlayCombatAction(bool heavy)", self.player)
        self.assertIn("public bool PlayAction(params string[] preferredClipNames)", self.driver)
        self.assertIn("SetUpperBodyBlend(1f)", self.driver)

    def test_runtime_acceptance_loads_all_weapon_clips_and_reaches_a_real_weapon_state(self):
        self.assertIn("requiredWeaponClips", self.runner)
        self.assertIn("weaponResolversMatch", self.runner)
        self.assertIn("clips.Length >= 44", self.runner)
        self.assertIn("Cinematic_Transform_RiftAwakening", self.runner)
        self.assertIn("Cinematic_Transform_WildheartAscension", self.runner)
        self.assertIn("Cinematic_Transform_AstralAscendant", self.runner)
        self.assertIn("Cinematic_Transform_RiftSovereign", self.runner)
        self.assertIn("formTransformationsUseFullBodyLayer", self.runner)
        self.assertIn('"Cinematic_RiftAwakening"', self.runner)
        self.assertIn('"spear", heavy: false, comboStep: 2', self.runner)
        self.assertIn("windupSeconds: .20f, activeSeconds: .18f", self.runner)
        self.assertIn("CreateTimer(.21)", self.runner)
        self.assertIn("CreateTimer(.15)", self.runner)
        self.assertIn('CurrentAnimationState == "Attack_Spear_Light"', self.runner)
        self.assertIn("weaponAnimationStarts && weaponStateReached", self.runner)


    def test_opening_cinematic_uses_the_shared_hero_driver_and_authored_full_body_awakening(self):
        self.assertIn('add_action(rig, "Cinematic_RiftAwakening"', self.generator)
        self.assertIn('"Cinematic_RiftAwakening"', self.driver)
        self.assertIn("HeroAnimationDriver", self.opening)
        self.assertIn("BindOriginalHero(hero)", self.opening)
        self.assertIn('PlayAction("Cinematic_RiftAwakening")', self.opening)
        self.assertNotIn("private AnimationPlayer", self.opening)
        self.assertNotIn("PlayPreferredHeroClip", self.opening)

    def test_blender_exports_six_independent_skinned_weapon_meshes_on_the_original_humanoid_rig(self):
        styles = (
            "single_sword", "dual_blades", "greatsword",
            "spear", "bow", "energy_weapon",
        )
        self.assertIn("weapon_meshes = []", self.generator)
        self.assertIn("weapon_specs = []", self.generator)
        for style in styles:
            self.assertIn('"_WeaponVisual_' + style + '"', self.generator)
            self.assertIn('"eotr_weapon_style"] = "' + style + '"', self.generator)
            self.assertIn('"style": "' + style + '"', self.generator)
        self.assertIn('"weapon_visuals": weapon_specs', self.generator)
        self.assertIn("export_fbx(filepath, [rig, mesh] + weapon_meshes +", self.generator)

    def test_equipment_service_swaps_exactly_one_original_weapon_mesh_and_restores_on_form_change(self):
        self.assertIn("CacheWeaponVisuals(originalModel)", self.driver)
        self.assertIn("ApplyWeaponVisual(string weaponStyle)", self.driver)
        self.assertIn("VisibleWeaponVisualCount == 1", self.driver)
        self.assertIn("HasCompleteWeaponVisualSet", self.driver)
        for style in (
            '"single_sword"', '"dual_blades"', '"greatsword"',
            '"spear"', '"bow"', '"energy_weapon"',
        ):
            self.assertIn(style, self.driver)
        self.assertIn("EquipmentService.Instance.EquipmentChanged += OnEquippedWeaponChanged", self.player)
        self.assertIn("EquipmentService.Instance.EquipmentChanged -= OnEquippedWeaponChanged", self.player)
        self.assertIn("ApplyEquippedWeaponVisual()", self.player)
        self.assertIn("GameCatalog.GetWeapon(GameState.Instance.EquippedWeapon)", self.player)
        self.assertIn("EquipmentChanged?.Invoke()", self.equipment)

    def test_runtime_import_rejects_missing_weapon_meshes_and_swaps_every_style_in_acceptance(self):
        self.assertIn('"single_sword", "dual_blades", "greatsword", "spear", "bow", "energy_weapon"',
                      self.importer)
        self.assertIn("missingWeaponStyles", self.importer)
        self.assertIn("eotr_missing_weapon_styles", self.importer)
        self.assertIn("unskinnedWeaponStyles", self.importer)
        self.assertIn("eotr_unskinned_weapon_styles", self.importer)
        self.assertIn("mesh.Skin is not null", self.importer)
        self.assertIn("everyWeaponVisualIsSkinned", self.runner)
        self.assertIn("mesh.Mesh is not null &&", self.runner)
        self.assertIn("mesh.Skin is not null && mesh.Skin.GetBindCount() > 0", self.runner)
        self.assertIn("GetSkinBoundBoneNames", self.runner)
        self.assertIn("skin.GetBindCount()", self.runner)
        self.assertIn("skin.GetBindBone(bindIndex)", self.runner)
        self.assertIn("WeaponMeshBindsToHands", self.runner)
        for hand in ('"RightHand"', '"LeftHand"'):
            self.assertIn(hand, self.runner)
        self.assertIn("weaponSkinBoneBindingsMatch", self.runner)
        self.assertIn("hasCompleteWeaponVisualSet", self.runner)
        self.assertIn("everyWeaponVisualCanBeEquipped", self.runner)
        self.assertIn("defaultWeaponVisualRestored", self.runner)
        self.assertIn('ApplyWeaponVisual(style)', self.runner)
        self.assertIn("VisibleWeaponVisualCount == 1", self.runner)

    def test_weapon_trails_are_synchronized_to_the_real_combat_windup_and_active_window(self):
        self.assertIn("ScheduleWeaponTrails(weaponStyle, heavy, windupSeconds, activeSeconds)", self.driver)
        self.assertIn("_weaponTrailStartDelayRemaining", self.driver)
        self.assertIn("_weaponTrailPending", self.driver)
        self.assertIn("_weaponTrailEmitRemaining = _weaponTrailActiveDuration", self.driver)
        self.assertIn("visualStrikeWindow = (heavy ? weapon.HeavyActive : weapon.LightActive)", self.combat)
        self.assertIn("_phaseTimer, visualStrikeWindow", self.combat)
        self.assertIn("float windupSeconds = .12f, float activeSeconds = .18f", self.player)
        self.assertIn("weaponTrailWaitsForWindup", self.runner)
        self.assertIn("weaponTrailsStopAfterActiveWindow", self.runner)

    def test_weapon_trails_follow_weapon_specific_tip_offsets_and_taper_the_ribbon(self):
        self.assertIn("ResolveWeaponTrailLocalOffset", self.driver)
        self.assertIn('"greatsword" => new Vector3(0f, left ? .66f : .86f, 0f)', self.driver)
        self.assertIn('"spear" => new Vector3(0f, 1.28f, 0f)', self.driver)
        self.assertIn('"dual_blades" => new Vector3(0f, .43f, 0f)', self.driver)
        self.assertIn('"bow"', self.driver)
        self.assertIn('trail.Set("width_curve", widthCurve)', self.driver)
        self.assertIn("MinSectionLength = .075f", self.driver)
        self.assertIn("style == \"spear\" ? .052f : .075f", self.driver)
        self.assertIn("dualBladeTrailsUseBothHands", self.runner)
        self.assertIn("spearTrailUsesRightHandOnly", self.runner)

    def test_weapon_impacts_use_short_android_budgeted_flash_ring_and_gpu_sparks(self):
        self.assertIn("public static class CombatImpactFeedback", self.impact)
        self.assertIn("GpuParticles3D", self.impact)
        self.assertIn("SparkCount = critical ? 12 : 8", self.impact)
        self.assertIn("Amount = resources.SparkCount", self.impact)
        self.assertIn("Lifetime = .24", self.impact)
        self.assertIn("Explosiveness = .98f", self.impact)
        self.assertIn("TorusMesh", self.impact)
        self.assertIn("EffectLifetimeSeconds = .28f", self.impact)
        self.assertIn("Color weaponColor = critical", self.impact)
        self.assertIn("new Color(1f, .72f, .20f, 1f)", self.impact)
        self.assertIn("HeroPresentationProfiles.ResolveWeaponTrailColor(identity.FormId, weaponStyle)", self.impact)
        self.assertIn("weaponColor.Lerp(identity.PrimaryAccent, .28f)", self.impact)
        self.assertIn("string.IsNullOrWhiteSpace(formId)", self.impact)
        self.assertIn("CombatImpactFeedback.Spawn(", self.combat)
        self.assertIn("CurrentWeapon.Style, _attackIsCritical", self.combat)

    def test_impact_mesh_material_and_particle_resources_are_cached_per_weapon_style(self):
        self.assertIn("Dictionary<string, ImpactResources> ResourceCache", self.impact)
        self.assertIn("ResourceCache.TryGetValue(key, out ImpactResources? cached)", self.impact)
        self.assertIn("ResourceCache.Add(key, resources)", self.impact)
        self.assertIn("ImpactResources resources = GetResources(weaponStyle, critical, formId)", self.impact)
        self.assertIn("ResolveCacheKey(weaponStyle, critical, formId)", self.impact)
        self.assertIn('return formKey + "|" + (critical ? "critical" : "normal") + "|" + styleKey;', self.impact)
        self.assertIn("MaterialOverride = resources.FlashMaterial", self.impact)
        self.assertIn("MaterialOverride = resources.RingMaterial", self.impact)
        self.assertIn("DrawPass1 = resources.SparkMesh", self.impact)
        self.assertIn("CachedStyleResourceSetCount", self.impact)
        self.assertIn('new NodePath("transparency")', self.impact)

    def test_bow_and_ability_projectiles_preserve_style_specific_impact_feedback(self):
        self.assertIn('impactStyle = "energy_weapon"', self.projectile)
        self.assertIn("_impactStyle = string.IsNullOrWhiteSpace(impactStyle)", self.projectile)
        self.assertIn("CombatImpactFeedback.Spawn(", self.projectile)
        self.assertIn("impactStyle: CurrentWeapon.Style", self.combat)
        self.assertIn("EnergyProjectile.Spawn(", self.combat)

if __name__ == "__main__":
    unittest.main()
