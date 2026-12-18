using SeraphQoL.Alloy;
using SeraphQoL.Inventory;
using SeraphQoL.Network;
using Vintagestory.API.Common;
using Vintagestory.GameContent;
using Xunit;
using static SeraphQoL.Tests.AlloyDepositFixture;

namespace SeraphQoL.Tests;

public sealed class AlloyReturnTests
{
    [Fact]
    public void AlreadySuppliedBatch_ReturnsOnlyTheExcessAndKeepsDistinctStacksSeparate()
    {
        var pit = new AlloyDepositFixture();
        pit.Crucible[0].Itemstack = Nuggets(Copper, 256);
        pit.Crucible[1].Itemstack = Nuggets(Copper, 50);
        pit.Crucible[2].Itemstack = Nuggets(Tin, 40);
        pit.Crucible[2].Itemstack!.Attributes.SetString("origin", "original");
        var otherTin = Slot(Nuggets(Tin, 10));
        var free = Slot();
        var plan = AlloyCalculatorLogic.CalculateBatchPlan(
            AlloyRecipes.TinBronzeRecipe, [0.90, 0.10], targetUnits: 1700,
            crucibleContents: [new(Copper, 1280), new(Copper, 250), new(Tin, 200)],
            availableItems: []);

        pit.Deposit(AlloyDepositPacket.FromPlan(plan, hasCrucibleItems: true), otherTin, free);

        Assert.Equal([256, 50, 34, 0], pit.Crucible.Select(s => s.StackSize));
        Assert.Equal(10, otherTin.StackSize);
        Assert.Equal(6, free.StackSize);
        Assert.Equal("original", free.Itemstack!.Attributes.GetString("origin"));
        Assert.Empty(pit.Drops);
    }

    [Fact]
    public void WrongMetal_ReturnsToSlotFreedByDepositWithItsAttributes()
    {
        var pit = new AlloyDepositFixture();
        pit.Crucible[0].Itemstack = Nuggets(Tin, 9);
        pit.Crucible[0].Itemstack!.Attributes.SetString("origin", "original");
        var inventory = Slot(Nuggets(Copper, 30));

        pit.Deposit(Batch(30), inventory);

        Assert.Equal(30, pit.Crucible[0].StackSize);
        Assert.Equal("game:nugget-tin", inventory.Itemstack!.Collectible.Code.ToString());
        Assert.Equal("original", inventory.Itemstack.Attributes.GetString("origin"));
        Assert.Equal(9, inventory.StackSize);
        Assert.Empty(pit.Drops);
    }

    [Theory]
    [InlineData(240, 0)]
    [InlineData(250, 4)]
    [InlineData(256, 10)]
    public void ExcessMetal_OnlyDropsWhatDoesNotFit(int initialCount, int expectedDrop)
    {
        var pit = new AlloyDepositFixture();
        pit.Crucible[0].Itemstack = Nuggets(Copper, 256);
        pit.Crucible[1].Itemstack = Nuggets(Copper, 60);
        var inventory = Slot(Nuggets(Copper, initialCount));

        pit.Deposit(Batch(306), inventory);

        Assert.Equal([256, 50, 0, 0], pit.Crucible.Select(s => s.StackSize));
        Assert.Equal(initialCount + 10 - expectedDrop, inventory.StackSize);
        if (expectedDrop == 0) Assert.Empty(pit.Drops);
        else Assert.Equal(expectedDrop, Assert.Single(pit.Drops).StackSize);
    }

    [Fact]
    public void NearbyStorage_SuppliesMetalButNeverReceivesDisplacedItems()
    {
        var pit = new AlloyDepositFixture();
        pit.Crucible[0].Itemstack = Nuggets(Tin, 15);
        var chest = new BlockEntityGenericTypedContainer();
        var chestSlot = Slot(Nuggets(Copper, 20));
        var dirty = new HashSet<BlockEntityContainer>();
        var packet = Batch(20);
        packet.IncludeNearby = true;

        ServerInventoryExecutor.ApplyAlloyDeposit(null!, null!, pit.Planner, packet, pit.Crucible, pit.Fuel,
            [(chestSlot, chest)], dirty, pit.Drops.Add);

        Assert.True(chestSlot.Empty);
        Assert.Contains(chest, dirty);
        Assert.Equal(20, pit.Crucible[0].StackSize);
        var dropped = Assert.Single(pit.Drops);
        Assert.Equal("game:nugget-tin", dropped.Collectible.Code.ToString());
        Assert.Equal(15, dropped.StackSize);
    }

    [Fact]
    public void ReplacingFuel_ReturnsPreviousFuelWithoutTouchingMetals()
    {
        var pit = new AlloyDepositFixture();
        pit.Crucible[0].Itemstack = Nuggets(Tin, 20);
        var firewood = new Item(40) { Code = new AssetLocation("game:firewood"), MaxStackSize = 32 };
        var charcoal = new Item(41) { Code = new AssetLocation("game:charcoal"), MaxStackSize = 64 };
        pit.Fuel.Itemstack = new ItemStack(firewood, 3);
        var inventory = Slot(new ItemStack(charcoal, 8));

        pit.Deposit(new AlloyDepositPacket
        {
            DepositFuel = true, FuelItemCode = "game:charcoal", FuelPiecesNeeded = 8
        }, inventory);

        Assert.Equal(20, pit.Crucible[0].StackSize);
        Assert.Equal(8, pit.Fuel.StackSize);
        Assert.Equal("game:firewood", inventory.Itemstack!.Collectible.Code.ToString());
        Assert.Equal(3, inventory.StackSize);
        Assert.Empty(pit.Drops);
    }
}
