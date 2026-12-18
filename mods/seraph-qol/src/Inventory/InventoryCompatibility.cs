using System.Reflection;
using HarmonyLib;
using Vintagestory.API.Common;
using Vintagestory.GameContent;

namespace SeraphQoL.Inventory;

/// <summary>Optional capabilities exposed by third-party bags and containers.</summary>
internal static class InventoryCompatibility
{
    internal static bool AllowsWildcards(ItemSlot slot)
    {
        // Unknown bag versions must not make protected contents available to auto-sort.
        try
        {
            return ReadMember(slot, "Config") is { } config
                && ReadMember(config, "CanHoldWildcards") is true;
        }
        catch (Exception ex) when (ex is TargetInvocationException or AmbiguousMatchException)
        {
            return false;
        }
    }

    private static object? ReadMember(object instance, string name)
    {
        Type type = instance.GetType();
        PropertyInfo? property = AccessTools.Property(type, name);
        if (property?.GetMethod is { IsStatic: false } && property.GetIndexParameters().Length == 0)
        {
            return property.GetValue(instance);
        }
        return AccessTools.Field(type, name) is { IsStatic: false } field ? field.GetValue(instance) : null;
    }

    internal static bool NeedsClientRemesh(BlockEntityContainer container) =>
        AccessTools.Method(container.GetType(), "InitMesh") != null;
}
