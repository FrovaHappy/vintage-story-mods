using SeraphQoL.Network;
using Xunit;
using static SeraphQoL.Tests.PacketCodec;

namespace SeraphQoL.Tests;

public sealed class AlloyPacketTests
{
    [Fact]
    public void Scan_RoundTripsSearchAndItemCounts()
    {
        var scanReq = RoundTrip(new RequestAlloyScanPacket
        {
            FirepitPos = new Vintagestory.API.MathTools.BlockPos(10, 64, -20),
            SearchRadius = 8
        });
        Assert.Equal(10, scanReq.FirepitPos.X);
        Assert.Equal(8, scanReq.SearchRadius);

        var scanRes = RoundTrip(new AlloyScanResultPacket
        {
            FirepitPos = new Vintagestory.API.MathTools.BlockPos(10, 64, -20),
            SearchRadius = 8,
            ItemCodes = ["game:nugget-nativecopper"],
            ItemCounts = [36]
        });
        Assert.Single(scanRes.ItemCodes);
        Assert.Equal(36, scanRes.ItemCounts[0]);
    }

    [Fact]
    public void Deposit_RoundTripsDeficitsLimitsAndMovedCounts()
    {
        var depositReq = RoundTrip(new AlloyDepositPacket
        {
            FirepitPos = new Vintagestory.API.MathTools.BlockPos(10, 64, -20),
            DepositItems = true,
            DepositFuel = true,
            IncludeNearby = true,
            SearchRadius = 8,
            MetalCodes = ["game:ingot-copper", "game:ingot-tin"],
            MetalItemsNeeded = [280, 34],
            MetalMaxItemsAllowed = [306, 34],
            FuelItemCode = "game:charcoal",
            FuelPiecesNeeded = 3
        });
        Assert.True(depositReq.IncludeNearby);
        Assert.Equal(["game:ingot-copper", "game:ingot-tin"], depositReq.MetalCodes);
        Assert.Equal([280, 34], depositReq.MetalItemsNeeded);
        Assert.Equal([306, 34], depositReq.MetalMaxItemsAllowed);
        Assert.Equal(3, depositReq.FuelPiecesNeeded);

        var depositRes = RoundTrip(new AlloyDepositResultPacket
        {
            FirepitPos = new Vintagestory.API.MathTools.BlockPos(10, 64, -20),
            MovedItems = 314,
            MovedFuel = 3
        });
        Assert.Equal(314, depositRes.MovedItems);
        Assert.Equal(3, depositRes.MovedFuel);
        Assert.False(depositRes.InsufficientSpace);
    }

    [Fact]
    public void DepositResult_DistinguishesServerCapacityRejectionFromAnUnchangedBatch()
    {
        var rejection = RoundTrip(new AlloyDepositResultPacket { InsufficientSpace = true });
        Assert.True(rejection.InsufficientSpace);
        Assert.Equal(0, rejection.MovedItems);
        Assert.Equal(0, rejection.MovedFuel);
        Assert.False(RoundTrip(new AlloyDepositResultPacket()).InsufficientSpace);
    }
}
