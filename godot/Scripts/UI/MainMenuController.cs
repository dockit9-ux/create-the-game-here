using Godot;
using EchoesOfTheRift.Core;
using EchoesOfTheRift.Systems;

namespace EchoesOfTheRift.UI;

public partial class MainMenuController : Control
{
    private VBoxContainer _menu = null!;
    private Button _continueButton = null!;
    private PanelContainer? _overlayPanel;
    private PanelContainer? _mainPanel;
    private ScrollContainer? _overlayScroll;
    private Viewport? _layoutViewport;
    private Vector2 _overlayDesignSize = new(430f, 430f);

    private static readonly Vector2 MainMenuDesignSize = new(440f, 600f);

    public override void _Ready()
    {
        LocaleService.Instance.LanguageChanged += RefreshText;
        AudioManager.Instance.SetMusicState("menu", 2.2f);
        Build();
        _layoutViewport = GetViewport();
        if (GodotObject.IsInstanceValid(_layoutViewport))
            _layoutViewport.SizeChanged += OnViewportSizeChanged;
        ApplyResponsiveLayout();
    }

    /// <summary>
    /// Keeps the main menu and all modal settings panels within the logical
    /// Android viewport. Scroll containers retain the full content while panel
    /// bounds shrink for landscape phones, portrait phones and display cutouts.
    /// </summary>
    public static Vector2 ComputeResponsivePanelSize(Vector2 viewportSize, Vector2 desiredSize)
    {
        float viewportWidth = float.IsFinite(viewportSize.X) ? Math.Max(1f, viewportSize.X) : 800f;
        float viewportHeight = float.IsFinite(viewportSize.Y) ? Math.Max(1f, viewportSize.Y) : 600f;
        float maximumWidth = Math.Max(120f, viewportWidth * .92f);
        float maximumHeight = Math.Max(120f, viewportHeight * .88f);
        return new Vector2(
            Math.Min(Math.Max(120f, desiredSize.X), maximumWidth),
            Math.Min(Math.Max(120f, desiredSize.Y), maximumHeight));
    }

    public static float ComputeResponsiveSliderWidth(Vector2 panelSize, float desiredWidth = 340f)
    {
        float available = Math.Max(140f, panelSize.X - 84f);
        return Math.Min(Math.Max(140f, desiredWidth), available);
    }

    private void OnViewportSizeChanged() => ApplyResponsiveLayout();

