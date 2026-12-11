using System;
using System.Collections.Generic;
using System.Reflection;
using UnityEditor;
using UnityEditor.Build;
using UnityEditor.Build.Profile;
using UnityEngine;

namespace EchoesOfTheRift.Editor
{
    /// <summary>
    /// Ensures the project and active Build Profile use the Input System package.
    /// This follows the serialized PlayerSettings path used by the pinned Input System package.
    /// </summary>
    [InitializeOnLoad]
    public static class MobileInputProjectSetup
    {
        private const string ActiveInputHandlerProperty = "activeInputHandler";
        private const int InputSystemOnly = 1;

        static MobileInputProjectSetup()
        {
            // Run after the editor has loaded so settings are normalized before a cloud build.
            EditorApplication.delayCall += ConfigureAfterEditorLoad;
        }

        private static void ConfigureAfterEditorLoad()
        {
            try
            {
                if (EnsureConfigured())
                {
                    Debug.Log("[ECHOES INPUT] Active Input Handling set to Input System Package (New). " +
                              "Unity may reload scripts before the next build.");
                }
            }
            catch (Exception exception)
            {
                Debug.LogError("[ECHOES INPUT] Could not configure Active Input Handling: " + exception);
            }
        }

        /// <summary>
        /// Configures global Player Settings and the active Build Profile override, if present.
        /// Returns true when a setting changed so a build caller can stop and allow Unity to reload.
        /// </summary>
        public static bool EnsureConfigured()
        {
            List<PlayerSettings> targets = GetPlayerSettingsTargets();
            bool changed = false;

            for (int i = 0; i < targets.Count; i++)
            {
                var serializedSettings = new SerializedObject(targets[i]);
                SerializedProperty property = serializedSettings.FindProperty(ActiveInputHandlerProperty);
                ValidateProperty(property);

                if (property.intValue != InputSystemOnly)
                {
                    property.intValue = InputSystemOnly;
                    serializedSettings.ApplyModifiedProperties();
                    changed = true;
                }
            }

            AssetDatabase.SaveAssets();
            ValidateActiveInputHandler();
            return changed;
        }

        public static void ValidateActiveInputHandler()
        {
            List<PlayerSettings> targets = GetPlayerSettingsTargets();
            for (int i = 0; i < targets.Count; i++)
            {
                var serializedSettings = new SerializedObject(targets[i]);
                SerializedProperty property = serializedSettings.FindProperty(ActiveInputHandlerProperty);
                ValidateProperty(property);

                if (property.intValue != InputSystemOnly)
                {
                    throw new BuildFailedException(
                        "Active Input Handling must be set to Input System Package (New) " +
                        "for global Player Settings and the active Build Profile.");
                }
            }
        }

        private static List<PlayerSettings> GetPlayerSettingsTargets()
        {
            Type profileType = typeof(BuildProfile);
            FieldInfo globalSettingsField = profileType.GetField(
                "s_GlobalPlayerSettings", BindingFlags.Static | BindingFlags.NonPublic);
            if (globalSettingsField == null)
            {
                throw new InvalidOperationException(
                    "Unity 6 BuildProfile.s_GlobalPlayerSettings was not found. " +
                    "Re-check the pinned Editor and Input System integration before building.");
            }

            PlayerSettings globalSettings = globalSettingsField.GetValue(null) as PlayerSettings;
            if (globalSettings == null)
            {
                throw new InvalidOperationException("Unity did not expose global Player Settings.");
            }

            var targets = new List<PlayerSettings> { globalSettings };
            BuildProfile activeProfile = BuildProfile.GetActiveBuildProfile();
            if (activeProfile != null)
            {
                FieldInfo profileSettingsField = profileType.GetField(
                    "m_PlayerSettings", BindingFlags.Instance | BindingFlags.NonPublic);
                if (profileSettingsField == null)
                {
                    throw new InvalidOperationException(
                        "Unity 6 BuildProfile.m_PlayerSettings was not found. " +
                        "Re-check the pinned Editor before building.");
                }

                PlayerSettings profileSettings = profileSettingsField.GetValue(activeProfile) as PlayerSettings;
                if (profileSettings != null && profileSettings != globalSettings)
                {
                    targets.Add(profileSettings);
                }
            }

            return targets;
        }

        private static void ValidateProperty(SerializedProperty property)
        {
            if (property == null || property.propertyType != SerializedPropertyType.Integer)
            {
                throw new InvalidOperationException(
                    "Unity PlayerSettings does not expose the expected integer activeInputHandler property.");
            }
        }
    }
}
