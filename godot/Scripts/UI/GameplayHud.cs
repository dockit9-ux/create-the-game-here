using Godot;
using EchoesOfTheRift.Actors;
using EchoesOfTheRift.Core;
using EchoesOfTheRift.Systems;

namespace EchoesOfTheRift.UI;

public partial class GameplayHud : CanvasLayer
{
    private PlayerCharacter _player = null!;
    private ProgressBar _health = null!;
    private ProgressBar _energy = null!;
    private ProgressBar _stamina = null!;
    private Label _level = null!;
    private Label _objective = null!;
    private Label _region = null!;
    private Label _diagnostics = null!;
    private Control? _pausePanel;
    private double _refreshClock;

    public override void _Ready()
    {
        ProcessMode = ProcessModeEnum.Always;
    }

    public void Setup(PlayerCharacter player)
    {
        _player = player;
        BuildInterface();
        GameState.Instance.Connect(GameState.SignalName.StateChanged, Callable.From(RefreshBars));
        RefreshBars();
    }

    private void BuildInterface()
    {
        var root = new Control();
        root.SetAnchorsAndOffsetsPreset(LayoutPreset.FullRect);
        root.MouseFilter = Control.MouseFilterEnum.Pass;
        AddChild(root);

        var top = new VBoxContainer { Position = new Vector2(28, 22), CustomMinimumSize = new Vector2(310, 120) };
        root.AddChild(top);
        _level = MakeLabel(LocaleService.Instance.Text("level") + " 1", 22);
        top.AddChild(_level);
        _health = MakeBar(new Color(.78f,.15f,.19f));
        _energy = MakeBar(new Color(.10f,.56f,.92f));
        _stamina = MakeBar(new Color(.20f,.76f,.45f));
        top.AddChild(_health);
        top.AddChild(_energy);
        top.AddChild(_stamina);

        _objective = MakeLabel(LocaleService.Instance.Text("first_objective"), 19);
        _objective.AnchorLeft = .28f;
        _objective.AnchorRight = .72f;
        _objective.AnchorTop = .04f;
        _objective.AnchorBottom = .13f;
        _objective.HorizontalAlignment = HorizontalAlignment.Center;
        _objective.AutowrapMode = TextServer.AutowrapMode.WordSmart;
        root.AddChild(_objective);

        _region = MakeLabel(LocaleService.Instance.Text("region") + ": " + WorldService.Instance.CurrentRegion.NameAr, 19);
        _region.AnchorLeft = .70f;
        _region.AnchorRight = .98f;
        _region.AnchorTop = .03f;
        _region.AnchorBottom = .09f;
        _region.HorizontalAlignment = HorizontalAlignment.Right;
        root.AddChild(_region);

        _diagnostics = MakeLabel("", 15);
        _diagnostics.AnchorLeft = .02f;
        _diagnostics.AnchorRight = .25f;
        _diagnostics.AnchorTop = .22f;
        _diagnostics.AnchorBottom = .28f;
        root.AddChild(_diagnostics);

        var mobile = new MobileControls();
        mobile.SetAnchorsAndOffsetsPreset(LayoutPreset.FullRect);
        root.AddChild(mobile);

        var pause = new Button
        {
            Text = "Ⅱ",
            Position = new Vector2(28, 158),
            CustomMinimumSize = new Vector2(66, 54)
        };
        pause.Pressed += TogglePause;
        root.AddChild(pause);
        LocaleService.Instance.ApplyDirection(root);
    }

    private static Label MakeLabel(string text, int fontSize)
    {
        var label = new Label
        {
            Text = text,
            MouseFilter = Control.MouseFilterEnum.Ignore
        };
        label.AddThemeFontSizeOverride("font_size", fontSize);
        label.AddThemeColorOverride("font_color", new Color(.94f,.97f,1));
        label.AddThemeColorOverride("font_shadow_color", new Color(0,.02f,.05f,.9f));
        label.AddThemeConstantOverride("shadow_offset_x", 2);
        label.AddThemeConstantOverride("shadow_offset_y", 2);
        return label;
    }

    private static ProgressBar MakeBar(Color color)
    {
        var bar = new ProgressBar
        {
            CustomMinimumSize = new Vector2(290, 14),
            ShowPercentage = false
        };
        var fill = new StyleBoxFlat { BgColor = color };
        fill.SetCornerRadiusAll(7);
        var background = new StyleBoxFlat { BgColor = new Color(.02f,.04f,.08f,.78f) };
        background.SetCornerRadiusAll(7);
        bar.AddThemeStyleboxOverride("fill", fill);
        bar.AddThemeStyleboxOverride("background", background);
        return bar;
    }

    public override void _Process(double delta)
    {
        _refreshClock += delta;
        if (_refreshClock < .25) return;
        _refreshClock = 0;
        _diagnostics.Text = $"FPS {Engine.GetFramesPerSecond()}  |  {1000.0 / Math.Max(1, Engine.GetFramesPerSecond()):0.0} ms";
        _level.Text = LocaleService.Instance.Text("level") + " " + GameState.Instance.Level;
        _region.Text = LocaleService.Instance.Text("region") + ": " + WorldService.Instance.CurrentRegion.NameAr;
    }

    private void RefreshBars()
    {
        if (_health is null) return;
        GameState state = GameState.Instance;
        _health.MaxValue = state.MaxHealth;
        _health.Value = state.Health;
        _energy.MaxValue = state.MaxEnergy;
        _energy.Value = state.Energy;
        _stamina.MaxValue = state.MaxStamina;
        _stamina.Value = state.Stamina;
    }

    private void TogglePause()
    {
        if (_pausePanel is not null && GodotObject.IsInstanceValid(_pausePanel))
        {
            _pausePanel.QueueFree();
            _pausePanel = null;
            GetTree().Paused = false;
            return;
        }

        GetTree().Paused = true;
        var panel = new PanelContainer();
        panel.SetAnchorsPreset(LayoutPreset.Center);
        panel.CustomMinimumSize = new Vector2(360, 280);
        _pausePanel = panel;
        AddChild(panel);
        var column = new VBoxContainer();
        panel.AddChild(column);
        var title = MakeLabel(LocaleService.Instance.Text("pause"), 28);
        title.HorizontalAlignment = HorizontalAlignment.Center;
        column.AddChild(title);

        var resume = new Button { Text = LocaleService.Instance.Text("resume") };
        resume.Pressed += TogglePause;
        column.AddChild(resume);

        var save = new Button { Text = LocaleService.Instance.Text("save") };
        save.Pressed += () =>
        {
            GetTree().Paused = false;
            SaveService.Instance.SaveSlot(SaveService.Instance.ActiveSlot);
            TogglePause();
        };
        column.AddChild(save);

        var menu = new Button { Text = LocaleService.Instance.Text("quit") };
        menu.Pressed += () =>
        {
            GetTree().Paused = false;
            SaveService.Instance.SaveSlot(1);
            GetTree().ChangeSceneToFile("res://scenes/main_menu.tscn");
        };
        column.AddChild(menu);
    }
}
