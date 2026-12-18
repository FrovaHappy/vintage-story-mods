using System.Reflection;
using HarmonyLib;
using Vintagestory.GameContent;

namespace SeraphQoL.Visuals;

internal static class NightVisionAccess
{
    private const double VanillaCapacityHours = 24;
    private static readonly FieldInfo? Capacity = AccessTools.Field(typeof(ItemNightvisiondevice), "fuelHoursCapacity");

    internal static double FuelCapacity(ItemNightvisiondevice device) =>
        Capacity?.GetValue(device) is float hours && float.IsFinite(hours) && hours > 0.1f
            ? hours : VanillaCapacityHours;
}
