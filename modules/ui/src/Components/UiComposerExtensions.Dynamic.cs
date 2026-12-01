using Vintagestory.API.Client;

namespace SystemUI;

/// <summary>
/// Helpers fluidos para paneles y divisores dinamicos.
/// </summary>
public static partial class UiComposerExtensions
{
    public static GuiComposer AddDynamicPanelCard(
        this GuiComposer composer,
        double x,
        double y,
        double width,
        double height,
        SystemUITheme theme,
        string? key = null)
    {
        if (!composer.Composed)
        {
            var panel = new UiDynamicPanelElement(
                composer.Api,
                ElementBounds.Fixed(x, y, width, height),
                theme.CardDepth,
                theme.CardBrightness);
            composer.AddInteractiveElement(panel, key);
        }
        return composer;
    }

    public static GuiComposer AddDynamicDivider(
        this GuiComposer composer,
        double x,
        double y,
        double width,
        SystemUITheme theme,
        string? key = null)
    {
        if (!composer.Composed)
        {
            double[] lineColor = [theme.AccentColor[0], theme.AccentColor[1], theme.AccentColor[2], 0.32];
            var divider = new UiDynamicDividerElement(
                composer.Api,
                ElementBounds.Fixed(x, y, width, 2),
                lineColor);
            composer.AddInteractiveElement(divider, key);
        }
        return composer;
    }
}
