using System.Collections.Frozen;

namespace SeraphQoL.Inventory;

/// <summary>
/// Server-side reader for the locked-slot state owned by <c>PlayerStateService</c>.
/// </summary>
public sealed class LockedSlotsService
{
    private readonly Dictionary<string, Dictionary<string, HashSet<int>>> _serverLockedByPlayer = new(StringComparer.Ordinal);

    public bool IsLockModeActive { get; set; }

    public void UpdatePlayerLockedSlots(string playerUid, string inventoryClass, IEnumerable<int>? slotIndices)
    {
        if (string.IsNullOrWhiteSpace(playerUid)) return;
        if (!ClientInputLimits.IsSupportedLockInventory(inventoryClass)) return;

        IReadOnlyList<int> sanitized = ClientInputLimits.SanitizeLockedSlots(slotIndices);
        if (!_serverLockedByPlayer.TryGetValue(playerUid, out var byInv))
        {
            if (sanitized.Count == 0) return;

            byInv = new Dictionary<string, HashSet<int>>(StringComparer.OrdinalIgnoreCase);
            _serverLockedByPlayer[playerUid] = byInv;
        }

        if (sanitized.Count == 0)
        {
            byInv.Remove(inventoryClass);
            if (byInv.Count == 0)
            {
                _serverLockedByPlayer.Remove(playerUid);
            }
            return;
        }

        byInv[inventoryClass] = new HashSet<int>(sanitized);
    }

    public bool IsSlotLockedOnServer(string playerUid, string inventoryClass, int slotIndex)
    {
        if (string.IsNullOrWhiteSpace(playerUid) || string.IsNullOrWhiteSpace(inventoryClass)) return false;
        return _serverLockedByPlayer.TryGetValue(playerUid, out var byInv)
            && byInv.TryGetValue(inventoryClass, out var set)
            && set.Contains(slotIndex);
    }

    public IReadOnlyDictionary<string, IReadOnlySet<int>> GetLockedSlots(string playerUid)
    {
        if (string.IsNullOrWhiteSpace(playerUid)
            || !_serverLockedByPlayer.TryGetValue(playerUid, out var byInv)
            || byInv.Count == 0)
        {
            return FrozenDictionary<string, IReadOnlySet<int>>.Empty;
        }

        var result = new Dictionary<string, IReadOnlySet<int>>(StringComparer.OrdinalIgnoreCase);
        foreach (KeyValuePair<string, HashSet<int>> entry in byInv)
        {
            result[entry.Key] = entry.Value.ToFrozenSet();
        }

        return result;
    }

    public void ReplacePlayerLockedSlots(
        string playerUid,
        IReadOnlyDictionary<string, IReadOnlySet<int>>? locks)
    {
        if (string.IsNullOrWhiteSpace(playerUid)) return;

        _serverLockedByPlayer.Remove(playerUid);
        if (locks == null) return;

        foreach (KeyValuePair<string, IReadOnlySet<int>> entry in locks)
        {
            UpdatePlayerLockedSlots(playerUid, entry.Key, entry.Value);
        }
    }

    public void ClearPlayer(string playerUid) => _serverLockedByPlayer.Remove(playerUid);
}
