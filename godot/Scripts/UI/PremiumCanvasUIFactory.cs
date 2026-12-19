using Godot;
using EchoesOfTheRift.Core;

namespace EchoesOfTheRift.UI;

/// <summary>
/// Godot C# equivalent of Unity PremiumCanvasUIFactory.
/// Creates reusable safe-area-aware runtime UI primitives with one consistent
/// visual language, localized text, theme states and deterministic callbacks.
/// Godot's Control tree and InputMap replace Unity uGUI/EventSystem/InputSystemUIInputModule.
/// </summary>
public static class PremiumCanvasUIFactory
{
    private static readonly Color PanelBase = new(.025f, .055f, .095f, .94f);
    private static readonly Color BorderBase = new(.20f, .62f, .82f, .72f);
    private static readonly Color TextBase = new(.94f, .97f, 1f, 1f);

    public static CanvasLayer CreateCanvas(
        Node owner,
        string name,
        int sortingOrder,
        out Control root,
        out Control safeArea)
    {
        ArgumentNullException.ThrowIfNull(owner);
        var layer = new CanvasLayer { Name = name, Layer = sortingOrder };
        owner.AddChild(layer);

        root = new Control
        {
            Name = name + "Root",
            MouseFilter = Control.MouseFilterEnum.Ignore
        };
        root.SetAnchorsAndOffsetsPreset(Control.LayoutPreset.FullRect);
        layer.AddChild(root);

        safeArea = new Control
        {
            Name = "SafeArea",
            MouseFilter = Control.MouseFilterEnum.Ignore
        };
        root.AddChild(safeArea);
        safeArea.SetAnchorsAndOffsetsPreset(Control.LayoutPreset.FullRect);
        ApplySafeArea(safeArea);

        var safeAreaLayout = new SafeAreaLayoutController
        {
            Name = "SafeAreaLayoutController"
        };
        safeAreaLayout.Configure(safeArea);
        root.AddChild(safeAreaLayout);
        return layer;
    }

    /// <summary>
    /// Converts the OS safe rectangle, expressed in physical display pixels, into
    /// the target viewport's coordinate space. Safe-area and screen-size values
    /// must use the same physical-screen coordinate system; window dimensions are
    /// not interchangeable with the physical display on scaled/mobile windows.
    /// </summary>
    public static Rect2 CalculateSafeAreaRect(
        Rect2I safePixels,
        Vector2I physicalScreenPixels,
        Vector2 viewportSize)
    {
        if (physicalScreenPixels.X <= 0 || physicalScreenPixels.Y <= 0 ||
            viewportSize.X <= 0 || viewportSize.Y <= 0 ||
            safePixels.Size.X <= 0 || safePixels.Size.Y <= 0)
            return new Rect2(Vector2.Zero, viewportSize);

        int left = Math.Clamp(safePixels.Position.X, 0, physicalScreenPixels.X);
        int top = Math.Clamp(safePixels.Position.Y, 0, physicalScreenPixels.Y);
        int right = Math.Clamp(
            safePixels.Position.X + safePixels.Size.X, left, physicalScreenPixels.X);
        int bottom = Math.Clamp(
            safePixels.Position.Y + safePixels.Size.Y, top, physicalScreenPixels.Y);
        if (right <= left || bottom <= top)
            return new Rect2(Vector2.Zero, viewportSize);

        Vector2 pixelToViewport = viewportSize /
            new Vector2(physicalScreenPixels.X, physicalScreenPixels.Y);
        Vector2 position = new(left * pixelToViewport.X, top * pixelToViewport.Y);
        Vector2 size = new((right - left) * pixelToViewport.X,
            (bottom - top) * pixelToViewport.Y);
        return new Rect2(position, size);
    }

    public static void ApplySafeArea(Control target)
    {
        ArgumentNullException.ThrowIfNull(target);
        Vector2 viewportSize = target.GetViewportRect().Size;
        Rect2 safeRect = CalculateSafeAreaRect(
            DisplayServer.GetDisplaySafeArea(),
            DisplayServer.ScreenGetSize(),
            viewportSize);

        if (viewportSize.X <= 0 || viewportSize.Y <= 0 ||
            safeRect.Size.X <= 0 || safeRect.Size.Y <= 0)
        {
            target.SetAnchorsAndOffsetsPreset(Control.LayoutPreset.FullRect);
            return;
        }

        target.AnchorLeft = Mathf.Clamp(safeRect.Position.X / viewportSize.X, 0f, 1f);
        target.AnchorTop = Mathf.Clamp(safeRect.Position.Y / viewportSize.Y, 0f, 1f);
        target.AnchorRight = Mathf.Clamp(
            (safeRect.Position.X + safeRect.Size.X) / viewportSize.X, 0f, 1f);
        target.AnchorBottom = Mathf.Clamp(
            (safeRect.Position.Y + safeRect.Size.Y) / viewportSize.Y, 0f, 1f);
        target.OffsetLeft = 0;
        target.OffsetTop = 0;
        target.OffsetRight = 0;
        target.OffsetBottom = 0;
    }

