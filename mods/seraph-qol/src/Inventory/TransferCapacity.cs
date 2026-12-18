using Vintagestory.API.Common;

namespace SeraphQoL.Inventory;

internal static class TransferCapacity
{
    internal static int CappedAmount(int occupied, int itemMax, int slotMax, int available)
    {
        if (available <= 0) return 0;
        int limit = Math.Min(itemMax > 0 ? itemMax : 64, slotMax > 0 ? slotMax : 64);
        return Math.Min(Math.Max(0, limit - Math.Max(0, occupied)), available);
    }

    internal static int Into(ItemSlot slot, ItemStack stack, int occupied, int available)
    {
        int amount = CappedAmount(occupied, stack.Collectible.MaxStackSize, slot.MaxSlotStackSize, available);
        // The API reports free space relative to the live stack, not the planned one.
        long free = (long)slot.GetRemainingSlotSpace(stack) + slot.StackSize - occupied;
        return (int)Math.Clamp(free, 0, amount);
    }
}
