using Godot;
using EchoesOfTheRift.Core;
using EchoesOfTheRift.Systems;

namespace EchoesOfTheRift.UI;

/// <summary>
/// Localized epilogue presentation shown only after the saved final boss victory.
/// It stays over gameplay until the player chooses to return to free exploration.
/// </summary>
public partial class RiftConvergenceEnding : CanvasLayer
{
    private CampaignConsequenceOutcome? _configuredOutcome;

    public void Configure(CampaignConsequenceOutcome outcome)
    {
        if (IsInsideTree())
            throw new InvalidOperationException("The campaign ending must be configured before entering the scene tree.");
        _configuredOutcome = outcome;
    }

    public override void _Ready()
    {
        Layer = 90;
        ProcessMode = ProcessModeEnum.Always;

        bool english = !LocaleService.Instance.IsRtl;
        CampaignConsequenceOutcome outcome = _configuredOutcome ??
            CampaignConsequenceCatalog.Evaluate(QuestService.Instance.StoryChoices);
        var backdrop = new ColorRect
        {
            Name = "EpilogueBackdrop",
            Color = new Color(.006f, .009f, .026f, 0f),
            MouseFilter = Control.MouseFilterEnum.Stop
        };
        backdrop.SetAnchorsAndOffsetsPreset(Control.LayoutPreset.FullRect);
        AddChild(backdrop);

        var panel = new PanelContainer
        {
            Name = "EpiloguePanel",
            AnchorLeft = .09f,
            AnchorTop = .18f,
            AnchorRight = .91f,
            AnchorBottom = .82f,
            Modulate = new Color(1, 1, 1, 0)
        };
        panel.AddThemeStyleboxOverride("panel", BuildPanelStyle());
        AddChild(panel);

        var margin = new MarginContainer();
        margin.AddThemeConstantOverride("margin_left", 30);
        margin.AddThemeConstantOverride("margin_top", 28);
        margin.AddThemeConstantOverride("margin_right", 30);
        margin.AddThemeConstantOverride("margin_bottom", 26);
        panel.AddChild(margin);

        var column = new VBoxContainer { Alignment = BoxContainer.AlignmentMode.Center };
        column.AddThemeConstantOverride("separation", 20);
        margin.AddChild(column);

        var chapter = new Label
        {
            Text = CampaignConsequenceCatalog.GetRouteTitle(outcome.RouteId, english),
            HorizontalAlignment = HorizontalAlignment.Center,
            Modulate = new Color(.54f, .76f, 1f)
        };
        chapter.AddThemeFontSizeOverride("font_size", 19);
        column.AddChild(chapter);

        var title = new Label
        {
            Text = english
                ? outcome.RouteId switch
                {
                    "restoration" => "THE LIVING ACCORD",
                    "containment" => "THE SEALED LEGACY",
                    "balance" => "THE MEASURED DAWN",
                    _ => "THE LAST SILENCE"
                }
                : outcome.RouteId switch
                {
                    "restoration" => "عهد الحياة",
                    "containment" => "الإرث المختوم",
                    "balance" => "فجر الاتزان",
                    _ => "صمت الصدع الأخير"
                },
            HorizontalAlignment = HorizontalAlignment.Center,
            AutowrapMode = TextServer.AutowrapMode.WordSmart
        };
        title.AddThemeFontSizeOverride("font_size", 38);
        column.AddChild(title);

        var story = new Label
        {
            Text = CampaignConsequenceCatalog.GetEndingBody(outcome, english),
            HorizontalAlignment = HorizontalAlignment.Center,
            VerticalAlignment = VerticalAlignment.Center,
            AutowrapMode = TextServer.AutowrapMode.WordSmart
        };
        story.AddThemeFontSizeOverride("font_size", 21);
        column.AddChild(story);

        var legacyScroll = new ScrollContainer
        {
            Name = "RegionalLegacies",
            CustomMinimumSize = new Vector2(0, 168),
            SizeFlagsVertical = Control.SizeFlags.ExpandFill,
            HorizontalScrollMode = ScrollContainer.ScrollMode.Disabled
        };
        column.AddChild(legacyScroll);
        var legacyColumn = new VBoxContainer();
        legacyColumn.AddThemeConstantOverride("separation", 6);
        legacyScroll.AddChild(legacyColumn);

        var legacyTitle = new Label
        {
            Text = english ? "THE FIVE REGIONAL LEGACIES" : "إرث المناطق الخمس",
            HorizontalAlignment = HorizontalAlignment.Center,
            Modulate = new Color(.70f, .84f, 1f)
        };
        legacyTitle.AddThemeFontSizeOverride("font_size", 16);
        legacyColumn.AddChild(legacyTitle);

        foreach (string consequence in NarrativeChoiceCatalog.GetEndingConsequences(
            english, QuestService.Instance.StoryChoices))
        {
            var legacy = new Label
            {
                Text = "• " + consequence,
                AutowrapMode = TextServer.AutowrapMode.WordSmart,
                HorizontalAlignment = HorizontalAlignment.Center
            };
            legacy.AddThemeFontSizeOverride("font_size", 14);
            legacy.AddThemeColorOverride("font_color", new Color(.84f, .89f, .99f));
            legacyColumn.AddChild(legacy);
        }

        var subtitle = new Label
        {
            Text = CampaignConsequenceCatalog.GetDecisionSummary(outcome, english) +
                (english
                    ? "\\nThe world remains open for exploration."
                    : "\\nالعالم ما زال مفتوحاً لاستكشافه."),
            HorizontalAlignment = HorizontalAlignment.Center,
            Modulate = new Color(.76f, .82f, .96f),
            AutowrapMode = TextServer.AutowrapMode.WordSmart
        };
        subtitle.AddThemeFontSizeOverride("font_size", 18);
        column.AddChild(subtitle);

        var continueButton = new Button
        {
            Text = english ? "Continue Exploring" : "تابع استكشاف العالم",
            CustomMinimumSize = new Vector2(260, 58),
            SizeFlagsHorizontal = Control.SizeFlags.ShrinkCenter
        };
        continueButton.Pressed += () =>
        {
            AudioManager.Instance.SetMusicState("explore", 2.0f);
            QueueFree();
        };
        column.AddChild(continueButton);

        Tween reveal = CreateTween();
        reveal.TweenProperty(backdrop, "color:a", .93f, 1.6)
            .SetTrans(Tween.TransitionType.Cubic)
            .SetEase(Tween.EaseType.Out);
        reveal.Parallel().TweenProperty(panel, "modulate:a", 1f, 2.0)
            .SetDelay(.65);
    }

    private static StyleBoxFlat BuildPanelStyle()
    {
        var style = new StyleBoxFlat
        {
            BgColor = new Color(.018f, .026f, .075f, .96f),
            BorderColor = new Color(.34f, .54f, .92f, .88f),
            BorderWidthBottom = 2,
            BorderWidthLeft = 2,
            BorderWidthRight = 2,
            BorderWidthTop = 2,
            CornerRadiusBottomLeft = 22,
            CornerRadiusBottomRight = 22,
            CornerRadiusTopLeft = 22,
            CornerRadiusTopRight = 22
        };
        style.ShadowColor = new Color(.08f, .12f, .45f, .55f);
        style.ShadowSize = 22;
        style.ContentMarginLeft = 24;
        style.ContentMarginRight = 24;
        style.ContentMarginTop = 24;
        style.ContentMarginBottom = 24;
        return style;
    }
}
