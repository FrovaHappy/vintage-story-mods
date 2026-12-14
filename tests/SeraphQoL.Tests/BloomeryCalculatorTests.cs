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
    public void AreEquivalent_AcceptsDifferentOresWithSameOutputAndRatio()
    {
        Assert.True(BloomeryCalculatorLogic.AreEquivalent(Quartz, Quartz));
        Assert.True(BloomeryCalculatorLogic.AreEquivalent(Quartz, ClearQuartz));
        Assert.False(BloomeryCalculatorLogic.AreEquivalent(Quartz, OtherGlassOre));
    }

    [Fact]
    public void AreEquivalent_UsesRatioPerUnitOfOutput()
    {
        BloomeryMaterial halfRatio = ClearQuartz with { OutputStackSize = 1, EffectiveRatio = 2 };
        Assert.True(BloomeryCalculatorLogic.AreEquivalent(Quartz, halfRatio));
    }

    [Fact]
    public void AreEquivalent_RejectsDifferentOutputFuelOrMergeMode()
    {
        Assert.False(BloomeryCalculatorLogic.AreEquivalent(Quartz, Iron));
        Assert.False(BloomeryCalculatorLogic.AreEquivalent(Quartz, Charcoal));
        Assert.False(BloomeryCalculatorLogic.AreEquivalent(Quartz, ClearQuartz with { MergeUnits = true }));
        Assert.False(BloomeryCalculatorLogic.AreEquivalent(Quartz, Quartz with { Code = string.Empty }));
        Assert.False(BloomeryCalculatorLogic.AreEquivalent(Quartz, ClearQuartz with { OutputCode = null }));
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

    [Fact]
    public void ValidateOpen_AllowsBurningWithPolicyOptions()
    {
        var burning = new BloomeryOpenState(true, true, true, 3, true, false);
        Assert.Equal(BloomeryRejection.NotPrepared, BloomeryInteractionGuard.ValidateOpen(burning));
        Assert.Equal(BloomeryRejection.None,
            BloomeryInteractionGuard.ValidateOpen(burning with { AllowMenuWhileBurning = true }));
        Assert.Equal(BloomeryRejection.None,
            BloomeryInteractionGuard.ValidateOpen(burning with { AllowEarlyExtinguish = true }));

        var withOutput = burning with { HasOutput = true, AllowMenuWhileBurning = true, AllowEarlyExtinguish = true };
        Assert.Equal(BloomeryRejection.NotPrepared, BloomeryInteractionGuard.ValidateOpen(withOutput));
    }

    [Fact]
    public void ValidateExtinguish_ChecksEveryCondition()
    {
        var valid = new BloomeryExtinguishState(true, true, true, true, 3, true, false);
        Assert.Equal(BloomeryRejection.None, BloomeryInteractionGuard.ValidateExtinguish(valid));
        Assert.Equal(BloomeryRejection.FeatureDisabled,
            BloomeryInteractionGuard.ValidateExtinguish(valid with { FeatureEnabled = false }));
        Assert.Equal(BloomeryRejection.ExtinguishDisabled,
            BloomeryInteractionGuard.ValidateExtinguish(valid with { AllowEarlyExtinguish = false }));
        Assert.Equal(BloomeryRejection.BlockMissing,
            BloomeryInteractionGuard.ValidateExtinguish(valid with { BlockFound = false }));
        Assert.Equal(BloomeryRejection.OutOfRange,
            BloomeryInteractionGuard.ValidateExtinguish(valid with { Distance = 7.0 }));
        Assert.Equal(BloomeryRejection.NotPrepared,
            BloomeryInteractionGuard.ValidateExtinguish(valid with { IsBurning = false }));
        Assert.Equal(BloomeryRejection.NotPrepared,
            BloomeryInteractionGuard.ValidateExtinguish(valid with { HasOutput = true }));
        Assert.Equal(BloomeryRejection.Unsupported,
            BloomeryInteractionGuard.ValidateExtinguish(valid with { InventorySupported = false }));
    }
}
