using Godot;
using EchoesOfTheRift.Core;
using EchoesOfTheRift.Systems;

namespace EchoesOfTheRift.UI;

public partial class MainMenuController : Control
{
    private VBoxContainer _menu = null!;
    private Button _continueButton = null!;
    private PanelContainer? _settingsPanel;

    public override void _Ready()
    {
        LocaleService.Instance.LanguageChanged += RefreshText;
        Build();
    }

    private void Build()
    {
        SetAnchorsAndOffsetsPreset(LayoutPreset.FullRect);
        var veil = new ColorRect
        {
            Color = new Color(.015f,.025f,.055f,.66f),
            MouseFilter = MouseFilterEnum.Ignore
        };
        veil.SetAnchorsAndOffsetsPreset(LayoutPreset.FullRect);
        AddChild(veil);

        var center = new CenterContainer();
        center.SetAnchorsAndOffsetsPreset(LayoutPreset.FullRect);
        AddChild(center);

        var panel = new PanelContainer { CustomMinimumSize = new Vector2(440, 520) };
        var style = new StyleBoxFlat
        {
            BgColor = new Color(.025f,.06f,.11f,.88f),
            BorderColor = new Color(.20f,.72f,.93f,.68f),
            ContentMarginLeft = 34, ContentMarginRight = 34,
            ContentMarginTop = 30, ContentMarginBottom = 30
        };
        style.SetBorderWidthAll(2);
        style.SetCornerRadiusAll(18);
        panel.AddThemeStyleboxOverride("panel", style);
        center.AddChild(panel);

        _menu = new VBoxContainer();
        _menu.AddThemeConstantOverride("separation", 14);
        panel.AddChild(_menu);

        var title = new Label
        {
            Name = "GameTitle",
            Text = LocaleService.Instance.Text("game_title"),
            HorizontalAlignment = HorizontalAlignment.Center
        };
        title.AddThemeFontSizeOverride("font_size", 38);
        title.AddThemeColorOverride("font_color", new Color(.76f,.91f,1));
        _menu.AddChild(title);

        var subtitle = new Label
        {
            Name = "Subtitle",
            Text = LocaleService.Instance.Text("subtitle"),
            HorizontalAlignment = HorizontalAlignment.Center
        };
        subtitle.AddThemeFontSizeOverride("font_size", 17);
        subtitle.AddThemeColorOverride("font_color", new Color(.65f,.78f,.88f));
        _menu.AddChild(subtitle);

        _menu.AddChild(new Control { CustomMinimumSize = new Vector2(1,16) });
        _continueButton = AddButton("continue", ContinueGame);
        _continueButton.Disabled = !SaveService.Instance.HasAnySave();
        AddButton("new_game", NewGame);
        AddButton("settings", OpenSettings);
        AddButton("language", LocaleService.Instance.ToggleLanguage);
        AddButton("credits", ShowCredits);

        var version = new Label
        {
            Text = "GODOT 4.8 .NET 10  •  ANDROID ARM64",
            HorizontalAlignment = HorizontalAlignment.Center
        };
        version.AddThemeFontSizeOverride("font_size", 12);
        version.AddThemeColorOverride("font_color", new Color(.42f,.55f,.66f));
        _menu.AddChild(version);
        LocaleService.Instance.ApplyDirection(this);
    }

    private Button AddButton(string key, Action action)
    {
        var button = new Button
        {
            Name = key,
            Text = LocaleService.Instance.Text(key),
            CustomMinimumSize = new Vector2(350,52)
        };
        button.AddThemeFontSizeOverride("font_size", 21);
        var normal = new StyleBoxFlat
        {
            BgColor = new Color(.08f,.18f,.28f,.95f),
            BorderColor = new Color(.21f,.51f,.67f,.8f)
        };
        normal.SetBorderWidthAll(1);
        normal.SetCornerRadiusAll(9);
        var hover = (StyleBoxFlat)normal.Duplicate();
        hover.BgColor = new Color(.10f,.32f,.45f,1);
        button.AddThemeStyleboxOverride("normal", normal);
        button.AddThemeStyleboxOverride("hover", hover);
        button.AddThemeStyleboxOverride("pressed", hover);
        button.Pressed += action;
        _menu.AddChild(button);
        return button;
    }

