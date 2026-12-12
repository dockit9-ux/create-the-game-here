using System;
using System.Collections.Generic;
using System.IO;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;
using EchoesOfTheRift.World;
using EchoesOfTheRift.AI;
using EchoesOfTheRift.Art;
using EchoesOfTheRift.Inventory;
using EchoesOfTheRift.Bosses;
using EchoesOfTheRift.Combat;
using EchoesOfTheRift.NPCs;
using EchoesOfTheRift.Crafting;
using EchoesOfTheRift.Shops;

namespace EchoesOfTheRift.Editor
{
    public static class RegionGrayboxSceneBuilder
    {
        private const string SceneFolder = "Assets/EchoesOfTheRift/Scenes/Regions";
        private const string MaterialFolder = "Assets/EchoesOfTheRift/Data/Materials";
        private const string GeneratedForestPrefabPath =
            "Assets/EchoesOfTheRift/Prefabs/Generated/EOTR_VerdantReach_Environment.prefab";
        private const string GeneratedMarkerPrefix = "__EOTR_REGION_RECIPE__:";
        // Bump this value whenever the authored graybox recipe changes.
        private const string GeneratedRecipeVersion = "2026.12.11.4";

        /// <summary>
        /// Generates missing regional placeholder scenes without UI prompts for Unity Build Automation.
        /// This deliberately creates graybox content, not final production art.
        /// </summary>
        public static void EnsureGeneratedForCloudBuild()
        {
            EnsureFolder(SceneFolder);
            EnsureFolder(MaterialFolder);

            WorldRegionDefinition[] regions = GameDataBootstrapper.LoadAllRegions();
            BossDefinition[] bosses = GameDataBootstrapper.LoadAllBosses();
            WorldMapLocationDefinition[] mapLocations = GameDataBootstrapper.LoadMapLocations();
            NPCDefinition[] storyNpcs = GameDataBootstrapper.LoadStoryNPCs();
            InventoryItemDefinition[] items = GameDataBootstrapper.LoadStarterItems();

            if (regions == null || regions.Length != 5)
                throw new InvalidOperationException("Cloud preparation expected exactly five configured world regions.");
            if (bosses == null || bosses.Length < 5)
                throw new InvalidOperationException("Cloud preparation expected at least five regional boss definitions.");
            if (items == null || items.Length < 9)
                throw new InvalidOperationException("Cloud preparation expected the complete regional resource catalogue.");

            var buildScenes = new List<EditorBuildSettingsScene>();
            var seenPaths = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
            EditorBuildSettingsScene[] currentScenes = EditorBuildSettings.scenes ?? Array.Empty<EditorBuildSettingsScene>();
            for (int index = 0; index < currentScenes.Length; index++)
            {
                EditorBuildSettingsScene current = currentScenes[index];
                if (string.IsNullOrWhiteSpace(current.path) ||
                    current.path.IndexOf("/Regions/", StringComparison.OrdinalIgnoreCase) >= 0 ||
                    !seenPaths.Add(current.path))
                    continue;
                buildScenes.Add(new EditorBuildSettingsScene(current.path, current.enabled));
            }

            for (int index = 0; index < regions.Length; index++)
            {
                WorldRegionDefinition region = regions[index];
                if (region == null || string.IsNullOrWhiteSpace(region.SceneName))
                    throw new InvalidOperationException("A configured world region is missing its scene name.");

                string path = SceneFolder + "/" + region.SceneName + ".unity";
                if (NeedsRegionSceneBuild(path))
                    BuildRegion(region, path, regions, bosses, mapLocations, storyNpcs, items);

                if (!File.Exists(path))
                    throw new InvalidOperationException("Unity did not create the expected regional scene: " + path);

                if (seenPaths.Add(path))
                    buildScenes.Add(new EditorBuildSettingsScene(path, true));
                else
                {
                    for (int sceneIndex = 0; sceneIndex < buildScenes.Count; sceneIndex++)
                        if (string.Equals(buildScenes[sceneIndex].path, path, StringComparison.OrdinalIgnoreCase))
                        {
                            buildScenes[sceneIndex] = new EditorBuildSettingsScene(path, true);
                            break;
                        }
                }
            }

            EditorBuildSettings.scenes = buildScenes.ToArray();
            AssetDatabase.SaveAssets();
            AssetDatabase.Refresh();
        }

        [MenuItem("Echoes of the Rift/Generate Five Region Graybox Scenes")]
        private static void GenerateAll()
        {
            if (!EditorUtility.DisplayDialog("Generate region test scenes",
                "Creates five editable placeholder region scenes and adds them to Build Settings. Save other open work first. These are graybox maps, not final art.",
                "Generate scenes", "Cancel")) return;

            EnsureGeneratedForCloudBuild();
            Debug.Log("Created or verified five separate region graybox scenes. Replace placeholder geometry with production content before release.");
        }

        private static bool NeedsRegionSceneBuild(string scenePath)
        {
            if (!File.Exists(scenePath)) return true;

            Scene existingScene = EditorSceneManager.OpenScene(scenePath, OpenSceneMode.Additive);
            bool hasOurMarker = false;
            bool hasCurrentVersion = false;
            GameObject[] roots = existingScene.GetRootGameObjects();
            for (int index = 0; index < roots.Length; index++)
            {
                string rootName = roots[index] != null ? roots[index].name : string.Empty;
                if (!rootName.StartsWith(GeneratedMarkerPrefix, StringComparison.Ordinal))
                    continue;

                hasOurMarker = true;
                if (string.Equals(rootName,
                    GeneratedMarkerPrefix + GeneratedRecipeVersion, StringComparison.Ordinal))
                    hasCurrentVersion = true;
            }

            EditorSceneManager.CloseScene(existingScene, true);
            // Never replace a hand-authored scene. Only scenes carrying our marker are eligible
            // for automatic regeneration when their recipe version changes.
            return hasOurMarker && !hasCurrentVersion;
        }

        private static void BuildRegion(WorldRegionDefinition region, string scenePath,
            WorldRegionDefinition[] allRegions, BossDefinition[] bosses,
            WorldMapLocationDefinition[] mapLocations, NPCDefinition[] storyNpcs,
            InventoryItemDefinition[] items)
        {
            var scene = EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);
            new GameObject(GeneratedMarkerPrefix + GeneratedRecipeVersion);
            RenderSettings.fog = true;
            RenderSettings.fogColor = region.FogColor;
            RenderSettings.fogDensity = region.FogDensity;
            RenderSettings.ambientLight = region.AmbientColor;

            Material ground = RegionMaterial(region.RegionId + "_Ground", GroundColor(region.Kind));
            Material stone = RegionMaterial(region.RegionId + "_Stone", StoneColor(region.Kind));
            Material accent = RegionMaterial(region.RegionId + "_Accent", AccentColor(region.Kind));
            Material flora = RegionMaterial(region.RegionId + "_Flora", FloraColor(region.Kind));

            bool hasGeneratedForest = InstantiateGeneratedForestEnvironment(region);
            if (!hasGeneratedForest)
            {
                Prop(PrimitiveType.Plane, "Region Ground - Placeholder", Vector3.zero,
                    new Vector3(18f, 1f, 18f), ground);
                BuildLandmarks(region, stone, accent, flora);
            }
            Material deep = RegionMaterial(region.RegionId + "_Deep", new Color(0.035f, 0.025f, 0.045f));
            CreateRegionMapContent(region, mapLocations, storyNpcs, accent, stone, deep, flora);
            CreateRegionalEncounters(region);
            CreateRegionalHazard(region, accent);
            CreateRegionalResources(region, items, accent, flora);
            CreateRegionalDeposit(region, items, stone);
            WorldRegionDefinition nextRegion = NextRegion(region, allRegions);
            if (nextRegion != null) CreateGate(nextRegion);
            BossDefinition regionalBoss = FindBoss(region.RegionId, bosses);
            if (regionalBoss != null)
            {
                CreateBossArena(region, stone, accent);
                CreateBoss(regionalBoss);
            }

