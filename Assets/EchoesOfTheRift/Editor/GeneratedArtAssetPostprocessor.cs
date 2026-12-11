using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using UnityEditor;
using UnityEditor.Animations;
using UnityEngine;

namespace EchoesOfTheRift.Editor
{
    /// <summary>
    /// Production import policy and prefab builder for Blender-generated EOTR FBX assets.
    /// Generated character files use a Generic Avatar because all four forms share one
    /// authored skeleton; this avoids an unverified humanoid auto-mapping dependency.
    /// </summary>
    public sealed class GeneratedArtAssetPostprocessor : AssetPostprocessor
    {
        private const string GeneratedRoot = "Assets/EchoesOfTheRift/Art/Generated/";
        private const string PrefabRoot = "Assets/EchoesOfTheRift/Prefabs/Generated";
        private const string ControllerRoot = "Assets/EchoesOfTheRift/Animation/Generated";
        private const string TerrainCollisionModelPath =
            GeneratedRoot + "Environment/Collision/EOTR_VerdantReach_TerrainCollision.fbx";

        private static bool buildQueued;
        private static bool isBuilding;

        // Increment whenever this importer changes generated FBX output.
        public override uint GetVersion() => 4;

        private void OnPreprocessModel()
        {
            if (!assetPath.StartsWith(GeneratedRoot, StringComparison.Ordinal))
                return;

            ModelImporter importer = (ModelImporter)assetImporter;
            bool isCharacter = assetPath.Contains("/Characters/EOTR_Hero_");
            bool isTerrainCollider = string.Equals(
                assetPath, TerrainCollisionModelPath, StringComparison.Ordinal);

            importer.globalScale = 1f;
            importer.useFileScale = true;
            importer.importCameras = false;
            importer.importLights = false;
            // Unity 6000.3 removed ModelImporter.importMaterials; select the supported mode directly.
            importer.materialImportMode = isTerrainCollider
                ? ModelImporterMaterialImportMode.None
                : ModelImporterMaterialImportMode.ImportStandard;
            importer.addCollider = isTerrainCollider;
            importer.isReadable = false;
            importer.importNormals = ModelImporterNormals.Import;
            importer.importTangents = ModelImporterTangents.CalculateMikk;
            importer.meshCompression = isCharacter
                ? ModelImporterMeshCompression.Low
                : ModelImporterMeshCompression.Medium;

            if (isTerrainCollider)
            {
                importer.importAnimation = false;
                importer.animationType = ModelImporterAnimationType.None;
                importer.avatarSetup = ModelImporterAvatarSetup.NoAvatar;
                importer.meshCompression = ModelImporterMeshCompression.Off;
                return;
            }

            if (isCharacter)
            {
                importer.importAnimation = true;
                importer.animationType = ModelImporterAnimationType.Generic;
                importer.avatarSetup = ModelImporterAvatarSetup.CreateFromThisModel;
                importer.optimizeGameObjects = false;
            }
            else
            {
                importer.importAnimation = false;
                importer.animationType = ModelImporterAnimationType.None;
                importer.avatarSetup = ModelImporterAvatarSetup.NoAvatar;
            }
        }

