using Godot;
using EchoesOfTheRift.Actors;
using EchoesOfTheRift.Core;
using EchoesOfTheRift.Systems;

namespace EchoesOfTheRift.World;

/// <summary>
/// Godot port of Unity WorldRegionLoader. Region scenes are loaded asynchronously
/// with ResourceLoader on worker threads, instantiated on the main thread, and the
/// previous region is released only after the new authored scene passes validation.
/// Missing original region scenes fail closed; no graybox is generated.
/// </summary>
public partial class WorldRegionLoader : Node
{
    private const int ThreadLoadInProgress = 1;
    private const int ThreadLoadFailed = 2;
    private const int ThreadLoadLoaded = 3;

    private PlayerCharacter? _player;
    private Node? _worldParent;
    private Node3D? _activeRegionRoot;
    private Node3D? _candidateRegionRoot;
    private string _activeRegionId = "";
    private string _activeScenePath = "";
    private string _pendingRegionId = "";
    private string _pendingScenePath = "";
    private Vector3 _pendingPlayerPosition;
    private Quaternion _pendingPlayerRotation = Quaternion.Identity;
    private bool _useAuthoredSpawnPoint;
    private bool _isLoading;
    private bool _initialLoad;

    public event Action<string>? RegionLoadStarted;
    public event Action<string>? RegionLoadCompleted;
    public event Action<string, string>? RegionLoadFailed;

    public bool IsLoading => _isLoading;
    public string ActiveRegionId => _activeRegionId;
    public string ActiveRegionScene => _activeScenePath;

    public void Configure(PlayerCharacter player)
    {
        _player = player ?? throw new ArgumentNullException(nameof(player));
    }

    public override void _Ready()
    {
        AddToGroup("world_region_loaders");
        _worldParent = GetParent();
        if (_worldParent is null || _player is null)
        {
            FailWithoutPending("WorldRegionLoader must be configured with a player before entering the scene tree.");
            return;
        }

        if (WorldService.Instance is null)
        {
            FailWithoutPending("WorldService is not available.");
            return;
        }

        WorldService.Instance.RegionTransitionRequested += OnRegionTransitionRequested;
        BeginLoad(GameState.Instance.CurrentRegion, initialLoad: true, GameState.Instance.PlayerPosition);
    }

    public override void _Process(double delta)
    {
        if (!_isLoading)
            return;

        if (_candidateRegionRoot is not null)
        {
            PollCandidateRegion();
            return;
        }

        if (string.IsNullOrEmpty(_pendingScenePath))
            return;

        ResourceLoader.ThreadLoadStatus status =
            ResourceLoader.LoadThreadedGetStatus(_pendingScenePath);

        switch ((int)status)
        {
            case ThreadLoadInProgress:
                return;
            case ThreadLoadLoaded:
                CompleteLoad();
                return;
            case ThreadLoadFailed:
            default:
                FailPending("Godot ResourceLoader could not load the authored region scene.");
                return;
        }
    }

    public override void _ExitTree()
    {
        if (WorldService.Instance is not null)
            WorldService.Instance.RegionTransitionRequested -= OnRegionTransitionRequested;
        PrepareRegionForRelease(_candidateRegionRoot, ownerIsExiting: true);
        PrepareRegionForRelease(_activeRegionRoot, ownerIsExiting: true);
    }

    /// <summary>
    /// Explicitly releases the resident region before the gameplay scene leaves
    /// the tree. GameplayController's last-child exit coordinator calls this while
    /// the loader and its region are still live, so NavigationServer/Jolt references
    /// are detached before the imported FBX root is synchronously destroyed.
    /// </summary>
    public bool PrepareForShutdown()
    {
        bool released = true;

        if (_candidateRegionRoot is not null &&
            GodotObject.IsInstanceValid(_candidateRegionRoot))
        {
            released &= PrepareRegionForRelease(_candidateRegionRoot);
            _candidateRegionRoot.QueueFree();
        }
        _candidateRegionRoot = null;

        if (_activeRegionRoot is not null &&
            GodotObject.IsInstanceValid(_activeRegionRoot))
            released &= PrepareRegionForRelease(_activeRegionRoot);
        _activeRegionRoot = null;

        _isLoading = false;
        _initialLoad = false;
        _pendingRegionId = "";
        _pendingScenePath = "";
        SetPlayerLoadingState(false);

        GD.Print($"[EOTR][WORLD_SHUTDOWN] released={released}.");
        return released;
    }

    /// <summary>
    /// Allows the gameplay bootstrap to start the initial load explicitly.
    /// Normally _Ready starts it after Configure has been called.
    /// </summary>
    public bool LoadCurrentRegion()
    {
        if (_isLoading || _player is null)
            return false;

        return BeginLoad(GameState.Instance.CurrentRegion, initialLoad: true);
    }

    private void OnRegionTransitionRequested(
        string regionId,
        Vector3 spawnPosition,
        Quaternion spawnRotation,
        bool useAuthoredSpawnPoint)
    {
        if (_isLoading)
        {
            GD.PushWarning($"A region transition to '{regionId}' was requested while another transition is loading.");
            return;
        }

        BeginLoad(
            regionId,
            initialLoad: false,
            requestedPosition: spawnPosition,
            requestedRotation: spawnRotation,
            useAuthoredSpawnPoint: useAuthoredSpawnPoint);
    }

