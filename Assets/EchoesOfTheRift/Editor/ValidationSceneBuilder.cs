using System;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.InputSystem;
using EchoesOfTheRift.AI;
using EchoesOfTheRift.Abilities;
using EchoesOfTheRift.Art;
using EchoesOfTheRift.CameraSystem;
using EchoesOfTheRift.Combat;
using EchoesOfTheRift.Input;
using EchoesOfTheRift.Player;
using EchoesOfTheRift.Save;
using EchoesOfTheRift.Transformations;
using EchoesOfTheRift.UI;
using EchoesOfTheRift.World;
using EchoesOfTheRift.Progression;
using EchoesOfTheRift.Quests;
using EchoesOfTheRift.NPCs;
using EchoesOfTheRift.Bosses;
using EchoesOfTheRift.Inventory;
using EchoesOfTheRift.Diagnostics;
using EchoesOfTheRift.Crafting;
using EchoesOfTheRift.Shops;
using EchoesOfTheRift.UI;
using EchoesOfTheRift.Settings;

namespace EchoesOfTheRift.Editor
{
    internal static class ValidationSceneBuilder
    {
        private const string ScenePath = "Assets/EchoesOfTheRift/Scenes/ValidationScene.unity";
        private const string InputAssetPath = "Assets/EchoesOfTheRift/Input/PlayerControls.inputactions";
        private const int PlayerLayer = 8;

        [MenuItem("Echoes of the Rift/Generate Graybox Validation Scene")]
        internal static void Generate()
        {
            PremiumUiProjectSetup.EnsureTextMeshProResources();
            MobileUrpProjectSetup.EnsureConfigured();
            InputActionAsset controls = AssetDatabase.LoadAssetAtPath<InputActionAsset>(InputAssetPath);
            if (controls == null)
                throw new InvalidOperationException("PlayerControls.inputactions could not be loaded.");

            WeaponDefinition[] weapons = GameDataBootstrapper.EnsureAllWeapons();
            WeaponDefinition trainingSword = GameDataBootstrapper.LoadTrainingSword();
            TransformationDefinition[] forms = GameDataBootstrapper.LoadAllTransformations();
            AbilityDefinition[] techniques = GameDataBootstrapper.LoadSpecialTechniqueCatalogue();
            SkillDefinition[] starterSkills = GameDataBootstrapper.LoadStarterSkills();
            QuestDefinition[] storyQuests = GameDataBootstrapper.LoadStoryQuests();
            NPCDefinition[] storyNpcs = GameDataBootstrapper.LoadStoryNPCs();
            InventoryItemDefinition[] items = GameDataBootstrapper.LoadStarterItems();
            CraftingRecipeDefinition[] craftingRecipes = GameDataBootstrapper.LoadCraftingRecipes();
            ArmourDefinition[] armours = GameDataBootstrapper.LoadStarterArmour();
            WorldRegionDefinition[] regions = GameDataBootstrapper.LoadAllRegions();
            WorldMapLocationDefinition[] mapLocations = GameDataBootstrapper.LoadMapLocations();
            BossDefinition[] bosses = GameDataBootstrapper.LoadAllBosses();
            if (trainingSword == null || weapons == null || weapons.Length != 6 || forms == null ||
                forms.Length != 4 || storyNpcs == null || storyNpcs.Length == 0 ||
                items == null || items.Length < 9 || armours == null || armours.Length == 0 ||
                bosses == null || bosses.Length != 5)
                throw new InvalidOperationException("Gameplay data assets could not be created.");

            EnsureFolder("Assets/EchoesOfTheRift/Scenes");
            var scene = EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);

            RenderSettings.ambientMode = UnityEngine.Rendering.AmbientMode.Trilight;
            RenderSettings.ambientSkyColor = new Color(0.24f, 0.30f, 0.40f);
            RenderSettings.ambientEquatorColor = new Color(0.18f, 0.23f, 0.27f);
            RenderSettings.ambientGroundColor = new Color(0.08f, 0.10f, 0.12f);
            RenderSettings.fog = true;
            RenderSettings.fogColor = new Color(0.24f, 0.31f, 0.32f);
            RenderSettings.fogMode = FogMode.Exponential;
            RenderSettings.fogDensity = 0.006f;

            GameObject ground = GameObject.CreatePrimitive(PrimitiveType.Plane);
            ground.name = "Verdant Reach - Graybox Ground";
            ground.transform.localScale = new Vector3(14f, 1f, 14f);

            CreateTree(new Vector3(-5f, 0f, 5f), 2.3f);
            CreateTree(new Vector3(5f, 0f, 7f), 2.8f);
            CreateTree(new Vector3(-6.5f, 0f, 14f), 2.1f);
            CreateTree(new Vector3(7f, 0f, 15f), 2.5f);
            CreateRocks(new Vector3(-3.5f, 0f, 9f), 0.8f);
            CreateRocks(new Vector3(3.8f, 0f, 12f), 1.0f);
            CreateRuinPillar(new Vector3(-8f, 0f, 18f));
            CreateRuinPillar(new Vector3(8f, 0f, 18f));

