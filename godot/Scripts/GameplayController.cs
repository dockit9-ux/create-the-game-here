using Godot;
using EchoesOfTheRift.Actors;
using EchoesOfTheRift.Core;
using EchoesOfTheRift.Systems;
using EchoesOfTheRift.UI;
using EchoesOfTheRift.World;

namespace EchoesOfTheRift;

public partial class GameplayController : Node3D
{
    private bool _defeatDialogOpen;
    private bool _worldLoadDialogOpen;

    public override void _Ready()
    {
        Engine.MaxFps = GameState.Instance.TargetFrameRate;
        AudioManager.Instance.SetRegion(GameState.Instance.CurrentRegion);
        AudioManager.Instance.SetMusicState("explore", 2.8f);
        PackedScene? packedPlayer = GD.Load<PackedScene>("res://scenes/actors/player.tscn");
        if (packedPlayer is null)
        {
            GD.PushError("Player scene could not be loaded.");
            ShowWorldUnavailableDialog();
            return;
        }

        PlayerCharacter player = packedPlayer.Instantiate<PlayerCharacter>();
        player.Position = GameState.Instance.PlayerPosition.LengthSquared() < .1f
            ? new Vector3(0, 1.2f, 0)
            : GameState.Instance.PlayerPosition;
        AddChild(player);

        var regionLoader = new WorldRegionLoader { Name = "WorldRegionLoader" };
        regionLoader.Configure(player);
        regionLoader.RegionLoadFailed += OnRegionLoadFailed;
        regionLoader.RegionLoadCompleted += OnRegionLoadCompleted;
        AddChild(regionLoader);



        var hud = new GameplayHud { Name = "GameplayHUD" };
        AddChild(hud);
        hud.Setup(player);

        // Children leave the SceneTree in reverse insertion order. This final
        // coordinator therefore receives TreeExiting before the HUD, loader,
        // player and region; it can release navigation and original FBX art while
        // their owning nodes are still valid and parented.
        var exitCoordinator = new Node { Name = "WorldExitCoordinator" };
        exitCoordinator.TreeExiting += () =>
        {
            if (GodotObject.IsInstanceValid(regionLoader))
                regionLoader.PrepareForShutdown();
        };
        AddChild(exitCoordinator);

        GameState.Instance.PlayerDefeated += OnPlayerDefeated;
    }

    private void OnRegionLoadFailed(string regionId, string reason)
    {
        GD.PushWarning($"Unable to enter region '{regionId}': {reason}");
        if (_worldLoadDialogOpen) return;
        _worldLoadDialogOpen = true;
        ShowWorldUnavailableDialog();
    }

    private void OnRegionLoadCompleted(string regionId)
    {
        _worldLoadDialogOpen = false;
        GD.Print($"[EOTR] Authored region '{regionId}' is loaded and ready.");
    }

    private void ShowWorldUnavailableDialog()
    {
        var dialog = new AcceptDialog
        {
            Title = "ECHOES OF THE RIFT",
            DialogText = LocaleService.Instance.IsRtl
                ? "تعذر تحميل ملفات العالم الأصلية لهذه المنطقة. لم يتم إنشاء بديل رسومي. ارجع إلى القائمة وحاول منطقة تملك أصولها الأصلية."
                : "The original environment assets for this region could not be imported. No replacement art was generated. Return to the menu.",
            ProcessMode = ProcessModeEnum.Always
        };
        AddChild(dialog);
        dialog.Confirmed += () => GetTree().ChangeSceneToFile("res://scenes/main_menu.tscn");
        dialog.PopupCentered(new Vector2I(650, 250));
    }

    private void OnPlayerDefeated()
    {
        if (_defeatDialogOpen) return;
        _defeatDialogOpen = true;
        GetTree().Paused = true;
        var dialog = new AcceptDialog
        {
            Title = "ECHOES OF THE RIFT",
            DialogText = LocaleService.Instance.Text("defeated"),
            ProcessMode = ProcessModeEnum.Always
        };
        dialog.Confirmed += () =>
        {
            GetTree().Paused = false;
            GameState.Instance.Health = GameState.Instance.MaxHealth;
            GameState.Instance.PlayerPosition = new Vector3(0, 1, 0);
            SaveService.Instance.RequestAutosave();
            GetTree().ReloadCurrentScene();
        };
        AddChild(dialog);
        dialog.PopupCentered();
    }

    public override void _ExitTree()
    {
        if (GameState.Instance is not null)
            GameState.Instance.PlayerDefeated -= OnPlayerDefeated;
    }
}
