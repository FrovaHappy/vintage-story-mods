using ProtoBuf;
using SeraphQoL.Bloomery;
using SeraphQoL.Config;
using SeraphQoL.Network;
using SeraphQoL.Policy;
using Vintagestory.API.Datastructures;
using Xunit;

namespace SeraphQoL.Tests;

public sealed class SeraphQoLConfigTests
{
    [Fact]
    public void ClientConfig_HasExpectedMvpDefaults()
    {
        var cfg = new SeraphQoLClientConfig();

        Assert.Equal(SortOrder.Category, cfg.SortOrder);
        Assert.False(cfg.SortHotbarWithBackpack);
        Assert.False(cfg.StackPerishables);
        Assert.False(cfg.SkipFavoritesWhenSorting);
        Assert.False(cfg.HideFavoritesOverlay);
        Assert.False(cfg.HideLockedSlotOverlay);
        Assert.False(cfg.HideSortButton);
        Assert.False(cfg.HideQuickStoreButton);
        Assert.False(cfg.HideStoreNearbyButton);
        Assert.False(cfg.HideStackPerishablesButton);

        // Phase 2 defaults
        Assert.True(cfg.EnableHotbarRefill);
        Assert.True(cfg.RefillConsumables);
        Assert.True(cfg.RefillBlocks);
        Assert.False(cfg.RefillToolsBeforeBreak);
        Assert.Equal(5, cfg.ToolDurabilityThreshold);
        Assert.Equal(150, cfg.RefillDelayMs);
        Assert.True(cfg.PreferSmallestStackForRefill);

        Assert.True(cfg.EnableRadialToolModeMenu);
        Assert.False(cfg.ToolModeSelectOnKeyRelease);
        Assert.Equal(135, cfg.RadialToolModeOuterRadius);

        Assert.True(cfg.EnableMatchingItemHighlight);
        Assert.True(cfg.EnableGroundItemHighlight);
        Assert.False(cfg.AlwaysHighlightGroundItems);
        Assert.True(cfg.ShowGroundItemNamesOnSneak);
        Assert.Equal(16, cfg.GroundItemHighlightRadius);
        Assert.Equal(2.5, cfg.GroundItemHighlightDurationSeconds, 3);
        Assert.True(cfg.EnableProjectileTracker);
        Assert.Equal(300, cfg.ProjectileWaypointTimeoutSeconds);

        // Phase 3 defaults
        Assert.True(cfg.EnableAlloyCalculator);
        Assert.Equal(5, cfg.AlloyUnitsPerNugget);
        Assert.False(cfg.AlloySearchNearbyContainers);
        Assert.Equal(6, cfg.AlloySearchRadius);
        Assert.True(cfg.EnableQuickSwapRadial);
        Assert.True(cfg.QuickSwapSelectOnKeyRelease);
        Assert.True(cfg.EnableSlotIndicators);
        Assert.True(cfg.EnableAnimalSexIndicators);
        Assert.False(cfg.AnimalIndicatorIncludeWild);
        Assert.Equal(12, cfg.AnimalIndicatorRange);
        Assert.Equal(0.90, cfg.AnimalIndicatorOpacity, 3);
        Assert.Equal(1.0, cfg.AnimalIndicatorScale, 3);
        Assert.True(cfg.EnableEntityHealthBars);
        Assert.True(cfg.HealthBarShowHostiles);
        Assert.True(cfg.HealthBarShowPassiveFauna);
        Assert.False(cfg.HealthBarShowTradersAndNpcs);
        Assert.False(cfg.HealthBarShowPlayers);
        Assert.False(cfg.HealthBarOnlyWhenDamaged);
        Assert.False(cfg.HealthBarRequireSneak);
        Assert.False(cfg.HealthBarAlwaysShow);
        Assert.Equal(2.5, cfg.HealthBarLingerSeconds, 3);
        Assert.Equal(18, cfg.HealthBarRange);
        Assert.True(cfg.EnableResourceParticles);
        Assert.True(cfg.HighlightRuinedChestParticles);
        Assert.True(cfg.HighlightCrackedVesselParticles);
        Assert.False(cfg.HighlightBonySoilParticles);

        // Phase 4: Improved Handbook Recipes defaults
        Assert.True(cfg.EnableHandbookRecipeHelpers);
        Assert.True(cfg.EnableHandbookVariantScroll);
        Assert.True(cfg.EnableHandbookGridAutoFill);
        Assert.True(cfg.HandbookAutoFillSkipLockedSlots);
        Assert.True(cfg.HandbookAutoFillIncludeOpenChests);
        Assert.True(cfg.ShowHandbookToolWrenchAndDurability);
        Assert.True(cfg.ShowItemMaxStackTooltip);
        Assert.True(cfg.HighlightMissingHandbookIngredients);
        Assert.True(cfg.HandbookSearchNearbyContainers);
        Assert.Equal(6, cfg.HandbookSearchRadius);

        // Phase 5: Item Activity & Pickup/Drop History defaults
        Assert.True(cfg.ItemActivityNotifierEnabled);
        Assert.True(cfg.ItemActivityTrackDrops);
        Assert.True(cfg.ItemActivityTrackContainers);
        Assert.Equal(3000, cfg.ItemActivityDisplayDurationMs);
        Assert.Equal(50, cfg.ItemActivityHistoryCapacity);
        Assert.Equal(OverlayAnchor.BottomRight, cfg.ItemActivityOverlayAnchor);
        Assert.True(cfg.ItemActivityShowTotalInPossession);
        Assert.Equal(0, cfg.ItemActivityOverlayOffsetX);
        Assert.Equal(0, cfg.ItemActivityOverlayOffsetY);
        Assert.Equal(10, cfg.ItemActivityMaxVisibleEntries);
        Assert.Equal(8, cfg.ItemActivityWorldCorrelationRadius);
        Assert.False(cfg.EnableDebugLogging);
    }

