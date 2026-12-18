using SeraphQoL.Alloy;
using SeraphQoL.Network;
using Vintagestory.API.Common;
using Vintagestory.API.Server;
using Vintagestory.GameContent;

namespace SeraphQoL.Inventory;

public sealed partial class ServerInventoryExecutor
{
    private CrucibleDepositPlanner? _cruciblePlanner;

    internal static (int MovedItems, int MovedFuel, bool InsufficientSpace) ApplyAlloyDeposit(
        IWorldAccessor world,
        IServerPlayer player,
        CrucibleDepositPlanner planner,
        AlloyDepositPacket packet,
        ItemSlot[] crucible,
        ItemSlot? fuelSlot,
        IReadOnlyList<(ItemSlot Slot, BlockEntityContainer? Container)> sources,
        HashSet<BlockEntityContainer> dirtyContainers,
        Action<ItemStack> drop)
    {
        int movedItems = 0;
        int movedFuel = 0;
        var returns = new List<ItemStack>();
        if (packet.DepositItems)
        {
            CrucibleDepositPlan? plan = planner.Plan(world, packet, crucible,
                sources.Select(source => source.Slot).ToArray());
            if (plan == null) return (0, 0, true);
            foreach ((int index, int count) in plan.Extractions)
            {
                movedItems += Extract(crucible[index], count);
            }

            foreach (CrucibleTransfer transfer in plan.Transfers)
            {
                (ItemSlot source, BlockEntityContainer? container) = sources[transfer.Source];
                int count = MoveIntoSlot(world, player, source, crucible[transfer.Target], transfer.Count);
                if (count > 0 && container != null) dirtyContainers.Add(container);
                movedItems += count;
            }
        }

        if (packet.DepositFuel && fuelSlot != null)
        {
            if (!fuelSlot.Empty && !string.Equals(fuelSlot.Itemstack?.Collectible.Code.ToString(),
                    packet.FuelItemCode, StringComparison.OrdinalIgnoreCase))
            {
                movedFuel += Extract(fuelSlot, fuelSlot.StackSize);
            }
            int needed = AlloyInteractionGuard.ClampFuelPieces(packet.FuelPiecesNeeded) - fuelSlot.StackSize;
            foreach ((ItemSlot slot, BlockEntityContainer? container) in sources)
            {
                if (needed <= 0) break;
                if (slot.Itemstack is not { Collectible: not null } stack || !slot.CanTake()
                    || !string.Equals(stack.Collectible.Code?.ToString(), packet.FuelItemCode, StringComparison.OrdinalIgnoreCase)) continue;

                int count = MoveIntoTargetsServer(world, player, slot, [fuelSlot], needed);
                if (count > 0 && container != null) dirtyContainers.Add(container);
                movedFuel += count;
                needed -= count;
            }
        }

        // Depositing can free player slots. Nearby containers are sources only.
        ReturnToPlayer(world, player, returns, sources, drop);
        return (movedItems, movedFuel, false);

        int Extract(ItemSlot slot, int count)
        {
            if (!slot.CanTake() || slot.TakeOut(count) is not { StackSize: > 0 } extracted) return 0;
            returns.Add(extracted);
            slot.MarkDirty();
            return extracted.StackSize;
        }
    }
}
