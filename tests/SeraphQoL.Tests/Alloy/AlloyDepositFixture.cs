using SeraphQoL.Alloy;
using SeraphQoL.Inventory;
using SeraphQoL.Network;
using Vintagestory.API.Common;
using Vintagestory.GameContent;

namespace SeraphQoL.Tests;

internal sealed class AlloyDepositFixture
{
    internal const string Copper = "game:ingot-copper";
    internal const string Tin = "game:ingot-tin";

    internal ItemSlot[] Crucible { get; } = [Slot(), Slot(), Slot(), Slot()];
    internal CrucibleDepositPlanner Planner { get; } = new([Nuggets(Copper, 1).Collectible, Nuggets(Tin, 1).Collectible]);
    internal ItemSlot Fuel { get; } = Slot();
    internal List<ItemStack> Drops { get; } = [];

    internal (int MovedItems, int MovedFuel, bool InsufficientSpace) Deposit(AlloyDepositPacket packet, params ItemSlot[] inventory)
    {
        var sources = inventory.Select(slot => (slot, (BlockEntityContainer?)null)).ToList();
        return ServerInventoryExecutor.ApplyAlloyDeposit(null!, null!, Planner, packet, Crucible, Fuel, sources, [], Drops.Add);
    }

    internal static AlloyDepositPacket Batch(int copper, int tin = 0) => new()
    {
        DepositItems = true,
        MetalCodes = tin == 0 ? [Copper] : [Copper, Tin],
        MetalItemsNeeded = tin == 0 ? [copper] : [copper, tin],
        MetalMaxItemsAllowed = tin == 0 ? [copper] : [copper, tin]
    };

    internal static ItemSlot Slot(ItemStack? stack = null) =>
        new LocalSlot { Itemstack = stack, MaxSlotStackSize = 999 };

    internal static ItemStack Nuggets(string metal, int count, int maxStackSize = 256)
    {
        int id = metal == Copper ? 1 : 2;
        var ingot = new Item(id) { Code = new AssetLocation(metal) };
        var nugget = new Nugget(id + 10)
        {
            Code = new AssetLocation(metal.Replace("ingot-", "nugget-")),
            MaxStackSize = maxStackSize,
            CombustibleProps = new CombustibleProperties
            {
                SmeltedStack = new JsonItemStack { ResolvedItemstack = new ItemStack(ingot) },
                SmeltedRatio = 20
            }
        };
        return new ItemStack(nugget, count);
    }

    // No live inventory is attached; keep the game's stack splitting and merging.
    private sealed class LocalSlot() : ItemSlot(null)
    {
        public override bool CanHold(ItemSlot sourceSlot) => true;
    }

    // These test attributes contain no world references to resolve.
    private sealed class Nugget(int id) : Item(id)
    {
        public override bool Equals(ItemStack left, ItemStack right, params string[] ignored) =>
            left.Class == right.Class && left.Id == right.Id
            && left.Attributes.Equals(null!, right.Attributes, ignored);
    }
}
