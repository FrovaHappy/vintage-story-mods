using SeraphQoL.Bloomery;
using Xunit;

namespace SeraphQoL.Tests;

public sealed class BloomeryCapacityTests
{
    [Theory]
    [InlineData(0, 6)]
    [InlineData(1, 6)]
    [InlineData(2, 12)]
    [InlineData(4, 24)]
    [InlineData(99, 24)]
    public void FuelCapacity_ScalesWithClampedMultiplier(int multiplier, int capacity)
    {
        Assert.Equal(capacity, BloomeryCalculatorLogic.FuelCapacity(multiplier));
    }

    [Fact]
    public void OreCapacity_UsesEffectiveRatioAndMultiplier()
    {
        Assert.Equal(24, BloomeryCalculatorLogic.OreCapacity(4, 1));
        Assert.Equal(48, BloomeryCalculatorLogic.OreCapacity(4, 2));
        Assert.Equal(6, BloomeryCalculatorLogic.OreCapacity(1, 1));
    }

    [Fact]
    public void Slots_FollowMixedFuelAndOreSlotConstants()
    {
        Assert.Equal(3, BloomeryCalculatorLogic.OreSlotCount);
        Assert.Equal(2, BloomeryCalculatorLogic.FuelSlotCount(mixedFuelEnabled: true));
        Assert.Equal(1, BloomeryCalculatorLogic.FuelSlotCount(mixedFuelEnabled: false));
    }

    [Fact]
    public void TotalFuelCount_SumsBothSlots()
    {
        Assert.Equal(5, BloomeryCalculatorLogic.TotalFuelCount(3, 2));
        Assert.Equal(3, BloomeryCalculatorLogic.TotalFuelCount(3));
        Assert.Equal(0, BloomeryCalculatorLogic.TotalFuelCount(-2, 0));
    }
}