            GameObject player = new GameObject("Player");
            player.tag = "Player";
            player.layer = PlayerLayer;
            player.transform.position = new Vector3(0f, 0.06f, 0f);

            CharacterController playerController = player.AddComponent<CharacterController>();
            playerController.height = 1.9f;
            playerController.radius = 0.34f;
            playerController.center = new Vector3(0f, 0.95f, 0f);
            playerController.stepOffset = 0.3f;
            playerController.slopeLimit = 45f;

            CombatHealth playerHealth = player.AddComponent<CombatHealth>();
            EnergyResource playerEnergy = player.AddComponent<EnergyResource>();
            player.AddComponent<StaminaResource>();
            PlayerProgression progression = player.AddComponent<PlayerProgression>();
            progression.Configure(playerHealth, playerEnergy, starterSkills);
            PlayerInventory inventory = player.AddComponent<PlayerInventory>();
            inventory.Configure(items, playerHealth, playerEnergy);
            PlayerCraftingController crafting = player.AddComponent<PlayerCraftingController>();
            player.AddComponent<BossProgression>();
            DialogueSession dialogueSession = player.AddComponent<DialogueSession>();
            MobileTouchInput touchInput = player.AddComponent<MobileTouchInput>();
            TransformationController transformationController = player.AddComponent<TransformationController>();
            ThirdPersonPlayerMotor motor = player.AddComponent<ThirdPersonPlayerMotor>();
            ProceduralStickWarrior warrior = player.AddComponent<ProceduralStickWarrior>();
            TransformationVisualSet generatedVisuals =
                CreateGeneratedTransformationVisualSet(player, warrior, motor);
            SetLayerRecursively(player.transform, PlayerLayer);

            GameObject cameraObject = new GameObject("Main Camera");
            cameraObject.tag = "MainCamera";
            cameraObject.transform.position = new Vector3(0f, 4.5f, -7f);
            cameraObject.transform.rotation = Quaternion.Euler(18f, 0f, 0f);
            Camera camera = cameraObject.AddComponent<Camera>();
            camera.nearClipPlane = 0.1f;
            camera.farClipPlane = 400f;
            camera.fieldOfView = 60f;
            cameraObject.AddComponent<AudioListener>();

            OrbitCameraRig cameraRig = cameraObject.AddComponent<OrbitCameraRig>();
            cameraRig.Configure(player.transform, controls, touchInput);

            motor.Configure(controls, cameraObject.transform, touchInput, transformationController);

            Renderer[] warriorRenderers = generatedVisuals != null
                ? generatedVisuals.ActiveRenderers
                : warrior.GetComponentsInChildren<Renderer>(true);
            transformationController.Configure(forms, playerEnergy, playerHealth,
                warriorRenderers, controls, touchInput);

            PlayerCombatController combat = player.AddComponent<PlayerCombatController>();
            combat.Configure(controls, trainingSword, playerHealth, playerEnergy,
                touchInput, transformationController, cameraRig);
            LockOnTargeting targetLock = player.AddComponent<LockOnTargeting>();
            targetLock.Configure(controls, touchInput, cameraRig, combat);
            PlayerEquipment equipment = player.AddComponent<PlayerEquipment>();
            PlayerEquipmentShopController shopController = player.AddComponent<PlayerEquipmentShopController>();
            equipment.Configure(weapons, trainingSword, armours, armours[0],
                combat, playerHealth, inventory);

            PlayerAbilityCaster abilityCaster = player.AddComponent<PlayerAbilityCaster>();
            abilityCaster.Configure(forms[0].UniqueAbility, playerEnergy, playerHealth,
                transformationController, controls, touchInput, secondary: techniques[0],
                techniqueCatalogue: techniques);

            PlayerInteractor interactor = player.AddComponent<PlayerInteractor>();
            interactor.Configure(controls, touchInput, player.transform);
            CreateTreasureChest(new Vector3(1.8f, 0.55f, 2.0f), inventory, items[0], items[8], "verdant.cache.intro");

            QuestLog questLog = player.AddComponent<QuestLog>();
            questLog.Configure(storyQuests, progression, inventory);