    [Fact]
    public void ClientConfig_Normalize_ClampsPhase2AndPhase3Bounds()
    {
        var cfg = new SeraphQoLClientConfig
        {
            ToolDurabilityThreshold = 999,
            RefillDelayMs = -50,
            RadialToolModeOuterRadius = 500,
            GroundItemHighlightRadius = 200,
            GroundItemHighlightDurationSeconds = -3,
            ProjectileWaypointTimeoutSeconds = 99999,
            AlloyUnitsPerNugget = 99,
            AlloySearchRadius = 25,
            AnimalIndicatorRange = 999,
            AnimalIndicatorOpacity = 5.0,
            AnimalIndicatorScale = 0.05,
            HealthBarLingerSeconds = 99.0,
            ItemActivityDisplayDurationMs = 50000,
            ItemActivityHistoryCapacity = 1,
            ItemActivityOverlayOffsetX = 5000,
            ItemActivityOverlayOffsetY = -5000,
            ItemActivityMaxVisibleEntries = 99,
            ItemActivityTrackContainers = false,
            ItemActivityWorldCorrelationRadius = 999
        };

        cfg.Normalize();

        Assert.Equal(SeraphQoLClientConfig.MaxToolDurabilityThreshold, cfg.ToolDurabilityThreshold);
        Assert.Equal(0, cfg.RefillDelayMs);
        Assert.Equal(SeraphQoLClientConfig.MaxRadialOuterRadius, cfg.RadialToolModeOuterRadius);
        Assert.Equal(SeraphQoLClientConfig.MaxGroundHighlightRadius, cfg.GroundItemHighlightRadius);
        Assert.Equal(0.0, cfg.GroundItemHighlightDurationSeconds, 3);
        Assert.Equal(SeraphQoLClientConfig.MaxProjectileWaypointTimeoutSeconds, cfg.ProjectileWaypointTimeoutSeconds);
        Assert.Equal(SeraphQoLClientConfig.MaxAlloyUnitsPerNugget, cfg.AlloyUnitsPerNugget);
        Assert.Equal(SeraphQoLClientConfig.MaxAlloySearchRadius, cfg.AlloySearchRadius);
        cfg.AlloySearchRadius = 1;
        cfg.Normalize();
        Assert.Equal(SeraphQoLClientConfig.MinAlloySearchRadius, cfg.AlloySearchRadius);
        Assert.Equal(SeraphQoLClientConfig.MaxAnimalIndicatorRange, cfg.AnimalIndicatorRange);
        Assert.Equal(SeraphQoLClientConfig.MaxAnimalIndicatorOpacity, cfg.AnimalIndicatorOpacity);
        Assert.Equal(SeraphQoLClientConfig.MinAnimalIndicatorScale, cfg.AnimalIndicatorScale);
        Assert.Equal(SeraphQoLClientConfig.MaxHealthBarLingerSeconds, cfg.HealthBarLingerSeconds, 3);
        Assert.Equal(SeraphQoLClientConfig.MaxActivityDisplayDurationMs, cfg.ItemActivityDisplayDurationMs);
        Assert.Equal(SeraphQoLClientConfig.MinActivityHistoryCapacity, cfg.ItemActivityHistoryCapacity);
        Assert.Equal(SeraphQoLClientConfig.MaxActivityOverlayOffset, cfg.ItemActivityOverlayOffsetX);
        Assert.Equal(SeraphQoLClientConfig.MinActivityOverlayOffset, cfg.ItemActivityOverlayOffsetY);
        Assert.Equal(SeraphQoLClientConfig.MaxActivityMaxVisibleEntries, cfg.ItemActivityMaxVisibleEntries);
        Assert.True(cfg.ItemActivityTrackContainers);
        Assert.Equal(SeraphQoLClientConfig.MaxWorldCorrelationRadius, cfg.ItemActivityWorldCorrelationRadius);
    }

    [Fact]
    public void ClientConfig_Normalize_SanitizesLegacyLockedSlots()
    {
        var cfg = new SeraphQoLClientConfig
        {
            LockedSlots = new Dictionary<string, HashSet<int>>(StringComparer.Ordinal)
            {
                ["backpack"] = new HashSet<int> { 3, -1, 5 },
                ["hotbar"] = new HashSet<int>(),
                [""] = new HashSet<int> { 1 }
            }
        };

        cfg.Normalize();

        Assert.Equal(new[] { 3, 5 }, cfg.LockedSlots["backpack"].Order());
        Assert.False(cfg.LockedSlots.ContainsKey("hotbar"));
        Assert.False(cfg.LockedSlots.ContainsKey(""));
    }

