using SeraphQoL.Alloy;
using static SeraphQoL.Tests.AlloyRecipes;
using Xunit;

namespace SeraphQoL.Tests;

public sealed class AlloyRatioTests
{
    [Fact]
    public void BuildDefaultPercentages_UsesMidpointsSummingToOne()
    {
        double[] pcts = AlloyCalculatorLogic.BuildDefaultPercentages(TinBronzeRecipe);

        Assert.Equal(2, pcts.Length);
        Assert.Equal(1.0, pcts.Sum(), 5);
        Assert.InRange(pcts[0], 0.88, 0.92);
        Assert.InRange(pcts[1], 0.08, 0.12);
    }

    [Fact]
    public void AdjustIngredientPercentage_ClampsAndRedistributesRemainderWithinBounds()
    {
        double[] initial = [0.90, 0.10];

        double[] updated = AlloyCalculatorLogic.AdjustIngredientPercentage(TinBronzeRecipe, initial, editedIndex: 0, targetRatio: 0.95);

        Assert.Equal(0.92, updated[0], 4);
        Assert.Equal(0.08, updated[1], 4);
        Assert.Equal(1.0, updated.Sum(), 4);
    }

    [Fact]
    public void FindNextWasteFreeUnits_FindsExactIntegerIngotSteps()
    {
        // At 90/10, 100u = 90u (18 nuggets) + 10u (2 nuggets), 200u = 180 + 20, etc.
        int up = AlloyCalculatorLogic.FindNextWasteFreeUnits(TinBronzeRecipe, [0.90, 0.10], currentUnits: 100, direction: 1, unitsPerNugget: 5);
        int down = AlloyCalculatorLogic.FindNextWasteFreeUnits(TinBronzeRecipe, [0.90, 0.10], currentUnits: 200, direction: -1, unitsPerNugget: 5);

        Assert.Equal(200, up);
        Assert.Equal(100, down);
    }

    [Fact]
    public void FindNextWasteFreeUnits_AppliesStepMultipliers5_10_100()
    {
        int x5Alloy = AlloyCalculatorLogic.FindNextWasteFreeUnits(TinBronzeRecipe, [0.90, 0.10], currentUnits: 100, direction: 1, unitsPerNugget: 5, stepCount: 5);
        int x10Alloy = AlloyCalculatorLogic.FindNextWasteFreeUnits(TinBronzeRecipe, [0.90, 0.10], currentUnits: 100, direction: 1, unitsPerNugget: 5, stepCount: 10);
        int x100Alloy = AlloyCalculatorLogic.FindNextWasteFreeUnits(TinBronzeRecipe, [0.90, 0.10], currentUnits: 100, direction: 1, unitsPerNugget: 5, stepCount: 100);

        Assert.Equal(600, x5Alloy);
        Assert.Equal(1100, x10Alloy);
        Assert.Equal(AlloyCalculatorLogic.MaxTargetUnits, x100Alloy);

        int x5Pure = AlloyCalculatorLogic.FindNextWasteFreeUnits(PureCopperRecipe, [1.0], currentUnits: 100, direction: 1, unitsPerNugget: 5, stepCount: 5);
        int x10Pure = AlloyCalculatorLogic.FindNextWasteFreeUnits(PureCopperRecipe, [1.0], currentUnits: 100, direction: 1, unitsPerNugget: 5, stepCount: 10);
        int x100Pure = AlloyCalculatorLogic.FindNextWasteFreeUnits(PureCopperRecipe, [1.0], currentUnits: 100, direction: 1, unitsPerNugget: 5, stepCount: 100);

        Assert.Equal(125, x5Pure);
        Assert.Equal(150, x10Pure);
        Assert.Equal(600, x100Pure);
    }
}