            WorldDiscoveryState discovery = player.AddComponent<WorldDiscoveryState>();
            discovery.Configure(regions, mapLocations);
            discovery.MarkDiscovered("VerdantReach");
            WorldPersistentState worldPersistentState = player.AddComponent<WorldPersistentState>();
            PlayerSaveController saveController = player.AddComponent<PlayerSaveController>();
            GameSettingsController settings = player.AddComponent<GameSettingsController>();
            settings.Configure(cameraRig, touchInput, saveController);
            WorldRegionLoader regionLoader = player.AddComponent<WorldRegionLoader>();
            regionLoader.Configure(player.transform, saveController, discovery, regions);
            PerformanceDiagnosticsOverlay diagnostics = cameraObject.AddComponent<PerformanceDiagnosticsOverlay>();
            diagnostics.Configure(regionLoader);
            WorldMapController worldMap = player.AddComponent<WorldMapController>();
            worldMap.Configure(discovery, regionLoader, saveController, progression, regions, mapLocations);
            crafting.Configure(inventory, craftingRecipes, saveController, touchInput, motor, combat,
                abilityCaster, interactor, targetLock, worldMap);
            CreateCraftingStation(new Vector3(0f, 0f, 5f));
            CreateShopkeeper(new Vector3(5.5f, 0f, 4.8f), ShopRole.Blacksmith,
                "سالم", "Salim");
            CreateShopkeeper(new Vector3(-5.4f, 0f, 5.6f), ShopRole.Herbalist,
                "ليان", "Layan");
            CreateShopkeeper(new Vector3(1.5f, 0f, 9.5f), ShopRole.Trader,
                "نديم", "Nadeem");
            CreateLockedDoor(new Vector3(0f, 0f, 16.8f), worldPersistentState, "verdant.door.ruins.main");
            Transform bridge = CreateMovingBridge(new Vector3(0f, -1.1f, 20.5f));
            CreateAncientLever(new Vector3(-6.2f, 0f, 17.4f), bridge, worldPersistentState, "verdant.mechanism.bridge.north");
            CreateCampfire(new Vector3(-6.3f, 0f, 2.4f));
            CreateRiftHazard(new Vector3(-7.0f, 0.08f, 10.2f));
            CreateDestructibleRock(new Vector3(6.8f, 0.75f, 12.4f), items[2], worldPersistentState, "verdant.rock.iron.deposit");
            CreateResourceNode(new Vector3(-3.8f, 0.5f, 2.5f), PrimitiveType.Sphere,
                "item.rift_shard", "شظية الصدع", "Rift Shard", 2);
            CreateResourceNode(new Vector3(4.0f, 0.45f, 5.0f), PrimitiveType.Cube,
                "item.iron_ore", "خام الحديد", "Iron Ore", 2);
            CreateResourceNode(new Vector3(-4.2f, 0.55f, 8.0f), PrimitiveType.Capsule,
                "item.frost_essence", "جوهر الصقيع", "Frost Essence", 1);
            CreateResourceNode(new Vector3(4.5f, 0.55f, 10.0f), PrimitiveType.Cylinder,
                "item.ember_core", "قلب الجمر", "Ember Core", 1);
            PlayerInventoryOverlay inventoryOverlay = cameraObject.AddComponent<PlayerInventoryOverlay>();
            shopController.Configure(equipment, inventory, saveController, touchInput, settings, worldMap,
                crafting, inventoryOverlay, diagnostics, motor, combat, abilityCaster, interactor, targetLock);
            inventoryOverlay.Configure(inventory, saveController, touchInput, settings, worldMap,
                crafting, diagnostics, shopController, motor, combat, abilityCaster, interactor, targetLock);
            QuestJournalOverlay questJournal = cameraObject.AddComponent<QuestJournalOverlay>();
            questJournal.Configure(questLog, touchInput, settings, worldMap, diagnostics, crafting,
                inventoryOverlay, shopController, motor, combat, abilityCaster, interactor);
            MobileTouchControlsOverlay touchOverlay = cameraObject.AddComponent<MobileTouchControlsOverlay>();
            touchOverlay.Configure(touchInput, settings, worldMap, diagnostics, crafting,
                inventoryOverlay, shopController, questJournal);

            BasicGameplayHUD hud = cameraObject.AddComponent<BasicGameplayHUD>();
            hud.Configure(playerHealth, playerEnergy, transformationController, interactor,
                questLog, abilityCaster, dialogueSession, lockTarget: targetLock);

            PremiumGameplayCanvasView premiumHud = cameraObject.AddComponent<PremiumGameplayCanvasView>();
            premiumHud.Configure(playerHealth, playerEnergy, player.GetComponent<StaminaResource>(),
                transformationController, interactor, questLog, abilityCaster, dialogueSession,
                combat, targetLock, touchInput, settings, worldMap, inventoryOverlay, questJournal,
                diagnostics, saveController, regionLoader);

            PremiumInventoryJournalCanvasView premiumJournal =
                cameraObject.AddComponent<PremiumInventoryJournalCanvasView>();
            premiumJournal.Configure(inventory, inventoryOverlay, questLog, questJournal);

            PremiumWorldMapCanvasView premiumMap =
                cameraObject.AddComponent<PremiumWorldMapCanvasView>();
            premiumMap.Configure(worldMap);

