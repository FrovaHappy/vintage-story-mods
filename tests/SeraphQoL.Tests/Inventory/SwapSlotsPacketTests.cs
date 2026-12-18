using SeraphQoL.Network;
using static SeraphQoL.Tests.PacketCodec;
using Xunit;

namespace SeraphQoL.Tests;

public sealed class SwapSlotsPacketTests
{
    [Fact]
    public void RoundTrip_PreservesSourceAndTarget()
    {
        var swap = RoundTrip(new SwapSlotsPacket
        {
            SourceInventoryClass = "backpack",
            SourceSlotIndex = 7,
            TargetInventoryClass = "hotbar",
            TargetSlotIndex = 10
        });
        Assert.Equal("backpack", swap.SourceInventoryClass);
        Assert.Equal(7, swap.SourceSlotIndex);
        Assert.Equal("hotbar", swap.TargetInventoryClass);
        Assert.Equal(10, swap.TargetSlotIndex);
    }
}
