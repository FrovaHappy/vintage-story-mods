using SeraphQoL.Common;
using SeraphQoL.Policy;
using Vintagestory.API.Common;
using Vintagestory.GameContent;

namespace SeraphQoL.StackSizes;

/// <summary>
/// Adaptador de infraestructura que captura los MaxStackSize base y aplica políticas en vivo sobre CollectibleObject.
/// </summary>
public sealed class StackSizeAssetsService : IPolicyModule
{
    private readonly StackSizeCalculator _calculator = new();

    public string ModuleId => "stacks";

    public void CaptureBaseline(ICoreAPI api)
    {
        if (api.World?.Collectibles == null) return;
        foreach (CollectibleObject collectible in api.World.Collectibles)
        {
            if (collectible != null && collectible.Id != 0)
            {
                StackSizeBaseMaxCache.GetOrCapture(collectible);
            }
        }
    }

    public void Apply(ICoreAPI api, SharedPolicy policy, PolicyOwnership ownership)
    {
        if (!PolicyOwnershipResolver.ShouldApplyAssetPolicy(ownership))
        {
            api.Logger.Debug("[SeraphQoL] Stack size policy left to the integrated server in single-player (shared collectibles).");
            return;
        }

        if (api.World?.Collectibles == null) return;

        StackPolicy stackPolicy = policy.Stacks;
        int updatedCount = 0;
        foreach (CollectibleObject collectible in api.World.Collectibles)
        {
            string? code = collectible?.Code?.ToString();
            if (collectible == null || collectible.Id == 0 || string.IsNullOrWhiteSpace(code))
            {
                continue;
            }

            int vanillaMax = StackSizeBaseMaxCache.GetOrCapture(collectible);
            StackCollectibleDescriptor descriptor = BuildDescriptor(collectible, code, vanillaMax);
            int targetMax = _calculator.CalculateTargetMaxStackSize(descriptor, stackPolicy);

            if (collectible.MaxStackSize != targetMax)
            {
                collectible.MaxStackSize = targetMax;
                updatedCount++;
            }
        }

        if (stackPolicy.Enabled || updatedCount > 0)
        {
            api.Logger.Notification(
                "[SeraphQoL] Stack size policy applied ({0}): {1} collectible(s) updated.",
                stackPolicy.Enabled ? "enabled" : "vanilla",
                updatedCount);
        }
    }

    private static StackCollectibleDescriptor BuildDescriptor(CollectibleObject collectible, string code, int vanillaMax)
    {
        bool isBlock = collectible is Block;
        string className = collectible.Class ?? collectible.GetType().Name;
        bool isLiquid = collectible.MatterState == EnumMatterState.Liquid;
        bool isBackpack = (collectible.StorageFlags & EnumItemStorageFlags.Backpack) != 0;
        bool isWearable = collectible.HasBehavior<CollectibleBehaviorWearable>();
        string[] tabs = collectible.CreativeInventoryTabs ?? Array.Empty<string>();

        return new StackCollectibleDescriptor(
            Code: code,
            ClassName: className,
            VanillaMaxStackSize: vanillaMax,
            IsBlock: isBlock,
            Durability: collectible.Durability,
            HasTool: collectible.Tool.HasValue,
            HasNutritionProps: collectible.NutritionProps != null,
            IsLiquid: isLiquid,
            IsBackpackStorage: isBackpack,
            IsWearable: isWearable,
            CreativeTabs: tabs);
    }
}