            PremiumCraftingShopCanvasView premiumCommerce =
                cameraObject.AddComponent<PremiumCraftingShopCanvasView>();
            premiumCommerce.Configure(crafting, shopController, inventory);

            PremiumDiagnosticsCanvasView premiumDiagnostics =
                cameraObject.AddComponent<PremiumDiagnosticsCanvasView>();
            premiumDiagnostics.Configure(diagnostics);

            CreateStoryNpc(new Vector3(-1.65f, 0f, 1.75f), storyNpcs[0]);
            CreateStoryNpc(new Vector3(-5.5f, 0f, 3.8f), storyNpcs[1]);
            CreateStoryNpc(new Vector3(5.2f, 0f, 3.6f), storyNpcs[2]);
            CreateStoryNpc(new Vector3(4.4f, 0f, 7.8f), storyNpcs[3]);
            CreateValidationShrine(mapLocations[0], discovery);
            CreateMapDiscoveryMarker(mapLocations[1], discovery);
            // Validation encounter: one instance from each enemy family in the master prompt.
            CreateEnemy(new Vector3(0f, 0f, 7.5f), player.transform, EnemyArchetype.BasicMelee);
            CreateEnemy(new Vector3(-3.5f, 0f, 12f), player.transform, EnemyArchetype.FastAttacker);
            CreateEnemy(new Vector3(4.8f, 0f, 12.8f), player.transform, EnemyArchetype.Heavy);
            CreateEnemy(new Vector3(-6.7f, 0f, 13.5f), player.transform, EnemyArchetype.Ranged);
            CreateEnemy(new Vector3(7.5f, 0f, 19f), player.transform, EnemyArchetype.Flying);
            CreateEnemy(new Vector3(-8.5f, 0f, 20.5f), player.transform, EnemyArchetype.Magical);
            CreateEnemy(new Vector3(8.5f, 0f, 25f), player.transform, EnemyArchetype.Ambush);
            CreateEnemy(new Vector3(-4.5f, 0f, 27f), player.transform, EnemyArchetype.Elite);
            CreateEnemy(new Vector3(4.5f, 0f, 29f), player.transform, EnemyArchetype.RoamingCreature);
            CreateEnemy(new Vector3(0f, 0f, 33f), player.transform, EnemyArchetype.RiftCorrupted);

            GameObject lightObject = new GameObject("Directional Light");
            Light light = lightObject.AddComponent<Light>();
            light.type = LightType.Directional;
            light.intensity = 1.15f;
            lightObject.transform.rotation = Quaternion.Euler(48f, -32f, 0f);

            CreateRegionGate(new Vector3(0f, 0.7f, 24f), regions[1]);

            if (!EditorSceneManager.SaveScene(scene, ScenePath))
                throw new InvalidOperationException("Unity could not save the validation scene.");

            EnsureBuildScene(ScenePath);
            AssetDatabase.SaveAssets();
            AssetDatabase.Refresh();
            Debug.Log("Generated the EOTR graybox gameplay scene. It is a test foundation, not final art or a verified Android build.");
        }

        private static void CreateRegionGate(Vector3 position, WorldRegionDefinition destination)
        {
            GameObject gate = GameObject.CreatePrimitive(PrimitiveType.Cube);
            gate.name = "Region Gate - " + destination.DisplayNameArabic;
            gate.transform.position = position;
            gate.transform.localScale = new Vector3(2.4f, 2.8f, 0.45f);
            gate.AddComponent<WorldRegionGate>().Configure(destination);
        }

        private static void EnsureBuildScene(string scenePath)
        {
            var scenes = new System.Collections.Generic.List<EditorBuildSettingsScene>(EditorBuildSettings.scenes);
            for (int index = 0; index < scenes.Count; index++)
                if (scenes[index].path == scenePath) return;
            scenes.Add(new EditorBuildSettingsScene(scenePath, true));
            EditorBuildSettings.scenes = scenes.ToArray();
        }

        private static void CreateTreasureChest(Vector3 position, PlayerInventory inventory,
            InventoryItemDefinition herb, InventoryItemDefinition ancientKey, string persistentId)
        {
            GameObject chest = GameObject.CreatePrimitive(PrimitiveType.Cube);
            chest.name = "Ancient Treasure Cache - Graybox";
            chest.transform.position = position;
            chest.transform.localScale = new Vector3(0.9f, 0.65f, 0.65f);
            TreasureCache cache = chest.AddComponent<TreasureCache>();
            cache.Configure(inventory, herb, 2, 25, ancientKey, 1, persistentId);
        }

        private static void CreateLockedDoor(Vector3 position, WorldPersistentState state, string persistentId)
        {
            GameObject hinge = new GameObject("Ancient Ruins Locked Door");
            hinge.transform.position = position + Vector3.up * 2f;

            GameObject slab = GameObject.CreatePrimitive(PrimitiveType.Cube);
            slab.name = "Ancient Stone Door";
            slab.transform.SetParent(hinge.transform, false);
            slab.transform.localPosition = new Vector3(1.35f, 0f, 0f);
            slab.transform.localScale = new Vector3(2.7f, 4f, 0.55f);
            hinge.AddComponent<AncientLockedDoorInteractable>().ConfigurePersistentState(state, persistentId);
        }

