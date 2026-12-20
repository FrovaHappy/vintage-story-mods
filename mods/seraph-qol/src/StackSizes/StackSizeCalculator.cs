using SeraphQoL.Common;
using SeraphQoL.Policy;

namespace SeraphQoL.StackSizes;

/// <summary>
/// Calculador puro de tamaños de stack efectivos según políticas, presets, overrides y blacklist.
/// </summary>
public sealed class StackSizeCalculator
{
    private readonly StackSizeClassifier _classifier = new();

    public int CalculateTargetMaxStackSize(StackCollectibleDescriptor item, StackPolicy policy)
    {
        int vanilla = Math.Max(1, item.VanillaMaxStackSize);
        if (!policy.Enabled || string.IsNullOrWhiteSpace(item.Code))
        {
            return vanilla;
        }

        if (CodePatternMatcher.MatchesAny(item.Code, policy.Blacklist))
        {
            return vanilla;
        }

        if (CodePatternMatcher.TryResolveOverride(item.Code, policy.Overrides, out int overrideValue))
        {
            return Math.Clamp(overrideValue, 1, policy.MaxStackSizeCap);
        }

        StackCategory category = _classifier.Classify(item);
        if (category == StackCategory.ProtectedSingle)
        {
            return vanilla;
        }

        return category switch
        {
            StackCategory.Containers => CalculateCappedSingleCategory(vanilla, policy.EmptyContainersMaxStack, policy),
            StackCategory.FurnitureAndUtility => CalculateCappedSingleCategory(vanilla, policy.FurnitureUtilityMaxStack, policy),
            StackCategory.Clothing => CalculateCappedSingleCategory(vanilla, policy.ClothingMaxStack, policy),
            StackCategory.BuildingBlocks => ScaleStackable(vanilla, policy.BuildingBlocksMultiplier, policy),
            StackCategory.ResourcesAndMetals => ScaleStackable(vanilla, policy.ResourcesMultiplier, policy),
            StackCategory.FoodAndAgriculture => ScaleStackable(vanilla, policy.FoodMultiplier, policy),
            _ => ScaleStackable(vanilla, policy.MiscMultiplier, policy)
        };
    }

    private static int CalculateCappedSingleCategory(int vanilla, int categoryTarget, StackPolicy policy)
    {
        if (vanilla <= 1)
        {
            if (!policy.AllowUnstackableContainersAndFurniture)
            {
                return vanilla;
            }

            return Math.Clamp(categoryTarget, 1, policy.MaxStackSizeCap);
        }

        int scaled = (int)Math.Round(vanilla * policy.GlobalMultiplier, MidpointRounding.AwayFromZero);
        int target = policy.AllowUnstackableContainersAndFurniture
            ? Math.Max(scaled, categoryTarget)
            : scaled;

        return CapExpansion(vanilla, target, policy.MaxStackSizeCap);
    }

    private static int ScaleStackable(int vanilla, double categoryMultiplier, StackPolicy policy)
    {
        if (vanilla <= 1)
        {
            return vanilla;
        }

        double combined = policy.GlobalMultiplier * categoryMultiplier;
        int scaled = (int)Math.Round(vanilla * combined, MidpointRounding.AwayFromZero);
        return CapExpansion(vanilla, scaled, policy.MaxStackSizeCap);
    }

    private static int CapExpansion(int original, int target, int cap) =>
        Math.Clamp(target, 1, Math.Max(original, cap));
}
