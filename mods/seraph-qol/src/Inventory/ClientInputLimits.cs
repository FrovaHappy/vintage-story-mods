namespace SeraphQoL.Inventory;

/// <summary>
/// Bounds for client-provided inventory metadata. These values are persisted or kept per player,
/// so every packet-driven collection must be capped and normalized before storage.
/// </summary>
public static class ClientInputLimits
{
    public const int MaxFavoriteEntries = 512;
    public const int MaxFavoriteKeyLength = 128;
    public const int MaxLockedSlots = 256;

    private const string BackpackInventoryClass = "backpack";
    private const string HotbarInventoryClass = "hotbar";

    public static bool IsValidFavoriteKey(string? key)
    {
        if (string.IsNullOrWhiteSpace(key) || key.Length > MaxFavoriteKeyLength)
        {
            return false;
        }

        if (!string.Equals(key, key.Trim(), StringComparison.Ordinal))
        {
            return false;
        }

        int separator = key.IndexOf(':');
        if (separator <= 0 || separator >= key.Length - 1)
        {
            return false;
        }

        foreach (char c in key)
        {
            if (char.IsWhiteSpace(c) || char.IsControl(c))
            {
                return false;
            }
        }

        return true;
    }

    public static bool CanStoreFavorite(int currentCount, bool alreadyStored) =>
        alreadyStored || currentCount < MaxFavoriteEntries;

    public static bool IsSupportedLockInventory(string? inventoryClass) =>
        string.Equals(inventoryClass, BackpackInventoryClass, StringComparison.OrdinalIgnoreCase)
        || string.Equals(inventoryClass, HotbarInventoryClass, StringComparison.OrdinalIgnoreCase);

    public static IReadOnlyList<int> SanitizeLockedSlots(IEnumerable<int>? slotIndices)
    {
        if (slotIndices == null) return Array.Empty<int>();

        var unique = new HashSet<int>();
        var result = new List<int>(Math.Min(MaxLockedSlots, 16));
        foreach (int index in slotIndices)
        {
            if (index < 0 || !unique.Add(index)) continue;

            result.Add(index);
            if (result.Count >= MaxLockedSlots) break;
        }

        result.Sort();
        return result;
    }
}
