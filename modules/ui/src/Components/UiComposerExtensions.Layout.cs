using Vintagestory.API.Client;
using Vintagestory.API.Common;

namespace SystemUI;

/// <summary>
/// Helpers fluidos de layout: pestanas, tarjetas, etiquetas, tendencias y botones de accion.
/// </summary>
public static partial class UiComposerExtensions
{
    public static GuiComposer AddTabStrip(
        this GuiComposer composer,
        ElementBounds bounds,
        GuiTab[] tabs,
        Action<int> onTabClicked,
        SystemUITheme theme,
        string key = "tabStrip")
    {
        return composer.AddHorizontalTabs(
            tabs,
            bounds,
            onTabClicked,
            theme.TabFont(false),
            theme.TabFont(true),
            key);
    }

    public static GuiComposer AddPanelCard(
        this GuiComposer composer,
        double x,
        double y,
        double width,
        double height,
        SystemUITheme theme)
    {
        return composer.AddInset(
            ElementBounds.Fixed(x, y, width, height),
            theme.CardDepth,
            theme.CardBrightness);
    }

    public static GuiComposer AddSectionLabel(
        this GuiComposer composer,
        string text,
        ElementBounds bounds,
        SystemUITheme theme,
        string? key = null)
    {
        return composer.AddStaticText(text, theme.TitleFont(), bounds, key);
    }

    public static GuiComposer AddTrendBadge(
        this GuiComposer composer,
        double deltaPct,
        ElementBounds bounds,
        SystemUITheme theme,
        string? key = null)
    {
        string label = SystemUITheme.TrendLabel(deltaPct, rich: false, spaced: true, includeNeutralPct: true);
        return composer.AddStaticText(label, theme.TrendFont(deltaPct), bounds, key);
    }

    public static GuiComposer AddActionButton(
        this GuiComposer composer,
        string text,
        ActionConsumable onClick,
        ElementBounds bounds,
        string? key = null)
    {
        return composer.AddSmallButton(text, onClick, bounds, EnumButtonStyle.Normal, key);
    }
}
