using SeraphQoL.Bloomery;
using Xunit;

namespace SeraphQoL.Tests;

public sealed class BloomeryHeatTests
{
    [Fact]
    public void IsPreparationStage_RequiresNotBurningAndNoOutput()
    {
        Assert.True(BloomeryCalculatorLogic.IsPreparationStage(false, false));
        Assert.False(BloomeryCalculatorLogic.IsPreparationStage(true, false));
        Assert.False(BloomeryCalculatorLogic.IsPreparationStage(false, true));
        Assert.False(BloomeryCalculatorLogic.IsPreparationStage(true, true));
    }

    [Fact]
    public void EvaluateHeatStatus_CoversAllPreparationStates()
    {
        Assert.Equal(BloomeryHeatStatus.NotPrepared,
            BloomeryCalculatorLogic.EvaluateHeatStatus(true, false, 8, 2, 4, true));
        Assert.Equal(BloomeryHeatStatus.NotPrepared,
            BloomeryCalculatorLogic.EvaluateHeatStatus(false, true, 8, 2, 4, true));
        Assert.Equal(BloomeryHeatStatus.Empty,
            BloomeryCalculatorLogic.EvaluateHeatStatus(false, false, 0, 2, 4, true));
        Assert.Equal(BloomeryHeatStatus.Empty,
            BloomeryCalculatorLogic.EvaluateHeatStatus(false, false, 8, 0, 4, true));
        Assert.Equal(BloomeryHeatStatus.NotEnoughFuel,
            BloomeryCalculatorLogic.EvaluateHeatStatus(false, false, 20, 4, 4, true));
        Assert.Equal(BloomeryHeatStatus.MissingChimney,
            BloomeryCalculatorLogic.EvaluateHeatStatus(false, false, 8, 2, 4, false));
        Assert.Equal(BloomeryHeatStatus.Ready,
            BloomeryCalculatorLogic.EvaluateHeatStatus(false, false, 8, 2, 4, true));
        Assert.Equal(BloomeryHeatStatus.Ready,
            BloomeryCalculatorLogic.EvaluateHeatStatus(false, false, 4, 6, 4, true));
    }

    [Fact]
    public void EvaluateHeatStatus_UsesCombinedFuelFromBothSlots()
    {
        Assert.Equal(BloomeryHeatStatus.Ready,
            BloomeryCalculatorLogic.EvaluateHeatStatus(false, false, 8, 1, 4, true, secondaryFuelCount: 1));
        Assert.Equal(BloomeryHeatStatus.NotEnoughFuel,
            BloomeryCalculatorLogic.EvaluateHeatStatus(false, false, 8, 1, 4, true, secondaryFuelCount: 0));
        Assert.Equal(BloomeryHeatStatus.Empty,
            BloomeryCalculatorLogic.EvaluateHeatStatus(false, false, 8, 0, 4, true, secondaryFuelCount: 0));
    }

    [Fact]
    public void IgnitionThreshold_IsOneSecondWhenFastEnabled()
    {
        Assert.Equal(1f, BloomeryCalculatorLogic.IgnitionThresholdSeconds(true));
        Assert.Equal(4f, BloomeryCalculatorLogic.IgnitionThresholdSeconds(false));
    }

    [Fact]
    public void BurningProgressPercent_ClampsToRange()
    {
        Assert.Equal(0, BloomeryCalculatorLogic.BurningProgressPercent(1.0, 1.0, 1.0 + 5.0 / 12.0));
        Assert.Equal(50, BloomeryCalculatorLogic.BurningProgressPercent(1.0 + 5.0 / 24.0, 1.0, 1.0 + 5.0 / 12.0));
        Assert.Equal(100, BloomeryCalculatorLogic.BurningProgressPercent(3.0, 1.0, 1.0 + 5.0 / 12.0));
        Assert.Equal(0, BloomeryCalculatorLogic.BurningProgressPercent(1.0, 2.0, 2.0));
    }
}