    public static Control CreateRect(
        Control parent,
        string name,
        Vector2 anchorMin,
        Vector2 anchorMax,
        Vector2 offsetMin,
        Vector2 offsetMax,
        Vector2? pivot = null)
    {
        ArgumentNullException.ThrowIfNull(parent);
        var control = new Control { Name = name, MouseFilter = Control.MouseFilterEnum.Ignore };
        parent.AddChild(control);
        control.AnchorLeft = anchorMin.X;
        control.AnchorTop = anchorMin.Y;
        control.AnchorRight = anchorMax.X;
        control.AnchorBottom = anchorMax.Y;
        control.OffsetLeft = offsetMin.X;
        control.OffsetTop = offsetMin.Y;
        control.OffsetRight = offsetMax.X;
        control.OffsetBottom = offsetMax.Y;
        if (pivot.HasValue)
            control.PivotOffset = pivot.Value;
        return control;
    }

    public static PanelContainer CreatePanel(
        Control parent,
        string name,
        Vector2 minimumSize,
        Color? background = null,
        bool outlined = true,
        float cornerRadius = 14f)
    {
        ArgumentNullException.ThrowIfNull(parent);
        var panel = new PanelContainer
        {
            Name = name,
            CustomMinimumSize = minimumSize
        };
        var style = new StyleBoxFlat
        {
            BgColor = background ?? PanelBase,
            BorderColor = outlined ? BorderBase : Colors.Transparent,
            CornerRadiusTopLeft = (int)cornerRadius,
            CornerRadiusTopRight = (int)cornerRadius,
            CornerRadiusBottomLeft = (int)cornerRadius,
            CornerRadiusBottomRight = (int)cornerRadius,
            ContentMarginLeft = 20,
            ContentMarginTop = 16,
            ContentMarginRight = 20,
            ContentMarginBottom = 16
        };
        if (outlined)
            style.SetBorderWidthAll(1);
        panel.AddThemeStyleboxOverride("panel", style);
        parent.AddChild(panel);
        return panel;
    }

    public static Label CreateText(
        Control parent,
        string name,
        string arabic,
        string english,
        float fontSize,
        Color? color = null,
        HorizontalAlignment alignment = HorizontalAlignment.Center,
        bool bold = false)
    {
        ArgumentNullException.ThrowIfNull(parent);
        var label = new Label
        {
            Name = name,
            Text = Localized(arabic, english),
            HorizontalAlignment = alignment,
            VerticalAlignment = VerticalAlignment.Center,
            AutowrapMode = TextServer.AutowrapMode.WordSmart,
            ClipText = false,
            MouseFilter = Control.MouseFilterEnum.Ignore
        };
        label.AddThemeFontSizeOverride("font_size", Mathf.RoundToInt(fontSize));
        label.AddThemeColorOverride("font_color", color ?? TextBase);
        if (bold)
            label.AddThemeColorOverride("font_shadow_color", new Color(0, .02f, .05f, .8f));
        parent.AddChild(label);
        LocaleService.Instance?.ApplyDirection(label);
        return label;
    }