    [Fact]
    public void ClientConfig_ApplySetting_UpdatesSortOrderAndBooleans()
    {
        var cfg = new SeraphQoLClientConfig();

        Assert.True(cfg.ApplySetting(nameof(SeraphQoLClientConfig.SortOrder), new StringAttribute("StackCount")));
        Assert.Equal(SortOrder.StackCount, cfg.SortOrder);

        Assert.True(cfg.ApplySetting(nameof(SeraphQoLClientConfig.StackPerishables), new BoolAttribute(true)));
        Assert.True(cfg.StackPerishables);

        Assert.True(cfg.ApplySetting(nameof(SeraphQoLClientConfig.ToolDurabilityThreshold), new IntAttribute(12)));
        Assert.Equal(12, cfg.ToolDurabilityThreshold);

        Assert.True(cfg.ApplySetting(nameof(SeraphQoLClientConfig.RadialToolModeOuterRadius), new IntAttribute(160)));
        Assert.Equal(160, cfg.RadialToolModeOuterRadius);

        Assert.True(cfg.ApplySetting(nameof(SeraphQoLClientConfig.GroundItemHighlightRadius), new IntAttribute(24)));
        Assert.Equal(24, cfg.GroundItemHighlightRadius);

        Assert.True(cfg.ApplySetting(nameof(SeraphQoLClientConfig.EnableProjectileTracker), new BoolAttribute(false)));
        Assert.False(cfg.EnableProjectileTracker);

        Assert.True(cfg.ApplySetting(nameof(SeraphQoLClientConfig.ProjectileWaypointTimeoutSeconds), new IntAttribute(120)));
        Assert.Equal(120, cfg.ProjectileWaypointTimeoutSeconds);

        Assert.True(cfg.ApplySetting(nameof(SeraphQoLClientConfig.EnableHandbookRecipeHelpers), new BoolAttribute(false)));
        Assert.False(cfg.EnableHandbookRecipeHelpers);

        Assert.True(cfg.ApplySetting(nameof(SeraphQoLClientConfig.ShowItemMaxStackTooltip), new BoolAttribute(false)));
        Assert.False(cfg.ShowItemMaxStackTooltip);

        Assert.True(cfg.ApplySetting(nameof(SeraphQoLClientConfig.HandbookAutoFillSkipLockedSlots), new BoolAttribute(false)));
        Assert.False(cfg.HandbookAutoFillSkipLockedSlots);

        Assert.True(cfg.ApplySetting(nameof(SeraphQoLClientConfig.HighlightMissingHandbookIngredients), new BoolAttribute(false)));
        Assert.False(cfg.HighlightMissingHandbookIngredients);

        Assert.True(cfg.ApplySetting(nameof(SeraphQoLClientConfig.HandbookSearchNearbyContainers), new BoolAttribute(false)));
        Assert.False(cfg.HandbookSearchNearbyContainers);

        Assert.True(cfg.ApplySetting(nameof(SeraphQoLClientConfig.HandbookSearchRadius), new IntAttribute(99)));
        Assert.Equal(SeraphQoLClientConfig.MaxHandbookSearchRadius, cfg.HandbookSearchRadius);

        Assert.True(cfg.ApplySetting(nameof(SeraphQoLClientConfig.EnableEntityHealthBars), new BoolAttribute(false)));
        Assert.False(cfg.EnableEntityHealthBars);

        Assert.True(cfg.ApplySetting(nameof(SeraphQoLClientConfig.HealthBarShowTradersAndNpcs), new BoolAttribute(true)));
        Assert.True(cfg.HealthBarShowTradersAndNpcs);

        Assert.True(cfg.ApplySetting(nameof(SeraphQoLClientConfig.HealthBarRange), new IntAttribute(99)));
        Assert.Equal(SeraphQoLClientConfig.MaxHealthBarRange, cfg.HealthBarRange);

        Assert.True(cfg.ApplySetting(nameof(SeraphQoLClientConfig.HealthBarAlwaysShow), new BoolAttribute(true)));
        Assert.True(cfg.HealthBarAlwaysShow);

        Assert.True(cfg.ApplySetting(nameof(SeraphQoLClientConfig.HealthBarLingerSeconds), new DoubleAttribute(4.0)));
        Assert.Equal(4.0, cfg.HealthBarLingerSeconds, 3);

        Assert.True(cfg.ApplySetting(nameof(SeraphQoLClientConfig.HighlightRuinedChestParticles), new BoolAttribute(false)));
        Assert.False(cfg.HighlightRuinedChestParticles);

        Assert.True(cfg.ApplySetting(nameof(SeraphQoLClientConfig.HighlightCrackedVesselParticles), new BoolAttribute(false)));
        Assert.False(cfg.HighlightCrackedVesselParticles);

        Assert.True(cfg.ApplySetting(nameof(SeraphQoLClientConfig.HighlightBonySoilParticles), new BoolAttribute(true)));
        Assert.True(cfg.HighlightBonySoilParticles);

        Assert.True(cfg.ApplySetting(nameof(SeraphQoLClientConfig.ItemActivityNotifierEnabled), new BoolAttribute(false)));
        Assert.False(cfg.ItemActivityNotifierEnabled);

        Assert.True(cfg.ApplySetting(nameof(SeraphQoLClientConfig.ItemActivityTrackDrops), new BoolAttribute(false)));
        Assert.False(cfg.ItemActivityTrackDrops);

        Assert.True(cfg.ApplySetting(nameof(SeraphQoLClientConfig.ItemActivityTrackContainers), new BoolAttribute(false)));
        Assert.True(cfg.ItemActivityTrackContainers);

        Assert.True(cfg.ApplySetting(nameof(SeraphQoLClientConfig.ItemActivityDisplayDurationMs), new IntAttribute(4500)));
        Assert.Equal(4500, cfg.ItemActivityDisplayDurationMs);

        Assert.True(cfg.ApplySetting(nameof(SeraphQoLClientConfig.ItemActivityHistoryCapacity), new IntAttribute(80)));
        Assert.Equal(80, cfg.ItemActivityHistoryCapacity);

        Assert.True(cfg.ApplySetting(nameof(SeraphQoLClientConfig.ItemActivityOverlayAnchor), new StringAttribute("TopLeft")));
        Assert.Equal(OverlayAnchor.TopLeft, cfg.ItemActivityOverlayAnchor);

        Assert.True(cfg.ApplySetting(nameof(SeraphQoLClientConfig.ItemActivityShowTotalInPossession), new BoolAttribute(false)));
        Assert.False(cfg.ItemActivityShowTotalInPossession);

        Assert.True(cfg.ApplySetting(nameof(SeraphQoLClientConfig.ItemActivityOverlayOffsetX), new IntAttribute(48)));
        Assert.Equal(48, cfg.ItemActivityOverlayOffsetX);

        Assert.True(cfg.ApplySetting(nameof(SeraphQoLClientConfig.ItemActivityOverlayOffsetY), new IntAttribute(-32)));
        Assert.Equal(-32, cfg.ItemActivityOverlayOffsetY);

        Assert.True(cfg.ApplySetting(nameof(SeraphQoLClientConfig.ItemActivityMaxVisibleEntries), new IntAttribute(6)));
        Assert.Equal(6, cfg.ItemActivityMaxVisibleEntries);

        Assert.True(cfg.ApplySetting(nameof(SeraphQoLClientConfig.EnableDebugLogging), new BoolAttribute(true)));
        Assert.True(cfg.EnableDebugLogging);

        Assert.False(cfg.ApplySetting("UnknownKey", new BoolAttribute(true)));
    }

    [Fact]
    public void ServerConfig_HasVanillaFaunaAndStoreNearbyDefaults()
    {
        var cfg = new SeraphQoLServerConfig();

        Assert.Equal(FaunaPreset.Vanilla, cfg.FaunaPreset);
        Assert.False(cfg.EnableFaunaRebalance);
        Assert.Equal(1.0, cfg.SmallPreyHealthMultiplier);
        Assert.Equal(1.0, cfg.MediumLargePreyHealthMultiplier);
        Assert.Equal(1.0, cfg.PredatorHealthMultiplier);

        Assert.Equal(1.0, cfg.MeatDropMultiplier);
        Assert.Equal(1.0, cfg.FatDropMultiplier);
        Assert.Equal(1.0, cfg.HideDropMultiplier);
        Assert.Equal(1.0, cfg.ByproductDropMultiplier);

        Assert.False(cfg.ScaleDomesticatedHealth);
        Assert.False(cfg.ScaleDomesticatedDrops);
        Assert.False(cfg.IncludeAquaticFauna);

        Assert.True(cfg.EnableInventoryManagement);
        Assert.True(cfg.EnableStoreNearby);
        Assert.Equal(6, cfg.StoreNearbyRadius);
        Assert.True(cfg.RequireLandClaimPermission);
        Assert.True(cfg.AllowHotbarRefill);
        Assert.True(cfg.AllowProjectileTracker);
        Assert.True(cfg.AllowHandbookNearbyCrafting);
        Assert.False(cfg.AllowSortingRuinedContainers);

        Assert.Equal(StackSizePreset.Vanilla, cfg.StackSizePreset);
        Assert.False(cfg.EnableStackSizeModifier);
        Assert.Equal(1.0, cfg.GlobalStackMultiplier);
        Assert.Equal(1.0, cfg.BuildingBlocksStackMultiplier);
        Assert.Equal(1.0, cfg.ResourcesStackMultiplier);
        Assert.Equal(1.0, cfg.FoodStackMultiplier);
        Assert.Equal(1.0, cfg.MiscStackMultiplier);
        Assert.False(cfg.AllowUnstackableContainersAndFurniture);
        Assert.Equal(1, cfg.EmptyContainersMaxStack);
        Assert.Equal(1, cfg.FurnitureUtilityMaxStack);
        Assert.Equal(1, cfg.ClothingMaxStack);
        Assert.Equal(512, cfg.MaxStackSizeCap);

        Assert.Equal(BackpackPreset.Vanilla, cfg.BackpackPreset);
        Assert.False(cfg.EnableBackpackExpansion);
        Assert.Equal(1.0, cfg.GlobalBackpackMultiplier);
        Assert.Equal(1.0, cfg.StandardBackpacksMultiplier);
        Assert.Equal(1.0, cfg.SpecializedBagsMultiplier);
        Assert.Equal(1.0, cfg.SaddlebagsMultiplier);
        Assert.Equal(1.0, cfg.ModdedBackpacksMultiplier);
        Assert.Equal(64, cfg.MaxBackpackSlotsCap);
    }

