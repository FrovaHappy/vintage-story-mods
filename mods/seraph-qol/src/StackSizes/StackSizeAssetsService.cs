using Modules.Setting;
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

    internal bool WouldOverflow(ItemStack stack, StackPolicy policy, out int target)
    {
        var item = stack.Collectible;
        var descriptor = BuildDescriptor(item, item.Code.ToString(), StackSizeBaseMaxCache.GetOrCapture(item));
        target = StackSizeBaseMaxCache.ResolveLimit(item, _calculator.CalculateTargetMaxStackSize(descriptor, policy));
        return target < item.MaxStackSize && stack.StackSize > target;
    }

    internal SettingsApplication PrepareChange(ICoreAPI api, SharedPolicy before, SharedPolicy after)
    {
        if (WouldOverflow(api, after.Stacks)) throw new InvalidOperationException("settings-error-stack-overflow");
        return new(() => Apply(api, after, PolicyOwnership.Server), () => Apply(api, before, PolicyOwnership.Server));
    }

    private bool WouldOverflow(ICoreAPI api, StackPolicy policy)
    {
        bool Blocks(ItemStack? stack)
        {
            if (stack?.Collectible?.Code == null || stack.Collectible.Id == 0 ||
                !WouldOverflow(stack, policy, out int target)) return false;
            api.Logger.Debug("[SeraphQoL:Settings] stack reduction item={0} quantity={1} current={2} target={3}",
                stack.Collectible.Code, stack.StackSize, stack.Collectible.MaxStackSize, target);
            return true;
        }
        var seen = new HashSet<IInventory>();
        foreach (var player in api.World.AllOnlinePlayers)
        {
            var manager = player.InventoryManager;
            if (manager == null) continue;
            if (Blocks(manager.MouseItemSlot?.Itemstack)) return true;
            foreach (var inventory in manager.Inventories.Values.Concat(manager.OpenedInventories ?? []))
            {
                if (inventory == null || inventory.ClassName is "creative" or "ground" || !seen.Add(inventory)) continue;
                for (int i = 0; i < inventory.Count; i++)
                    if (Blocks(inventory[i]?.Itemstack)) return true;
            }
        }
        return false;
    }

    public void Apply(ICoreAPI api, SharedPolicy policy, PolicyOwnership ownership)
    {
        if (!PolicyOwnershipResolver.ShouldApplyAssetPolicy(ownership) || api.World?.Collectibles == null) return;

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

            if (StackSizeBaseMaxCache.ApplyLimit(collectible, targetMax)) updatedCount++;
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
