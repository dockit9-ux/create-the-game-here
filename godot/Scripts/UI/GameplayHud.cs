using Godot;
using EchoesOfTheRift.Actors;
using EchoesOfTheRift.Core;
using EchoesOfTheRift.Systems;
using EchoesOfTheRift.World;

namespace EchoesOfTheRift.UI;

public partial class GameplayHud : CanvasLayer
{
    private PlayerCharacter _player = null!;
    private CombatController _combat = null!;
    private TargetLockController _targetLock = null!;

    private ProgressBar _health = null!;
    private ProgressBar _energy = null!;
    private ProgressBar _stamina = null!;
    private ProgressBar _experience = null!;
    private ProgressBar _transformGauge = null!;
    private ProgressBar _bossHealth = null!;

    private Label _level = null!;
    private Label _objective = null!;
    private Label _region = null!;
    private Label _transformStatus = null!;
    private Label _abilityStatus = null!;
    private Label _targetStatus = null!;
    private Label _interactionPrompt = null!;
    private Label _bossName = null!;
    private Label _criticalHitFeedback = null!;
    private float _criticalFeedbackRemaining;

    private Control? _hudRoot;
    private float _lastAppliedHudOpacity = -1f;
    private Control? _pausePanel;
    private PanelContainer? _pauseSettingsPanel;
    private PanelContainer? _popupPanel;
    private Control? _bossEncounterOverlay;
    private Tween? _bossEncounterTween;
    private CanvasLayer? _campaignEndingOverlay;
    private Control? _campaignEndingStage;
    private Tween? _campaignEndingTween;
    private bool _campaignEndingWasPaused;
    private readonly HashSet<BossCharacter> _trackedBosses = new();
    private double _refreshClock;
    private string _selectedMapRegionId = "";

    public override void _Ready() => ProcessMode = ProcessModeEnum.Always;

    public void Setup(PlayerCharacter player)
    {
        _player = player;
        _combat = player.GetNode<CombatController>("CombatController");
        _targetLock = player.GetNode<TargetLockController>("TargetLockController");
        BuildInterface();
        GameState.Instance.Connect(GameState.SignalName.StateChanged, Callable.From(RefreshBars));
        WorldService.Instance.RegionChanged += OnRegionChanged;
        WorldService.Instance.MapOpenRequested += OnMapOpenRequested;
        _combat.CriticalStrikeLanded += OnCriticalStrikeLanded;
        BossCharacter.BossReady += OnBossReady;
        BossCharacter.BossRemoved += OnBossRemoved;
        QuestService.Instance.CampaignEndingUnlocked += OnCampaignEndingUnlocked;
        RefreshBars();
        RefreshStatus();

        BossCharacter? alreadyPresentBoss = GetTree().GetFirstNodeInGroup("bosses") as BossCharacter;
        if (alreadyPresentBoss is not null && GodotObject.IsInstanceValid(alreadyPresentBoss))
            OnBossReady(alreadyPresentBoss);

        if (WorldService.Instance.HasPersistentFlag("campaign.ending.unlocked") &&
            !WorldService.Instance.HasPersistentFlag("campaign.ending.presented"))
        {
            CampaignConsequenceOutcome outcome =
                CampaignConsequenceCatalog.Resolve(QuestService.Instance.StoryChoices);
            if (outcome.HasAllFiveDecisions)
                ShowCampaignEnding(outcome);
        }
    }

    private void OnCampaignEndingUnlocked(CampaignConsequenceOutcome outcome) =>
        ShowCampaignEnding(outcome);

    private void ShowCampaignEnding(CampaignConsequenceOutcome outcome)
    {
        if (!outcome.HasAllFiveDecisions ||
            outcome.Route == CampaignEndingRoute.Unresolved ||
            _campaignEndingOverlay is not null)
            return;

        _campaignEndingWasPaused = GetTree().Paused;
        GetTree().Paused = true;

        bool english = LocaleService.Instance.CurrentLocale == "en";
        Vector2 viewport = GetViewport().GetVisibleRect().Size;
        bool compact = viewport.Y < 620f;
        Vector2 panelSize = new(
            Math.Min(760f, viewport.X * .9f),
            Math.Min(680f, viewport.Y * .9f));

        var layer = new CanvasLayer
        {
            Name = "CampaignEndingCinematic",
            Layer = 90,
            ProcessMode = ProcessModeEnum.Always
        };
        AddChild(layer);
        _campaignEndingOverlay = layer;

        var cinematicStage = new CampaignEndingCinematicStage
        {
            Name = "CampaignEndingOriginalRigStage",
            Modulate = new Color(1f, 1f, 1f, 0f),
            ProcessMode = ProcessModeEnum.Always
        };
        cinematicStage.Configure(outcome.Route, GameState.Instance.ActiveForm);
        cinematicStage.SetAnchorsAndOffsetsPreset(Control.LayoutPreset.FullRect);
        layer.AddChild(cinematicStage);
        _campaignEndingStage = cinematicStage;

        var shade = new ColorRect
        {
            Name = "CampaignEndingShade",
            Color = new Color(.003f, .008f, .024f, 0f),
            MouseFilter = Control.MouseFilterEnum.Stop,
            ProcessMode = ProcessModeEnum.Always
        };
        shade.SetAnchorsAndOffsetsPreset(Control.LayoutPreset.FullRect);
        layer.AddChild(shade);

        var panel = new PanelContainer
        {
            Name = "CampaignEndingPanel",
            Size = panelSize,
            CustomMinimumSize = panelSize,
            Position = -panelSize * .5f,
            ProcessMode = ProcessModeEnum.Always,
            Modulate = new Color(1f, 1f, 1f, 0f)
        };
        panel.SetAnchorsPreset(Control.LayoutPreset.Center);
        var style = new StyleBoxFlat
        {
            // Preserve a cinematic window to the original hero/boss stage behind
            // the ending copy. The dark tint remains high enough for legibility.
            BgColor = new Color(.012f, .026f, .058f, .84f),
            BorderColor = outcome.Route switch
            {
                CampaignEndingRoute.Restoration => new Color(.30f, .78f, .58f, .96f),
                CampaignEndingRoute.Containment => new Color(.62f, .38f, .86f, .96f),
                _ => new Color(.48f, .68f, .92f, .96f)
            }
        };
        style.SetBorderWidthAll(2);
        style.SetCornerRadiusAll(18);
        style.ContentMarginLeft = compact ? 16 : 28;
        style.ContentMarginRight = compact ? 16 : 28;
        style.ContentMarginTop = compact ? 14 : 26;
        style.ContentMarginBottom = compact ? 14 : 24;
        panel.AddThemeStyleboxOverride("panel", style);
        layer.AddChild(panel);

        var column = new VBoxContainer
        {
            Alignment = BoxContainer.AlignmentMode.Center,
            ProcessMode = ProcessModeEnum.Always
        };
        column.AddThemeConstantOverride("separation", compact ? 8 : 16);
        panel.AddChild(column);

        var eyebrow = MakeLabel(english ? "ECHOES OF THE RIFT" : "أصداء الصدع", compact ? 13 : 16);
        eyebrow.HorizontalAlignment = HorizontalAlignment.Center;
        eyebrow.AddThemeColorOverride("font_color", new Color(.62f, .78f, .96f));
        column.AddChild(eyebrow);

        var title = MakeLabel(
            CampaignConsequenceCatalog.GetEndingTitle(outcome.Route, english), compact ? 27 : 34);
        title.HorizontalAlignment = HorizontalAlignment.Center;
        title.AutowrapMode = TextServer.AutowrapMode.WordSmart;
        title.AddThemeColorOverride("font_color", new Color(.98f, .91f, .72f));
        column.AddChild(title);

        var body = MakeLabel(
            CampaignConsequenceCatalog.GetEndingBody(outcome.Route, english), compact ? 16 : 21);
        body.HorizontalAlignment = HorizontalAlignment.Center;
        body.VerticalAlignment = VerticalAlignment.Center;
        body.AutowrapMode = TextServer.AutowrapMode.WordSmart;
        body.SizeFlagsVertical = Control.SizeFlags.ExpandFill;
        column.AddChild(body);

        var decisionHeading = MakeLabel(
            english ? "YOUR FIVE DECISIONS" : "قراراتك الخمسة",
            compact ? 12 : 14);
        decisionHeading.HorizontalAlignment = HorizontalAlignment.Center;
        decisionHeading.AddThemeColorOverride("font_color", new Color(.60f, .82f, .94f));
        column.AddChild(decisionHeading);

        IReadOnlyList<string> decisionRecap =
            CampaignConsequenceCatalog.GetDecisionRecapLines(
                QuestService.Instance.StoryChoices, english);
        var decisionLines = MakeLabel(
            string.Join("  •  ", decisionRecap), compact ? 12 : 14);
        decisionLines.HorizontalAlignment = HorizontalAlignment.Center;
        decisionLines.AutowrapMode = TextServer.AutowrapMode.WordSmart;
        decisionLines.SizeFlagsHorizontal = Control.SizeFlags.ExpandFill;
        decisionLines.AddThemeColorOverride("font_color", new Color(.84f, .88f, .96f));
        column.AddChild(decisionLines);

        var tally = MakeLabel(
            CampaignConsequenceCatalog.GetJournalSummary(outcome, english), compact ? 13 : 16);
        tally.HorizontalAlignment = HorizontalAlignment.Center;
        tally.AddThemeColorOverride("font_color", new Color(.70f, .82f, .92f));
        column.AddChild(tally);

        var continueButton = new Button
        {
            Name = "CampaignEndingContinue",
            Text = english ? "Continue" : "متابعة",
            CustomMinimumSize = new Vector2(220, compact ? 46 : 54),
            ProcessMode = ProcessModeEnum.Always
        };
        continueButton.Pressed += DismissCampaignEnding;
        column.AddChild(continueButton);
        LocaleService.Instance.ApplyDirection(panel);

        AudioManager.Instance.PlayOneShot("quest_complete", .95f);
        _campaignEndingTween?.Kill();
        Tween tween = CreateTween();
        tween.SetPauseMode(Tween.TweenPauseMode.Process)
            .SetTrans(Tween.TransitionType.Cubic)
            .SetEase(Tween.EaseType.Out);
        tween.TweenProperty(shade, new NodePath("color:a"), .48f, .85f);
        tween.Parallel().TweenProperty(cinematicStage, new NodePath("modulate:a"), 1f, 1.35f);
        tween.Parallel().TweenProperty(panel, new NodePath("modulate:a"), 1f, .95f);
        tween.Parallel().TweenProperty(panel, new NodePath("scale"), Vector2.One, 1.0f);
        _campaignEndingTween = tween;
    }

