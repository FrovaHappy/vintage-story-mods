using System.Collections.Frozen;
using Newtonsoft.Json;
using SeraphQoL.Inventory;
using Vintagestory.API.Datastructures;
using Vintagestory.API.Server;

namespace SeraphQoL.PlayerState;

internal readonly record struct PlayerStateOwner(string PlayerUID, SyncedTreeAttribute? Attributes)
{
    internal static PlayerStateOwner From(IServerPlayer player) =>
        new(player.PlayerUID, player.Entity?.WatchedAttributes);

    internal bool IsReady => !string.IsNullOrWhiteSpace(PlayerUID) && Attributes != null;
}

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

    public void EnsurePlayer(IServerPlayer player) => EnsurePlayer(PlayerStateOwner.From(player));

    public PlayerStateSnapshot BuildSnapshot(IServerPlayer player) => BuildSnapshot(PlayerStateOwner.From(player));

    public bool TrySetFavorite(IServerPlayer player, string itemCode, bool isFavorite,
        out PlayerStateSnapshot snapshot) =>
        TrySetFavorite(PlayerStateOwner.From(player), itemCode, isFavorite, out snapshot);

    public bool TrySetLockedSlots(IServerPlayer player, string inventoryClass, IEnumerable<int>? slotIndices,
        out PlayerStateSnapshot snapshot) =>
        TrySetLockedSlots(PlayerStateOwner.From(player), inventoryClass, slotIndices, out snapshot);

    internal void EnsurePlayer(PlayerStateOwner player)
    {
        string uid = player.PlayerUID;
        if (!player.IsReady || _versions.ContainsKey(uid)) return;

        FavoritesManager.EnsureInitialized(player.Attributes!);
        LoadLockedSlots(player);
        _versions[uid] = 1;
    }

    internal PlayerStateSnapshot BuildSnapshot(PlayerStateOwner player)
    {
        if (!player.IsReady) return PlayerStateSnapshot.Empty;
        EnsurePlayer(player);
        string uid = player.PlayerUID;

        return new PlayerStateSnapshot
        {
            Version = _versions.TryGetValue(uid, out uint version) ? version : 0,
            Favorites = FavoritesManager.GetFavoriteKeys(player.Attributes!),
            LockedSlots = _lockedSlots.GetLockedSlots(uid)
        };
    }

    internal bool TrySetFavorite(
        PlayerStateOwner player,
        string itemCode,
        bool isFavorite,
        out PlayerStateSnapshot snapshot)
    {
        snapshot = BuildSnapshot(player);
        if (!player.IsReady || !FavoritesManager.TrySetFavoriteServer(player.Attributes!, itemCode, isFavorite))
        {
            return false;
        }

        BumpVersion(player.PlayerUID);
        snapshot = BuildSnapshot(player);
        return true;
    }

    internal bool TrySetLockedSlots(
        PlayerStateOwner player,
        string inventoryClass,
        IEnumerable<int>? slotIndices,
        out PlayerStateSnapshot snapshot)
    {
        snapshot = BuildSnapshot(player);

        if (!player.IsReady || !ClientInputLimits.IsSupportedLockInventory(inventoryClass))
        {
            return false;
        }

        IReadOnlyList<int> sanitized = ClientInputLimits.SanitizeLockedSlots(slotIndices);
        if (snapshot.GetLockedSlots(inventoryClass).SetEquals(sanitized))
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

    private void LoadLockedSlots(PlayerStateOwner player)
    {
        string? json = player.Attributes!.GetString(LockedSlotsAttributeKey);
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

    private void PersistLockedSlots(PlayerStateOwner player)
    {
        Dictionary<string, List<int>> persisted = _lockedSlots
            .GetLockedSlots(player.PlayerUID)
            .ToDictionary(
                entry => entry.Key,
                entry => entry.Value.Order().ToList(),
                StringComparer.OrdinalIgnoreCase);

        player.Attributes!.SetString(
            LockedSlotsAttributeKey,
            JsonConvert.SerializeObject(persisted));
        player.Attributes.MarkPathDirty(LockedSlotsAttributeKey);
    }
}
