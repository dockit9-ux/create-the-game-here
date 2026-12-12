using System;
using System.Collections.Generic;
using System.IO;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;
using EchoesOfTheRift.Settings;
using EchoesOfTheRift.Art;
using EchoesOfTheRift.UI;

namespace EchoesOfTheRift.Editor
{
    public static class MainMenuSceneBuilder
    {
        private const string SceneFolder = "Assets/EchoesOfTheRift/Scenes";
        private const string MenuScenePath = SceneFolder + "/MainMenu.unity";
        private const string GameplayScenePath = SceneFolder + "/ValidationScene.unity";
        private const string GameplaySceneName = "ValidationScene";
        private const string OpeningScenePath = SceneFolder + "/OpeningCinematic.unity";
        private const string OpeningSceneName = "OpeningCinematic";

        [MenuItem("Echoes of the Rift/Generate Main Menu and Startup Scenes")]
        private static void GenerateFromMenu()
        {
            EnsureGenerated();
            Debug.Log("Generated MainMenu.unity as the first Android startup scene, with ValidationScene available for the development gameplay loop.");
        }

        public static void EnsureGenerated()
        {
            PremiumUiProjectSetup.EnsureTextMeshProResources();
            MobileUrpProjectSetup.EnsureConfigured();
            EnsureFolder(SceneFolder);

            if (!File.Exists(GameplayScenePath))
                ValidationSceneBuilder.Generate();
            else
                EnsureBuildScene(GameplayScenePath);

            if (!File.Exists(OpeningScenePath))
                BuildOpeningScene();
            if (!File.Exists(MenuScenePath))
                BuildMainMenuScene();

            SetBuildSceneOrder();
            PlayerSettings.defaultInterfaceOrientation = UIOrientation.LandscapeLeft;
            AssetDatabase.SaveAssets();
            AssetDatabase.Refresh();
        }

        private static void BuildOpeningScene()
        {
            Scene scene = EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);
            RenderSettings.ambientLight = new Color(0.16f, 0.20f, 0.31f);

            GameObject cameraObject = new GameObject("Opening Cinematic Camera");
            cameraObject.tag = "MainCamera";
            cameraObject.transform.position = new Vector3(-7.5f, 4.1f, -8.0f);
            cameraObject.transform.LookAt(new Vector3(0f, 1.25f, 4f));
            Camera camera = cameraObject.AddComponent<Camera>();
            camera.fieldOfView = 50f;
            camera.nearClipPlane = 0.1f;
            camera.farClipPlane = 150f;
            cameraObject.AddComponent<AudioListener>();

            GameObject backdropRoot = new GameObject("Opening Cinematic Rift Environment");
            MainMenuBackdropController backdrop = backdropRoot.AddComponent<MainMenuBackdropController>();
            backdrop.ConfigurePortalPosition(new Vector3(0f, 2.2f, 5.7f));

            GameObject hero = new GameObject("Opening Cinematic Hero");
            hero.transform.position = Vector3.zero;
            hero.transform.rotation = Quaternion.Euler(0f, 180f, 0f);
            hero.AddComponent<ProceduralStickWarrior>();

            GameObject directionalObject = new GameObject("Opening Cinematic Key Light");
            Light directional = directionalObject.AddComponent<Light>();
            directional.type = LightType.Directional;
            directional.intensity = 1.3f;
            directional.color = new Color(0.72f, 0.82f, 1f);
            directionalObject.transform.rotation = Quaternion.Euler(38f, -24f, 0f);

            OpeningCinematicController cinematic =
                cameraObject.AddComponent<OpeningCinematicController>();
            cinematic.Configure(camera, hero.transform, backdrop, GameplaySceneName);
            cameraObject.AddComponent<PremiumOpeningCinematicCanvasView>()
                .Configure(cinematic);

            if (!EditorSceneManager.SaveScene(scene, OpeningScenePath))
                throw new InvalidOperationException("Unity could not save the opening cinematic scene.");
        }

        private static void BuildMainMenuScene()
        {
            Scene scene = EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);
            RenderSettings.ambientLight = new Color(0.18f, 0.22f, 0.34f);

            GameObject cameraObject = new GameObject("Main Camera");
            cameraObject.tag = "MainCamera";
            cameraObject.transform.position = new Vector3(0f, 2.0f, -11f);
            cameraObject.transform.LookAt(new Vector3(0f, 1.4f, 4.2f));
            Camera camera = cameraObject.AddComponent<Camera>();
            camera.clearFlags = CameraClearFlags.SolidColor;
            camera.backgroundColor = new Color(0.025f, 0.035f, 0.075f);
            camera.nearClipPlane = 0.1f;
            camera.farClipPlane = 100f;
            camera.fieldOfView = 42f;
            cameraObject.AddComponent<AudioListener>();
            cameraObject.AddComponent<MainMenuBackdropController>();

            GameObject hero = new GameObject("Main Menu Hero - Procedural Blockout");
            hero.transform.position = new Vector3(2.6f, 0f, 4.4f);
            hero.transform.rotation = Quaternion.Euler(0f, 205f, 0f);
            hero.AddComponent<ProceduralStickWarrior>();

            GameObject lightObject = new GameObject("Main Menu Directional Light");
            Light light = lightObject.AddComponent<Light>();
            light.type = LightType.Directional;
            light.intensity = 1.15f;
            light.color = new Color(0.72f, 0.82f, 1f);
            lightObject.transform.rotation = Quaternion.Euler(42f, -28f, 0f);

            GameObject menuRoot = new GameObject("EOTR Main Menu");
            GameSettingsController settings = menuRoot.AddComponent<GameSettingsController>();
            settings.Configure(null, null, null, false);
            MainMenuController menuController = menuRoot.AddComponent<MainMenuController>();
            menuController.Configure(settings, GameplaySceneName);
            menuRoot.AddComponent<PremiumMainMenuCanvasView>().Configure(menuController, settings);

            if (!EditorSceneManager.SaveScene(scene, MenuScenePath))
                throw new InvalidOperationException("Unity could not save the main menu scene.");
        }

        private static void SetBuildSceneOrder()
        {
            var scenes = new List<EditorBuildSettingsScene>
            {
                new EditorBuildSettingsScene(MenuScenePath, true)
            };
            for (int index = 0; index < EditorBuildSettings.scenes.Length; index++)
            {
                EditorBuildSettingsScene current = EditorBuildSettings.scenes[index];
                if (string.IsNullOrWhiteSpace(current.path) || current.path == MenuScenePath)
                    continue;
                bool alreadyAdded = false;
                for (int scan = 0; scan < scenes.Count; scan++)
                    if (scenes[scan].path == current.path) alreadyAdded = true;
                if (!alreadyAdded) scenes.Add(current);
            }

            EnsureBuildScene(OpeningScenePath, scenes);
            EnsureBuildScene(GameplayScenePath, scenes);
            EditorBuildSettings.scenes = scenes.ToArray();
        }

        private static void EnsureBuildScene(string scenePath)
        {
            var scenes = new List<EditorBuildSettingsScene>(EditorBuildSettings.scenes);
            EnsureBuildScene(scenePath, scenes);
            EditorBuildSettings.scenes = scenes.ToArray();
        }

        private static void EnsureBuildScene(string scenePath, List<EditorBuildSettingsScene> scenes)
        {
            for (int index = 0; index < scenes.Count; index++)
                if (scenes[index].path == scenePath)
                {
                    scenes[index] = new EditorBuildSettingsScene(scenePath, true);
                    return;
                }
            scenes.Add(new EditorBuildSettingsScene(scenePath, true));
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
}