using SeraphQoL.Handbook;
using Xunit;
using static SeraphQoL.Tests.HandbookRecipes;

namespace SeraphQoL.Tests;

public sealed class CraftingFillPlannerTests
{
    [Fact]
    public void CraftingFillPlanner_Shaped2x2_PreservesAlignedItemAndFillsRest()
    {
        // Asymmetric 2x2 recipe; grid has plank in slot 8 -> unique alignment is bottom-right (slots 4, 5, 7, 8)
        var grid = new CraftingItemInfo?[9];
        grid[8] = Item("game:plank-oak", 1);

        var sources = new CraftingItemInfo?[]
        {
            Item("game:stick", 10),
            Item("game:plank-oak", 10)
        };

        var recipe = new CraftingRecipeSpec(
            Width: 2,
            Height: 2,
            Shapeless: false,
            Ingredients:
            [
                Exact("game:stick"), Exact("game:stick"),
                Exact("game:stick"), Exact("game:plank-oak")
            ],
            MatchesCurrentGrid: false);

        CraftingFillPlan plan = CraftingFillPlanner.BuildPlan(grid, sources, [recipe], fillMax: false);

        Assert.True(plan.Success);
        Assert.Empty(plan.SlotsToClear);
        Assert.Equal(3, plan.Transfers.Count);
        Assert.Contains(plan.Transfers, t => t.TargetGridIndex == 4 && t.Quantity == 1);
        Assert.Contains(plan.Transfers, t => t.TargetGridIndex == 5 && t.Quantity == 1);
        Assert.Contains(plan.Transfers, t => t.TargetGridIndex == 7 && t.Quantity == 1);
    }

    [Fact]
    public void CraftingFillPlanner_ClearsIncompatibleGridItems_AndFillsMax()
    {
        var grid = new CraftingItemInfo?[9];
        grid[0] = Item("game:stone-granite", 2);

        var sources = new CraftingItemInfo?[]
        {
            Item("game:stick", 7)
        };

        var recipe = new CraftingRecipeSpec(
            Width: 1,
            Height: 2,
            Shapeless: false,
            Ingredients:
            [
                Exact("game:stick"),
                Exact("game:stick")
            ],
            MatchesCurrentGrid: false);

        CraftingFillPlan plan = CraftingFillPlanner.BuildPlan(grid, sources, [recipe], fillMax: true);

        Assert.True(plan.Success);
        Assert.Equal([0], plan.SlotsToClear);
        // 7 sticks -> 3 crafts of 2 sticks each (3 into slot 0, 3 into slot 3)
        int slot0Total = plan.Transfers.Where(t => t.TargetGridIndex == 0).Sum(t => t.Quantity);
        int slot3Total = plan.Transfers.Where(t => t.TargetGridIndex == 3).Sum(t => t.Quantity);
        Assert.Equal(3, slot0Total);
        Assert.Equal(3, slot3Total);
    }

    [Fact]
    public void CraftingFillPlanner_ShapelessRecipe_ReusesCompatibleAndPullsMissing()
    {
        var grid = new CraftingItemInfo?[9];
        grid[6] = Item("game:flint", 1);
        grid[2] = Item("game:dirt", 1);

        var sources = new CraftingItemInfo?[]
        {
            Item("game:stick", 4)
        };

        var recipe = new CraftingRecipeSpec(
            Width: 2,
            Height: 1,
            Shapeless: true,
            Ingredients:
            [
                Exact("game:flint"),
                Exact("game:stick")
            ],
            MatchesCurrentGrid: false);

        CraftingFillPlan plan = CraftingFillPlanner.BuildPlan(grid, sources, [recipe], fillMax: false);

        Assert.True(plan.Success);
        Assert.Equal([2], plan.SlotsToClear);
        CraftingTransferStep step = Assert.Single(plan.Transfers);
        Assert.Equal(0, step.SourceSlotIndex);
        Assert.Equal(1, step.Quantity);
        Assert.NotEqual(6, step.TargetGridIndex);
    }

    [Fact]
    public void CraftingFillPlanner_ToolRecipe_ChecksDurabilityAndDoesNotConsumeExtraPerMaxCraft()
    {
        var grid = new CraftingItemInfo?[9];
        var sources = new CraftingItemInfo?[]
        {
            Item("game:saw-copper", stackSize: 1, maxStackSize: 1, remainingDurability: 5),
            Item("game:log-oak", stackSize: 5, maxStackSize: 16)
        };

        var recipe = new CraftingRecipeSpec(
            Width: 1,
            Height: 2,
            Shapeless: false,
            Ingredients:
            [
                Tool("saw-*", c => c.StartsWith("game:saw-", StringComparison.Ordinal), durabilityCost: 3),
                Wildcard("log-*", c => c.StartsWith("game:log-", StringComparison.Ordinal), qty: 1)
            ],
            MatchesCurrentGrid: false);

        CraftingFillPlan plan = CraftingFillPlanner.BuildPlan(grid, sources, [recipe], fillMax: true);

        Assert.True(plan.Success);
        Assert.Equal(1, plan.Transfers.Where(t => t.TargetGridIndex == 0).Sum(t => t.Quantity));
        Assert.Equal(5, plan.Transfers.Where(t => t.TargetGridIndex == 3).Sum(t => t.Quantity));
    }

    [Fact]
    public void CraftingFillPlanner_FailsWhenToolLacksRequiredDurability()
    {
        var grid = new CraftingItemInfo?[9];
        var sources = new CraftingItemInfo?[]
        {
            Item("game:saw-copper", stackSize: 1, maxStackSize: 1, remainingDurability: 1),
            Item("game:log-oak", stackSize: 4, maxStackSize: 16)
        };

        var recipe = new CraftingRecipeSpec(
            Width: 1,
            Height: 2,
            Shapeless: false,
            Ingredients:
            [
                Tool("saw-*", c => c.StartsWith("game:saw-", StringComparison.Ordinal), durabilityCost: 3),
                Exact("game:log-oak")
            ],
            MatchesCurrentGrid: false);

        CraftingFillPlan plan = CraftingFillPlanner.BuildPlan(grid, sources, [recipe], fillMax: false);

        Assert.False(plan.Success);
        Assert.Empty(plan.Transfers);
    }

    [Fact]
    public void CraftingFillPlanner_PrefersRecipeMatchingCurrentGrid()
    {
        var grid = new CraftingItemInfo?[9];
        grid[0] = Item("game:plank-oak", 1);

        var sources = new CraftingItemInfo?[]
        {
            Item("game:plank-birch", 4),
            Item("game:plank-oak", 4)
        };

        var birchRecipe = new CraftingRecipeSpec(
            Width: 1,
            Height: 2,
            Shapeless: false,
            Ingredients: [Exact("game:plank-birch"), Exact("game:plank-birch")],
            MatchesCurrentGrid: false);

        var oakRecipe = new CraftingRecipeSpec(
            Width: 1,
            Height: 2,
            Shapeless: false,
            Ingredients: [Exact("game:plank-oak"), Exact("game:plank-oak")],
            MatchesCurrentGrid: true);

        CraftingFillPlan plan = CraftingFillPlanner.BuildPlan(grid, sources, [birchRecipe, oakRecipe], fillMax: false);

        Assert.True(plan.Success);
        Assert.Empty(plan.SlotsToClear);
        CraftingTransferStep transfer = Assert.Single(plan.Transfers);
        Assert.Equal(1, transfer.SourceSlotIndex); // oak source
        Assert.Equal(3, transfer.TargetGridIndex);
        Assert.Equal(1, transfer.Quantity);
    }
}