            var spawn = new GameObject("Region Spawn Point");
            spawn.transform.position = new Vector3(0f, 0.15f, -4f);
            spawn.AddComponent<RegionSpawnPoint>().Configure(region.RegionId);

            GameObject sunObject = new GameObject("Region Directional Light");
            Light sun = sunObject.AddComponent<Light>();
            sun.type = LightType.Directional;
            sun.intensity = 1.1f;
            sunObject.transform.rotation = Quaternion.Euler(48f, -32f, 0f);
            WorldAtmosphereController atmosphere = sunObject.AddComponent<WorldAtmosphereController>();
            atmosphere.Configure(sun, region);
            ParticleSystem weatherParticles = CreateRegionalWeatherParticles(region);
            if (weatherParticles != null)
            {
                atmosphere.ConfigureWeatherParticles(new[]
                {
                    new WeatherParticleBinding
                    {
                        weather = region.DefaultWeather,
                        particles = weatherParticles
                    }
                });
            }

            if (!EditorSceneManager.SaveScene(scene, scenePath))
                throw new System.InvalidOperationException("Could not save region scene: " + scenePath);
        }

        private static bool InstantiateGeneratedForestEnvironment(WorldRegionDefinition region)
        {
            if (region == null || region.Kind != RegionKind.EnchantedForest)
                return false;

            GameObject prefab =
                AssetDatabase.LoadAssetAtPath<GameObject>(GeneratedForestPrefabPath);
            if (prefab == null)
            {
                Debug.LogWarning(
                    "Generated Verdant Reach environment prefab is not available yet. " +
                    "Keeping the labeled graybox forest until Blender FBX import completes.");
                return false;
            }

            GameObject instance = PrefabUtility.InstantiatePrefab(prefab) as GameObject;
            if (instance == null)
                throw new InvalidOperationException(
                    "Unity could not instantiate the generated Verdant Reach environment prefab.");

            instance.name = "Verdant Reach - Generated Blender Environment";
            instance.transform.position = Vector3.zero;
            instance.transform.rotation = Quaternion.identity;
            instance.transform.localScale = Vector3.one;
            return true;
        }

        private static void BuildLandmarks(WorldRegionDefinition region, Material stone, Material accent, Material flora)
        {
            switch (region.Kind)
            {
                case RegionKind.EnchantedForest:
                    Tree(new Vector3(-6f, 0f, 3f), 4.3f, stone, flora);
                    Tree(new Vector3(6f, 0f, 4f), 5.2f, stone, flora);
                    Tree(new Vector3(-7f, 0f, 11f), 4.5f, stone, flora);
                    Tree(new Vector3(7f, 0f, 12f), 4.8f, stone, flora);
                    Prop(PrimitiveType.Cube, "Ancient Bridge Placeholder", new Vector3(0f, 0.45f, 9f), new Vector3(6f, 0.45f, 1.6f), stone);
                    Pillars(new Vector3(-5f, 0f, 15f), 2.4f, stone);
                    Pillars(new Vector3(5f, 0f, 15f), 2.4f, stone);
                    Prop(PrimitiveType.Cube, "River Channel Placeholder", new Vector3(0f, 0.04f, 1f), new Vector3(2f, 0.05f, 18f), accent);
                    break;
                case RegionKind.VolcanicWastes:
                    Prop(PrimitiveType.Cylinder, "Basalt Volcano Placeholder", new Vector3(-5f, 2.3f, 10f), new Vector3(3f, 5f, 3f), stone);
                    Prop(PrimitiveType.Cylinder, "Obsidian Crag Placeholder", new Vector3(6f, 1.7f, 12f), new Vector3(2.8f, 3.6f, 2.8f), stone);
                    Prop(PrimitiveType.Cube, "Lava Flow Placeholder", new Vector3(0f, 0.05f, 7f), new Vector3(2.2f, 0.08f, 18f), accent);
                    Pillars(new Vector3(-8f, 0f, 2f), 3f, stone);
                    Pillars(new Vector3(8f, 0f, 2f), 3f, stone);
                    Prop(PrimitiveType.Cube, "Ember Fortress Wall Placeholder", new Vector3(0f, 1.7f, 17f), new Vector3(12f, 3.4f, 0.7f), stone);
                    break;
                case RegionKind.FrozenHighlands:
                    Prop(PrimitiveType.Cylinder, "Glacial Peak West Placeholder", new Vector3(-6f, 3.3f, 10f), new Vector3(4f, 6.5f, 4f), stone);
                    Prop(PrimitiveType.Cylinder, "Glacial Peak East Placeholder", new Vector3(6f, 3.8f, 13f), new Vector3(4.5f, 7.5f, 4.5f), stone);
                    Prop(PrimitiveType.Cube, "Frozen Lake Placeholder", new Vector3(0f, 0.03f, 6f), new Vector3(7f, 0.06f, 8f), accent);
                    Tree(new Vector3(-8f, 0f, 2f), 3.8f, stone, flora);
                    Tree(new Vector3(8f, 0f, 3f), 3.8f, stone, flora);
                    Pillars(new Vector3(0f, 0f, 16f), 2.7f, stone);
                    break;
                case RegionKind.CursedSwamp:
                    Prop(PrimitiveType.Cube, "Toxic Pool West Placeholder", new Vector3(-4.5f, 0.02f, 6f), new Vector3(5f, 0.05f, 6f), accent);
                    Prop(PrimitiveType.Cube, "Toxic Pool East Placeholder", new Vector3(4.5f, 0.02f, 12f), new Vector3(5f, 0.05f, 6f), accent);
                    Tree(new Vector3(-7f, 0f, 3f), 4f, stone, flora);
                    Tree(new Vector3(7f, 0f, 4f), 4.5f, stone, flora);
                    Tree(new Vector3(0f, 0f, 15f), 4.4f, stone, flora);
                    Pillars(new Vector3(-2f, 0f, 17f), 2.1f, stone);
                    Prop(PrimitiveType.Sphere, "Swamp Growth Placeholder", new Vector3(5f, 1f, 2f), Vector3.one * 1.4f, flora);
                    break;
                case RegionKind.RiftCitadel:
                    Prop(PrimitiveType.Cube, "Citadel Rear Wall Placeholder", new Vector3(0f, 3f, 17f), new Vector3(16f, 6f, 1f), stone);
                    Pillars(new Vector3(-7f, 0f, 5f), 5f, stone);
                    Pillars(new Vector3(7f, 0f, 5f), 5f, stone);
                    Prop(PrimitiveType.Sphere, "Rift Core Placeholder", new Vector3(0f, 4f, 12f), Vector3.one * 2.6f, accent);
                    Prop(PrimitiveType.Cube, "Citadel Platform Placeholder", new Vector3(0f, 0.22f, 10f), new Vector3(10f, 0.4f, 10f), flora);
                    Prop(PrimitiveType.Cube, "Final Gate Placeholder", new Vector3(0f, 2.8f, 18f), new Vector3(5f, 5.6f, 0.7f), accent);
                    break;
            }
        }