        private static Transform CreateMovingBridge(Vector3 position)
        {
            GameObject bridge = GameObject.CreatePrimitive(PrimitiveType.Cube);
            bridge.name = "Ancient Mechanism - Retractable Bridge";
            bridge.transform.position = position;
            bridge.transform.localScale = new Vector3(5.5f, 0.35f, 2.2f);
            return bridge.transform;
        }

        private static void CreateAncientLever(Vector3 position, Transform bridge, WorldPersistentState state, string persistentId)
        {
            GameObject leverRoot = new GameObject("Ancient Bridge Lever");
            leverRoot.transform.position = position;

            GameObject baseObject = GameObject.CreatePrimitive(PrimitiveType.Cylinder);
            baseObject.name = "Ancient Lever Base";
            baseObject.transform.SetParent(leverRoot.transform, false);
            baseObject.transform.localPosition = new Vector3(0f, 0.28f, 0f);
            baseObject.transform.localScale = new Vector3(0.8f, 0.28f, 0.8f);
            Collider baseCollider = baseObject.GetComponent<Collider>();
            if (baseCollider != null) baseCollider.enabled = false;

            GameObject handle = GameObject.CreatePrimitive(PrimitiveType.Cylinder);
            handle.name = "Ancient Lever Handle";
            handle.transform.SetParent(leverRoot.transform, false);
            handle.transform.localPosition = new Vector3(0f, 0.95f, 0f);
            handle.transform.localRotation = Quaternion.Euler(0f, 0f, 24f);
            handle.transform.localScale = new Vector3(0.16f, 0.72f, 0.16f);
            Collider handleCollider = handle.GetComponent<Collider>();
            if (handleCollider != null) handleCollider.enabled = false;

            leverRoot.AddComponent<AncientLeverInteractable>()
                .Configure(bridge, new Vector3(0f, 1.45f, 0f), state, persistentId);
            SphereCollider trigger = leverRoot.AddComponent<SphereCollider>();
            trigger.isTrigger = true;
            trigger.radius = 1.5f;
        }

        private static void CreateCampfire(Vector3 position)
        {
            GameObject fireRoot = new GameObject("Restorative Campfire");
            fireRoot.transform.position = position;

            GameObject logs = GameObject.CreatePrimitive(PrimitiveType.Cylinder);
            logs.name = "Campfire Logs";
            logs.transform.SetParent(fireRoot.transform, false);
            logs.transform.localPosition = new Vector3(0f, 0.12f, 0f);
            logs.transform.localScale = new Vector3(0.9f, 0.12f, 0.9f);
            Collider logsCollider = logs.GetComponent<Collider>();
            if (logsCollider != null) logsCollider.enabled = false;

            GameObject flame = GameObject.CreatePrimitive(PrimitiveType.Sphere);
            flame.name = "Campfire Ember";
            flame.transform.SetParent(fireRoot.transform, false);
            flame.transform.localPosition = new Vector3(0f, 0.62f, 0f);
            flame.transform.localScale = new Vector3(0.42f, 0.8f, 0.42f);
            Collider flameCollider = flame.GetComponent<Collider>();
            if (flameCollider != null) flameCollider.enabled = false;

            Light fireLight = fireRoot.AddComponent<Light>();
            fireLight.type = LightType.Point;
            fireLight.color = new Color(1f, 0.38f, 0.12f);
            fireLight.intensity = 1.4f;
            fireLight.range = 7f;
            fireRoot.AddComponent<CampfireRestInteractable>();
            SphereCollider trigger = fireRoot.AddComponent<SphereCollider>();
            trigger.isTrigger = true;
            trigger.radius = 2.4f;
        }

        private static void CreateRiftHazard(Vector3 position)
        {
            GameObject hazard = new GameObject("Rift Ember Vent Hazard");
            hazard.transform.position = position;
            BoxCollider trigger = hazard.AddComponent<BoxCollider>();
            trigger.isTrigger = true;
            trigger.size = new Vector3(2.2f, 0.5f, 2.2f);
            Rigidbody body = hazard.AddComponent<Rigidbody>();
            body.isKinematic = true;
            body.useGravity = false;
            hazard.AddComponent<EnvironmentalHazard>();

            GameObject vent = GameObject.CreatePrimitive(PrimitiveType.Cylinder);
            vent.name = "Rift Ember Vent Grate";
            vent.transform.SetParent(hazard.transform, false);
            vent.transform.localPosition = new Vector3(0f, -0.18f, 0f);
            vent.transform.localScale = new Vector3(1.1f, 0.12f, 1.1f);
            Collider collider = vent.GetComponent<Collider>();
            if (collider != null) collider.enabled = false;

            GameObject ember = GameObject.CreatePrimitive(PrimitiveType.Sphere);
            ember.name = "Rift Ember Vent Core";
            ember.transform.SetParent(hazard.transform, false);
            ember.transform.localPosition = new Vector3(0f, 0.2f, 0f);
            ember.transform.localScale = new Vector3(0.42f, 0.18f, 0.42f);
            Collider emberCollider = ember.GetComponent<Collider>();
            if (emberCollider != null) emberCollider.enabled = false;
        }

