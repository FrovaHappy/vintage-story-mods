using System.Runtime.CompilerServices;
using Vintagestory.API.Common;

namespace SeraphQoL.StackSizes;

/// <summary>
/// Conserva el MaxStackSize original de cada collectible para que las reaplicaciones de politica
/// calculen siempre desde la base vanilla y nunca desde un valor ya modificado.
/// </summary>
internal static class StackSizeBaseMaxCache
{
    private static readonly ConditionalWeakTable<CollectibleObject, StrongBox<int>> BaseMaxStackSizes = new();

    public static int GetOrCapture(CollectibleObject collectible)
    {
        return BaseMaxStackSizes
            .GetValue(collectible, static item => new StrongBox<int>(Math.Max(1, item.MaxStackSize)))
            .Value;
    }
}
