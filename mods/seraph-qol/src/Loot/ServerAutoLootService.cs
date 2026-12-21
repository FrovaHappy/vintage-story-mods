using SeraphQoL.Inventory;
using SeraphQoL.Policy;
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

    private static AutoLootPlan Plan(EntityAgent player, EntityBehaviorHarvestable behavior, AutoLootPolicy policy)
    {
        if (!policy.Enabled) return AutoLootPlan.None(AutoLootReason.Disabled);
        Entity entity = behavior.entity;
        IInventory inventory = behavior.Inventory;
        double distance = entity.Pos.XYZ.DistanceTo(player.Pos.XYZ);
        var sourceSlots = new List<AutoLootSourceSlot>(inventory.Count);
        for (int i = 0; i < inventory.Count; i++)
        {
            ItemSlot? slot = inventory[i];
            sourceSlots.Add(new AutoLootSourceSlot(
                i,
                slot?.Itemstack?.Collectible?.Code?.ToString(),
                slot?.StackSize ?? 0));
        }

        return AutoLootPlanner.BuildPlan(
            sourceSlots,
            AutoLootPlanner.FromPolicy(policy),
            player.Controls.Sneak,
            distance,
            entity is EntityPlayer);
    }

    internal void TryLoot(IServerPlayer player, EntityBehaviorHarvestable behavior, AutoLootPolicy policy, AutoLootAttempt attempt)
    {
        AutoLootPlan plan = Plan(player.Entity, behavior, policy);
        if (!plan.ShouldLoot)
        {
            attempt.Reason = plan.Reason;
            return;
        }

        IInventory inventory = behavior.Inventory;
        IInventory? backpack = player.InventoryManager.GetOwnInventory(GlobalConstants.backpackInvClassName);
        IInventory? hotbar = player.InventoryManager.GetOwnInventory(GlobalConstants.hotBarInvClassName);

        foreach (int slotIndex in plan.SlotIndices)
        {
            ItemSlot? source = inventory[slotIndex];
            if (source == null || source.Empty) continue;

            ItemStack? stack = source.Itemstack;
            if (stack == null || stack.StackSize <= 0) continue;

            ItemIdentity identity = ItemIdentityResolver.FromItemStack(stack);
            if (!identity.IsValid) continue;
            int before = source.StackSize;
            try { MoveToPlayer(player, source, backpack, hotbar); }
            finally
            {
                int moved = before - source.StackSize;
                if (moved > 0)
                {
                    attempt.Looted.Add(new AutoLootedStack(identity, moved));
                    inventory.MarkSlotDirty(slotIndex);
                }
            }
        }

        attempt.Finish(!inventory.Empty);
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
