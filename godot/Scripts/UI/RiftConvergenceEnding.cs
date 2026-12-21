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
    public override void _Ready()
    {
        Layer = 90;
        ProcessMode = ProcessModeEnum.Always;

        bool english = !LocaleService.Instance.IsRtl;
        var backdrop = new ColorRect
        {
            Name = "EpilogueBackdrop",
            Color = new Color(.006f, .009f, .026f, 0f),
            MouseFilter = Control.MouseFilterEnum.Stop
        };
        backdrop.SetAnchorsAndOffsetsPreset(Control.LayoutPreset.FullRect);
        AddChild(backdrop);

        CampaignEndingProfile endingProfile =
            NarrativeChoiceCatalog.ResolveCampaignEnding(QuestService.Instance.StoryChoices);
        Color endingAccent = endingProfile.Id switch
        {
            "restored_dawn" => new Color(.48f, .86f, .62f),
            "sheltered_dawn" => new Color(.90f, .62f, .30f),
            "fivefold_accord" => new Color(.54f, .76f, 1f),
            _ => new Color(.60f, .64f, .72f)
        };

        var panel = new PanelContainer
        {
            Name = "EpiloguePanel",
            AnchorLeft = .09f,
            AnchorTop = .18f,
            AnchorRight = .91f,
            AnchorBottom = .82f,
            Modulate = new Color(1, 1, 1, 0)
        };
        panel.AddThemeStyleboxOverride("panel", BuildPanelStyle(endingAccent));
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
            Text = english ? endingProfile.ChapterEn : endingProfile.ChapterAr,
            HorizontalAlignment = HorizontalAlignment.Center,
            Modulate = endingAccent
        };
        chapter.AddThemeFontSizeOverride("font_size", 19);
        column.AddChild(chapter);

        var title = new Label
        {
            Text = english ? endingProfile.TitleEn : endingProfile.TitleAr,
            HorizontalAlignment = HorizontalAlignment.Center,
            AutowrapMode = TextServer.AutowrapMode.WordSmart
        };
        title.AddThemeFontSizeOverride("font_size", 38);
        column.AddChild(title);

        var story = new Label
        {
            Text = english ? endingProfile.StoryEn : endingProfile.StoryAr,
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
            Text = english ? endingProfile.SubtitleEn : endingProfile.SubtitleAr,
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

    private static StyleBoxFlat BuildPanelStyle(Color endingAccent)
    {
        var style = new StyleBoxFlat
        {
            BgColor = new Color(.018f, .026f, .075f, .96f),
            BorderColor = new Color(endingAccent.R, endingAccent.G, endingAccent.B, .88f),
            BorderWidthBottom = 2,
            BorderWidthLeft = 2,
            BorderWidthRight = 2,
            BorderWidthTop = 2,
            CornerRadiusBottomLeft = 22,
            CornerRadiusBottomRight = 22,
            CornerRadiusTopLeft = 22,
            CornerRadiusTopRight = 22
        };
        style.ShadowColor = new Color(endingAccent.R * .25f, endingAccent.G * .25f, endingAccent.B * .25f, .55f);
        style.ShadowSize = 22;
        style.ContentMarginLeft = 24;
        style.ContentMarginRight = 24;
        style.ContentMarginTop = 24;
        style.ContentMarginBottom = 24;
        return style;
    }
}
