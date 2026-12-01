using Vintagestory.API.Common;

namespace SeraphQoL.Inventory;

public readonly record struct ItemActivityItemKey(
    int ItemId,
    string ItemClass,
    AssetLocation? Code,
    string? AttributesBase64 = null);

/// <summary>
/// Cache of item identities and display names used by the activity monitor.
/// Names are resolved only when a delta is emitted, never during slot scanning.
/// </summary>
public sealed class ItemActivityItemMetadataCache
{
    private readonly Dictionary<ItemActivityItemKey, ItemIdentity> _identities = new();
    private readonly Dictionary<ItemIdentity, string> _displayNames = new();

    public int IdentityCount => _identities.Count;
    public int DisplayNameCount => _displayNames.Count;

    public bool TryGetIdentity(
        int itemId,
        string itemClass,
        AssetLocation? code,
        out ItemIdentity identity,
        string? attributesBase64 = null)
    {
        return _identities.TryGetValue(
            new ItemActivityItemKey(itemId, itemClass ?? string.Empty, code, attributesBase64),
            out identity);
    }

    public void CacheIdentity(ItemIdentity identity, AssetLocation? code)
    {
        if (!identity.IsValid) return;
        _identities[new ItemActivityItemKey(identity.ItemId, identity.ItemClass, code, identity.AttributesBase64)] = identity;
    }

    public bool TryGetDisplayName(ItemIdentity item, out string displayName)
    {
        return _displayNames.TryGetValue(item, out displayName!);
    }

    public void CacheDisplayName(ItemIdentity item, string displayName)
    {
        if (!item.IsValid || string.IsNullOrWhiteSpace(displayName)) return;
        _displayNames[item] = displayName;
    }

    public void Clear()
    {
        _identities.Clear();
        _displayNames.Clear();
    }
}
