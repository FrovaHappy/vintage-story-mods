using Vintagestory.API.Common;

namespace Modules.Utils.Inventory;

/// <summary>
/// Resolves collectible stacks from persisted item identity fields.
/// </summary>
public static class ItemStackResolver
{
    public static ItemStack? Resolve(IWorldAccessor? world, string? itemClass, int itemId, string? code)
    {
        if (world == null) return null;

        CollectibleObject? collectible = ResolveCollectible(world, itemClass, itemId, code);
        return collectible == null ? null : new ItemStack(collectible);
    }

    public static string ResolveDisplayName(
        IWorldAccessor? world,
        string? itemClass,
        int itemId,
        string? code,
        string? fallback = null)
    {
        ItemStack? stack = Resolve(world, itemClass, itemId, code);
        return stack?.GetName()
            ?? fallback
            ?? code
            ?? $"{itemClass}:{itemId}";
    }

    private static CollectibleObject? ResolveCollectible(
        IWorldAccessor world,
        string? itemClass,
        int itemId,
        string? code)
    {
        if (!string.IsNullOrWhiteSpace(code))
        {
            AssetLocation? location = AssetLocation.CreateOrNull(code);
            if (location != null)
            {
                CollectibleObject? byCode = ResolveByCode(world, itemClass, location);
                if (byCode != null) return byCode;
            }
        }

        if (itemId <= 0) return null;

        if (string.Equals(itemClass, "item", StringComparison.OrdinalIgnoreCase))
        {
            return world.GetItem(itemId);
        }

        if (string.Equals(itemClass, "block", StringComparison.OrdinalIgnoreCase))
        {
            return world.GetBlock(itemId);
        }

        CollectibleObject? item = world.GetItem(itemId);
        return item ?? world.GetBlock(itemId);
    }

    private static CollectibleObject? ResolveByCode(IWorldAccessor world, string? itemClass, AssetLocation location)
    {
        if (string.Equals(itemClass, "item", StringComparison.OrdinalIgnoreCase))
        {
            return world.GetItem(location);
        }

        if (string.Equals(itemClass, "block", StringComparison.OrdinalIgnoreCase))
        {
            return world.GetBlock(location);
        }

        CollectibleObject? item = world.GetItem(location);
        return item ?? world.GetBlock(location);
    }
}
