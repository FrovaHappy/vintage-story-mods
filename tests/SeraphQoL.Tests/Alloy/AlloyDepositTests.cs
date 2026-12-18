using SeraphQoL.Alloy;
using SeraphQoL.Network;
using Xunit;
using static SeraphQoL.Tests.AlloyDepositFixture;

namespace SeraphQoL.Tests;

public sealed class AlloyDepositTests
{
    [Fact]
    public void TinBronze1700_SplitsCopperAndLeavesFourthSlotFree()
    {
        var pit = new AlloyDepositFixture();
        var copper = Slot(Nuggets(Copper, 200));
        var moreCopper = Slot(Nuggets(Copper, 120));
        var tin = Slot(Nuggets(Tin, 50));

        var plan = AlloyCalculatorLogic.CalculateBatchPlan(
            AlloyRecipes.TinBronzeRecipe, [0.90, 0.10], targetUnits: 1700, crucibleContents: [],
            availableItems:
            [
                new("game:nugget-copper", "Copper", Copper, 5, 1084, copper.StackSize + moreCopper.StackSize),
                new("game:nugget-tin", "Tin", Tin, 5, 232, tin.StackSize)
            ], unitsPerNugget: 5);

        var request = AlloyDepositPacket.FromPlan(plan, hasCrucibleItems: false);
        pit.Deposit(PacketCodec.RoundTrip(request), copper, moreCopper, tin);

        Assert.Equal([256, 50, 34, 0], pit.Crucible.Select(s => s.StackSize));
        Assert.Equal("game:nugget-copper", pit.Crucible[1].Itemstack!.Collectible.Code.ToString());
        Assert.Equal("game:nugget-tin", pit.Crucible[2].Itemstack!.Collectible.Code.ToString());
        Assert.True(copper.Empty);
        Assert.Equal(14, moreCopper.StackSize);
        Assert.Equal(16, tin.StackSize);
        Assert.Empty(pit.Drops);
    }

    [Fact]
    public void OversizedSource_IsSplitAtTheItemLimitEvenInHighCapacitySlots()
    {
        var pit = new AlloyDepositFixture();
        var copper = Slot(Nuggets(Copper, 320));

        pit.Deposit(Batch(306), copper);

        Assert.Equal([256, 50, 0, 0], pit.Crucible.Select(s => s.StackSize));
        Assert.Equal(14, copper.StackSize);
    }

    [Fact]
    public void SlotLimitBelowItemLimit_RejectsBatchOnePieceOverCapacity()
    {
        var pit = new AlloyDepositFixture();
        foreach (var slot in pit.Crucible) slot.MaxSlotStackSize = 50;
        var copper = Slot(Nuggets(Copper, 240));

        pit.Deposit(Batch(201), copper);

        Assert.All(pit.Crucible, slot => Assert.True(slot.Empty));
        Assert.Equal(240, copper.StackSize);
        Assert.Empty(pit.Drops);

        pit.Deposit(Batch(200), copper);
        Assert.All(pit.Crucible, slot => Assert.Equal(50, slot.StackSize));
        Assert.Equal(40, copper.StackSize);
    }

    [Fact]
    public void ExistingStackInLastSlot_IsToppedUpBeforeUsingEmptySlots()
    {
        var pit = new AlloyDepositFixture();
        pit.Crucible[3].Itemstack = Nuggets(Copper, 240);
        var packet = Batch(306, 34);
        packet.MetalItemsNeeded[0] = 66;
        var copper = Slot(Nuggets(Copper, 100));

        pit.Deposit(packet, copper, Slot(Nuggets(Tin, 34)));
        pit.Deposit(packet, copper);

        Assert.Equal([50, 34, 0, 256], pit.Crucible.Select(s => s.StackSize));
        Assert.Equal(34, copper.StackSize);
        Assert.Empty(pit.Drops);
    }

    [Fact]
    public void OlderRequestWithoutTotals_AddsDeficitWithoutRemovingExistingMetal()
    {
        var pit = new AlloyDepositFixture();
        pit.Crucible[0].Itemstack = Nuggets(Copper, 200);
        var packet = Batch(10);
        packet.MetalMaxItemsAllowed.Clear();

        pit.Deposit(packet, Slot(Nuggets(Copper, 10)));

        Assert.Equal(210, pit.Crucible[0].StackSize);
        Assert.Empty(pit.Drops);
    }

    [Theory]
    [InlineData("")]
    [InlineData(" ")]
    [InlineData("GAME:INGOT-COPPER")]
    public void MalformedRecipe_DoesNotClearCrucible(string invalidCode)
    {
        var pit = new AlloyDepositFixture();
        pit.Crucible[0].Itemstack = Nuggets(Tin, 10);
        var packet = Batch(20, 5);
        packet.MetalCodes[1] = invalidCode;

        pit.Deposit(packet);

        Assert.Equal(10, pit.Crucible[0].StackSize);
        Assert.Empty(pit.Drops);
    }
}