        private void OnPostprocessMaterial(Material material)
        {
            if (material == null ||
                !assetPath.StartsWith(GeneratedRoot, StringComparison.Ordinal))
                return;

            Shader urpLit = Shader.Find("Universal Render Pipeline/Lit");
            if (urpLit == null)
            {
                Debug.LogError("EOTR generated FBX import requires URP/Lit to be available.");
                return;
            }

            Color baseColor = material.HasProperty("_BaseColor")
                ? material.GetColor("_BaseColor")
                : material.HasProperty("_Color") ? material.GetColor("_Color") : Color.white;
            float metallic = material.HasProperty("_Metallic")
                ? Mathf.Clamp01(material.GetFloat("_Metallic")) : 0f;
            float smoothness = material.HasProperty("_Glossiness")
                ? Mathf.Clamp01(material.GetFloat("_Glossiness"))
                : material.HasProperty("_Roughness")
                    ? 1f - Mathf.Clamp01(material.GetFloat("_Roughness")) : 0.42f;
            Color emission = material.HasProperty("_EmissionColor")
                ? material.GetColor("_EmissionColor") : Color.black;
            bool hasEmission = material.IsKeywordEnabled("_EMISSION") ||
                               emission.maxColorComponent > 0.001f;
            Texture baseTexture = material.HasProperty("_BaseMap")
                ? material.GetTexture("_BaseMap")
                : material.HasProperty("_MainTex") ? material.GetTexture("_MainTex") : null;

            material.shader = urpLit;
            if (material.HasProperty("_BaseColor"))
                material.SetColor("_BaseColor", baseColor);
            if (material.HasProperty("_BaseMap") && baseTexture != null)
                material.SetTexture("_BaseMap", baseTexture);
            if (material.HasProperty("_Metallic"))
                material.SetFloat("_Metallic", metallic);
            if (material.HasProperty("_Smoothness"))
                material.SetFloat("_Smoothness", smoothness);
            if (material.HasProperty("_EmissionColor") && hasEmission)
            {
                material.EnableKeyword("_EMISSION");
                material.SetColor("_EmissionColor", emission);
            }
            material.enableInstancing = true;
        }

        private void OnPostprocessModel(GameObject root)
        {
            if (!assetPath.StartsWith(GeneratedRoot + "Characters/", StringComparison.Ordinal))
                return;

            SkinnedMeshRenderer[] skin = root.GetComponentsInChildren<SkinnedMeshRenderer>(true);
            if (skin.Length == 0)
            {
                Debug.LogError(
                    "EOTR Blender hero import contains no SkinnedMeshRenderer. Check FBX skin weights: " +
                    assetPath, root);
                return;
            }

            string[] requiredBones =
            {
                "Root", "Hips", "Spine", "Chest", "Neck", "Head",
                "LeftUpperArm", "LeftLowerArm", "LeftHand",
                "RightUpperArm", "RightLowerArm", "RightHand",
                "LeftUpperLeg", "LeftLowerLeg", "LeftFoot",
                "RightUpperLeg", "RightLowerLeg", "RightFoot"
            };
            HashSet<string> importedNames = new HashSet<string>(
                root.GetComponentsInChildren<Transform>(true).Select(item => item.name),
                StringComparer.Ordinal);
            string[] missing = requiredBones.Where(name => !importedNames.Contains(name)).ToArray();
            if (missing.Length > 0)
                Debug.LogError(
                    "EOTR Blender hero skeleton is missing required transforms: " +
                    string.Join(", ", missing) + " (" + assetPath + ")", root);
        }

        [InitializeOnLoadMethod]
        private static void QueueGeneratedArtBuildAfterDomainReload()
        {
            if (buildQueued || isBuilding || HasCompleteGeneratedPrefabs())
                return;
            if (!AreAllGeneratedModelsImported())
                return;

            buildQueued = true;
            EditorApplication.delayCall += BuildGeneratedAssetsSafely;
        }

        private static bool HasCompleteGeneratedPrefabs()
        {
            string[] forms =
            {
                "RiftAwakening", "WildheartAscension", "AstralAscendant", "RiftSovereign"
            };
            for (int index = 0; index < forms.Length; index++)
            {
                string path = PrefabRoot + "/EOTR_Hero_" + forms[index] + ".prefab";
                if (AssetDatabase.LoadAssetAtPath<GameObject>(path) == null)
                    return false;
            }

            return AssetDatabase.LoadAssetAtPath<GameObject>(
                PrefabRoot + "/EOTR_VerdantReach_Environment.prefab") != null;
        }

        private static void OnPostprocessAllAssets(
            string[] importedAssets,
            string[] deletedAssets,
            string[] movedAssets,
            string[] movedFromAssetPaths,
            bool didDomainReload)
        {
            bool generatedModelImported = importedAssets.Any(path =>
                path.StartsWith(GeneratedRoot, StringComparison.Ordinal) &&
                path.EndsWith(".fbx", StringComparison.OrdinalIgnoreCase));

            if (!generatedModelImported || buildQueued)
                return;

            buildQueued = true;
            EditorApplication.delayCall += BuildGeneratedAssetsSafely;
        }

