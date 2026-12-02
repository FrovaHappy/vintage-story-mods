using SeraphQoL.Config;
using SeraphQoL.Network;
using Vintagestory.API.Client;
using Vintagestory.API.Common;

namespace SeraphQoL.Inventory;

/// <summary>
/// Gestiona slots bloqueados por indice en el cliente y replica el conjunto por jugador en el servidor.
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

    public void ClearPlayer(string playerUid) => _serverLockedByPlayer.Remove(playerUid);

    public static void SyncInventoryLocksToServer(ICoreClientAPI capi, SeraphQoLClientConfig config, string inventoryClass)
    {
        capi.Network.GetChannel("seraphqol")?.SendPacket(new UpdateLockedSlotsPacket
        {
            InventoryClass = inventoryClass,
            SlotIndices = config.GetLockedSlots(inventoryClass).ToList()
        });
    }

    public static void SyncAllLocksToServer(ICoreClientAPI capi, SeraphQoLClientConfig config)
    {
        SyncInventoryLocksToServer(capi, config, "backpack");
        SyncInventoryLocksToServer(capi, config, "hotbar");
    }
}
