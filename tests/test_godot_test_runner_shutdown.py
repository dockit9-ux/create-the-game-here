from pathlib import Path
import unittest

ROOT = Path(__file__).resolve().parents[1]


class GodotTestRunnerShutdownTests(unittest.TestCase):
    def test_shutdown_waits_for_native_frames_without_forcing_managed_gc(self):
        runner = (ROOT / "godot/Scripts/Tests/TestRunner.cs").read_text(encoding="utf-8")
        cleanup = runner[
            runner.index("private async void FinishTestRunnerAfterCleanup"):
            runner.index("private async Task<bool> TestWorkerThreadSaveRoundTrip")
        ]
        self.assertIn("QueueFreeTestFixture(fixture);", cleanup)
        self.assertIn("PrepareActorVisualsForFixtureTeardown(tree.Root)", cleanup)
        self.assertIn("private static int QueueFreeTestFixture(Node root)", runner)
        self.assertIn("private static int FreeTestFixture(Node root)", runner)
        self.assertIn("SceneTree.SignalName.PhysicsFrame", cleanup)
        self.assertGreaterEqual(cleanup.count("SceneTree.SignalName.ProcessFrame"), 3)
        self.assertNotIn("GC.Collect()", cleanup)
        self.assertNotIn("GC.WaitForPendingFinalizers()", cleanup)
        self.assertIn("tree.Quit(_failed == 0 ? 0 : 1)", cleanup)


if __name__ == "__main__":
    unittest.main()
