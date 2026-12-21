import unittest
from pathlib import Path

ROOT = Path(__file__).resolve().parents[1]


class TransformationPresentationTests(unittest.TestCase):
    def test_each_form_definition_can_reference_its_own_vfx_and_audio(self):
        source = (ROOT / "Assets/EchoesOfTheRift/Runtime/Transformations/TransformationDefinition.cs").read_text(encoding="utf-8")
        self.assertIn("ParticleSystem transitionEffectPrefab", source)
        self.assertIn("AudioClip activationAudio", source)
        self.assertIn("AudioClip deactivationAudio", source)
        self.assertIn("TransitionEffectPrefab => transitionEffectPrefab", source)
        self.assertIn("ActivationAudio => activationAudio", source)
        self.assertIn("DeactivationAudio => deactivationAudio", source)

    def test_activation_and_deactivation_call_the_presentation_hook(self):
        source = (ROOT / "Assets/EchoesOfTheRift/Runtime/Transformations/TransformationController.cs").read_text(encoding="utf-8")
        self.assertIn("PlayFormPresentation(definition, true)", source)
        self.assertIn("PlayFormPresentation(endedForm, false)", source)

    def test_animator_triggers_are_optional_and_type_checked(self):
        source = (ROOT / "Assets/EchoesOfTheRift/Runtime/Transformations/TransformationController.cs").read_text(encoding="utf-8")
        self.assertIn("SetAnimatorTriggerIfPresent", source)
        self.assertIn("parameter.type != AnimatorControllerParameterType.Trigger", source)
        self.assertIn("targetAnimator.ResetTrigger(triggerName)", source)
        self.assertIn("targetAnimator.SetTrigger(triggerName)", source)

    def test_particle_effect_inherits_the_forms_aura_color(self):
        source = (ROOT / "Assets/EchoesOfTheRift/Runtime/Transformations/TransformationController.cs").read_text(encoding="utf-8")
        self.assertIn("definition.TransitionEffectPrefab", source)
        self.assertIn("main.startColor = definition.AuraColor", source)

    def test_activation_audio_works_with_or_without_audio_source_component(self):
        source = (ROOT / "Assets/EchoesOfTheRift/Runtime/Transformations/TransformationController.cs").read_text(encoding="utf-8")
        self.assertIn("presentationAudioSource.PlayOneShot(clip)", source)
        self.assertIn("AudioSource.PlayClipAtPoint(clip, transform.position, 0.85f)", source)

    def test_camera_pulse_uses_unscaled_time_and_restores_original_fov(self):
        source = (ROOT / "Assets/EchoesOfTheRift/Runtime/Transformations/TransformationController.cs").read_text(encoding="utf-8")
        self.assertIn("targetCamera.fieldOfView = Mathf.Clamp(", source)
        self.assertIn("Mathf.Sin(normalized * Mathf.PI)", source)
        self.assertIn("Time.unscaledDeltaTime", source)
        self.assertIn("cameraBeforePulse = targetCamera.fieldOfView", source)
        self.assertIn("cameraDuringPulse.fieldOfView = cameraBeforePulse", source)
        self.assertIn("RestorePresentationCamera()", source)

    def test_camera_shake_is_optional_and_coroutine_is_stopped_on_disable(self):
        source = (ROOT / "Assets/EchoesOfTheRift/Runtime/Transformations/TransformationController.cs").read_text(encoding="utf-8")
        self.assertIn("cameraRig.AddCameraShake(activationCameraShake, 0.28f)", source)
        self.assertIn("if (presentationRoutine != null) StopCoroutine(presentationRoutine)", source)
        self.assertIn("RestorePresentationCamera()", source)

    def test_unlock_persistence_uses_enum_identity_not_catalogue_order(self):
        source = (ROOT / "Assets/EchoesOfTheRift/Runtime/Transformations/TransformationController.cs").read_text(encoding="utf-8")
        capture = source.split("public void Capture(GameSaveData data)", 1)[1].split(
            "public void Restore(GameSaveData data)", 1
        )[0]
        restore = source.split("public void Restore(GameSaveData data)", 1)[1].split(
            "public bool UnlockForm(TransformationForm form)", 1
        )[0]
        unlock = source.split("public bool UnlockForm(TransformationForm form)", 1)[1].split(
            "private void EnsureUnlockedFormStorage()", 1
        )[0]
        self.assertIn("TryGetFormIndex(definition.Form, out int formIndex)", capture)
        self.assertIn("unlockedForms[formIndex]", capture)
        self.assertNotIn("unlockedForms[index]", capture)
        self.assertIn("TryGetFormIndex(definition.Form, out int formIndex)", restore)
        self.assertIn("unlockedForms[formIndex] = true", restore)
        self.assertIn("TryGetFormIndex(form, out int formIndex)", unlock)
        self.assertIn("unlockedForms[formIndex] = true", unlock)
        self.assertIn("private const int TransformationFormCount = 4", source)
        self.assertIn("index < TransformationFormCount", source)
        self.assertIn("unlockedForms[0] = true", source)

    def test_direct_transformation_activation_cannot_bypass_unlock_state(self):
        source = (ROOT / "Assets/EchoesOfTheRift/Runtime/Transformations/TransformationController.cs").read_text(encoding="utf-8")
        public_activate = source.split("public bool Activate(TransformationForm form)", 1)[1].split(
            "private bool Activate(TransformationDefinition definition)", 1
        )[0]
        internal_activate = source.split("private bool Activate(TransformationDefinition definition)", 1)[1].split(
            "private IEnumerator ExpireAfterDuration", 1
        )[0]
        self.assertIn("TryGetFormIndex(form, out int formIndex)", public_activate)
        self.assertIn("!unlockedForms[formIndex]", public_activate)
        self.assertIn("TryGetFormIndex(definition.Form, out int formIndex)", internal_activate)
        self.assertIn("!unlockedForms[formIndex]", internal_activate)

    def test_form_unlock_event_is_emitted_only_for_a_newly_unlocked_definition(self):
        source = (ROOT / "Assets/EchoesOfTheRift/Runtime/Transformations/TransformationController.cs").read_text(encoding="utf-8")
        unlock = source.split("public bool UnlockForm(TransformationForm form)", 1)[1].split(
            "private void EnsureUnlockedFormStorage()", 1
        )[0]
        self.assertIn("bool wasUnlocked = unlockedForms[formIndex]", unlock)
        self.assertIn("if (!wasUnlocked)", unlock)
        self.assertIn("FormUnlocked?.Invoke(forms[index])", unlock)
        self.assertIn("public event System.Action<TransformationDefinition> FormUnlocked", source)

    def test_form_unlock_event_is_emitted_only_for_a_newly_unlocked_definition(self):
        source = (ROOT / "Assets/EchoesOfTheRift/Runtime/Transformations/TransformationController.cs").read_text(encoding="utf-8")
        unlock = source.split("public bool UnlockForm(TransformationForm form)", 1)[1].split(
            "private void EnsureUnlockedFormStorage()", 1
        )[0]
        self.assertIn("bool wasUnlocked = unlockedForms[formIndex]", unlock)
        self.assertIn("if (!wasUnlocked)", unlock)
        self.assertIn("FormUnlocked?.Invoke(forms[index])", unlock)
        self.assertIn("public event System.Action<TransformationDefinition> FormUnlocked", source)

        editmode = (ROOT / "Assets/EchoesOfTheRift/Tests/EditMode/TransformationUnlockSaveTests.cs").read_text(encoding="utf-8")
        self.assertIn("UnlockForm_EmitsOneMilestoneNotificationAndRestoreEmitsNone", editmode)

    def test_transformation_unlock_regressions_are_authored_in_unity_edit_mode(self):
        source = (ROOT / "Assets/EchoesOfTheRift/Tests/EditMode/TransformationUnlockSaveTests.cs").read_text(encoding="utf-8")
        for contract in (
            "RestoreAndCapture_UseFormIdentityNotCatalogueArrayOrder",
            "RestoreCaptureAndUnlock_InvalidEnumValuesAreIgnoredSafely",
            "Restore_AlwaysKeepsTheIntroductoryFormUnlocked",
            "CollectionAssert.AreEquivalent",
            "CollectionAssert.AreEqual",
        ):
            self.assertIn(contract, source)

    def test_transformation_definition_sanitizes_non_finite_runtime_data(self):
        definition = (ROOT / "Assets/EchoesOfTheRift/Runtime/Transformations/TransformationDefinition.cs").read_text(encoding="utf-8")
        for contract in (
            "ClampFinite(duration, 25f, 1f, 600f)",
            "ClampFinite(cost, 35f, 0f, 1000f)",
            "ClampFinite(damage, 1f, 1f, 10f)",
            "ClampFinite(movement, 1f, 1f, 5f)",
            "ClampFinite(defense, 1f, 0f, 1f)",
            "SanitizeAuraColor(aura)",
            "private void OnValidate()",
            "float.IsNaN(value) || float.IsInfinity(value)",
        ):
            self.assertIn(contract, definition)

        play = (ROOT / "Assets/EchoesOfTheRift/Tests/EditMode/TransformationUnlockSaveTests.cs").read_text(encoding="utf-8")
        self.assertIn("TransformationDefinition_ClampsNonFiniteStatsAndAuraChannels", play)
        self.assertIn("float.PositiveInfinity", play)
        self.assertIn("float.NaN", play)

    def test_regional_boss_milestones_unlock_their_configured_transformation(self):
        controller = (ROOT / "Assets/EchoesOfTheRift/Runtime/Transformations/TransformationController.cs").read_text(encoding="utf-8")
        definition = (ROOT / "Assets/EchoesOfTheRift/Runtime/Transformations/TransformationDefinition.cs").read_text(encoding="utf-8")
        boss_progression = (ROOT / "Assets/EchoesOfTheRift/Runtime/Bosses/BossProgression.cs").read_text(encoding="utf-8")
        bootstrap = (ROOT / "Assets/EchoesOfTheRift/Editor/GameDataBootstrapper.cs").read_text(encoding="utf-8")

        self.assertIn("public string UnlockBossId => unlockBossId ?? string.Empty", definition)
        self.assertIn("public void SetUnlockBossId(string bossId)", definition)
        self.assertIn("subscribedBossProgression.BossDefeated += HandleBossDefeated", controller)
        self.assertIn("definition.UnlockBossId != bossId", controller)
        self.assertIn("bossProgression.IsBossDefeated(definition.UnlockBossId)", controller)
        self.assertIn("ResolveBossUnlocks();", controller)
        self.assertIn("public bool IsFormUnlocked(TransformationForm form)", controller)
        self.assertIn("BossDefeated?.Invoke(bossId)", boss_progression)
        self.assertLess(boss_progression.index("BossDefeated?.Invoke(bossId)"),
                        boss_progression.index("saveController.SaveNow(out string error)"))

        for boss_id in ("boss.verdant_guardian", "boss.frost_warden", "boss.mire_oracle"):
            self.assertIn('unlockBossId: "' + boss_id + '"', bootstrap)

        editmode = (ROOT / "Assets/EchoesOfTheRift/Tests/EditMode/TransformationUnlockSaveTests.cs").read_text(encoding="utf-8")
        self.assertIn("BossVictory_UnlocksOnlyTheTransformationConfiguredForThatMilestone", editmode)
        self.assertIn("Restore_ReconcilesBossMilestonesWithTransformationUnlocks", editmode)

    def test_existing_transformation_cost_and_stat_contract_remains(self):
        source = (ROOT / "Assets/EchoesOfTheRift/Runtime/Transformations/TransformationController.cs").read_text(encoding="utf-8")
        self.assertIn("energy.TrySpend(definition.EnergyCost)", source)
        self.assertIn("health.SetTransformationDamageMultiplier(definition.DamageTakenMultiplier)", source)
        self.assertIn("ExpireAfterDuration(definition.DurationSeconds)", source)
        self.assertIn("public float MovementMultiplier => currentForm != null ? currentForm.MovementMultiplier : 1f", source)
        self.assertIn("public float DamageMultiplier => currentForm != null ? currentForm.DamageMultiplier : 1f", source)


    def test_godot_transformations_use_four_distinct_original_audio_motifs(self):
        audio = (ROOT / "godot/Scripts/Systems/AudioManager.cs").read_text(encoding="utf-8")
        player = (ROOT / "godot/Scripts/Actors/PlayerCharacter.cs").read_text(encoding="utf-8")
        runner = (ROOT / "godot/Scripts/Tests/TestRunner.cs").read_text(encoding="utf-8")
        for cue in (
            "transform_rift_awakening",
            "transform_wildheart",
            "transform_astral",
            "transform_sovereign",
        ):
            self.assertIn(f'"{cue}"', audio)
            self.assertIn(f'_cueSamples["{cue}"] = CreateSweep', audio)
        self.assertIn("GetTransformationCueId(string formId)", audio)
        self.assertIn("BeginTransformationCinematic(target, 6f)", player)
        self.assertIn("AvailableCueCount == 19", runner)


    def test_godot_has_four_distinct_bilingual_transformation_subtitle_sequences(self):
        catalog = (ROOT / "godot/Scripts/Core/TransformationDialogueCatalog.cs").read_text(encoding="utf-8")
        director = (ROOT / "godot/Scripts/Actors/TransformationCinematicDirector.cs").read_text(encoding="utf-8")
        self.assertIn("TransformationSubtitleLine", catalog)
        for form in ("rift_awakening", "wildheart_ascension", "astral_ascendant", "rift_sovereign"):
            self.assertIn(f'["{form}"]', catalog)
        self.assertIn("Validate(out string reason)", catalog)
        self.assertIn("BuildSubtitlePresentation", director)
        self.assertIn("PlaySubtitleSequence", director)
        self.assertIn("OnSubtitleLanguageChanged", director)
        self.assertIn("ClearSubtitleOverlay", director)

    def test_each_transformation_has_a_dedicated_reveal_cue(self):
        audio = (ROOT / "godot/Scripts/Systems/AudioManager.cs").read_text(encoding="utf-8")
        player = (ROOT / "godot/Scripts/Actors/PlayerCharacter.cs").read_text(encoding="utf-8")
        runner = (ROOT / "godot/Scripts/Tests/TestRunner.cs").read_text(encoding="utf-8")
        for cue in (
            "transform_reveal_rift_awakening",
            "transform_reveal_wildheart",
            "transform_reveal_astral",
            "transform_reveal_sovereign",
        ):
            self.assertIn(f'"{cue}"', audio)
            self.assertIn(f'_cueSamples["{cue}"] = CreateSweep', audio)
        self.assertIn("PlayTransformationRevealCue(target)", player)
        self.assertIn("AvailableCueCount == 23", runner)


if __name__ == "__main__":
    unittest.main()