    private void DismissCampaignEnding()
    {
        _campaignEndingTween?.Kill();
        _campaignEndingTween = null;
        if (_campaignEndingOverlay is not null &&
            GodotObject.IsInstanceValid(_campaignEndingOverlay))
            _campaignEndingOverlay.QueueFree();
        _campaignEndingOverlay = null;
        _campaignEndingStage = null;

        WorldService.Instance.SetPersistentFlag("campaign.ending.presented");
        GetTree().Paused = _campaignEndingWasPaused;
    }

    private void OnBossReady(BossCharacter boss)
    {
        if (!GodotObject.IsInstanceValid(boss) || !boss.IsInsideTree() || boss.IsDefeated)
            return;

        if (_trackedBosses.Add(boss))
            boss.BossPhaseChanged += OnBossPhaseChanged;

        if (_bossEncounterOverlay is not null)
            return;

        _bossEncounterTween?.Kill();
        _bossEncounterOverlay?.QueueFree();

        var overlay = new Control
        {
            Name = "BossEncounterCinematicBanner",
            ProcessMode = ProcessModeEnum.Always,
            MouseFilter = Control.MouseFilterEnum.Ignore,
            Modulate = new Color(1f, 1f, 1f, 0f)
        };
        overlay.SetAnchorsAndOffsetsPreset(Control.LayoutPreset.FullRect);
        AddChild(overlay);
        _bossEncounterOverlay = overlay;

        var shade = new ColorRect
        {
            Name = "BossEncounterShade",
            Color = new Color(.006f, .012f, .032f, .34f),
            MouseFilter = Control.MouseFilterEnum.Ignore
        };
        shade.AnchorLeft = 0f;
        shade.AnchorRight = 1f;
        shade.AnchorTop = .22f;
        shade.AnchorBottom = .53f;
        overlay.AddChild(shade);

        var panel = new PanelContainer
        {
            Name = "BossEncounterPanel",
            AnchorLeft = .07f,
            AnchorRight = .93f,
            AnchorTop = .275f,
            AnchorBottom = .49f,
            Position = new Vector2(0f, -26f),
            MouseFilter = Control.MouseFilterEnum.Ignore
        };
        var style = new StyleBoxFlat
        {
            BgColor = new Color(.018f, .035f, .074f, .94f),
            BorderColor = new Color(.75f, .28f, .23f, .88f)
        };
        style.SetBorderWidthAll(2);
        style.SetCornerRadiusAll(12);
        style.ContentMarginLeft = 18;
        style.ContentMarginRight = 18;
        style.ContentMarginTop = 10;
        style.ContentMarginBottom = 10;
        panel.AddThemeStyleboxOverride("panel", style);
        overlay.AddChild(panel);

        var column = new VBoxContainer
        {
            Alignment = BoxContainer.AlignmentMode.Center
        };
        column.AddThemeConstantOverride("separation", 5);
        panel.AddChild(column);

        bool english = LocaleService.Instance.CurrentLocale == "en";
        var eyebrow = MakeLabel(
            english ? "BOSS ENCOUNTER" : "مواجهة الزعيم", 14);
        eyebrow.HorizontalAlignment = HorizontalAlignment.Center;
        eyebrow.AddThemeColorOverride("font_color", new Color(1f, .57f, .35f));
        column.AddChild(eyebrow);

        var name = MakeLabel(boss.DisplayName, 32);
        name.Name = "BossEncounterName";
        name.HorizontalAlignment = HorizontalAlignment.Center;
        name.AutowrapMode = TextServer.AutowrapMode.WordSmart;
        name.AddThemeColorOverride("font_color", new Color(.98f, .94f, .89f));
        column.AddChild(name);

        LocaleService.Instance.ApplyDirection(overlay);

        AudioManager.Instance.SetMusicState("boss", .9f);
        AudioManager.Instance.PlayOneShot("boss_telegraph", .9f);
        _player.TriggerCombatCameraImpact(.048f);

        Tween tween = CreateTween();
        tween.SetTrans(Tween.TransitionType.Cubic)
            .SetEase(Tween.EaseType.Out);
        tween.TweenProperty(overlay, new NodePath("modulate:a"), 1f, .36f);
        tween.Parallel().TweenProperty(panel, new NodePath("position:y"), 0f, .48f);
        tween.Chain().TweenInterval(2.35f);
        tween.SetTrans(Tween.TransitionType.Sine)
            .SetEase(Tween.EaseType.In);
        tween.TweenProperty(overlay, new NodePath("modulate:a"), 0f, .48f);
        tween.TweenCallback(Callable.From(() =>
        {
            if (GodotObject.IsInstanceValid(overlay))
                overlay.QueueFree();
            if (_bossEncounterOverlay == overlay)
                _bossEncounterOverlay = null;
            _bossEncounterTween = null;
        }));
        _bossEncounterTween = tween;
    }

    private void OnBossPhaseChanged(int phaseIndex)
    {
        if (phaseIndex <= 0)
            return;

        AudioManager.Instance.SetMusicState("boss", .65f);
        AudioManager.Instance.PlayOneShot("boss_telegraph", .82f);
        _player.TriggerCombatCameraImpact(.038f);
    }

