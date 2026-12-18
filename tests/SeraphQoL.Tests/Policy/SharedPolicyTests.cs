using SeraphQoL.Config;
using SeraphQoL.Policy;
using Xunit;

namespace SeraphQoL.Tests;

public sealed class SharedPolicyTests
{
    [Fact]
    public void Defaults_AreVanillaAndPreserveLegacyValues()
    {
        SharedPolicy policy = SharedPolicy.Vanilla;

        Assert.Equal(0u, policy.Version);
        Assert.False(policy.Fauna.Enabled);
        Assert.Equal(FaunaPolicy.Vanilla, policy.Fauna);
        Assert.False(policy.Stacks.Enabled);
        Assert.Equal(512, policy.Stacks.MaxStackSizeCap);
        Assert.False(policy.Backpacks.Enabled);
        Assert.Equal(64, policy.Backpacks.MaxSlotsCap);
        Assert.True(policy.Inventory.Enabled);
        Assert.True(policy.Inventory.StoreNearbyEnabled);
        Assert.Equal(6, policy.Inventory.StoreNearbyRadius);
        Assert.False(policy.AutoLoot.Enabled);
    }

    [Fact]
    public void PolicyBuilder_MapsEveryServerConfigFieldAndNormalizes()
    {
        var cfg = new SeraphQoLServerConfig
        {
            EnableFaunaRebalance = true,
            SmallPreyHealthMultiplier = 1.5,
            MediumLargePreyHealthMultiplier = 2.0,
            PredatorHealthMultiplier = 2.5,
            MeatDropMultiplier = 1.75,
            FatDropMultiplier = 1.25,
            HideDropMultiplier = 1.4,
            ByproductDropMultiplier = 1.1,
            ScaleDomesticatedHealth = true,
            ScaleDomesticatedDrops = true,
            IncludeAquaticFauna = true,
            EnableInventoryManagement = false,
            EnableStoreNearby = false,
            StoreNearbyRadius = 99,
            RequireLandClaimPermission = false,
            AllowHotbarRefill = false,
            AllowProjectileTracker = false,
            AllowHandbookNearbyCrafting = false,
            AllowSortingRuinedContainers = true,
            EnableStackSizeModifier = true,
            GlobalStackMultiplier = 3.0,
            BuildingBlocksStackMultiplier = 2.0,
            ResourcesStackMultiplier = 1.5,
            FoodStackMultiplier = 4.0,
            MiscStackMultiplier = 5.0,
            AllowUnstackableContainersAndFurniture = true,
            EmptyContainersMaxStack = 8,
            FurnitureUtilityMaxStack = 4,
            ClothingMaxStack = 16,
            MaxStackSizeCap = 300,
            EnableBackpackExpansion = true,
            GlobalBackpackMultiplier = 2.0,
            StandardBackpacksMultiplier = 3.0,
            SpecializedBagsMultiplier = 1.5,
            SaddlebagsMultiplier = 2.5,
            ModdedBackpacksMultiplier = 4.0,
            MaxBackpackSlotsCap = 36,
            EnableAutoLoot = true,
            AutoLootRequireSneak = true,
            AutoLootSkipPlayerCorpses = false,
            AutoLootMaxDistance = 9
        };
        cfg.FaunaWhitelist.Add("game:salmon");
        cfg.FaunaBlacklist.Add("game:wolf-*");
        cfg.StackSizeBlacklist.Add("game:cobblestone-*");
        cfg.StackSizeOverrides["game:ingot-*"] = 48;
        cfg.BackpackBlacklist.Add("game:basket-*");
        cfg.BackpackOverrides["game:backpack-*"] = 24;
        cfg.AdditionalContainerWhitelist.Add("mod:barrel-*");
        cfg.ContainerBlacklist.Add("game:crate");
        cfg.AutoLootBlacklist.Add("game:gear-*");
        cfg.Normalize();

        SharedPolicy policy = PolicyBuilder.Build(cfg, version: 12);
        FaunaPolicy fauna = policy.Fauna;
        StackPolicy stacks = policy.Stacks;
        BackpackPolicy backpacks = policy.Backpacks;
        InventoryPolicy inventory = policy.Inventory;
        AutoLootPolicy autoLoot = policy.AutoLoot;

        Assert.Equal(12u, policy.Version);
        Assert.True(fauna.Enabled);
        Assert.Equal(1.5, fauna.SmallPreyHealthMultiplier);
        Assert.Equal(2.0, fauna.MediumLargePreyHealthMultiplier);
        Assert.Equal(2.5, fauna.PredatorHealthMultiplier);
        Assert.Equal(1.75, fauna.MeatDropMultiplier);
        Assert.Equal(1.25, fauna.FatDropMultiplier);
        Assert.Equal(1.4, fauna.HideDropMultiplier);
        Assert.Equal(1.1, fauna.ByproductDropMultiplier);
        Assert.True(fauna.ScaleDomesticatedHealth);
        Assert.True(fauna.ScaleDomesticatedDrops);
        Assert.True(fauna.IncludeAquaticFauna);
        Assert.Contains("game:salmon", fauna.Whitelist);
        Assert.Contains("game:wolf-*", fauna.Blacklist);

        Assert.True(stacks.Enabled);
        Assert.Equal(3.0, stacks.GlobalMultiplier);
        Assert.Equal(2.0, stacks.BuildingBlocksMultiplier);
        Assert.Equal(1.5, stacks.ResourcesMultiplier);
        Assert.Equal(4.0, stacks.FoodMultiplier);
        Assert.Equal(5.0, stacks.MiscMultiplier);
        Assert.True(stacks.AllowUnstackableContainersAndFurniture);
        Assert.Equal(8, stacks.EmptyContainersMaxStack);
        Assert.Equal(4, stacks.FurnitureUtilityMaxStack);
        Assert.Equal(16, stacks.ClothingMaxStack);
        Assert.Equal(300, stacks.MaxStackSizeCap);
        Assert.Contains("game:cobblestone-*", stacks.Blacklist);
        Assert.Equal(48, stacks.Overrides["game:ingot-*"]);

        Assert.True(backpacks.Enabled);
        Assert.Equal(2.0, backpacks.GlobalMultiplier);
        Assert.Equal(3.0, backpacks.StandardBackpacksMultiplier);
        Assert.Equal(1.5, backpacks.SpecializedBagsMultiplier);
        Assert.Equal(2.5, backpacks.SaddlebagsMultiplier);
        Assert.Equal(4.0, backpacks.ModdedBackpacksMultiplier);
        Assert.Equal(36, backpacks.MaxSlotsCap);
        Assert.Contains("game:basket-*", backpacks.Blacklist);
        Assert.Equal(24, backpacks.Overrides["game:backpack-*"]);

        Assert.False(inventory.Enabled);
        Assert.False(inventory.StoreNearbyEnabled);
        Assert.Equal(SeraphQoLServerConfig.MaxStoreNearbyRadius, inventory.StoreNearbyRadius);
        Assert.False(inventory.RequireLandClaimPermission);
        Assert.False(inventory.AllowHotbarRefill);
        Assert.False(inventory.AllowProjectileTracker);
        Assert.False(inventory.AllowHandbookNearbyCrafting);
        Assert.True(inventory.AllowSortingRuinedContainers);
        Assert.Contains("mod:barrel-*", inventory.AdditionalContainerWhitelist);
        Assert.Contains("game:crate", inventory.ContainerBlacklist);

        Assert.True(autoLoot.Enabled);
        Assert.True(autoLoot.RequireSneak);
        Assert.False(autoLoot.SkipPlayerCorpses);
        Assert.Equal(9, autoLoot.MaxDistance);
        Assert.Contains("game:gear-*", autoLoot.Blacklist);
    }

    [Fact]
    public void PolicyCollections_AreCaseInsensitiveAndIndependentOfMutableSource()
    {
        var cfg = new SeraphQoLServerConfig();
        cfg.StackSizeBlacklist.Add("Game:Cobblestone-*");
        cfg.StackSizeOverrides["Game:Ingot-*"] = 32;

        StackPolicy policy = PolicyBuilder.Build(cfg, 1).Stacks;
        cfg.StackSizeBlacklist.Clear();
        cfg.StackSizeOverrides.Clear();

        Assert.Contains("game:cobblestone-*", policy.Blacklist);
        Assert.Equal(32, policy.Overrides["game:ingot-*"]);
        Assert.Single(policy.Blacklist);
        Assert.Single(policy.Overrides);
    }

    [Fact]
    public void WithExpression_DoesNotMutateOriginalSnapshot()
    {
        SharedPolicy original = PolicyBuilder.Build(new SeraphQoLServerConfig(), 1);
        SharedPolicy changed = original with { Stacks = original.Stacks with { Enabled = true } };

        Assert.False(original.Stacks.Enabled);
        Assert.True(changed.Stacks.Enabled);
    }
}
