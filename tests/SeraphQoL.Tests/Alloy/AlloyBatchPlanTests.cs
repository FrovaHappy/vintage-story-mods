using SeraphQoL.Alloy;
using static SeraphQoL.Tests.AlloyRecipes;
using Xunit;

namespace SeraphQoL.Tests;

public sealed class AlloyBatchPlanTests
{
    [Fact]
    public void CalculateIngredientPlan_ComputesExactNuggetsAccountingForCrucibleContents()
    {
        // Target 200 units Tin Bronze at 90% copper (180u = 36 nuggets), 10% tin (20u = 4 nuggets)
        // Crucible already has 30 copper units -> needs 150u copper = 30 nuggets, 20u tin = 4 nuggets
        var crucible = new List<CrucibleMetalSnapshot>
        {
            new("game:ingot-copper", 30)
        };
        var available = new List<SmeltableMetalItem>
        {
            new("game:nugget-nativecopper", "Native copper nugget", "game:ingot-copper", UnitsPerItem: 5, MeltTempC: 1084, TotalCount: 64),
            new("game:nugget-cassiterite", "Cassiterite nugget", "game:ingot-tin", UnitsPerItem: 5, MeltTempC: 232, TotalCount: 16)
        };

        AlloyBatchPlan plan = AlloyCalculatorLogic.CalculateBatchPlan(
            TinBronzeRecipe,
            percentages: [0.90, 0.10],
            targetUnits: 200,
            crucibleContents: crucible,
            availableItems: available,
            unitsPerNugget: 5);

        Assert.True(plan.IsRatioValid);
        Assert.True(plan.CanFulfillFromInventory);
        Assert.Equal(200, plan.TargetOutputUnits);
        Assert.Equal(1084, plan.RequiredMeltTempC);

        AlloyIngredientNeed copper = plan.Needs[0];
        Assert.Equal(180, copper.TargetUnits);
        Assert.Equal(30, copper.AlreadyInCrucibleUnits);
        Assert.Equal(150, copper.DeficitUnits);
        Assert.Equal(30, copper.ItemsToDeposit);

        AlloyIngredientNeed tin = plan.Needs[1];
        Assert.Equal(20, tin.TargetUnits);
        Assert.Equal(0, tin.AlreadyInCrucibleUnits);
        Assert.Equal(20, tin.DeficitUnits);
        Assert.Equal(4, tin.ItemsToDeposit);
    }

    [Fact]
    public void CalculateBatchPlan_FlagsInsufficientInventory()
    {
        var available = new List<SmeltableMetalItem>
        {
            new("game:nugget-nativecopper", "Copper nugget", "game:ingot-copper", 5, 1084, 10)
        };

        AlloyBatchPlan plan = AlloyCalculatorLogic.CalculateBatchPlan(
            PureCopperRecipe,
            percentages: [1.0],
            targetUnits: 100,
            crucibleContents: [],
            availableItems: available,
            unitsPerNugget: 5);

        Assert.False(plan.CanFulfillFromInventory);
        Assert.Equal(20, plan.Needs[0].ItemsNeededTotal);
        Assert.Equal(10, plan.Needs[0].ItemsToDeposit);
        Assert.Equal(50, plan.Needs[0].MissingUnitsAfterDeposit);
    }
}