    private void OnBossRemoved(BossCharacter boss)
    {
        if (_trackedBosses.Remove(boss) && GodotObject.IsInstanceValid(boss))
            boss.BossPhaseChanged -= OnBossPhaseChanged;

        AudioManager.Instance.PlayOneShot("quest_complete", .82f);
        if (GetTree().GetNodesInGroup("bosses").Count == 0)
            AudioManager.Instance.SetMusicState("explore", 2.8f);
    }

    private void BuildInterface()
    {
        var root = new Control();
        root.SetAnchorsAndOffsetsPreset(Control.LayoutPreset.FullRect);
        root.MouseFilter = Control.MouseFilterEnum.Pass;
        AddChild(root);

        var safeRoot = new Control
        {
            Name = "SafeAreaHUD",
            MouseFilter = Control.MouseFilterEnum.Ignore
        };
        safeRoot.SetAnchorsAndOffsetsPreset(Control.LayoutPreset.FullRect);
        _hudRoot = safeRoot;
        root.AddChild(safeRoot);
        PremiumCanvasUIFactory.ApplySafeArea(safeRoot);

        var top = new VBoxContainer
        {
            Position = new Vector2(26, 20),
            CustomMinimumSize = new Vector2(300, 145)
        };
        top.AddThemeConstantOverride("separation", 4);
        safeRoot.AddChild(top);

        _level = MakeLabel(LocaleService.Instance.Text("level") + " 1", 20);
        top.AddChild(_level);

        _health = MakeBar(new Color(.78f,.15f,.19f), 290, 13);
        _energy = MakeBar(new Color(.10f,.56f,.92f), 290, 13);
        _stamina = MakeBar(new Color(.20f,.76f,.45f), 290, 13);
        _experience = MakeBar(new Color(.78f,.62f,.20f), 290, 7);
        top.AddChild(_health);
        top.AddChild(_energy);
        top.AddChild(_stamina);
        top.AddChild(_experience);

        _objective = MakeLabel(LocaleService.Instance.Text("first_objective"), 17);
        _objective.AnchorLeft = .28f;
        _objective.AnchorRight = .72f;
        _objective.AnchorTop = .035f;
        _objective.AnchorBottom = .145f;
        _objective.HorizontalAlignment = HorizontalAlignment.Center;
        _objective.AutowrapMode = TextServer.AutowrapMode.WordSmart;
        safeRoot.AddChild(_objective);

        _region = MakeLabel("", 17);
        _region.AnchorLeft = .72f;
        _region.AnchorRight = .98f;
        _region.AnchorTop = .025f;
        _region.AnchorBottom = .08f;
        _region.HorizontalAlignment = HorizontalAlignment.Right;
        safeRoot.AddChild(_region);

        _transformStatus = MakeLabel("", 15);
        _transformStatus.AnchorLeft = .72f;
        _transformStatus.AnchorRight = .98f;
        _transformStatus.AnchorTop = .09f;
        _transformStatus.AnchorBottom = .125f;
        _transformStatus.HorizontalAlignment = HorizontalAlignment.Right;
        safeRoot.AddChild(_transformStatus);

        _transformGauge = MakeBar(new Color(.55f,.30f,.92f), 230, 9);
        _transformGauge.AnchorLeft = .77f;
        _transformGauge.AnchorRight = .98f;
        _transformGauge.AnchorTop = .13f;
        _transformGauge.AnchorBottom = .15f;
        safeRoot.AddChild(_transformGauge);

        _bossName = MakeLabel("", 18);
        _bossName.AnchorLeft = .32f;
        _bossName.AnchorRight = .68f;
        _bossName.AnchorTop = .16f;
        _bossName.AnchorBottom = .205f;
        _bossName.HorizontalAlignment = HorizontalAlignment.Center;
        _bossName.Visible = false;
        safeRoot.AddChild(_bossName);

        _bossHealth = MakeBar(new Color(.72f,.12f,.24f), 420, 12);
        _bossHealth.AnchorLeft = .34f;
        _bossHealth.AnchorRight = .66f;
        _bossHealth.AnchorTop = .205f;
        _bossHealth.AnchorBottom = .225f;
        _bossHealth.Visible = false;
        safeRoot.AddChild(_bossHealth);

        _targetStatus = MakeLabel("", 16);
        _targetStatus.AnchorLeft = .30f;
        _targetStatus.AnchorRight = .70f;
        _targetStatus.AnchorTop = .78f;
        _targetStatus.AnchorBottom = .83f;
        _targetStatus.HorizontalAlignment = HorizontalAlignment.Center;
        safeRoot.AddChild(_targetStatus);

        _criticalHitFeedback = MakeLabel("", 31);
        _criticalHitFeedback.AnchorLeft = .34f;
        _criticalHitFeedback.AnchorRight = .66f;
        _criticalHitFeedback.AnchorTop = .37f;
        _criticalHitFeedback.AnchorBottom = .44f;
        _criticalHitFeedback.HorizontalAlignment = HorizontalAlignment.Center;
        _criticalHitFeedback.AddThemeColorOverride("font_color", new Color(1f, .78f, .22f));
        _criticalHitFeedback.AddThemeFontSizeOverride("font_size", 31);
        _criticalHitFeedback.Visible = false;
        safeRoot.AddChild(_criticalHitFeedback);

        _interactionPrompt = MakeLabel("", 19);
        _interactionPrompt.AnchorLeft = .25f;
        _interactionPrompt.AnchorRight = .75f;
        _interactionPrompt.AnchorTop = .70f;
        _interactionPrompt.AnchorBottom = .76f;
        _interactionPrompt.HorizontalAlignment = HorizontalAlignment.Center;
        _interactionPrompt.AutowrapMode = TextServer.AutowrapMode.WordSmart;
        _interactionPrompt.Visible = false;
        safeRoot.AddChild(_interactionPrompt);

        _abilityStatus = MakeLabel("", 14);
        _abilityStatus.AnchorLeft = .02f;
        _abilityStatus.AnchorRight = .35f;
        _abilityStatus.AnchorTop = .84f;
        _abilityStatus.AnchorBottom = .96f;
        safeRoot.AddChild(_abilityStatus);

        var mobile = new MobileControls();
        mobile.SetAnchorsAndOffsetsPreset(Control.LayoutPreset.FullRect);
        root.AddChild(mobile);

        var diagnostics = new PerformanceDiagnosticsOverlay { Name = "PerformanceDiagnostics" };
        diagnostics.SetAnchorsAndOffsetsPreset(Control.LayoutPreset.FullRect);
        root.AddChild(diagnostics);

        AddHudButton(safeRoot, "Ⅱ", new Vector2(26, 158), TogglePause);
        AddHudButton(safeRoot, "⌖", new Vector2(104, 158), ToggleWorldMap);
        AddHudButton(safeRoot, "☷", new Vector2(182, 158), ToggleQuestJournal);
        AddHudButton(safeRoot, "▣", new Vector2(260, 158), ToggleInventory);
        AddHudButton(safeRoot, "⚔", new Vector2(338, 158), ToggleEquipment);
        AddHudButton(safeRoot, "✧", new Vector2(416, 158), ToggleSkills);

        LocaleService.Instance.ApplyDirection(root);
    }

    private void AddHudButton(Control parent, string text, Vector2 position, Action action)
    {
        Button button = PremiumCanvasUIFactory.CreateButton(
            parent, "Hud_" + text, text, text, new Vector2(62, 50),
            () =>
            {
                AudioManager.Instance.PlayOneShot("ui_confirm", .55f);
                action();
            });
        button.Position = position;
    }

    private static Label MakeLabel(string text, int fontSize)
    {
        var label = new Label { Text = text, MouseFilter = Control.MouseFilterEnum.Ignore };
        label.AddThemeFontSizeOverride("font_size", fontSize);
        label.AddThemeColorOverride("font_color", new Color(.94f,.97f,1));
        label.AddThemeColorOverride("font_shadow_color", new Color(0,.02f,.05f,.9f));
        label.AddThemeConstantOverride("shadow_offset_x", 2);
        label.AddThemeConstantOverride("shadow_offset_y", 2);
        return label;
    }

