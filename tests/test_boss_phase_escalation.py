import unittest
from pathlib import Path


ROOT = Path(__file__).resolve().parents[1]


def read(path: str) -> str:
    return (ROOT / path).read_text(encoding="utf-8")


class BossPhaseEscalationTests(unittest.TestCase):
    @classmethod
    def setUpClass(cls):
        cls.boss = read("godot/Scripts/Actors/BossCharacter.cs")
        cls.tuning = read("godot/Scripts/Actors/BossTuning.cs")
        cls.presentation = read("godot/Scripts/Actors/BossPhaseTransitionDirector.cs")
        cls.runner = read("godot/Scripts/Tests/TestRunner.cs")

    def test_phase_transition_runs_on_health_threshold_and_preserves_boss_signal(self):
        self.assertIn("BossTuning.ResolvePhaseIndex(", self.boss)
        self.assertIn("BossPhaseTransitionDirector.Spawn(", self.boss)
        self.assertIn("EmitSignal(SignalName.BossPhaseChanged, _phaseIndex)", self.boss)
        self.assertIn("MoveSpeed *= BossTuning.PhaseMovementMultiplier", self.boss)
        self.assertIn("ClearTelegraph();", self.boss)
        self.assertIn('phase == 2 ? "Boss_RiftProjectile" : "Boss_Shockwave"', self.boss)
        self.assertIn('AudioManager.Instance.PlaySpatialCue(\n                "boss_telegraph"', self.boss)
        self.assertIn("Target.TriggerCombatCameraImpact", self.boss)

    def test_later_phases_weight_area_denial_and_rift_patterns_more_heavily(self):
        self.assertIn("AttackPatternWeight(_phaseIndex, candidate.Style)", self.boss)
        self.assertIn("float totalWeight = eligible.Sum", self.boss)
        self.assertIn("candidate.AttackId != _lastAttackId", self.boss)
        self.assertIn("if (alternatives.Count > 0)", self.boss)
        self.assertIn("(2, BossAttackStyle.RiftProjectile) => 1.52f", self.tuning)
        self.assertIn("(1, BossAttackStyle.GroundShockwave) => 1.3f", self.tuning)

    def test_later_phases_shorten_telegraph_and_recovery_but_keep_a_minimum_escape_window(self):
        self.assertIn("TelegraphMultiplier(_phaseIndex)", self.boss)
        self.assertIn("Math.Max(\n            .48f", self.boss)
        self.assertIn("RecoveryMultiplier(_phaseIndex)", self.boss)
        self.assertIn("2 => .86f", self.tuning)
        self.assertIn("2 => .84f", self.tuning)
        self.assertIn("ResolvePhaseIndex(", self.tuning)
        self.assertIn("safeHealth <= safeFinal ? 2", self.tuning)

    def test_boss_phase_vfx_is_distinct_and_bounded_for_mobile_renderer(self):
        self.assertIn("TorusMesh", self.presentation)
        self.assertIn("CylinderMesh", self.presentation)
        self.assertIn("GpuParticles3D", self.presentation)
        self.assertIn("Amount = ResolveParticleCount(phaseNumber)", self.presentation)
        self.assertIn("2 => 24", self.presentation)
        self.assertIn("3 => 36", self.presentation)
        self.assertIn("ShadowEnabled = false", self.presentation)
        self.assertIn("PhaseTwoLifetimeSeconds = 1.02", self.presentation)
        self.assertIn("PhaseThreeLifetimeSeconds = 1.22", self.presentation)
        self.assertIn("timeline.TweenCallback(Callable.From(root.QueueFree))", self.presentation)
        self.assertIn("TestBossPhaseTransitionFeedback()", self.runner)

    def test_phase_transition_has_runtime_acceptance_for_both_phases_and_resource_cleanup(self):
        self.assertIn("boss_phase_two_creates_double_energy_rings_column", self.runner)
        self.assertIn("boss_final_phase_uses_distinct_rift_palette", self.runner)
        self.assertIn("boss_phase_transition_vfx_nodes_are_released", self.runner)
        self.assertIn("transitionsCleaned", self.runner)

    def test_headless_test_runner_finishes_async_cleanup_without_forced_native_wrapper_gc(self):
        workflow = read(".github/workflows/godot-source-validation.yml")
        self.assertIn("--import --quit-after 600", workflow)
        self.assertIn("res://scenes/test_runner.tscn --quit-after 1200", workflow)
        self.assertIn("tree.Quit(_failed == 0 ? 0 : 1)", self.runner)
        self.assertIn("FinishTestRunnerAfterCleanup", self.runner)
        cleanup = self.runner[
            self.runner.index("private async void FinishTestRunnerAfterCleanup"):
            self.runner.index("private async Task<bool> TestWorkerThreadSaveRoundTrip")
        ]
        self.assertGreaterEqual(cleanup.count("SceneTree.SignalName.ProcessFrame"), 3)
        self.assertIn("SceneTree.SignalName.PhysicsFrame", cleanup)
        self.assertNotIn("global::System.GC.Collect()", cleanup)
        self.assertNotIn("global::System.GC.WaitForPendingFinalizers()", cleanup)


if __name__ == "__main__":
    unittest.main()
