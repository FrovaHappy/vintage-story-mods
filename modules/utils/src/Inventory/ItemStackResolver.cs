using Vintagestory.API.Common;
using Vintagestory.API.Datastructures;

namespace Modules.Utils.Inventory;

/// <summary>
/// Resolves collectible stacks from persisted item identity fields.
/// </summary>
public static class ItemStackResolver
{
    // Attributes that change during normal play (wear, heat, GUI-rewritten storage)
    // and must never participate in stable item identity. Mutable per-stack
    // state is tracked separately (see ItemStackState in seraph-qol).
    private static readonly HashSet<string> TransientAttributeKeys = new(StringComparer.Ordinal)
    {
        "durability",
        "temperature",
        "transitionstate",
        "backpack",
        "contents",
        "inventory",
        "placed_addons"
    };

    public static string? SerializeIdentityAttributes(ITreeAttribute? attributes)
    {
        return SerializeAttributes(attributes, TransientAttributeKeys);
    }

    public static string? SerializeAttributes(ITreeAttribute? attributes, IReadOnlySet<string>? ignoredKeys)
    {
        if (attributes == null || attributes.Count == 0)
        {
            return null;
        }

        List<KeyValuePair<string, IAttribute>>? entries = null;
        foreach (KeyValuePair<string, IAttribute> entry in attributes)
        {
            if ((ignoredKeys != null && ignoredKeys.Contains(entry.Key)) || entry.Value == null)
            {
                continue;
            }

            entries ??= new List<KeyValuePair<string, IAttribute>>();
            entries.Add(entry);
        }

        if (entries == null || entries.Count == 0)
        {
            return null;
        }

        entries.Sort((a, b) => StringComparer.Ordinal.Compare(a.Key, b.Key));
        var filtered = new TreeAttribute();
        foreach (KeyValuePair<string, IAttribute> entry in entries)
        {
            filtered.SetAttribute(entry.Key, entry.Value.Clone());
        }

        return filtered.Count == 0 ? null : Convert.ToBase64String(filtered.ToBytes());
    }

    public static ItemStack? Resolve(
        IWorldAccessor? world,
        string? itemClass,
        int itemId,
        string? code,
        string? attributesBase64 = null)
    {
        if (world == null) return null;

        CollectibleObject? collectible = ResolveCollectible(world, itemClass, itemId, code);
        if (collectible == null) return null;

        var stack = new ItemStack(collectible);
        ApplySerializedAttributes(stack, attributesBase64);
        return stack;
    }

    public static string ResolveDisplayName(
        IWorldAccessor? world,
        string? itemClass,
        int itemId,
        string? code,
        string? fallback = null,
        string? attributesBase64 = null)
    {
        ItemStack? stack = Resolve(world, itemClass, itemId, code, attributesBase64);
        return stack?.GetName()
            ?? fallback
            ?? code
            ?? $"{itemClass}:{itemId}";
    }

    private static void ApplySerializedAttributes(ItemStack stack, string? attributesBase64)
    {
        if (string.IsNullOrWhiteSpace(attributesBase64))
        {
            return;
        }

        try
        {
            byte[] bytes = Convert.FromBase64String(attributesBase64);
            var attributes = new TreeAttribute();
            attributes.FromBytes(bytes);
            stack.Attributes = attributes;
        }
        catch (FormatException)
        {
        }
        catch (ArgumentException)
        {
        }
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