    private static ProgressBar MakeBar(Color color, float width, float height)
    {
        var bar = new ProgressBar
        {
            CustomMinimumSize = new Vector2(width, height),
            ShowPercentage = false
        };
        var fill = new StyleBoxFlat { BgColor = color };
        fill.SetCornerRadiusAll(6);
        var background = new StyleBoxFlat { BgColor = new Color(.02f,.04f,.08f,.78f) };
        background.SetCornerRadiusAll(6);
        bar.AddThemeStyleboxOverride("fill", fill);
        bar.AddThemeStyleboxOverride("background", background);
        return bar;
    }

    public override void _Process(double delta)
    {
        ApplyHudOpacity();
        if (_criticalFeedbackRemaining > 0)
        {
            _criticalFeedbackRemaining = Math.Max(0, _criticalFeedbackRemaining - (float)delta);
            if (_criticalFeedbackRemaining <= 0 && GodotObject.IsInstanceValid(_criticalHitFeedback))
                _criticalHitFeedback.Visible = false;
        }

        _refreshClock += delta;
        if (_refreshClock < .2) return;
        _refreshClock = 0;
        RefreshStatus();
    }

    private void ApplyHudOpacity()
    {
        if (_hudRoot is null || !GodotObject.IsInstanceValid(_hudRoot))
            return;
        float alpha = Mathf.Clamp(GameState.Instance.HudOpacity, .25f, 1f);
        if (Math.Abs(alpha - _lastAppliedHudOpacity) < .005f)
            return;
        _hudRoot.Modulate = new Color(1f, 1f, 1f, alpha);
        _lastAppliedHudOpacity = alpha;
    }

    private void OnCriticalStrikeLanded()
    {
        if (_criticalHitFeedback is null || !GodotObject.IsInstanceValid(_criticalHitFeedback))
            return;

        _criticalHitFeedback.Text = LocaleService.Instance.CurrentLocale == "en"
            ? "CRITICAL HIT!"
            : "ضربة حرجة!";
        _criticalHitFeedback.Visible = true;
        _criticalFeedbackRemaining = .85f;
    }

    private void RefreshBars()
    {
        if (_health is null || !GodotObject.IsInstanceValid(_health)) return;
        GameState state = GameState.Instance;
        _health.MaxValue = Math.Max(1, state.MaxHealth);
        _health.Value = state.Health;
        _energy.MaxValue = Math.Max(1, state.MaxEnergy);
        _energy.Value = state.Energy;
        _stamina.MaxValue = Math.Max(1, state.MaxStamina);
        _stamina.Value = state.Stamina;
        long nextLevel = ProgressionService.Instance.ExperienceForNextLevel();
        _experience.MaxValue = Math.Max(1, nextLevel);
        _experience.Value = state.Experience;
    }

    private void RefreshStatus()
    {
        if (_level is null || !GodotObject.IsInstanceValid(_level)) return;
        bool english = LocaleService.Instance.CurrentLocale == "en";
        _level.Text = $"{LocaleService.Instance.Text("level")} {GameState.Instance.Level}";
        RegionDefinition region = WorldService.Instance.CurrentRegion;
        _region.Text = $"{LocaleService.Instance.Text("region")}: {(english ? region.NameEn : region.NameAr)}";

        _interactionPrompt.Text = _player.CurrentInteractionPrompt;
        var connectedControllers = Input.GetConnectedJoypads();
        if (!string.IsNullOrWhiteSpace(_interactionPrompt.Text) && connectedControllers.Count > 0)
        {
            string controllerName = Input.GetJoyName(connectedControllers[0]);
            bool playStation = controllerName.Contains("Sony", StringComparison.OrdinalIgnoreCase) ||
                controllerName.Contains("PlayStation", StringComparison.OrdinalIgnoreCase);
            _interactionPrompt.Text = $"{(playStation ? "□" : "X")}  {_interactionPrompt.Text}";
        }
        _interactionPrompt.Visible = !string.IsNullOrWhiteSpace(_interactionPrompt.Text);

        IReadOnlyList<string> campaignObjective =
            CampaignChapterJournal.BuildHudObjectiveLines(QuestService.Instance, english);
        _objective.Text = campaignObjective.Count > 0
            ? string.Join("\n", campaignObjective)
            : LocaleService.Instance.Text("first_objective");

        if (string.IsNullOrEmpty(GameState.Instance.ActiveForm))
        {
            _transformStatus.Text = english ? "Rift energy" : "طاقة الصدع";
            _transformGauge.MaxValue = Math.Max(1, GameState.Instance.MaxEnergy);
            _transformGauge.Value = GameState.Instance.Energy;
        }
        else
        {
            FormDefinition form = GameCatalog.Forms[GameState.Instance.ActiveForm];
            string formName = english ? form.NameEn : form.NameAr;
            double remaining = _player.GetNode<TransformationController>("TransformationController").RemainingSeconds;
            _transformStatus.Text = $"{formName}  •  {remaining:0.0}s";
            _transformGauge.MaxValue = Math.Max(1, form.Duration);
            _transformGauge.Value = remaining;
        }

        EnemyCharacter? target = _targetLock.CurrentTarget;
        if (target is not null && GodotObject.IsInstanceValid(target))
        {
            string targetName = string.IsNullOrWhiteSpace(target.DisplayName) ? target.ArchetypeId : target.DisplayName;
            _targetStatus.Text = $"{targetName}  •  {target.Health:0}/{target.MaxHealth:0}";
        }
        else
            _targetStatus.Text = "";

        BossCharacter? boss = GetTree().GetFirstNodeInGroup("bosses") as BossCharacter;
        if (boss is not null && GodotObject.IsInstanceValid(boss))
        {
            _bossName.Text = boss.DisplayName;
            _bossHealth.MaxValue = Math.Max(1, boss.MaxHealth);
            _bossHealth.Value = boss.Health;
            _bossName.Visible = _bossHealth.Visible = boss.Health > 0;
        }
        else
            _bossName.Visible = _bossHealth.Visible = false;

        string[] abilityIds = ["spiral_core", "rift_blast", "earthbreaker", "nova_burst"];
        _abilityStatus.Text = string.Join("   ", abilityIds.Select(id =>
        {
            float cooldown = _combat.GetAbilityCooldownRemaining(id);
            string name = english ? GameCatalog.Abilities[id].NameEn : GameCatalog.Abilities[id].NameAr;
            return $"{name}: {(cooldown <= 0 ? (english ? "Ready" : "جاهز") : $"{cooldown:0.0}s")}";
        }));
    }

    private void ToggleWorldMap()
    {
        if (IsPopupOpen()) { ClosePopup(); return; }
        OpenWorldMapForRegion(GameState.Instance.CurrentRegion);
    }

    private void OnMapOpenRequested(string regionId)
    {
        if (IsPopupOpen()) ClosePopup();
        OpenWorldMapForRegion(regionId);
    }

