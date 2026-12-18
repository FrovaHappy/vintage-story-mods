using SeraphQoL.Inventory;
using SeraphQoL.Network;

namespace SeraphQoL.PlayerState;

internal sealed class LockedSlotsMigration
{
    private readonly List<UpdateLockedSlotsPacket> _pending = new();
    private bool _started;

    public void Reset()
    {
        _pending.Clear();
        _started = false;
    }

    public bool TryComplete(PlayerStateSnapshot state, Dictionary<string, HashSet<int>> legacy,
        Action<UpdateLockedSlotsPacket> send)
    {
        if (state.Version == 0) return false;
        if (!_started)
        {
            _started = true;
            foreach (var (inventory, slots) in legacy)
            {
                // An existing server inventory always wins, including on partial reconnects.
                if (!ClientInputLimits.IsSupportedLockInventory(inventory)
                    || state.GetLockedSlots(inventory).Count != 0 || slots == null) continue;

                var indices = ClientInputLimits.SanitizeLockedSlots(slots.Order());
                if (indices.Count == 0 || _pending.Any(p =>
                    string.Equals(p.InventoryClass, inventory, StringComparison.OrdinalIgnoreCase))) continue;
                var packet = new UpdateLockedSlotsPacket { InventoryClass = inventory, SlotIndices = indices.ToList() };
                _pending.Add(packet);
                send(packet);
            }
        }

        _pending.RemoveAll(packet => state.GetLockedSlots(packet.InventoryClass).SetEquals(packet.SlotIndices));
        return _pending.Count == 0;
    }
}