        private static void CreateRegionMapContent(WorldRegionDefinition region,
            WorldMapLocationDefinition[] locations, NPCDefinition[] storyNpcs,
            Material shrineMaterial, Material stone, Material deep, Material flora)
        {
            if (locations == null) return;
            for (int index = 0; index < locations.Length; index++)
            {
                WorldMapLocationDefinition location = locations[index];
                if (location == null || location.RegionId != region.RegionId) continue;
                if (location.Kind == MapLocationKind.Shrine)
                    CreateShrine(location, shrineMaterial);
                else
                {
                    if (location.Kind == MapLocationKind.Village)
                        CreateVillageSettlement(location, stone, shrineMaterial, flora, storyNpcs);
                    if (location.Kind == MapLocationKind.Cave ||
                        location.Kind == MapLocationKind.Dungeon ||
                        location.Kind == MapLocationKind.Secret)
                        CreatePointOfInterest(location, stone, shrineMaterial, deep, flora);
                    CreateDiscoveryMarker(location);
                }
            }

            CreateRegionalQuestGivers(region, storyNpcs);
        }

        private static void CreateShrine(WorldMapLocationDefinition location, Material material)
        {
            GameObject shrine = GameObject.CreatePrimitive(PrimitiveType.Cylinder);
            shrine.name = "Ancient Shrine - " + location.DisplayNameEnglish;
            shrine.transform.position = location.WorldPosition;
            shrine.transform.localScale = new Vector3(0.9f, 0.24f, 0.9f);
            Renderer renderer = shrine.GetComponent<Renderer>();
            if (renderer != null && material != null) renderer.sharedMaterial = material;
            shrine.AddComponent<WorldShrineInteractable>();
            WorldShrineInteractable interactable = shrine.GetComponent<WorldShrineInteractable>();
            interactable.Configure(location, null);

            GameObject crystal = GameObject.CreatePrimitive(PrimitiveType.Sphere);
            crystal.name = "Shrine Rift Crystal";
            crystal.transform.SetParent(shrine.transform, false);
            crystal.transform.localPosition = new Vector3(0f, 1.15f, 0f);
            crystal.transform.localScale = Vector3.one * 0.48f;
            Collider crystalCollider = crystal.GetComponent<Collider>();
            if (crystalCollider != null) crystalCollider.enabled = false;

            CreateDiscoveryMarker(location);
        }

        private static void CreateDiscoveryMarker(WorldMapLocationDefinition location)
        {
            GameObject marker = new GameObject("Map Discovery Trigger - " + location.LocationId);
            marker.transform.position = location.WorldPosition;
            SphereCollider trigger = marker.AddComponent<SphereCollider>();
            trigger.isTrigger = true;
            trigger.radius = location.Kind == MapLocationKind.Shrine ? 3.4f : 2.7f;
            marker.AddComponent<WorldMapDiscoveryTrigger>().Configure(location, null);
        }

        private static GameObject CreateStoryNpc(Vector3 position, NPCDefinition definition)
        {
            GameObject npc = GameObject.CreatePrimitive(PrimitiveType.Capsule);
            npc.name = definition.DisplayName;
            position.y += 0.95f;
            npc.transform.position = position;
            npc.transform.localScale = new Vector3(0.78f, 0.95f, 0.78f);
            npc.AddComponent<NPCInteractable>().Configure(definition);
            return npc;
        }

        private static BossDefinition FindBoss(string regionId, BossDefinition[] bosses)
        {
            if (bosses == null) return null;
            for (int index = 0; index < bosses.Length; index++)
                if (bosses[index] != null && bosses[index].RegionId == regionId) return bosses[index];
            return null;
        }

        private static void CreateBoss(BossDefinition definition)
        {
            GameObject boss = new GameObject("Boss - " + definition.DisplayNameArabic + " - Graybox");
            boss.transform.position = new Vector3(7f, 0f, 7f);
            GameObject body = GameObject.CreatePrimitive(PrimitiveType.Capsule);
            body.name = "Boss Body Placeholder";
            body.transform.SetParent(boss.transform, false);
            body.transform.localPosition = new Vector3(0f, 1.45f, 0f);
            body.transform.localScale = new Vector3(1.7f, 1.5f, 1.7f);
            GameObject core = GameObject.CreatePrimitive(PrimitiveType.Sphere);
            core.name = "Boss Rift Core Placeholder";
            core.transform.SetParent(boss.transform, false);
            core.transform.localPosition = new Vector3(0f, 3.4f, 0.25f);
            core.transform.localScale = Vector3.one * 0.9f;
            Collider bodyCollider = body.GetComponent<Collider>();
            Collider coreCollider = core.GetComponent<Collider>();
            if (bodyCollider != null) bodyCollider.enabled = false;
            if (coreCollider != null) coreCollider.enabled = false;
            CharacterController controller = boss.AddComponent<CharacterController>();
            controller.height = 3.5f;
            controller.radius = 0.85f;
            controller.center = new Vector3(0f, 1.75f, 0f);
            boss.AddComponent<CombatHealth>();
            boss.AddComponent<BossBrain>().Configure(definition);
        }

        private static WorldRegionDefinition NextRegion(WorldRegionDefinition current,
            WorldRegionDefinition[] allRegions)
        {
            if (allRegions == null || allRegions.Length == 0) return null;
            int currentIndex = -1;
            for (int index = 0; index < allRegions.Length; index++)
                if (allRegions[index] == current ||
                    (allRegions[index] != null && allRegions[index].RegionId == current.RegionId))
                    currentIndex = index;
            if (currentIndex < 0) return null;
            return allRegions[(currentIndex + 1) % allRegions.Length];
        }

        private static void CreateGate(WorldRegionDefinition destination)
        {
            GameObject gate = GameObject.CreatePrimitive(PrimitiveType.Cube);
            gate.name = "Region Gate - " + destination.DisplayNameArabic;
            gate.transform.position = new Vector3(0f, 1.35f, 13.5f);
            gate.transform.localScale = new Vector3(2.4f, 2.8f, 0.45f);
            gate.AddComponent<WorldRegionGate>().Configure(destination);
        }

        private static void Tree(Vector3 p, float h, Material trunk, Material leaves)
        {
            Prop(PrimitiveType.Cylinder, "Placeholder Tree Trunk", p + Vector3.up * (h * 0.45f),
                new Vector3(0.35f, h * 0.45f, 0.35f), trunk);
            Prop(PrimitiveType.Sphere, "Placeholder Tree Canopy", p + Vector3.up * h,
                new Vector3(h * 0.72f, h * 0.8f, h * 0.72f), leaves);
        }

        private static void Pillars(Vector3 start, float height, Material material)
        {
            for (int i = 0; i < 3; i++)
                Prop(PrimitiveType.Cube, "Ruin Pillar Placeholder",
                    start + new Vector3(i * 2.2f, height * 0.5f, 0f),
                    new Vector3(0.8f, height, 0.8f), material);
        }

        private static void Prop(PrimitiveType type, string name, Vector3 position, Vector3 scale, Material material)
        {
            GameObject prop = GameObject.CreatePrimitive(type);
            prop.name = name;
            prop.transform.position = position;
            prop.transform.localScale = scale;
            Renderer renderer = prop.GetComponent<Renderer>();
            if (renderer != null && material != null) renderer.sharedMaterial = material;
        }