    [Fact]
    public void ServerConfig_Normalize_ClampsOutOfRangeValues()
    {
        var cfg = new SeraphQoLServerConfig
        {
            StoreNearbyRadius = 99,
            SmallPreyHealthMultiplier = 0.0,
            MeatDropMultiplier = -2.0,
            GlobalStackMultiplier = 999.0,
            BuildingBlocksStackMultiplier = 0.01,
            EmptyContainersMaxStack = 9999,
            ClothingMaxStack = 0,
            MaxStackSizeCap = 999999,
            GlobalBackpackMultiplier = 99.0,
            SaddlebagsMultiplier = 0.05,
            MaxBackpackSlotsCap = 9999
        };

        cfg.Normalize();

        Assert.Equal(SeraphQoLServerConfig.MaxStoreNearbyRadius, cfg.StoreNearbyRadius);
        Assert.Equal(SeraphQoLServerConfig.MinMultiplier, cfg.SmallPreyHealthMultiplier);
        Assert.Equal(SeraphQoLServerConfig.MinMultiplier, cfg.MeatDropMultiplier);
        Assert.Equal(SeraphQoLServerConfig.MaxStackMultiplier, cfg.GlobalStackMultiplier);
        Assert.Equal(SeraphQoLServerConfig.MinStackMultiplier, cfg.BuildingBlocksStackMultiplier);
        Assert.Equal(SeraphQoLServerConfig.MaxSingleItemMaxStack, cfg.EmptyContainersMaxStack);
        Assert.Equal(SeraphQoLServerConfig.MinSingleItemMaxStack, cfg.ClothingMaxStack);
        Assert.Equal(SeraphQoLServerConfig.MaxStackSizeCapValue, cfg.MaxStackSizeCap);
        Assert.Equal(SeraphQoLServerConfig.MaxBackpackMultiplier, cfg.GlobalBackpackMultiplier);
        Assert.Equal(SeraphQoLServerConfig.MinBackpackMultiplier, cfg.SaddlebagsMultiplier);
        Assert.Equal(SeraphQoLServerConfig.MaxBackpackSlotsCapValue, cfg.MaxBackpackSlotsCap);
    }

    [Fact]
    public void PolicyBuilder_FromServerConfig_CopiesSettingsAndNormalizes()
    {
        var server = new SeraphQoLServerConfig
        {
            EnableFaunaRebalance = false,
            PredatorHealthMultiplier = 3.25,
            EnableStoreNearby = false,
            StoreNearbyRadius = 99,
            AllowHotbarRefill = false,
            AllowProjectileTracker = false,
            AllowSortingRuinedContainers = true
        };
        server.Normalize();

        SharedPolicy effective = PolicyBuilder.Build(server, 7);

        Assert.Equal(7u, effective.Version);
        Assert.False(effective.Fauna.Enabled);
        Assert.Equal(3.25, effective.Fauna.PredatorHealthMultiplier);
        Assert.False(effective.Inventory.StoreNearbyEnabled);
        Assert.Equal(SeraphQoLServerConfig.MaxStoreNearbyRadius, effective.Inventory.StoreNearbyRadius);
        Assert.False(effective.Inventory.AllowHotbarRefill);
        Assert.False(effective.Inventory.AllowProjectileTracker);
        Assert.True(effective.Inventory.AllowSortingRuinedContainers);
    }

    [Fact]
    public void ServerConfig_AllowSortingRuinedContainers_DefaultsToBlockedAndRoundTrips()
    {
        var cfg = new SeraphQoLServerConfig();
        Assert.False(cfg.AllowSortingRuinedContainers);

        Assert.True(cfg.ApplySetting(
            nameof(SeraphQoLServerConfig.AllowSortingRuinedContainers),
            new BoolAttribute(true)));
        Assert.True(cfg.AllowSortingRuinedContainers);

        var decoded = RoundTrip(
            ServerPolicySyncPacket.FromPolicy(PolicyBuilder.Build(cfg, 1)));
        Assert.True(decoded.AllowSortingRuinedContainers);
        Assert.True(decoded.ToPolicy().Inventory.AllowSortingRuinedContainers);
    }

    [Fact]
    public void ServerConfig_ApplyPreset_AndManualEditsUpdatePresetState()
    {
        var cfg = new SeraphQoLServerConfig();
        Assert.Equal(FaunaPreset.Vanilla, cfg.FaunaPreset);

        Assert.True(cfg.ApplySetting(nameof(SeraphQoLServerConfig.FaunaPreset), new StringAttribute("RealisticHunt")));
        Assert.Equal(FaunaPreset.RealisticHunt, cfg.FaunaPreset);
        Assert.Equal(3.5, cfg.PredatorHealthMultiplier);
        Assert.Equal(2.0, cfg.MeatDropMultiplier);

        Assert.True(cfg.ApplySetting(nameof(SeraphQoLServerConfig.FaunaPreset), new StringAttribute("Vanilla")));
        Assert.Equal(FaunaPreset.Vanilla, cfg.FaunaPreset);
        Assert.False(cfg.EnableFaunaRebalance);
        Assert.Equal(1.0, cfg.PredatorHealthMultiplier);

        Assert.True(cfg.ApplySetting(nameof(SeraphQoLServerConfig.EnableFaunaRebalance), new BoolAttribute(true)));
        Assert.True(cfg.ApplySetting(nameof(SeraphQoLServerConfig.PredatorHealthMultiplier), new DoubleAttribute(2.8)));
        Assert.Equal(FaunaPreset.Custom, cfg.FaunaPreset);
    }

    [Fact]
    public void ServerConfig_ApplyStackPreset_AndManualEditsUpdateStackPresetState()
    {
        var cfg = new SeraphQoLServerConfig();
        Assert.Equal(StackSizePreset.Vanilla, cfg.StackSizePreset);

        Assert.True(cfg.ApplySetting(nameof(SeraphQoLServerConfig.StackSizePreset), new StringAttribute("P1nksBalanced")));
        Assert.Equal(StackSizePreset.P1nksBalanced, cfg.StackSizePreset);
        Assert.True(cfg.EnableStackSizeModifier);
        Assert.Equal(2.0, cfg.BuildingBlocksStackMultiplier);
        Assert.Equal(8, cfg.EmptyContainersMaxStack);
        Assert.Equal(16, cfg.ClothingMaxStack);

        Assert.True(cfg.ApplySetting(nameof(SeraphQoLServerConfig.BuildingBlocksStackMultiplier), new DoubleAttribute(3.5)));
        Assert.Equal(StackSizePreset.Custom, cfg.StackSizePreset);

        var sync = ServerPolicySyncPacket.FromPolicy(PolicyBuilder.Build(cfg, 1));
        ServerPolicySyncPacket decoded = RoundTrip(sync);
        SharedPolicy restored = decoded.ToPolicy();
        Assert.True(restored.Stacks.Enabled);
        Assert.Equal(3.5, restored.Stacks.BuildingBlocksMultiplier);
        Assert.Equal(8, restored.Stacks.EmptyContainersMaxStack);
    }

