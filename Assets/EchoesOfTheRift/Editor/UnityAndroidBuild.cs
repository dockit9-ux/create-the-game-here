using System;
using System.IO;
using System.Linq;
using UnityEditor;
using UnityEditor.Build;
using UnityEditor.Build.Reporting;

namespace EchoesOfTheRift.Editor
{
    public static class UnityAndroidBuild
    {
        private const string DefaultApkPath = "Builds/Android/EchoesOfTheRift-Development.apk";

        public static void BuildDevelopmentApk()
        {
            bool inputSettingsChanged = MobileInputProjectSetup.EnsureConfigured();
            if (inputSettingsChanged)
            {
                throw new InvalidOperationException(
                    "Active Input Handling was normalized to Input System Package (New). " +
                    "Allow Unity to finish its script reload, then rerun the Android build.");
            }
            MobileInputProjectSetup.ValidateActiveInputHandler();

            MainMenuSceneBuilder.EnsureGenerated();
            MobileUrpProjectSetup.ValidateActivePipeline();
            string[] scenes = EditorBuildSettings.scenes
                .Where(scene => scene.enabled)
                .Select(scene => scene.path)
                .ToArray();

            if (scenes.Length < 2 ||
                !scenes[0].EndsWith("/MainMenu.unity", StringComparison.Ordinal) ||
                !scenes.Any(scene => scene.EndsWith("/ValidationScene.unity", StringComparison.Ordinal)) ||
                !scenes.Any(scene => scene.EndsWith("/OpeningCinematic.unity", StringComparison.Ordinal)))
            {
                throw new InvalidOperationException(
                    "Build requires MainMenu.unity as the first scene and ValidationScene.unity in Build Settings.");
            }

            string outputPath = Environment.GetEnvironmentVariable("EOTR_APK_OUTPUT");
            if (string.IsNullOrWhiteSpace(outputPath)) outputPath = DefaultApkPath;
            if (!outputPath.EndsWith(".apk", StringComparison.OrdinalIgnoreCase))
            {
                throw new InvalidOperationException("EOTR_APK_OUTPUT must point to an .apk file.");
            }

            string fullPath = Path.GetFullPath(outputPath);
            string outputDirectory = Path.GetDirectoryName(fullPath);
            if (string.IsNullOrEmpty(outputDirectory))
            {
                throw new InvalidOperationException("Could not determine the APK output directory.");
            }
            Directory.CreateDirectory(outputDirectory);

            if (!EditorUserBuildSettings.SwitchActiveBuildTarget(BuildTargetGroup.Android, BuildTarget.Android))
            {
                throw new InvalidOperationException("Unity could not switch the active build target to Android.");
            }

            PlayerSettings.SetScriptingBackend(BuildTargetGroup.Android, ScriptingImplementation.IL2CPP);
            PlayerSettings.Android.targetArchitectures = AndroidArchitecture.ARM64;
            EditorUserBuildSettings.buildAppBundle = false;

            var options = new BuildPlayerOptions
            {
                scenes = scenes,
                locationPathName = fullPath,
                target = BuildTarget.Android,
                options = BuildOptions.Development | BuildOptions.AllowDebugging
            };

            BuildReport report = BuildPipeline.BuildPlayer(options);
            if (report.summary.result != BuildResult.Succeeded)
            {
                throw new InvalidOperationException(
                    "Android build failed: " + report.summary.result +
                    ", errors: " + report.summary.totalErrors + ". Review the Unity build log.");
            }

            var apk = new FileInfo(fullPath);
            if (!apk.Exists || apk.Length <= 0)
            {
                throw new InvalidOperationException("Unity reported success but the APK is missing or empty.");
            }

            UnityEngine.Debug.Log("Verified non-empty development APK: " + fullPath);
        }
    }
}