using Modules.Utils.Inventory;
using SeraphQoL.Inventory.ItemEvents;
using Vintagestory.API.Common;
using Vintagestory.API.Datastructures;

namespace SeraphQoL.Inventory;

/// <summary>
/// Shared conversion from a game item stack to the identity used for possession and
/// world-item correlation.
/// </summary>
public static class ItemIdentityResolver
{
    public static ItemIdentity FromItemStack(ItemStack? stack)
    {
        if (stack == null) return default;

        string itemClass = stack.Class == EnumItemClass.Item ? "item" : "block";
        string? attributesBase64 = ItemStackResolver.SerializeIdentityAttributes(stack.Attributes);

        return new ItemIdentity(
            stack.Id,
            itemClass,
            stack.Collectible?.Code?.ToShortString(),
            AttributesBase64: attributesBase64);
    }

    /// <summary>
    /// Builds the stable <see cref="ItemKey"/> for a stack. Variant attributes come
    /// from <see cref="ItemStackResolver.SerializeIdentityAttributes"/>, which already
    /// excludes every mutable attribute (durability, temperature, backpack contents,
    /// placed addons, ...), so rewriting a backpack's contents never changes the key.
    /// </summary>
    public static ItemKey ToItemKey(ItemStack? stack)
    {
        if (stack == null) return new ItemKey("", "", "", "");

        string itemClass = stack.Class == EnumItemClass.Item ? "item" : "block";
        string variantAttributes =
            ItemStackResolver.SerializeIdentityAttributes(stack.Attributes) ?? string.Empty;

        return new ItemKey(
            stack.Id.ToString(System.Globalization.CultureInfo.InvariantCulture),
            itemClass,
            stack.Collectible?.Code?.ToShortString() ?? string.Empty,
            variantAttributes);
    }

    /// <summary>
    /// Extracts the mutable per-stack state that is deliberately kept out of
    /// <see cref="ItemKey"/> equality.
    /// </summary>
    public static ItemStackState ToItemStackState(ItemStack? stack)
    {
        ITreeAttribute? attributes = stack?.Attributes;
        if (attributes == null)
        {
            return new ItemStackState(null, null, null, null);
        }

        return new ItemStackState(
            attributes.HasAttribute("durability") ? attributes.GetInt("durability") : null,
            attributes.HasAttribute("temperature") ? attributes.GetFloat("temperature") : null,
            SerializeSubtree(attributes, "contents") ?? SerializeSubtree(attributes, "backpack"),
            SerializeSubtree(attributes, "placed_addons"));
    }

    /// <summary>Converts a stable key back to the legacy identity used by world correlation and display-name resolution.</summary>
    public static ItemIdentity ToItemIdentity(ItemKey key)
    {
        ArgumentNullException.ThrowIfNull(key);

        int itemId = int.TryParse(key.ItemId, out int parsed) ? parsed : 0;
        return new ItemIdentity(
            itemId,
            key.ItemClass,
            string.IsNullOrWhiteSpace(key.Code) ? null : key.Code,
            AttributesBase64: string.IsNullOrEmpty(key.VariantAttributes) ? null : key.VariantAttributes);
    }

    private static string? SerializeSubtree(ITreeAttribute attributes, string key)
    {
        if (!attributes.HasAttribute(key)) return null;

        IAttribute? child = attributes[key];
        if (child == null) return null;

        using var stream = new MemoryStream();
        using (var writer = new BinaryWriter(stream))
        {
            child.ToBytes(writer);
        }

        return Convert.ToBase64String(stream.ToArray());
    }
}

/// <summary>
/// Legacy item identity used as a bridge type by systems that resolve stacks
/// outside the canonical <see cref="ItemEvents.ItemKey"/> pipeline (world item
/// tracking, autoloot packets, card icons). Kept in this namespace alongside
/// <see cref="ItemIdentityResolver"/>.
/// </summary>
public readonly record struct ItemIdentity(
    int ItemId,
    string ItemClass,
    string? Code = null,
    string? DisplayName = null,
    string? AttributesBase64 = null)
{
    public bool IsValid => ItemId > 0 && !string.IsNullOrWhiteSpace(ItemClass);

    public override string ToString() =>
        $"{ItemClass}:{ItemId}"
        + (Code != null ? $" ({Code})" : string.Empty)
        + (DisplayName != null ? $" [{DisplayName}]" : string.Empty);
}
