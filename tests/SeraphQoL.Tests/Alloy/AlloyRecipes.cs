using SeraphQoL.Alloy;

namespace SeraphQoL.Tests;

internal static class AlloyRecipes
{
    internal static AlloyRecipeSpec TinBronzeRecipe => new(
        OutputCode: "game:ingot-tinbronze",
        OutputName: "Tin bronze",
        Ingredients:
        [
            new AlloyIngredientSpec("game:ingot-copper", "copper", 0.88, 0.92),
            new AlloyIngredientSpec("game:ingot-tin", "tin", 0.08, 0.12)
        ]);

    internal static AlloyRecipeSpec PureCopperRecipe => new(
        OutputCode: "game:ingot-copper",
        OutputName: "Copper",
        Ingredients:
        [
            new AlloyIngredientSpec("game:ingot-copper", "copper", 1.0, 1.0)
        ]);
}
