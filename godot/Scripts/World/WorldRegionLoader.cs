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
    private string _previousRegionId = "";
    private Vector3 _previousPlayerPosition;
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

        WorldService.Instance.RegionChanged += OnRegionChanged;
        BeginLoad(GameState.Instance.CurrentRegion, initialLoad: true);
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
            WorldService.Instance.RegionChanged -= OnRegionChanged;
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

    private void OnRegionChanged(string regionId)
    {
        if (_isLoading)
        {
            GD.PushWarning($"A region transition to '{regionId}' was requested while another transition is loading.");
            return;
        }

        BeginLoad(regionId, initialLoad: false);
    }

    private bool BeginLoad(string regionId, bool initialLoad)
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
            RestorePlayerAfterLoad(GameState.Instance.PlayerPosition);
            RegionLoadCompleted?.Invoke(normalized);
            return true;
        }

        _initialLoad = initialLoad;
        _previousRegionId = _activeRegionId;
        _previousPlayerPosition = _player?.GlobalPosition ?? GameState.Instance.PlayerPosition;
        _pendingRegionId = normalized;
        _pendingScenePath = scenePath;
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

        // Do not unload the current region until the next authored region has
        // imported its real meshes and collision and reports ready.
        if (_activeRegionRoot is not null && GodotObject.IsInstanceValid(_activeRegionRoot))
            _activeRegionRoot.QueueFree();

        _activeRegionRoot = readyRegion;
        _activeRegionId = _pendingRegionId;
        _activeScenePath = _pendingScenePath;

        RestorePlayerAfterLoad(GameState.Instance.PlayerPosition);
        SaveService.Instance.RequestAutosave();

        string completedRegion = _activeRegionId;
        ClearPending();
        RegionLoadCompleted?.Invoke(completedRegion);
    }

    private void RestorePlayerAfterLoad(Vector3 position)
    {
        if (_player is null || !GodotObject.IsInstanceValid(_player))
            return;

        _player.GlobalPosition = position;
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
        bool wasInitialLoad = _initialLoad;
        string previousRegion = _previousRegionId;
        Vector3 previousPosition = _previousPlayerPosition;

        if (_candidateRegionRoot is not null &&
            GodotObject.IsInstanceValid(_candidateRegionRoot))
            _candidateRegionRoot.QueueFree();
        _candidateRegionRoot = null;

        ClearPending();

        // A failed transition preserves the old live region and rolls back only
        // the region state that was tentatively changed by WorldService.
        if (!wasInitialLoad && !string.IsNullOrEmpty(previousRegion))
        {
            GameState.Instance.CurrentRegion = previousRegion;
            GameState.Instance.PlayerPosition = previousPosition;
        }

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

    private void ClearPending()
    {
        _isLoading = false;
        _initialLoad = false;
        _pendingRegionId = "";
        _pendingScenePath = "";
        _previousRegionId = "";
    }
}
