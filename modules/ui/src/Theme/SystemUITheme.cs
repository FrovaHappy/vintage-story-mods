using System.Globalization;
using Vintagestory.API.Client;
using Vintagestory.API.MathTools;

namespace SystemUI;

public readonly record struct UiTint(double R, double G, double B, double A)
{
    public void Apply(Cairo.Context context) => context.SetSourceRGBA(R, G, B, A);
}

/// <summary>
/// Paleta, tipografias y metricas estandar compartidas por las ventanas construidas sobre System UI.
/// </summary>
public sealed class SystemUITheme
{
    public double DialogPadding => GuiStyle.ElementToDialogPadding;
    public double SectionGap { get; init; } = 10;
    public double RowHeight { get; init; } = 28;
    public double TabHeight { get; init; } = 28;
    public float PanelAlpha { get; init; } = 0.94f;
    public int CardDepth { get; init; } = 2;
    public float CardBrightness { get; init; } = 0.85f;
    public float CaptionSize { get; init; } = 11;
    public float SmallButtonSize { get; init; } = 12;
    public float CompactTextSize { get; init; } = 13;
    public float OverlayTextSize { get; init; } = 14;
    public int HoverTextWidth { get; init; } = 220;
    public double IconBackdropPadding { get; init; } = 2;
    public double TooltipPaddingX { get; init; } = 8;
    public double TooltipPaddingY { get; init; } = 5;
    public double TooltipLineGap { get; init; } = 3;

    public double[] PositiveColor { get; init; } = [0.45, 0.88, 0.45, 1.0];
    public double[] NegativeColor { get; init; } = [0.94, 0.42, 0.36, 1.0];
    public double[] WarningColor { get; init; } = [0.96, 0.78, 0.32, 1.0];
    public double[] HighlightColor { get; init; } = [0.98, 0.87, 0.48, 1.0];
    public double[] AccentColor { get; init; } = [0.85, 0.64, 0.36, 1.0];
    public double[] NeutralColor { get; init; } = [0.90, 0.90, 0.88, 1.0];
    public double[] MutedColor { get; init; } = [0.70, 0.70, 0.68, 1.0];
    public double[] LightColor { get; init; } = [0.96, 0.95, 0.92, 1.0];
    public double[] DirtyColor { get; init; } = [0.95, 0.55, 0.25, 1.0];
    public double[] MissingColor { get; init; } = [1.0, 0.45, 0.45, 1.0];
    public double[] OverlayGain { get; init; } = [0.35, 0.95, 0.45, 1];
    public double[] OverlayLoss { get; init; } = [0.98, 0.45, 0.30, 1];
    public double[] OverlayText { get; init; } = [1, 1, 1, 1];
    public UiTint HudShadow { get; init; } = new(0, 0, 0, 0.90);
    public UiTint HudSoftShadow { get; init; } = new(0, 0, 0, 0.55);
    public string BadgeFontFamily { get; init; } = "Sans";
    public UiTint SliderTrack { get; init; } = new(0.09, 0.07, 0.05, 0.95);
    public double SliderThumbBrightness { get; init; } = 1.15;
    public float DisabledOpacity { get; init; } = 0.45f;
    public int IconHover { get; init; } = ColorUtil.ColorFromRgba(255, 255, 255, 255);
    public int IconShadow { get; init; } = ColorUtil.ColorFromRgba(0, 0, 0, 140);
    public int IconNormal { get; init; } = ColorUtil.ColorFromRgba(235, 225, 200, 235);
    public int IconToggle { get; init; } = ColorUtil.ColorFromRgba(210, 200, 180, 210);
    public UiTint HoverFill { get; init; } = new(1, 1, 1, 0.14);
    public UiTint HoverStroke { get; init; } = new(1, 1, 1, 0.30);
    public UiTint ActiveFill { get; init; } = new(1, 1, 1, 0.20);
    public UiTint ActiveStroke { get; init; } = new(1, 1, 1, 0.45);
    public UiTint TooltipFill { get; init; } = new(0.08, 0.07, 0.06, 0.94);
    public UiTint TooltipStroke { get; init; } = new(0.75, 0.64, 0.45, 0.85);
    public UiTint TooltipText { get; init; } = new(0.96, 0.94, 0.88, 1);