    private void OpenWorldMapForRegion(string regionId)
    {
        RegionDefinition? selectedRegion = GameCatalog.Regions
            .FirstOrDefault(region => region.Id == GameCatalog.NormalizeRegionId(regionId));
        _selectedMapRegionId = selectedRegion?.Id ?? GameState.Instance.CurrentRegion;

        bool english = LocaleService.Instance.CurrentLocale == "en";
        OpenPanel(LocaleService.Instance.IsRtl ? "خريطة العالم" : "World Map",
            new Vector2(620, 540), out VBoxContainer column);

        foreach (RegionDefinition region in GameCatalog.Regions)
        {
            bool discovered = WorldService.Instance.DiscoveredRegions.Contains(region.Id);
            bool originalAvailable = WorldService.Instance.HasOriginalEnvironment(region.Id);
            bool isSelected = region.Id == _selectedMapRegionId;
            string name = english ? region.NameEn : region.NameAr;
            string status = isSelected
                ? (english ? "Current selection" : "الموقع المحدد")
                : !originalAvailable
                    ? (english ? "Original environment unavailable" : "أصول البيئة الأصلية غير متوفرة")
                    : discovered
                        ? (english ? "Discovered" : "مكتشفة")
                        : GameState.Instance.Level < region.UnlockLevel
                            ? (english
                                ? $"Locked · Level {region.UnlockLevel}"
                                : $"مغلقة · المستوى {region.UnlockLevel}")
                            : (english ? "Undiscovered · Find the regional gate" : "غير مكتشفة · اعثر على بوابة المنطقة");

            // Every authored region can be previewed on the world map. Only
            // discovered location markers are shown, and fast travel remains
            // restricted to discovered, activated shrines.
            var regionButton = new Button
            {
                Text = $"{(isSelected ? "◆ " : "◇ ")}{name} — {status}",
                Disabled = !originalAvailable
            };
            string selectedId = region.Id;
            regionButton.Pressed += () => OpenWorldMapForRegion(selectedId);
            column.AddChild(regionButton);
        }

        column.AddChild(new HSeparator());
        string selectedName = english ? selectedRegion?.NameEn ?? "Region" :
            selectedRegion?.NameAr ?? "المنطقة";
        AddSection(column, english
            ? "Discovered sites — " + selectedName
            : "المواقع المكتشفة — " + selectedName);

        if (!WorldService.Instance.DiscoveredRegions.Contains(_selectedMapRegionId) &&
            selectedRegion is not null)
        {
            string accessHint = GameState.Instance.Level < selectedRegion.UnlockLevel
                ? (english
                    ? $"Reach level {selectedRegion.UnlockLevel}, then enter through this region's gate from the previous area."
                    : $"بلغ المستوى {selectedRegion.UnlockLevel}، ثم اعبر بوابة هذه المنطقة من المنطقة السابقة.")
                : (english
                    ? "This region is not discovered yet. Find and use its gate in the previous area to reveal its sites."
                    : "لم تُكتشف هذه المنطقة بعد. اعثر على بوابتها في المنطقة السابقة واعبرها لكشف مواقعها.");
            column.AddChild(MakeLabel(accessHint, 15));
        }

        foreach (MapLocationDefinition location in GameCatalog.MapLocations
                     .Where(item => item.RegionId == _selectedMapRegionId &&
                         WorldService.Instance.DiscoveredLocations.Contains(item.Id)))
        {
            string name = english ? location.NameEn : location.NameAr;
            var row = new HBoxContainer();
            row.AddChild(new Label { Text = name, SizeFlagsHorizontal = Control.SizeFlags.ExpandFill });
            if (location.Kind == MapLocationKind.Shrine &&
                location.SupportsFastTravel &&
                WorldService.Instance.ActivatedShrines.Contains(location.Id) &&
                WorldService.Instance.HasFastTravelShrineInRegion(location.RegionId))
            {
                var travel = new Button { Text = english ? "Travel" : "انتقال" };
                MapLocationDefinition selected = location;
                travel.Pressed += () =>
                {
                    // Fast travel is asynchronous across region scenes. The
                    // WorldRegionLoader commits the selected shrine position only
                    // after the destination scene and its original assets are ready.
                    if (WorldService.Instance.FastTravel(selected))
                        ClosePopup();
                };
                row.AddChild(travel);
            }
            column.AddChild(row);
        }
        AddPopupCloseButton(column);
    }

    private void ToggleQuestJournal()
    {
        if (IsPopupOpen()) { ClosePopup(); return; }
        bool english = LocaleService.Instance.CurrentLocale == "en";
        OpenPanel(english ? "Quest Journal" : "سجل المهام", new Vector2(620,520), out VBoxContainer column);
        IReadOnlyList<string> lines = QuestService.Instance.GetJournalLines(english);
        if (lines.Count == 0)
            column.AddChild(MakeLabel(english ? "No active quests." : "لا توجد مهام نشطة.", 17));
        else
            foreach (string line in lines)
                column.AddChild(MakeLabel(line, 17));

        foreach ((string questId, QuestProgress progress) in QuestService.Instance.ActiveQuests)
        {
            if (!progress.Completed) continue;
            string reward = english ? "Claim reward" : "استلام المكافأة";
            var claim = new Button { Text = $"{reward}: {GetQuestName(questId, english)}" };
            claim.Pressed += () =>
            {
                QuestService.Instance.ClaimReward(questId);
                ClosePopup();
                ToggleQuestJournal();
            };
            column.AddChild(claim);
        }
        AddPopupCloseButton(column);
    }

    private static string GetQuestName(string questId, bool english) =>
        GameCatalog.Quests.TryGetValue(questId, out QuestDefinition? quest)
            ? (english ? quest.NameEn : quest.NameAr) : questId;

    private void ToggleInventory()
    {
        if (IsPopupOpen()) { ClosePopup(); return; }
        bool english = LocaleService.Instance.CurrentLocale == "en";
        OpenPanel(english ? "Inventory & Crafting" : "الحقيبة والتصنيع",
            new Vector2(620,560), out VBoxContainer column);

        AddSection(column, english ? "Inventory" : "محتويات الحقيبة");
        column.AddChild(MakeLabel(
            $"{(english ? "Slots" : "الخانات")}: {InventoryService.Instance.UsedSlots}/{InventoryService.Instance.Capacity}",
            15));

        if (InventoryService.Instance.Items.Count == 0)
            column.AddChild(MakeLabel(english ? "Your inventory is empty." : "الحقيبة فارغة.", 16));

        foreach ((string itemId, int quantity) in InventoryService.Instance.Items.OrderBy(x => x.Key))
        {
            ItemDefinition? item = GameCatalog.Items.GetValueOrDefault(itemId);
            string name = item is null ? itemId : english ? item.NameEn : item.NameAr;
            string line = $"{name}  ×{quantity}";
            if (item is not null && (item.HealthRestoration > 0 || item.EnergyRestoration > 0))
            {
                var row = new HBoxContainer();
                row.AddChild(new Label { Text = line, SizeFlagsHorizontal = Control.SizeFlags.ExpandFill });
                var use = new Button { Text = english ? "Use" : "استخدم" };
                string selectedItem = itemId;
                use.Pressed += () =>
                {
                    InventoryService.Instance.Consume(selectedItem);
                    ClosePopup();
                    ToggleInventory();
                    RefreshBars();
                };
                row.AddChild(use);
                column.AddChild(row);
            }
            else
                column.AddChild(MakeLabel(line, 16));
        }

        column.AddChild(new HSeparator());
        AddSection(column, english ? "Crafting" : "التصنيع");
        foreach (CraftingRecipe recipe in GameCatalog.Recipes.Values)
        {
            string recipeName = english ? recipe.NameEn : recipe.NameAr;
            string ingredients = string.Join(" + ", recipe.Ingredients.Select(ingredient =>
            {
                ItemDefinition? item = GameCatalog.Items.GetValueOrDefault(ingredient.ItemId);
                return $"{(item is null ? ingredient.ItemId : english ? item.NameEn : item.NameAr)} ×{ingredient.Quantity}";
            }));
            var row = new VBoxContainer();
            row.AddChild(MakeLabel($"{recipeName} — {ingredients} — {recipe.CurrencyCost} ◈", 15));
            var craft = new Button { Text = english ? "Craft" : "اصنع" };
            string selectedRecipe = recipe.Id;
            craft.Pressed += () =>
            {
                bool success = InventoryService.Instance.Craft(selectedRecipe);
                ClosePopup();
                ToggleInventory();
                if (!success) GD.PushWarning("Crafting requirements are not met or the inventory is full.");
            };
            row.AddChild(craft);
            column.AddChild(row);
        }

        AddPopupCloseButton(column);
    }

