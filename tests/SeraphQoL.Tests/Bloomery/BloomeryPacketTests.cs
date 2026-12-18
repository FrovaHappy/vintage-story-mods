using SeraphQoL.Bloomery;
using SeraphQoL.Network;
using static SeraphQoL.Tests.PacketCodec;
using Xunit;

namespace SeraphQoL.Tests;

public sealed class BloomeryPacketTests
{
    [Fact]
    public void Scan_RoundTripsMaterialAndBurningState()
    {
        var scanRequest = RoundTrip(new RequestBloomeryScanPacket
        {
            Pos = new Vintagestory.API.MathTools.BlockPos(4, 70, -9)
        });
        Assert.Equal(4, scanRequest.Pos.X);

        var scanResult = RoundTrip(new BloomeryScanResultPacket
        {
            Pos = new Vintagestory.API.MathTools.BlockPos(4, 70, -9),
            Valid = true,
            FeatureEnabled = true,
            OreCount = 12,
            OreCode = "game:ore-quartz",
            FuelCount = 3,
            FuelCode = "game:charcoal",
            EffectiveRatio = 4,
            CapacityMultiplier = 2,
            HasChimney = true,
            MessageKey = string.Empty,
            FuelSecondaryCount = 2,
            FuelSecondaryCode = "game:coal",
            IsReadOnly = true,
            BurningStartTotalDays = 12.5,
            BurningUntilTotalDays = 12.9166,
            CanExtinguish = true,
            MixedFuelEnabled = true,
            OreSecondaryCount = 60,
            OreSecondaryCode = "game:ore-medium-hematite-andesite",
            OreTertiaryCount = 15,
            OreTertiaryCode = "game:ore-medium-hematite-granite"
        });
        Assert.True(scanResult.Valid);
        Assert.Equal("game:ore-quartz", scanResult.OreCode);
        Assert.Equal(4, scanResult.EffectiveRatio);
        Assert.Equal(2, scanResult.CapacityMultiplier);
        Assert.Equal(string.Empty, scanResult.MessageKey);
        Assert.Equal(2, scanResult.FuelSecondaryCount);
        Assert.Equal("game:coal", scanResult.FuelSecondaryCode);
        Assert.True(scanResult.IsReadOnly);
        Assert.Equal(12.5, scanResult.BurningStartTotalDays, 3);
        Assert.Equal(12.9166, scanResult.BurningUntilTotalDays, 3);
        Assert.True(scanResult.CanExtinguish);
        Assert.True(scanResult.MixedFuelEnabled);
        Assert.Equal(60, scanResult.OreSecondaryCount);
        Assert.Equal("game:ore-medium-hematite-andesite", scanResult.OreSecondaryCode);
        Assert.Equal(15, scanResult.OreTertiaryCount);
        Assert.Equal("game:ore-medium-hematite-granite", scanResult.OreTertiaryCode);
    }

    [Fact]
    public void Close_RoundTripsPosition()
    {
        var close = RoundTrip(new BloomeryClosePacket
        {
            Pos = new Vintagestory.API.MathTools.BlockPos(4, 70, -9)
        });
        Assert.Equal(-9, close.Pos.Z);
    }

    [Fact]
    public void Extinguish_RoundTripsPosition()
    {
        var extinguish = RoundTrip(new BloomeryExtinguishPacket
        {
            Pos = new Vintagestory.API.MathTools.BlockPos(4, 70, -9)
        });
        Assert.Equal(70, extinguish.Pos.Y);
    }
}