        private static Material RegionMaterial(string id, Color color)
        {
            string path = MaterialFolder + "/Region_" + id + ".mat";
            Material material = AssetDatabase.LoadAssetAtPath<Material>(path);
            if (material == null)
            {
                Shader shader = Shader.Find("Universal Render Pipeline/Lit");
                if (shader == null) shader = Shader.Find("Standard");
                if (shader == null) throw new System.InvalidOperationException("No supported scene shader found.");
                material = new Material(shader);
                AssetDatabase.CreateAsset(material, path);
            }
            material.color = color;
            EditorUtility.SetDirty(material);
            return material;
        }

        private static Color GroundColor(RegionKind kind)
        {
            switch (kind)
            {
                case RegionKind.EnchantedForest: return new Color(0.20f, 0.29f, 0.18f);
                case RegionKind.VolcanicWastes: return new Color(0.10f, 0.09f, 0.09f);
                case RegionKind.FrozenHighlands: return new Color(0.64f, 0.72f, 0.78f);
                case RegionKind.CursedSwamp: return new Color(0.16f, 0.19f, 0.13f);
                default: return new Color(0.09f, 0.07f, 0.13f);
            }
        }

        private static Color StoneColor(RegionKind kind)
        {
            switch (kind)
            {
                case RegionKind.VolcanicWastes: return new Color(0.18f, 0.10f, 0.09f);
                case RegionKind.FrozenHighlands: return new Color(0.53f, 0.65f, 0.75f);
                case RegionKind.CursedSwamp: return new Color(0.22f, 0.23f, 0.18f);
                case RegionKind.RiftCitadel: return new Color(0.15f, 0.13f, 0.19f);
                default: return new Color(0.34f, 0.35f, 0.32f);
            }
        }

        private static Color AccentColor(RegionKind kind)
        {
            switch (kind)
            {
                case RegionKind.VolcanicWastes: return new Color(0.94f, 0.18f, 0.035f);
                case RegionKind.FrozenHighlands: return new Color(0.24f, 0.70f, 0.94f);
                case RegionKind.CursedSwamp: return new Color(0.25f, 0.48f, 0.23f);
                case RegionKind.RiftCitadel: return new Color(0.72f, 0.12f, 0.95f);
                default: return new Color(0.18f, 0.56f, 0.78f);
            }
        }

        private static Color FloraColor(RegionKind kind)
        {
            switch (kind)
            {
                case RegionKind.FrozenHighlands: return new Color(0.12f, 0.25f, 0.31f);
                case RegionKind.CursedSwamp: return new Color(0.30f, 0.39f, 0.12f);
                case RegionKind.RiftCitadel: return new Color(0.26f, 0.14f, 0.34f);
                case RegionKind.VolcanicWastes: return new Color(0.23f, 0.11f, 0.08f);
                default: return new Color(0.10f, 0.38f, 0.18f);
            }
        }

        private static void EnsureFolder(string path)
        {
            string[] parts = path.Split('/');
            string current = parts[0];
            for (int index = 1; index < parts.Length; index++)
            {
                string next = current + "/" + parts[index];
                if (!AssetDatabase.IsValidFolder(next)) AssetDatabase.CreateFolder(current, parts[index]);
                current = next;
            }
        }
        private static void CreatePointOfInterest(WorldMapLocationDefinition location,
            Material stone, Material accent, Material deep, Material flora)
        {
            Vector3 ground = new Vector3(location.WorldPosition.x, 0f, location.WorldPosition.z);
            string label = location.DisplayNameEnglish;

            switch (location.Kind)
            {
                case MapLocationKind.Cave:
                    Prop(PrimitiveType.Cube, label + " Cave Left Rock - Placeholder",
                        ground + new Vector3(-1.35f, 1.15f, 0f),
                        new Vector3(0.7f, 2.3f, 1.5f), stone);
                    Prop(PrimitiveType.Cube, label + " Cave Right Rock - Placeholder",
                        ground + new Vector3(1.35f, 1.15f, 0f),
                        new Vector3(0.7f, 2.3f, 1.5f), stone);
                    Prop(PrimitiveType.Cube, label + " Cave Lintel - Placeholder",
                        ground + new Vector3(0f, 2.25f, 0f),
                        new Vector3(2.9f, 0.55f, 1.5f), stone);
                    Prop(PrimitiveType.Cube, label + " Cave Shadow - Placeholder",
                        ground + new Vector3(0f, 1.05f, 0.48f),
                        new Vector3(1.8f, 1.9f, 0.12f), deep);
                    Prop(PrimitiveType.Sphere, label + " Cave Rift Crystal - Placeholder",
                        ground + new Vector3(0f, 0.85f, 0.9f),
                        Vector3.one * 0.42f, accent);
                    break;

                case MapLocationKind.Dungeon:
                    Pillars(ground + new Vector3(-2.6f, 0f, -0.3f), 3f, stone);
                    Prop(PrimitiveType.Cube, label + " Sealed Door - Placeholder",
                        ground + new Vector3(1.2f, 1.35f, 0.55f),
                        new Vector3(2.2f, 2.7f, 0.32f), deep);
                    Prop(PrimitiveType.Cube, label + " Entrance Header - Placeholder",
                        ground + new Vector3(0f, 2.85f, 0.55f),
                        new Vector3(6.2f, 0.5f, 1f), stone);
                    Prop(PrimitiveType.Sphere, label + " Rift Seal - Placeholder",
                        ground + new Vector3(1.2f, 1.45f, 0.35f),
                        Vector3.one * 0.55f, accent);
                    break;

                case MapLocationKind.Secret:
                    Pillars(ground + new Vector3(-2.2f, 0f, -0.8f), 2.3f, stone);
                    Prop(PrimitiveType.Cylinder, label + " Secret Obelisk - Placeholder",
                        ground + new Vector3(0f, 1.2f, 0f),
                        new Vector3(0.55f, 1.2f, 0.55f), stone);
                    Prop(PrimitiveType.Sphere, label + " Secret Core - Placeholder",
                        ground + new Vector3(0f, 2.55f, 0f),
                        Vector3.one * 0.62f, accent);
                    Prop(PrimitiveType.Cube, label + " Secret Pedestal - Placeholder",
                        ground + new Vector3(0f, 0.35f, 0f),
                        new Vector3(2.1f, 0.7f, 2.1f), flora);
                    break;
            }
        }

