import json
import sys
import unittest
from pathlib import Path

ROOT = Path(__file__).resolve().parents[1]
sys.path.insert(0, str(ROOT / "godot" / "tools"))

from validate_release_gate import REQUIRED_GATES, evaluate_document


class EngineCompileReleaseLockTests(unittest.TestCase):
    def setUp(self):
        self.workflow = (ROOT / ".github/workflows/godot-source-validation.yml").read_text(encoding="utf-8")

    def step_block(self, name):
        marker = f"- name: {name}"
        start = self.workflow.find(marker)
        self.assertGreaterEqual(start, 0, f"Workflow step is missing: {name}")
        end = self.workflow.find("\n      - name:", start + len(marker))
        return self.workflow[start:] if end < 0 else self.workflow[start:start + end]

    def test_canonical_release_gate_runs_before_engine_toolchain_setup(self):
        gate = self.step_block("Evaluate Android release acceptance separately from no-export source validation")
        dotnet = self.step_block("Set up .NET 10 with NuGet cache")
        godot = self.step_block("Cache immutable Godot 4.8 Mono editor")
        self.assertIn("from validate_release_gate import REQUIRED_GATES, evaluate_document", gate)
        self.assertLess(
            self.workflow.index("Evaluate Android release acceptance separately from no-export source validation"),
            self.workflow.index("Set up .NET 10 with NuGet cache"),
        )
        self.assertNotIn("if: steps.release-gate.outputs.ready == 'true'", dotnet)
        self.assertNotIn("if: steps.release-gate.outputs.ready == 'true'", godot)
        self.assertIn("no-export", self.workflow.lower())

    def test_compile_import_and_gameplay_tests_run_without_export(self):
        protected_steps = (
            "Restore and compile Godot C# solution (no export)",
            "Import Godot resources (no export)",
            "Run Godot C# gameplay and save smoke tests (no APK)",
        )
        for name in protected_steps:
            with self.subTest(step=name):
                block = self.step_block(name)
                self.assertNotIn("if: steps.release-gate.outputs.ready == 'true'", block)

        self.assertIn("Assert this validation job never packaged Android binaries", self.workflow)
        self.assertIn("test ! -e godot/Builds/Android/EchoesOfTheRift-debug.apk", self.workflow)

    def test_current_manifest_keeps_android_export_locked(self):
        manifest = json.loads(
            (ROOT / "Documentation/GODOT_RELEASE_ACCEPTANCE.json").read_text(encoding="utf-8")
        )
        blockers = evaluate_document(manifest)
        self.assertFalse(manifest.get("release_ready"))
        self.assertEqual(len(manifest["gates"]), len(REQUIRED_GATES))
        self.assertTrue(blockers)
        self.assertIn("release_ready must be explicitly true", blockers)

    def test_source_audits_and_python_regression_tests_run_before_engine_compile(self):
        self.assertLess(
            self.workflow.index("Audit all 86 Unity runtime, 9 editor tools and 7 EditMode/PlayMode test sources against Godot"),
            self.workflow.index("Restore and compile Godot C# solution"),
        )
        self.assertLess(
            self.workflow.index("Run repository and release-gate regression tests"),
            self.workflow.index("Restore and compile Godot C# solution"),
        )

    def test_engine_compile_and_import_always_run_while_android_export_stays_gated(self):
        protected_steps = (
            "Set up .NET 10 with NuGet cache",
            "Cache immutable Godot 4.8 Mono editor",
            "Download pinned Godot Mono editor on cache miss",
            "Verify cached Godot checksum and register editor",
            "Restore and compile Godot C# solution (no export)",
            "Import Godot resources (no export)",
            "Run Godot C# gameplay and save smoke tests (no APK)",
        )
        for name in protected_steps:
            with self.subTest(step=name):
                self.assertNotIn("if: steps.release-gate.outputs.ready == 'true'", self.step_block(name))

    def test_headless_test_runner_owns_clean_exit_without_competing_quit_after_timer(self):
        block = self.step_block("Run Godot C# gameplay and save smoke tests (no APK)")
        runner = (ROOT / "godot/Scripts/Tests/TestRunner.cs").read_text(encoding="utf-8")
        self.assertIn("tree.Quit(_failed == 0 ? 0 : 1)", runner)
        self.assertIn("global::System.GC.WaitForPendingFinalizers()", runner)
        self.assertIn("FinishTestRunnerAfterCleanup", runner)
        self.assertIn("timeout --foreground --signal=TERM --kill-after=10s 240s", block)
        self.assertNotIn("--quit-after", block)
        self.assertIn("GODOT_TESTS_FAILED=0", block)

    def test_workflow_never_contains_an_android_export_command(self):
        self.assertNotIn("--export-debug", self.workflow)
        self.assertNotIn("--export-release", self.workflow)
        self.assertNotIn("gradle assemble", self.workflow.lower())

        android_workflow = (ROOT / ".github/workflows/godot-android.yml").read_text(encoding="utf-8")
        release_validator = (ROOT / "godot/tools/validate_release_gate.py").read_text(encoding="utf-8")
        self.assertIn("godot/tools/validate_release_gate.py", android_workflow)
        self.assertIn("REQUIRED_GATES", release_validator)
        self.assertIn("release_ready", release_validator)
        self.assertIn("final_acceptance_confirmed", android_workflow)


if __name__ == "__main__":
    unittest.main()
