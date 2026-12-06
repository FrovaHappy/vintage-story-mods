using SeraphQoL.Config;
using SeraphQoL.Inventory;
using Vintagestory.API.Common;
using Vintagestory.API.Common.Entities;
using Vintagestory.API.Config;
using Vintagestory.API.Server;
using Vintagestory.GameContent;

namespace SeraphQoL.Loot;

/// <summary>
/// Authoritative server-side auto-loot for harvestable entity inventories.
/// </summary>
public sealed class ServerAutoLootService
{
    private readonly LockedSlotsService _lockedSlots;

    public ServerAutoLootService(LockedSlotsService lockedSlots)
    {
        _lockedSlots = lockedSlots;
    }

    public IReadOnlyList<AutoLootedStack> TryLoot(IServerPlayer player, EntityBehaviorHarvestable behavior, EffectiveServerPolicy policy)
    {
        if (!policy.EnableAutoLoot || player.Entity == null) return Array.Empty<AutoLootedStack>();

        Entity? entity = behavior.entity;
        if (entity == null) return Array.Empty<AutoLootedStack>();

        IInventory inventory = behavior.Inventory;
        if (inventory == null) return Array.Empty<AutoLootedStack>();

        double distance = entity.Pos.XYZ.DistanceTo(player.Entity.Pos.XYZ);
        var sourceSlots = new List<AutoLootSourceSlot>(inventory.Count);
        for (int i = 0; i < inventory.Count; i++)
        {
            ItemSlot? slot = inventory[i];
            sourceSlots.Add(new AutoLootSourceSlot(
                i,
                slot?.Itemstack?.Collectible?.Code?.ToString(),
                slot?.StackSize ?? 0));
        }

        var options = new AutoLootOptions(
            policy.EnableAutoLoot,
            policy.AutoLootRequireSneak,
            policy.AutoLootSkipPlayerCorpses,
            policy.AutoLootMaxDistance,
            policy.AutoLootBlacklist);

        AutoLootPlan plan = AutoLootPlanner.BuildPlan(
            sourceSlots,
            options,
            player.Entity.Controls.Sneak,
            distance,
            entity is EntityPlayer);

        if (!plan.ShouldLoot) return Array.Empty<AutoLootedStack>();

        IInventory? backpack = player.InventoryManager.GetOwnInventory(GlobalConstants.backpackInvClassName);
        IInventory? hotbar = player.InventoryManager.GetOwnInventory(GlobalConstants.hotBarInvClassName);

        var looted = new List<AutoLootedStack>();
        foreach (int slotIndex in plan.SlotIndices)
        {
            ItemSlot? source = inventory[slotIndex];
            if (source == null || source.Empty) continue;

            ItemStack? stack = source.Itemstack;
            if (stack == null || stack.StackSize <= 0) continue;

            ItemIdentity identity = ItemIdentityResolver.FromItemStack(stack);
            int before = source.StackSize;
            MoveToPlayer(player, source, backpack, hotbar);

            int moved = before - source.StackSize;
            if (moved > 0)
            {
                if (identity.IsValid)
                {
                    looted.Add(new AutoLootedStack(identity, moved));
                }

                inventory.MarkSlotDirty(slotIndex);
            }
        }

        return looted;
    }

    private void MoveToPlayer(IServerPlayer player, ItemSlot source, IInventory? backpack, IInventory? hotbar)
    {
        IWorldAccessor world = player.Entity.World;
        bool CanUseDestination(ItemSlot slot) => !IsLocked(player, slot);

        if (backpack != null)
        {
            ServerInventoryExecutor.MoveIntoInventory(world, player, source, backpack, stackPerishables: true, CanUseDestination);
        }

        if (!source.Empty && hotbar != null)
        {
            ServerInventoryExecutor.MoveIntoInventory(world, player, source, hotbar, stackPerishables: true, CanUseDestination);
        }
    }

    private bool IsLocked(IServerPlayer player, ItemSlot slot)
    {
        IInventory? inventory = slot.Inventory;
        if (inventory == null) return true;

        int slotId = inventory.GetSlotId(slot);
        return _lockedSlots.IsSlotLockedOnServer(player.PlayerUID, inventory.ClassName ?? string.Empty, slotId);
    }
}