        private static void CreateRegionalEncounters(WorldRegionDefinition region)
        {
            Color shell = new Color(0.09f, 0.065f, 0.12f);
            Color glow = new Color(0.45f, 0.12f, 0.78f);
            switch (region.Kind)
            {
                case RegionKind.EnchantedForest:
                    shell = new Color(0.07f, 0.14f, 0.09f);
                    glow = new Color(0.22f, 0.9f, 0.42f);
                    CreateEnemy(new Vector3(-6f, 0f, 8f), "Verdant Rift Stalker - Graybox",
                        EnemyArchetype.BasicMelee, shell, glow, Vector3.one, false);
                    CreateEnemy(new Vector3(-8f, 0f, 13f), "Rootbound Ambusher - Graybox",
                        EnemyArchetype.Ambush, shell, glow, new Vector3(0.92f, 1.05f, 0.9f), false);
                    break;

                case RegionKind.VolcanicWastes:
                    shell = new Color(0.19f, 0.055f, 0.035f);
                    glow = new Color(1f, 0.24f, 0.045f);
                    CreateEnemy(new Vector3(5f, 0f, 8f), "Ember Heavy - Graybox",
                        EnemyArchetype.Heavy, shell, glow, new Vector3(1.22f, 1.18f, 1.15f), false);
                    CreateEnemy(new Vector3(-8f, 0f, 5f), "Ash Rift Corruptor - Graybox",
                        EnemyArchetype.RiftCorrupted, shell, glow, Vector3.one, false);
                    break;

                case RegionKind.FrozenHighlands:
                    shell = new Color(0.055f, 0.12f, 0.2f);
                    glow = new Color(0.35f, 0.82f, 1f);
                    CreateEnemy(new Vector3(-8f, 0f, 11f), "Frost Spitter - Graybox",
                        EnemyArchetype.Ranged, shell, glow, Vector3.one, false);
                    CreateEnemy(new Vector3(8f, 0f, 5f), "Glacial Winged Horror - Graybox",
                        EnemyArchetype.Flying, shell, glow, new Vector3(0.95f, 1.08f, 0.95f), true);
                    break;

                case RegionKind.CursedSwamp:
                    shell = new Color(0.09f, 0.13f, 0.07f);
                    glow = new Color(0.48f, 0.82f, 0.12f);
                    CreateEnemy(new Vector3(-8f, 0f, 12f), "Mire Roamer - Graybox",
                        EnemyArchetype.RoamingCreature, shell, glow, new Vector3(1.05f, 0.92f, 1.05f), false);
                    CreateEnemy(new Vector3(8f, 0f, 14f), "Mire Spellbinder - Graybox",
                        EnemyArchetype.Magical, shell, glow, Vector3.one, false);
                    break;

                case RegionKind.RiftCitadel:
                    shell = new Color(0.12f, 0.055f, 0.18f);
                    glow = new Color(0.88f, 0.2f, 1f);
                    CreateEnemy(new Vector3(-7f, 0f, 11f), "Citadel Elite - Graybox",
                        EnemyArchetype.Elite, shell, glow, new Vector3(1.15f, 1.2f, 1.15f), false);
                    CreateEnemy(new Vector3(7f, 0f, 14f), "Void Regenerator - Graybox",
                        EnemyArchetype.RiftCorrupted, shell, glow, Vector3.one, false);
                    break;
            }
        }

        private static void CreateEnemy(Vector3 position, string enemyName, EnemyArchetype archetype,
            Color shell, Color glow, Vector3 visualScale, bool flying)
        {
            GameObject enemy = new GameObject(enemyName);
            enemy.SetActive(false);
            enemy.transform.position = position;

            CharacterController controller = enemy.AddComponent<CharacterController>();
            controller.height = 2f;
            controller.radius = 0.42f;
            controller.center = new Vector3(0f, 1f, 0f);
            controller.stepOffset = 0.25f;
            controller.slopeLimit = 45f;

            enemy.AddComponent<CombatHealth>();
            GameObject visualRoot = new GameObject(enemyName + " Visual - Blockout");
            visualRoot.transform.SetParent(enemy.transform, false);
            ProceduralRiftCreature visual = visualRoot.AddComponent<ProceduralRiftCreature>();
            visual.ConfigureVariant(shell, glow, visualScale, flying);
            EnemyBrain brain = enemy.AddComponent<EnemyBrain>();
            brain.ConfigureArchetype(archetype);
            if (archetype != EnemyArchetype.Ambush)
            {
                Vector3 side = Vector3.right * 1.8f;
                Vector3 forward = Vector3.forward * 1.8f;
                brain.ConfigurePatrol(new[]
                {
                    position - side - forward,
                    position + side - forward,
                    position + side + forward,
                    position - side + forward
                });
            }
            enemy.SetActive(true);
        }

        private static void CreateRegionalResources(WorldRegionDefinition region,
            InventoryItemDefinition[] items, Material accent, Material flora)
        {
            switch (region.Kind)
            {
                case RegionKind.EnchantedForest:
                    CreateResourceNode(new Vector3(-3.8f, 0.45f, 2.8f), PrimitiveType.Sphere,
                        items[0], 2, flora);
                    CreateResourceNode(new Vector3(7f, 0.5f, 2f), PrimitiveType.Cube,
                        items[1], 1, accent);
                    break;

                case RegionKind.VolcanicWastes:
                    CreateResourceNode(new Vector3(-6f, 0.5f, 5f), PrimitiveType.Cube,
                        items[2], 2, flora);
                    CreateResourceNode(new Vector3(6f, 0.5f, 4f), PrimitiveType.Sphere,
                        items[4], 1, accent,
                        "world.resource_gathered.region.ember.item.ember_core");
                    break;

                case RegionKind.FrozenHighlands:
                    CreateResourceNode(new Vector3(-7.5f, 0.5f, 8f), PrimitiveType.Cube,
                        items[2], 2, flora);
                    CreateResourceNode(new Vector3(7f, 0.5f, 7f), PrimitiveType.Sphere,
                        items[3], 1, accent,
                        "world.resource_gathered.region.frost.item.frost_essence");
                    break;

                case RegionKind.CursedSwamp:
                    CreateResourceNode(new Vector3(-7f, 0.45f, 7f), PrimitiveType.Sphere,
                        items[0], 2, flora);
                    CreateResourceNode(new Vector3(7f, 0.5f, 5f), PrimitiveType.Cube,
                        items[1], 1, accent,
                        "world.resource_gathered.region.mire.item.rift_shard");
                    break;

                case RegionKind.RiftCitadel:
                    CreateResourceNode(new Vector3(-7f, 0.5f, 6f), PrimitiveType.Sphere,
                        items[1], 1, accent,
                        "world.resource_gathered.region.citadel.item.rift_shard");
                    CreateResourceNode(new Vector3(7f, 0.5f, 10f), PrimitiveType.Cube,
                        items[4], 1, flora);
                    break;
            }
        }

        private static void CreateResourceNode(Vector3 position, PrimitiveType primitive,
            InventoryItemDefinition item, int quantity, Material material,
            string objectiveSignal = null)
        {
            if (item == null) return;
            GameObject node = GameObject.CreatePrimitive(primitive);
            node.name = "Gatherable Resource - " + item.DisplayNameEnglish + " - Graybox";
            node.transform.position = position;
            node.transform.localScale = primitive == PrimitiveType.Sphere
                ? Vector3.one * 0.62f
                : new Vector3(0.6f, 0.75f, 0.6f);
            Renderer renderer = node.GetComponent<Renderer>();
            if (renderer != null && material != null) renderer.sharedMaterial = material;
            node.AddComponent<ResourceNodeInteractable>().Configure(
                item.ItemId, item.DisplayNameArabic, item.DisplayNameEnglish, quantity,
                objectiveSignalId: objectiveSignal);
        }