    private void ApplyResponsiveLayout()
    {
        Vector2 viewportSize = GetViewportRect().Size;
        if (_mainPanel is not null && GodotObject.IsInstanceValid(_mainPanel))
            _mainPanel.CustomMinimumSize = ComputeResponsivePanelSize(
                viewportSize, MainMenuDesignSize);

        if (_overlayPanel is not null && GodotObject.IsInstanceValid(_overlayPanel))
        {
            Vector2 panelSize = ComputeResponsivePanelSize(viewportSize, _overlayDesignSize);
            _overlayPanel.CustomMinimumSize = panelSize;
            if (_overlayScroll is not null && GodotObject.IsInstanceValid(_overlayScroll))
                _overlayScroll.CustomMinimumSize = panelSize - new Vector2(28f, 28f);
        }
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
        PremiumCanvasUIFactory.ApplySafeArea(center);
        _mainPanel = new PanelContainer
        {
            Name = "ResponsiveMainMenuPanel",
            CustomMinimumSize = ComputeResponsivePanelSize(
                GetViewportRect().Size, MainMenuDesignSize)
        };
        var panel = _mainPanel;
        var style = new StyleBoxFlat
        {
            BgColor = new Color(.025f,.06f,.11f,.88f),
            BorderColor = new Color(.20f,.72f,.93f,.68f),
            ContentMarginLeft = 30, ContentMarginRight = 30,
            ContentMarginTop = 26, ContentMarginBottom = 26
        };
        style.SetBorderWidthAll(2);
        style.SetCornerRadiusAll(18);
        panel.AddThemeStyleboxOverride("panel", style);
        center.AddChild(panel);

        var scroll = new ScrollContainer { HorizontalScrollMode = ScrollContainer.ScrollMode.Disabled };
        panel.AddChild(scroll);
        _menu = new VBoxContainer();
        _menu.AddThemeConstantOverride("separation", 12);
        scroll.AddChild(_menu);

        var title = new Label
        {
            Name = "GameTitle",
            Text = LocaleService.Instance.Text("game_title"),
            HorizontalAlignment = HorizontalAlignment.Center
        };
        title.AddThemeFontSizeOverride("font_size", 36);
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
        _menu.AddChild(new Control { CustomMinimumSize = new Vector2(1,10) });

        _continueButton = AddButton("continue", ContinueGame);
        _continueButton.Disabled = !SaveService.Instance.HasAnySave();
        AddButton("new_game", NewGame);
        AddButton("load", OpenLoadSelection);
        AddButton("save_slot", OpenSlotSelection);
        AddButton("settings", OpenSettings);
        AddButton("language", LocaleService.Instance.ToggleLanguage);
        AddButton("credits", ShowCredits);
        AddButton("exit", ExitGame);

        var version = new Label
        {
            Text = $"GODOT 4.8 .NET 10  •  ANDROID ARM64  •  SLOT {SaveService.Instance.ActiveSlot}",
            HorizontalAlignment = HorizontalAlignment.Center
        };
        version.Name = "BuildInfo";
        version.AddThemeFontSizeOverride("font_size", 12);
        version.AddThemeColorOverride("font_color", new Color(.42f,.55f,.66f));
        _menu.AddChild(version);
        LocaleService.Instance.ApplyDirection(this);
    }

    private Button AddButton(string key, Action action)
    {
        string label = LocaleService.Instance.Text(key);
        float panelWidth = _mainPanel?.CustomMinimumSize.X ?? 440f;
        float buttonWidth = Math.Min(350f, Math.Max(150f, panelWidth - 88f));
        return PremiumCanvasUIFactory.CreateButton(
            _menu, key, label, label, new Vector2(buttonWidth, 50f),
            () =>
            {
                AudioManager.Instance.PlayOneShot("ui_confirm", .75f);
                action();
            },
            primary: key == "new_game");
    }

    private void RefreshText()
    {
        if (!IsInsideTree()) return;
        foreach (Node child in _menu.GetChildren())
            if (child is Button button &&
                button.Name.ToString() is "continue" or "new_game" or "load" or "save_slot" or "settings" or "language" or "credits" or "exit")
                button.Text = LocaleService.Instance.Text(button.Name);
        if (_menu.GetNodeOrNull<Label>("GameTitle") is Label title)
            title.Text = LocaleService.Instance.Text("game_title");
        if (_menu.GetNodeOrNull<Label>("Subtitle") is Label subtitle)
            subtitle.Text = LocaleService.Instance.Text("subtitle");
        if (_menu.GetNodeOrNull<Label>("BuildInfo") is Label buildInfo)
            buildInfo.Text = $"GODOT 4.8 .NET 10  •  ANDROID ARM64  •  SLOT {SaveService.Instance.ActiveSlot}";
        _continueButton.Disabled = !SaveService.Instance.HasAnySave();
        LocaleService.Instance.ApplyDirection(this);
    }

