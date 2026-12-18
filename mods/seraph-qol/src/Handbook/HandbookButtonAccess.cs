using System.Reflection;
using HarmonyLib;
using Vintagestory.API.Client;

namespace SeraphQoL.Handbook;

internal static class HandbookButtonAccess
{
    private static readonly FieldInfo? Normal = AccessTools.Field(typeof(GuiElementTextButton), "normalText");
    private static readonly FieldInfo? Pressed = AccessTools.Field(typeof(GuiElementTextButton), "pressedText");

    internal static void AlignSymbols(GuiElementTextButton button, double x, double y)
    {
        if (Normal?.GetValue(button) is not GuiElementStaticText normal
            || Pressed?.GetValue(button) is not GuiElementStaticText pressed) return;

        normal.offsetX = pressed.offsetX = GuiElement.scaled(x);
        normal.offsetY = pressed.offsetY = GuiElement.scaled(y);
    }
}
