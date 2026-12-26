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
    private bool _endingStageOpen;
    private CanvasLayer? _endingLayer;
    private CampaignEndingCinematicStage? _endingStage;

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

        PlayerCharacter player;
        try
        {
            player = packedPlayer.Instantiate<PlayerCharacter>();
        }
        finally
        {
            // The instantiated player owns its live node hierarchy. Release this
            // temporary PackedScene wrapper so scene startup/restart does not keep
            // an extra managed/native resource reference for the process lifetime.
            packedPlayer.Dispose();
        }
        player.Position = GameState.Instance.PlayerPosition.LengthSquared() < .1f
            ? new Vector3(0, 1.2f, 0)
            : GameState.Instance.PlayerPosition;
        AddChild(player);

        var regionLoader = new WorldRegionLoader { Name = "WorldRegionLoader" };
        regionLoader.Configure(player);
        regionLoader.RegionLoadFailed += OnRegionLoadFailed;
        regionLoader.RegionLoadCompleted += OnRegionLoadCompleted;
        AddChild(regionLoader);

        AddChild(new WorldAtmosphere { Name = "WorldAtmosphere" });

        var hud = new GameplayHud { Name = "GameplayHUD" };
        AddChild(hud);
        hud.Setup(player);

        GameState.Instance.PlayerDefeated += OnPlayerDefeated;
        QuestService.Instance.CampaignEndingUnlocked += OnCampaignEndingUnlocked;
    }

    private async void OnCampaignEndingUnlocked(CampaignConsequenceOutcome outcome)
    {
        if (_endingStageOpen || outcome is null || !outcome.HasAllFiveDecisions ||
            outcome.Route == CampaignEndingRoute.Unresolved ||
            !GodotObject.IsInstanceValid(this) || !IsInsideTree())
            return;

        _endingStageOpen = true;
        SceneTree tree = GetTree();
        GD.Print(
            $"[EOTR][CAMPAIGN_ENDING] Waiting for Orin's dialogue to close before " +
            $"opening the {outcome.Route} epilogue.");

        // The final decision is recorded while the NPC dialogue is still paused.
        // Never cover the choice result or tear down its session mid-frame. This
        // timer keeps processing while the tree is paused, then transfers control
        // only after the player closes the dialogue and the pause state is restored.
        int waitFrames = 0;
        while (GodotObject.IsInstanceValid(this) && IsInsideTree() &&
            (NpcDialogueController.HasActiveDialogue || tree.Paused) && waitFrames < 900)
        {
            await ToSignal(tree.CreateTimer(.1, true), SceneTreeTimer.SignalName.Timeout);
            waitFrames++;
        }

        if (!GodotObject.IsInstanceValid(this) || !IsInsideTree())
            return;
        if (NpcDialogueController.HasActiveDialogue || tree.Paused)
        {
            GD.PushWarning(
                "[EOTR][CAMPAIGN_ENDING] Epilogue launch was deferred because another dialogue or pause screen remained active.");
            _endingStageOpen = false;
            return;
        }

        if (WorldService.Instance.HasPersistentFlag("campaign.ending.presented"))
        {
            _endingStageOpen = false;
            return;
        }

        string heroForm = GameState.Instance.ActiveForm;
        if (string.IsNullOrWhiteSpace(heroForm))
            heroForm = "rift_awakening";

        var layer = new CanvasLayer
        {
            Name = "CampaignEndingCinematicLayer",
            Layer = 120,
            ProcessMode = ProcessModeEnum.Always
        };
        var stage = new CampaignEndingCinematicStage
        {
            Name = "CampaignEndingCinematicStage",
            ProcessMode = ProcessModeEnum.Always
        };
        stage.Configure(outcome.Route, heroForm);
        stage.CloseRequested += OnCampaignEndingCloseRequested;
        layer.AddChild(stage);
        AddChild(layer);

        _endingLayer = layer;
        _endingStage = stage;
        tree.Paused = true;

        if (!stage.IsStageReady)
        {
            GD.PushError(
                $"[EOTR][CAMPAIGN_ENDING] Final 3D epilogue did not load its original rigs " +
                $"for route {outcome.Route}; returning control to the world without marking it presented.");
            stage.CloseRequested -= OnCampaignEndingCloseRequested;
            _endingStage = null;
            _endingLayer = null;
            layer.QueueFree();
            tree.Paused = false;
            _endingStageOpen = false;
            return;
        }

        GD.Print(
            $"[EOTR][CAMPAIGN_ENDING] Opened original-rig 3D epilogue: " +
            $"route={outcome.Route}; hero={heroForm}; recap_decisions={QuestService.Instance.StoryChoices.Count}.");
    }

    private void OnCampaignEndingCloseRequested()
    {
        if (!_endingStageOpen)
            return;

        CampaignEndingCinematicStage? stage = _endingStage;
        CanvasLayer? layer = _endingLayer;
        if (stage is not null && GodotObject.IsInstanceValid(stage))
            stage.CloseRequested -= OnCampaignEndingCloseRequested;

        _endingStage = null;
        _endingLayer = null;
        if (WorldService.Instance is not null &&
            GodotObject.IsInstanceValid(WorldService.Instance))
            WorldService.Instance.SetPersistentFlag("campaign.ending.presented");
        SaveService.Instance?.RequestAutosave();

        if (layer is not null && GodotObject.IsInstanceValid(layer))
            layer.QueueFree();
        if (IsInsideTree())
            GetTree().Paused = false;

        _endingStageOpen = false;
        GD.Print("[EOTR][CAMPAIGN_ENDING] Epilogue acknowledged and presentation state saved.");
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
        if (GameState.Instance is not null && GodotObject.IsInstanceValid(GameState.Instance))
            GameState.Instance.PlayerDefeated -= OnPlayerDefeated;
        if (QuestService.Instance is not null && GodotObject.IsInstanceValid(QuestService.Instance))
            QuestService.Instance.CampaignEndingUnlocked -= OnCampaignEndingUnlocked;

        if (_endingStage is not null && GodotObject.IsInstanceValid(_endingStage))
            _endingStage.CloseRequested -= OnCampaignEndingCloseRequested;
        if (_endingLayer is not null && GodotObject.IsInstanceValid(_endingLayer))
            _endingLayer.QueueFree();
        _endingStage = null;
        _endingLayer = null;
        _endingStageOpen = false;
        if (IsInsideTree())
            GetTree().Paused = false;
    }
}
