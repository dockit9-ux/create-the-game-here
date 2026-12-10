using System.Collections;
using UnityEngine;
using UnityEngine.SceneManagement;
using EchoesOfTheRift.Save;

namespace EchoesOfTheRift.World
{
    [DisallowMultipleComponent]
    public sealed class WorldRegionLoader : MonoBehaviour
    {
        [SerializeField] private Transform player;
        [SerializeField] private PlayerSaveController saveController;
        [SerializeField] private WorldDiscoveryState discoveryState;
        [SerializeField] private WorldRegionDefinition[] knownRegions;

        private string activeRegionScene;
        private bool isLoading;
        public bool IsLoading => isLoading;
        public string ActiveRegionScene => activeRegionScene;

        private void Awake()
        {
            if (player == null) player = transform;
            if (saveController == null) saveController = GetComponent<PlayerSaveController>();
            if (discoveryState == null) discoveryState = GetComponent<WorldDiscoveryState>();
        }

        private IEnumerator Start()
        {
            // Wait for PlayerSaveController.Start to restore the last saved region first.
            yield return null;
            if (saveController == null || knownRegions == null) yield break;
            WorldRegionDefinition saved = FindRegion(saveController.CurrentRegion);
            if (saved != null && Application.CanStreamedLevelBeLoaded(saved.SceneName))
                LoadRegion(saved);
        }

        public void Configure(Transform actor, PlayerSaveController save,
            WorldDiscoveryState discovery, WorldRegionDefinition[] regions)
        {
            player = actor;
            saveController = save;
            discoveryState = discovery;
            knownRegions = regions;
        }

        public bool LoadRegion(WorldRegionDefinition region)
        {
            if (region == null || string.IsNullOrWhiteSpace(region.SceneName) ||
                isLoading || activeRegionScene == region.SceneName) return false;
            if (!Application.CanStreamedLevelBeLoaded(region.SceneName))
            {
                Debug.LogError("Region scene is not in Build Settings: " + region.SceneName, this);
                return false;
            }
            StartCoroutine(LoadRegionRoutine(region));
            return true;
        }

        private IEnumerator LoadRegionRoutine(WorldRegionDefinition region)
        {
            isLoading = true;
            string previousSceneName = activeRegionScene;
            Scene targetScene = SceneManager.GetSceneByName(region.SceneName);

            if (!targetScene.IsValid() || !targetScene.isLoaded)
            {
                AsyncOperation load = SceneManager.LoadSceneAsync(region.SceneName, LoadSceneMode.Additive);
                if (load == null)
                {
                    isLoading = false;
                    Debug.LogError("Could not start additive scene loading: " + region.SceneName, this);
                    yield break;
                }
                while (!load.isDone) yield return null;
                targetScene = SceneManager.GetSceneByName(region.SceneName);
            }

            if (!targetScene.IsValid() || !targetScene.isLoaded)
            {
                isLoading = false;
                Debug.LogError("Region scene did not become valid: " + region.SceneName, this);
                yield break;
            }

            SceneManager.SetActiveScene(targetScene);
            RegionSpawnPoint spawn = FindSpawnPoint(targetScene, region.RegionId);
            if (player != null && spawn != null)
                player.SetPositionAndRotation(spawn.transform.position, spawn.transform.rotation);

            activeRegionScene = region.SceneName;
            saveController?.SetCurrentRegion(region.RegionId);
            discoveryState?.MarkDiscovered(region.RegionId);

            if (!string.IsNullOrEmpty(previousSceneName) && previousSceneName != activeRegionScene)
            {
                AsyncOperation unload = SceneManager.UnloadSceneAsync(previousSceneName);
                if (unload != null) while (!unload.isDone) yield return null;
            }
            isLoading = false;
        }

        private WorldRegionDefinition FindRegion(string id)
        {
            if (knownRegions == null) return null;
            for (int index = 0; index < knownRegions.Length; index++)
                if (knownRegions[index] != null && knownRegions[index].RegionId == id)
                    return knownRegions[index];
            return null;
        }

        private static RegionSpawnPoint FindSpawnPoint(Scene scene, string id)
        {
            GameObject[] roots = scene.GetRootGameObjects();
            for (int root = 0; root < roots.Length; root++)
            {
                RegionSpawnPoint[] points = roots[root].GetComponentsInChildren<RegionSpawnPoint>(true);
                for (int index = 0; index < points.Length; index++)
                    if (points[index] != null && points[index].RegionId == id) return points[index];
            }
            return null;
        }
    }
}