        private static void CreateRegionalDeposit(WorldRegionDefinition region,
            InventoryItemDefinition[] items, Material stone)
        {
            int itemIndex;
            Vector3 position;
            string depositId;
            switch (region.Kind)
            {
                case RegionKind.EnchantedForest:
                    itemIndex = 2;
                    position = new Vector3(-8f, 0.7f, 10f);
                    depositId = "verdant.rock.cave.iron";
                    break;
                case RegionKind.VolcanicWastes:
                    itemIndex = 4;
                    position = new Vector3(8f, 0.75f, 12f);
                    depositId = "ember.rock.crater.core";
                    break;
                case RegionKind.FrozenHighlands:
                    itemIndex = 3;
                    position = new Vector3(8f, 0.65f, 12f);
                    depositId = "frost.deposit.glacial.essence";
                    break;
                case RegionKind.CursedSwamp:
                    itemIndex = 1;
                    position = new Vector3(-8f, 0.65f, 14f);
                    depositId = "mire.deposit.ancient.shard";
                    break;
                default:
                    itemIndex = 1;
                    position = new Vector3(-7f, 0.65f, 14f);
                    depositId = "citadel.deposit.void.shard";
                    break;
            }

            InventoryItemDefinition item = items != null && itemIndex < items.Length ? items[itemIndex] : null;
            if (item == null) return;
            GameObject deposit = GameObject.CreatePrimitive(PrimitiveType.Cube);
            deposit.name = "Breakable Regional Deposit - " + item.DisplayNameEnglish + " - Graybox";
            deposit.transform.position = position;
            deposit.transform.localScale = new Vector3(1.2f, 1.0f, 1.2f);
            Renderer renderer = deposit.GetComponent<Renderer>();
            if (renderer != null && stone != null) renderer.sharedMaterial = stone;
            deposit.AddComponent<CombatHealth>();
            deposit.AddComponent<DestructibleWorldObject>().Configure(
                item.ItemId, item.DisplayNameArabic, item.DisplayNameEnglish, 2,
                null, depositId);
        }

        private static void CreateBossArena(WorldRegionDefinition region, Material stone, Material accent)
        {
            Vector3 center = new Vector3(7f, 0f, 7f);
            float radius = 4.8f;
            float pillarHeight = 2f;
            int pillarCount = 6;
            Material pillarMaterial = stone;
            Material floorMaterial = accent;

            switch (region.Kind)
            {
                case RegionKind.EnchantedForest:
                    radius = 4.5f;
                    pillarHeight = 1.7f;
                    pillarCount = 6;
                    floorMaterial = stone;
                    break;
                case RegionKind.VolcanicWastes:
                    radius = 4.7f;
                    pillarHeight = 2.4f;
                    pillarCount = 8;
                    floorMaterial = accent;
                    break;
                case RegionKind.FrozenHighlands:
                    radius = 4.8f;
                    pillarHeight = 3.1f;
                    pillarCount = 7;
                    pillarMaterial = accent;
                    floorMaterial = stone;
                    break;
                case RegionKind.CursedSwamp:
                    radius = 4.6f;
                    pillarHeight = 1.8f;
                    pillarCount = 6;
                    floorMaterial = accent;
                    break;
                case RegionKind.RiftCitadel:
                    radius = 5.2f;
                    pillarHeight = 3.5f;
                    pillarCount = 8;
                    pillarMaterial = accent;
                    floorMaterial = stone;
                    break;
            }

            Prop(PrimitiveType.Cylinder, region.DisplayNameEnglish + " Boss Arena Floor - Placeholder",
                center + Vector3.up * 0.06f,
                new Vector3(radius * 1.55f, 0.12f, radius * 1.55f), floorMaterial);
            CreateArenaRing(region.DisplayNameEnglish + " Arena Pylon", center,
                radius, pillarCount, pillarHeight, pillarMaterial);

            switch (region.Kind)
            {
                case RegionKind.EnchantedForest:
                    Tree(center + new Vector3(-3.2f, 0f, -3.2f), 2.5f, stone, accent);
                    Tree(center + new Vector3(3.2f, 0f, 3.2f), 2.8f, stone, accent);
                    break;
                case RegionKind.VolcanicWastes:
                    for (int index = 0; index < 4; index++)
                    {
                        float angle = index * (Mathf.PI * 0.5f) + 0.35f;
                        Vector3 spike = center + new Vector3(Mathf.Cos(angle), 0f, Mathf.Sin(angle)) * 2.9f;
                        Prop(PrimitiveType.Cylinder, "Ember Arena Basalt Spike - Placeholder",
                            spike + Vector3.up * 1.1f, new Vector3(0.55f, 1.1f, 0.55f), stone);
                    }
                    break;
                case RegionKind.FrozenHighlands:
                    for (int index = 0; index < 4; index++)
                    {
                        float angle = index * (Mathf.PI * 0.5f);
                        Vector3 spire = center + new Vector3(Mathf.Cos(angle), 0f, Mathf.Sin(angle)) * 2.8f;
                        Prop(PrimitiveType.Cylinder, "Frost Arena Ice Spire - Placeholder",
                            spire + Vector3.up * 1.25f, new Vector3(0.35f, 1.25f, 0.35f), accent);
                    }
                    break;
                case RegionKind.CursedSwamp:
                    Prop(PrimitiveType.Cube, "Mire Arena Shallow Pool - Placeholder",
                        center + new Vector3(0f, 0.09f, 0f), new Vector3(4.8f, 0.08f, 4.8f), accent);
                    break;
                case RegionKind.RiftCitadel:
                    Prop(PrimitiveType.Sphere, "Citadel Arena Rift Sigil - Placeholder",
                        center + new Vector3(0f, 0.42f, 0f), Vector3.one * 1.25f, accent);
                    break;
            }
        }

        private static void CreateArenaRing(string label, Vector3 center,
            float radius, int count, float height, Material material)
        {
            int safeCount = Mathf.Clamp(count, 4, 12);
            for (int index = 0; index < safeCount; index++)
            {
                float angle = index * (Mathf.PI * 2f / safeCount);
                Vector3 offset = new Vector3(Mathf.Cos(angle), 0f, Mathf.Sin(angle)) * radius;
                Prop(PrimitiveType.Cylinder, label + " - Placeholder",
                    center + offset + Vector3.up * (height * 0.5f),
                    new Vector3(0.72f, height * 0.5f, 0.72f), material);
            }
        }


        private static void CreateRegionalQuestGivers(WorldRegionDefinition region, NPCDefinition[] storyNpcs)
        {
            switch (region.Kind)
            {
                case RegionKind.EnchantedForest:
                    CreateStoryNpcAt(new Vector3(-1.65f, 0f, 1.75f), "npc.mira", storyNpcs);
                    CreateStoryNpcAt(new Vector3(3.6f, 0f, 2.8f), "npc.rami", storyNpcs);
                    CreateStoryNpcAt(new Vector3(-5f, 0f, 5f), "npc.sahar", storyNpcs);
                    CreateStoryNpcAt(new Vector3(5.5f, 0f, 9f), "npc.nabil", storyNpcs);
                    break;
                case RegionKind.VolcanicWastes:
                    CreateStoryNpcAt(new Vector3(2.2f, 0f, 2.2f), "npc.ember.marek", storyNpcs);
                    break;
                case RegionKind.FrozenHighlands:
                    CreateStoryNpcAt(new Vector3(3.2f, 0f, 2.2f), "npc.frost.eira", storyNpcs);
                    break;
                case RegionKind.CursedSwamp:
                    CreateStoryNpcAt(new Vector3(2.6f, 0f, 2.2f), "npc.mire.salim", storyNpcs);
                    break;
                case RegionKind.RiftCitadel:
                    CreateStoryNpcAt(new Vector3(-3.3f, 0f, 4f), "npc.citadel.veyra", storyNpcs);
                    break;
            }
        }

        private static void CreateStoryNpcAt(Vector3 position, string npcId, NPCDefinition[] storyNpcs)
        {
            if (storyNpcs == null) return;
            for (int index = 0; index < storyNpcs.Length; index++)
            {
                NPCDefinition definition = storyNpcs[index];
                if (definition == null || definition.NpcId != npcId) continue;
                CreateStoryNpc(position, definition);
                return;
            }
        }


