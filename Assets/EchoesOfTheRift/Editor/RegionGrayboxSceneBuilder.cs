using System;
using System.Collections.Generic;
using System.IO;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using EchoesOfTheRift.World;
using EchoesOfTheRift.Bosses;
using EchoesOfTheRift.Combat;
using EchoesOfTheRift.NPCs;

namespace EchoesOfTheRift.Editor
{
    public static class RegionGrayboxSceneBuilder
    {
        private const string SceneFolder = "Assets/EchoesOfTheRift/Scenes/Regions";
        private const string MaterialFolder = "Assets/EchoesOfTheRift/Data/Materials";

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

            if (regions == null || regions.Length != 5)
                throw new InvalidOperationException("Cloud preparation expected exactly five configured world regions.");
            if (bosses == null || bosses.Length < 5)
                throw new InvalidOperationException("Cloud preparation expected at least five regional boss definitions.");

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
                if (!File.Exists(path))
                    BuildRegion(region, path, regions, bosses, mapLocations, storyNpcs);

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

        private static void BuildRegion(WorldRegionDefinition region, string scenePath,
            WorldRegionDefinition[] allRegions, BossDefinition[] bosses,
            WorldMapLocationDefinition[] mapLocations, NPCDefinition[] storyNpcs)
        {
            var scene = EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);
            RenderSettings.fog = true;
            RenderSettings.fogColor = region.FogColor;
            RenderSettings.fogDensity = region.FogDensity;
            RenderSettings.ambientLight = region.AmbientColor;

            Material ground = RegionMaterial(region.RegionId + "_Ground", GroundColor(region.Kind));
            Material stone = RegionMaterial(region.RegionId + "_Stone", StoneColor(region.Kind));
            Material accent = RegionMaterial(region.RegionId + "_Accent", AccentColor(region.Kind));
            Material flora = RegionMaterial(region.RegionId + "_Flora", FloraColor(region.Kind));

            Prop(PrimitiveType.Plane, "Region Ground - Placeholder", Vector3.zero,
                new Vector3(18f, 1f, 18f), ground);
            BuildLandmarks(region, stone, accent, flora);
            CreateRegionMapContent(region, mapLocations, storyNpcs, accent);
            WorldRegionDefinition nextRegion = NextRegion(region, allRegions);
            if (nextRegion != null) CreateGate(nextRegion);
            BossDefinition regionalBoss = FindBoss(region.RegionId, bosses);
            if (regionalBoss != null) CreateBoss(regionalBoss);

            var spawn = new GameObject("Region Spawn Point");
            spawn.transform.position = new Vector3(0f, 0.15f, -4f);
            spawn.AddComponent<RegionSpawnPoint>().Configure(region.RegionId);

            GameObject sunObject = new GameObject("Region Directional Light");
            Light sun = sunObject.AddComponent<Light>();
            sun.type = LightType.Directional;
            sun.intensity = 1.1f;
            sunObject.transform.rotation = Quaternion.Euler(48f, -32f, 0f);
            sunObject.AddComponent<WorldAtmosphereController>().Configure(sun, region);

            if (!EditorSceneManager.SaveScene(scene, scenePath))
                throw new System.InvalidOperationException("Could not save region scene: " + scenePath);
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
            WorldMapLocationDefinition[] locations, NPCDefinition[] storyNpcs, Material shrineMaterial)
        {
            if (locations == null) return;
            for (int index = 0; index < locations.Length; index++)
            {
                WorldMapLocationDefinition location = locations[index];
                if (location == null || location.RegionId != region.RegionId) continue;
                if (location.Kind == MapLocationKind.Shrine)
                    CreateShrine(location, shrineMaterial);
                else
                    CreateDiscoveryMarker(location);
            }

            if (region.RegionId == "VerdantReach" && storyNpcs != null && storyNpcs.Length > 0)
                CreateStoryNpc(new Vector3(-1.65f, 0f, 1.75f), storyNpcs[0]);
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

        private static void CreateStoryNpc(Vector3 position, NPCDefinition definition)
        {
            GameObject npc = GameObject.CreatePrimitive(PrimitiveType.Capsule);
            npc.name = definition.DisplayName;
            npc.transform.position = position;
            npc.transform.localScale = new Vector3(0.78f, 0.95f, 0.78f);
            npc.AddComponent<NPCInteractable>().Configure(definition);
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
    }
}