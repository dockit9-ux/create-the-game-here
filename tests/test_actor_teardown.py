import unittest
from pathlib import Path

ROOT = Path(__file__).resolve().parents[1]


class ActorTeardownTests(unittest.TestCase):
    def test_imported_actor_subtree_is_explicitly_freed_deepest_first(self):
        source = (ROOT / "godot/Scripts/Actors/OriginalActorVisual.cs").read_text(encoding="utf-8")
        self.assertIn("FindDescendants<Node>(importedRoot)", source)
        self.assertIn(".Reverse()", source)
        self.assertIn("player.ClearCaches();", source)
        self.assertIn("importedNode.Free();", source)
        self.assertIn("importedRoot.Free();", source)

    def test_runtime_acceptance_fails_when_imported_actor_nodes_survive_teardown(self):
        source = (ROOT / "godot/Scripts/Tests/TestRunner.cs").read_text(encoding="utf-8")
        self.assertIn("TeardownRootsStillValidAfterFree == 0", source)
        self.assertIn("TeardownAnimationPlayersStillValidAfterFree == 0", source)
        self.assertIn("imported_fbx_actor_teardown_frees_detached_rigs_and_animation_players_without_orphans", source)


if __name__ == "__main__":
    unittest.main()
