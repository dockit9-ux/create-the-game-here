from pathlib import Path
import re
import unittest


ROOT = Path(__file__).resolve().parents[1]


def read(relative: str) -> str:
    return (ROOT / relative).read_text(encoding="utf-8")


class WorldRegionLoaderContractTests(unittest.TestCase):
    @classmethod
    def setUpClass(cls):
        cls.loader = read("godot/Scripts/World/WorldRegionLoader.cs")

    def method(self, name: str, next_name: str) -> str:
        match = re.search(rf"(?m)^    private [^\n]+\b{name}\(", self.loader)
        if match is None:
            raise AssertionError(f"private method {name} was not found")
        end_match = re.search(r"(?m)^    private [^\n]+\(", self.loader[match.end():])
        end = match.end() + end_match.start() if end_match else len(self.loader)
        return self.loader[match.start():end]

    def test_regions_are_requested_asynchronously_and_loaded_only_as_authored_scenes(self):
        begin = self.method("BeginLoad", "CompleteLoad")
        self.assertIn("WorldService.Instance.HasOriginalEnvironment(normalized)", begin)
        self.assertIn("RegionSceneCatalog.TryGetScenePath(normalized", begin)
        self.assertIn('ResourceLoader.Exists(scenePath, "PackedScene")', begin)
        self.assertIn("ResourceLoader.LoadThreadedRequest(", begin)
        self.assertIn("LoadThreadedGetStatus", self.loader)
        self.assertNotIn("new WorldBuilder", self.loader)

    def test_new_region_candidate_must_satisfy_the_readiness_contract_before_swap(self):
        complete = self.method("CompleteLoad", "PollCandidateRegion")
        poll = self.method("PollCandidateRegion", "ResolveCandidateSpawnTransform")
        self.assertIn("ResourceLoader.LoadThreadedGet(_pendingScenePath)", complete)
        self.assertIn("instance is not Node3D regionRoot", complete)
        self.assertIn("regionRoot is not IWorldRegionScene", complete)
        self.assertIn("_candidateRegionRoot = regionRoot", complete)
        self.assertIn("if (!readiness.EnvironmentReady)", poll)
        self.assertIn("return;", poll)
        readiness_gate = poll.index("if (!readiness.EnvironmentReady)")
        previous_free = poll.index("_activeRegionRoot.QueueFree()")
        self.assertLess(readiness_gate, previous_free)

    def test_previous_region_is_released_only_after_candidate_readiness(self):
        poll = self.method("PollCandidateRegion", "ResolveCandidateSpawnTransform")
        ready_marker = "if (!readiness.EnvironmentReady)"
        free_marker = "_activeRegionRoot.QueueFree()"
        active_commit = "_activeRegionRoot = readyRegion"
        self.assertLess(poll.index(ready_marker), poll.index(free_marker))
        self.assertLess(poll.index(free_marker), poll.index(active_commit))
        self.assertIn("ClearPending();", poll)
        self.assertIn("RegionLoadCompleted?.Invoke(completedRegion)", poll)

    def test_failed_candidate_is_discarded_without_committing_destination_state(self):
        fail = self.method("FailPending", "FailRegion")
        self.assertIn("_candidateRegionRoot.QueueFree()", fail)
        self.assertIn("_candidateRegionRoot = null", fail)
        self.assertIn("ClearPending()", fail)
        self.assertIn("SetPlayerLoadingState(false)", fail)
        self.assertIn("RegionLoadFailed?.Invoke(failedRegion, reason)", fail)
        self.assertNotIn("CommitRegionTransition", fail)
        self.assertNotIn("_activeRegionRoot =", fail)
        self.assertNotIn("_activeRegionId =", fail)
        self.assertNotIn("GameState.Instance.PlayerPosition =", fail)

    def test_spawn_transform_and_save_commit_happen_after_the_ready_candidate(self):
        poll = self.method("PollCandidateRegion", "ResolveCandidateSpawnTransform")
        spawn = poll.index("ResolveCandidateSpawnTransform(")
        free = poll.index("_activeRegionRoot.QueueFree()")
        commit = poll.index("CommitRegionTransition(")
        restore = poll.index("RestorePlayerAfterLoad(")
        self.assertLess(spawn, free)
        self.assertLess(free, commit)
        self.assertLess(commit, restore)
        self.assertIn("GameState.Instance.PlayerPosition = destinationPosition", poll)
        self.assertIn("GameState.Instance.PlayerRotation = destinationRotation", poll)


if __name__ == "__main__":
    unittest.main()
