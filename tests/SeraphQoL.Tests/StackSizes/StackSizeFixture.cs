using SeraphQoL.Config;
using SeraphQoL.Policy;
using SeraphQoL.StackSizes;

namespace SeraphQoL.Tests;

internal static class StackSizeFixture
{
    internal static StackCollectibleDescriptor MakeItem(
        string code,
        int vanillaMaxStack = 64,
        bool isBlock = false,
        int durability = 0,
        bool hasTool = false,
        bool hasNutrition = false,
        bool isLiquid = false,
        bool isBackpack = false,
        bool isWearable = false,
        string className = "Item",
        params string[] tabs)
    {
        return new StackCollectibleDescriptor(
            Code: code,
            ClassName: className,
            VanillaMaxStackSize: vanillaMaxStack,
            IsBlock: isBlock,
            Durability: durability,
            HasTool: hasTool,
            HasNutritionProps: hasNutrition,
            IsLiquid: isLiquid,
            IsBackpackStorage: isBackpack,
            IsWearable: isWearable,
            CreativeTabs: tabs);
    }

    internal static StackPolicy PolicyFor(StackSizePreset preset)
    {
        var cfg = new SeraphQoLServerConfig();
        cfg.ApplyStackPreset(preset);
        return PolicyBuilder.Build(cfg, 1).Stacks;
    }
}
