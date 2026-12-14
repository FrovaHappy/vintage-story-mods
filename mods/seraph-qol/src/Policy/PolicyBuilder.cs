using SeraphQoL.Config;

namespace SeraphQoL.Policy;

/// <summary>
/// Builds a shared policy snapshot from the canonical server configuration.
/// </summary>
public static class PolicyBuilder
{
    public static SharedPolicy Build(SeraphQoLServerConfig server, uint version)
    {
        return new SharedPolicy
        {
            Version = version,
            Fauna = new FaunaPolicy
            {
                Enabled = server.EnableFaunaRebalance,
                SmallPreyHealthMultiplier = server.SmallPreyHealthMultiplier,
                MediumLargePreyHealthMultiplier = server.MediumLargePreyHealthMultiplier,
                PredatorHealthMultiplier = server.PredatorHealthMultiplier,
                MeatDropMultiplier = server.MeatDropMultiplier,
                FatDropMultiplier = server.FatDropMultiplier,
                HideDropMultiplier = server.HideDropMultiplier,
                ByproductDropMultiplier = server.ByproductDropMultiplier,
                ScaleDomesticatedHealth = server.ScaleDomesticatedHealth,
                ScaleDomesticatedDrops = server.ScaleDomesticatedDrops,
                IncludeAquaticFauna = server.IncludeAquaticFauna,
                Whitelist = server.FaunaWhitelist,
                Blacklist = server.FaunaBlacklist
            },
            Stacks = new StackPolicy
            {
                Enabled = server.EnableStackSizeModifier,
                GlobalMultiplier = server.GlobalStackMultiplier,
                BuildingBlocksMultiplier = server.BuildingBlocksStackMultiplier,
                ResourcesMultiplier = server.ResourcesStackMultiplier,
                FoodMultiplier = server.FoodStackMultiplier,
                MiscMultiplier = server.MiscStackMultiplier,
                AllowUnstackableContainersAndFurniture = server.AllowUnstackableContainersAndFurniture,
                EmptyContainersMaxStack = server.EmptyContainersMaxStack,
                FurnitureUtilityMaxStack = server.FurnitureUtilityMaxStack,
                ClothingMaxStack = server.ClothingMaxStack,
                MaxStackSizeCap = server.MaxStackSizeCap,
                Blacklist = server.StackSizeBlacklist,
                Overrides = server.StackSizeOverrides
            },
            Backpacks = new BackpackPolicy
            {
                Enabled = server.EnableBackpackExpansion,
                GlobalMultiplier = server.GlobalBackpackMultiplier,
                StandardBackpacksMultiplier = server.StandardBackpacksMultiplier,
                SpecializedBagsMultiplier = server.SpecializedBagsMultiplier,
                SaddlebagsMultiplier = server.SaddlebagsMultiplier,
                ModdedBackpacksMultiplier = server.ModdedBackpacksMultiplier,
                MaxSlotsCap = server.MaxBackpackSlotsCap,
                Blacklist = server.BackpackBlacklist,
                Overrides = server.BackpackOverrides
            },
            Inventory = new InventoryPolicy
            {
                Enabled = server.EnableInventoryManagement,
                StoreNearbyEnabled = server.EnableStoreNearby,
                StoreNearbyRadius = server.StoreNearbyRadius,
                RequireLandClaimPermission = server.RequireLandClaimPermission,
                AdditionalContainerWhitelist = server.AdditionalContainerWhitelist,
                ContainerBlacklist = server.ContainerBlacklist,
                AllowHotbarRefill = server.AllowHotbarRefill,
                AllowProjectileTracker = server.AllowProjectileTracker,
                AllowHandbookNearbyCrafting = server.AllowHandbookNearbyCrafting,
                AllowSortingRuinedContainers = server.AllowSortingRuinedContainers,
                BloomeryCalculatorEnabled = server.EnableBloomeryCalculator,
                BloomeryCapacityMultiplier = server.BloomeryCapacityMultiplier,
                BloomeryMixedFuelEnabled = server.BloomeryMixedFuelEnabled,
                BloomeryAllowMenuWhileBurning = server.BloomeryAllowMenuWhileBurning,
                BloomeryAllowEarlyExtinguish = server.BloomeryAllowEarlyExtinguish,
                BloomeryFastIgnition = server.BloomeryFastIgnition
            },
            AutoLoot = new AutoLootPolicy
            {
                Enabled = server.EnableAutoLoot,
                RequireSneak = server.AutoLootRequireSneak,
                SkipPlayerCorpses = server.AutoLootSkipPlayerCorpses,
                MaxDistance = server.AutoLootMaxDistance,
                Blacklist = server.AutoLootBlacklist
            }
        };
    }
}