        private static void CreateVillageSettlement(WorldMapLocationDefinition location,
            Material stone, Material accent, Material flora, NPCDefinition[] storyNpcs)
        {
            Vector3 center = location.WorldPosition;
            center.y = 0f;

            Material wall = flora;
            Material roof = stone;
            Material trim = accent;
            ShopRole role = ShopRole.Trader;
            string merchantArabic = "تاجر";
            string merchantEnglish = "Trader";

            switch (location.RegionId)
            {
                case "VerdantReach":
                    wall = flora;
                    roof = stone;
                    role = ShopRole.Herbalist;
                    merchantArabic = "لينا";
                    merchantEnglish = "Lina";
                    break;
                case "EmberScar":
                    wall = stone;
                    roof = accent;
                    role = ShopRole.Blacksmith;
                    merchantArabic = "طارق";
                    merchantEnglish = "Tarek";
                    break;
                case "Frostveil":
                    wall = accent;
                    roof = stone;
                    role = ShopRole.Trader;
                    merchantArabic = "إيدا";
                    merchantEnglish = "Edda";
                    break;
                case "DrownedMire":
                    wall = flora;
                    roof = accent;
                    role = ShopRole.Herbalist;
                    merchantArabic = "نور";
                    merchantEnglish = "Nour";
                    break;
                case "HollowCitadel":
                    wall = stone;
                    roof = trim;
                    role = ShopRole.Blacksmith;
                    merchantArabic = "خال";
                    merchantEnglish = "Khal";
                    break;
            }

            Prop(PrimitiveType.Cylinder, location.DisplayNameEnglish + " Village Plaza - Placeholder",
                center + new Vector3(0f, 0.045f, 0f),
                new Vector3(4.3f, 0.09f, 4.3f), stone);
            CreateHut(center + new Vector3(-2.8f, 0f, -1.8f),
                location.DisplayNameEnglish + " Home A", wall, roof, trim);
            CreateHut(center + new Vector3(1.8f, 0f, -2.4f),
                location.DisplayNameEnglish + " Home B", wall, roof, trim);
            CreateHut(center + new Vector3(-2.8f, 0f, 2.7f),
                location.DisplayNameEnglish + " Storehouse", stone, roof, accent);

            GameObject campfire = GameObject.CreatePrimitive(PrimitiveType.Cylinder);
            campfire.name = location.DisplayNameEnglish + " Rest Campfire - Graybox";
            campfire.transform.position = center + new Vector3(1.2f, 0.22f, 1.8f);
            campfire.transform.localScale = new Vector3(1.15f, 0.22f, 1.15f);
            campfire.AddComponent<CampfireRestInteractable>();

            GameObject flame = GameObject.CreatePrimitive(PrimitiveType.Sphere);
            flame.name = location.DisplayNameEnglish + " Campfire Flame - Placeholder";
            flame.transform.SetParent(campfire.transform, false);
            flame.transform.localPosition = new Vector3(0f, 1.25f, 0f);
            flame.transform.localScale = new Vector3(0.48f, 0.82f, 0.48f);
            Collider flameCollider = flame.GetComponent<Collider>();
            if (flameCollider != null) flameCollider.enabled = false;
            Renderer flameRenderer = flame.GetComponent<Renderer>();
            if (flameRenderer != null && accent != null) flameRenderer.sharedMaterial = accent;

            GameObject craftingTable = GameObject.CreatePrimitive(PrimitiveType.Cube);
            craftingTable.name = location.DisplayNameEnglish + " Crafting Table - Graybox";
            craftingTable.transform.position = center + new Vector3(4.1f, 0.58f, -2.3f);
            craftingTable.transform.localScale = new Vector3(1.5f, 1.05f, 0.95f);
            Renderer tableRenderer = craftingTable.GetComponent<Renderer>();
            if (tableRenderer != null && stone != null) tableRenderer.sharedMaterial = stone;
            craftingTable.AddComponent<CraftingStationInteractable>();

            GameObject merchant = GameObject.CreatePrimitive(PrimitiveType.Capsule);
            merchant.name = location.DisplayNameEnglish + " Merchant - Graybox";
            merchant.transform.position = center + new Vector3(4.1f, 0.95f, 0.1f);
            merchant.transform.localScale = new Vector3(0.66f, 0.95f, 0.66f);
            merchant.AddComponent<ShopkeeperInteractable>().Configure(
                role, merchantArabic, merchantEnglish);

            GameObject sign = GameObject.CreatePrimitive(PrimitiveType.Cube);
            sign.name = location.DisplayNameEnglish + " Village Sign - Placeholder";
            sign.transform.position = center + new Vector3(-5.1f, 1.15f, 4.6f);
            sign.transform.localScale = new Vector3(0.18f, 2.3f, 0.18f);
            Renderer signRenderer = sign.GetComponent<Renderer>();
            if (signRenderer != null && trim != null) signRenderer.sharedMaterial = trim;
            Prop(PrimitiveType.Cube, location.DisplayNameEnglish + " Sign Board - Placeholder",
                center + new Vector3(-5.1f, 2.05f, 4.6f),
                new Vector3(1.4f, 0.9f, 0.18f), stone);

            CreateVillageResident(location, center, storyNpcs);
        }

        private static void CreateVillageResident(
            WorldMapLocationDefinition location, Vector3 center, NPCDefinition[] storyNpcs)
        {
            string residentId;
            switch (location.RegionId)
            {
                case "VerdantReach": residentId = "npc.verdant.alen"; break;
                case "EmberScar": residentId = "npc.ember.baran"; break;
                case "Frostveil": residentId = "npc.frost.helia"; break;
                case "DrownedMire": residentId = "npc.mire.sada"; break;
                default: residentId = "npc.citadel.orin"; break;
            }

            if (storyNpcs == null) return;
            NPCDefinition resident = null;
            for (int index = 0; index < storyNpcs.Length; index++)
            {
                if (storyNpcs[index] != null && storyNpcs[index].NpcId == residentId)
                {
                    resident = storyNpcs[index];
                    break;
                }
            }
            if (resident == null) return;

            Vector3 residentGroundPosition = center + new Vector3(-0.85f, 0f, 0.45f);
            GameObject villager = CreateStoryNpc(residentGroundPosition, resident);
            Vector3 residentPosition = villager.transform.position;
            AmbientVillagerWanderBehaviour wanderer =
                villager.AddComponent<AmbientVillagerWanderBehaviour>();
            wanderer.Configure(new[]
            {
                residentPosition + new Vector3(-1.2f, 0f, -0.8f),
                residentPosition + new Vector3(0.5f, 0f, -1.25f),
                residentPosition + new Vector3(1.3f, 0f, 0.45f),
                residentPosition + new Vector3(-0.55f, 0f, 1.0f)
            }, 0.72f, 320f, 1.3f);
        }