        [MenuItem("Echoes of the Rift/Art/Build Generated Hero Prefabs and LOD Group")]
        public static void BuildGeneratedAssets()
        {
            if (isBuilding)
                return;

            isBuilding = true;
            try
            {
                EnsureFolder(PrefabRoot);
                EnsureFolder(ControllerRoot);

                string[] forms =
                {
                    "RiftAwakening",
                    "WildheartAscension",
                    "AstralAscendant",
                    "RiftSovereign"
                };

                foreach (string form in forms)
                    BuildHeroPrefab(form);

                BuildVerdantReachLodPrefab();
                AssetDatabase.SaveAssets();
                AssetDatabase.Refresh();
                Debug.Log("EOTR generated Blender FBX import and prefab build completed.");
            }
            finally
            {
                isBuilding = false;
            }
        }

        private static void BuildGeneratedAssetsSafely()
        {
            buildQueued = false;
            if (isBuilding || EditorApplication.isCompiling || EditorApplication.isUpdating)
                return;

            try
            {
                if (!AreAllGeneratedModelsImported())
                    return;

                BuildGeneratedAssets();
            }
            catch (Exception exception)
            {
                Debug.LogError("EOTR generated-art prefab build failed: " + exception);
            }
        }

        private static bool AreAllGeneratedModelsImported()
        {
            string[] forms =
            {
                "RiftAwakening", "WildheartAscension", "AstralAscendant", "RiftSovereign"
            };
            foreach (string form in forms)
            {
                if (LoadModel(HeroModelPath(form)) == null)
                    return false;
            }

            for (int index = 0; index < 3; index++)
            {
                string path = EnvironmentModelPath(index);
                if (LoadModel(path) == null)
                    return false;
            }

            if (LoadModel(TerrainCollisionModelPath) == null)
                return false;

            return true;
        }

        private static void BuildHeroPrefab(string form)
        {
            string modelPath = HeroModelPath(form);
            GameObject modelAsset = LoadModel(modelPath);
            if (modelAsset == null)
                throw new FileNotFoundException("Missing imported Blender hero FBX: " + modelPath);

            SkinnedMeshRenderer[] renderers =
                modelAsset.GetComponentsInChildren<SkinnedMeshRenderer>(true);
            if (renderers.Length == 0)
                throw new InvalidDataException("Hero FBX has no skinned renderers: " + modelPath);

            foreach (SkinnedMeshRenderer renderer in renderers)
            {
                if (renderer.sharedMesh == null || renderer.rootBone == null ||
                    renderer.bones == null || renderer.bones.Length < 18)
                    throw new InvalidDataException(
                        "Hero FBX has an invalid skin/root bone binding: " + modelPath +
                        " (" + renderer.name + ")");
            }

            AnimationClip[] clips = AssetDatabase.LoadAllAssetsAtPath(modelPath)
                .OfType<AnimationClip>()
                .Where(clip => clip != null && clip.length > 0.01f &&
                               !clip.name.StartsWith("__preview__", StringComparison.Ordinal))
                .ToArray();

            string controllerPath = ControllerRoot + "/EOTR_" + form + ".controller";
            AnimatorController controller = BuildAnimatorController(form, controllerPath, clips);

            Avatar avatar = AssetDatabase.LoadAllAssetsAtPath(modelPath)
                .OfType<Avatar>()
                .FirstOrDefault(candidate => candidate != null && candidate.isValid);
            if (avatar == null)
                throw new InvalidDataException(
                    "Hero FBX did not produce a valid Generic Avatar: " + modelPath);

            GameObject root = new GameObject("EOTR_Hero_" + form);
            try
            {
                GameObject model = UnityEngine.Object.Instantiate(modelAsset);
                model.name = "Visual_" + form;
                model.transform.SetParent(root.transform, false);

                Animator animator = model.GetComponentInChildren<Animator>(true);
                if (animator == null)
                    animator = model.AddComponent<Animator>();

                if (avatar != null)
                    animator.avatar = avatar;
                animator.runtimeAnimatorController = controller;
                animator.applyRootMotion = false;
                animator.cullingMode = AnimatorCullingMode.CullUpdateTransforms;

                root.transform.position = Vector3.zero;
                root.transform.rotation = Quaternion.identity;
                root.transform.localScale = Vector3.one;

                string prefabPath = PrefabRoot + "/EOTR_Hero_" + form + ".prefab";
                PrefabUtility.SaveAsPrefabAsset(root, prefabPath);
            }
            finally
            {
                UnityEngine.Object.DestroyImmediate(root);
            }
        }