    private void NewGame()
    {
        GameState state = GameState.Instance;
        state.BaseMaximumHealth = 100;
        state.BaseMaximumEnergy = 100;
        state.MaxHealth = 100;
        state.Health = 100;
        state.MaxEnergy = 100;
        state.Energy = 25;
        state.MaxStamina = 100;
        state.Stamina = 100;
        state.Level = 1;
        state.Experience = 0;
        state.Currency = 100;
        state.Vitality = state.Strength = state.Agility = state.Spirit = 0;
        state.EquippedWeapon = "weapon.training_sword";
        state.EquippedArmour = "armour.traveler";
        state.CurrentRegion = "verdant_reach";
        state.ActiveForm = "";
        state.UnlockedForms = ["rift_awakening"];
        state.PlayerPosition = new Vector3(0,1,0);
        state.PlayerRotation = Quaternion.Identity;

        WorldService.Instance.DiscoveredRegions = ["verdant_reach"];
        WorldService.Instance.DiscoveredLocations.Clear();
        WorldService.Instance.ActivatedShrines.Clear();
        WorldService.Instance.CompletedBosses.Clear();
        WorldService.Instance.PersistentFlags.Clear();
        WorldPersistentState.Instance.OpenedCacheIds.Clear();
        WorldPersistentState.Instance.OpenedDoorIds.Clear();
        WorldPersistentState.Instance.ActivatedMechanismIds.Clear();
        WorldPersistentState.Instance.DestroyedObjectIds.Clear();
        WorldPersistentState.Instance.CollectedWorldDropIds.Clear();

        InventoryService.Instance.Items = new()
        {
            ["item.healing_herb"] = 2,
            ["item.ancient_key"] = 1
        };
        InventoryService.Instance.Capacity = 60;
        EquipmentService.Instance.Restore(new EquipmentSnapshot());
        ProgressionService.Instance.SkillPoints = 0;
        ProgressionService.Instance.UnlockedSkills.Clear();
        QuestService.Instance.ActiveQuests.Clear();
        QuestService.Instance.CompletedQuests.Clear();
        QuestService.Instance.Accept("quest.first_echoes");
        SaveService.Instance.RequestAutosave();
        GetTree().ChangeSceneToFile("res://scenes/opening_cinematic.tscn");
    }

    private void ContinueGame()
    {
        int slot = SaveService.Instance.HasSlot(SaveService.Instance.ActiveSlot)
            ? SaveService.Instance.ActiveSlot
            : SaveService.Instance.LatestSlot();
        if (slot > 0 && SaveService.Instance.LoadSlot(slot))
        {
            SaveService.Instance.SelectSlot(slot);
            GetTree().ChangeSceneToFile("res://scenes/gameplay.tscn");
        }
    }

    private void OpenLoadSelection()
    {
        if (!ShowOverlay(LocaleService.Instance.Text("load"), new Vector2(430, 430), out VBoxContainer? column))
            return;

        for (int slot = 1; slot <= SaveService.SlotCount; slot++)
        {
            int selectedSlot = slot;
            bool exists = SaveService.Instance.HasSlot(slot);
            string slotLabel = LocaleService.Instance.IsRtl ? $"الخانة {slot}" : $"Slot {slot}";
            string stateLabel = exists
                ? (LocaleService.Instance.IsRtl ? "تحميل الحفظ" : "Load saved progress")
                : (LocaleService.Instance.IsRtl ? "لا يوجد حفظ" : "No save data");
            var loadButton = new Button
            {
                Name = "LoadSlot_" + slot,
                Text = $"{slotLabel} — {stateLabel}",
                Disabled = !exists,
                CustomMinimumSize = new Vector2(340, 48)
            };
            loadButton.Pressed += () =>
            {
                if (!SaveService.Instance.LoadSlot(selectedSlot))
                    return;

                SaveService.Instance.SelectSlot(selectedSlot);
                CloseOverlay();
                GetTree().ChangeSceneToFile("res://scenes/gameplay.tscn");
            };
            column!.AddChild(loadButton);
        }

        AddOverlayBackButton(column!);
        LocaleService.Instance.ApplyDirection(_overlayPanel!);
    }

    private void ExitGame()
    {
        CloseOverlay();
        GetTree().Quit();
    }

