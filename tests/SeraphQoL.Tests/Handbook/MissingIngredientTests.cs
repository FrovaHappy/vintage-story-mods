using SeraphQoL.Handbook;
using Xunit;
using static SeraphQoL.Tests.HandbookRecipes;

namespace SeraphQoL.Tests;

public sealed class MissingIngredientTests
{
    [Fact]
    public void FindMissingIngredientIndices_ReturnsEmptyWhenAllIngredientsAvailable()
    {
        var grid = new CraftingItemInfo?[9];
        var sources = new CraftingItemInfo?[]
        {
            Item("game:plank-oak", 4)
        };

        var recipe = new CraftingRecipeSpec(
            Width: 2,
            Height: 2,
            Shapeless: false,
            Ingredients:
            [
                Exact("game:plank-oak"), Exact("game:plank-oak"),
                Exact("game:plank-oak"), Exact("game:plank-oak")
            ],
            MatchesCurrentGrid: false);

        IReadOnlyList<int> missing = CraftingFillPlanner.FindMissingIngredientIndices(grid, sources, recipe);

        Assert.Empty(missing);
    }

    [Fact]
    public void FindMissingIngredientIndices_MarksOnlyDeficientSlotsAcrossCumulativeInventory()
    {
        var grid = new CraftingItemInfo?[9];
        var sources = new CraftingItemInfo?[]
        {
            Item("game:plank-oak", 2)
        };

        var recipe = new CraftingRecipeSpec(
            Width: 2,
            Height: 2,
            Shapeless: false,
            Ingredients:
            [
                Exact("game:plank-oak"), Exact("game:plank-oak"),
                Exact("game:plank-oak"), Exact("game:plank-oak")
            ],
            MatchesCurrentGrid: false);

        IReadOnlyList<int> missing = CraftingFillPlanner.FindMissingIngredientIndices(grid, sources, recipe);

        Assert.Equal([2, 3], missing);
    }

    [Fact]
    public void FindMissingIngredientIndices_AccountsForAlignedGridItemsAndToolDurability()
    {
        // 1x2 recipe aligned at bottom-right (slots 5 and 8): slot 5 already has valid log
        var grid = new CraftingItemInfo?[9];
        grid[5] = Item("game:log-oak", 1);

        var sources = new CraftingItemInfo?[]
        {
            Item("game:saw-copper", stackSize: 1, maxStackSize: 1, remainingDurability: 1) // too broken for cost 3
        };

        var recipe = new CraftingRecipeSpec(
            Width: 1,
            Height: 2,
            Shapeless: false,
            Ingredients:
            [
                Exact("game:log-oak"),
                Tool("saw-*", c => c.StartsWith("game:saw-", StringComparison.Ordinal), durabilityCost: 3)
            ],
            MatchesCurrentGrid: false);

        IReadOnlyList<int> missing = CraftingFillPlanner.FindMissingIngredientIndices(grid, sources, recipe);

        Assert.Equal([1], missing);
    }

    [Fact]
    public void FindMissingIngredientIndices_HandlesSingleSlotQuantityDeficit()
    {
        var grid = new CraftingItemInfo?[9];
        grid[0] = Item("game:drygrass", 2);
        var sources = new CraftingItemInfo?[]
        {
            Item("game:drygrass", 1)
        };

        var recipe = new CraftingRecipeSpec(
            Width: 1,
            Height: 1,
            Shapeless: false,
            Ingredients: [Exact("game:drygrass", qty: 4)],
            MatchesCurrentGrid: false);

        IReadOnlyList<int> missing = CraftingFillPlanner.FindMissingIngredientIndices(grid, sources, recipe);

        Assert.Equal([0], missing);
    }
}
