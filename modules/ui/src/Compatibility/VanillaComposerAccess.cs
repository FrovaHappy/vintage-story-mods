using System.Reflection;
using HarmonyLib;
using Vintagestory.API.Client;

namespace SystemUI;

/// <summary>Fallback for vanilla controls with generated or version-dependent keys.</summary>
internal static class VanillaComposerAccess
{
    private static readonly FieldInfo? InteractiveElements =
        AccessTools.Field(typeof(GuiComposer), "interactiveElements");

    internal static T? FindInteractive<T>(this GuiComposer composer, string? key = null) where T : GuiElement
    {
        if (key != null && composer.GetElement(key) is T named) return named;
        if (InteractiveElements?.GetValue(composer) is Dictionary<string, GuiElement> elements)
        {
            foreach (GuiElement element in elements.Values)
            {
                if (element is T match) return match;
            }
        }
        return null;
    }
}

/// <summary>Optional vanilla drag/follow state. Ignore a missing or changed flag.</summary>
internal sealed class VanillaControlFlag<T>(string name) where T : GuiElement
{
    private readonly FieldInfo? _field = AccessTools.Field(typeof(T), name);

    internal void Clear(T? element)
    {
        if (element != null && _field is { IsStatic: false, IsInitOnly: false } && _field.FieldType == typeof(bool))
        {
            _field.SetValue(element, false);
        }
    }
}