    [Fact]
    public void ServerConfig_ApplyBackpackPreset_AndManualEditsUpdateBackpackPresetState()
    {
        var cfg = new SeraphQoLServerConfig();
        Assert.Equal(BackpackPreset.Vanilla, cfg.BackpackPreset);

        Assert.True(cfg.ApplySetting(nameof(SeraphQoLServerConfig.BackpackPreset), new StringAttribute("BiggerBackpacks2x")));
        Assert.Equal(BackpackPreset.BiggerBackpacks2x, cfg.BackpackPreset);
        Assert.True(cfg.EnableBackpackExpansion);
        Assert.Equal(2.0, cfg.StandardBackpacksMultiplier);
        Assert.Equal(2.0, cfg.SaddlebagsMultiplier);
        Assert.Equal(64, cfg.MaxBackpackSlotsCap);

        Assert.True(cfg.ApplySetting(nameof(SeraphQoLServerConfig.SaddlebagsMultiplier), new DoubleAttribute(2.5)));
        Assert.Equal(BackpackPreset.Custom, cfg.BackpackPreset);

        cfg.BackpackBlacklist.Add("game:basket-*");
        cfg.BackpackOverrides["game:backpack-sturdy"] = 24;

        var sync = ServerPolicySyncPacket.FromPolicy(PolicyBuilder.Build(cfg, 1));
        ServerPolicySyncPacket decoded = RoundTrip(sync);
        SharedPolicy restored = decoded.ToPolicy();
        Assert.True(restored.Backpacks.Enabled);
        Assert.Equal(2.5, restored.Backpacks.SaddlebagsMultiplier);
        Assert.Contains("game:basket-*", restored.Backpacks.Blacklist);
        Assert.Equal(24, restored.Backpacks.Overrides["game:backpack-sturdy"]);
    }