    private bool BeginLoad(
        string regionId,
        bool initialLoad,
        Vector3? requestedPosition = null,
        Quaternion? requestedRotation = null,
        bool useAuthoredSpawnPoint = false)
    {
        string normalized = GameCatalog.NormalizeRegionId(regionId);
        if (string.IsNullOrWhiteSpace(normalized))
        {
            FailWithoutPending("Region identifier is empty or invalid.");
            return false;
        }

        if (_isLoading)
            return false;

        if (!WorldService.Instance.HasOriginalEnvironment(normalized))
        {
            FailRegion(normalized, "The original region scene or its required source art is missing.");
            return false;
        }

        if (!RegionSceneCatalog.TryGetScenePath(normalized, out string scenePath) ||
            !ResourceLoader.Exists(scenePath, "PackedScene"))
        {
            FailRegion(normalized, "No authored PackedScene exists for this region.");
            return false;
        }

        if (_activeRegionRoot is not null && normalized == _activeRegionId &&
            scenePath == _activeScenePath)
        {
            Vector3 sameRegionPosition = requestedPosition ?? GameState.Instance.PlayerPosition;
            Quaternion sameRegionRotation = WorldService.NormalizeRotation(
                requestedRotation ?? GameState.Instance.PlayerRotation);
            RestorePlayerAfterLoad(sameRegionPosition, sameRegionRotation);
            if (!initialLoad)
                WorldService.Instance.CommitRegionTransition(
                    normalized, sameRegionPosition, sameRegionRotation);
            RegionLoadCompleted?.Invoke(normalized);
            return true;
        }

        _initialLoad = initialLoad;
        _pendingRegionId = normalized;
        _pendingScenePath = scenePath;
        _pendingPlayerPosition = requestedPosition ?? GameState.Instance.PlayerPosition;
        _pendingPlayerRotation = WorldService.NormalizeRotation(
            requestedRotation ?? GameState.Instance.PlayerRotation);
        _useAuthoredSpawnPoint = useAuthoredSpawnPoint;
        _isLoading = true;

        SetPlayerLoadingState(true);
        RegionLoadStarted?.Invoke(normalized);

        Error request = ResourceLoader.LoadThreadedRequest(
            scenePath, "PackedScene", useSubThreads: false);
        if (request != Error.Ok)
        {
            FailPending($"Threaded region-load request failed: {request}.");
            return false;
        }

        return true;
    }

    private void CompleteLoad()
    {
        if (!_isLoading || _worldParent is null || _player is null)
            return;

        PackedScene? packed = ResourceLoader.LoadThreadedGet(_pendingScenePath) as PackedScene;
        if (packed is null)
        {
            FailPending("The loaded region resource was not a PackedScene.");
            return;
        }

        Node? instance = packed.Instantiate();
        if (instance is not Node3D regionRoot)
        {
            instance?.QueueFree();
            FailPending("The authored region root must inherit Node3D.");
            return;
        }

        if (regionRoot is not IWorldRegionScene)
        {
            regionRoot.QueueFree();
            FailPending("The authored region root does not implement IWorldRegionScene readiness validation.");
            return;
        }

        // Inject the requested destination before _Ready runs so the region
        // builder never reads stale GameState.CurrentRegion during a transition.
        if (regionRoot is WorldBuilder builder)
            builder.ConfigureRegion(_pendingRegionId);

        // Instantiation and scene-tree mutation happen on the main thread. The
        // region's own original FBX dependencies continue importing asynchronously.
        _worldParent.AddChild(regionRoot);
        _candidateRegionRoot = regionRoot;
        PollCandidateRegion();
    }

    private void PollCandidateRegion()
    {
        if (_candidateRegionRoot is null ||
            !GodotObject.IsInstanceValid(_candidateRegionRoot))
        {
            FailPending("The candidate region root was freed before it became ready.");
            return;
        }

        if (_candidateRegionRoot is not IWorldRegionScene readiness)
        {
            FailPending("The candidate region does not expose an authored readiness contract.");
            return;
        }

        if (!string.IsNullOrWhiteSpace(readiness.EnvironmentLoadFailure))
        {
            FailPending(readiness.EnvironmentLoadFailure);
            return;
        }

        if (!readiness.EnvironmentReady)
            return;

        Node3D readyRegion = _candidateRegionRoot;
        _candidateRegionRoot = null;
        string destinationRegion = _pendingRegionId;
        bool commitRegion = !_initialLoad;
        // Initial load must restore the exact saved transform. A region gate may
        // use its authored spawn marker, while fast travel uses its chosen shrine.
        Vector3 destinationPosition = _pendingPlayerPosition;
        Quaternion destinationRotation = _pendingPlayerRotation;
        if (commitRegion && _useAuthoredSpawnPoint)
        {
            (destinationPosition, destinationRotation) =
                ResolveCandidateSpawnTransform(
                    readyRegion,
                    destinationRegion,
                    _pendingPlayerPosition,
                    _pendingPlayerRotation);
        }

        // The requested scene and all of its original meshes/collision are now
        // accepted. Keep the previous region alive until this exact point.
        if (_activeRegionRoot is not null && GodotObject.IsInstanceValid(_activeRegionRoot))
        {
            PrepareRegionForRelease(_activeRegionRoot);
            _activeRegionRoot.QueueFree();
        }

        _activeRegionRoot = readyRegion;
        _activeRegionId = destinationRegion;
        _activeScenePath = _pendingScenePath;

        if (commitRegion)
        {
            WorldService.Instance.CommitRegionTransition(
                destinationRegion, destinationPosition, destinationRotation);
        }
        else
        {
            GameState.Instance.PlayerPosition = destinationPosition;
            GameState.Instance.PlayerRotation = destinationRotation;
        }

        RestorePlayerAfterLoad(destinationPosition, destinationRotation);

        string completedRegion = _activeRegionId;
        ClearPending();
        RegionLoadCompleted?.Invoke(completedRegion);
    }

