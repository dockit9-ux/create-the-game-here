import unittest
from pathlib import Path

ROOT = Path(__file__).resolve().parents[1]


class ChargedAndContextualCombatTests(unittest.TestCase):
    def test_mobile_heavy_button_distinguishes_release_from_cancellation(self):
        source = (ROOT / "Assets/EchoesOfTheRift/Runtime/Input/MobileTouchInput.cs").read_text(encoding="utf-8")
        self.assertIn("private bool heavyReleased", source)
        self.assertIn("private bool heavyCancelled", source)
        self.assertIn("ConsumeHeavyReleased()", source)
        self.assertIn("ConsumeHeavyCancelled()", source)
        self.assertIn("phase == UnityEngine.InputSystem.TouchPhase.Ended);", source)
        self.assertIn("if (completedNormally) heavyReleased = true", source)
        self.assertIn("else heavyCancelled = true", source)

    def test_focus_pause_disable_and_ui_block_cancel_mobile_charge(self):
        source = (ROOT / "Assets/EchoesOfTheRift/Runtime/Input/MobileTouchInput.cs").read_text(encoding="utf-8")
        self.assertIn("if (heavyFinger != NoFinger) heavyCancelled = true", source)
        self.assertIn("OnApplicationFocus(bool hasFocus)", source)
        self.assertIn("OnApplicationPause(bool paused)", source)
        self.assertIn("SetInputBlocked(bool blocked)", source)
        self.assertIn("OnDisable() => ResetAll()", source)

    def test_keyboard_and_touch_heavy_attacks_start_and_finish_by_release(self):
        source = (ROOT / "Assets/EchoesOfTheRift/Runtime/Player/PlayerCombatController.cs").read_text(encoding="utf-8")
        self.assertIn("heavyAction.WasPressedThisFrame()", source)
        self.assertIn("heavyAction.WasReleasedThisFrame()", source)
        self.assertIn("mobileInput.ConsumeHeavyPressed()", source)
        self.assertIn("mobileInput.ConsumeHeavyReleased()", source)
        self.assertIn("if (heavyPressed && !IsHeavyCharging)", source)
        self.assertIn("if (!heavyCancelled && heavyReleased && IsHeavyCharging)", source)

    def test_charge_damage_is_bounded_and_charged_heavy_costs_additional_stamina(self):
        source = (ROOT / "Assets/EchoesOfTheRift/Runtime/Player/PlayerCombatController.cs").read_text(encoding="utf-8")
        self.assertIn("float boundedCharge = heavy ? Mathf.Clamp01(chargeProgress) : 0f", source)
        self.assertIn("FinishHeavyCharge()", source)
        self.assertIn("maximumHeavyChargeDamageMultiplier", source)
        self.assertIn("chargedHeavyAdditionalStaminaCost", source)
        self.assertIn("heavyAttackStaminaCost + additionalStamina", source)
        self.assertIn("Mathf.Lerp(1f, Mathf.Max(1f, maximumHeavyChargeDamageMultiplier), boundedCharge)", source)

    def test_charge_value_survives_attack_buffering_and_scales_bow_and_melee_damage(self):
        source = (ROOT / "Assets/EchoesOfTheRift/Runtime/Player/PlayerCombatController.cs").read_text(encoding="utf-8")
        self.assertIn("BufferAttack(true, heavyChargeProgress)", source)
        self.assertIn("bufferedHeavyChargeProgress", source)
        self.assertIn("TryAttack(heavy, chargeProgress)", source)
        self.assertIn("damage *= Mathf.Max(0f, damageScale)", source)
        self.assertIn("LaunchBowProjectile(origin.position + Vector3.up * heightOffset", source)
        self.assertIn("ApplyAttackDamage(heavy, step, damageScale, 0f, reachMultiplier, heightOffset)", source)

    def test_sprint_and_airborne_attacks_change_damage_and_hit_geometry(self):
        combat = (ROOT / "Assets/EchoesOfTheRift/Runtime/Player/PlayerCombatController.cs").read_text(encoding="utf-8")
        motor = (ROOT / "Assets/EchoesOfTheRift/Runtime/Player/ThirdPersonPlayerMotor.cs").read_text(encoding="utf-8")
        self.assertIn("public bool IsSprinting { get; private set; }", motor)
        self.assertIn("IsSprinting = sprinting && moving", motor)
        self.assertIn("bool sprintAttack = motor != null && motor.IsSprinting", combat)
        self.assertIn("bool aerialAttack = motor != null && !motor.IsGrounded", combat)
        self.assertIn("sprintAttackDamageMultiplier", combat)
        self.assertIn("airborneAttackDamageMultiplier", combat)
        self.assertIn("sprintAttackReachMultiplier", combat)
        self.assertIn("aerialAttackHeightOffset", combat)
        self.assertIn('SetIntegerAnimationParameter("AttackContext", attackContext)', combat)
        self.assertIn('SetFloatAnimationParameter("AttackCharge", chargeProgress)', combat)
        self.assertIn("(Time.time - heavyChargeStartedAt - minimum) / (maximum - minimum)", combat)

    def test_cancelled_charge_never_fires_and_dodge_cancels_a_hold(self):
        source = (ROOT / "Assets/EchoesOfTheRift/Runtime/Player/PlayerCombatController.cs").read_text(encoding="utf-8")
        cancel_start = source.index("if (heavyCancelled)")
        light_cancel = source.index("else if (lightPressed && IsHeavyCharging)", cancel_start)
        self.assertIn("ClearBufferedAttacks();", source[cancel_start:light_cancel])
        self.assertIn("if (IsHeavyCharging) CancelHeavyCharge();", source)
        dodge_start = source.index("if (dodgePressed)")
        heavy_request = source.index("heavyAttackRequested = false", dodge_start)
        self.assertIn("ClearBufferedAttacks();", source[dodge_start:heavy_request])
        self.assertIn("Time.timeScale <= 0f", source)
        self.assertIn("ClearBufferedAttacks();", source)
        self.assertIn('SetFloatAnimationParameter("AttackCharge", 0f)', source)

    def test_hud_shows_charge_progress_and_touch_button_hints_hold(self):
        hud = (ROOT / "Assets/EchoesOfTheRift/Runtime/UI/BasicGameplayHUD.cs").read_text(encoding="utf-8")
        touch = (ROOT / "Assets/EchoesOfTheRift/Runtime/UI/MobileTouchControlsOverlay.cs").read_text(encoding="utf-8")
        self.assertIn("playerCombat.HeavyChargeProgress", hud)
        self.assertIn("Heavy Attack Charge", hud)
        self.assertIn('DrawAction("اشحن", "HOLD"', touch)


if __name__ == "__main__":
    unittest.main()