        private static AnimatorController BuildAnimatorController(
            string form, string controllerPath, AnimationClip[] clips)
        {
            string signatureName = form switch
            {
                "WildheartAscension" => "Finisher_Wildheart",
                "AstralAscendant" => "Technique_CelestialSpear",
                "RiftSovereign" => "Ultimate_VoidImpact",
                _ => "Technique_RiftBlast"
            };
            string[] requiredClips =
            {
                "Idle", "Walk", "Run", "Attack_Light", "Attack_Heavy",
                "Dodge", "Transform", "Transform_End", "Block", "Parry",
                "HitReact", "Jump", "Fall", "Land", "Interact", "Cast",
                "Victory", "Defeat", signatureName
            };
            List<string> missingClips = requiredClips
                .Where(name => FindClip(clips, name) == null)
                .ToList();
            if (missingClips.Count > 0)
                throw new InvalidDataException(
                    "Blender FBX is missing required clips for " + form + ": " +
                    string.Join(", ", missingClips) + ". Imported: " +
                    string.Join(", ", clips.Select(clip => clip.name)));

            AnimationClip idleClip = FindClip(clips, "Idle");
            AnimationClip walkClip = FindClip(clips, "Walk");
            AnimationClip runClip = FindClip(clips, "Run");

            if (AssetDatabase.LoadAssetAtPath<AnimatorController>(controllerPath) != null)
                AssetDatabase.DeleteAsset(controllerPath);

            AnimatorController controller =
                AnimatorController.CreateAnimatorControllerAtPath(controllerPath);
            controller.AddParameter("MoveSpeed", AnimatorControllerParameterType.Float);
            controller.AddParameter("Block", AnimatorControllerParameterType.Bool);
            controller.AddParameter("Falling", AnimatorControllerParameterType.Bool);
            controller.AddParameter("AttackLight", AnimatorControllerParameterType.Trigger);
            controller.AddParameter("AttackHeavy", AnimatorControllerParameterType.Trigger);
            controller.AddParameter("Dodge", AnimatorControllerParameterType.Trigger);
            controller.AddParameter("Parry", AnimatorControllerParameterType.Trigger);
            controller.AddParameter("HitReact", AnimatorControllerParameterType.Trigger);
            controller.AddParameter("Jump", AnimatorControllerParameterType.Trigger);
            controller.AddParameter("Land", AnimatorControllerParameterType.Trigger);
            controller.AddParameter("Interact", AnimatorControllerParameterType.Trigger);
            controller.AddParameter("Cast", AnimatorControllerParameterType.Trigger);
            controller.AddParameter("Victory", AnimatorControllerParameterType.Trigger);
            controller.AddParameter("Defeat", AnimatorControllerParameterType.Trigger);
            controller.AddParameter("Transform", AnimatorControllerParameterType.Trigger);
            controller.AddParameter("TransformEnd", AnimatorControllerParameterType.Trigger);
            controller.AddParameter("Signature", AnimatorControllerParameterType.Trigger);

            AnimatorStateMachine machine = controller.layers[0].stateMachine;
            BlendTree locomotion = new BlendTree
            {
                name = "EOTR_" + form + "_Locomotion",
                blendType = BlendTreeType.Simple1D,
                blendParameter = "MoveSpeed",
                useAutomaticThresholds = false
            };
            locomotion.AddChild(idleClip, 0f);
            locomotion.AddChild(walkClip, 0.45f);
            locomotion.AddChild(runClip, 1f);
            AssetDatabase.AddObjectToAsset(locomotion, controller);

            AnimatorState locomotionState = machine.AddState("Locomotion");
            locomotionState.motion = locomotion;
            machine.defaultState = locomotionState;

            AddTriggeredState(machine, locomotionState, clips, "Attack_Light", "AttackLight");
            AddTriggeredState(machine, locomotionState, clips, "Attack_Heavy", "AttackHeavy");
            AddTriggeredState(machine, locomotionState, clips, "Dodge", "Dodge");
            AddTriggeredState(machine, locomotionState, clips, "Parry", "Parry");
            AddTriggeredState(machine, locomotionState, clips, "HitReact", "HitReact");
            AddTriggeredState(machine, locomotionState, clips, "Jump", "Jump");
            AddTriggeredState(machine, locomotionState, clips, "Land", "Land");
            AddTriggeredState(machine, locomotionState, clips, "Interact", "Interact");
            AddTriggeredState(machine, locomotionState, clips, "Cast", "Cast");
            AddTriggeredState(machine, locomotionState, clips, "Victory", "Victory");
            AddTriggeredState(machine, locomotionState, clips, "Defeat", "Defeat", false);
            AddBooleanState(machine, locomotionState, clips, "Block", "Block");
            AddBooleanState(machine, locomotionState, clips, "Fall", "Falling");
            AddTriggeredState(machine, locomotionState, clips, "Transform", "Transform");
            AddTriggeredState(machine, locomotionState, clips, "Transform_End", "TransformEnd");
            AddTriggeredState(machine, locomotionState, clips, signatureName, "Signature");

            EditorUtility.SetDirty(controller);
            return controller;
        }