    private void ToggleEquipment()
    {
        if (IsPopupOpen()) { ClosePopup(); return; }
        bool english = LocaleService.Instance.CurrentLocale == "en";
        OpenPanel(english ? "Equipment" : "المعدات", new Vector2(620,560), out VBoxContainer column);

        AddSection(column, english ? "Weapons" : "الأسلحة");
        foreach (WeaponDefinition weapon in GameCatalog.Weapons.Values)
        {
            bool unlocked = EquipmentService.Instance.IsWeaponUnlocked(weapon.Id);
            bool equipped = GameState.Instance.EquippedWeapon == weapon.Id;
            string name = english ? weapon.NameEn : weapon.NameAr;
            var row = new HBoxContainer();
            row.AddChild(new Label
            {
                Text = $"{name}  •  {(unlocked ? equipped ? (english ? "Equipped" : "مجهز") : (english ? "Owned" : "مملوك") : $"{weapon.UnlockCost} ◈")}",
                SizeFlagsHorizontal = Control.SizeFlags.ExpandFill
            });
            var button = new Button
            {
                Text = !unlocked ? (english ? "Unlock" : "فتح")
                    : equipped ? (english ? "Equipped" : "مجهز")
                    : (english ? "Equip" : "تجهيز"),
                Disabled = equipped
            };
            string selectedWeapon = weapon.Id;
            button.Pressed += () =>
            {
                if (!EquipmentService.Instance.IsWeaponUnlocked(selectedWeapon))
                    EquipmentService.Instance.TryUnlockWeapon(selectedWeapon);
                else
                    EquipmentService.Instance.TryEquipWeapon(selectedWeapon);
                ClosePopup();
                ToggleEquipment();
                RefreshBars();
            };
            row.AddChild(button);
            column.AddChild(row);
        }

        column.AddChild(new HSeparator());
        AddSection(column, english ? "Armour" : "الدروع");
        foreach (ArmourDefinition armour in GameCatalog.Armours.Values)
        {
            bool unlocked = EquipmentService.Instance.IsArmourUnlocked(armour.Id);
            bool equipped = GameState.Instance.EquippedArmour == armour.Id;
            string name = english ? armour.NameEn : armour.NameAr;
            var row = new HBoxContainer();
            row.AddChild(new Label
            {
                Text = $"{name}  •  {(unlocked ? equipped ? (english ? "Equipped" : "مجهز") : (english ? "Owned" : "مملوك") : $"{armour.UnlockCost} ◈")}",
                SizeFlagsHorizontal = Control.SizeFlags.ExpandFill
            });
            var button = new Button
            {
                Text = !unlocked ? (english ? "Unlock" : "فتح")
                    : equipped ? (english ? "Equipped" : "مجهز")
                    : (english ? "Equip" : "تجهيز"),
                Disabled = equipped
            };
            string selectedArmour = armour.Id;
            button.Pressed += () =>
            {
                if (!EquipmentService.Instance.IsArmourUnlocked(selectedArmour))
                    EquipmentService.Instance.TryUnlockArmour(selectedArmour);
                else
                    EquipmentService.Instance.TryEquipArmour(selectedArmour);
                ClosePopup();
                ToggleEquipment();
                RefreshBars();
            };
            row.AddChild(button);
            column.AddChild(row);
        }

        var upgradeWeapon = new Button
        {
            Text = english ? "Upgrade equipped weapon" : "ترقية السلاح المجهز"
        };
        upgradeWeapon.Pressed += () =>
        {
            EquipmentService.Instance.TryUpgradeEquippedWeapon();
            ClosePopup();
            ToggleEquipment();
        };
        column.AddChild(upgradeWeapon);

        var upgradeArmour = new Button
        {
            Text = english ? "Upgrade equipped armour" : "ترقية الدرع المجهز"
        };
        upgradeArmour.Pressed += () =>
        {
            EquipmentService.Instance.TryUpgradeEquippedArmour();
            ClosePopup();
            ToggleEquipment();
            RefreshBars();
        };
        column.AddChild(upgradeArmour);
        AddPopupCloseButton(column);
    }

    private void ToggleSkills()
    {
        if (IsPopupOpen()) { ClosePopup(); return; }
        bool english = LocaleService.Instance.CurrentLocale == "en";
        OpenPanel(english ? "Skill Trees" : "أشجار المهارات", new Vector2(620,560), out VBoxContainer column);
        column.AddChild(MakeLabel(
            $"{(english ? "Available skill points" : "نقاط المهارة المتاحة")}: {ProgressionService.Instance.SkillPoints}",
            18));

        foreach (SkillCategory category in Enum.GetValues<SkillCategory>())
        {
            string treeName = english ? category switch
            {
                SkillCategory.PhysicalCombat => "Physical Combat",
                SkillCategory.WeaponMastery => "Weapon Mastery",
                SkillCategory.EnergyTechniques => "Energy Techniques",
                SkillCategory.TransformationMastery => "Transformation Mastery",
                SkillCategory.Defence => "Defence",
                _ => "Mobility"
            } : category switch
            {
                SkillCategory.PhysicalCombat => "القتال الجسدي",
                SkillCategory.WeaponMastery => "إتقان الأسلحة",
                SkillCategory.EnergyTechniques => "تقنيات الطاقة",
                SkillCategory.TransformationMastery => "إتقان التحولات",
                SkillCategory.Defence => "الدفاع",
                _ => "الحركة"
            };
            SkillDefinition[] treeSkills = GameCatalog.Skills.Values
                .Where(skill => skill.Category == category)
                .OrderBy(skill => skill.RequiredLevel)
                .ThenBy(skill => skill.Id, StringComparer.Ordinal)
                .ToArray();
            int unlockedInTree = treeSkills.Count(skill =>
                ProgressionService.Instance.UnlockedSkills.Contains(skill.Id));
            AddSection(column, $"{treeName}  •  {unlockedInTree}/{treeSkills.Length}");
            foreach (SkillDefinition skill in treeSkills)
            {
                SkillUnlockState unlockState =
                    ProgressionService.Instance.GetSkillUnlockState(skill.Id);
                bool canUnlock = unlockState == SkillUnlockState.Ready;
                string name = english ? skill.NameEn : skill.NameAr;
                string description = english ? skill.DescriptionEn : skill.DescriptionAr;
                var row = new VBoxContainer();
                row.AddChild(MakeLabel(
                    $"{name} — {description}",
                    15));

                if (!string.IsNullOrEmpty(skill.PrerequisiteSkillId) &&
                    GameCatalog.Skills.TryGetValue(skill.PrerequisiteSkillId, out SkillDefinition? prerequisite))
                {
                    string prerequisiteName = english ? prerequisite.NameEn : prerequisite.NameAr;
                    row.AddChild(MakeLabel(
                        english ? $"Requires: {prerequisiteName}" : $"تتطلب: {prerequisiteName}",
                        12));
                }

                row.AddChild(MakeLabel(
                    $"{(english ? "Level" : "المستوى")} {skill.RequiredLevel}  •  " +
                    $"{skill.SkillPointCost} {(english ? "skill points" : "نقاط مهارة")}",
                    12));

                string status = unlockState switch
                {
                    SkillUnlockState.Unlocked => english ? "✓ Unlocked" : "✓ مفتوحة",
                    SkillUnlockState.Ready => english ? "Ready to unlock" : "جاهزة للفتح",
                    SkillUnlockState.RequiresLevel => english
                        ? $"Requires level {skill.RequiredLevel}"
                        : $"تتطلب المستوى {skill.RequiredLevel}",
                    SkillUnlockState.RequiresPrerequisite => english
                        ? "Unlock the prerequisite first"
                        : "افتح المهارة السابقة أولاً",
                    SkillUnlockState.RequiresSkillPoints => english
                        ? $"Need {skill.SkillPointCost} skill points"
                        : $"تحتاج {skill.SkillPointCost} نقاط مهارة",
                    _ => english ? "Unknown skill" : "مهارة غير معروفة"
                };
                var statusLabel = MakeLabel(status, 13);
                statusLabel.AddThemeColorOverride("font_color",
                    unlockState == SkillUnlockState.Unlocked ? new Color(.50f, .88f, .66f) :
                    unlockState == SkillUnlockState.Ready ? new Color(.70f, .83f, 1f) :
                    new Color(.72f, .75f, .82f));
                row.AddChild(statusLabel);

                var button = new Button
                {
                    Text = unlockState switch
                    {
                        SkillUnlockState.Unlocked => english ? "Unlocked" : "مفتوحة",
                        SkillUnlockState.Ready => english ? "Unlock Skill" : "فتح المهارة",
                        _ => english ? "Locked" : "مغلقة"
                    },
                    Disabled = !canUnlock,
                    CustomMinimumSize = new Vector2(0, 42)
                };
                string selectedSkill = skill.Id;
                button.Pressed += () =>
                {
                    if (ProgressionService.Instance.UnlockSkill(selectedSkill))
                    {
                        ClosePopup();
                        ToggleSkills();
                        RefreshBars();
                    }
                };
                row.AddChild(button);
                column.AddChild(row);
            }
        }
        AddPopupCloseButton(column);
    }

