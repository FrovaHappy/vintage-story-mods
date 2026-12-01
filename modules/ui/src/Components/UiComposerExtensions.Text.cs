using Vintagestory.API.Client;

namespace SystemUI;

/// <summary>
/// Helpers fluidos para texto enriquecido.
/// </summary>
public static partial class UiComposerExtensions
{
    public static GuiComposer AddRichTextBlock(
        this GuiComposer composer,
        RichTextComponentBase[] components,
        ElementBounds bounds,
        string key)
    {
        return composer.AddRichtext(components, bounds, key);
    }

    public static void UpdateRichTextBlock(
        this GuiComposer? composer,
        string key,
        RichTextComponentBase[] components)
    {
        composer?.GetRichtext(key)?.SetNewText(components);
    }
}