        private static void AddTriggeredState(
            AnimatorStateMachine machine,
            AnimatorState locomotionState,
            AnimationClip[] clips,
            string clipName,
            string triggerName,
            bool returnToLocomotion = true)
        {
            AnimationClip clip = FindClip(clips, clipName);
            if (clip == null)
                throw new InvalidDataException(
                    "EOTR Blender FBX is missing required animation clip: " + clipName);

            AnimatorState state = machine.AddState(clipName);
            state.motion = clip;

            AnimatorStateTransition enter = machine.AddAnyStateTransition(state);
            enter.AddCondition(AnimatorConditionMode.If, 0f, triggerName);
            enter.hasExitTime = false;
            enter.duration = 0.07f;
            enter.canTransitionToSelf = false;

            if (returnToLocomotion)
            {
                AnimatorStateTransition exit = state.AddTransition(locomotionState);
                exit.hasExitTime = true;
                exit.exitTime = 0.93f;
                exit.duration = 0.09f;
                exit.canTransitionToSelf = false;
            }
        }

        private static void AddBooleanState(
            AnimatorStateMachine machine,
            AnimatorState locomotionState,
            AnimationClip[] clips,
            string clipName,
            string parameterName)
        {
            AnimationClip clip = FindClip(clips, clipName);
            if (clip == null)
                throw new InvalidDataException(
                    "EOTR Blender FBX is missing required boolean animation clip: " + clipName);

            AnimatorState state = machine.AddState(clipName);
            state.motion = clip;

            AnimatorStateTransition enter = machine.AddAnyStateTransition(state);
            enter.AddCondition(AnimatorConditionMode.If, 0f, parameterName);
            enter.hasExitTime = false;
            enter.duration = 0.08f;
            enter.canTransitionToSelf = false;

            AnimatorStateTransition exit = state.AddTransition(locomotionState);
            exit.AddCondition(AnimatorConditionMode.IfNot, 0f, parameterName);
            exit.hasExitTime = false;
            exit.duration = 0.10f;
            exit.canTransitionToSelf = false;
        }

        private static AnimationClip FindClip(AnimationClip[] clips, string expectedName)
        {
            return clips.FirstOrDefault(clip =>
                string.Equals(clip.name, expectedName, StringComparison.OrdinalIgnoreCase) ||
                clip.name.EndsWith("|" + expectedName, StringComparison.OrdinalIgnoreCase) ||
                clip.name.EndsWith("_" + expectedName, StringComparison.OrdinalIgnoreCase));
        }

