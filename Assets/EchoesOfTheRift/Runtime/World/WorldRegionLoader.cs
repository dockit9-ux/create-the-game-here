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
            // PlayerSaveController.Start restores the persisted transform before this continuation.
            yield return null;
            if (saveController == null || knownRegions == null) yield break;

            WorldRegionDefinition saved = FindRegion(saveController.CurrentRegion);
            if (saved == null || !Application.CanStreamedLevelBeLoaded(saved.SceneName))
                yield break;

            Vector3 savedPosition = player != null ? player.position : transform.position;
            Quaternion savedRotation = player != null ? player.rotation : transform.rotation;
            yield return LoadRegionRoutine(saved, true, savedPosition, savedRotation, null, null);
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
                isLoading || activeRegionScene == region.SceneName)
                return false;

            if (!Application.CanStreamedLevelBeLoaded(region.SceneName))
            {
                Debug.LogError("Region scene is not in Build Settings: " + region.SceneName, this);
                return false;
            }

            StartCoroutine(LoadRegionRoutine(region, false, Vector3.zero, Quaternion.identity, null, null));
            return true;
        }

        public bool LoadRegionAt(WorldRegionDefinition region, Vector3 position, Quaternion rotation)
        {
            if (region == null || string.IsNullOrWhiteSpace(region.SceneName) || isLoading)
                return false;

            if (activeRegionScene == region.SceneName)
            {
                if (player != null) player.SetPositionAndRotation(position, rotation);
                saveController?.SetCurrentRegion(region.RegionId);
                discoveryState?.MarkDiscovered(region.RegionId);
                if (saveController != null && !saveController.SaveNow(out string error))
                    Debug.LogWarning("Fast-travel checkpoint failed: " + error, this);
                return true;
            }

            if (!Application.CanStreamedLevelBeLoaded(region.SceneName))
            {
                Debug.LogError("Fast-travel destination is not in Build Settings: " + region.SceneName, this);
                return false;
            }

            StartCoroutine(LoadRegionRoutine(region, false, Vector3.zero, Quaternion.identity,
                position, rotation));
            return true;
        }

        private IEnumerator LoadRegionRoutine(WorldRegionDefinition region,
            bool preserveSavedPosition, Vector3 savedPosition, Quaternion savedRotation,
            Vector3? overridePosition, Quaternion? overrideRotation)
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

            if (!SceneManager.SetActiveScene(targetScene))
            {
                isLoading = false;
                Debug.LogError("Could not make the region scene active: " + region.SceneName, this);
                yield break;
            }

            RegionSpawnPoint spawn = FindSpawnPoint(targetScene, region.RegionId);
            if (player != null)
            {
                if (preserveSavedPosition)
                    player.SetPositionAndRotation(savedPosition, savedRotation);
                else if (overridePosition.HasValue && overrideRotation.HasValue)
                    player.SetPositionAndRotation(overridePosition.Value, overrideRotation.Value);
                else if (spawn != null)
                    player.SetPositionAndRotation(spawn.transform.position, spawn.transform.rotation);
            }

            activeRegionScene = region.SceneName;
            saveController?.SetCurrentRegion(region.RegionId);
            discoveryState?.MarkDiscovered(region.RegionId);

            if (!string.IsNullOrEmpty(previousSceneName) && previousSceneName != activeRegionScene)
            {
                AsyncOperation unload = SceneManager.UnloadSceneAsync(previousSceneName);
                if (unload != null)
                    while (!unload.isDone) yield return null;
            }

            // A transition is a checkpoint; preserve the restored transform on the first load.
            if (saveController != null && !saveController.SaveNow(out string saveError))
                Debug.LogWarning("Region loaded, but checkpoint save failed: " + saveError, this);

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
                    if (points[index] != null && points[index].RegionId == id)
                        return points[index];
            }
            return null;
        }
    }
}