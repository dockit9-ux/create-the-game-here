using Godot;
using EchoesOfTheRift.Actors;
using EchoesOfTheRift.Core;
using EchoesOfTheRift.UI;
using EchoesOfTheRift.World;

namespace EchoesOfTheRift;

public partial class GameplayController : Node3D
{
    public override void _Ready()
    {
        Engine.MaxFps = 60;
        var world = new WorldBuilder { Name = "World" };
        AddChild(world);

        PackedScene? packedPlayer = GD.Load<PackedScene>("res://scenes/actors/player.tscn");
        if (packedPlayer is null)
        {
            GD.PushError("Player scene could not be loaded.");
            return;
        }
        PlayerCharacter player = packedPlayer.Instantiate<PlayerCharacter>();
        player.Position = GameState.Instance.PlayerPosition.LengthSquared() < .1f
            ? new Vector3(0, 1.2f, 0)
            : GameState.Instance.PlayerPosition;
        AddChild(player);

        var atmosphere = new WorldAtmosphere { Name = "WorldAtmosphere" };
        AddChild(atmosphere);

        var hud = new GameplayHud { Name = "GameplayHUD" };
        AddChild(hud);
        hud.Setup(player);
        GameState.Instance.Connect(GameState.SignalName.PlayerDefeated, Callable.From(OnPlayerDefeated));
    }

    private void OnPlayerDefeated()
    {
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
            GetTree().ReloadCurrentScene();
        };
        AddChild(dialog);
        dialog.PopupCentered();
    }
}
