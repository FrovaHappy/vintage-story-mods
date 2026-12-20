using SeraphQoL.Inventory;
using SeraphQoL.Inventory.ItemEvents;
using Vintagestory.API.Common;

namespace SeraphQoL.Client;

// Keep the inventory reference even when taking the last stack removes the block.
internal sealed class BlockTransfer(ItemTrackingMonitor monitor, BlockTransfer? parent,
    IInventory inventory, string address, ItemSlot hand, bool vanillaTrough = false)
{
    public ItemTrackingMonitor Monitor { get; } = monitor;
    public BlockTransfer? Parent { get; } = parent;
    public IInventory Inventory { get; } = inventory;
    public string Address { get; } = address;
    public ItemSlot Hand { get; } = hand;
    public bool VanillaTrough { get; } = vanillaTrough;
    public List<ItemObservation> Changes { get; } = new();
    public HashSet<(IInventory Inventory, int Slot)> Touched { get; } = new();
    private readonly Dictionary<ItemKey, int> _before = CountItems(inventory);

    public Dictionary<ItemKey, int> Delta()
    {
        var result = CountItems(Inventory);
        foreach (var (key, count) in _before)
        {
            int delta = result.GetValueOrDefault(key) - count;
            if (delta == 0) result.Remove(key);
            else result[key] = delta;
        }
        return result;
    }

    private static Dictionary<ItemKey, int> CountItems(IInventory inventory)
    {
        var totals = new Dictionary<ItemKey, int>();
        for (int i = 0; i < inventory.Count; i++)
        {
            if (inventory[i]?.Itemstack is not { StackSize: > 0 } stack) continue;
            var item = ItemIdentityResolver.ToItemKey(stack);
            totals[item] = checked(totals.GetValueOrDefault(item) + stack.StackSize);
        }
        return totals;
    }
}