        private static void CreateDestructibleRock(Vector3 position, InventoryItemDefinition dropItem, WorldPersistentState state, string persistentId)
        {
            GameObject rock = GameObject.CreatePrimitive(PrimitiveType.Sphere);
            rock.name = "Destructible Riftstone Deposit";
            rock.transform.position = position;
            rock.transform.localScale = new Vector3(1.25f, 1.05f, 1.25f);
            CombatHealth durability = rock.AddComponent<CombatHealth>();
            durability.SetCurrentHealth(55f);
            rock.AddComponent<DestructibleWorldObject>().Configure(
                dropItem != null ? dropItem.ItemId : "item.iron_ore",
                "خام حديد", "Iron Ore", 2, state, persistentId);
        }

        private static void CreateMapDiscoveryMarker(WorldMapLocationDefinition location,
            WorldDiscoveryState discovery)
        {
            if (location == null) return;
            GameObject marker = new GameObject("Exploration Discovery Trigger - " + location.LocationId);
            marker.transform.position = location.WorldPosition;
            SphereCollider trigger = marker.AddComponent<SphereCollider>();
            trigger.isTrigger = true;
            trigger.radius = 3.0f;
            marker.AddComponent<WorldMapDiscoveryTrigger>().Configure(location, discovery);
        }

        private static void CreateValidationShrine(WorldMapLocationDefinition location,
            WorldDiscoveryState discovery)
        {
            if (location == null) return;
            GameObject shrine = GameObject.CreatePrimitive(PrimitiveType.Cylinder);
            shrine.name = "Ancient Shrine - Graybox";
            shrine.transform.position = location.WorldPosition;
            shrine.transform.localScale = new Vector3(0.9f, 0.24f, 0.9f);
            shrine.AddComponent<WorldShrineInteractable>().Configure(location, discovery);
            GameObject crystal = GameObject.CreatePrimitive(PrimitiveType.Sphere);
            crystal.transform.SetParent(shrine.transform, false);
            crystal.transform.localPosition = new Vector3(0f, 1.15f, 0f);
            crystal.transform.localScale = Vector3.one * 0.48f;
            Collider crystalCollider = crystal.GetComponent<Collider>();
            if (crystalCollider != null) crystalCollider.enabled = false;
            GameObject marker = new GameObject("Shrine Discovery Trigger");
            marker.transform.position = location.WorldPosition;
            SphereCollider trigger = marker.AddComponent<SphereCollider>();
            trigger.isTrigger = true;
            trigger.radius = 3.4f;
            marker.AddComponent<WorldMapDiscoveryTrigger>().Configure(location, discovery);
        }

        private static void CreateShopkeeper(Vector3 position, ShopRole role,
            string arabicName, string englishName)
        {
            GameObject shopkeeper = GameObject.CreatePrimitive(PrimitiveType.Capsule);
            shopkeeper.name = role + " - " + englishName;
            shopkeeper.transform.position = position;
            shopkeeper.transform.localScale = new Vector3(0.78f, 0.95f, 0.78f);
            shopkeeper.AddComponent<ShopkeeperInteractable>().Configure(role, arabicName, englishName);
        }

        private static void CreateCraftingStation(Vector3 position)
        {
            GameObject station = GameObject.CreatePrimitive(PrimitiveType.Cube);
            station.name = "Riftwood Crafting Table";
            station.transform.position = position + Vector3.up * 0.55f;
            station.transform.localScale = new Vector3(1.8f, 1.1f, 0.9f);
            station.AddComponent<CraftingStationInteractable>();

            GameObject anvil = GameObject.CreatePrimitive(PrimitiveType.Cylinder);
            anvil.name = "Crafting Table Anvil";
            anvil.transform.position = station.transform.position + Vector3.up * 0.67f;
            anvil.transform.localScale = new Vector3(0.44f, 0.15f, 0.44f);
            Collider collider = anvil.GetComponent<Collider>();
            if (collider != null) collider.enabled = false;
        }