    public static Button CreateButton(
        Control parent,
        string name,
        string arabic,
        string english,
        Vector2 minimumSize,
        Action? onClick,
        bool primary = false)
    {
        ArgumentNullException.ThrowIfNull(parent);
        Color normalColor = primary
            ? new Color(.30f, .19f, .49f, .98f)
            : new Color(.07f, .15f, .24f, .97f);
        Color outlineColor = primary
            ? new Color(.78f, .63f, 1f, .78f)
            : BorderBase;

        var button = new Button
        {
            Name = name,
            Text = Localized(arabic, english),
            CustomMinimumSize = minimumSize,
            FocusMode = Control.FocusModeEnum.All,
            MouseDefaultCursorShape = Control.CursorShape.PointingHand
        };
        button.AddThemeFontSizeOverride("font_size", primary ? 24 : 21);
        button.AddThemeColorOverride("font_color", TextBase);
        button.AddThemeColorOverride("font_hover_color", Colors.White);
        button.AddThemeColorOverride("font_pressed_color", new Color(.82f, .87f, .98f));
        button.AddThemeColorOverride("font_disabled_color", new Color(.55f, .60f, .67f, .55f));
        button.AddThemeStyleboxOverride("normal", ButtonStyle(normalColor, outlineColor, 1));
        button.AddThemeStyleboxOverride("hover", ButtonStyle(normalColor.Lightened(.16f), outlineColor.Lightened(.15f), 1));
        button.AddThemeStyleboxOverride("pressed", ButtonStyle(normalColor.Darkened(.16f), outlineColor, 1));
        button.AddThemeStyleboxOverride("disabled", ButtonStyle(new Color(.12f, .14f, .18f, .78f), Colors.Transparent, 0));
        button.AddThemeStyleboxOverride("focus", ButtonStyle(normalColor, Colors.White, 2));
        if (onClick is not null)
            button.Pressed += onClick;
        parent.AddChild(button);
        LocaleService.Instance?.ApplyDirection(button);
        return button;
    }

    public static HSlider CreateSlider(
        Control parent,
        string name,
        double minimum,
        double maximum,
        double step,
        double initialValue,
        Action<double>? changed,
        Vector2? minimumSize = null)
    {
        ArgumentNullException.ThrowIfNull(parent);
        if (maximum < minimum)
            throw new ArgumentOutOfRangeException(nameof(maximum), "Slider maximum must be >= minimum.");

        var slider = new HSlider
        {
            Name = name,
            MinValue = minimum,
            MaxValue = maximum,
            Step = Math.Max(0, step),
            Value = Math.Clamp(initialValue, minimum, maximum),
            CustomMinimumSize = minimumSize ?? new Vector2(280, 28),
            SizeFlagsHorizontal = Control.SizeFlags.ExpandFill,
            FocusMode = Control.FocusModeEnum.All
        };
        slider.AddThemeStyleboxOverride("slider", new StyleBoxLine
        {
            Color = new Color(.12f, .20f, .30f),
            Thickness = 6
        });
        slider.AddThemeStyleboxOverride("grabber_area", new StyleBoxLine
        {
            Color = new Color(.62f, .44f, .92f),
            Thickness = 6
        });
        if (changed is not null)
            slider.ValueChanged += value => changed(value);
        parent.AddChild(slider);
        LocaleService.Instance?.ApplyDirection(slider);
        return slider;
    }

    public static ProgressBar CreateBar(
        Control parent,
        string name,
        Color fillColor,
        Vector2 minimumSize,
        bool showPercentage = false)
    {
        ArgumentNullException.ThrowIfNull(parent);
        var bar = new ProgressBar
        {
            Name = name,
            MinValue = 0,
            MaxValue = 1,
            Value = 1,
            ShowPercentage = showPercentage,
            CustomMinimumSize = minimumSize,
            MouseFilter = Control.MouseFilterEnum.Ignore
        };
        var fill = new StyleBoxFlat { BgColor = fillColor };
        fill.SetCornerRadiusAll(5);
        var background = new StyleBoxFlat { BgColor = new Color(.02f, .04f, .08f, .82f) };
        background.SetCornerRadiusAll(5);
        bar.AddThemeStyleboxOverride("fill", fill);
        bar.AddThemeStyleboxOverride("background", background);
        parent.AddChild(bar);
        return bar;
    }

    public static void SetBar(Godot.Range bar, float normalizedValue)
    {
        ArgumentNullException.ThrowIfNull(bar);
        bar.MinValue = 0;
        bar.MaxValue = 1;
        bar.Value = float.IsFinite(normalizedValue) ? Mathf.Clamp(normalizedValue, 0f, 1f) : 0;
    }

    public static string Localized(string arabic, string english)
    {
        if (LocaleService.Instance is null)
            return arabic;
        return LocaleService.Instance.CurrentLocale == "en" ? english : arabic;
    }

    private static StyleBoxFlat ButtonStyle(Color background, Color border, int borderWidth)
    {
        var style = new StyleBoxFlat
        {
            BgColor = background,
            BorderColor = border,
            CornerRadiusTopLeft = 10,
            CornerRadiusTopRight = 10,
            CornerRadiusBottomLeft = 10,
            CornerRadiusBottomRight = 10,
            ContentMarginLeft = 12,
            ContentMarginTop = 8,
            ContentMarginRight = 12,
            ContentMarginBottom = 8
        };
        if (borderWidth > 0)
            style.SetBorderWidthAll(borderWidth);
        return style;
    }
}
