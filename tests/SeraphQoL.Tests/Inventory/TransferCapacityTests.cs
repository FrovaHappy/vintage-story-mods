using SeraphQoL.Inventory;
using Xunit;

namespace SeraphQoL.Tests;

public sealed class TransferCapacityTests
{
    [Theory]
    [InlineData(50, 64, 999999, 30, 14)]
    [InlineData(64, 64, 999999, 16, 0)]
    [InlineData(0, 16, 999999, 20, 16)]
    [InlineData(8, 256, 10, 306, 2)]
    [InlineData(0, 256, 16, 1, 1)]
    [InlineData(20, 256, 16, 20, 0)]
    public void Transfer_RespectsItemSlotAndSourceLimits(int occupied, int itemMax, int slotMax, int available, int expected)
    {
        Assert.Equal(expected, TransferCapacity.CappedAmount(occupied, itemMax, slotMax, available));
    }
}