    private static (Vector3 Position, Quaternion Rotation) ResolveCandidateSpawnTransform(
        Node3D candidate,
        string regionId,
        Vector3 fallbackPosition,
        Quaternion fallbackRotation)
    {
        string normalized = GameCatalog.NormalizeRegionId(regionId);
        foreach (Node node in Descendants(candidate))
        {
            if (node is RegionSpawnPoint spawn &&
                GameCatalog.NormalizeRegionId(spawn.RegionId) == normalized)
                return (spawn.GlobalPosition, spawn.GlobalBasis.GetRotationQuaternion());
        }

        return (fallbackPosition, WorldService.NormalizeRotation(fallbackRotation));
    }

    private static IEnumerable<Node> Descendants(Node root)
    {
        foreach (Node child in root.GetChildren())
        {
            yield return child;
            foreach (Node nested in Descendants(child))
                yield return nested;
        }
    }

    private void RestorePlayerAfterLoad(Vector3 position, Quaternion rotation)
    {
        if (_player is null || !GodotObject.IsInstanceValid(_player))
            return;

        _player.GlobalPosition = position;
        _player.GlobalBasis = new Basis(WorldService.NormalizeRotation(rotation));
        SetPlayerLoadingState(false);
    }

    private void SetPlayerLoadingState(bool loading)
    {
        if (_player is null || !GodotObject.IsInstanceValid(_player))
            return;

        _player.Visible = !loading;
        _player.ProcessMode = loading
            ? ProcessModeEnum.Disabled
            : ProcessModeEnum.Inherit;
    }

    private void FailPending(string reason)
    {
        string failedRegion = _pendingRegionId;
        if (_candidateRegionRoot is not null &&
            GodotObject.IsInstanceValid(_candidateRegionRoot))
        {
            PrepareRegionForRelease(_candidateRegionRoot);
            _candidateRegionRoot.QueueFree();
        }
        _candidateRegionRoot = null;

        ClearPending();

        // WorldService does not mutate or save destination state before this
        // loader commits the candidate. Failure therefore leaves the prior
        // region, position and save snapshot untouched.
        SetPlayerLoadingState(false);
        RegionLoadFailed?.Invoke(failedRegion, reason);
        GD.PushError($"Region load failed for '{failedRegion}': {reason}");
    }

    private void FailRegion(string regionId, string reason)
    {
        RegionLoadFailed?.Invoke(regionId, reason);
        GD.PushWarning($"Region unavailable '{regionId}': {reason}");
    }

    private void FailWithoutPending(string reason)
    {
        RegionLoadFailed?.Invoke(GameState.Instance?.CurrentRegion ?? "", reason);
        GD.PushError(reason);
    }

    private static bool PrepareRegionForRelease(
        Node3D? regionRoot,
        bool ownerIsExiting = false)
    {
        if (regionRoot is null || !GodotObject.IsInstanceValid(regionRoot))
            return true;

        bool allNavigationSurfacesDetached = true;
        if (regionRoot is WorldBuilder worldBuilder)
            allNavigationSurfacesDetached = ownerIsExiting
                ? worldBuilder.PrepareForTreeExit()
                : worldBuilder.PrepareForUnload();
        else
        {
            foreach (RegionalNavigationBuilder builder in Descendants(regionRoot)
                .OfType<RegionalNavigationBuilder>())
            {
                if (GodotObject.IsInstanceValid(builder))
                    allNavigationSurfacesDetached &= builder.PrepareForRelease();
            }
        }

        if (!allNavigationSurfacesDetached)
            GD.PushWarning($"[EOTR][WORLD_UNLOAD] One or more navigation surfaces could not be detached before releasing '{regionRoot.Name}'.");
        return allNavigationSurfacesDetached;
    }

    private void ClearPending()
    {
        _isLoading = false;
        _initialLoad = false;
        _pendingRegionId = "";
        _pendingScenePath = "";
        _pendingPlayerPosition = Vector3.Zero;
        _pendingPlayerRotation = Quaternion.Identity;
        _useAuthoredSpawnPoint = false;
    }
}