    private void OpenPanel(string title, Vector2 size, out VBoxContainer column)
    {
        GetTree().Paused = true;
        _popupPanel = new PanelContainer
        {
            CustomMinimumSize = size,
            ProcessMode = ProcessModeEnum.Always
        };
        _popupPanel.SetAnchorsPreset(Control.LayoutPreset.Center);
        AddChild(_popupPanel);
        var scroll = new ScrollContainer
        {
            CustomMinimumSize = size - new Vector2(24,24),
            HorizontalScrollMode = ScrollContainer.ScrollMode.Disabled
        };
        _popupPanel.AddChild(scroll);
        column = new VBoxContainer();
        column.AddThemeConstantOverride("separation", 9);
        scroll.AddChild(column);
        AddSection(column, title);
        LocaleService.Instance.ApplyDirection(_popupPanel);
    }

    private static void AddSection(VBoxContainer column, string title)
    {
        var label = MakeLabel(title, 23);
        label.HorizontalAlignment = HorizontalAlignment.Center;
        column.AddChild(label);
    }

    private void AddPopupCloseButton(VBoxContainer column)
    {
        var close = new Button { Text = LocaleService.Instance.Text("back") };
        close.Pressed += ClosePopup;
        column.AddChild(close);
    }

    private bool IsPopupOpen() =>
        _popupPanel is not null && GodotObject.IsInstanceValid(_popupPanel);

    private void ClosePopup()
    {
        if (_popupPanel is not null && GodotObject.IsInstanceValid(_popupPanel))
            _popupPanel.QueueFree();
        _popupPanel = null;
        GetTree().Paused = false;
    }

    private void OpenPauseSettings()
    {
        if (_pauseSettingsPanel is not null &&
            GodotObject.IsInstanceValid(_pauseSettingsPanel))
            return;

        GetTree().Paused = true;
        bool english = LocaleService.Instance.CurrentLocale == "en";
        Vector2 viewport = GetViewport().GetVisibleRect().Size;
        Vector2 panelSize = new(
            Mathf.Clamp(viewport.X * .92f, 300f, 620f),
            Mathf.Clamp(viewport.Y * .88f, 360f, 760f));

        _pauseSettingsPanel = new PanelContainer
        {
            Name = "InGameSettingsPanel",
            CustomMinimumSize = panelSize,
            ProcessMode = ProcessModeEnum.Always
        };
        _pauseSettingsPanel.SetAnchorsPreset(Control.LayoutPreset.Center);
        AddChild(_pauseSettingsPanel);

        var scroll = new ScrollContainer
        {
            CustomMinimumSize = panelSize - new Vector2(24f, 24f),
            HorizontalScrollMode = ScrollContainer.ScrollMode.Disabled
        };
        _pauseSettingsPanel.AddChild(scroll);
        var column = new VBoxContainer();
        column.AddThemeConstantOverride("separation", 9);
        scroll.AddChild(column);

        AddSection(column, LocaleService.Instance.Text("settings"));
        AddSection(column, LocaleService.Instance.Text("quality"));
        foreach (string preset in new[] { "low", "medium", "high", "ultra" })
        {
            string selectedPreset = preset;
            var button = new Button
            {
                Text = LocaleService.Instance.Text(preset),
                CustomMinimumSize = new Vector2(0, 44)
            };
            button.Pressed += () =>
            {
                if (!MobilePerformanceProfile.ConfigurePreset(GameState.Instance, selectedPreset))
                    return;
                ApplyInGameSettings();
            };
            column.AddChild(button);
        }

        AddInGameSlider(column, english ? "Master volume" : "الصوت الرئيسي",
            0, 1, .05, GameState.Instance.MasterVolume,
            value => AudioManager.Instance.SetVolume("Master", (float)value));
        AddInGameSlider(column, english ? "Music" : "الموسيقى",
            0, 1, .05, GameState.Instance.MusicVolume,
            value => AudioManager.Instance.SetVolume("Music", (float)value));
        AddInGameSlider(column, english ? "Dialogue" : "الحوار",
            0, 1, .05, GameState.Instance.DialogueVolume,
            value => AudioManager.Instance.SetVolume("Dialogue", (float)value));
        AddInGameSlider(column, english ? "Sound effects" : "المؤثرات الصوتية",
            0, 1, .05, GameState.Instance.EffectsVolume,
            value => AudioManager.Instance.SetVolume("SFX", (float)value));
        AddInGameSlider(column, english ? "Ambience" : "أصوات البيئة",
            0, 1, .05, GameState.Instance.AmbienceVolume,
            value => AudioManager.Instance.SetVolume("Ambience", (float)value));

        AddSection(column, english ? "Mobile rendering" : "التصيير على الهاتف");
        AddInGameSlider(column, english ? "3D render scale" : "مقياس دقة العرض ثلاثي الأبعاد",
            .55, 1, .05, GameState.Instance.RenderScale,
            value =>
            {
                GameState.Instance.RenderScale = (float)value;
                ApplyInGameSettings();
            });
        AddInGameSlider(column, english ? "Shadow quality" : "جودة الظلال",
            0, 2, 1, GameState.Instance.ShadowQuality,
            value =>
            {
                GameState.Instance.ShadowQuality = (int)value;
                GameState.Instance.ShadowsEnabled = value > 0;
                ApplyInGameSettings();
            });
        AddInGameSlider(column, english ? "Shadow distance" : "مسافة الظلال",
            8, 100, 4, GameState.Instance.ShadowDistance,
            value =>
            {
                GameState.Instance.ShadowDistance = (float)value;
                ApplyInGameSettings();
            });
        AddInGameSlider(column, english ? "Anti-aliasing (0 off, 1-3 MSAA, 4 FXAA, 5 SMAA)" :
            "مضاد التعرج (0 إيقاف، 1-3 MSAA، 4 FXAA، 5 SMAA)",
            0, 5, 1, GameState.Instance.AntiAliasingMode,
            value =>
            {
                GameState.Instance.AntiAliasingMode = (int)value;
                ApplyInGameSettings();
            });
        AddInGameSlider(column, english ? "Texture mipmap bias" : "تحيز تفاصيل الخامات",
            -.5, 2, .25, GameState.Instance.TextureMipmapBias,
            value =>
            {
                GameState.Instance.TextureMipmapBias = (float)value;
                ApplyInGameSettings();
            });
        AddInGameSlider(column, english ? "Anisotropic filtering" : "ترشيح الخامات المائل",
            0, 4, 1, GameState.Instance.AnisotropicFilteringLevel,
            value =>
            {
                GameState.Instance.AnisotropicFilteringLevel = (int)value;
                ApplyInGameSettings();
            });
        AddInGameSlider(column, english ? "Target FPS" : "معدل الإطارات المستهدف",
            30, 120, 30, GameState.Instance.TargetFrameRate,
            value =>
            {
                GameState.Instance.TargetFrameRate = (int)value;
                ApplyInGameSettings();
            });

        AddSection(column, english ? "Controls & accessibility" : "التحكم وإمكانية الوصول");
        AddInGameSlider(column, english ? "HUD opacity" : "شفافية واجهة اللعب",
            .25, 1, .05, GameState.Instance.HudOpacity,
            value =>
            {
                GameState.Instance.HudOpacity = (float)value;
                ApplyHudOpacity();
                SaveService.Instance.RequestAutosave();
            });
        AddInGameSlider(column, english ? "Camera sensitivity" : "حساسية الكاميرا",
            .02, .3, .01, GameState.Instance.CameraSensitivity,
            value =>
            {
                GameState.Instance.CameraSensitivity = (float)value;
                SaveService.Instance.RequestAutosave();
            });
        AddInGameSlider(column, english ? "Touch control size" : "حجم أزرار اللمس",
            .7, 1.5, .05, GameState.Instance.ControlScale,
            value =>
            {
                GameState.Instance.ControlScale = (float)value;
                SaveService.Instance.RequestAutosave();
            });
        AddInGameToggle(column, english ? "Invert camera Y-axis" : "عكس محور الكاميرا العمودي",
            GameState.Instance.InvertCameraY,
            value =>
            {
                GameState.Instance.InvertCameraY = value;
                SaveService.Instance.RequestAutosave();
            });
        AddInGameToggle(column, english ? "Aim assist" : "مساعدة التصويب",
            GameState.Instance.AimAssistEnabled,
            value =>
            {
                GameState.Instance.AimAssistEnabled = value;
                SaveService.Instance.RequestAutosave();
            });
        AddInGameToggle(column, english ? "Left-handed layout" : "واجهة اليد اليسرى",
            GameState.Instance.LeftHandedLayout,
            value =>
            {
                GameState.Instance.LeftHandedLayout = value;
                SaveService.Instance.RequestAutosave();
            });
        AddInGameToggle(column, english ? "Haptic feedback" : "الاهتزاز",
            GameState.Instance.VibrationEnabled,
            value =>
            {
                GameState.Instance.VibrationEnabled = value;
                SaveService.Instance.RequestAutosave();
            });
        AddInGameToggle(column, english ? "Reduced camera shake" : "تقليل اهتزاز الكاميرا",
            GameState.Instance.ReducedCameraShake,
            value =>
            {
                GameState.Instance.ReducedCameraShake = value;
                SaveService.Instance.RequestAutosave();
            });

        var language = new Button
        {
            Text = english ? "Switch to Arabic" : "التبديل إلى الإنجليزية",
            CustomMinimumSize = new Vector2(0, 44)
        };
        language.Pressed += () =>
        {
            LocaleService.Instance.ToggleLanguage();
            ClosePauseSettings();
            OpenPauseSettings();
        };
        column.AddChild(language);

        var close = new Button
        {
            Text = LocaleService.Instance.Text("back"),
            CustomMinimumSize = new Vector2(0, 48)
        };
        close.Pressed += ClosePauseSettings;
        column.AddChild(close);
        LocaleService.Instance.ApplyDirection(_pauseSettingsPanel);
    }

