using Godot;
using EchoesOfTheRift.Core;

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
    private uint _mapIterationBeforeBake;
    private uint _regionIterationBeforeBake;
    private Vector3[] _interiorNavigationAnchors = Array.Empty<Vector3>();

    public string RegionId { get; private set; } = "";
    public string Failure { get; private set; } = "";
    public bool IsReady { get; private set; }
    public int PolygonCount =>
        _navigationRegion?.NavigationMesh?.GetPolygonCount() ?? 0;
    public int InteriorNavigationAnchorCount => _interiorNavigationAnchors.Length;
    public int ConnectedInteriorNavigationAnchorCount { get; private set; }
    public bool AllInteriorFloorsAreNavigable =>
        ConnectedInteriorNavigationAnchorCount == InteriorNavigationAnchorCount;

    public void Configure(Node3D geometryRoot, string regionId)
    {
        if (IsInsideTree())
            throw new InvalidOperationException(
                "Regional navigation must be configured before entering the scene tree.");

        _geometryRoot = geometryRoot ??
            throw new ArgumentNullException(nameof(geometryRoot));
        RegionId = GameCatalog.NormalizeRegionId(
            string.IsNullOrWhiteSpace(regionId) ? "" : regionId.Trim());
        _interiorNavigationAnchors =
            WorldBuilder.GetRegionalInteriorNavigationAnchors(RegionId);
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
        _mapIterationBeforeBake = NavigationServer3D.MapGetIterationId(worldNavigationMap);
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
        _regionIterationBeforeBake =
            NavigationServer3D.RegionGetIterationId(_navigationRegion.GetRid());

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
        bool mapChangedAfterBake = mapIteration > _mapIterationBeforeBake;
        bool regionChangedAfterBake = regionIteration > _regionIterationBeforeBake;
        bool mapSynchronized = mapChangedAfterBake && regionChangedAfterBake;

        // NavigationServer map queries before the first synchronization emit engine
        // errors and return empty data. Do not query region ownership until the map
        // and region have both advanced beyond their pre-bake iteration baselines.
        bool regionRegistered = false;
        bool sampleIsValid = false;
        bool mergedMapOwnsSample = false;
        Vector3 regionSample = Vector3.Zero;
        Vector3 mapSample = Vector3.Zero;
        Rid mapSampleOwner = default;
        if (mapSynchronized)
        {
            regionRegistered = NavigationServer3D.MapGetRegions(map).Contains(region);
            if (regionRegistered)
            {
                regionSample = NavigationServer3D.RegionGetRandomPoint(
                    region, 1, uniformly: false);
                mapSample = NavigationServer3D.MapGetClosestPoint(map, regionSample);
                mapSampleOwner = NavigationServer3D.MapGetClosestPointOwner(map, regionSample);
                sampleIsValid = regionSample.LengthSquared() > .001f;
                mergedMapOwnsSample = sampleIsValid &&
                    mapSampleOwner == region &&
                    mapSample.DistanceTo(regionSample) <= .75f;

                // A region with successful exterior navigation can still have
                // unwalkable interiors. Query the actual doorway-side floor point
                // of every Blender-authored room against the merged navigation
                // map and require the nearest polygon to belong to this region.
                ConnectedInteriorNavigationAnchorCount = 0;
                foreach (Vector3 anchor in _interiorNavigationAnchors)
                {
                    Vector3 closest = NavigationServer3D.MapGetClosestPoint(map, anchor);
                    Rid owner = NavigationServer3D.MapGetClosestPointOwner(map, anchor);
                    if (owner == region && closest.DistanceTo(anchor) <= .28f)
                        ConnectedInteriorNavigationAnchorCount++;
                }
            }
        }

        // Region readiness includes at least one working exterior navigation
        // query and every authored interior floor being part of the same map.
        if (mapSynchronized && regionRegistered && mergedMapOwnsSample &&
            AllInteriorFloorsAreNavigable)
        {
            IsReady = true;
            SetPhysicsProcess(false);
            GD.Print(
                $"[EOTR][NAV] Region '{RegionId}' accepted: {PolygonCount} polygons, " +
                $"map={mapIteration} (before {_mapIterationBeforeBake}), " +
                $"region={regionIteration} (before {_regionIterationBeforeBake}), " +
                $"exteriorMapOwnsSample={mergedMapOwnsSample}, " +
                $"interiorFloors={ConnectedInteriorNavigationAnchorCount}/{InteriorNavigationAnchorCount}.");
            return;
        }

        if (_physicsFramesAfterBake > 120)
            Fail(
                $"Navigation bake for '{RegionId}' produced {PolygonCount} polygons, but " +
                $"the merged map did not accept its surface within 120 physics frames. " +
                $"registered={regionRegistered}, sampleValid={sampleIsValid}, " +
                $"exteriorMapOwnsSample={mergedMapOwnsSample}, ownerMatches={mapSampleOwner == region}, " +
                $"interiorFloors={ConnectedInteriorNavigationAnchorCount}/{InteriorNavigationAnchorCount}, " +
                $"mapIteration={mapIteration}/{_mapIterationBeforeBake}, " +
                $"regionIteration={regionIteration}/{_regionIterationBeforeBake}, " +
                $"sample={regionSample}, mapPoint={mapSample}.");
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
