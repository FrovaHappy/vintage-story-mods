using SeraphQoL.Bloomery;
using Xunit;

namespace SeraphQoL.Tests;

public sealed class BloomeryCalculatorTests
{
    private static BloomeryMaterial Quartz => new(
        Code: "game:ore-quartz",
        DisplayName: "Quartz chunk",
        Kind: BloomeryMaterialKind.Ore,
        OutputCode: "game:glass-plain",
        OutputStackSize: 2,
        EffectiveRatio: 4,
        MergeUnits: false,
        AvailableCount: 32);

    private static BloomeryMaterial ClearQuartz => new(
        Code: "game:clearquartz",
        DisplayName: "Clear quartz",
        Kind: BloomeryMaterialKind.Ore,
        OutputCode: "game:glass-plain",
        OutputStackSize: 2,
        EffectiveRatio: 4,
        MergeUnits: false,
        AvailableCount: 8);

    private static BloomeryMaterial OtherGlassOre => new(
        Code: "game:ore-quartz-other",
        DisplayName: "Other glass ore",
        Kind: BloomeryMaterialKind.Ore,
        OutputCode: "game:glass-plain",
        OutputStackSize: 2,
        EffectiveRatio: 8,
        MergeUnits: false,
        AvailableCount: 8);

    private static BloomeryMaterial Iron => new(
        Code: "game:ore-hematite",
        DisplayName: "Hematite",
        Kind: BloomeryMaterialKind.Ore,
        OutputCode: "game:ingot-iron",
        OutputStackSize: 1,
        EffectiveRatio: 1,
        MergeUnits: false,
        AvailableCount: 8);

    private static BloomeryMaterial Charcoal => new(
        Code: "game:charcoal",
        DisplayName: "Charcoal",
        Kind: BloomeryMaterialKind.Fuel,
        OutputCode: null,
        OutputStackSize: 0,
        EffectiveRatio: 1,
        MergeUnits: false,
        AvailableCount: 64);

    [Fact]
    public void FuelCapacity_ScalesWithMultiplier()
    {
        Assert.Equal(6, BloomeryCalculatorLogic.FuelCapacity(1));
        Assert.Equal(12, BloomeryCalculatorLogic.FuelCapacity(2));
        Assert.Equal(24, BloomeryCalculatorLogic.FuelCapacity(4));
        Assert.Equal(6, BloomeryCalculatorLogic.FuelCapacity(0));
        Assert.Equal(24, BloomeryCalculatorLogic.FuelCapacity(99));
    }

    [Fact]
    public void OreCapacity_UsesEffectiveRatioAndMultiplier()
    {
        Assert.Equal(24, BloomeryCalculatorLogic.OreCapacity(4, 1));
        Assert.Equal(48, BloomeryCalculatorLogic.OreCapacity(4, 2));
        Assert.Equal(6, BloomeryCalculatorLogic.OreCapacity(1, 1));
    }

    [Fact]
    public void FuelCapacity_DoesNotDependOnOre()
    {
        Assert.Equal(6, BloomeryCalculatorLogic.FuelCapacity(1));
        Assert.Equal(12, BloomeryCalculatorLogic.FuelCapacity(2));
        Assert.Equal(24, BloomeryCalculatorLogic.FuelCapacity(4));
    }

    [Fact]
    public void ValidateOpen_RejectsInvalidStates()
    {
        var valid = new BloomeryOpenState(true, true, true, 3, false, false);
        Assert.Equal(BloomeryRejection.None, BloomeryInteractionGuard.ValidateOpen(valid));

        Assert.Equal(BloomeryRejection.FeatureDisabled,
            BloomeryInteractionGuard.ValidateOpen(valid with { FeatureEnabled = false }));
        Assert.Equal(BloomeryRejection.BlockMissing,
            BloomeryInteractionGuard.ValidateOpen(valid with { BlockFound = false }));
        Assert.Equal(BloomeryRejection.OutOfRange,
            BloomeryInteractionGuard.ValidateOpen(valid with { Distance = 6.1 }));
        Assert.Equal(BloomeryRejection.NotPrepared,
            BloomeryInteractionGuard.ValidateOpen(valid with { IsBurning = true }));
        Assert.Equal(BloomeryRejection.Unsupported,
            BloomeryInteractionGuard.ValidateOpen(valid with { InventorySupported = false }));
    }

    [Fact]
    public void AreEquivalent_AcceptsQuartzAndClearQuartz()
    {
        Assert.True(BloomeryCalculatorLogic.AreEquivalent(Quartz, ClearQuartz));
        Assert.True(BloomeryCalculatorLogic.AreEquivalent(ClearQuartz, Quartz));
    }

    [Fact]
    public void AreEquivalent_UsesRatioPerUnitOfOutput()
    {
        // Ratio 2 con 1 de salida equivale a ratio 4 con 2 de salida (mismo vidrio por mineral).
        var halfRatio = ClearQuartz with { OutputStackSize = 1, EffectiveRatio = 2 };
        Assert.True(BloomeryCalculatorLogic.AreEquivalent(Quartz, halfRatio));
        Assert.False(BloomeryCalculatorLogic.AreEquivalent(Quartz, OtherGlassOre));
    }

    [Fact]
    public void AreEquivalent_RejectsDifferentOutputFuelOrMergeMode()
    {
        Assert.False(BloomeryCalculatorLogic.AreEquivalent(Quartz, Iron));
        Assert.False(BloomeryCalculatorLogic.AreEquivalent(Quartz, Charcoal));
        Assert.False(BloomeryCalculatorLogic.AreEquivalent(Quartz, ClearQuartz with { MergeUnits = true }));
    }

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
}
