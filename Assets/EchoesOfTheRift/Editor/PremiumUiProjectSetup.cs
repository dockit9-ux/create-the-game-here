using System;
using System.IO;
using UnityEditor;
using UnityEditor.Build;

namespace EchoesOfTheRift.Editor
{
    /// <summary>
    /// Imports the official TMP fonts, shaders, materials and settings before generated
    /// Canvas scenes are saved or an Android player is exported.
    /// </summary>
    public static class PremiumUiProjectSetup
    {
        private const string EssentialSettingsPath =
            "Assets/TextMesh Pro/Resources/TMP Settings.asset";

        public static void EnsureTextMeshProResources()
        {
            if (File.Exists(EssentialSettingsPath))
                return;

            string packageCache = Path.GetFullPath("Library/PackageCache");
            if (!Directory.Exists(packageCache))
                throw new BuildFailedException(
                    "Unity PackageCache is missing; cannot locate TextMesh Pro Essential Resources.");

            string[] packages = Directory.GetFiles(
                packageCache,
                "TMP Essential Resources.unitypackage",
                SearchOption.AllDirectories);

            Array.Sort(packages, StringComparer.Ordinal);
            if (packages.Length == 0)
                throw new BuildFailedException(
                    "TMP Essential Resources.unitypackage was not found in the pinned uGUI package cache.");

            // Non-interactive import is suitable for the Unity Build Automation worker.
            AssetDatabase.ImportPackage(packages[0], false);
            AssetDatabase.Refresh(ImportAssetOptions.ForceSynchronousImport);

            if (!File.Exists(EssentialSettingsPath))
            {
                string[] settingsAssets = AssetDatabase.FindAssets(
                    "TMP Settings t:ScriptableObject", new[] { "Assets" });
                if (settingsAssets == null || settingsAssets.Length == 0)
                    throw new BuildFailedException(
                        "TMP Essential Resources import completed but did not create a TMP Settings asset.");
            }

            UnityEngine.Debug.Log(
                "Echoes of the Rift: TextMesh Pro Essential Resources verified for Canvas UI.");
        }
    }
}