    private void OpenSlotSelection()
    {
        if (!ShowOverlay(LocaleService.Instance.Text("save_slot"), new Vector2(420,390), out VBoxContainer? column))
            return;

        for (int slot = 1; slot <= SaveService.SlotCount; slot++)
        {
            int selectedSlot = slot;
            bool exists = SaveService.Instance.HasSlot(slot);
            string status = exists
                ? (LocaleService.Instance.IsRtl ? "يحتوي على حفظ" : "Saved")
                : (LocaleService.Instance.IsRtl ? "فارغ" : "Empty");
            string active = slot == SaveService.Instance.ActiveSlot ? "  ✓" : "";
            var button = new Button
            {
                Text = $"{(LocaleService.Instance.IsRtl ? "الخانة" : "Slot")} {slot} — {status}{active}",
                CustomMinimumSize = new Vector2(330,48)
            };
            button.Pressed += () =>
            {
                SaveService.Instance.SelectSlot(selectedSlot);
                if (_menu.GetNodeOrNull<Label>("BuildInfo") is Label info)
                    info.Text = $"GODOT 4.8 .NET 10  •  ANDROID ARM64  •  SLOT {SaveService.Instance.ActiveSlot}";
                _continueButton.Disabled = !SaveService.Instance.HasAnySave();
                CloseOverlay();
            };
            column!.AddChild(button);
        }
        AddOverlayBackButton(column!);
    }