    [Fact]
    public void ServerConfig_PresetEntries_IncludeAllDependentSettingsAndConvertToJsonObject()
    {
        var cfg = new SeraphQoLServerConfig();
        cfg.ApplyPreset(FaunaPreset.RealisticHunt);
        cfg.ApplyStackPreset(StackSizePreset.P1nksBalanced);

        IReadOnlyList<(string Key, object Value)> faunaEntries = cfg.GetFaunaPresetEntries(includePresetKey: true);
        Assert.Equal(12, faunaEntries.Count);
        Assert.Contains(faunaEntries, e => e.Key == nameof(SeraphQoLServerConfig.FaunaPreset) && (string)e.Value == "RealisticHunt");
        Assert.Contains(faunaEntries, e => e.Key == nameof(SeraphQoLServerConfig.PredatorHealthMultiplier) && Math.Abs((float)e.Value - 3.5f) < 0.001f);

        IReadOnlyList<(string Key, object Value)> stackEntries = cfg.GetStackPresetEntries(includePresetKey: true);
        Assert.Equal(12, stackEntries.Count);
        Assert.Contains(stackEntries, e => e.Key == nameof(SeraphQoLServerConfig.StackSizePreset) && (string)e.Value == "P1nksBalanced");
        Assert.Contains(stackEntries, e => e.Key == nameof(SeraphQoLServerConfig.EnableStackSizeModifier) && (bool)e.Value);
        Assert.Contains(stackEntries, e => e.Key == nameof(SeraphQoLServerConfig.EmptyContainersMaxStack) && (int)e.Value == 8);

        cfg.ApplyBackpackPreset(BackpackPreset.BiggerBackpacks2x);
        IReadOnlyList<(string Key, object Value)> backpackEntries = cfg.GetBackpackPresetEntries(includePresetKey: true);
        Assert.Equal(8, backpackEntries.Count);
        Assert.Contains(backpackEntries, e => e.Key == nameof(SeraphQoLServerConfig.BackpackPreset) && (string)e.Value == "BiggerBackpacks2x");
        Assert.Contains(backpackEntries, e => e.Key == nameof(SeraphQoLServerConfig.EnableBackpackExpansion) && (bool)e.Value);
        Assert.Contains(backpackEntries, e => e.Key == nameof(SeraphQoLServerConfig.SaddlebagsMultiplier) && Math.Abs((float)e.Value - 2.0f) < 0.001f);

        foreach ((string _, object val) in faunaEntries.Concat(stackEntries).Concat(backpackEntries))
        {
            var jsonObj = new JsonObject(Newtonsoft.Json.Linq.JToken.FromObject(val));
            Assert.NotNull(jsonObj.Token);
        }
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void SortInventoryPacket_RoundTripsSkipFavoritesWhenSortingThroughProtobuf(bool skipFavorites)
    {
        var original = new SortInventoryPacket
        {
            InventoryId = "backpack-test",
            SortOrder = (int)SortOrder.Code,
            SortHotbarWithBackpack = true,
            StackPerishables = true,
            SkipFavoritesWhenSorting = skipFavorites
        };

        using var ms = new MemoryStream();
        Serializer.Serialize(ms, original);
        ms.Position = 0;

        SortInventoryPacket decoded = Serializer.Deserialize<SortInventoryPacket>(ms);
        Assert.Equal(skipFavorites, decoded.SkipFavoritesWhenSorting);
        Assert.Equal(original.InventoryId, decoded.InventoryId);
        Assert.Equal(original.SortOrder, decoded.SortOrder);
    }

    [Fact]
    public void Phase2Packets_RoundTripThroughProtobuf()
    {
        var refill = RoundTrip(new HotbarRefillPacket
        {
            HotbarSlotIndex = 2,
            BackpackSlotIndex = 14,
            ExpectedItemCode = "game:cobblestone-granite",
            IsPreventiveToolSwap = false
        });
        Assert.Equal(2, refill.HotbarSlotIndex);
        Assert.Equal(14, refill.BackpackSlotIndex);
        Assert.Equal("game:cobblestone-granite", refill.ExpectedItemCode);

        var swap = RoundTrip(new SwapSlotsPacket
        {
            SourceInventoryClass = "backpack",
            SourceSlotIndex = 7,
            TargetInventoryClass = "hotbar",
            TargetSlotIndex = 10
        });
        Assert.Equal("backpack", swap.SourceInventoryClass);
        Assert.Equal(10, swap.TargetSlotIndex);

        var wp = RoundTrip(new ProjectileWaypointPacket
        {
            Remove = false,
            WaypointKey = "seraphqol-proj-42",
            X = 12.5,
            Y = 110.2,
            Z = -8.75,
            Title = "Copper Arrow"
        });
        Assert.False(wp.Remove);
        Assert.Equal("seraphqol-proj-42", wp.WaypointKey);
        Assert.Equal("Copper Arrow", wp.Title);

        var scanReq = RoundTrip(new RequestAlloyScanPacket
        {
            FirepitPos = new Vintagestory.API.MathTools.BlockPos(10, 64, -20),
            SearchRadius = 8
        });
        Assert.Equal(10, scanReq.FirepitPos.X);
        Assert.Equal(8, scanReq.SearchRadius);

        var scanRes = RoundTrip(new AlloyScanResultPacket
        {
            FirepitPos = new Vintagestory.API.MathTools.BlockPos(10, 64, -20),
            SearchRadius = 8,
            ItemCodes = ["game:nugget-nativecopper"],
            ItemCounts = [36]
        });
        Assert.Single(scanRes.ItemCodes);
        Assert.Equal(36, scanRes.ItemCounts[0]);

        var depositReq = RoundTrip(new AlloyDepositPacket
        {
            FirepitPos = new Vintagestory.API.MathTools.BlockPos(10, 64, -20),
            DepositItems = true,
            DepositFuel = true,
            IncludeNearby = true,
            SearchRadius = 8,
            MetalCodes = ["game:ingot-copper", "game:ingot-tin"],
            MetalItemsNeeded = [18, 2],
            FuelItemCode = "game:charcoal",
            FuelPiecesNeeded = 3
        });
        Assert.True(depositReq.IncludeNearby);
        Assert.Equal(2, depositReq.MetalCodes.Count);
        Assert.Equal(3, depositReq.FuelPiecesNeeded);

        var depositRes = RoundTrip(new AlloyDepositResultPacket
        {
            FirepitPos = new Vintagestory.API.MathTools.BlockPos(10, 64, -20),
            MovedItems = 20,
            MovedFuel = 3
        });
        Assert.Equal(20, depositRes.MovedItems);
        Assert.Equal(3, depositRes.MovedFuel);

        var hbScanReq = RoundTrip(new RequestHandbookScanPacket { SearchRadius = 8 });
        Assert.Equal(8, hbScanReq.SearchRadius);

        var hbScanRes = RoundTrip(new HandbookScanResultPacket
        {
            SearchRadius = 8,
            ItemCodes = ["game:plank-oak", "game:saw-copper"],
            ItemCounts = [12, 1],
            MaxRemainingDurabilities = [0, 180]
        });
        Assert.Equal(2, hbScanRes.ItemCodes.Count);
        Assert.Equal(180, hbScanRes.MaxRemainingDurabilities[1]);

        var hbFillReq = RoundTrip(new HandbookFillGridPacket
        {
            FillMax = true,
            IncludeNearby = true,
            SearchRadius = 6,
            Candidates =
            [
                new HandbookRecipeCandidatePacket
                {
                    RecipeId = 42,
                    OutputCode = "game:chest-oak",
                    Width = 3,
                    Height = 3,
                    Shapeless = false,
                    SlotIngredientCodes = ["game:plank-oak", "game:plank-oak"]
                }
            ]
        });
        Assert.True(hbFillReq.FillMax);
        Assert.Single(hbFillReq.Candidates);
        Assert.Equal("game:chest-oak", hbFillReq.Candidates[0].OutputCode);

        var hbFillRes = RoundTrip(new HandbookFillResultPacket { Success = true });
        Assert.True(hbFillRes.Success);
    }

    [Fact]
    public void ClientConfig_LootAndBeehiveDefaultsAreSafe()
    {
        var cfg = new SeraphQoLClientConfig();

        Assert.True(cfg.EnableBeehiveAlert);
        Assert.Equal(12, cfg.BeehiveAlertRadius);
        Assert.Equal(5, cfg.BeehiveAlertVerticalRange);
        Assert.Equal(20, cfg.BeehiveAlertIconSize);
        Assert.Equal(14, cfg.BeehiveAlertFontSize);
        Assert.Equal(3000, cfg.BeehiveAlertCooldownMs);
        Assert.False(cfg.BeehiveAlertShowDistance);
    }

    [Fact]
    public void ClientConfig_ApplySetting_UpdatesBeehiveHudOptions()
    {
        var cfg = new SeraphQoLClientConfig();

        Assert.True(cfg.ApplySetting(nameof(SeraphQoLClientConfig.BeehiveAlertShowDistance), new BoolAttribute(true)));
        Assert.True(cfg.BeehiveAlertShowDistance);

        Assert.True(cfg.ApplySetting(nameof(SeraphQoLClientConfig.BeehiveAlertShowDistance), new BoolAttribute(false)));
        Assert.False(cfg.BeehiveAlertShowDistance);

        Assert.True(cfg.ApplySetting(nameof(SeraphQoLClientConfig.BeehiveAlertIconSize), new IntAttribute(999)));
        Assert.Equal(SeraphQoLClientConfig.MaxBeehiveAlertIconSize, cfg.BeehiveAlertIconSize);

        Assert.True(cfg.ApplySetting(nameof(SeraphQoLClientConfig.BeehiveAlertIconSize), new IntAttribute(1)));
        Assert.Equal(SeraphQoLClientConfig.MinBeehiveAlertIconSize, cfg.BeehiveAlertIconSize);
    }

    [Fact]
    public void ServerConfig_AutoLootAndLootProfileDefaultsAreOptIn()
    {
        var cfg = new SeraphQoLServerConfig();

        Assert.False(cfg.EnableAutoLoot);
        Assert.False(cfg.AutoLootRequireSneak);
        Assert.True(cfg.AutoLootSkipPlayerCorpses);
        Assert.Equal(6, cfg.AutoLootMaxDistance);
        Assert.False(cfg.EnableLootProfile);
        Assert.Equal("betterloot-inspired", cfg.LootProfileId);
    }

    [Fact]
    public void ServerConfig_ApplySetting_UpdatesAutoLootAndLootProfile()
    {
        var cfg = new SeraphQoLServerConfig();

        Assert.True(cfg.ApplySetting(nameof(SeraphQoLServerConfig.EnableAutoLoot), new BoolAttribute(true)));
        Assert.True(cfg.EnableAutoLoot);
        Assert.True(cfg.ApplySetting(nameof(SeraphQoLServerConfig.AutoLootRequireSneak), new BoolAttribute(true)));
        Assert.True(cfg.AutoLootRequireSneak);
        Assert.True(cfg.ApplySetting(nameof(SeraphQoLServerConfig.AutoLootSkipPlayerCorpses), new BoolAttribute(false)));
        Assert.False(cfg.AutoLootSkipPlayerCorpses);
        Assert.True(cfg.ApplySetting(nameof(SeraphQoLServerConfig.AutoLootMaxDistance), new IntAttribute(99)));
        Assert.Equal(SeraphQoLServerConfig.MaxAutoLootDistance, cfg.AutoLootMaxDistance);
        Assert.True(cfg.ApplySetting(nameof(SeraphQoLServerConfig.EnableLootProfile), new BoolAttribute(true)));
        Assert.True(cfg.EnableLootProfile);
        Assert.True(cfg.ApplySetting(nameof(SeraphQoLServerConfig.LootProfileId), new StringAttribute("custom")));
        Assert.Equal("custom", cfg.LootProfileId);
    }

    [Fact]
    public void ServerPolicySync_RoundTripsAutoLootPolicy()
    {
        var cfg = new SeraphQoLServerConfig
        {
            EnableAutoLoot = true,
            AutoLootRequireSneak = true,
            AutoLootSkipPlayerCorpses = false,
            AutoLootMaxDistance = 9
        };
        cfg.AutoLootBlacklist.Add("game:gear-*");

        SharedPolicy restored = RoundTrip(ServerPolicySyncPacket.FromPolicy(
            PolicyBuilder.Build(cfg, 1))).ToPolicy();

        Assert.True(restored.AutoLoot.Enabled);
        Assert.True(restored.AutoLoot.RequireSneak);
        Assert.False(restored.AutoLoot.SkipPlayerCorpses);
        Assert.Equal(9, restored.AutoLoot.MaxDistance);
        Assert.Contains("game:gear-*", restored.AutoLoot.Blacklist);
    }

    [Fact]
    public void AutoLootCompletedPacket_RoundTripsEntityId()
    {
        AutoLootCompletedPacket restored = RoundTrip(new AutoLootCompletedPacket { EntityId = 4242 });

        Assert.Equal(4242, restored.EntityId);
    }

    [Fact]
    public void AutoLootCompletedPacket_RoundTripsLootedItems()
    {
        var original = new AutoLootCompletedPacket
        {
            EntityId = 77,
            HasLeftovers = true,
            Items =
            {
                new AutoLootedItemPacket
                {
                    ItemId = 101,
                    ItemClass = "item",
                    Code = "game:gear-rusty",
                    Quantity = 2,
                    AttributesBase64 = "abc"
                },
                new AutoLootedItemPacket
                {
                    ItemId = 102,
                    ItemClass = "block",
                    Code = "game:stone-granite",
                    Quantity = 5
                }
            }
        };

        AutoLootCompletedPacket restored = RoundTrip(original);

        Assert.Equal(77, restored.EntityId);
        Assert.True(restored.HasLeftovers);
        Assert.Equal(2, restored.Items.Count);
        Assert.Equal(2, restored.Items[0].Quantity);
        Assert.Equal("game:gear-rusty", restored.Items[0].Code);
        Assert.Equal("abc", restored.Items[0].AttributesBase64);
    }

    [Fact]
    public void ClientConfig_CompassDefaultsAreSafe()
    {
        var cfg = new SeraphQoLClientConfig();

        Assert.True(cfg.EnableCompass);
        Assert.True(cfg.CompassShowOrdinals);
        Assert.True(cfg.CompassShowWaypoints);
        Assert.True(cfg.CompassShowDistance);
        Assert.False(cfg.CompassShowUnpinned);
        Assert.Equal(0, cfg.CompassMaxWaypointDistance);
        Assert.Equal(72, cfg.CompassVerticalOffset);
        Assert.Equal(25, cfg.CompassHorizontalMargin);
        Assert.Equal(1.0, cfg.CompassScale, 3);
        Assert.Equal(0.92, cfg.CompassOpacity, 3);
    }

    [Fact]
    public void ClientConfig_Normalize_ClampsCompassBounds()
    {
        var cfg = new SeraphQoLClientConfig
        {
            CompassMaxWaypointDistance = -10,
            CompassVerticalOffset = 9999,
            CompassHorizontalMargin = -1,
            CompassScale = 99.0,
            CompassOpacity = 0.0
        };

        cfg.Normalize();

        Assert.Equal(SeraphQoLClientConfig.MinCompassMaxWaypointDistance, cfg.CompassMaxWaypointDistance);
        Assert.Equal(SeraphQoLClientConfig.MaxCompassVerticalOffset, cfg.CompassVerticalOffset);
        Assert.Equal(SeraphQoLClientConfig.MinCompassHorizontalMargin, cfg.CompassHorizontalMargin);
        cfg.CompassHorizontalMargin = 9999;
        cfg.Normalize();
        Assert.Equal(SeraphQoLClientConfig.MaxCompassHorizontalMargin, cfg.CompassHorizontalMargin);
        Assert.Equal(SeraphQoLClientConfig.MaxCompassScale, cfg.CompassScale, 3);
        Assert.Equal(SeraphQoLClientConfig.MinCompassOpacity, cfg.CompassOpacity, 3);
    }

    [Fact]
    public void ClientConfig_ApplySetting_UpdatesCompassOptions()
    {
        var cfg = new SeraphQoLClientConfig();

        Assert.True(cfg.ApplySetting(nameof(SeraphQoLClientConfig.EnableCompass), new BoolAttribute(false)));
        Assert.False(cfg.EnableCompass);

        Assert.True(cfg.ApplySetting(nameof(SeraphQoLClientConfig.CompassShowOrdinals), new BoolAttribute(false)));
        Assert.False(cfg.CompassShowOrdinals);

        Assert.True(cfg.ApplySetting(nameof(SeraphQoLClientConfig.CompassShowWaypoints), new BoolAttribute(false)));
        Assert.False(cfg.CompassShowWaypoints);

        Assert.True(cfg.ApplySetting(nameof(SeraphQoLClientConfig.CompassShowDistance), new BoolAttribute(false)));
        Assert.False(cfg.CompassShowDistance);

        Assert.True(cfg.ApplySetting(nameof(SeraphQoLClientConfig.CompassShowUnpinned), new BoolAttribute(true)));
        Assert.True(cfg.CompassShowUnpinned);

        Assert.True(cfg.ApplySetting(nameof(SeraphQoLClientConfig.CompassMaxWaypointDistance), new IntAttribute(999999)));
        Assert.Equal(SeraphQoLClientConfig.MaxCompassMaxWaypointDistance, cfg.CompassMaxWaypointDistance);

        Assert.True(cfg.ApplySetting(nameof(SeraphQoLClientConfig.CompassVerticalOffset), new IntAttribute(10)));
        Assert.Equal(SeraphQoLClientConfig.MinCompassVerticalOffset, cfg.CompassVerticalOffset);

        Assert.True(cfg.ApplySetting(nameof(SeraphQoLClientConfig.CompassHorizontalMargin), new IntAttribute(9999)));
        Assert.Equal(SeraphQoLClientConfig.MaxCompassHorizontalMargin, cfg.CompassHorizontalMargin);

        Assert.True(cfg.ApplySetting(nameof(SeraphQoLClientConfig.CompassScale), new DoubleAttribute(5.0)));
        Assert.Equal(SeraphQoLClientConfig.MaxCompassScale, cfg.CompassScale, 3);

        Assert.True(cfg.ApplySetting(nameof(SeraphQoLClientConfig.CompassScale), new DoubleAttribute(double.NaN)));
        Assert.Equal(1.0, cfg.CompassScale, 3);

        Assert.True(cfg.ApplySetting(nameof(SeraphQoLClientConfig.CompassOpacity), new DoubleAttribute(0.0)));
        Assert.Equal(SeraphQoLClientConfig.MinCompassOpacity, cfg.CompassOpacity, 3);
    }

    [Fact]
    public void ServerConfig_BloomeryDefaultsAreSafe()
    {
        var cfg = new SeraphQoLServerConfig();

        Assert.True(cfg.EnableBloomeryCalculator);
        Assert.Equal(1, cfg.BloomeryCapacityMultiplier);
        Assert.True(cfg.BloomeryMixedFuelEnabled);
        Assert.False(cfg.BloomeryAllowMenuWhileBurning);
        Assert.False(cfg.BloomeryAllowEarlyExtinguish);
        Assert.False(cfg.BloomeryFastIgnition);
    }

    [Fact]
    public void ServerConfig_BloomerySettingsClampAndRoundTripThroughPolicy()
    {
        var cfg = new SeraphQoLServerConfig();

        Assert.True(cfg.ApplySetting(nameof(SeraphQoLServerConfig.EnableBloomeryCalculator), new BoolAttribute(false)));
        Assert.False(cfg.EnableBloomeryCalculator);

        Assert.True(cfg.ApplySetting(nameof(SeraphQoLServerConfig.BloomeryCapacityMultiplier), new IntAttribute(99)));
        Assert.Equal(BloomeryInteractionGuard.MaxCapacityMultiplier, cfg.BloomeryCapacityMultiplier);

        Assert.True(cfg.ApplySetting(nameof(SeraphQoLServerConfig.BloomeryCapacityMultiplier), new IntAttribute(0)));
        Assert.Equal(BloomeryInteractionGuard.MinCapacityMultiplier, cfg.BloomeryCapacityMultiplier);

        Assert.True(cfg.ApplySetting(nameof(SeraphQoLServerConfig.BloomeryMixedFuelEnabled), new BoolAttribute(false)));
        Assert.False(cfg.BloomeryMixedFuelEnabled);
        Assert.True(cfg.ApplySetting(nameof(SeraphQoLServerConfig.BloomeryAllowMenuWhileBurning), new BoolAttribute(true)));
        Assert.True(cfg.BloomeryAllowMenuWhileBurning);
        Assert.True(cfg.ApplySetting(nameof(SeraphQoLServerConfig.BloomeryAllowEarlyExtinguish), new BoolAttribute(true)));
        Assert.True(cfg.BloomeryAllowEarlyExtinguish);
        Assert.True(cfg.ApplySetting(nameof(SeraphQoLServerConfig.BloomeryFastIgnition), new BoolAttribute(true)));
        Assert.True(cfg.BloomeryFastIgnition);

        cfg.EnableBloomeryCalculator = true;
        cfg.BloomeryCapacityMultiplier = 3;

        SharedPolicy restored = RoundTrip(ServerPolicySyncPacket.FromPolicy(
            PolicyBuilder.Build(cfg, 1))).ToPolicy();

        Assert.True(restored.Inventory.BloomeryCalculatorEnabled);
        Assert.Equal(3, restored.Inventory.BloomeryCapacityMultiplier);
        Assert.False(restored.Inventory.BloomeryMixedFuelEnabled);
        Assert.True(restored.Inventory.BloomeryAllowMenuWhileBurning);
        Assert.True(restored.Inventory.BloomeryAllowEarlyExtinguish);
        Assert.True(restored.Inventory.BloomeryFastIgnition);
    }

    [Fact]
    public void BloomeryPackets_RoundTripThroughProtobuf()
    {
        var scanRequest = RoundTrip(new RequestBloomeryScanPacket
        {
            Pos = new Vintagestory.API.MathTools.BlockPos(4, 70, -9)
        });
        Assert.Equal(4, scanRequest.Pos.X);

        var scanResult = RoundTrip(new BloomeryScanResultPacket
        {
            Pos = new Vintagestory.API.MathTools.BlockPos(4, 70, -9),
            Valid = true,
            FeatureEnabled = true,
            OreCount = 12,
            OreCode = "game:ore-quartz",
            FuelCount = 3,
            FuelCode = "game:charcoal",
            EffectiveRatio = 4,
            CapacityMultiplier = 2,
            HasChimney = true,
            MessageKey = string.Empty,
            FuelSecondaryCount = 2,
            FuelSecondaryCode = "game:coal",
            IsReadOnly = true,
            BurningStartTotalDays = 12.5,
            BurningUntilTotalDays = 12.9166,
            CanExtinguish = true,
            MixedFuelEnabled = true,
            OreSecondaryCount = 60,
            OreSecondaryCode = "game:ore-medium-hematite-andesite",
            OreTertiaryCount = 15,
            OreTertiaryCode = "game:ore-medium-hematite-granite"
        });
        Assert.True(scanResult.Valid);
        Assert.Equal("game:ore-quartz", scanResult.OreCode);
        Assert.Equal(4, scanResult.EffectiveRatio);
        Assert.Equal(2, scanResult.CapacityMultiplier);
        Assert.Equal(string.Empty, scanResult.MessageKey);
        Assert.Equal(2, scanResult.FuelSecondaryCount);
        Assert.Equal("game:coal", scanResult.FuelSecondaryCode);
        Assert.True(scanResult.IsReadOnly);
        Assert.Equal(12.5, scanResult.BurningStartTotalDays, 3);
        Assert.Equal(12.9166, scanResult.BurningUntilTotalDays, 3);
        Assert.True(scanResult.CanExtinguish);
        Assert.True(scanResult.MixedFuelEnabled);
        Assert.Equal(60, scanResult.OreSecondaryCount);
        Assert.Equal("game:ore-medium-hematite-andesite", scanResult.OreSecondaryCode);
        Assert.Equal(15, scanResult.OreTertiaryCount);
        Assert.Equal("game:ore-medium-hematite-granite", scanResult.OreTertiaryCode);

        var close = RoundTrip(new BloomeryClosePacket
        {
            Pos = new Vintagestory.API.MathTools.BlockPos(4, 70, -9)
        });
        Assert.Equal(-9, close.Pos.Z);

        var extinguish = RoundTrip(new BloomeryExtinguishPacket
        {
            Pos = new Vintagestory.API.MathTools.BlockPos(4, 70, -9)
        });
        Assert.Equal(70, extinguish.Pos.Y);
    }

    private static T RoundTrip<T>(T packet)
    {
        using var ms = new MemoryStream();
        Serializer.Serialize(ms, packet);
        ms.Position = 0;
        return Serializer.Deserialize<T>(ms);
    }
}
