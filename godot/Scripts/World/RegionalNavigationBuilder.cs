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
    private NavigationMesh? _navigationMesh;
    private NavigationMeshSourceGeometryData3D? _sourceGeometryData;
    private bool _bakeFinished;
    private int _physicsFramesAfterBake;
    private uint _mapIterationBeforeBake;
    private uint _regionIterationBeforeBake;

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
        _mapIterationBeforeBake = NavigationServer3D.MapGetIterationId(worldNavigationMap);
        NavigationServer3D.MapSetCellSize(worldNavigationMap, mesh.CellSize);
        NavigationServer3D.MapSetCellHeight(worldNavigationMap, mesh.CellHeight);
        NavigationServer3D.MapSetActive(worldNavigationMap, true);

        _navigationMesh = mesh;
        _sourceGeometryData = new NavigationMeshSourceGeometryData3D();
        _navigationRegion = new NavigationRegion3D
        {
            Name = "NavigationRegion_" + RegionId,
            NavigationMesh = _navigationMesh,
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

        // Keep the imported art root in its owning region scene. The modern
        // NavigationServer API accepts an explicit source root, avoiding a runtime
        // reparent that can invalidate imported scene transforms during baking.
        SetPhysicsProcess(true);

        // NavigationRegion3D must complete its own scene-tree entry before the
        // engine can read its world transform for asynchronous Recast baking.
        // Starting the bake inside this parent's _Ready can race child entry.
        Callable.From(StartBakeAfterTreeReady).CallDeferred();
    }

    private void StartBakeAfterTreeReady()
    {
        if (_navigationRegion is null ||
            !GodotObject.IsInstanceValid(_navigationRegion) ||
            !_navigationRegion.IsInsideTree() ||
            _geometryRoot is null ||
            !GodotObject.IsInstanceValid(_geometryRoot) ||
            !_geometryRoot.IsInsideTree() ||
            _sourceGeometryData is null ||
            _navigationMesh is null)
        {
            Fail($"Navigation source and region for '{RegionId}' must both be inside the active scene tree before parsing.");
            return;
        }

        // The imported art root is attached only after the NavigationRegion has
        // entered the active SceneTree. Reparenting at this deferred point gives
        // Recast one stable Node3D root whose complete collision hierarchy and
        // global transforms are valid for the parser. Preserve its world transform.
        if (_geometryRoot.GetParent() != _navigationRegion)
            _geometryRoot.Reparent(_navigationRegion, keepGlobalTransform: true);

        if (!_geometryRoot.IsInsideTree() ||
            !_navigationRegion.IsInsideTree() ||
            _geometryRoot.GetTree() != _navigationRegion.GetTree())
        {
            Fail($"Imported navigation geometry for '{RegionId}' left the active scene tree during registration.");
            return;
        }

        // Parse only static collision geometry on the main thread from the
        // registered NavigationRegion root. Recast then bakes the immutable parsed
        // snapshot on a worker thread; it never reads the live scene during baking.
        NavigationServer3D.ParseSourceGeometryData(
            _navigationMesh, _sourceGeometryData, _navigationRegion);
        NavigationServer3D.BakeFromSourceGeometryDataAsync(
            _navigationMesh, _sourceGeometryData, Callable.From(OnBakeFinished));

        GD.Print(
            $"[EOTR][NAV] Parsed static collision from '{RegionId}' and started async Recast bake " +
            $"(cell=.50m, radius=.50m, height=2.00m, explicit-root=true).");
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
            }
        }

        // Non-zero iteration IDs alone do not prove the map has a queryable surface.
        // Readiness requires a post-bake update and a working query on the merged map.
        if (mapSynchronized && regionRegistered && mergedMapOwnsSample)
        {
            IsReady = true;
            SetPhysicsProcess(false);
            GD.Print(
                $"[EOTR][NAV] Region '{RegionId}' accepted: {PolygonCount} polygons, " +
                $"map={mapIteration} (before {_mapIterationBeforeBake}), " +
                $"region={regionIteration} (before {_regionIterationBeforeBake}), " +
                $"mapOwnsSample={mergedMapOwnsSample}.");
            return;
        }

        if (_physicsFramesAfterBake > 120)
            Fail(
                $"Navigation bake for '{RegionId}' produced {PolygonCount} polygons, but " +
                $"the merged map did not accept its surface within 120 physics frames. " +
                $"registered={regionRegistered}, sampleValid={sampleIsValid}, " +
                $"mapOwnsSample={mergedMapOwnsSample}, ownerMatches={mapSampleOwner == region}, " +
                $"mapIteration={mapIteration}/{_mapIterationBeforeBake}, " +
                $"regionIteration={regionIteration}/{_regionIterationBeforeBake}, " +
                $"sample={regionSample}, mapPoint={mapSample}.");
    }

    private void OnBakeFinished()
    {
        if (_navigationRegion is null ||
            !GodotObject.IsInstanceValid(_navigationRegion) ||
            _navigationMesh is null)
        {
            Fail($"Navigation region for '{RegionId}' was released before the Recast bake completed.");
            return;
        }

        // Reassign the updated baked resource so NavigationRegion3D uploads its
        // polygons to the active world map before readiness is evaluated.
        _navigationRegion.NavigationMesh = _navigationMesh;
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
