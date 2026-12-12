import json
import shutil
import subprocess
import unittest
from pathlib import Path

ROOT = Path(__file__).resolve().parents[1]


def read_text(path: str) -> str:
    return (ROOT / path).read_text(encoding="utf-8")


class FreeCodespacesAndroidBuildTests(unittest.TestCase):
    def test_devcontainer_uses_default_image_and_private_forwarded_ports(self):
        config = json.loads(read_text(".devcontainer/devcontainer.json"))

        self.assertNotIn("image", config)
        self.assertNotIn("build", config)
        self.assertEqual(config["hostRequirements"]["cpus"], 4)
        self.assertEqual(config["hostRequirements"]["memory"], "16gb")
        self.assertEqual(config["hostRequirements"]["storage"], "32gb")
        self.assertEqual(config["forwardPorts"], [6080, 8080])
        self.assertIn("ghcr.io/devcontainers/features/desktop-lite:1",
                      config["features"])
        self.assertEqual(config["portsAttributes"]["6080"]["visibility"], "private")
        self.assertEqual(config["portsAttributes"]["8080"]["visibility"], "private")
        self.assertEqual(config["postStartCommand"],
                         "bash scripts/codespaces/start-unity-hub.sh")
        setup = read_text(".devcontainer/post-create.sh")
        self.assertIn("unityhub", setup)
        self.assertIn("google-chrome-stable", setup)

    @unittest.skipUnless(shutil.which("bash"), "Bash syntax validation requires bash.")
    def test_all_codespaces_shell_scripts_have_valid_bash_syntax(self):
        scripts = [
            ".devcontainer/post-create.sh",
            "scripts/codespaces/start-unity-hub.sh",
            "scripts/codespaces/build-android-apk.sh",
            "scripts/codespaces/serve-apk.sh",
        ]
        for relative_path in scripts:
            result = subprocess.run(
                ["bash", "-n", str(ROOT / relative_path)],
                capture_output=True,
                text=True,
                check=False,
            )
            self.assertEqual(
                result.returncode,
                0,
                msg=f"{relative_path}: {result.stderr or result.stdout}",
            )

    def test_build_requires_exact_editor_preexport_and_both_unity_test_suites(self):
        source = read_text("scripts/codespaces/build-android-apk.sh")
        self.assertIn('UNITY_VERSION="6000.3.30f1"', source)
        self.assertIn("EchoesOfTheRift.CloudBuild.CloudBuildPreExport.PreExport", source)
        self.assertIn('run_unity_tests "EditMode"', source)
        self.assertIn('run_unity_tests "PlayMode"', source)
        self.assertIn("EchoesOfTheRift.Editor.UnityAndroidBuild.BuildDevelopmentApk", source)
        self.assertIn("-buildTarget Android", source)
        self.assertIn("-accept-apiupdate", source)

        test_runner = source.split("run_unity_tests() {", 1)[1].split(
            'run_unity_tests "EditMode"', 1
        )[0]
        self.assertIn("-runTests", test_runner)
        self.assertNotIn("-quit", test_runner)

    def test_apk_validation_checks_manifest_arm64_il2cpp_and_sha256(self):
        source = read_text("scripts/codespaces/build-android-apk.sh")
        for contract in (
            "AndroidManifest.xml",
            "lib/arm64-v8a/libil2cpp.so",
            "archive.testzip()",
            "hashlib.sha256",
            "APK_SHA256=",
        ):
            self.assertIn(contract, source)

    def test_apk_server_requires_a_built_file_and_uses_only_private_forwarded_port(self):
        source = read_text("scripts/codespaces/serve-apk.sh")
        self.assertIn("EchoesOfTheRift-Development.apk", source)
        self.assertIn("--bind 0.0.0.0", source)
        self.assertIn("8080", source)
        self.assertIn('"visibility": "private"', read_text(".devcontainer/devcontainer.json"))

    def test_documentation_forbids_paid_usage_and_explains_quota_stop(self):
        source = read_text("Documentation/FREE_CODESPACES_ANDROID_BUILD.md").lower()
        self.assertIn("do not add a card", source)
        self.assertIn("stop", source)
        self.assertIn("personal", source)
        self.assertIn("codespaces", source)
        self.assertIn("no payment is required or authorized", source)


if __name__ == "__main__":
    unittest.main()