    private void RefreshText()
    {
        if (!IsInsideTree()) return;
        foreach (Node child in _menu.GetChildren())
            if (child is Button button && button.Name.ToString() is "continue" or "new_game" or "settings" or "language" or "credits")
                button.Text = LocaleService.Instance.Text(button.Name);
        if (_menu.GetNodeOrNull<Label>("GameTitle") is Label title)
            title.Text = LocaleService.Instance.Text("game_title");
        if (_menu.GetNodeOrNull<Label>("Subtitle") is Label subtitle)
            subtitle.Text = LocaleService.Instance.Text("subtitle");
        LocaleService.Instance.ApplyDirection(this);
    }

    private void NewGame()
    {
        GameState state = GameState.Instance;
        state.Health = state.MaxHealth;
        state.Energy = state.MaxEnergy;
        state.Stamina = state.MaxStamina;
        state.Level = 1;
        state.Experience = 0;
        state.Currency = 100;
        state.CurrentRegion = "verdant_reach";
        state.ActiveForm = "";
        state.UnlockedForms = ["rift_awakening"];
        state.PlayerPosition = new Vector3(0,1,0);

        WorldService.Instance.DiscoveredRegions = ["verdant_reach"];
        WorldService.Instance.DiscoveredLocations.Clear();
        WorldService.Instance.ActivatedShrines.Clear();
        WorldService.Instance.CompletedBosses.Clear();
        WorldService.Instance.PersistentFlags.Clear();
        InventoryService.Instance.Items = new() { ["health_potion"] = 2, ["herb"] = 3 };
        ProgressionService.Instance.SkillPoints = 0;
        ProgressionService.Instance.UnlockedSkills.Clear();
        ProgressionService.Instance.Attributes = new() { ["power"]=1, ["vitality"]=1, ["agility"]=1, ["focus"]=1 };
        QuestService.Instance.ActiveQuests.Clear();
        QuestService.Instance.CompletedQuests.Clear();
        QuestService.Instance.Accept("first_echoes");
        GetTree().ChangeSceneToFile("res://scenes/opening_cinematic.tscn");
    }

    private void ContinueGame()
    {
        int slot = SaveService.Instance.LatestSlot();
        if (slot > 0 && SaveService.Instance.LoadSlot(slot))
            GetTree().ChangeSceneToFile("res://scenes/gameplay.tscn");
    }

    private void OpenSettings()
    {
        if (_settingsPanel is not null && GodotObject.IsInstanceValid(_settingsPanel))
        {
            _settingsPanel.QueueFree();
            _settingsPanel = null;
            return;
        }
        _settingsPanel = new PanelContainer();
        _settingsPanel.SetAnchorsPreset(LayoutPreset.Center);
        _settingsPanel.CustomMinimumSize = new Vector2(380,240);
        AddChild(_settingsPanel);
        var column = new VBoxContainer();
        _settingsPanel.AddChild(column);
        var heading = new Label
        {
            Text = LocaleService.Instance.Text("quality"),
            HorizontalAlignment = HorizontalAlignment.Center
        };
        column.AddChild(heading);
        foreach (string preset in new[] { "performance", "balanced", "high" })
        {
            var button = new Button { Text = LocaleService.Instance.Text(preset) };
            button.Pressed += () =>
            {
                GameState.Instance.QualityPreset = preset;
                SaveService.Instance.RequestAutosave();
                _settingsPanel?.QueueFree();
                _settingsPanel = null;
            };
            column.AddChild(button);
        }
        var back = new Button { Text = LocaleService.Instance.Text("back") };
        back.Pressed += () =>
        {
            _settingsPanel?.QueueFree();
            _settingsPanel = null;
        };
        column.AddChild(back);
    }

    private void ShowCredits()
    {
        var dialog = new AcceptDialog
        {
            Title = LocaleService.Instance.Text("credits"),
            DialogText = "ECHOES OF THE RIFT\nOriginal project content by the EOTR team.\nBuilt with Godot Engine and C#."
        };
        AddChild(dialog);
        dialog.PopupCentered();
    }

    public override void _ExitTree()
    {
        LocaleService.Instance.LanguageChanged -= RefreshText;
    }
}