        private static void BuildVerdantReachLodPrefab()
        {
            GameObject[] modelAssets = new GameObject[3];
            for (int index = 0; index < modelAssets.Length; index++)
            {
                modelAssets[index] = LoadModel(EnvironmentModelPath(index));
                if (modelAssets[index] == null)
                    throw new FileNotFoundException(
                        "Missing Verdant Reach LOD FBX: " + EnvironmentModelPath(index));
            }

            GameObject terrainCollisionAsset = LoadModel(TerrainCollisionModelPath);
            if (terrainCollisionAsset == null)
                throw new FileNotFoundException(
                    "Missing dedicated Verdant Reach terrain collider: " + TerrainCollisionModelPath);

            GameObject root = new GameObject("EOTR_VerdantReach_Environment_LOD");
            try
            {
                List<Renderer[]> lodRenderers = new List<Renderer[]>();
                string[] lodNames = { "LOD0_High", "LOD1_Mid", "LOD2_Far" };
                for (int index = 0; index < modelAssets.Length; index++)
                {
                    GameObject model = UnityEngine.Object.Instantiate(modelAssets[index]);
                    model.name = lodNames[index];
                    model.transform.SetParent(root.transform, false);
                    Renderer[] renderers = model.GetComponentsInChildren<Renderer>(true);
                    if (renderers.Length == 0)
                        throw new InvalidDataException(lodNames[index] + " contains no renderer.");
                    lodRenderers.Add(renderers);
                }

                LODGroup group = root.AddComponent<LODGroup>();
                group.fadeMode = LODFadeMode.None;
                group.SetLODs(new[]
                {
                    new LOD(0.55f, lodRenderers[0]),
                    new LOD(0.22f, lodRenderers[1]),
                    new LOD(0.02f, lodRenderers[2])
                });
                GameObject collisionModel = UnityEngine.Object.Instantiate(terrainCollisionAsset);
                collisionModel.name = "TerrainCollision_Only";
                collisionModel.transform.SetParent(root.transform, false);
                Renderer[] collisionRenderers = collisionModel.GetComponentsInChildren<Renderer>(true);
                for (int index = 0; index < collisionRenderers.Length; index++)
                    collisionRenderers[index].enabled = false;

                MeshCollider[] terrainColliders =
                    collisionModel.GetComponentsInChildren<MeshCollider>(true);
                if (terrainColliders.Length == 0)
                    throw new InvalidDataException(
                        "Terrain collision FBX did not import a MeshCollider: " + TerrainCollisionModelPath);
                for (int index = 0; index < terrainColliders.Length; index++)
                {
                    terrainColliders[index].convex = false;
                    terrainColliders[index].enabled = true;
                }

                group.RecalculateBounds();
                group.enabled = true;

                GameObjectUtility.SetStaticEditorFlags(root,
                    StaticEditorFlags.BatchingStatic |
                    StaticEditorFlags.OccludeeStatic |
                    StaticEditorFlags.ContributeGI);

                string prefabPath = PrefabRoot + "/EOTR_VerdantReach_Environment.prefab";
                PrefabUtility.SaveAsPrefabAsset(root, prefabPath);
            }
            finally
            {
                UnityEngine.Object.DestroyImmediate(root);
            }
        }

        private static GameObject LoadModel(string path)
        {
            return AssetDatabase.LoadAssetAtPath<GameObject>(path);
        }

        private static string HeroModelPath(string form)
        {
            return GeneratedRoot + "Characters/EOTR_Hero_" + form + ".fbx";
        }

        private static string EnvironmentModelPath(int index)
        {
            string lod = index switch { 0 => "LOD0", 1 => "LOD1", _ => "LOD2" };
            return GeneratedRoot + "Environment/EOTR_VerdantReach_Environment_" + lod + ".fbx";
        }

        private static void EnsureFolder(string path)
        {
            if (AssetDatabase.IsValidFolder(path))
                return;

            string parent = Path.GetDirectoryName(path)?.Replace("\\", "/");
            string name = Path.GetFileName(path);
            if (string.IsNullOrEmpty(parent) || string.IsNullOrEmpty(name))
                throw new DirectoryNotFoundException("Could not resolve asset folder: " + path);
            if (!AssetDatabase.IsValidFolder(parent))
                EnsureFolder(parent);

            if (!AssetDatabase.IsValidFolder(path))
            {
                string guid = AssetDatabase.CreateFolder(parent, name);
                if (string.IsNullOrEmpty(guid) || !AssetDatabase.IsValidFolder(path))
                    throw new IOException("Unity failed to create generated-art folder: " + path);
            }
        }
    }
}
