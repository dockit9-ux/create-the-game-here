import unittest

ROOT = __import__("pathlib").Path(__file__).resolve().parents[1]


def read(relative_path: str) -> str:
    return (ROOT / relative_path).read_text(encoding="utf-8")


class ProgressionSettingsMigrationTests(unittest.TestCase):
    def test_save_schema_preserves_camera_inversion_aim_assist_and_hud_opacity(self):
        state = read("godot/Scripts/Core/GameState.cs")
        save = read("godot/Scripts/Systems/SaveService.cs")
        self.assertIn("public const int CurrentSchemaVersion = 3", save)
        for field in ("InvertCameraY", "AimAssistEnabled", "HudOpacity"):
            self.assertIn(field, state)
            self.assertIn(field, save)
        self.assertIn("payload.SchemaVersion < 3", save)
        self.assertIn("Math.Clamp(s.HudOpacity, .25f, 1f)", state)

    def test_unity_player_progression_contract_is_represented_by_godot_state_and_progression_service(self):
        unity = read("Assets/EchoesOfTheRift/Runtime/Progression/PlayerProgression.cs")
        godot = read("godot/Scripts/Systems/ProgressionService.cs")
        state = read("godot/Scripts/Core/GameState.cs")
        catalog = read("godot/Scripts/Core/GameCatalog.cs")
        runner = read("godot/Scripts/Tests/TestRunner.cs")

        for api in (
            "ExperienceForNextLevel", "AddExperience", "TryUpgradeAttribute",
            "IsSkillUnlocked", "TryUnlockSkill", "Capture", "Restore",
            "DamageMultiplier", "MovementMultiplier",
        ):
            self.assertIn(api, unity)

        for api in (
            "ExperienceForNextLevel", "AddExperience", "UpgradeAttribute",
            "GetSkillUnlockState", "UnlockSkill", "Capture", "Restore",
        ):
            self.assertIn(api, godot)

        self.assertIn("100L + Math.Max(0, current - 1) * 50L", godot)
        self.assertIn("while (state.Level < 99", godot)
        self.assertIn("SkillUnlockState.RequiresLevel", godot)
        self.assertIn("SkillUnlockState.RequiresPrerequisite", godot)
        self.assertIn("SkillUnlockState.RequiresSkillPoints", godot)
        self.assertIn("public float ProgressionDamageMultiplier", state)
        self.assertIn(
            "GameState.Instance.ProgressionDamageMultiplier",
            read("godot/Scripts/Systems/CombatController.cs"),
        )
        self.assertIn("1f + Strength * .02f", state)
        self.assertIn("1f + Agility * .015f", state)
        self.assertIn("RecalculateResourceMaximums", godot)
        self.assertIn("Experience", state)
        for attribute in ("Vitality", "Strength", "Agility", "Spirit"):
            self.assertIn(attribute, state)

        self.assertIn("six_skill_trees", runner)
        self.assertIn("thirty_skills_across_six_full_trees", runner)
        self.assertIn("all_skill_nodes_have_valid_level_cost_and_prerequisite_links", runner)
        self.assertIn("thirty_skill_tree_nodes_apply_live_combat_defence_energy_and_mobility_effects", runner)
        self.assertIn("TestFullSkillTreeModifiers", runner)
        self.assertIn("class ProgressionSnapshot", godot)

        for skill_field in (
            "Id", "NameAr", "NameEn", "Category", "RequiredLevel",
            "SkillPointCost", "PrerequisiteSkillId", "DamageMultiplier",
            "MovementMultiplier", "MaximumHealthBonus", "MaximumEnergyBonus",
            "DescriptionAr", "DescriptionEn",
        ):
            self.assertIn(skill_field, catalog)

    def test_unity_player_progression_and_skill_definitions_preserve_xp_attributes_and_live_modifiers(self):
        unity_progression = read("Assets/EchoesOfTheRift/Runtime/Progression/PlayerProgression.cs")
        unity_skill = read("Assets/EchoesOfTheRift/Runtime/Progression/SkillDefinition.cs")
        progression = read("godot/Scripts/Systems/ProgressionService.cs")
        state = read("godot/Scripts/Core/GameState.cs")
        catalog = read("godot/Scripts/Core/GameCatalog.cs")
        combat = read("godot/Scripts/Systems/CombatController.cs")
        player = read("godot/Scripts/Actors/PlayerCharacter.cs")
        runner = read("godot/Scripts/Tests/TestRunner.cs")

        for api in (
            "ExperienceForNextLevel", "AddExperience", "TryUpgradeAttribute",
            "TryUnlockSkill", "DamageMultiplier", "MovementMultiplier",
            "ApplyResourceBonuses", "Capture", "Restore",
        ):
            self.assertIn(api, unity_progression)

        for field in (
            "SkillId", "DisplayNameArabic", "DisplayName", "DisplayDescription",
            "Category", "RequiredLevel", "SkillPointCost", "PrerequisiteSkillId",
            "DamageMultiplier", "MovementMultiplier", "MaximumHealthBonus",
            "MaximumEnergyBonus", "Configure",
        ):
            self.assertIn(field, unity_skill)

        for api in (
            "ExperienceForNextLevel", "AddExperience", "UpgradeAttribute",
            "GetSkillUnlockState", "UnlockSkill", "ProgressionSnapshot",
            "Capture", "Restore", "RestoreLegacy",
        ):
            self.assertIn(api, progression)

        self.assertIn("100L + Math.Max(0, current - 1) * 50L", progression)
        self.assertIn("while (state.Level < 99", progression)
        self.assertIn("SkillUnlockState.RequiresLevel", progression)
        self.assertIn("SkillUnlockState.RequiresPrerequisite", progression)
        self.assertIn("SkillUnlockState.RequiresSkillPoints", progression)
        self.assertIn("ProgressionDamageMultiplier", state)
        self.assertIn("ProgressionMovementMultiplier", state)
        self.assertIn("1f + Strength * .02f", state)
        self.assertIn("1f + Agility * .015f", state)
        self.assertIn("private float SkillProduct", state)
        for attribute in ("Vitality", "Strength", "Agility", "Spirit"):
            self.assertIn(attribute, state)
        for api in ("DamageMultiplier", "MovementMultiplier", "MaximumHealthBonus",
                    "MaximumEnergyBonus", "SkillPointCost", "PrerequisiteSkillId"):
            self.assertIn(api, catalog)

        self.assertIn("GameState.Instance.ProgressionDamageMultiplier", combat)
        self.assertIn("GameState.Instance.ProgressionMovementMultiplier", player)
        self.assertIn("all_skill_nodes_have_valid_level_cost_and_prerequisite_links", runner)
        self.assertIn("thirty_skill_tree_nodes_apply_live_combat_defence_energy_and_mobility_effects", runner)
        self.assertIn("TestFullSkillTreeModifiers", runner)

    def test_unity_audio_channel_and_settings_controller_use_godot_saved_audio_buses_and_mobile_profiles(self):
        unity_channel = read("Assets/EchoesOfTheRift/Runtime/Settings/AudioChannelSource.cs")
        unity_settings = read("Assets/EchoesOfTheRift/Runtime/Settings/GameSettingsController.cs")
        audio = read("godot/Scripts/Systems/AudioManager.cs")
        state = read("godot/Scripts/Core/GameState.cs")
        profile = read("godot/Scripts/Systems/MobilePerformanceProfile.cs")
        save = read("godot/Scripts/Systems/SaveService.cs")
        menu = read("godot/Scripts/UI/MainMenuController.cs")
        hud = read("godot/Scripts/UI/GameplayHud.cs")

        self.assertIn("AudioLevelsChanged", unity_channel)
        self.assertIn("SetAuthoredVolume", unity_channel)
        self.assertIn("VolumeFor", unity_channel)
        self.assertIn("Capture(GameSaveData data)", unity_settings)
        self.assertIn("Restore(GameSaveData data)", unity_settings)
        self.assertIn("SetQualityPreset", unity_settings)
        self.assertIn("SetTargetFrameRate", unity_settings)
        self.assertIn("SetCameraSensitivity", unity_settings)
        self.assertIn("SetControlScale", unity_settings)
        self.assertIn("SetLeftHandedLayout", unity_settings)
        self.assertIn("SetVibration", unity_settings)
        self.assertIn("SetReducedCameraShake", unity_settings)
        self.assertIn("SetMusicVolume", unity_settings)
        self.assertIn("SetEffectsVolume", unity_settings)
        self.assertIn("SetAmbienceVolume", unity_settings)

        for setting in (
            "MasterVolume", "MusicVolume", "DialogueVolume", "EffectsVolume",
            "AmbienceVolume", "TargetFrameRate", "CameraSensitivity",
            "ControlScale", "LeftHandedLayout", "VibrationEnabled",
            "ReducedCameraShake", "RenderScale", "TextureMipmapLimit",
            "ShadowsEnabled", "ShadowQuality", "ShadowDistance", "LodDetailScale",
        ):
            self.assertIn(setting, state + save)

        self.assertIn("ApplySavedVolumes", audio)
        self.assertIn('SetBusVolume("Master"', audio)
        self.assertIn('SetBusVolume("Music"', audio)
        self.assertIn('SetBusVolume("SFX"', audio)
        self.assertIn('SetBusVolume("Ambience"', audio)
        self.assertIn('SetBusVolume("Dialogue"', audio)
        self.assertIn("AudioServer.SetBusVolumeLinear", audio)
        self.assertIn("public void SetVolume(string bus, float value)", audio)

        unity_channel_source = read("Assets/EchoesOfTheRift/Runtime/Settings/AudioChannelSource.cs")
        channel_port = read("godot/Scripts/Systems/AudioChannelSource.cs")
        self.assertIn("Configure(AudioChannelKind audioChannel, AudioSource source)", unity_channel_source)
        self.assertIn("SetAuthoredVolume(float volume)", unity_channel_source)
        self.assertIn("ApplyVolume()", unity_channel_source)
        self.assertIn("public void Configure(AudioChannelKind channel, Node? player", channel_port)
        self.assertIn("public void SetAuthoredVolume(float volume)", channel_port)
        self.assertIn("Mathf.LinearToDb(safeVolume)", channel_port)
        self.assertIn('"Music"', channel_port)
        self.assertIn('"SFX"', channel_port)
        self.assertIn('"Ambience"', channel_port)
        self.assertIn('"Dialogue"', channel_port)
        self.assertIn('"Master"', audio)
        self.assertIn("SettingsChanged += OnSettingsChanged", channel_port)
        self.assertIn("SettingsChanged -= OnSettingsChanged", channel_port)

        for preset in ('"low"', '"medium"', '"high"', '"ultra"'):
            self.assertIn(preset, profile)
        self.assertIn("ConfigurePreset", profile)
        self.assertIn("NotifySettingsChanged", state)
        self.assertIn("OpenSettings", menu)
        self.assertIn("OpenPauseSettings", hud)
        self.assertIn("ApplyInGameSettings", hud)
        self.assertIn("ApplySavedVolumes", save)

        # Unity URP soft particles are intentionally superseded: Godot Mobile has
        # no matching soft-particle quality switch and no UI control may expose a stub.
        self.assertNotIn("SetSoftParticles", hud)
        self.assertNotIn("SoftParticles", profile)


if __name__ == "__main__":
    unittest.main()
