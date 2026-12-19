using Vintagestory.API.Common;
using Xunit;

namespace Comerciantes.Tests;

public sealed class TradeDeliveryTests
{
    [Fact]
    public void EntireShipmentMustFitBeforeAnySlotChanges()
    {
        var original = new ItemStack(new TestItem("game:gear-rusty"), 3);
        var slot = new DummySlot(original);
        var plan = new TradeDelivery([slot]);
        Assert.False(plan.Debit(4));
        Assert.Equal(3, slot.StackSize);
        plan = new TradeDelivery([slot]);
        Assert.True(plan.Debit(3));
        Assert.False(plan.Put(new ItemStack(new TestItem("game:tool", 1)), 2));
        Assert.Same(original, slot.Itemstack);
    }

    [Fact]
    public void CallbackFailureRestoresDeliveryEscrowAndMarket()
    {
        var escrow = new DummySlot(new ItemStack(new TestItem("game:ore"), 7));
        var bag = new DummySlot(new ItemStack(new TestItem("game:gear-rusty"), 5));
        var plan = new TradeDelivery([bag]);
        Assert.True(plan.Remove(escrow, 5));
        Assert.True(plan.Debit(3));
        int stock = 1;
        Assert.False(plan.Commit(() => { stock--; throw new InvalidOperationException(); }, () => stock++));
        Assert.Equal(1, stock);
        Assert.Equal(7, escrow.StackSize);
        Assert.Equal(5, bag.StackSize);
    }

    [Fact]
    public void ReservesSpaceAcrossLinesAndRejectsChangedInventory()
    {
        var gear = new ItemStack(new TestItem("game:gear-rusty"), 63);
        var bag = new DummySlot(gear);
        var plan = new TradeDelivery([bag]);
        Assert.True(plan.Put(gear, 1));
        Assert.False(plan.Put(gear, 1));
        plan = new TradeDelivery([bag]);
        Assert.True(plan.Debit(2));
        bag.Itemstack!.StackSize--;
        Assert.False(plan.Commit(() => throw new Exception(), () => throw new Exception()));
        Assert.Equal(62, bag.StackSize);
    }
}
