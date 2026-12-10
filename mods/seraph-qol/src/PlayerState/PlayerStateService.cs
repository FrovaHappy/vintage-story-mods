using System.Collections.Frozen;
using Newtonsoft.Json;
using SeraphQoL.Inventory;
using Vintagestory.API.Common;
using Vintagestory.API.Server;

namespace SeraphQoL.PlayerState;

/// <summary>
/// Server-side authority for per-player state that is replicated to clients.
/// </summary>
public sealed class PlayerStateService
{
    public const string LockedSlotsAttributeKey = "seraphQolLockedSlots";

    private readonly LockedSlotsService _lockedSlots;
    private readonly Dictionary<string, uint> _versions = new(StringComparer.Ordinal);

    public PlayerStateService(LockedSlotsService lockedSlots)
    {
        _lockedSlots = lockedSlots;
    }

    public void EnsurePlayer(IServerPlayer player)
    {
        string uid = player.PlayerUID;
        if (string.IsNullOrWhiteSpace(uid) || _versions.ContainsKey(uid)) return;

        FavoritesManager.EnsureInitialized(player);
        LoadLockedSlots(player);
        _versions[uid] = 1;
    }

    public PlayerStateSnapshot BuildSnapshot(IServerPlayer player)
    {
        EnsurePlayer(player);
        string uid = player.PlayerUID;

        return new PlayerStateSnapshot
        {
            Version = _versions.TryGetValue(uid, out uint version) ? version : 0,
            Favorites = FavoritesManager.GetFavoriteKeys(player),
            LockedSlots = _lockedSlots.GetLockedSlots(uid)
        };
    }

    public bool TrySetFavorite(
        IServerPlayer player,
        string itemCode,
        bool isFavorite,
        out PlayerStateSnapshot snapshot)
    {
        EnsurePlayer(player);
        snapshot = BuildSnapshot(player);
        if (!FavoritesManager.TrySetFavoriteServer(player, itemCode, isFavorite))
        {
            return false;
        }

        BumpVersion(player.PlayerUID);
        snapshot = BuildSnapshot(player);
        return true;
    }

    public bool TrySetLockedSlots(
        IServerPlayer player,
        string inventoryClass,
        IEnumerable<int>? slotIndices,
        out PlayerStateSnapshot snapshot)
    {
        EnsurePlayer(player);
        snapshot = BuildSnapshot(player);

        if (!ClientInputLimits.IsSupportedLockInventory(inventoryClass))
        {
            return false;
        }

        IReadOnlyList<int> sanitized = ClientInputLimits.SanitizeLockedSlots(slotIndices);
        if (_lockedSlots.GetLockedSlots(player.PlayerUID).TryGetValue(inventoryClass, out IReadOnlySet<int>? current)
            && current.SetEquals(sanitized))
        {
            return false;
        }

        if (!_lockedSlots.GetLockedSlots(player.PlayerUID).ContainsKey(inventoryClass)
            && sanitized.Count == 0)
        {
            return false;
        }

        _lockedSlots.UpdatePlayerLockedSlots(player.PlayerUID, inventoryClass, sanitized);
        PersistLockedSlots(player);
        BumpVersion(player.PlayerUID);
        snapshot = BuildSnapshot(player);
        return true;
    }

    public void ClearPlayer(string playerUid)
    {
        if (string.IsNullOrWhiteSpace(playerUid)) return;
        _versions.Remove(playerUid);
        _lockedSlots.ClearPlayer(playerUid);
    }

    private void BumpVersion(string playerUid)
    {
        _versions[playerUid] = _versions.TryGetValue(playerUid, out uint version) ? version + 1 : 1;
    }

    private void LoadLockedSlots(IPlayer player)
    {
        string? json = player.Entity?.WatchedAttributes?.GetString(LockedSlotsAttributeKey);
        if (string.IsNullOrWhiteSpace(json)) return;

        try
        {
            Dictionary<string, List<int>>? persisted =
                JsonConvert.DeserializeObject<Dictionary<string, List<int>>>(json);
            if (persisted == null) return;

            var locks = new Dictionary<string, IReadOnlySet<int>>(StringComparer.OrdinalIgnoreCase);
            foreach (KeyValuePair<string, List<int>> entry in persisted)
            {
                if (!ClientInputLimits.IsSupportedLockInventory(entry.Key)) continue;

                IReadOnlyList<int> sanitized = ClientInputLimits.SanitizeLockedSlots(entry.Value);
                if (sanitized.Count > 0)
                {
                    locks[entry.Key] = sanitized.ToFrozenSet();
                }
            }

            _lockedSlots.ReplacePlayerLockedSlots(player.PlayerUID, locks);
        }
        catch (JsonException)
        {
            // Ignore malformed legacy data; the player starts with no locks.
        }
    }

    private void PersistLockedSlots(IServerPlayer player)
    {
        Dictionary<string, List<int>> persisted = _lockedSlots
            .GetLockedSlots(player.PlayerUID)
            .ToDictionary(
                entry => entry.Key,
                entry => entry.Value.Order().ToList(),
                StringComparer.OrdinalIgnoreCase);

        player.Entity.WatchedAttributes.SetString(
            LockedSlotsAttributeKey,
            JsonConvert.SerializeObject(persisted));
        player.Entity.WatchedAttributes.MarkPathDirty(LockedSlotsAttributeKey);
    }
}