        private static void CreateHut(Vector3 origin, string label,
            Material wall, Material roof, Material trim)
        {
            Prop(PrimitiveType.Cube, label + " Walls - Placeholder",
                origin + new Vector3(0f, 1.0f, 0f),
                new Vector3(2.8f, 2.0f, 2.55f), wall);

            GameObject roofLeft = GameObject.CreatePrimitive(PrimitiveType.Cube);
            roofLeft.name = label + " Roof Left - Placeholder";
            roofLeft.transform.position = origin + new Vector3(-0.72f, 2.2f, 0f);
            roofLeft.transform.rotation = Quaternion.Euler(0f, 0f, 27f);
            roofLeft.transform.localScale = new Vector3(1.65f, 0.28f, 2.9f);
            Renderer leftRenderer = roofLeft.GetComponent<Renderer>();
            if (leftRenderer != null && roof != null) leftRenderer.sharedMaterial = roof;

            GameObject roofRight = GameObject.CreatePrimitive(PrimitiveType.Cube);
            roofRight.name = label + " Roof Right - Placeholder";
            roofRight.transform.position = origin + new Vector3(0.72f, 2.2f, 0f);
            roofRight.transform.rotation = Quaternion.Euler(0f, 0f, -27f);
            roofRight.transform.localScale = new Vector3(1.65f, 0.28f, 2.9f);
            Renderer rightRenderer = roofRight.GetComponent<Renderer>();
            if (rightRenderer != null && roof != null) rightRenderer.sharedMaterial = roof;

            Prop(PrimitiveType.Cube, label + " Door - Placeholder",
                origin + new Vector3(0f, 0.78f, 1.31f),
                new Vector3(0.72f, 1.55f, 0.12f), trim);
            Prop(PrimitiveType.Cube, label + " Window Left - Placeholder",
                origin + new Vector3(-0.92f, 1.35f, 1.31f),
                new Vector3(0.42f, 0.45f, 0.12f), trim);
            Prop(PrimitiveType.Cube, label + " Window Right - Placeholder",
                origin + new Vector3(0.92f, 1.35f, 1.31f),
                new Vector3(0.42f, 0.45f, 0.12f), trim);
        }


        private static void CreateRegionalHazard(WorldRegionDefinition region, Material accent)
        {
            string name;
            Vector3 position;
            Vector3 size;
            float damage;
            float interval;

            switch (region.Kind)
            {
                case RegionKind.EnchantedForest:
                    name = "Verdant Spore Bloom Hazard - Graybox";
                    position = new Vector3(0f, 0f, 11f);
                    size = new Vector3(3.8f, 1.7f, 2.8f);
                    damage = 4f;
                    interval = 1.2f;
                    break;
                case RegionKind.VolcanicWastes:
                    name = "Ember Lava Vent Hazard - Graybox";
                    position = new Vector3(0f, 0f, 10f);
                    size = new Vector3(3.2f, 1.7f, 3.2f);
                    damage = 10f;
                    interval = 0.85f;
                    break;
                case RegionKind.FrozenHighlands:
                    name = "Frostveil Ice Fissure Hazard - Graybox";
                    position = new Vector3(0f, 0f, 11f);
                    size = new Vector3(4.2f, 1.7f, 2.1f);
                    damage = 6f;
                    interval = 1.05f;
                    break;
                case RegionKind.CursedSwamp:
                    name = "Drowned Mire Toxic Pool Hazard - Graybox";
                    position = new Vector3(0f, 0f, 10f);
                    size = new Vector3(4.2f, 1.7f, 3.6f);
                    damage = 7f;
                    interval = 0.9f;
                    break;
                default:
                    name = "Hollow Citadel Rift Pulse Hazard - Graybox";
                    position = new Vector3(0f, 0f, 10f);
                    size = new Vector3(3.1f, 1.7f, 3.1f);
                    damage = 11f;
                    interval = 1.05f;
                    break;
            }

            GameObject hazard = new GameObject(name);
            hazard.transform.position = position;
            BoxCollider trigger = hazard.AddComponent<BoxCollider>();
            trigger.isTrigger = true;
            trigger.size = size;
            trigger.center = Vector3.up * (size.y * 0.5f);

            GameObject visual = GameObject.CreatePrimitive(PrimitiveType.Cube);
            visual.name = name + " Visual";
            visual.transform.SetParent(hazard.transform, false);
            visual.transform.localPosition = new Vector3(0f, 0.05f, 0f);
            visual.transform.localScale = new Vector3(size.x, 0.1f, size.z);
            Collider visualCollider = visual.GetComponent<Collider>();
            if (visualCollider != null) visualCollider.enabled = false;
            Renderer renderer = visual.GetComponent<Renderer>();
            if (renderer != null && accent != null) renderer.sharedMaterial = accent;

            hazard.AddComponent<EnvironmentalHazard>().Configure(damage, interval);
        }


        private static ParticleSystem CreateRegionalWeatherParticles(WorldRegionDefinition region)
        {
            if (region == null) return null;
            WorldWeather weather = region.DefaultWeather;
            if (weather != WorldWeather.VolcanicAsh &&
                weather != WorldWeather.Snow &&
                weather != WorldWeather.Blizzard &&
                weather != WorldWeather.RiftStorm)
                return null;

            GameObject weatherObject = new GameObject(region.DisplayNameEnglish + " Weather Particles");
            weatherObject.transform.position = new Vector3(0f, 7.5f, 0f);
            ParticleSystem particles = weatherObject.AddComponent<ParticleSystem>();
            ParticleSystem.MainModule main = particles.main;
            main.playOnAwake = false;
            main.loop = true;
            main.simulationSpace = ParticleSystemSimulationSpace.World;
            main.maxParticles = 180;
            main.startLifetime = weather == WorldWeather.Snow
                ? new ParticleSystem.MinMaxCurve(4.5f, 7.5f)
                : weather == WorldWeather.VolcanicAsh
                    ? new ParticleSystem.MinMaxCurve(3.5f, 6f)
                    : new ParticleSystem.MinMaxCurve(2.5f, 4.5f);
            main.startSpeed = weather == WorldWeather.Snow
                ? new ParticleSystem.MinMaxCurve(0.25f, 0.85f)
                : weather == WorldWeather.VolcanicAsh
                    ? new ParticleSystem.MinMaxCurve(0.45f, 1.35f)
                    : new ParticleSystem.MinMaxCurve(0.8f, 1.8f);
            main.startSize = weather == WorldWeather.RiftStorm
                ? new ParticleSystem.MinMaxCurve(0.08f, 0.22f)
                : new ParticleSystem.MinMaxCurve(0.045f, 0.12f);
            main.startColor = weather == WorldWeather.Snow
                ? new Color(0.82f, 0.93f, 1f, 0.78f)
                : weather == WorldWeather.VolcanicAsh
                    ? new Color(0.48f, 0.36f, 0.27f, 0.62f)
                    : new Color(0.66f, 0.34f, 0.95f, 0.72f);
            main.gravityModifier = weather == WorldWeather.Snow ? 0.08f :
                weather == WorldWeather.VolcanicAsh ? 0.16f : -0.025f;

            ParticleSystem.EmissionModule emission = particles.emission;
            emission.rateOverTime = weather == WorldWeather.Snow ? 26f :
                weather == WorldWeather.VolcanicAsh ? 14f : 18f;

            ParticleSystem.ShapeModule shape = particles.shape;
            shape.enabled = true;
            shape.shapeType = ParticleSystemShapeType.Box;
            shape.scale = new Vector3(26f, 4.5f, 26f);

            ParticleSystem.VelocityOverLifetimeModule drift = particles.velocityOverLifetime;
            if (weather == WorldWeather.RiftStorm)
            {
                drift.enabled = true;
                drift.space = ParticleSystemSimulationSpace.Local;
                drift.x = new ParticleSystem.MinMaxCurve(-0.65f, 0.65f);
                drift.z = new ParticleSystem.MinMaxCurve(-0.65f, 0.65f);
                drift.y = new ParticleSystem.MinMaxCurve(-0.15f, 0.15f);
            }

            ParticleSystemRenderer renderer = particles.GetComponent<ParticleSystemRenderer>();
            if (renderer != null) renderer.renderMode = ParticleSystemRenderMode.Billboard;
            return particles;
        }


    }
}