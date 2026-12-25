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
    private bool _isExitingTree;
    private int _physicsFramesAfterBake;
    private int _parsedCollisionShapeCount;
    private int _parsedTriangleCount;
    private uint _mapIterationBeforeBake;
    private uint _regionIterationBeforeBake;

    public string RegionId { get; private set; } = "";
    public string Failure { get; private set; } = "";
    public bool IsReady { get; private set; }
    public int PolygonCount =>
        _navigationRegion?.NavigationMesh?.GetPolygonCount() ?? 0;

    public bool PrepareForRelease()
    {
        if (_isExitingTree)
            return _navigationRegion is null ||
                !GodotObject.IsInstanceValid(_navigationRegion) ||
                (!_navigationRegion.Enabled && _navigationRegion.NavigationMesh is null);

        // Detach the baked surface before the imported FBX hierarchy is queued
        // for deletion. Freeing the art first leaves NavigationServer holding
        // native mesh/collision references to nodes that no longer have a scene.
        _isExitingTree = true;
        SetPhysicsProcess(false);
        bool surfaceDetached = true;
        if (_navigationRegion is not null &&
            GodotObject.IsInstanceValid(_navigationRegion))
        {
            _navigationRegion.Enabled = false;
            _navigationRegion.NavigationMesh = null;
            surfaceDetached = !_navigationRegion.Enabled &&
                _navigationRegion.NavigationMesh is null;
        }

        // Remove the imported static collision from Jolt before its FBX nodes
        // enter the SceneTree deletion queue. This prevents a queued scene root
        // from leaving detached terrain bodies/shapes registered until shutdown.
        if (_geometryRoot is not null && GodotObject.IsInstanceValid(_geometryRoot))
            DisableImportedCollision(_geometryRoot);

        _geometryRoot = null;
        _sourceGeometryData = null;
        _navigationMesh = null;
        return surfaceDetached;
    }

    private static void DisableImportedCollision(Node root)
    {
        foreach (Node node in root.GetChildren().ToArray())
            DisableImportedCollision(node);

        if (root is CollisionShape3D collisionShape &&
            GodotObject.IsInstanceValid(collisionShape))
            collisionShape.Disabled = true;

        if (root is StaticBody3D staticBody &&
            GodotObject.IsInstanceValid(staticBody))
        {
            staticBody.CollisionLayer = 0;
            staticBody.CollisionMask = 0;
        }
    }

    public override void _ExitTree()
    {
        PrepareForRelease();
        _navigationRegion = null;
    }

    public bool HasReleasedSourceReferences =>
        _geometryRoot is null && _sourceGeometryData is null;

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

        // Keep imported art hierarchy unchanged. Collision geometry is extracted
        // from its saved StaticBody shapes without reparsing the SceneTree.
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

        // The source art and NavigationRegion are siblings under the runtime
        // WorldBuilder. Convert their local transforms into one shared parent
        // space, then feed collision faces directly to NavigationMeshSourceGeometryData3D.
        // This avoids parsing imported scene nodes and avoids any GlobalTransform
        // reads during runtime scene construction.
        Node3D? commonParent = _geometryRoot.GetParent() as Node3D;
        if (commonParent is null ||
            !TryGetTransformFromAncestor(_navigationRegion, commonParent, out Transform3D regionInParent) ||
            !TryGetTransformFromAncestor(_geometryRoot, commonParent, out _))
        {
            Fail($"Navigation source and region for '{RegionId}' do not share a valid WorldBuilder parent.");
            return;
        }

        _sourceGeometryData.Clear();
        _parsedCollisionShapeCount = 0;
        _parsedTriangleCount = 0;
        Transform3D parentToRegion = regionInParent.AffineInverse();
        AppendStaticCollisionGeometry(
            _geometryRoot, parentToRegion, insideMatchingStaticBody: false);

        if (!_sourceGeometryData.HasData() || _parsedTriangleCount < 2)
        {
            Fail(
                $"Navigation source for '{RegionId}' has insufficient collision faces: " +
                $"bodies={_parsedCollisionShapeCount}, triangles={_parsedTriangleCount}, " +
                $"bounds={_sourceGeometryData.GetBounds()}.");
            return;
        }

        // Source data now contains only saved StaticBody collision geometry.
        // Recast can safely consume this immutable numeric snapshot off-thread.
        NavigationServer3D.BakeFromSourceGeometryDataAsync(
            _navigationMesh, _sourceGeometryData, Callable.From(OnBakeFinished));
        // The server retains RefCounted input resources for the worker. The
        // builder must not keep the large imported scene or collision snapshot
        // alive after their transformed face data has been submitted.
        _geometryRoot = null;
        _sourceGeometryData = null;

        GD.Print(
            $"[EOTR][NAV] Parsed {_parsedCollisionShapeCount} static collision shapes " +
            $"({_parsedTriangleCount} triangles) for '{RegionId}' and started async Recast bake.");
    }

    private static bool TryGetTransformFromAncestor(
        Node3D node,
        Node3D ancestor,
        out Transform3D transform)
    {
        transform = Transform3D.Identity;
        Node? current = node;
        while (current is not null && current != ancestor)
        {
            if (current is not Node3D node3D)
                return false;

            transform = node3D.Transform * transform;
            current = current.GetParent();
        }

        return current == ancestor;
    }

    private void AppendStaticCollisionGeometry(
        Node node,
        Transform3D parentToRegion,
        bool insideMatchingStaticBody)
    {
        Transform3D nodeToRegion = parentToRegion;
        if (node is Node3D node3D)
            nodeToRegion = parentToRegion * node3D.Transform;

        bool matchingStaticBody = insideMatchingStaticBody;
        if (node is StaticBody3D staticBody)
            matchingStaticBody =
                (staticBody.CollisionLayer & _navigationMesh!.GeometryCollisionMask) != 0;

        if (matchingStaticBody &&
            node is CollisionShape3D collision &&
            !collision.Disabled &&
            collision.Shape is not null)
        {
            if (collision.Shape is ConcavePolygonShape3D concave)
            {
                Vector3[] faces = concave.GetFaces();
                if (faces.Length >= 3)
                {
                    _sourceGeometryData!.AddFaces(faces, nodeToRegion);
                    _parsedCollisionShapeCount++;
                    _parsedTriangleCount += faces.Length / 3;
                }
            }
            else
            {
                // A few authored set pieces may use primitive static shapes.
                // Their debug mesh is generated from the exact collision shape,
                // not from the visible high-poly art mesh.
                Mesh? collisionMesh = collision.Shape.GetDebugMesh();
                if (collisionMesh is not null)
                {
                    // Add collision faces directly to the numeric source snapshot.
                    // Calling AddMesh routes through RenderingServer mesh extraction
                    // during runtime navigation baking, which is unnecessary for a
                    // primitive collision shape and produces a renderer readback warning.
                    Vector3[] collisionFaces = collisionMesh.GetFaces();
                    if (collisionFaces.Length >= 3)
                    {
                        _sourceGeometryData!.AddFaces(collisionFaces, nodeToRegion);
                        _parsedCollisionShapeCount++;
                        _parsedTriangleCount += collisionFaces.Length / 3;
                    }
                }
            }
        }

        foreach (Node child in node.GetChildren())
            AppendStaticCollisionGeometry(child, nodeToRegion, matchingStaticBody);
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
        if (_isExitingTree)
            return;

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