        private static void CreateResourceNode(Vector3 position, PrimitiveType primitive,
            string itemId, string arabicName, string englishName, int quantity)
        {
            GameObject node = GameObject.CreatePrimitive(primitive);
            node.name = "Gatherable Resource - " + englishName;
            node.transform.position = position;
            node.transform.localScale = primitive == PrimitiveType.Sphere
                ? Vector3.one * 0.55f
                : new Vector3(0.55f, 0.72f, 0.55f);
            node.AddComponent<ResourceNodeInteractable>().Configure(
                itemId, arabicName, englishName, quantity);
        }

        private static void CreateStoryNpc(Vector3 position, NPCDefinition definition)
        {
            GameObject npc = GameObject.CreatePrimitive(PrimitiveType.Capsule);
            npc.name = definition != null ? definition.DisplayName : "Mira - Graybox NPC";
            npc.transform.position = position;
            npc.transform.localScale = new Vector3(0.78f, 0.95f, 0.78f);
            npc.AddComponent<NPCInteractable>().Configure(definition);
        }

        private static void CreateEnemy(Vector3 position, Transform target, EnemyArchetype archetype)
        {
            GameObject enemy = new GameObject(archetype + " - Graybox Enemy");
            enemy.transform.position = position;

            CharacterController controller = enemy.AddComponent<CharacterController>();
            controller.height = archetype == EnemyArchetype.Flying ? 1.85f : 2.3f;
            controller.radius = archetype == EnemyArchetype.Heavy || archetype == EnemyArchetype.Elite
                ? 0.58f : 0.43f;
            controller.center = new Vector3(0f, controller.height * 0.49f, 0f);
            controller.stepOffset = 0.25f;

            CombatHealth health = enemy.AddComponent<CombatHealth>();
            if (archetype == EnemyArchetype.Heavy)
                health.SetMaximumHealth(145f);
            else if (archetype == EnemyArchetype.Elite)
                health.SetMaximumHealth(125f);
            else
                health.SetMaximumHealth(80f);

            Color shell;
            Color glow;
            Vector3 scale = Vector3.one;
            bool flying = archetype == EnemyArchetype.Flying;
            GetEnemyPalette(archetype, out shell, out glow, out scale);

            ProceduralRiftCreature creature = enemy.AddComponent<ProceduralRiftCreature>();
            creature.ConfigureVariant(shell, glow, scale, flying);

            EnemyBrain brain = enemy.AddComponent<EnemyBrain>();
            brain.ConfigureArchetype(archetype);
            brain.SetTarget(target);
        }

        private static void GetEnemyPalette(EnemyArchetype archetype,
            out Color shell, out Color glow, out Vector3 scale)
        {
            scale = Vector3.one;
            switch (archetype)
            {
                case EnemyArchetype.FastAttacker:
                    shell = new Color(0.07f, 0.15f, 0.23f);
                    glow = new Color(0.1f, 0.86f, 1f);
                    scale = new Vector3(0.78f, 0.88f, 0.78f);
                    break;
                case EnemyArchetype.Heavy:
                    shell = new Color(0.22f, 0.075f, 0.06f);
                    glow = new Color(1f, 0.28f, 0.08f);
                    scale = new Vector3(1.48f, 1.42f, 1.5f);
                    break;
                case EnemyArchetype.Ranged:
                    shell = new Color(0.07f, 0.18f, 0.11f);
                    glow = new Color(0.24f, 0.88f, 0.42f);
                    scale = new Vector3(0.94f, 1.05f, 0.92f);
                    break;
                case EnemyArchetype.Flying:
                    shell = new Color(0.12f, 0.18f, 0.28f);
                    glow = new Color(0.38f, 0.82f, 1f);
                    scale = new Vector3(0.9f, 0.78f, 0.9f);
                    break;
                case EnemyArchetype.Magical:
                    shell = new Color(0.17f, 0.08f, 0.28f);
                    glow = new Color(0.82f, 0.3f, 1f);
                    break;
                case EnemyArchetype.Ambush:
                    shell = new Color(0.08f, 0.13f, 0.09f);
                    glow = new Color(0.58f, 0.92f, 0.18f);
                    scale = new Vector3(0.85f, 0.9f, 0.85f);
                    break;
                case EnemyArchetype.Elite:
                    shell = new Color(0.22f, 0.12f, 0.045f);
                    glow = new Color(1f, 0.72f, 0.12f);
                    scale = new Vector3(1.16f, 1.2f, 1.16f);
                    break;
                case EnemyArchetype.RoamingCreature:
                    shell = new Color(0.12f, 0.17f, 0.1f);
                    glow = new Color(0.64f, 0.72f, 0.28f);
                    break;
                case EnemyArchetype.RiftCorrupted:
                    shell = new Color(0.1f, 0.035f, 0.18f);
                    glow = new Color(0.95f, 0.04f, 0.78f);
                    scale = new Vector3(1.08f, 1.12f, 1.08f);
                    break;
                default:
                    shell = new Color(0.1f, 0.065f, 0.15f);
                    glow = new Color(0.38f, 0.025f, 0.72f);
                    break;
            }
        }

