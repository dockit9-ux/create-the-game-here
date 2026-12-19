using Godot;

namespace EchoesOfTheRift.World;

/// <summary>
/// Builds one region-local Recast navigation mesh from the authored static
/// collision FBXs. Baking is asynchronous, and the region is not considered
/// ready until both the mesh and NavigationServer map have synchronized.
/// </summary>
public partial class RegionalNavigationBuilder : Node3D
{
    private Node3D? _geometryRoot;
    private NavigationRegion3D? _navigationRegion;
    private bool _bakeFinished;
    private int _physicsFramesAfterBake;

    public string RegionId { get; private set; } = "";
    public string Failure { get; private set; } = "";
    public bool IsReady { get; private set; }
    public int PolygonCount =>
        _navigationRegion?.NavigationMesh?.GetPolygonCount() ?? 0;

    public void Configure(Node3D geometryRoot, string regionId)
    {
        if (IsInsideTree())
            throw new InvalidOperationException(
                "Regional navigation must be configured before entering the scene tree.");

        _geometryRoot = geometryRoot ??
            throw new ArgumentNullException(nameof(geometryRoot));
        RegionId = string.IsNullOrWhiteSpace(regionId) ? "" : regionId.Trim();
    }

    public override void _Ready()
    {
        if (_geometryRoot is null ||
            !GodotObject.IsInstanceValid(_geometryRoot) ||
            !_geometryRoot.IsInsideTree() ||
            string.IsNullOrWhiteSpace(RegionId))
        {
            Fail("Regional navigation requires an imported art root and a valid region ID.");
            return;
        }

        var mesh = new NavigationMesh
        {
            AgentRadius = .5f,
            AgentHeight = 2.0f,
            AgentMaxClimb = .25f,
            AgentMaxSlope = 43f,
            CellSize = .50f,
            CellHeight = .25f,
            RegionMinSize = 4f,
            RegionMergeSize = 20f,
            FilterLedgeSpans = true,
            FilterLowHangingObstacles = true,
            FilterWalkableLowHeightSpans = true,
            GeometryCollisionMask = 1
        };

        // Parse StaticBody3D collision only. Imported visual LODs, moving
        // actors, particles and GPU foliage are not navigation geometry.
        mesh.Set("geometry_parsed_geometry_type", 1);
        mesh.Set("geometry_source_geometry_mode", 0);

        // Godot requires a map's rasterizer cell dimensions to match every
        // NavigationMesh uploaded to it. The same mobile profile is used by all
        // five regions, so configure the World3D map before registering this one.
        Rid worldNavigationMap = GetWorld3D().NavigationMap;
        NavigationServer3D.MapSetCellSize(worldNavigationMap, mesh.CellSize);
        NavigationServer3D.MapSetCellHeight(worldNavigationMap, mesh.CellHeight);
        NavigationServer3D.MapSetActive(worldNavigationMap, true);

        _navigationRegion = new NavigationRegion3D
        {
            Name = "NavigationRegion_" + RegionId,
            NavigationMesh = mesh,
            NavigationLayers = 1,
            Enabled = true,
            UseEdgeConnections = true
        };
        AddChild(_navigationRegion);
        _navigationRegion.SetNavigationMap(worldNavigationMap);
        NavigationServer3D.RegionSetNavigationLayers(_navigationRegion.GetRid(), 1);
        NavigationServer3D.RegionSetEnabled(_navigationRegion.GetRid(), true);

        // The authored region collision remains byte-preserved in its imported
        // scene; only its runtime parent changes so the baker can traverse it.
        _geometryRoot.Reparent(_navigationRegion, keepGlobalTransform: true);

        _navigationRegion.BakeFinished += OnBakeFinished;
        SetPhysicsProcess(true);
        _navigationRegion.BakeNavigationMesh(onThread: true);
        GD.Print(
            $"[EOTR][NAV] Started static-collision navigation bake for '{RegionId}' " +
            $"(cell=.50m, radius=.50m, height=2.00m, async=true).");
    }

    public override void _PhysicsProcess(double delta)
    {
        if (!_bakeFinished || _navigationRegion is null || !string.IsNullOrEmpty(Failure))
            return;

        _physicsFramesAfterBake++;
        Rid map = _navigationRegion.GetNavigationMap();
        Rid region = _navigationRegion.GetRid();

        uint mapIteration = NavigationServer3D.MapGetIterationId(map);
        uint regionIteration = NavigationServer3D.RegionGetIterationId(region);
        if (mapIteration > 0 && regionIteration > 0)
        {
            IsReady = true;
            SetPhysicsProcess(false);
            GD.Print(
                $"[EOTR][NAV] Region '{RegionId}' synchronized: " +
                $"{PolygonCount} polygons, map iteration={mapIteration}, " +
                $"region iteration={regionIteration}.");
            return;
        }

        if (_physicsFramesAfterBake > 120)
            Fail(
                $"Navigation bake for '{RegionId}' completed but the NavigationServer " +
                "map did not synchronize within 120 physics frames.");
    }

    private void OnBakeFinished()
    {
        _bakeFinished = true;
        if (PolygonCount <= 0)
        {
            Fail(
                $"Navigation bake for '{RegionId}' produced no walkable polygons. " +
                "Check its static terrain and architecture colliders.");
            return;
        }

        GD.Print($"[EOTR][NAV] Region '{RegionId}' bake finished with {PolygonCount} polygons.");
    }

    private void Fail(string reason)
    {
        Failure = reason;
        IsReady = false;
        SetPhysicsProcess(false);
        GD.PushError("[EOTR][NAV] " + reason);
    }
}
