using SeraphQoL.Alloy;
using SeraphQoL.Network;
using Vintagestory.API.Common;
using Xunit;
using static SeraphQoL.Tests.AlloyDepositFixture;

namespace SeraphQoL.Tests;

public sealed class CrucibleCapacityTests
{
    [Theory]
    [InlineData(64, 0, 0, 0, 0)]
    [InlineData(128, 128, 128, 50, 34)]
    [InlineData(256, 256, 50, 34, 0)]
    [InlineData(512, 306, 34, 0, 0)]
    public void TinBronze1700_UsesCurrentStackLimitsOrMovesNothing(int limit, int a, int b, int c, int d)
    {
        var pit = new AlloyDepositFixture();
        var sources = new List<ItemSlot>();
        for (int remaining = 306; remaining > 0; remaining -= limit)
            sources.Add(Slot(Nuggets(Copper, Math.Min(remaining, limit), limit)));
        sources.Add(Slot(Nuggets(Tin, 34, limit)));

        var packet = Batch(306, 34);
        var preview = pit.Planner.Plan(null!, packet, pit.Crucible, sources);
        if (limit == 64) Assert.Null(preview);
        else Assert.Equal(new[] { a, b, c, d }.Count(count => count > 0), preview?.SlotsUsed);
        Assert.All(pit.Crucible, slot => Assert.True(slot.Empty));
        Assert.Equal(340, sources.Sum(slot => slot.StackSize));

        var result = pit.Deposit(packet, sources.ToArray());

        Assert.Equal(limit == 64, result.InsufficientSpace);
        Assert.Equal([a, b, c, d], pit.Crucible.Select(slot => slot.StackSize));
        Assert.Equal(limit == 64 ? 340 : 0, sources.Sum(slot => slot.StackSize));
        Assert.Empty(pit.Drops);
    }

    [Fact]
    public void Preview_ReusesSlotsFreedByCleanupAndTopsUpBeforeOpeningAnotherStack()
    {
        var pit = new AlloyDepositFixture();
        pit.Crucible[0].Itemstack = Nuggets(Tin, 34, 128);
        pit.Crucible[1].Itemstack = Nuggets(Tin, 5, 128);
        pit.Crucible[3].Itemstack = Nuggets(Copper, 100, 128);
        var packet = Batch(306, 34);
        packet.MetalItemsNeeded = [206, 0];
        var copper = Slot(Nuggets(Copper, 206, 128));

        var preview = pit.Planner.Plan(null!, packet, pit.Crucible, [copper]);

        Assert.Equal(4, preview?.SlotsUsed);
        Assert.Equal([34, 5, 0, 100], pit.Crucible.Select(slot => slot.StackSize));
        pit.Deposit(packet, copper);
        Assert.Equal([34, 128, 50, 128], pit.Crucible.Select(slot => slot.StackSize));
        Assert.Equal(5, copper.StackSize);
        Assert.Empty(pit.Drops);
    }

    [Fact]
    public void MissingIngredient_StillNeedsItsOwnSlotInTheCompletedBatch()
    {
        var pit = new AlloyDepositFixture();
        var packet = Batch(256, 1);
        packet.MetalItemsNeeded = [64, 0];
        var copper = Slot(Nuggets(Copper, 64, 64));

        pit.Deposit(packet, copper);

        Assert.Equal(64, copper.StackSize);
        Assert.All(pit.Crucible, slot => Assert.True(slot.Empty));
    }

    [Fact]
    public void MissingMetal_ReservesSpaceUsingTheLiveNuggetLimitWithoutCreatingItems()
    {
        var pit = new AlloyDepositFixture();
        var copper = Nuggets(Copper, 1, 64).Collectible;
        var planner = new CrucibleDepositPlanner([copper]);
        var packet = Batch(306, 34);
        packet.MetalItemsNeeded[0] = 0;
        var tin = Slot(Nuggets(Tin, 34));

        Assert.Null(planner.Plan(null!, packet, pit.Crucible, [tin]));

        copper.MaxStackSize = 128;
        var preview = planner.Plan(null!, packet, pit.Crucible, [tin]);
        Assert.NotNull(preview);
        Assert.Equal(4, preview.SlotsUsed);
        Assert.Equal(34, Assert.Single(preview.Transfers).Count);
        Assert.Equal(34, tin.StackSize);
    }

    [Fact]
    public void DepositAll_WhenMetalDoesNotFit_LeavesPreviousContentsFuelAndSourcesIntact()
    {
        var pit = new AlloyDepositFixture();
        var original = Nuggets(Tin, 9);
        pit.Crucible[0].Itemstack = original;
        pit.Fuel.Itemstack = new ItemStack(new Item(40) { Code = new AssetLocation("game:firewood") }, 3);
        var copper = Slot(Nuggets(Copper, 257, 64));
        var charcoal = Slot(new ItemStack(new Item(41) { Code = new AssetLocation("game:charcoal") }, 8));
        AlloyDepositPacket packet = Batch(257);
        packet.DepositFuel = true;
        packet.FuelItemCode = "game:charcoal";
        packet.FuelPiecesNeeded = 8;

        var result = pit.Deposit(packet, copper, charcoal);

        Assert.True(result.InsufficientSpace);
        Assert.Equal(0, result.MovedItems);
        Assert.Equal(0, result.MovedFuel);
        Assert.Same(original, pit.Crucible[0].Itemstack);
        Assert.Equal(9, original.StackSize);
        Assert.Equal(3, pit.Fuel.StackSize);
        Assert.Equal(257, copper.StackSize);
        Assert.Equal(8, charcoal.StackSize);
        Assert.Empty(pit.Drops);
    }

    [Fact]
    public void IncompatibleCopperStacks_CannotShareSpaceEvenWhenTotalCountFits()
    {
        var pit = new AlloyDepositFixture();
        pit.Crucible[3].Itemstack = Nuggets(Copper, 1, 128);
        pit.Crucible[3].Itemstack!.Attributes.SetString("origin", "separate");
        var copper = Slot(Nuggets(Copper, 305, 128));
        var tin = Slot(Nuggets(Tin, 34, 128));
        var packet = Batch(306, 34);
        packet.MetalItemsNeeded[0] = 305;

        pit.Deposit(packet, copper, tin);

        Assert.Equal([0, 0, 0, 1], pit.Crucible.Select(slot => slot.StackSize));
        Assert.Equal(305, copper.StackSize);
        Assert.Equal(34, tin.StackSize);
    }
}
