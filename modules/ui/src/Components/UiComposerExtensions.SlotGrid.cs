using Vintagestory.API.Client;
using Vintagestory.API.Common;

namespace SystemUI;

/// <summary>
/// Helpers fluidos para secciones con grilla de slots.
/// </summary>
public static partial class UiComposerExtensions
{
    public static GuiComposer AddSlotGridSection(
        this GuiComposer composer,
        string title,
        IInventory inventory,
        Action<object> sendPacket,
        int columns,
        int rows,
        double x,
        double y,
        SystemUITheme theme,
        string gridKey,
        out ElementBounds gridBounds,
        double titleWidth = 0,
        Func<ICoreClientAPI, IInventory, Action<object>, int, ElementBounds, GuiElement>? customGridFactory = null,
        bool dynamicLabel = false)
    {
        double labelWidth = titleWidth > 0 ? titleWidth : Math.Max(columns * 51, 260);
        ElementBounds labelBounds = ElementBounds.Fixed(x, y, labelWidth, 22);
        if (dynamicLabel)
        {
            composer.AddRichtext(
                new UiRichTextBuilder(composer.Api, theme).Text(title, theme.TitleFont()).Build(),
                labelBounds,
                $"{gridKey}_title");
        }
        else
        {
            composer.AddStaticText(title, theme.TitleFont(), labelBounds, $"{gridKey}_title");
        }

        gridBounds = ElementStdBounds.SlotGrid(EnumDialogArea.None, x, y + 24, columns, rows);
        if (customGridFactory == null)
        {
            return composer.AddItemSlotGrid(inventory, sendPacket, columns, gridBounds, gridKey);
        }

        if (!composer.Composed)
        {
            GuiElement grid = customGridFactory(composer.Api, inventory, sendPacket, columns, gridBounds);
            composer.AddInteractiveElement(grid, gridKey);
            GuiElementItemSlotGridBase.UpdateLastSlotGridFlag(composer);
        }
        return composer;
    }
}
