namespace SeraphQoL.Inventory;

public readonly record struct ItemActivitySlotKey(string InventoryId, int SlotId);

/// <summary>
/// Incremental possession state for Item Activity. Tracks one snapshot per inventory slot
/// and resolves net deltas from aggregated item totals instead of rescanning the full possession set.
/// </summary>
public sealed class ItemActivitySlotState
{
    private readonly Dictionary<ItemActivitySlotKey, InventorySlotSnapshot> _slots = new();
    private readonly Dictionary<ItemIdentity, int> _totals = new();
    private readonly Dictionary<ItemIdentity, int> _baselineTotals = new();
    private readonly List<ItemActivityDelta> _deltas = new();
    private readonly List<ItemActivitySlotKey> _pruneBuffer = new();

    public int SlotCount => _slots.Count;
    public int TrackedItemCount => _totals.Count;
    public bool HasPendingDeltas => _baselineTotals.Count > 0;

    public int GetTotal(ItemIdentity item) => _totals.GetValueOrDefault(item);

    public void Seed(IEnumerable<InventorySlotSnapshot> snapshots)
    {
        Clear();

        foreach (InventorySlotSnapshot snapshot in snapshots)
        {
            ItemActivitySlotKey key = new(snapshot.InventoryId, snapshot.SlotId);
            if (_slots.TryGetValue(key, out InventorySlotSnapshot? previous))
            {
                RemoveTotal(previous.Item, previous.StackSize);
            }

            InventorySlotSnapshot normalized = Normalize(snapshot);
            if (normalized.StackSize <= 0) continue;

            _slots[key] = normalized;
            AddTotal(normalized.Item, normalized.StackSize);
        }

        DiscardPendingDeltas();
    }

    public bool SetSlot(ItemActivitySlotKey key, ItemIdentity item, int stackSize, int? durability = null)
    {
        if (stackSize <= 0 || !item.IsValid)
        {
            item = default;
            stackSize = 0;
            durability = null;
        }

        if (_slots.TryGetValue(key, out InventorySlotSnapshot? previous))
        {
            if (previous.Item == item && previous.StackSize == stackSize)
            {
                if (previous.Durability != durability)
                {
                    _slots[key] = previous with { Durability = durability };
                }
                return false;
            }

            CaptureBaseline(previous.Item);
            RemoveTotal(previous.Item, previous.StackSize);
        }

        CaptureBaseline(item);
        AddTotal(item, stackSize);
        _slots[key] = new InventorySlotSnapshot(key.InventoryId, key.SlotId, item, stackSize, durability);
        return true;
    }

    public bool RemoveSlot(ItemActivitySlotKey key)
    {
        if (!_slots.Remove(key, out InventorySlotSnapshot? previous)) return false;

        CaptureBaseline(previous.Item);
        RemoveTotal(previous.Item, previous.StackSize);
        return true;
    }

    public void RemoveMissing(IReadOnlySet<ItemActivitySlotKey> stillPresent)
    {
        _pruneBuffer.Clear();
        foreach (ItemActivitySlotKey key in _slots.Keys)
        {
            if (!stillPresent.Contains(key))
            {
                _pruneBuffer.Add(key);
            }
        }

        foreach (ItemActivitySlotKey key in _pruneBuffer)
        {
            RemoveSlot(key);
        }
    }

    public IReadOnlyList<ItemActivityDelta> ConsumeDeltas(bool isExternalContainerOpen)
    {
        _deltas.Clear();

        foreach ((ItemIdentity item, int previousTotal) in _baselineTotals)
        {
            if (!item.IsValid) continue;

            int currentTotal = _totals.GetValueOrDefault(item);
            int netDelta = currentTotal - previousTotal;
            if (netDelta == 0) continue;

            if (netDelta > 0)
            {
                ItemActivityType type = isExternalContainerOpen
                    ? ItemActivityType.RetrievedFromContainer
                    : ItemActivityType.PickedUp;
                _deltas.Add(new ItemActivityDelta(item, netDelta, type, currentTotal));
            }
            else
            {
                ItemActivityType type = isExternalContainerOpen
                    ? ItemActivityType.StoredInContainer
                    : ItemActivityType.Dropped;
                _deltas.Add(new ItemActivityDelta(item, -netDelta, type, currentTotal));
            }
        }

        _baselineTotals.Clear();
        return _deltas;
    }

    public void DiscardPendingDeltas()
    {
        _baselineTotals.Clear();
    }

    public void Clear()
    {
        _slots.Clear();
        _totals.Clear();
        _baselineTotals.Clear();
        _deltas.Clear();
        _pruneBuffer.Clear();
    }

    private void CaptureBaseline(ItemIdentity item)
    {
        if (!item.IsValid || _baselineTotals.ContainsKey(item)) return;

        _baselineTotals[item] = _totals.GetValueOrDefault(item);
    }

    private void AddTotal(ItemIdentity item, int stackSize)
    {
        if (!item.IsValid || stackSize <= 0) return;

        _totals[item] = _totals.GetValueOrDefault(item) + stackSize;
    }

    private void RemoveTotal(ItemIdentity item, int stackSize)
    {
        if (!item.IsValid || stackSize <= 0) return;

        int next = _totals.GetValueOrDefault(item) - stackSize;
        if (next <= 0)
        {
            _totals.Remove(item);
        }
        else
        {
            _totals[item] = next;
        }
    }

    private static InventorySlotSnapshot Normalize(InventorySlotSnapshot snapshot)
    {
        if (snapshot.StackSize <= 0 || !snapshot.Item.IsValid)
        {
            return snapshot with { Item = default, StackSize = 0, Durability = null };
        }

        return snapshot;
    }
}
