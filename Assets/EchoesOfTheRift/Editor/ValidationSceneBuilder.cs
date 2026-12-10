using System;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.InputSystem;
using EchoesOfTheRift.CameraSystem;
using EchoesOfTheRift.Player;

namespace EchoesOfTheRift.Editor
{
    internal static class ValidationSceneBuilder
    {
        private const string ScenePath = "Assets/EchoesOfTheRift/Scenes/ValidationScene.unity";
        private const string InputAssetPath = "Assets/EchoesOfTheRift/Input/PlayerControls.inputactions";

        [MenuItem("Echoes of the Rift/Generate Graybox Validation Scene")]
        private static void Generate()
        {
            InputActionAsset controls = AssetDatabase.LoadAssetAtPath<InputActionAsset>(InputAssetPath);
            if (controls == null)
            {
                throw new InvalidOperationException(
                    "PlayerControls.inputactions could not be loaded. Resolve package import errors first.");
            }

            EnsureFolder("Assets/EchoesOfTheRift/Scenes");
            var scene = EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);

            RenderSettings.ambientMode = UnityEngine.Rendering.AmbientMode.Flat;
            RenderSettings.ambientLight = new Color(0.34f, 0.37f, 0.42f);

            GameObject ground = GameObject.CreatePrimitive(PrimitiveType.Plane);
            ground.name = "Graybox Ground";
            ground.transform.localScale = new Vector3(12f, 1f, 12f);

            GameObject player = new GameObject("Player - Graybox Only");
            player.transform.position = new Vector3(0f, 0.05f, 0f);
            CharacterController controller = player.AddComponent<CharacterController>();
            controller.height = 1.8f;
            controller.radius = 0.34f;
            controller.center = new Vector3(0f, 0.9f, 0f);
            controller.stepOffset = 0.3f;
            controller.slopeLimit = 45f;

            GameObject visual = GameObject.CreatePrimitive(PrimitiveType.Capsule);
            visual.name = "Temporary Capsule Visual - Not Final Art";
            visual.transform.SetParent(player.transform, false);
            visual.transform.localPosition = new Vector3(0f, 0.9f, 0f);
            Collider visualCollider = visual.GetComponent<Collider>();
            if (visualCollider != null) UnityEngine.Object.DestroyImmediate(visualCollider);

            GameObject cameraObject = new GameObject("Main Camera");
            cameraObject.tag = "MainCamera";
            Camera camera = cameraObject.AddComponent<Camera>();
            camera.nearClipPlane = 0.1f;
            camera.farClipPlane = 400f;
            camera.fieldOfView = 60f;
            cameraObject.AddComponent<AudioListener>();
            cameraObject.transform.position = new Vector3(0f, 4.5f, -7f);

            OrbitCameraRig cameraRig = cameraObject.AddComponent<OrbitCameraRig>();
            cameraRig.Configure(player.transform, controls);
            ThirdPersonPlayerMotor motor = player.AddComponent<ThirdPersonPlayerMotor>();
            motor.Configure(controls, cameraObject.transform);

            GameObject lightObject = new GameObject("Directional Light");
            Light light = lightObject.AddComponent<Light>();
            light.type = LightType.Directional;
            light.intensity = 1.1f;
            lightObject.transform.rotation = Quaternion.Euler(50f, -30f, 0f);

            GameObject landmark = GameObject.CreatePrimitive(PrimitiveType.Cube);
            landmark.name = "Graybox Landmark";
            landmark.transform.position = new Vector3(0f, 1f, 12f);
            landmark.transform.localScale = new Vector3(3f, 2f, 0.8f);

            if (!EditorSceneManager.SaveScene(scene, ScenePath))
            {
                throw new InvalidOperationException("Unity could not save the validation scene.");
            }

            EditorBuildSettings.scenes = new[] { new EditorBuildSettingsScene(ScenePath, true) };
            AssetDatabase.SaveAssets();
            AssetDatabase.Refresh();
            Debug.Log("Generated a temporary graybox scene. This is not production art or proof of an Android build.");
        }

        private static void EnsureFolder(string folderPath)
        {
            string[] parts = folderPath.Split('/');
            string current = parts[0];
            for (int index = 1; index < parts.Length; index++)
            {
                string next = current + "/" + parts[index];
                if (!AssetDatabase.IsValidFolder(next)) AssetDatabase.CreateFolder(current, parts[index]);
                current = next;
            }
        }
    }
}
