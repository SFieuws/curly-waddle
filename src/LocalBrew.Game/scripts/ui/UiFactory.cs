using Godot;

/// <summary>
/// Shared fonts and factory helpers for styled controls.
/// Everything is built in code so the look stays in text files.
/// </summary>
public static class UiFactory
{
    public static Font BodyFont { get; private set; }
    public static Font TitleFont { get; private set; }

    public static void LoadFonts()
    {
        BodyFont = GD.Load<FontFile>("res://assets/fonts/VarelaRound-Regular.ttf");
        TitleFont = GD.Load<FontFile>("res://assets/fonts/Fredoka-SemiBold.ttf");
    }

    /// <summary>Rounded box used for panels, buttons and custom drawing.</summary>
    public static StyleBoxFlat Box(Color bg, Color border, int radius = 12, int borderWidth = 0, int contentMargin = -1)
    {
        var box = new StyleBoxFlat
        {
            BgColor = bg,
            BorderColor = border,
            AntiAliasing = true,
            CornerRadiusTopLeft = radius,
            CornerRadiusTopRight = radius,
            CornerRadiusBottomLeft = radius,
            CornerRadiusBottomRight = radius,
            BorderWidthLeft = borderWidth,
            BorderWidthTop = borderWidth,
            BorderWidthRight = borderWidth,
            BorderWidthBottom = borderWidth
        };
        if (contentMargin >= 0)
        {
            box.ContentMarginLeft = contentMargin;
            box.ContentMarginTop = contentMargin;
            box.ContentMarginRight = contentMargin;
            box.ContentMarginBottom = contentMargin;
        }
        return box;
    }

    public static Label MakeLabel(string text, int size, Color color, bool title = false)
    {
        var label = new Label { Text = text };
        var font = title ? TitleFont : BodyFont;
        if (font != null)
            label.AddThemeFontOverride("font", font);
        label.AddThemeFontSizeOverride("font_size", size);
        label.AddThemeColorOverride("font_color", color);
        return label;
    }

    public static Button MakeButton(string text, Color normal, Color hover, Color pressed)
    {
        var button = new Button
        {
            Text = text,
            CustomMinimumSize = new Vector2(300, 70),
            MouseDefaultCursorShape = Control.CursorShape.PointingHand,
            FocusMode = Control.FocusModeEnum.None
        };
        if (TitleFont != null)
            button.AddThemeFontOverride("font", TitleFont);
        button.AddThemeFontSizeOverride("font_size", 28);
        button.AddThemeColorOverride("font_color", Palette.Cream);
        button.AddThemeColorOverride("font_hover_color", Palette.Cream);
        button.AddThemeColorOverride("font_pressed_color", Palette.Cream);
        button.AddThemeColorOverride("font_disabled_color", new Color(Palette.Cream, 0.55f));
        button.AddThemeStyleboxOverride("normal", Box(normal, normal.Darkened(0.3f), 20, 3, 14));
        button.AddThemeStyleboxOverride("hover", Box(hover, hover.Darkened(0.3f), 20, 3, 14));
        button.AddThemeStyleboxOverride("pressed", Box(pressed, pressed.Darkened(0.3f), 20, 3, 14));
        button.AddThemeStyleboxOverride("disabled", Box(Palette.Disabled, Palette.Disabled.Darkened(0.15f), 20, 3, 14));
        button.AddThemeStyleboxOverride("focus", new StyleBoxEmpty());
        button.MouseEntered += () => ScaleTo(button, 1.05f);
        button.MouseExited += () => ScaleTo(button, 1f);
        return button;
    }

    private static void ScaleTo(Control control, float target)
    {
        if (control is BaseButton { Disabled: true })
            return;
        control.PivotOffset = control.Size / 2f;
        var tween = control.CreateTween();
        tween.TweenProperty(control, "scale", new Vector2(target, target), 0.12f)
            .SetTrans(Tween.TransitionType.Sine)
            .SetEase(Tween.EaseType.Out);
    }
}