    private void OpenSettings()
    {
        if (!ShowOverlay(LocaleService.Instance.Text("settings"), new Vector2(450,610), out VBoxContainer? column))
            return;

        AddSlider(column!, LocaleService.Instance.IsRtl ? "الصوت الرئيسي" : "Master volume",
            0, 1, .05, GameState.Instance.MasterVolume,
            value => AudioManager.Instance.SetVolume("Master", (float)value));
        AddSlider(column!, LocaleService.Instance.IsRtl ? "صوت الحوار" : "Dialogue volume",
            0, 1, .05, GameState.Instance.DialogueVolume,
            value => AudioManager.Instance.SetVolume("Dialogue", (float)value));
        AddSectionTitle(column!, LocaleService.Instance.Text("quality"));
        foreach (string preset in new[] { "low", "medium", "high", "ultra" })
        {
            var button = new Button { Text = LocaleService.Instance.Text(preset) };
            button.Pressed += () =>
            {
                if (!MobilePerformanceProfile.ConfigurePreset(GameState.Instance, preset))
                    return;
                ApplyPerformanceSettings();
                SaveService.Instance.RequestAutosave();
            };
            column!.AddChild(button);
        }

        AddSlider(column!, LocaleService.Instance.IsRtl ? "موسيقى" : "Music",
            0, 1, .05, GameState.Instance.MusicVolume,
            value => AudioManager.Instance.SetVolume("Music", (float)value));
        AddSlider(column!, LocaleService.Instance.IsRtl ? "المؤثرات الصوتية" : "Sound effects",
            0, 1, .05, GameState.Instance.EffectsVolume,
            value => AudioManager.Instance.SetVolume("SFX", (float)value));
        AddSlider(column!, LocaleService.Instance.IsRtl ? "أصوات البيئة" : "Ambience",
            0, 1, .05, GameState.Instance.AmbienceVolume,
            value => AudioManager.Instance.SetVolume("Ambience", (float)value));
        AddSlider(column!, LocaleService.Instance.IsRtl ? "حساسية الكاميرا" : "Camera sensitivity",
            .02, .3, .01, GameState.Instance.CameraSensitivity,
            value => GameState.Instance.CameraSensitivity = (float)value);
        AddSlider(column!, LocaleService.Instance.IsRtl ? "شفافية واجهة اللعب" : "HUD opacity",
            .25, 1, .05, GameState.Instance.HudOpacity,
            value => GameState.Instance.HudOpacity = (float)value);
        AddSlider(column!, LocaleService.Instance.IsRtl ? "حجم أزرار اللمس" : "Touch control size",
            .7, 1.5, .05, GameState.Instance.ControlScale,
            value => GameState.Instance.ControlScale = (float)value);
        AddSlider(column!, LocaleService.Instance.IsRtl ? "دقة العرض ثلاثي الأبعاد" : "3D render scale",
            .55, 1, .05, GameState.Instance.RenderScale,
            value =>
            {
                GameState.Instance.RenderScale = (float)value;
                ApplyPerformanceSettings();
            });
        AddSlider(column!, LocaleService.Instance.IsRtl ? "جودة الظلال" : "Shadow quality",
            0, 2, 1, GameState.Instance.ShadowQuality,
            value =>
            {
                GameState.Instance.ShadowQuality = (int)value;
                GameState.Instance.ShadowsEnabled = value > 0;
                ApplyPerformanceSettings();
            });
        AddSlider(column!, LocaleService.Instance.IsRtl ? "مسافة الظلال" : "Shadow distance",
            8, 100, 4, GameState.Instance.ShadowDistance,
            value =>
            {
                GameState.Instance.ShadowDistance = (float)value;
                ApplyPerformanceSettings();
            });
        AddSlider(column!, LocaleService.Instance.Text("anti_aliasing"),
            0, 5, 1, GameState.Instance.AntiAliasingMode,
            value =>
            {
                GameState.Instance.AntiAliasingMode = (int)value;
                ApplyPerformanceSettings();
            });
        AddSlider(column!, LocaleService.Instance.Text("texture_bias"),
            -.5, 2, .25, GameState.Instance.TextureMipmapBias,
            value =>
            {
                GameState.Instance.TextureMipmapBias = (float)value;
                ApplyPerformanceSettings();
            });
        AddSlider(column!, LocaleService.Instance.Text("anisotropic_filtering"),
            0, 4, 1, GameState.Instance.AnisotropicFilteringLevel,
            value =>
            {
                GameState.Instance.AnisotropicFilteringLevel = (int)value;
                ApplyPerformanceSettings();
            });
        AddSlider(column!, LocaleService.Instance.IsRtl ? "معدل الإطارات المستهدف" : "Target frame rate",
            30, 120, 30, GameState.Instance.TargetFrameRate,
            value =>
            {
                GameState.Instance.TargetFrameRate = (int)value;
                ApplyPerformanceSettings();
            });

        AddToggle(column!, LocaleService.Instance.IsRtl ? "واجهة اليد اليسرى" : "Left-handed layout",
            GameState.Instance.LeftHandedLayout, value => GameState.Instance.LeftHandedLayout = value);
        AddToggle(column!, LocaleService.Instance.IsRtl ? "عكس محور الكاميرا العمودي" : "Invert camera Y-axis",
            GameState.Instance.InvertCameraY, value => GameState.Instance.InvertCameraY = value);
        AddToggle(column!, LocaleService.Instance.IsRtl ? "مساعدة التصويب" : "Aim assist",
            GameState.Instance.AimAssistEnabled, value => GameState.Instance.AimAssistEnabled = value);
        AddToggle(column!, LocaleService.Instance.IsRtl ? "الاهتزاز" : "Haptic feedback",
            GameState.Instance.VibrationEnabled, value => GameState.Instance.VibrationEnabled = value);
        AddToggle(column!, LocaleService.Instance.IsRtl ? "تقليل اهتزاز الكاميرا" : "Reduced camera shake",
            GameState.Instance.ReducedCameraShake, value => GameState.Instance.ReducedCameraShake = value);
        AddOverlayBackButton(column!);
    }

    private static void ApplyPerformanceSettings()
    {
        GameState.Instance.NotifySettingsChanged();
        if (MobilePerformanceProfile.Instance is null ||
            !GodotObject.IsInstanceValid(MobilePerformanceProfile.Instance))
            Engine.MaxFps = GameState.Instance.TargetFrameRate;
    }

