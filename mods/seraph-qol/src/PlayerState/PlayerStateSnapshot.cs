using System.Collections.Frozen;
using SeraphQoL.Inventory;

namespace SeraphQoL.PlayerState;

/// <summary>
/// Immutable authoritative state for one player.
/// </summary>
public sealed record PlayerStateSnapshot
{
    private IReadOnlySet<string> _favorites = FrozenSet<string>.Empty;
    private IReadOnlyDictionary<string, IReadOnlySet<int>> _lockedSlots =
        FrozenDictionary<string, IReadOnlySet<int>>.Empty;

    public uint Version { get; init; }

    public IReadOnlySet<string> Favorites
    {
        get => _favorites;
        init => _favorites = FreezeSet(value);
    }

    public IReadOnlyDictionary<string, IReadOnlySet<int>> LockedSlots
    {
        get => _lockedSlots;
        init => _lockedSlots = FreezeLocks(value);
    }

    public static PlayerStateSnapshot Empty { get; } = new();

    public bool IsFavorite(string? itemCode) =>
        !string.IsNullOrWhiteSpace(itemCode) && Favorites.Contains(itemCode);

    public bool IsSlotLocked(string? inventoryClass, int slotIndex) =>
        !string.IsNullOrWhiteSpace(inventoryClass)
        && slotIndex >= 0
        && LockedSlots.TryGetValue(inventoryClass, out IReadOnlySet<int>? slots)
        && slots.Contains(slotIndex);

    public IReadOnlySet<int> GetLockedSlots(string? inventoryClass) =>
        inventoryClass != null && LockedSlots.TryGetValue(inventoryClass, out IReadOnlySet<int>? slots)
            ? slots
            : FrozenSet<int>.Empty;

    public PlayerStateSnapshot WithFavorite(string itemCode, bool isFavorite, out bool changed)
    {
        changed = false;
        if (!ClientInputLimits.IsValidFavoriteKey(itemCode)) return this;

        bool stored = IsFavorite(itemCode);
        if (stored == isFavorite) return this;
        if (isFavorite && !ClientInputLimits.CanStoreFavorite(Favorites.Count, alreadyStored: false)) return this;

        var favorites = new HashSet<string>(Favorites, StringComparer.OrdinalIgnoreCase);
        if (isFavorite)
        {
            favorites.Add(itemCode);
        }
        else
        {
            favorites.Remove(itemCode);
        }

        changed = true;
        return this with { Favorites = favorites };
    }

    public PlayerStateSnapshot WithLockedSlots(
        string inventoryClass,
        IEnumerable<int>? slotIndices,
        out bool changed)
    {
        changed = false;
        if (!ClientInputLimits.IsSupportedLockInventory(inventoryClass)) return this;

        IReadOnlyList<int> sanitized = ClientInputLimits.SanitizeLockedSlots(slotIndices);
        IReadOnlySet<int> current = GetLockedSlots(inventoryClass);
        if (current.SetEquals(sanitized)) return this;

        var locks = new Dictionary<string, IReadOnlySet<int>>(StringComparer.OrdinalIgnoreCase);
        foreach (KeyValuePair<string, IReadOnlySet<int>> entry in LockedSlots)
        {
            locks[entry.Key] = entry.Value;
        }

        if (sanitized.Count == 0)
        {
            locks.Remove(inventoryClass);
        }
        else
        {
            locks[inventoryClass] = sanitized.ToFrozenSet();
        }

        changed = true;
        return this with { LockedSlots = locks };
    }

    public PlayerStateSnapshot WithVersion(uint version) => this with { Version = version };

    private static IReadOnlySet<string> FreezeSet(IReadOnlySet<string>? value) =>
        value == null || value.Count == 0
            ? FrozenSet<string>.Empty
            : value.ToFrozenSet(StringComparer.OrdinalIgnoreCase);

    private static IReadOnlyDictionary<string, IReadOnlySet<int>> FreezeLocks(
        IReadOnlyDictionary<string, IReadOnlySet<int>>? value)
    {
        if (value == null || value.Count == 0)
        {
            return FrozenDictionary<string, IReadOnlySet<int>>.Empty;
        }

        var frozen = new Dictionary<string, IReadOnlySet<int>>(StringComparer.OrdinalIgnoreCase);
        foreach (KeyValuePair<string, IReadOnlySet<int>> entry in value)
        {
            if (string.IsNullOrWhiteSpace(entry.Key) || entry.Value == null || entry.Value.Count == 0)
            {
                continue;
            }

            frozen[entry.Key] = entry.Value.ToFrozenSet();
        }

        return frozen.ToFrozenDictionary(StringComparer.OrdinalIgnoreCase);
    }
}