    private void AddInGameSlider(
        VBoxContainer column, string labelText, double min, double max,
        double step, double initial, Action<double> changed)
    {
        var row = new VBoxContainer();
        row.AddChild(MakeLabel(labelText, 15));
        var slider = new HSlider
        {
            MinValue = min,
            MaxValue = max,
            Step = step,
            Value = Math.Clamp(initial, min, max),
            CustomMinimumSize = new Vector2(260, 28),
            SizeFlagsHorizontal = Control.SizeFlags.ExpandFill
        };
        slider.ValueChanged += value =>
        {
            changed(value);
            SaveService.Instance.RequestAutosave();
        };
        row.AddChild(slider);
        column.AddChild(row);
    }

    private void AddInGameToggle(
        VBoxContainer column, string labelText, bool initial, Action<bool> changed)
    {
        var toggle = new CheckButton { Text = labelText, ButtonPressed = initial };
        toggle.Toggled += value =>
        {
            changed(value);
            SaveService.Instance.RequestAutosave();
        };
        column.AddChild(toggle);
    }

    private static void ApplyInGameSettings()
    {
        GameState.Instance.NotifySettingsChanged();
        if (MobilePerformanceProfile.Instance is null ||
            !GodotObject.IsInstanceValid(MobilePerformanceProfile.Instance))
            Engine.MaxFps = GameState.Instance.TargetFrameRate;
        SaveService.Instance.RequestAutosave();
    }

    private void ClosePauseSettings()
    {
        if (_pauseSettingsPanel is not null &&
            GodotObject.IsInstanceValid(_pauseSettingsPanel))
            _pauseSettingsPanel.QueueFree();
        _pauseSettingsPanel = null;

        // The parent Pause menu remains open; never resume the world here.
        GetTree().Paused = true;
    }

    private void TogglePause()
    {
        AudioManager.Instance.PlayOneShot("ui_confirm", .65f);
        if (_pausePanel is not null && GodotObject.IsInstanceValid(_pausePanel))
        {
            ClosePauseSettings();
            _pausePanel.QueueFree();
            _pausePanel = null;
            GetTree().Paused = false;
            return;
        }

        GetTree().Paused = true;
        var panel = new PanelContainer
        {
            CustomMinimumSize = new Vector2(390, 350),
            ProcessMode = ProcessModeEnum.Always
        };
        panel.SetAnchorsPreset(Control.LayoutPreset.Center);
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

        var settings = new Button { Text = LocaleService.Instance.Text("settings") };
        settings.Pressed += OpenPauseSettings;
        column.AddChild(settings);

        var save = new Button { Text = LocaleService.Instance.Text("save") };
        save.Pressed += () =>
        {
            SaveService.Instance.SaveSlot(SaveService.Instance.ActiveSlot);
            TogglePause();
        };
        column.AddChild(save);

        var menu = new Button { Text = LocaleService.Instance.Text("quit") };
        menu.Pressed += () =>
        {
            SaveService.Instance.SaveSlot(SaveService.Instance.ActiveSlot);
            GetTree().Paused = false;
            GetTree().ChangeSceneToFile("res://scenes/main_menu.tscn");
        };
        column.AddChild(menu);
    }

    private void OnRegionChanged(string _) => RefreshBars();

    public override void _ExitTree()
    {
        ClosePauseSettings();
        if (_pausePanel is not null && GodotObject.IsInstanceValid(_pausePanel))
            _pausePanel.QueueFree();
        _pausePanel = null;
        if (GodotObject.IsInstanceValid(GameState.Instance))
            GameState.Instance.Disconnect(GameState.SignalName.StateChanged, Callable.From(RefreshBars));
        if (_combat is not null && GodotObject.IsInstanceValid(_combat))
            _combat.CriticalStrikeLanded -= OnCriticalStrikeLanded;
        BossCharacter.BossReady -= OnBossReady;
        BossCharacter.BossRemoved -= OnBossRemoved;
        if (QuestService.Instance is not null &&
            GodotObject.IsInstanceValid(QuestService.Instance))
            QuestService.Instance.CampaignEndingUnlocked -= OnCampaignEndingUnlocked;
        foreach (BossCharacter boss in _trackedBosses)
            if (GodotObject.IsInstanceValid(boss))
                boss.BossPhaseChanged -= OnBossPhaseChanged;
        _trackedBosses.Clear();
        _bossEncounterTween?.Kill();
        if (_bossEncounterOverlay is not null && GodotObject.IsInstanceValid(_bossEncounterOverlay))
            _bossEncounterOverlay.QueueFree();
        _campaignEndingTween?.Kill();
        if (_campaignEndingOverlay is not null && GodotObject.IsInstanceValid(_campaignEndingOverlay))
            _campaignEndingOverlay.QueueFree();
        _campaignEndingOverlay = null;
        _campaignEndingStage = null;
        if (WorldService.Instance is not null)
        {
            WorldService.Instance.RegionChanged -= OnRegionChanged;
            WorldService.Instance.MapOpenRequested -= OnMapOpenRequested;
        }
        if (GetTree().Paused) GetTree().Paused = false;
    }
}
