using System;
using System.Collections.Generic;
using System.IO;
using UnityEditor;
using UnityEditor.Build;
using UnityEngine;
using EchoesOfTheRift.Editor;

namespace EchoesOfTheRift.CloudBuild
{
    /// <summary>
    /// Unity Build Automation pre-export project preparation. This method does not start a player build.
    /// </summary>
    public static class CloudBuildPreExport
    {
        private const string RequiredUnityVersion = "6000.3.30f1";
        private const string AndroidApplicationIdentifier = "com.dockit9.echoesofthe.rift";

        // Set this exact method in UBA Advanced settings > Pre-Export Method:
        // EchoesOfTheRift.CloudBuild.CloudBuildPreExport.PreExport
        public static void PreExport()
        {
            PremiumUiProjectSetup.EnsureTextMeshProResources();

            if (!string.Equals(Application.unityVersion, RequiredUnityVersion, StringComparison.Ordinal))
                throw new BuildFailedException("Required Unity Editor " + RequiredUnityVersion +
                    " but worker started " + Application.unityVersion + ".");

            if (EditorUserBuildSettings.activeBuildTarget != BuildTarget.Android)
                throw new BuildFailedException("The Unity Build Automation target must be Android.");

            bool inputSettingsChanged = MobileInputProjectSetup.EnsureConfigured();
            if (inputSettingsChanged)
            {
                throw new BuildFailedException(
                    "Active Input Handling was normalized to Input System Package (New). " +
                    "Allow Unity to finish its script reload, then rerun the Android validation build.");
            }
            MobileInputProjectSetup.ValidateActiveInputHandler();

            MobileUrpProjectSetup.EnsureConfigured();
            MainMenuSceneBuilder.EnsureGenerated();
            RegionGrayboxSceneBuilder.EnsureGeneratedForCloudBuild();

            PlayerSettings.SetScriptingBackend(NamedBuildTarget.Android, ScriptingImplementation.IL2CPP);
            PlayerSettings.Android.targetArchitectures = AndroidArchitecture.ARM64;
            PlayerSettings.Android.minSdkVersion = AndroidSdkVersions.AndroidApiLevel30;
            PlayerSettings.Android.targetSdkVersion = AndroidSdkVersions.AndroidApiLevelAuto;
            PlayerSettings.Android.startInFullscreen = true;
            PlayerSettings.defaultInterfaceOrientation = UIOrientation.LandscapeLeft;
            PlayerSettings.allowedAutorotateToLandscapeLeft = true;
            PlayerSettings.allowedAutorotateToLandscapeRight = true;
            PlayerSettings.allowedAutorotateToPortrait = false;
            PlayerSettings.allowedAutorotateToPortraitUpsideDown = false;
            PlayerSettings.SetApplicationIdentifier(NamedBuildTarget.Android, AndroidApplicationIdentifier);
            EditorUserBuildSettings.buildAppBundle = false;

            MobileUrpProjectSetup.ValidateActivePipeline();
            ValidateAndroidPlayerSettings();
            ValidateRequiredScenes();
            AssetDatabase.SaveAssets();
            AssetDatabase.Refresh();

            Debug.Log("[ECHOES CLOUD PRE-EXPORT] Verified " + Application.unityVersion +
                ", Android / IL2CPP / ARM64 / Input System (New) / min API 30 / target SDK Auto / landscape / fullscreen / APK, " +
                "URP and eight enabled startup/validation/region graybox scenes. Preparation is not a build or gameplay test.");
        }

        private static void ValidateAndroidPlayerSettings()
        {
            if (PlayerSettings.GetScriptingBackend(NamedBuildTarget.Android) != ScriptingImplementation.IL2CPP)
                throw new BuildFailedException("Android scripting backend did not persist as IL2CPP.");
            if (PlayerSettings.Android.targetArchitectures != AndroidArchitecture.ARM64)
                throw new BuildFailedException("Android target architecture did not persist as ARM64 only.");
            if (PlayerSettings.Android.minSdkVersion != AndroidSdkVersions.AndroidApiLevel30)
                throw new BuildFailedException("Android minimum API must be 30 (Android 11).");
            if (PlayerSettings.Android.targetSdkVersion != AndroidSdkVersions.AndroidApiLevelAuto)
                throw new BuildFailedException("Android target SDK must use Unity's automatic highest-installed SDK.");
            if (!PlayerSettings.Android.startInFullscreen)
                throw new BuildFailedException("Android fullscreen launch is not enabled.");
            if (PlayerSettings.defaultInterfaceOrientation != UIOrientation.LandscapeLeft ||
                !PlayerSettings.allowedAutorotateToLandscapeLeft ||
                !PlayerSettings.allowedAutorotateToLandscapeRight ||
                PlayerSettings.allowedAutorotateToPortrait ||
                PlayerSettings.allowedAutorotateToPortraitUpsideDown)
                throw new BuildFailedException("Android orientation is not restricted to landscape.");
            if (!string.Equals(PlayerSettings.GetApplicationIdentifier(NamedBuildTarget.Android),
                AndroidApplicationIdentifier, StringComparison.Ordinal))
                throw new BuildFailedException("Android application identifier is not set to the project package ID.");
            if (EditorUserBuildSettings.buildAppBundle)
                throw new BuildFailedException("The configured development target must export an APK, not an AAB.");
        }

        private static void ValidateRequiredScenes()
        {
            string[] requiredPaths =
            {
                "Assets/EchoesOfTheRift/Scenes/MainMenu.unity",
                "Assets/EchoesOfTheRift/Scenes/OpeningCinematic.unity",
                "Assets/EchoesOfTheRift/Scenes/ValidationScene.unity",
                "Assets/EchoesOfTheRift/Scenes/Regions/VerdantReach.unity",
                "Assets/EchoesOfTheRift/Scenes/Regions/EmberScar.unity",
                "Assets/EchoesOfTheRift/Scenes/Regions/Frostveil.unity",
                "Assets/EchoesOfTheRift/Scenes/Regions/DrownedMire.unity",
                "Assets/EchoesOfTheRift/Scenes/Regions/HollowCitadel.unity"
            };
            EditorBuildSettingsScene[] configured = EditorBuildSettings.scenes;
            if (configured == null || configured.Length == 0 ||
                !string.Equals(configured[0].path, requiredPaths[0], StringComparison.OrdinalIgnoreCase) ||
                !configured[0].enabled)
                throw new BuildFailedException("MainMenu.unity must be the first enabled Build Settings scene.");

            var enabled = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
            for (int i = 0; i < configured.Length; i++)
                if (configured[i] != null && configured[i].enabled) enabled.Add(configured[i].path);

            for (int i = 0; i < requiredPaths.Length; i++)
            {
                string path = requiredPaths[i];
                if (!File.Exists(path) || !enabled.Contains(path) ||
                    AssetDatabase.LoadAssetAtPath<SceneAsset>(path) == null)
                    throw new BuildFailedException("Required enabled cloud-build scene is missing: " + path);
            }
        }
    }
}
