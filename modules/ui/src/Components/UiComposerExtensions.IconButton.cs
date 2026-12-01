using Vintagestory.API.Client;
using Vintagestory.API.Common;
using Vintagestory.API.MathTools;

namespace SystemUI;

/// <summary>
/// Helpers fluidos para botones con icono.
/// </summary>
public static partial class UiComposerExtensions
{
    public static GuiComposer AddIconActionButton(
        this GuiComposer composer,
        string text,
        AssetLocation? iconAsset,
        ActionConsumable onClick,
        ElementBounds bounds,
        SystemUITheme theme,
        string? key = null,
        int iconSize = 16,
        bool enabled = true,
        double leftPadding = 12.0)
    {
        if (!composer.Composed)
        {
            int iconColor = ColorUtil.FromRGBADoubles(theme.NeutralColor);
            var button = new UiIconTextButton(
                composer.Api,
                text,
                iconAsset,
                CairoFont.SmallButtonText(),
                CairoFont.ButtonPressedText(),
                onClick,
                bounds,
                EnumButtonStyle.Normal,
                iconSize,
                iconColor,
                leftPadding);
            button.Enabled = enabled;
            composer.AddInteractiveElement(button, key);
        }
        return composer;
    }
}
