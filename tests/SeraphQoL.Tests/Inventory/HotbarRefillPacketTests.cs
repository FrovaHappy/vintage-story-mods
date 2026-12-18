using SeraphQoL.Network;
using static SeraphQoL.Tests.PacketCodec;
using Xunit;

namespace SeraphQoL.Tests;

public sealed class HotbarRefillPacketTests
{
    [Fact]
    public void RoundTrip_PreservesSlotsAndExpectedItem()
    {
        var refill = RoundTrip(new HotbarRefillPacket
        {
            HotbarSlotIndex = 2,
            BackpackSlotIndex = 14,
            ExpectedItemCode = "game:pickaxe-copper",
            IsPreventiveToolSwap = true
        });
        Assert.Equal(2, refill.HotbarSlotIndex);
        Assert.Equal(14, refill.BackpackSlotIndex);
        Assert.Equal("game:pickaxe-copper", refill.ExpectedItemCode);
        Assert.True(refill.IsPreventiveToolSwap);
    }
}
