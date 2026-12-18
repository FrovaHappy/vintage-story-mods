using SeraphQoL.Bloomery;
using Xunit;

namespace SeraphQoL.Tests;

public sealed class BloomeryMaterialTests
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
}