        private static void CreateTree(Vector3 position, float height)
        {
            GameObject tree = new GameObject("Graybox Forest Tree");
            tree.transform.position = position;
            GameObject trunk = GameObject.CreatePrimitive(PrimitiveType.Cylinder);
            trunk.name = "Tree Trunk - Placeholder";
            trunk.transform.SetParent(tree.transform, false);
            trunk.transform.localPosition = new Vector3(0f, height * 0.48f, 0f);
            trunk.transform.localScale = new Vector3(0.22f, height * 0.48f, 0.22f);

            GameObject canopy = GameObject.CreatePrimitive(PrimitiveType.Sphere);
            canopy.name = "Tree Canopy - Placeholder";
            canopy.transform.SetParent(tree.transform, false);
            canopy.transform.localPosition = new Vector3(0f, height * 1.18f, 0f);
            canopy.transform.localScale = new Vector3(height * 0.76f, height * 0.90f, height * 0.76f);
        }

        private static void CreateRocks(Vector3 position, float scale)
        {
            GameObject rock = GameObject.CreatePrimitive(PrimitiveType.Sphere);
            rock.name = "Forest Rock - Placeholder";
            rock.transform.position = position + new Vector3(0f, scale * 0.35f, 0f);
            rock.transform.localScale = new Vector3(scale * 1.4f, scale * 0.8f, scale);
            rock.transform.rotation = Quaternion.Euler(12f, 28f, 8f);
        }

        private static void CreateRuinPillar(Vector3 position)
        {
            GameObject pillar = GameObject.CreatePrimitive(PrimitiveType.Cube);
            pillar.name = "Ancient Ruin Pillar - Placeholder";
            pillar.transform.position = position + new Vector3(0f, 1.2f, 0f);
            pillar.transform.localScale = new Vector3(0.85f, 2.4f, 0.85f);
        }

        private static TransformationVisualSet CreateGeneratedTransformationVisualSet(
            GameObject player, ProceduralStickWarrior fallbackWarrior, ThirdPersonPlayerMotor motor)
        {
            const string prefabFolder = "Assets/EchoesOfTheRift/Prefabs/Generated/";
            string[] formNames =
            {
                "RiftAwakening",
                "WildheartAscension",
                "AstralAscendant",
                "RiftSovereign"
            };
            TransformationForm[] forms =
            {
                TransformationForm.RiftAwakening,
                TransformationForm.WildheartAscension,
                TransformationForm.AstralAscendant,
                TransformationForm.RiftSovereign
            };

            GameObject[] prefabs = new GameObject[formNames.Length];
            for (int index = 0; index < formNames.Length; index++)
            {
                string path = prefabFolder + "EOTR_Hero_" + formNames[index] + ".prefab";
                prefabs[index] = AssetDatabase.LoadAssetAtPath<GameObject>(path);
                if (prefabs[index] == null)
                {
                    Debug.LogWarning(
                        "Generated Blender hero prefab is not available yet: " + path +
                        ". The validation scene will retain its procedural graybox fallback.");
                    return null;
                }
            }

            TransformationVisualEntry[] entries = new TransformationVisualEntry[formNames.Length];
            for (int index = 0; index < formNames.Length; index++)
            {
                GameObject visualRoot = UnityEngine.Object.Instantiate(
                    prefabs[index], player.transform, false);
                visualRoot.name = "TransformationVisual_" + formNames[index];
                visualRoot.transform.localPosition = Vector3.zero;
                visualRoot.transform.localRotation = Quaternion.identity;
                // The Blender source is authored at full metre scale; fit the skinned model
                // to the existing 1.9 m mobile CharacterController without scaling gameplay.
                visualRoot.transform.localScale = Vector3.one * 0.78f;
                SetLayerRecursively(visualRoot.transform, PlayerLayer);
                visualRoot.SetActive(false);

                entries[index] = new TransformationVisualEntry
                {
                    Form = forms[index],
                    VisualRoot = visualRoot
                };
            }

            Transform fallbackRoot = fallbackWarrior != null
                ? fallbackWarrior.transform.Find("Procedural Warrior Blockout Rig")
                : null;
            if (fallbackRoot == null)
            {
                Debug.LogWarning(
                    "Procedural hero fallback root was not found. Generated transformation models will not be wired.");
                for (int index = 0; index < entries.Length; index++)
                    UnityEngine.Object.DestroyImmediate(entries[index].VisualRoot);
                return null;
            }

            TransformationVisualSet visualSet = player.AddComponent<TransformationVisualSet>();
            visualSet.Configure(fallbackRoot.gameObject, entries, motor);
            return visualSet;
        }

        private static void SetLayerRecursively(Transform root, int layer)
        {
            root.gameObject.layer = layer;
            for (int index = 0; index < root.childCount; index++)
                SetLayerRecursively(root.GetChild(index), layer);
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