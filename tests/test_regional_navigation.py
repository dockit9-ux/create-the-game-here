import unittest
from pathlib import Path

ROOT = Path(__file__).resolve().parents[1]


def read(path: str) -> str:
    return (ROOT / path).read_text(encoding="utf-8")


class RegionalNavigationTests(unittest.TestCase):
    @classmethod
    def setUpClass(cls):
        cls.builder = read("godot/Scripts/World/RegionalNavigationBuilder.cs")
        cls.world = read("godot/Scripts/World/WorldBuilder.cs")
        cls.enemy = read("godot/Scripts/Actors/EnemyCharacter.cs")
        cls.enemy_scene = read("godot/scenes/actors/enemy.tscn")
        cls.runner = read("godot/Scripts/Tests/TestRunner.cs")

    def test_world_region_readiness_waits_for_bake_and_navigation_server_sync(self):
        self.assertIn("RegionalNavigationBuilder", self.world)
        self.assertIn("PollNavigationReadiness()", self.world)
        self.assertIn("EnvironmentReady = false", self.world)
        self.assertIn("_navigationBuilder.IsReady", self.world)
        self.assertIn("EnvironmentReady = true", self.world)

    def test_navigation_bakes_only_mobile_static_collision_geometry_asynchronously(self):
        self.assertIn("NavigationRegion3D", self.builder)
        self.assertIn("Callable.From(StartBakeAfterTreeReady).CallDeferred()", self.builder)
        self.assertIn("private void StartBakeAfterTreeReady()", self.builder)
        self.assertIn("!_navigationRegion.IsInsideTree()", self.builder)
        self.assertIn("!_geometryRoot.IsInsideTree()", self.builder)
        self.assertIn("NavigationMeshSourceGeometryData3D", self.builder)
        self.assertIn("AppendStaticCollisionGeometry(", self.builder)
        self.assertIn("collision.Shape is ConcavePolygonShape3D concave", self.builder)
        self.assertIn("_sourceGeometryData!.AddFaces(faces, nodeToRegion)", self.builder)
        self.assertIn("Vector3[] collisionFaces = collisionMesh.GetFaces()", self.builder)
        self.assertIn("_sourceGeometryData!.AddFaces(collisionFaces, nodeToRegion)", self.builder)
        self.assertNotIn("_sourceGeometryData!.AddMesh(collisionMesh, nodeToRegion)", self.builder)
        self.assertIn("NavigationServer3D.BakeFromSourceGeometryDataAsync(", self.builder)
        self.assertIn("Callable.From(OnBakeFinished)", self.builder)
        self.assertIn("TryGetTransformFromAncestor(", self.builder)
        self.assertIn("AffineInverse()", self.builder)
        self.assertNotIn("NavigationServer3D.ParseSourceGeometryData(", self.builder)
        self.assertNotIn("_geometryRoot.Reparent(", self.builder)
        self.assertNotIn("_navigationRegion.BakeNavigationMesh(onThread: true)", self.builder)
        self.assertIn('mesh.Set("geometry_parsed_geometry_type", 1)', self.builder)
        self.assertIn('mesh.Set("geometry_source_geometry_mode", 0)', self.builder)
        self.assertIn("GeometryCollisionMask = 1", self.builder)
        self.assertIn("AgentRadius = .5f", self.builder)
        self.assertIn("FilterLedgeSpans = true", self.builder)
        self.assertIn("NavigationServer3D.MapGetIterationId", self.builder)
        self.assertIn("NavigationServer3D.RegionGetIterationId", self.builder)
        self.assertIn("_mapIterationBeforeBake", self.builder)
        self.assertIn("_regionIterationBeforeBake", self.builder)
        self.assertIn("MapGetClosestPointOwner", self.builder)
        self.assertIn("bool mapSynchronized = mapChangedAfterBake && regionChangedAfterBake", self.builder)
        self.assertIn("if (mapSynchronized)", self.builder)
        self.assertIn("if (mapSynchronized && regionRegistered && mergedMapOwnsSample)", self.builder)
        self.assertLess(
            self.builder.index("if (mapSynchronized)"),
            self.builder.index("NavigationServer3D.RegionGetRandomPoint("))
        self.assertIn("mergedMapOwnsSample", self.builder)

    def test_enemy_chase_patrol_and_roaming_use_navigation_agent_paths(self):
        self.assertIn('GetNodeOrNull<NavigationAgent3D>("NavigationAgent3D")', self.enemy)
        self.assertIn("SetNavigationDestination(Target.GlobalPosition)", self.enemy)
        self.assertIn("SetNavigationDestination(destination)", self.enemy)
        self.assertIn("SetNavigationDestination(_roamDestination)", self.enemy)
        self.assertIn("_navigation.GetNextPathPosition()", self.enemy)
        self.assertIn("ResolveNavigationDirection(movementDirection)", self.enemy)
        self.assertIn("NavigationAgent3D", self.enemy_scene)

    def test_runtime_acceptance_bakes_a_floor_and_queries_a_path(self):
        self.assertIn("TestNavigationMeshBakingAndPathfinding()", self.runner)
        self.assertIn("region.BakeNavigationMesh(onThread: false)", self.runner)
        self.assertIn("navigationMesh.GetPolygonCount() > 0", self.runner)
        self.assertIn("NavigationServer3D.MapGetClosestPoint(", self.runner)
        self.assertIn("NavigationServer3D.MapGetRegions(", self.runner)
        self.assertIn("region.SetNavigationMap(expectedWorldMap)", self.runner)
        self.assertIn("NavigationServer3D.MapSetCellSize(expectedWorldMap, navigationMesh.CellSize)", self.runner)
        self.assertIn("NavigationServer3D.MapSetCellHeight(expectedWorldMap, navigationMesh.CellHeight)", self.runner)
        self.assertIn("NavigationServer3D.MapSetActive(expectedWorldMap, true)", self.runner)
        self.assertIn("NavigationServer3D.MapIsActive(synchronizedMap)", self.runner)
        self.assertIn("mapIterationBeforeBake", self.runner)
        self.assertIn("regionIterationBeforeBake", self.runner)
        self.assertIn("serverSynchronized", self.runner)
        self.assertIn("mapOwnsRegionSample", self.runner)
        self.assertIn("await ToSignal(GetTree(), SceneTree.SignalName.PhysicsFrame)", self.runner)
        self.assertIn("NavigationServer3D.RegionSetEnabled(region.GetRid(), true)", self.runner)
        self.assertIn("NavigationServer3D.RegionGetEnabled(region.GetRid())", self.runner)
        self.assertIn("NavigationServer3D.RegionGetNavigationLayers(region.GetRid())", self.runner)
        self.assertIn("NavigationServer3D.RegionGetRandomPoint", self.runner)
        self.assertIn("if (!serverSynchronized)", self.runner)
        self.assertIn("if (!regionRegistered)", self.runner)
        self.assertIn("if (!mapOwnsRegionSample)", self.runner)
        self.assertIn("serverSynchronized =\n                    mapIteration > mapIterationBeforeBake", self.runner)
        self.assertIn("NavigationServer3D.MapGetClosestPointOwner", self.runner)
        method_start = self.runner.index("private async Task<bool> TestNavigationMeshBakingAndPathfinding()")
        method_end = self.runner.find("\n    private ", method_start + 1)
        navigation_test = self.runner[method_start:method_end if method_end >= 0 else None]
        self.assertLess(
            navigation_test.index("if (!serverSynchronized)"),
            navigation_test.index("NavigationServer3D.MapGetRegions(synchronizedMap)"))
        self.assertLess(
            navigation_test.index("if (!mapOwnsRegionSample)"),
            navigation_test.index("NavigationServer3D.MapGetPath("))
        self.assertIn("NavigationServer3D.MapSetActive(worldNavigationMap, true)", self.builder)
        self.assertIn("NavigationServer3D.MapGetCellSize(synchronizedMap)", self.runner)
        self.assertIn("NavigationServer3D.MapGetCellHeight(synchronizedMap)", self.runner)
        self.assertIn("regionRegistered", self.runner)
        self.assertIn("NavigationServer3D.MapSetCellSize(worldNavigationMap, mesh.CellSize)", self.builder)
        self.assertIn("NavigationServer3D.MapSetCellHeight(worldNavigationMap, mesh.CellHeight)", self.builder)
        self.assertIn("NavigationServer3D.MapGetPath(", self.runner)
        self.assertIn("[EOTR][NAV_TEST]", self.runner)
        self.assertIn("path.Length >= 2", self.runner)


if __name__ == "__main__":
    unittest.main()
