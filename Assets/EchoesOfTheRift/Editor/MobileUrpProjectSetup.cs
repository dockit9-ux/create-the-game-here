using System;
using UnityEditor;
using UnityEditor.Build;
using UnityEditor.Build.Reporting;
using UnityEngine;
using UnityEngine.Rendering;

namespace EchoesOfTheRift.Editor
{
    internal static class MobileUrpProjectSetup
    {
        private const string CreateUrpMenuPath =
            "Assets/Create/Rendering/URP Asset (with Universal Renderer)";
        private const string AssetFolder = "Assets/EchoesOfTheRift/Rendering";
        private const string AssetPath = AssetFolder + "/EchoesOfTheRift_URP.asset";
        private const string UrpAssemblyQualifiedName =
            "UnityEngine.Rendering.Universal.UniversalRenderPipelineAsset, Unity.RenderPipelines.Universal.Runtime";

        [MenuItem("Echoes of the Rift/Configure and Validate Mobile URP")]
        private static void ConfigureFromMenu()
        {
            RenderPipelineAsset asset = EnsureConfigured();
            Debug.Log("ECHOES OF THE RIFT is assigned to URP: " + AssetDatabase.GetAssetPath(asset));
            Debug.Log("Review mobile render scale, shadows, lighting and renderer features before production.");
        }

        internal static RenderPipelineAsset EnsureConfigured()
        {
            Type urpType = Type.GetType(UrpAssemblyQualifiedName, false);
            if (urpType == null)
                throw new InvalidOperationException(
                    "URP package is not resolved. Confirm com.unity.render-pipelines.universal 17.3.0 is installed.");

            EnsureFolder(AssetFolder);
            RenderPipelineAsset asset = AssetDatabase.LoadAssetAtPath<RenderPipelineAsset>(AssetPath);
            if (asset == null)
            {
                asset = FindExistingUrpAsset(urpType);
                if (asset == null)
                {
                    bool created = AssetDatabase.ExecuteMenuItem(CreateUrpMenuPath);
                    if (!created)
                        throw new InvalidOperationException(
                            "Unity could not execute the URP Asset creation menu. Create a URP Asset (with Universal Renderer) in the Project window, then run this command again.");
                    asset = FindExistingUrpAsset(urpType);
                    if (asset == null)
                        throw new InvalidOperationException(
                            "Unity's URP creation command ran but no UniversalRenderPipelineAsset could be found.");
                }

                string sourcePath = AssetDatabase.GetAssetPath(asset);
                if (!string.IsNullOrEmpty(sourcePath) && sourcePath != AssetPath)
                {
                    string moveError = AssetDatabase.MoveAsset(sourcePath, AssetPath);
                    if (!string.IsNullOrEmpty(moveError))
                        throw new InvalidOperationException(
                            "Could not move URP asset into the game rendering folder: " + moveError);
                    asset = AssetDatabase.LoadAssetAtPath<RenderPipelineAsset>(AssetPath);
                }
            }

            if (!IsUrpAsset(asset, urpType))
                throw new InvalidOperationException(
                    "The configured render pipeline asset is not a Universal Render Pipeline asset.");

            GraphicsSettings.defaultRenderPipeline = asset;
            EditorUtility.SetDirty(asset);
            AssetDatabase.SaveAssets();

            if (!IsUrpAsset(GraphicsSettings.defaultRenderPipeline, urpType))
                throw new InvalidOperationException(
                    "URP could not be assigned as the project's default render pipeline.");

            return asset;
        }

        internal static void ValidateActivePipeline()
        {
            Type urpType = Type.GetType(UrpAssemblyQualifiedName, false);
            if (urpType == null)
                throw new BuildFailedException("The pinned URP package is unavailable or unresolved.");

            RenderPipelineAsset defaultAsset = GraphicsSettings.defaultRenderPipeline;
            RenderPipelineAsset qualityOverride = QualitySettings.renderPipeline;
            if (!IsUrpAsset(defaultAsset, urpType) ||
                (qualityOverride != null && !IsUrpAsset(qualityOverride, urpType)))
                throw new BuildFailedException(
                    "Android build stopped: the default or active quality override is not URP. Run 'Echoes of the Rift/Configure and Validate Mobile URP' in Unity, save the project settings, and commit the generated Rendering asset.");
        }

        private static RenderPipelineAsset FindExistingUrpAsset(Type urpType)
        {
            string[] guids = AssetDatabase.FindAssets("t:UniversalRenderPipelineAsset");
            for (int index = 0; index < guids.Length; index++)
            {
                string path = AssetDatabase.GUIDToAssetPath(guids[index]);
                UnityEngine.Object candidate = AssetDatabase.LoadAssetAtPath(path, urpType);
                if (candidate is RenderPipelineAsset pipeline)
                    return pipeline;
            }
            return null;
        }

        private static bool IsUrpAsset(RenderPipelineAsset asset, Type urpType)
        {
            return asset != null && urpType.IsInstanceOfType(asset);
        }

        private static void EnsureFolder(string folderPath)
        {
            if (AssetDatabase.IsValidFolder(folderPath)) return;
            string[] parts = folderPath.Split('/');
            string current = parts[0];
            for (int index = 1; index < parts.Length; index++)
            {
                string next = current + "/" + parts[index];
                if (!AssetDatabase.IsValidFolder(next))
                    AssetDatabase.CreateFolder(current, parts[index]);
                current = next;
            }
        }
    }

    internal sealed class RequireUrpForAndroidBuild : IPreprocessBuildWithReport
    {
        public int callbackOrder => -1000;

        public void OnPreprocessBuild(BuildReport report)
        {
            if (report.summary.platform != BuildTarget.Android) return;
            MobileUrpProjectSetup.ValidateActivePipeline();
        }
    }
}