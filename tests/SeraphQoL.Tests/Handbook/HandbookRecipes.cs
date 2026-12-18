using SeraphQoL.Handbook;

namespace SeraphQoL.Tests;

internal static class HandbookRecipes
{
    internal static CraftingItemInfo Item(
        string code,
        int stackSize = 1,
        int maxStackSize = 64,
        int remainingDurability = 0,
        string? mergeKey = null)
    {
        return new CraftingItemInfo(
            ItemCode: code,
            StackSize: stackSize,
            MaxStackSize: maxStackSize,
            RemainingDurability: remainingDurability,
            MergeKey: mergeKey ?? code);
    }

    internal static CraftingIngredientSpec Exact(string code, int qty = 1) =>
        new(
            Key: code,
            Quantity: qty,
            IsTool: false,
            ToolDurabilityCost: 0,
            Matches: item => string.Equals(item.ItemCode, code, StringComparison.OrdinalIgnoreCase));

    internal static CraftingIngredientSpec Wildcard(string key, Func<string, bool> matcher, int qty = 1) =>
        new(
            Key: key,
            Quantity: qty,
            IsTool: false,
            ToolDurabilityCost: 0,
            Matches: item => matcher(item.ItemCode));

    internal static CraftingIngredientSpec Tool(string key, Func<string, bool> matcher, int durabilityCost) =>
        new(
            Key: key,
            Quantity: 1,
            IsTool: true,
            ToolDurabilityCost: durabilityCost,
            Matches: item => matcher(item.ItemCode) && item.RemainingDurability >= durabilityCost);
}
