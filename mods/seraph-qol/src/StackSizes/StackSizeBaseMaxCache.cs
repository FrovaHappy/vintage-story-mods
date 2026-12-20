using System.Runtime.CompilerServices;
using Vintagestory.API.Common;

namespace SeraphQoL.StackSizes;

/// <summary>
/// Conserva el MaxStackSize original de cada collectible para que las reaplicaciones de politica
/// calculen siempre desde la base vanilla y nunca desde un valor ya modificado.
/// </summary>
internal static class StackSizeBaseMaxCache
{
    private sealed class Limits(int original)
    {
        public readonly int Original = original;
        public int LastApplied = original;
        public int ExternalFloor;
    }

    private static readonly ConditionalWeakTable<CollectibleObject, Limits> BaseMaxStackSizes = new();

    private static Limits For(CollectibleObject item) =>
        BaseMaxStackSizes.GetValue(item, static obj => new Limits(Math.Max(1, obj.MaxStackSize)));

    public static int GetOrCapture(CollectibleObject collectible) => For(collectible).Original;

    // An increase since our last write belongs to another system. Never scale it again.
    private static int ExternalFloor(Limits limits, int current) =>
        current == limits.LastApplied ? limits.ExternalFloor : current > limits.LastApplied ? current : 0;

    public static int ResolveLimit(CollectibleObject item, int target) =>
        Math.Max(target, ExternalFloor(For(item), item.MaxStackSize));

    public static bool ApplyLimit(CollectibleObject item, int target)
    {
        var limits = For(item);
        limits.ExternalFloor = ExternalFloor(limits, item.MaxStackSize);
        limits.LastApplied = Math.Max(target, limits.ExternalFloor);
        if (item.MaxStackSize == limits.LastApplied) return false;
        item.MaxStackSize = limits.LastApplied;
        return true;
    }
}
