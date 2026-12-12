using Godot;
using EchoesOfTheRift.Core;

namespace EchoesOfTheRift.UI;

public partial class OpeningCinematic : Control
{
    private static readonly string[] ArabicCaptions =
    [
        "منذ زمن بعيد، حفظت خمسة ينابيع توازن أثيريا.",
        "ثم انشق العالم... وخرجت قوى الصدع من أعماق الظلام.",
        "استيقظ البطل وعلى جسده علامة لا يعرف سرّها."
    ];
    private static readonly string[] EnglishCaptions =
    [
        "Five ancient sources once protected the balance of Aetheria.",
        "Then the world was torn open... and the Rift awakened.",
        "The hero awakens bearing a mark whose truth is still unknown."
    ];
    private Label _caption = null!;
    private double _elapsed;
    private const double Duration = 11.5;
    private int _captionIndex;
    private bool _finished;

    public override void _Ready()
    {
        SetAnchorsAndOffsetsPreset(LayoutPreset.FullRect);
        var background = new ColorRect { Color = new Color(.012f,.018f,.06f) };
        background.SetAnchorsAndOffsetsPreset(LayoutPreset.FullRect);
        AddChild(background);
        var glow = new ColorRect
        {
            AnchorLeft = .2f, AnchorRight = .8f,
            AnchorTop = .22f, AnchorBottom = .72f,
            Color = new Color(.015f,.12f,.32f,.6f),
            MouseFilter = MouseFilterEnum.Ignore
        };
        AddChild(glow);
        var title = new Label
        {
            Text = "ECHOES OF THE RIFT",
            HorizontalAlignment = HorizontalAlignment.Center,
            AnchorLeft = .15f, AnchorRight = .85f,
            AnchorTop = .18f, AnchorBottom = .30f
        };
        title.AddThemeFontSizeOverride("font_size", 42);
        title.AddThemeColorOverride("font_color", new Color(.72f,.9f,1));
        AddChild(title);
        _caption = new Label
        {
            AnchorLeft = .12f, AnchorRight = .88f,
            AnchorTop = .64f, AnchorBottom = .78f,
            HorizontalAlignment = HorizontalAlignment.Center,
            VerticalAlignment = VerticalAlignment.Center,
            AutowrapMode = TextServer.AutowrapMode.WordSmart
        };
        _caption.AddThemeFontSizeOverride("font_size", 25);
        _caption.AddThemeColorOverride("font_color", new Color(.94f,.97f,1));
        AddChild(_caption);
        var skip = new Button
        {
            Text = "تخطي المقدمة  ›",
            AnchorLeft = .72f, AnchorRight = .94f,
            AnchorTop = .88f, AnchorBottom = .96f
        };
        skip.Pressed += Finish;
        AddChild(skip);
        ShowCaption();
    }

    public override void _Process(double delta)
    {
        if (_finished) return;
        _elapsed += delta;
        int index = Math.Min(2, (int)(_elapsed / (Duration / 3)));
        if (index != _captionIndex)
        {
            _captionIndex = index;
            ShowCaption();
        }
        if (_elapsed >= Duration) Finish();
    }

    private void ShowCaption()
    {
        string[] captions = LocaleService.Instance.IsRtl ? ArabicCaptions : EnglishCaptions;
        _caption.Text = captions[_captionIndex];
    }

    private void Finish()
    {
        if (_finished) return;
        _finished = true;
        GetTree().ChangeSceneToFile("res://scenes/gameplay.tscn");
    }
}