    private bool ShowOverlay(string title, Vector2 size, out VBoxContainer? column)
    {
        if (_overlayPanel is not null && GodotObject.IsInstanceValid(_overlayPanel))
        {
            CloseOverlay();
            column = null;
            return false;
        }

        _overlayDesignSize = size;
        Vector2 responsiveSize = ComputeResponsivePanelSize(GetViewportRect().Size, size);
        _overlayPanel = new PanelContainer();
        _overlayPanel.SetAnchorsPreset(LayoutPreset.Center);
        _overlayPanel.CustomMinimumSize = responsiveSize;
        _overlayPanel.ProcessMode = ProcessModeEnum.Always;
        AddChild(_overlayPanel);

        _overlayScroll = new ScrollContainer
        {
            CustomMinimumSize = responsiveSize - new Vector2(28f, 28f),
            HorizontalScrollMode = ScrollContainer.ScrollMode.Disabled
        };
        _overlayPanel.AddChild(_overlayScroll);
        var scroll = _overlayScroll;
        column = new VBoxContainer();
        column.AddThemeConstantOverride("separation", 9);
        scroll.AddChild(column);
        AddSectionTitle(column, title);
        LocaleService.Instance.ApplyDirection(_overlayPanel);
        return true;
    }

    private static void AddSectionTitle(VBoxContainer column, string title)
    {
        var label = new Label
        {
            Text = title,
            HorizontalAlignment = HorizontalAlignment.Center
        };
        label.AddThemeFontSizeOverride("font_size", 22);
        column.AddChild(label);
    }

    private void AddSlider(VBoxContainer column, string labelText, double min, double max,
        double step, double initial, Action<double> changed)
    {
        var row = new VBoxContainer();
        row.AddChild(new Label { Text = labelText });
        var slider = new HSlider
        {
            MinValue = min,
            MaxValue = max,
            Step = step,
            Value = Math.Clamp(initial, min, max),
            CustomMinimumSize = new Vector2(
                ComputeResponsiveSliderWidth(
                    _overlayPanel?.CustomMinimumSize ?? new Vector2(424f, 580f)), 24f),
            SizeFlagsHorizontal = SizeFlags.ExpandFill
        };
        slider.ValueChanged += value =>
        {
            changed(value);
            SaveService.Instance.RequestAutosave();
        };
        row.AddChild(slider);
        column.AddChild(row);
    }

    private void AddToggle(VBoxContainer column, string labelText, bool initial, Action<bool> changed)
    {
        var toggle = new CheckButton { Text = labelText, ButtonPressed = initial };
        toggle.Toggled += value =>
        {
            changed(value);
            SaveService.Instance.RequestAutosave();
        };
        column.AddChild(toggle);
    }

    private void AddOverlayBackButton(VBoxContainer column)
    {
        var back = new Button { Text = LocaleService.Instance.Text("back") };
        back.Pressed += CloseOverlay;
        column.AddChild(back);
    }

    private void CloseOverlay()
    {
        if (_overlayPanel is not null && GodotObject.IsInstanceValid(_overlayPanel))
            _overlayPanel.QueueFree();
        _overlayPanel = null;
        _overlayScroll = null;
    }

    private void ShowCredits()
    {
        var dialog = new AcceptDialog
        {
            Title = LocaleService.Instance.Text("credits"),
            DialogText = "ECHOES OF THE RIFT\nOriginal art and gameplay source preserved from the project.\nGodot 4.8 .NET / C#."
        };
        AddChild(dialog);
        dialog.PopupCentered();
    }

    public override void _ExitTree()
    {
        LocaleService.Instance.LanguageChanged -= RefreshText;
        if (_layoutViewport is not null && GodotObject.IsInstanceValid(_layoutViewport))
            _layoutViewport.SizeChanged -= OnViewportSizeChanged;
        _layoutViewport = null;
    }
}