    public CairoFont TitleFont() => CairoFont.WhiteSmallishText().WithWeight(Cairo.FontWeight.Bold);
    public CairoFont BodyFont() => CairoFont.WhiteSmallText();
    public CairoFont DetailFont() => CairoFont.WhiteDetailText();
    public CairoFont ButtonFont(bool small = false) => small ? CairoFont.SmallButtonText() : CairoFont.ButtonText();
    public CairoFont PressedFont() => CairoFont.ButtonPressedText();
    public CairoFont CaptionFont() => MutedFont().WithFontSize(CaptionSize);
    public CairoFont CompactFont(double[]? color = null, bool bold = false) =>
        (color == null ? (bold ? HudFont() : BodyFont()) : Font(color, bold: bold)).WithFontSize(CompactTextSize);
    public CairoFont OverlayFont(double[] color) => Font(color).WithFontSize(OverlayTextSize);
    public CairoFont HudFont(double? size = null)
    {
        CairoFont font = BodyFont().WithWeight(Cairo.FontWeight.Bold);
        return size.HasValue ? font.WithFontSize((float)size.Value) : font;
    }

    public CairoFont Font(double[] color, bool detail = false, bool bold = false)
    {
        CairoFont font = (detail ? CairoFont.WhiteDetailText() : CairoFont.WhiteSmallText()).WithColor(color);
        return bold ? font.WithWeight(Cairo.FontWeight.Bold) : font;
    }

    public CairoFont PositiveFont(bool detail = false, bool bold = false) => Font(PositiveColor, detail, bold);
    public CairoFont NegativeFont(bool detail = false, bool bold = false) => Font(NegativeColor, detail, bold);
    public CairoFont WarningFont(bool detail = false, bool bold = false) => Font(WarningColor, detail, bold);
    public CairoFont HighlightFont(bool detail = false, bool bold = true) => Font(HighlightColor, detail, bold);
    public CairoFont MutedFont(bool detail = true) => Font(MutedColor, detail, false);

    public CairoFont TrendFont(double deltaPct, bool detail = true)
    {
        double[] color = deltaPct > 0.5
            ? PositiveColor
            : deltaPct < -0.5
                ? NegativeColor
                : NeutralColor;

        return Font(color, detail, true);
    }

    public CairoFont TabFont(bool selected)
    {
        return selected
            ? CairoFont.WhiteSmallText().WithWeight(Cairo.FontWeight.Bold)
            : CairoFont.WhiteSmallText().WithColor(MutedColor);
    }

    public static string FormatTrend(double deltaPct, bool spaced = false, bool includeNeutralPct = true)
        => FormatTrendCore(deltaPct, spaced, includeNeutralPct, "▲", "▼");

    internal static string TrendLabel(double deltaPct, bool rich, bool spaced, bool includeNeutralPct)
        => FormatTrendCore(deltaPct, spaced, includeNeutralPct, rich ? "<<icon:up>>" : "", rich ? "<<icon:down>>" : "");

    private static string FormatTrendCore(double deltaPct, bool spaced, bool includeNeutralPct, string up, string down)
    {
        string sep = spaced ? " " : string.Empty;
        string gap = up.Length > 0 ? sep : "";
        if (deltaPct > 0.5)
        {
            return $"{up}{gap}+{deltaPct.ToString("0.#", CultureInfo.InvariantCulture)}%";
        }
        if (deltaPct < -0.5)
        {
            return $"{down}{gap}{deltaPct.ToString("0.#", CultureInfo.InvariantCulture)}%";
        }
        return includeNeutralPct
            ? $"={sep}{deltaPct.ToString("0.#", CultureInfo.InvariantCulture)}%"
            : "=";
    }
}
