using Modules.Setting;
using Newtonsoft.Json;
using Newtonsoft.Json.Linq;

namespace SeraphQoL.Config;

/// <summary>
/// Settings schema, codecs, normalization and preset hooks for Seraph QoL client and server configs.
/// </summary>
public sealed class SeraphQoLSettingsProvider : ISettingsProvider, ISettingHook
{
    private SettingRegistry _registry = null!;

    public string ModId => "seraphqol";
    public string DisplayName => "Seraph QoL";
    public string LogoAsset => "seraphqol:textures/gui/modicon.png";
    public string RequiredApiRange => "[1.0,2.0)";

    public void Register(ISettingRegistry registry)
    {
        _registry = (SettingRegistry)registry;
        registry.AddTab("client", "config-tab-client", 0);
        registry.AddTab("server", "config-tab-server", 1);

        void Group(string tab, int order, string id, params string[] sections)
        {
            string label = sections.Length == 0 ? $"config-section-{id}" : $"config-group-{id}";
            registry.AddSubTab(tab, id, label, order);
            if (sections.Length == 0) sections = [id];
            for (int i = 0; i < sections.Length; i++)
                registry.AddSection(tab, id, sections[i], $"config-section-{sections[i]}", i);
        }

        Group("client", 0, "inventory", "inventory", "ui", "slot-indicators", "item-activity");
        Group("client", 1, "controls", "refill", "radial-menus");
        Group("client", 2, "crafting", "handbook", "alloy-calculator");
        Group("client", 3, "exploration", "compass", "exploration", "resource-particles");
        Group("client", 4, "entities", "health-bars", "animal-indicators", "beehive-alert", "interaction");
        Group("client", 5, "debug");

        Group("server", 0, "server-policy");
        Group("server", 1, "storage", "stack-sizes", "backpacks", "loot");
        Group("server", 2, "fauna");
        Group("server", 3, "bloomery");

        Add<SeraphQoLClientConfig, SortOrder>(registry, "client", "inventory", "SortOrder", SettingAuthority.Client, 1100,
            new EnumSettingPrimitive<SortOrder>(), SortOrder.Category, SettingConstraints.Choice(Enum.GetNames<SortOrder>()), "config-sort-order", "config-sort-order-comment",
            v => v.SortOrder, (v, val) => v.SortOrder = val);
        Add<SeraphQoLClientConfig, bool>(registry, "client", "inventory", "SortHotbarWithBackpack", SettingAuthority.Client, 1200,
            new BoolSettingPrimitive(), false, SettingConstraints.None, "config-sort-hotbar-with-backpack", "config-sort-hotbar-with-backpack-comment",
            v => v.SortHotbarWithBackpack, (v, val) => v.SortHotbarWithBackpack = val);
        Add<SeraphQoLClientConfig, bool>(registry, "client", "inventory", "StackPerishables", SettingAuthority.Client, 1300,
            new BoolSettingPrimitive(), false, SettingConstraints.None, "config-stack-perishables", "config-stack-perishables-comment",
            v => v.StackPerishables, (v, val) => v.StackPerishables = val);
        Add<SeraphQoLClientConfig, bool>(registry, "client", "inventory", "SkipFavoritesWhenSorting", SettingAuthority.Client, 1400,
            new BoolSettingPrimitive(), false, SettingConstraints.None, "config-skip-favorites-when-sorting", "config-skip-favorites-when-sorting-comment",
            v => v.SkipFavoritesWhenSorting, (v, val) => v.SkipFavoritesWhenSorting = val);
        Add<SeraphQoLClientConfig, bool>(registry, "client", "ui", "EnableMatchingItemHighlight", SettingAuthority.Client, 1100,
            new BoolSettingPrimitive(), true, SettingConstraints.None, "config-enable-matching-highlight", "config-enable-matching-highlight-comment",
            v => v.EnableMatchingItemHighlight, (v, val) => v.EnableMatchingItemHighlight = val);
        Add<SeraphQoLClientConfig, bool>(registry, "client", "ui", "HideFavoritesOverlay", SettingAuthority.Client, 1200,
            new BoolSettingPrimitive(), false, SettingConstraints.None, "config-hide-favorites-overlay", "config-hide-favorites-overlay-comment",
            v => v.HideFavoritesOverlay, (v, val) => v.HideFavoritesOverlay = val);
        Add<SeraphQoLClientConfig, bool>(registry, "client", "ui", "HideLockedSlotOverlay", SettingAuthority.Client, 1300,
            new BoolSettingPrimitive(), false, SettingConstraints.None, "config-hide-locked-slot-overlay", "config-hide-locked-slot-overlay-comment",
            v => v.HideLockedSlotOverlay, (v, val) => v.HideLockedSlotOverlay = val);
        Add<SeraphQoLClientConfig, bool>(registry, "client", "ui", "HideSortButton", SettingAuthority.Client, 1400,
            new BoolSettingPrimitive(), false, SettingConstraints.None, "config-hide-sort-button", "config-hide-sort-button-comment",
            v => v.HideSortButton, (v, val) => v.HideSortButton = val);
        Add<SeraphQoLClientConfig, bool>(registry, "client", "ui", "HideQuickStoreButton", SettingAuthority.Client, 1500,
            new BoolSettingPrimitive(), false, SettingConstraints.None, "config-hide-quick-store-button", "config-hide-quick-store-button-comment",
            v => v.HideQuickStoreButton, (v, val) => v.HideQuickStoreButton = val);
        Add<SeraphQoLClientConfig, bool>(registry, "client", "ui", "HideStoreNearbyButton", SettingAuthority.Client, 1600,
            new BoolSettingPrimitive(), false, SettingConstraints.None, "config-hide-store-nearby-button", "config-hide-store-nearby-button-comment",
            v => v.HideStoreNearbyButton, (v, val) => v.HideStoreNearbyButton = val);
        Add<SeraphQoLClientConfig, bool>(registry, "client", "ui", "HideStackPerishablesButton", SettingAuthority.Client, 1700,
            new BoolSettingPrimitive(), false, SettingConstraints.None, "config-hide-stack-perishables-button", "config-hide-stack-perishables-button-comment",
            v => v.HideStackPerishablesButton, (v, val) => v.HideStackPerishablesButton = val);
        Add<SeraphQoLClientConfig, bool>(registry, "client", "slot-indicators", "EnableSlotIndicators", SettingAuthority.Client, 1100,
            new BoolSettingPrimitive(), true, SettingConstraints.None, "config-enable-slot-indicators", "config-enable-slot-indicators-comment",
            v => v.EnableSlotIndicators, (v, val) => v.EnableSlotIndicators = val);
        Add<SeraphQoLClientConfig, bool>(registry, "client", "slot-indicators", "ShowSlotFreshnessIndicator", SettingAuthority.Client, 1200,
            new BoolSettingPrimitive(), true, SettingConstraints.None, "config-slot-freshness", "config-slot-freshness-comment",
            v => v.ShowSlotFreshnessIndicator, (v, val) => v.ShowSlotFreshnessIndicator = val);
        Add<SeraphQoLClientConfig, bool>(registry, "client", "slot-indicators", "ShowSlotLiquidIndicator", SettingAuthority.Client, 1300,
            new BoolSettingPrimitive(), true, SettingConstraints.None, "config-slot-liquid", "config-slot-liquid-comment",
            v => v.ShowSlotLiquidIndicator, (v, val) => v.ShowSlotLiquidIndicator = val);
        Add<SeraphQoLClientConfig, bool>(registry, "client", "slot-indicators", "ShowSlotCrucibleIndicator", SettingAuthority.Client, 1400,
            new BoolSettingPrimitive(), true, SettingConstraints.None, "config-slot-crucible", "config-slot-crucible-comment",
            v => v.ShowSlotCrucibleIndicator, (v, val) => v.ShowSlotCrucibleIndicator = val);
        Add<SeraphQoLClientConfig, bool>(registry, "client", "slot-indicators", "ShowSlotFoodContainerIndicator", SettingAuthority.Client, 1500,
            new BoolSettingPrimitive(), true, SettingConstraints.None, "config-slot-food-container", "config-slot-food-container-comment",
            v => v.ShowSlotFoodContainerIndicator, (v, val) => v.ShowSlotFoodContainerIndicator = val);
        Add<SeraphQoLClientConfig, bool>(registry, "client", "slot-indicators", "ShowSlotPreparationIndicator", SettingAuthority.Client, 1600,
            new BoolSettingPrimitive(), true, SettingConstraints.None, "config-slot-preparation", "config-slot-preparation-comment",
            v => v.ShowSlotPreparationIndicator, (v, val) => v.ShowSlotPreparationIndicator = val);
        Add<SeraphQoLClientConfig, bool>(registry, "client", "slot-indicators", "ShowSlotDurabilityIndicator", SettingAuthority.Client, 1700,
            new BoolSettingPrimitive(), true, SettingConstraints.None, "config-slot-durability", "config-slot-durability-comment",
            v => v.ShowSlotDurabilityIndicator, (v, val) => v.ShowSlotDurabilityIndicator = val);
        Add<SeraphQoLClientConfig, bool>(registry, "client", "slot-indicators", "ShowSlotNightVisionIndicator", SettingAuthority.Client, 1800,
            new BoolSettingPrimitive(), true, SettingConstraints.None, "config-slot-night-vision", "config-slot-night-vision-comment",
            v => v.ShowSlotNightVisionIndicator, (v, val) => v.ShowSlotNightVisionIndicator = val);
        Add<SeraphQoLClientConfig, bool>(registry, "client", "item-activity", "ItemActivityNotifierEnabled", SettingAuthority.Client, 1100,
            new BoolSettingPrimitive(), true, SettingConstraints.None, "config-item-activity-enabled", "config-item-activity-enabled-comment",
            v => v.ItemActivityNotifierEnabled, (v, val) => v.ItemActivityNotifierEnabled = val);
        Add<SeraphQoLClientConfig, bool>(registry, "client", "item-activity", "ItemActivityOverlayEnabled", SettingAuthority.Client, 1150,
            new BoolSettingPrimitive(), true, SettingConstraints.None, "config-item-activity-overlay", "config-item-activity-overlay-comment",
            v => v.ItemActivityOverlayEnabled, (v, val) => v.ItemActivityOverlayEnabled = val);
        Add<SeraphQoLClientConfig, bool>(registry, "client", "item-activity", "ItemActivityTrackDrops", SettingAuthority.Client, 1200,
            new BoolSettingPrimitive(), true, SettingConstraints.None, "config-item-activity-track-drops", "config-item-activity-track-drops-comment",
            v => v.ItemActivityTrackDrops, (v, val) => v.ItemActivityTrackDrops = val);
        Add<SeraphQoLClientConfig, int>(registry, "client", "item-activity", "ItemActivityDisplayDurationMs", SettingAuthority.Client, 1300,
            new IntSettingPrimitive(), 3000, SettingConstraints.Range(1000, 10000, 500), "config-item-activity-display-duration", "config-item-activity-display-duration-comment",
            v => v.ItemActivityDisplayDurationMs, (v, val) => v.ItemActivityDisplayDurationMs = val);
        Add<SeraphQoLClientConfig, int>(registry, "client", "item-activity", "ItemActivityHistoryCapacity", SettingAuthority.Client, 1400,
            new IntSettingPrimitive(), 50, SettingConstraints.Range(10, 200, 10), "config-item-activity-history-capacity", "config-item-activity-history-capacity-comment",
            v => v.ItemActivityHistoryCapacity, (v, val) => v.ItemActivityHistoryCapacity = val);
        Add<SeraphQoLClientConfig, OverlayAnchor>(registry, "client", "item-activity", "ItemActivityOverlayAnchor", SettingAuthority.Client, 1500,
            new EnumSettingPrimitive<OverlayAnchor>(), OverlayAnchor.BottomRight, SettingConstraints.Choice(Enum.GetNames<OverlayAnchor>()), "config-item-activity-overlay-anchor", "config-item-activity-overlay-anchor-comment",
            v => v.ItemActivityOverlayAnchor, (v, val) => v.ItemActivityOverlayAnchor = val);
        Add<SeraphQoLClientConfig, bool>(registry, "client", "item-activity", "ItemActivityShowTotalInPossession", SettingAuthority.Client, 1600,
            new BoolSettingPrimitive(), true, SettingConstraints.None, "config-item-activity-show-total", "config-item-activity-show-total-comment",
            v => v.ItemActivityShowTotalInPossession, (v, val) => v.ItemActivityShowTotalInPossession = val);
        Add<SeraphQoLClientConfig, int>(registry, "client", "item-activity", "ItemActivityOverlayOffsetX", SettingAuthority.Client, 1700,
            new IntSettingPrimitive(), 0, SettingConstraints.Range(-1000, 1000, 2), "config-item-activity-overlay-offset-x", "config-item-activity-overlay-offset-x-comment",
            v => v.ItemActivityOverlayOffsetX, (v, val) => v.ItemActivityOverlayOffsetX = val);
        Add<SeraphQoLClientConfig, int>(registry, "client", "item-activity", "ItemActivityOverlayOffsetY", SettingAuthority.Client, 1800,
            new IntSettingPrimitive(), 0, SettingConstraints.Range(-1000, 1000, 2), "config-item-activity-overlay-offset-y", "config-item-activity-overlay-offset-y-comment",
            v => v.ItemActivityOverlayOffsetY, (v, val) => v.ItemActivityOverlayOffsetY = val);
        Add<SeraphQoLClientConfig, int>(registry, "client", "item-activity", "ItemActivityMaxVisibleEntries", SettingAuthority.Client, 1900,
            new IntSettingPrimitive(), 10, SettingConstraints.Range(1, 20, 1), "config-item-activity-max-visible", "config-item-activity-max-visible-comment",
            v => v.ItemActivityMaxVisibleEntries, (v, val) => v.ItemActivityMaxVisibleEntries = val);
        Add<SeraphQoLClientConfig, bool>(registry, "client", "refill", "EnableHotbarRefill", SettingAuthority.Client, 1100,
            new BoolSettingPrimitive(), true, SettingConstraints.None, "config-enable-hotbar-refill", "config-enable-hotbar-refill-comment",
            v => v.EnableHotbarRefill, (v, val) => v.EnableHotbarRefill = val);
        Add<SeraphQoLClientConfig, bool>(registry, "client", "refill", "RefillConsumables", SettingAuthority.Client, 1200,
            new BoolSettingPrimitive(), true, SettingConstraints.None, "config-refill-consumables", "config-refill-consumables-comment",
            v => v.RefillConsumables, (v, val) => v.RefillConsumables = val);
        Add<SeraphQoLClientConfig, bool>(registry, "client", "refill", "RefillBlocks", SettingAuthority.Client, 1300,
            new BoolSettingPrimitive(), true, SettingConstraints.None, "config-refill-blocks", "config-refill-blocks-comment",
            v => v.RefillBlocks, (v, val) => v.RefillBlocks = val);
        Add<SeraphQoLClientConfig, bool>(registry, "client", "refill", "RefillToolsBeforeBreak", SettingAuthority.Client, 1400,
            new BoolSettingPrimitive(), false, SettingConstraints.None, "config-refill-tools", "config-refill-tools-comment",
            v => v.RefillToolsBeforeBreak, (v, val) => v.RefillToolsBeforeBreak = val);
        Add<SeraphQoLClientConfig, int>(registry, "client", "refill", "ToolDurabilityThreshold", SettingAuthority.Client, 1500,
            new IntSettingPrimitive(), 5, SettingConstraints.Range(1, 50, 1), "config-tool-durability-threshold", "config-tool-durability-threshold-comment",
            v => v.ToolDurabilityThreshold, (v, val) => v.ToolDurabilityThreshold = val);
        Add<SeraphQoLClientConfig, int>(registry, "client", "refill", "RefillDelayMs", SettingAuthority.Client, 1600,
            new IntSettingPrimitive(), 150, SettingConstraints.Range(0, 2000, 25), "config-refill-delay-ms", "config-refill-delay-ms-comment",
            v => v.RefillDelayMs, (v, val) => v.RefillDelayMs = val);
        Add<SeraphQoLClientConfig, bool>(registry, "client", "refill", "PreferSmallestStackForRefill", SettingAuthority.Client, 1700,
            new BoolSettingPrimitive(), true, SettingConstraints.None, "config-prefer-smallest-refill", "config-prefer-smallest-refill-comment",
            v => v.PreferSmallestStackForRefill, (v, val) => v.PreferSmallestStackForRefill = val);
        Add<SeraphQoLClientConfig, bool>(registry, "client", "radial-menus", "EnableRadialToolModeMenu", SettingAuthority.Client, 1100,
            new BoolSettingPrimitive(), true, SettingConstraints.None, "config-enable-radial-tool-mode", "config-enable-radial-tool-mode-comment",
            v => v.EnableRadialToolModeMenu, (v, val) => v.EnableRadialToolModeMenu = val);
        Add<SeraphQoLClientConfig, bool>(registry, "client", "radial-menus", "ToolModeSelectOnKeyRelease", SettingAuthority.Client, 1200,
            new BoolSettingPrimitive(), false, SettingConstraints.None, "config-tool-mode-select-release", "config-tool-mode-select-release-comment",
            v => v.ToolModeSelectOnKeyRelease, (v, val) => v.ToolModeSelectOnKeyRelease = val);
        Add<SeraphQoLClientConfig, bool>(registry, "client", "radial-menus", "EnableQuickSwapRadial", SettingAuthority.Client, 1300,
            new BoolSettingPrimitive(), true, SettingConstraints.None, "config-enable-quick-swap", "config-enable-quick-swap-comment",
            v => v.EnableQuickSwapRadial, (v, val) => v.EnableQuickSwapRadial = val);
        Add<SeraphQoLClientConfig, bool>(registry, "client", "radial-menus", "QuickSwapSelectOnKeyRelease", SettingAuthority.Client, 1400,
            new BoolSettingPrimitive(), true, SettingConstraints.None, "config-quick-swap-release", "config-quick-swap-release-comment",
            v => v.QuickSwapSelectOnKeyRelease, (v, val) => v.QuickSwapSelectOnKeyRelease = val);
        Add<SeraphQoLClientConfig, int>(registry, "client", "radial-menus", "RadialToolModeOuterRadius", SettingAuthority.Client, 1500,
            new IntSettingPrimitive(), 135, SettingConstraints.Range(90, 240, 5), "config-radial-tool-mode-radius", "config-radial-tool-mode-radius-comment",
            v => v.RadialToolModeOuterRadius, (v, val) => v.RadialToolModeOuterRadius = val);
        Add<SeraphQoLClientConfig, bool>(registry, "client", "alloy-calculator", "EnableAlloyCalculator", SettingAuthority.Client, 1100,
            new BoolSettingPrimitive(), true, SettingConstraints.None, "config-enable-alloy-calculator", "config-enable-alloy-calculator-comment",
            v => v.EnableAlloyCalculator, (v, val) => v.EnableAlloyCalculator = val);
        Add<SeraphQoLClientConfig, int>(registry, "client", "alloy-calculator", "AlloyUnitsPerNugget", SettingAuthority.Client, 1200,
            new IntSettingPrimitive(), 5, SettingConstraints.Range(1, 20, 1), "config-alloy-units-per-nugget", "config-alloy-units-per-nugget-comment",
            v => v.AlloyUnitsPerNugget, (v, val) => v.AlloyUnitsPerNugget = val);
        Add<SeraphQoLClientConfig, bool>(registry, "client", "alloy-calculator", "AlloySearchNearbyContainers", SettingAuthority.Client, 1300,
            new BoolSettingPrimitive(), false, SettingConstraints.None, "config-alloy-search-nearby", "config-alloy-search-nearby-comment",
            v => v.AlloySearchNearbyContainers, (v, val) => v.AlloySearchNearbyContainers = val);
        Add<SeraphQoLClientConfig, int>(registry, "client", "alloy-calculator", "AlloySearchRadius", SettingAuthority.Client, 1400,
            new IntSettingPrimitive(), 6, SettingConstraints.Range(4, 10, 1), "config-alloy-search-radius", "config-alloy-search-radius-comment",
            v => v.AlloySearchRadius, (v, val) => v.AlloySearchRadius = val);
        Add<SeraphQoLClientConfig, bool>(registry, "client", "handbook", "EnableHandbookRecipeHelpers", SettingAuthority.Client, 1100,
            new BoolSettingPrimitive(), true, SettingConstraints.None, "config-enable-handbook-recipes", "config-enable-handbook-recipes-comment",
            v => v.EnableHandbookRecipeHelpers, (v, val) => v.EnableHandbookRecipeHelpers = val);
        Add<SeraphQoLClientConfig, bool>(registry, "client", "handbook", "EnableHandbookVariantScroll", SettingAuthority.Client, 1200,
            new BoolSettingPrimitive(), true, SettingConstraints.None, "config-enable-handbook-variant-scroll", "config-enable-handbook-variant-scroll-comment",
            v => v.EnableHandbookVariantScroll, (v, val) => v.EnableHandbookVariantScroll = val);
        Add<SeraphQoLClientConfig, bool>(registry, "client", "handbook", "EnableHandbookGridAutoFill", SettingAuthority.Client, 1300,
            new BoolSettingPrimitive(), true, SettingConstraints.None, "config-enable-handbook-autofill", "config-enable-handbook-autofill-comment",
            v => v.EnableHandbookGridAutoFill, (v, val) => v.EnableHandbookGridAutoFill = val);
        Add<SeraphQoLClientConfig, bool>(registry, "client", "handbook", "HandbookAutoFillSkipLockedSlots", SettingAuthority.Client, 1400,
            new BoolSettingPrimitive(), true, SettingConstraints.None, "config-handbook-autofill-skip-locked", "config-handbook-autofill-skip-locked-comment",
            v => v.HandbookAutoFillSkipLockedSlots, (v, val) => v.HandbookAutoFillSkipLockedSlots = val);
        Add<SeraphQoLClientConfig, bool>(registry, "client", "handbook", "HandbookAutoFillIncludeOpenChests", SettingAuthority.Client, 1500,
            new BoolSettingPrimitive(), true, SettingConstraints.None, "config-handbook-autofill-include-chests", "config-handbook-autofill-include-chests-comment",
            v => v.HandbookAutoFillIncludeOpenChests, (v, val) => v.HandbookAutoFillIncludeOpenChests = val);
        Add<SeraphQoLClientConfig, bool>(registry, "client", "handbook", "ShowHandbookToolWrenchAndDurability", SettingAuthority.Client, 1600,
            new BoolSettingPrimitive(), true, SettingConstraints.None, "config-handbook-tool-durability", "config-handbook-tool-durability-comment",
            v => v.ShowHandbookToolWrenchAndDurability, (v, val) => v.ShowHandbookToolWrenchAndDurability = val);
        Add<SeraphQoLClientConfig, bool>(registry, "client", "handbook", "ShowItemMaxStackTooltip", SettingAuthority.Client, 1700,
            new BoolSettingPrimitive(), true, SettingConstraints.None, "config-handbook-max-stack-tooltip", "config-handbook-max-stack-tooltip-comment",
            v => v.ShowItemMaxStackTooltip, (v, val) => v.ShowItemMaxStackTooltip = val);
        Add<SeraphQoLClientConfig, bool>(registry, "client", "handbook", "HighlightMissingHandbookIngredients", SettingAuthority.Client, 1800,
            new BoolSettingPrimitive(), true, SettingConstraints.None, "config-handbook-missing-highlight", "config-handbook-missing-highlight-comment",
            v => v.HighlightMissingHandbookIngredients, (v, val) => v.HighlightMissingHandbookIngredients = val);
        Add<SeraphQoLClientConfig, bool>(registry, "client", "handbook", "HandbookSearchNearbyContainers", SettingAuthority.Client, 1900,
            new BoolSettingPrimitive(), true, SettingConstraints.None, "config-handbook-search-nearby", "config-handbook-search-nearby-comment",
            v => v.HandbookSearchNearbyContainers, (v, val) => v.HandbookSearchNearbyContainers = val);
        Add<SeraphQoLClientConfig, int>(registry, "client", "handbook", "HandbookSearchRadius", SettingAuthority.Client, 2000,
            new IntSettingPrimitive(), 6, SettingConstraints.Range(4, 10, 1), "config-handbook-search-radius", "config-handbook-search-radius-comment",
            v => v.HandbookSearchRadius, (v, val) => v.HandbookSearchRadius = val);
        Add<SeraphQoLClientConfig, bool>(registry, "client", "exploration", "EnableGroundItemHighlight", SettingAuthority.Client, 1100,
            new BoolSettingPrimitive(), true, SettingConstraints.None, "config-enable-ground-highlight", "config-enable-ground-highlight-comment",
            v => v.EnableGroundItemHighlight, (v, val) => v.EnableGroundItemHighlight = val);
        Add<SeraphQoLClientConfig, bool>(registry, "client", "exploration", "AlwaysHighlightGroundItems", SettingAuthority.Client, 1200,
            new BoolSettingPrimitive(), false, SettingConstraints.None, "config-always-highlight-ground", "config-always-highlight-ground-comment",
            v => v.AlwaysHighlightGroundItems, (v, val) => v.AlwaysHighlightGroundItems = val);
        Add<SeraphQoLClientConfig, bool>(registry, "client", "exploration", "ShowGroundItemNamesOnSneak", SettingAuthority.Client, 1300,
            new BoolSettingPrimitive(), true, SettingConstraints.None, "config-show-ground-names-sneak", "config-show-ground-names-sneak-comment",
            v => v.ShowGroundItemNamesOnSneak, (v, val) => v.ShowGroundItemNamesOnSneak = val);
        Add<SeraphQoLClientConfig, int>(registry, "client", "exploration", "GroundItemHighlightRadius", SettingAuthority.Client, 1400,
            new IntSettingPrimitive(), 16, SettingConstraints.Range(4, 48, 1), "config-ground-highlight-radius", "config-ground-highlight-radius-comment",
            v => v.GroundItemHighlightRadius, (v, val) => v.GroundItemHighlightRadius = val);
        Add<SeraphQoLClientConfig, double>(registry, "client", "exploration", "GroundItemHighlightDurationSeconds", SettingAuthority.Client, 1500,
            new FloatSettingPrimitive(), 2.5, SettingConstraints.Range(0, 60, 0.5), "config-ground-highlight-duration", "config-ground-highlight-duration-comment",
            v => v.GroundItemHighlightDurationSeconds, (v, val) => v.GroundItemHighlightDurationSeconds = val);
        Add<SeraphQoLClientConfig, bool>(registry, "client", "exploration", "EnableProjectileTracker", SettingAuthority.Client, 1600,
            new BoolSettingPrimitive(), true, SettingConstraints.None, "config-enable-projectile-tracker", "config-enable-projectile-tracker-comment",
            v => v.EnableProjectileTracker, (v, val) => v.EnableProjectileTracker = val);
        Add<SeraphQoLClientConfig, int>(registry, "client", "exploration", "ProjectileWaypointTimeoutSeconds", SettingAuthority.Client, 1700,
            new IntSettingPrimitive(), 300, SettingConstraints.Range(0, 3600, 30), "config-projectile-waypoint-timeout", "config-projectile-waypoint-timeout-comment",
            v => v.ProjectileWaypointTimeoutSeconds, (v, val) => v.ProjectileWaypointTimeoutSeconds = val);
        Add<SeraphQoLClientConfig, bool>(registry, "client", "resource-particles", "EnableResourceParticles", SettingAuthority.Client, 1100,
            new BoolSettingPrimitive(), true, SettingConstraints.None, "config-enable-resource-particles", "config-enable-resource-particles-comment",
            v => v.EnableResourceParticles, (v, val) => v.EnableResourceParticles = val);
        Add<SeraphQoLClientConfig, bool>(registry, "client", "resource-particles", "HighlightResinParticles", SettingAuthority.Client, 1200,
            new BoolSettingPrimitive(), true, SettingConstraints.None, "config-highlight-resin", "config-highlight-resin-comment",
            v => v.HighlightResinParticles, (v, val) => v.HighlightResinParticles = val);
        Add<SeraphQoLClientConfig, bool>(registry, "client", "resource-particles", "HighlightTerraPretaParticles", SettingAuthority.Client, 1300,
            new BoolSettingPrimitive(), true, SettingConstraints.None, "config-highlight-terrapreta", "config-highlight-terrapreta-comment",
            v => v.HighlightTerraPretaParticles, (v, val) => v.HighlightTerraPretaParticles = val);
        Add<SeraphQoLClientConfig, bool>(registry, "client", "resource-particles", "HighlightMeteoricIronParticles", SettingAuthority.Client, 1400,
            new BoolSettingPrimitive(), true, SettingConstraints.None, "config-highlight-meteoric-iron", "config-highlight-meteoric-iron-comment",
            v => v.HighlightMeteoricIronParticles, (v, val) => v.HighlightMeteoricIronParticles = val);
        Add<SeraphQoLClientConfig, bool>(registry, "client", "resource-particles", "HighlightRuinedChestParticles", SettingAuthority.Client, 1500,
            new BoolSettingPrimitive(), true, SettingConstraints.None, "config-highlight-ruined-chest", "config-highlight-ruined-chest-comment",
            v => v.HighlightRuinedChestParticles, (v, val) => v.HighlightRuinedChestParticles = val);
        Add<SeraphQoLClientConfig, bool>(registry, "client", "resource-particles", "HighlightCrackedVesselParticles", SettingAuthority.Client, 1600,
            new BoolSettingPrimitive(), true, SettingConstraints.None, "config-highlight-cracked-vessel", "config-highlight-cracked-vessel-comment",
            v => v.HighlightCrackedVesselParticles, (v, val) => v.HighlightCrackedVesselParticles = val);
        Add<SeraphQoLClientConfig, bool>(registry, "client", "resource-particles", "HighlightBonySoilParticles", SettingAuthority.Client, 1700,
            new BoolSettingPrimitive(), false, SettingConstraints.None, "config-highlight-bony-soil", "config-highlight-bony-soil-comment",
            v => v.HighlightBonySoilParticles, (v, val) => v.HighlightBonySoilParticles = val);
        Add<SeraphQoLClientConfig, bool>(registry, "client", "animal-indicators", "EnableAnimalSexIndicators", SettingAuthority.Client, 1100,
            new BoolSettingPrimitive(), true, SettingConstraints.None, "config-enable-animal-sex-indicators", "config-enable-animal-sex-indicators-comment",
            v => v.EnableAnimalSexIndicators, (v, val) => v.EnableAnimalSexIndicators = val);
        Add<SeraphQoLClientConfig, bool>(registry, "client", "animal-indicators", "AnimalIndicatorIncludeWild", SettingAuthority.Client, 1200,
            new BoolSettingPrimitive(), false, SettingConstraints.None, "config-animal-indicator-wild", "config-animal-indicator-wild-comment",
            v => v.AnimalIndicatorIncludeWild, (v, val) => v.AnimalIndicatorIncludeWild = val);
        Add<SeraphQoLClientConfig, int>(registry, "client", "animal-indicators", "AnimalIndicatorRange", SettingAuthority.Client, 1300,
            new IntSettingPrimitive(), 12, SettingConstraints.Range(2, 24, 1), "config-animal-indicator-range", "config-animal-indicator-range-comment",
            v => v.AnimalIndicatorRange, (v, val) => v.AnimalIndicatorRange = val);
        Add<SeraphQoLClientConfig, double>(registry, "client", "animal-indicators", "AnimalIndicatorOpacity", SettingAuthority.Client, 1400,
            new FloatSettingPrimitive(), 0.9, SettingConstraints.Range(0.2, 1, 0.05), "config-animal-indicator-opacity", "config-animal-indicator-opacity-comment",
            v => v.AnimalIndicatorOpacity, (v, val) => v.AnimalIndicatorOpacity = val);
        Add<SeraphQoLClientConfig, double>(registry, "client", "animal-indicators", "AnimalIndicatorScale", SettingAuthority.Client, 1500,
            new FloatSettingPrimitive(), 1.0, SettingConstraints.Range(0.5, 2, 0.05), "config-animal-indicator-scale", "config-animal-indicator-scale-comment",
            v => v.AnimalIndicatorScale, (v, val) => v.AnimalIndicatorScale = val);
        Add<SeraphQoLClientConfig, bool>(registry, "client", "health-bars", "EnableEntityHealthBars", SettingAuthority.Client, 1100,
            new BoolSettingPrimitive(), true, SettingConstraints.None, "config-enable-entity-health-bars", "config-enable-entity-health-bars-comment",
            v => v.EnableEntityHealthBars, (v, val) => v.EnableEntityHealthBars = val);
        Add<SeraphQoLClientConfig, bool>(registry, "client", "health-bars", "HealthBarShowHostiles", SettingAuthority.Client, 1200,
            new BoolSettingPrimitive(), true, SettingConstraints.None, "config-healthbar-hostiles", "config-healthbar-hostiles-comment",
            v => v.HealthBarShowHostiles, (v, val) => v.HealthBarShowHostiles = val);
        Add<SeraphQoLClientConfig, bool>(registry, "client", "health-bars", "HealthBarShowPassiveFauna", SettingAuthority.Client, 1300,
            new BoolSettingPrimitive(), true, SettingConstraints.None, "config-healthbar-passive-fauna", "config-healthbar-passive-fauna-comment",
            v => v.HealthBarShowPassiveFauna, (v, val) => v.HealthBarShowPassiveFauna = val);
        Add<SeraphQoLClientConfig, bool>(registry, "client", "health-bars", "HealthBarShowTradersAndNpcs", SettingAuthority.Client, 1400,
            new BoolSettingPrimitive(), false, SettingConstraints.None, "config-healthbar-traders-npcs", "config-healthbar-traders-npcs-comment",
            v => v.HealthBarShowTradersAndNpcs, (v, val) => v.HealthBarShowTradersAndNpcs = val);
        Add<SeraphQoLClientConfig, bool>(registry, "client", "health-bars", "HealthBarShowPlayers", SettingAuthority.Client, 1500,
            new BoolSettingPrimitive(), false, SettingConstraints.None, "config-healthbar-players", "config-healthbar-players-comment",
            v => v.HealthBarShowPlayers, (v, val) => v.HealthBarShowPlayers = val);
        Add<SeraphQoLClientConfig, bool>(registry, "client", "health-bars", "HealthBarOnlyWhenDamaged", SettingAuthority.Client, 1600,
            new BoolSettingPrimitive(), false, SettingConstraints.None, "config-healthbar-only-damaged", "config-healthbar-only-damaged-comment",
            v => v.HealthBarOnlyWhenDamaged, (v, val) => v.HealthBarOnlyWhenDamaged = val);
        Add<SeraphQoLClientConfig, bool>(registry, "client", "health-bars", "HealthBarRequireSneak", SettingAuthority.Client, 1700,
            new BoolSettingPrimitive(), false, SettingConstraints.None, "config-healthbar-require-sneak", "config-healthbar-require-sneak-comment",
            v => v.HealthBarRequireSneak, (v, val) => v.HealthBarRequireSneak = val);
        Add<SeraphQoLClientConfig, bool>(registry, "client", "health-bars", "HealthBarAlwaysShow", SettingAuthority.Client, 1800,
            new BoolSettingPrimitive(), false, SettingConstraints.None, "config-healthbar-always-show", "config-healthbar-always-show-comment",
            v => v.HealthBarAlwaysShow, (v, val) => v.HealthBarAlwaysShow = val);
        Add<SeraphQoLClientConfig, double>(registry, "client", "health-bars", "HealthBarLingerSeconds", SettingAuthority.Client, 1900,
            new FloatSettingPrimitive(), 2.5, SettingConstraints.Range(0, 30, 0.5), "config-healthbar-linger-seconds", "config-healthbar-linger-seconds-comment",
            v => v.HealthBarLingerSeconds, (v, val) => v.HealthBarLingerSeconds = val);
        Add<SeraphQoLClientConfig, int>(registry, "client", "health-bars", "HealthBarRange", SettingAuthority.Client, 2000,
            new IntSettingPrimitive(), 18, SettingConstraints.Range(4, 32, 1), "config-healthbar-range", "config-healthbar-range-comment",
            v => v.HealthBarRange, (v, val) => v.HealthBarRange = val);
        void IndicatorToggle(string id, int order, string key, bool initial,
            Func<SeraphQoLClientConfig, bool> get, Action<SeraphQoLClientConfig, bool> set) =>
            Add(registry, "client", "interaction", id, SettingAuthority.Client, order,
                new BoolSettingPrimitive(), initial, SettingConstraints.None,
                $"config-interaction-{key}", $"config-interaction-{key}-comment", get, set);

        IndicatorToggle(nameof(SeraphQoLClientConfig.EnableInteractionIndicator), 1100, "enabled", true,
            v => v.EnableInteractionIndicator, (v, b) => v.EnableInteractionIndicator = b);
        IndicatorToggle(nameof(SeraphQoLClientConfig.InteractionProgress), 1200, "progress", true,
            v => v.InteractionProgress, (v, b) => v.InteractionProgress = b);
        IndicatorToggle(nameof(SeraphQoLClientConfig.InteractionName), 1300, "name", true,
            v => v.InteractionName, (v, b) => v.InteractionName = b);
        IndicatorToggle(nameof(SeraphQoLClientConfig.InteractionWarnings), 1400, "warnings", true,
            v => v.InteractionWarnings, (v, b) => v.InteractionWarnings = b);
        IndicatorToggle(nameof(SeraphQoLClientConfig.InteractionWarningsOnly), 1500, "only", false,
            v => v.InteractionWarningsOnly, (v, b) => v.InteractionWarningsOnly = b);
        Add<SeraphQoLClientConfig, int>(registry, "client", "interaction", "InteractionSize", SettingAuthority.Client, 1700,
            new IntSettingPrimitive(), 24, SettingConstraints.Range(16, 48, 1), "config-interaction-size", "config-interaction-size-comment",
            v => v.InteractionSize, (v, n) => v.InteractionSize = n);
        Add<SeraphQoLClientConfig, int>(registry, "client", "interaction", "InteractionOpacity", SettingAuthority.Client, 1800,
            new IntSettingPrimitive(), 95, SettingConstraints.Range(20, 100, 5), "config-interaction-opacity", "config-interaction-opacity-comment",
            v => v.InteractionOpacity, (v, n) => v.InteractionOpacity = n);

        Add<SeraphQoLClientConfig, bool>(registry, "client", "beehive-alert", "EnableBeehiveAlert", SettingAuthority.Client, 1100,
            new BoolSettingPrimitive(), true, SettingConstraints.None, "config-enable-beehive-alert", "config-enable-beehive-alert-comment",
            v => v.EnableBeehiveAlert, (v, val) => v.EnableBeehiveAlert = val);
        Add<SeraphQoLClientConfig, int>(registry, "client", "beehive-alert", "BeehiveAlertRadius", SettingAuthority.Client, 1200,
            new IntSettingPrimitive(), 12, SettingConstraints.Range(4, 40, 1), "config-beehive-alert-radius", "config-beehive-alert-radius-comment",
            v => v.BeehiveAlertRadius, (v, val) => v.BeehiveAlertRadius = val);
        Add<SeraphQoLClientConfig, int>(registry, "client", "beehive-alert", "BeehiveAlertVerticalRange", SettingAuthority.Client, 1300,
            new IntSettingPrimitive(), 5, SettingConstraints.Range(1, 16, 1), "config-beehive-alert-vertical-range", "config-beehive-alert-vertical-range-comment",
            v => v.BeehiveAlertVerticalRange, (v, val) => v.BeehiveAlertVerticalRange = val);
        Add<SeraphQoLClientConfig, int>(registry, "client", "beehive-alert", "BeehiveAlertIconSize", SettingAuthority.Client, 1400,
            new IntSettingPrimitive(), 20, SettingConstraints.Range(12, 96, 2), "config-beehive-alert-icon-size", "config-beehive-alert-icon-size-comment",
            v => v.BeehiveAlertIconSize, (v, val) => v.BeehiveAlertIconSize = val);
        Add<SeraphQoLClientConfig, int>(registry, "client", "beehive-alert", "BeehiveAlertFontSize", SettingAuthority.Client, 1500,
            new IntSettingPrimitive(), 14, SettingConstraints.Range(10, 40, 1), "config-beehive-alert-font-size", "config-beehive-alert-font-size-comment",
            v => v.BeehiveAlertFontSize, (v, val) => v.BeehiveAlertFontSize = val);
        Add<SeraphQoLClientConfig, int>(registry, "client", "beehive-alert", "BeehiveAlertCooldownMs", SettingAuthority.Client, 1600,
            new IntSettingPrimitive(), 3000, SettingConstraints.Range(0, 30000, 500), "config-beehive-alert-cooldown", "config-beehive-alert-cooldown-comment",
            v => v.BeehiveAlertCooldownMs, (v, val) => v.BeehiveAlertCooldownMs = val);
        Add<SeraphQoLClientConfig, bool>(registry, "client", "beehive-alert", "BeehiveAlertShowDistance", SettingAuthority.Client, 1700,
            new BoolSettingPrimitive(), false, SettingConstraints.None, "config-beehive-alert-show-distance", "config-beehive-alert-show-distance-comment",
            v => v.BeehiveAlertShowDistance, (v, val) => v.BeehiveAlertShowDistance = val);
        Add<SeraphQoLClientConfig, bool>(registry, "client", "compass", "EnableCompass", SettingAuthority.Client, 1100,
            new BoolSettingPrimitive(), true, SettingConstraints.None, "config-enable-compass", "config-enable-compass-comment",
            v => v.EnableCompass, (v, val) => v.EnableCompass = val);
        Add<SeraphQoLClientConfig, bool>(registry, "client", "compass", "CompassShowOrdinals", SettingAuthority.Client, 1200,
            new BoolSettingPrimitive(), true, SettingConstraints.None, "config-compass-show-ordinals", "config-compass-show-ordinals-comment",
            v => v.CompassShowOrdinals, (v, val) => v.CompassShowOrdinals = val);
        Add<SeraphQoLClientConfig, bool>(registry, "client", "compass", "CompassShowWaypoints", SettingAuthority.Client, 1300,
            new BoolSettingPrimitive(), true, SettingConstraints.None, "config-compass-show-waypoints", "config-compass-show-waypoints-comment",
            v => v.CompassShowWaypoints, (v, val) => v.CompassShowWaypoints = val);
        Add<SeraphQoLClientConfig, bool>(registry, "client", "compass", "CompassShowDistance", SettingAuthority.Client, 1400,
            new BoolSettingPrimitive(), true, SettingConstraints.None, "config-compass-show-distance", "config-compass-show-distance-comment",
            v => v.CompassShowDistance, (v, val) => v.CompassShowDistance = val);
        Add<SeraphQoLClientConfig, bool>(registry, "client", "compass", "CompassShowUnpinned", SettingAuthority.Client, 1500,
            new BoolSettingPrimitive(), false, SettingConstraints.None, "config-compass-show-unpinned", "config-compass-show-unpinned-comment",
            v => v.CompassShowUnpinned, (v, val) => v.CompassShowUnpinned = val);
        Add<SeraphQoLClientConfig, int>(registry, "client", "compass", "CompassMaxWaypointDistance", SettingAuthority.Client, 1600,
            new IntSettingPrimitive(), 0, SettingConstraints.Range(0, 100000, 500), "config-compass-max-waypoint-distance", "config-compass-max-waypoint-distance-comment",
            v => v.CompassMaxWaypointDistance, (v, val) => v.CompassMaxWaypointDistance = val);
        Add<SeraphQoLClientConfig, int>(registry, "client", "compass", "CompassVerticalOffset", SettingAuthority.Client, 1700,
            new IntSettingPrimitive(), 72, SettingConstraints.Range(32, 400, 1), "config-compass-vertical-offset", "config-compass-vertical-offset-comment",
            v => v.CompassVerticalOffset, (v, val) => v.CompassVerticalOffset = val);
        Add<SeraphQoLClientConfig, int>(registry, "client", "compass", "CompassHorizontalMargin", SettingAuthority.Client, 1800,
            new IntSettingPrimitive(), 25, SettingConstraints.Range(0, 45, 1), "config-compass-horizontal-margin", "config-compass-horizontal-margin-comment",
            v => v.CompassHorizontalMargin, (v, val) => v.CompassHorizontalMargin = val);
        Add<SeraphQoLClientConfig, double>(registry, "client", "compass", "CompassScale", SettingAuthority.Client, 1900,
            new FloatSettingPrimitive(), 1.0, SettingConstraints.Range(0.6, 2, 0.05), "config-compass-scale", "config-compass-scale-comment",
            v => v.CompassScale, (v, val) => v.CompassScale = val);
        Add<SeraphQoLClientConfig, double>(registry, "client", "compass", "CompassOpacity", SettingAuthority.Client, 2000,
            new FloatSettingPrimitive(), 0.92, SettingConstraints.Range(0.2, 1, 0.05), "config-compass-opacity", "config-compass-opacity-comment",
            v => v.CompassOpacity, (v, val) => v.CompassOpacity = val);
        Add<SeraphQoLServerConfig, bool>(registry, "server", "server-policy", "EnableInventoryManagement", SettingAuthority.Server, 1100,
            new BoolSettingPrimitive(), true, SettingConstraints.None, "config-enable-inventory-management", "config-enable-inventory-management-comment",
            v => v.EnableInventoryManagement, (v, val) => v.EnableInventoryManagement = val);
        Add<SeraphQoLServerConfig, bool>(registry, "server", "server-policy", "AllowSortingRuinedContainers", SettingAuthority.Server, 1200,
            new BoolSettingPrimitive(), false, SettingConstraints.None, "config-allow-sorting-ruined-containers", "config-allow-sorting-ruined-containers-comment",
            v => v.AllowSortingRuinedContainers, (v, val) => v.AllowSortingRuinedContainers = val);
        Add<SeraphQoLServerConfig, bool>(registry, "server", "server-policy", "EnableStoreNearby", SettingAuthority.Server, 1300,
            new BoolSettingPrimitive(), true, SettingConstraints.None, "config-enable-store-nearby", "config-enable-store-nearby-comment",
            v => v.EnableStoreNearby, (v, val) => v.EnableStoreNearby = val);
        Add<SeraphQoLServerConfig, int>(registry, "server", "server-policy", "StoreNearbyRadius", SettingAuthority.Server, 1400,
            new IntSettingPrimitive(), 6, SettingConstraints.Range(1, 16, 1), "config-store-nearby-radius", "config-store-nearby-radius-comment",
            v => v.StoreNearbyRadius, (v, val) => v.StoreNearbyRadius = val);
        Add<SeraphQoLServerConfig, bool>(registry, "server", "server-policy", "RequireLandClaimPermission", SettingAuthority.Server, 1500,
            new BoolSettingPrimitive(), true, SettingConstraints.None, "config-require-land-claim", "config-require-land-claim-comment",
            v => v.RequireLandClaimPermission, (v, val) => v.RequireLandClaimPermission = val);
        Add<SeraphQoLServerConfig, bool>(registry, "server", "server-policy", "AllowHotbarRefill", SettingAuthority.Server, 1600,
            new BoolSettingPrimitive(), true, SettingConstraints.None, "config-allow-hotbar-refill", "config-allow-hotbar-refill-comment",
            v => v.AllowHotbarRefill, (v, val) => v.AllowHotbarRefill = val);
        Add<SeraphQoLServerConfig, bool>(registry, "server", "server-policy", "AllowProjectileTracker", SettingAuthority.Server, 1700,
            new BoolSettingPrimitive(), true, SettingConstraints.None, "config-allow-projectile-tracker", "config-allow-projectile-tracker-comment",
            v => v.AllowProjectileTracker, (v, val) => v.AllowProjectileTracker = val);
        Add<SeraphQoLServerConfig, bool>(registry, "server", "server-policy", "AllowHandbookNearbyCrafting", SettingAuthority.Server, 1800,
            new BoolSettingPrimitive(), true, SettingConstraints.None, "config-allow-handbook-nearby", "config-allow-handbook-nearby-comment",
            v => v.AllowHandbookNearbyCrafting, (v, val) => v.AllowHandbookNearbyCrafting = val);
        Add<SeraphQoLServerConfig, bool>(registry, "server", "server-policy", "EnableServerDebugLogging", SettingAuthority.Server, 1900,
            new BoolSettingPrimitive(), false, SettingConstraints.None, "config-enable-server-debug-logging", "config-enable-server-debug-logging-comment",
            v => v.EnableServerDebugLogging, (v, val) => v.EnableServerDebugLogging = val);
        Add<SeraphQoLServerConfig, bool>(registry, "server", "bloomery", "EnableBloomeryCalculator", SettingAuthority.Server, 1100,
            new BoolSettingPrimitive(), true, SettingConstraints.None, "config-enable-bloomery-calculator", "config-enable-bloomery-calculator-comment",
            v => v.EnableBloomeryCalculator, (v, val) => v.EnableBloomeryCalculator = val);
        Add<SeraphQoLServerConfig, bool>(registry, "server", "bloomery", "BloomeryMixedFuelEnabled", SettingAuthority.Server, 1200,
            new BoolSettingPrimitive(), true, SettingConstraints.None, "config-bloomery-mixed-fuel", "config-bloomery-mixed-fuel-comment",
            v => v.BloomeryMixedFuelEnabled, (v, val) => v.BloomeryMixedFuelEnabled = val);
        Add<SeraphQoLServerConfig, bool>(registry, "server", "bloomery", "BloomeryAllowMenuWhileBurning", SettingAuthority.Server, 1300,
            new BoolSettingPrimitive(), false, SettingConstraints.None, "config-bloomery-menu-while-burning", "config-bloomery-menu-while-burning-comment",
            v => v.BloomeryAllowMenuWhileBurning, (v, val) => v.BloomeryAllowMenuWhileBurning = val);
        Add<SeraphQoLServerConfig, bool>(registry, "server", "bloomery", "BloomeryAllowEarlyExtinguish", SettingAuthority.Server, 1400,
            new BoolSettingPrimitive(), false, SettingConstraints.None, "config-bloomery-early-extinguish", "config-bloomery-early-extinguish-comment",
            v => v.BloomeryAllowEarlyExtinguish, (v, val) => v.BloomeryAllowEarlyExtinguish = val);
        Add<SeraphQoLServerConfig, bool>(registry, "server", "bloomery", "BloomeryFastIgnition", SettingAuthority.Server, 1500,
            new BoolSettingPrimitive(), false, SettingConstraints.None, "config-bloomery-fast-ignition", "config-bloomery-fast-ignition-comment",
            v => v.BloomeryFastIgnition, (v, val) => v.BloomeryFastIgnition = val);
        Add<SeraphQoLServerConfig, int>(registry, "server", "bloomery", "BloomeryCapacityMultiplier", SettingAuthority.Server, 1600,
            new IntSettingPrimitive(), 1, SettingConstraints.Range(1, 4, 1), "config-bloomery-capacity-multiplier", "config-bloomery-capacity-multiplier-comment",
            v => v.BloomeryCapacityMultiplier, (v, val) => v.BloomeryCapacityMultiplier = val);
        Add<SeraphQoLServerConfig, FaunaPreset>(registry, "server", "fauna", "FaunaPreset", SettingAuthority.Server, 1100,
            new EnumSettingPrimitive<FaunaPreset>(), FaunaPreset.Vanilla, SettingConstraints.Choice(Enum.GetNames<FaunaPreset>()), "config-fauna-preset", "config-fauna-preset-comment",
            v => v.FaunaPreset, (v, val) => v.FaunaPreset = val);
        Add<SeraphQoLServerConfig, bool>(registry, "server", "fauna", "EnableFaunaRebalance", SettingAuthority.Server, 1200,
            new BoolSettingPrimitive(), false, SettingConstraints.None, "config-enable-fauna-rebalance", "config-enable-fauna-rebalance-comment",
            v => v.EnableFaunaRebalance, (v, val) => v.EnableFaunaRebalance = val);
        Add<SeraphQoLServerConfig, double>(registry, "server", "fauna", "SmallPreyHealthMultiplier", SettingAuthority.Server, 1300,
            new FloatSettingPrimitive(), 1.0, SettingConstraints.Range(0.1, 10, 0.05), "config-small-prey-health", "config-small-prey-health-comment",
            v => v.SmallPreyHealthMultiplier, (v, val) => v.SmallPreyHealthMultiplier = val);
        Add<SeraphQoLServerConfig, double>(registry, "server", "fauna", "MediumLargePreyHealthMultiplier", SettingAuthority.Server, 1400,
            new FloatSettingPrimitive(), 1.0, SettingConstraints.Range(0.1, 10, 0.05), "config-medium-large-prey-health", "config-medium-large-prey-health-comment",
            v => v.MediumLargePreyHealthMultiplier, (v, val) => v.MediumLargePreyHealthMultiplier = val);
        Add<SeraphQoLServerConfig, double>(registry, "server", "fauna", "PredatorHealthMultiplier", SettingAuthority.Server, 1500,
            new FloatSettingPrimitive(), 1.0, SettingConstraints.Range(0.1, 10, 0.05), "config-predator-health", "config-predator-health-comment",
            v => v.PredatorHealthMultiplier, (v, val) => v.PredatorHealthMultiplier = val);
        Add<SeraphQoLServerConfig, double>(registry, "server", "fauna", "MeatDropMultiplier", SettingAuthority.Server, 1600,
            new FloatSettingPrimitive(), 1.0, SettingConstraints.Range(0.1, 10, 0.05), "config-meat-drop-mult", "config-meat-drop-mult-comment",
            v => v.MeatDropMultiplier, (v, val) => v.MeatDropMultiplier = val);
        Add<SeraphQoLServerConfig, double>(registry, "server", "fauna", "FatDropMultiplier", SettingAuthority.Server, 1700,
            new FloatSettingPrimitive(), 1.0, SettingConstraints.Range(0.1, 10, 0.05), "config-fat-drop-mult", "config-fat-drop-mult-comment",
            v => v.FatDropMultiplier, (v, val) => v.FatDropMultiplier = val);
        Add<SeraphQoLServerConfig, double>(registry, "server", "fauna", "HideDropMultiplier", SettingAuthority.Server, 1800,
            new FloatSettingPrimitive(), 1.0, SettingConstraints.Range(0.1, 10, 0.05), "config-hide-drop-mult", "config-hide-drop-mult-comment",
            v => v.HideDropMultiplier, (v, val) => v.HideDropMultiplier = val);
        Add<SeraphQoLServerConfig, double>(registry, "server", "fauna", "ByproductDropMultiplier", SettingAuthority.Server, 1900,
            new FloatSettingPrimitive(), 1.0, SettingConstraints.Range(0.1, 10, 0.05), "config-byproduct-drop-mult", "config-byproduct-drop-mult-comment",
            v => v.ByproductDropMultiplier, (v, val) => v.ByproductDropMultiplier = val);
        Add<SeraphQoLServerConfig, bool>(registry, "server", "fauna", "ScaleDomesticatedHealth", SettingAuthority.Server, 2000,
            new BoolSettingPrimitive(), false, SettingConstraints.None, "config-scale-domesticated-health", "config-scale-domesticated-health-comment",
            v => v.ScaleDomesticatedHealth, (v, val) => v.ScaleDomesticatedHealth = val);
        Add<SeraphQoLServerConfig, bool>(registry, "server", "fauna", "ScaleDomesticatedDrops", SettingAuthority.Server, 2100,
            new BoolSettingPrimitive(), false, SettingConstraints.None, "config-scale-domesticated-drops", "config-scale-domesticated-drops-comment",
            v => v.ScaleDomesticatedDrops, (v, val) => v.ScaleDomesticatedDrops = val);
        Add<SeraphQoLServerConfig, bool>(registry, "server", "fauna", "IncludeAquaticFauna", SettingAuthority.Server, 2200,
            new BoolSettingPrimitive(), false, SettingConstraints.None, "config-include-aquatic-fauna", "config-include-aquatic-fauna-comment",
            v => v.IncludeAquaticFauna, (v, val) => v.IncludeAquaticFauna = val);
        Add<SeraphQoLServerConfig, StackSizePreset>(registry, "server", "stack-sizes", "StackSizePreset", SettingAuthority.Server, 1100,
            new EnumSettingPrimitive<StackSizePreset>(), StackSizePreset.Vanilla, SettingConstraints.Choice(Enum.GetNames<StackSizePreset>()), "config-stack-size-preset", "config-stack-size-preset-comment",
            v => v.StackSizePreset, (v, val) => v.StackSizePreset = val);
        Add<SeraphQoLServerConfig, bool>(registry, "server", "stack-sizes", "EnableStackSizeModifier", SettingAuthority.Server, 1200,
            new BoolSettingPrimitive(), false, SettingConstraints.None, "config-enable-stack-size-modifier", "config-enable-stack-size-modifier-comment",
            v => v.EnableStackSizeModifier, (v, val) => v.EnableStackSizeModifier = val);
        Add<SeraphQoLServerConfig, double>(registry, "server", "stack-sizes", "GlobalStackMultiplier", SettingAuthority.Server, 1300,
            new FloatSettingPrimitive(), 1.0, SettingConstraints.Range(0.25, 16, 0.25), "config-global-stack-multiplier", "config-global-stack-multiplier-comment",
            v => v.GlobalStackMultiplier, (v, val) => v.GlobalStackMultiplier = val);
        Add<SeraphQoLServerConfig, double>(registry, "server", "stack-sizes", "BuildingBlocksStackMultiplier", SettingAuthority.Server, 1400,
            new FloatSettingPrimitive(), 1.0, SettingConstraints.Range(0.25, 16, 0.25), "config-building-blocks-stack-mult", "config-building-blocks-stack-mult-comment",
            v => v.BuildingBlocksStackMultiplier, (v, val) => v.BuildingBlocksStackMultiplier = val);
        Add<SeraphQoLServerConfig, double>(registry, "server", "stack-sizes", "ResourcesStackMultiplier", SettingAuthority.Server, 1500,
            new FloatSettingPrimitive(), 1.0, SettingConstraints.Range(0.25, 16, 0.25), "config-resources-stack-mult", "config-resources-stack-mult-comment",
            v => v.ResourcesStackMultiplier, (v, val) => v.ResourcesStackMultiplier = val);
        Add<SeraphQoLServerConfig, double>(registry, "server", "stack-sizes", "FoodStackMultiplier", SettingAuthority.Server, 1600,
            new FloatSettingPrimitive(), 1.0, SettingConstraints.Range(0.25, 16, 0.25), "config-food-stack-mult", "config-food-stack-mult-comment",
            v => v.FoodStackMultiplier, (v, val) => v.FoodStackMultiplier = val);
        Add<SeraphQoLServerConfig, double>(registry, "server", "stack-sizes", "MiscStackMultiplier", SettingAuthority.Server, 1700,
            new FloatSettingPrimitive(), 1.0, SettingConstraints.Range(0.25, 16, 0.25), "config-misc-stack-mult", "config-misc-stack-mult-comment",
            v => v.MiscStackMultiplier, (v, val) => v.MiscStackMultiplier = val);
        Add<SeraphQoLServerConfig, bool>(registry, "server", "stack-sizes", "AllowUnstackableContainersAndFurniture", SettingAuthority.Server, 1800,
            new BoolSettingPrimitive(), false, SettingConstraints.None, "config-allow-unstackable-containers", "config-allow-unstackable-containers-comment",
            v => v.AllowUnstackableContainersAndFurniture, (v, val) => v.AllowUnstackableContainersAndFurniture = val);
        Add<SeraphQoLServerConfig, int>(registry, "server", "stack-sizes", "EmptyContainersMaxStack", SettingAuthority.Server, 1900,
            new IntSettingPrimitive(), 1, SettingConstraints.Range(1, 256, 1), "config-empty-containers-max-stack", "config-empty-containers-max-stack-comment",
            v => v.EmptyContainersMaxStack, (v, val) => v.EmptyContainersMaxStack = val);
        Add<SeraphQoLServerConfig, int>(registry, "server", "stack-sizes", "FurnitureUtilityMaxStack", SettingAuthority.Server, 2000,
            new IntSettingPrimitive(), 1, SettingConstraints.Range(1, 256, 1), "config-furniture-utility-max-stack", "config-furniture-utility-max-stack-comment",
            v => v.FurnitureUtilityMaxStack, (v, val) => v.FurnitureUtilityMaxStack = val);
        Add<SeraphQoLServerConfig, int>(registry, "server", "stack-sizes", "ClothingMaxStack", SettingAuthority.Server, 2100,
            new IntSettingPrimitive(), 1, SettingConstraints.Range(1, 256, 1), "config-clothing-max-stack", "config-clothing-max-stack-comment",
            v => v.ClothingMaxStack, (v, val) => v.ClothingMaxStack = val);
        Add<SeraphQoLServerConfig, int>(registry, "server", "stack-sizes", "MaxStackSizeCap", SettingAuthority.Server, 2200,
            new IntSettingPrimitive(), 512, SettingConstraints.Range(16, 20000, 16), "config-max-stack-size-cap", "config-max-stack-size-cap-comment",
            v => v.MaxStackSizeCap, (v, val) => v.MaxStackSizeCap = val);
        Add<SeraphQoLServerConfig, BackpackPreset>(registry, "server", "backpacks", "BackpackPreset", SettingAuthority.Server, 1100,
            new EnumSettingPrimitive<BackpackPreset>(), BackpackPreset.Vanilla, SettingConstraints.Choice(Enum.GetNames<BackpackPreset>()), "config-backpack-preset", "config-backpack-preset-comment",
            v => v.BackpackPreset, (v, val) => v.BackpackPreset = val);
        Add<SeraphQoLServerConfig, bool>(registry, "server", "backpacks", "EnableBackpackExpansion", SettingAuthority.Server, 1200,
            new BoolSettingPrimitive(), false, SettingConstraints.None, "config-enable-backpack-expansion", "config-enable-backpack-expansion-comment",
            v => v.EnableBackpackExpansion, (v, val) => v.EnableBackpackExpansion = val);
        Add<SeraphQoLServerConfig, double>(registry, "server", "backpacks", "GlobalBackpackMultiplier", SettingAuthority.Server, 1300,
            new FloatSettingPrimitive(), 1.0, SettingConstraints.Range(0.5, 8, 0.25), "config-global-backpack-multiplier", "config-global-backpack-multiplier-comment",
            v => v.GlobalBackpackMultiplier, (v, val) => v.GlobalBackpackMultiplier = val);
        Add<SeraphQoLServerConfig, double>(registry, "server", "backpacks", "StandardBackpacksMultiplier", SettingAuthority.Server, 1400,
            new FloatSettingPrimitive(), 1.0, SettingConstraints.Range(0.5, 8, 0.25), "config-standard-backpacks-mult", "config-standard-backpacks-mult-comment",
            v => v.StandardBackpacksMultiplier, (v, val) => v.StandardBackpacksMultiplier = val);
        Add<SeraphQoLServerConfig, double>(registry, "server", "backpacks", "SpecializedBagsMultiplier", SettingAuthority.Server, 1500,
            new FloatSettingPrimitive(), 1.0, SettingConstraints.Range(0.5, 8, 0.25), "config-specialized-bags-mult", "config-specialized-bags-mult-comment",
            v => v.SpecializedBagsMultiplier, (v, val) => v.SpecializedBagsMultiplier = val);
        Add<SeraphQoLServerConfig, double>(registry, "server", "backpacks", "SaddlebagsMultiplier", SettingAuthority.Server, 1600,
            new FloatSettingPrimitive(), 1.0, SettingConstraints.Range(0.5, 8, 0.25), "config-saddlebags-mult", "config-saddlebags-mult-comment",
            v => v.SaddlebagsMultiplier, (v, val) => v.SaddlebagsMultiplier = val);
        Add<SeraphQoLServerConfig, double>(registry, "server", "backpacks", "ModdedBackpacksMultiplier", SettingAuthority.Server, 1700,
            new FloatSettingPrimitive(), 1.0, SettingConstraints.Range(0.5, 8, 0.25), "config-modded-backpacks-mult", "config-modded-backpacks-mult-comment",
            v => v.ModdedBackpacksMultiplier, (v, val) => v.ModdedBackpacksMultiplier = val);
        Add<SeraphQoLServerConfig, int>(registry, "server", "backpacks", "MaxBackpackSlotsCap", SettingAuthority.Server, 1800,
            new IntSettingPrimitive(), 64, SettingConstraints.Range(8, 256, 4), "config-max-backpack-slots-cap", "config-max-backpack-slots-cap-comment",
            v => v.MaxBackpackSlotsCap, (v, val) => v.MaxBackpackSlotsCap = val);
        Add<SeraphQoLServerConfig, bool>(registry, "server", "loot", "EnableAutoLoot", SettingAuthority.Server, 1100,
            new BoolSettingPrimitive(), false, SettingConstraints.None, "config-enable-auto-loot", "config-enable-auto-loot-comment",
            v => v.EnableAutoLoot, (v, val) => v.EnableAutoLoot = val);
        Add<SeraphQoLServerConfig, bool>(registry, "server", "loot", "AutoLootRequireSneak", SettingAuthority.Server, 1200,
            new BoolSettingPrimitive(), false, SettingConstraints.None, "config-auto-loot-require-sneak", "config-auto-loot-require-sneak-comment",
            v => v.AutoLootRequireSneak, (v, val) => v.AutoLootRequireSneak = val);
        Add<SeraphQoLServerConfig, bool>(registry, "server", "loot", "AutoLootSkipPlayerCorpses", SettingAuthority.Server, 1300,
            new BoolSettingPrimitive(), true, SettingConstraints.None, "config-auto-loot-skip-player-corpses", "config-auto-loot-skip-player-corpses-comment",
            v => v.AutoLootSkipPlayerCorpses, (v, val) => v.AutoLootSkipPlayerCorpses = val);
        Add<SeraphQoLServerConfig, int>(registry, "server", "loot", "AutoLootMaxDistance", SettingAuthority.Server, 1400,
            new IntSettingPrimitive(), 6, SettingConstraints.Range(1, 12, 1), "config-auto-loot-max-distance", "config-auto-loot-max-distance-comment",
            v => v.AutoLootMaxDistance, (v, val) => v.AutoLootMaxDistance = val);
        Add<SeraphQoLServerConfig, bool>(registry, "server", "loot", "EnableLootProfile", SettingAuthority.Server, 1500,
            new BoolSettingPrimitive(), false, SettingConstraints.None, "config-enable-loot-profile", "config-enable-loot-profile-comment",
            v => v.EnableLootProfile, (v, val) => v.EnableLootProfile = val);
        Add<SeraphQoLServerConfig, string>(registry, "server", "loot", "LootProfileId", SettingAuthority.Server, 1600,
            new StringSettingPrimitive(), "betterloot-inspired", SettingConstraints.Choice("betterloot-inspired", "low-tier-resources", "high-tier-resources"), "config-loot-profile-id", "config-loot-profile-id-comment",
            v => v.LootProfileId, (v, val) => v.LootProfileId = val);
        Add<SeraphQoLClientConfig, bool>(registry, "client", "debug", "EnableDebugLogging", SettingAuthority.Client, 1100,
            new BoolSettingPrimitive(), false, SettingConstraints.None, "config-enable-debug-logging", "config-enable-debug-logging-comment",
            v => v.EnableDebugLogging, (v, val) => v.EnableDebugLogging = val);

        AddHiddenClient<HashSet<string>>(registry, "ItemActivityAdditionalTrackedInventories", 5000,
            new StringSetSettingPrimitive(), EmptySet(), SettingConstraints.None,
            v => v.ItemActivityAdditionalTrackedInventories, (v, val) => v.ItemActivityAdditionalTrackedInventories = val);
        AddHiddenClient<HashSet<string>>(registry, "ItemActivityIgnoredInventories", 5010,
            new StringSetSettingPrimitive(), EmptySet(), SettingConstraints.None,
            v => v.ItemActivityIgnoredInventories, (v, val) => v.ItemActivityIgnoredInventories = val);
        AddHiddenClient<bool>(registry, "ItemActivityTrackContainers", 5020,
            new BoolSettingPrimitive(), true, SettingConstraints.None,
            v => v.ItemActivityTrackContainers, (v, val) => v.ItemActivityTrackContainers = val);
        AddHiddenClient<int>(registry, "ItemActivityWorldCorrelationRadius", 5030,
            new IntSettingPrimitive(), 8, SettingConstraints.Range(2, 32, 1),
            v => v.ItemActivityWorldCorrelationRadius, (v, val) => v.ItemActivityWorldCorrelationRadius = val);
        AddHiddenClient<HashSet<string>>(registry, "RefillBlacklist", 5040,
            new StringSetSettingPrimitive(), EmptySet(), SettingConstraints.None,
            v => v.RefillBlacklist, (v, val) => v.RefillBlacklist = val);
        AddHiddenClient<Dictionary<string, HashSet<int>>>(registry, "LockedSlots", 5050,
            CreateLockedSlotsCodec(), new Dictionary<string, HashSet<int>>(StringComparer.OrdinalIgnoreCase), SettingConstraints.None,
            v => v.LockedSlots, (v, val) => v.LockedSlots = val);
        AddHiddenClient<bool>(registry, "LockedSlotsMigratedToServer", 5060,
            new BoolSettingPrimitive(), false, SettingConstraints.None,
            v => v.LockedSlotsMigratedToServer, (v, val) => v.LockedSlotsMigratedToServer = val);

        AddHiddenServer<HashSet<string>>(registry, "FaunaWhitelist", 5000,
            new StringSetSettingPrimitive(), EmptySet(), SettingConstraints.None,
            v => v.FaunaWhitelist, (v, val) => v.FaunaWhitelist = val);
        AddHiddenServer<HashSet<string>>(registry, "FaunaBlacklist", 5010,
            new StringSetSettingPrimitive(), EmptySet(), SettingConstraints.None,
            v => v.FaunaBlacklist, (v, val) => v.FaunaBlacklist = val);
        AddHiddenServer<HashSet<string>>(registry, "AutoLootBlacklist", 5020,
            new StringSetSettingPrimitive(), EmptySet(), SettingConstraints.None,
            v => v.AutoLootBlacklist, (v, val) => v.AutoLootBlacklist = val);
        AddHiddenServer<HashSet<string>>(registry, "AdditionalContainerWhitelist", 5030,
            new StringSetSettingPrimitive(), EmptySet(), SettingConstraints.None,
            v => v.AdditionalContainerWhitelist, (v, val) => v.AdditionalContainerWhitelist = val);
        AddHiddenServer<HashSet<string>>(registry, "ContainerBlacklist", 5040,
            new StringSetSettingPrimitive(), EmptySet(), SettingConstraints.None,
            v => v.ContainerBlacklist, (v, val) => v.ContainerBlacklist = val);
        AddHiddenServer<HashSet<string>>(registry, "StackSizeBlacklist", 5050,
            new StringSetSettingPrimitive(), EmptySet(), SettingConstraints.None,
            v => v.StackSizeBlacklist, (v, val) => v.StackSizeBlacklist = val);
        AddHiddenServer<HashSet<string>>(registry, "BackpackBlacklist", 5060,
            new StringSetSettingPrimitive(), EmptySet(), SettingConstraints.None,
            v => v.BackpackBlacklist, (v, val) => v.BackpackBlacklist = val);
        AddHiddenServer<Dictionary<string, int>>(registry, "StackSizeOverrides", 5100,
            CreateIntMapCodec(1, 20000), new Dictionary<string, int>(StringComparer.OrdinalIgnoreCase), SettingConstraints.None,
            v => v.StackSizeOverrides, (v, val) => v.StackSizeOverrides = val);
        AddHiddenServer<Dictionary<string, int>>(registry, "BackpackOverrides", 5110,
            CreateIntMapCodec(1, 256), new Dictionary<string, int>(StringComparer.OrdinalIgnoreCase), SettingConstraints.None,
            v => v.BackpackOverrides, (v, val) => v.BackpackOverrides = val);

        registry.AddHook(this);
    }

    private void Add<TConfig, T>(
        ISettingRegistry registry, string tab, string section, string id, SettingAuthority authority, int order,
        ISettingPrimitive<T> primitive, T defaultValue, SettingConstraints constraints, string labelKey, string helpKey,
        Func<TConfig, T> get, Action<TConfig, T> set)
    {
        registry.AddDescriptor(new SettingDescriptor<TConfig, T>
        {
            Id = id, JsonKey = id, TabId = tab, SectionId = section, Authority = authority,
            Applies = SettingApplication.Save,
            Advanced = typeof(T) != typeof(bool) || id.Contains("Debug", StringComparison.OrdinalIgnoreCase),
            Unit = id.EndsWith("Ms", StringComparison.Ordinal) ? "ms" : null,
            Example = id == "AlloyUnitsPerNugget" ? value => Alloy.AlloyCalculatorLogic.ItemsNeeded(100, (int)value).ToString() : null,
            Requires = id switch
            {
                "ToolDurabilityThreshold" => "RefillToolsBeforeBreak",
                "AlloySearchRadius" => "AlloySearchNearbyContainers",
                "HandbookSearchRadius" => "HandbookSearchNearbyContainers",
                "ItemActivityDisplayDurationMs" or "ItemActivityOverlayAnchor" or "ItemActivityOverlayOffsetX"
                    or "ItemActivityOverlayOffsetY" or "ItemActivityMaxVisibleEntries" => "ItemActivityOverlayEnabled",
                _ => section switch
                {
                    "item-activity" when id != "ItemActivityNotifierEnabled" => "ItemActivityNotifierEnabled",
                    "refill" when id != "EnableHotbarRefill" => "EnableHotbarRefill",
                    "alloy-calculator" when id != "EnableAlloyCalculator" => "EnableAlloyCalculator",
                    "slot-indicators" when id != "EnableSlotIndicators" => "EnableSlotIndicators",
                    _ => null
                }
            },
            SubTabId = _registry.Sections.Single(s => s.TabId == tab && s.Id == section).SubTabId,
            Order = order, LabelKey = labelKey, HelpKey = helpKey, Primitive = primitive, Default = defaultValue,
            Constraints = constraints, Get = get, Set = set
        });
    }

    private static void AddHiddenClient<T>(
        ISettingRegistry registry, string id, int order,
        ISettingPrimitive<T> primitive, T defaultValue, SettingConstraints constraints,
        Func<SeraphQoLClientConfig, T> get, Action<SeraphQoLClientConfig, T> set)
    {
        registry.AddDescriptor(new SettingDescriptor<SeraphQoLClientConfig, T>
        {
            Id = id, JsonKey = id, TabId = "client", SubTabId = "inventory", SectionId = "inventory",
            Authority = SettingAuthority.Client, Order = order, IsVisible = false,
            Primitive = primitive, Default = defaultValue, Constraints = constraints, Get = get, Set = set
        });
    }

    private static void AddHiddenServer<T>(
        ISettingRegistry registry, string id, int order,
        ISettingPrimitive<T> primitive, T defaultValue, SettingConstraints constraints,
        Func<SeraphQoLServerConfig, T> get, Action<SeraphQoLServerConfig, T> set)
    {
        registry.AddDescriptor(new SettingDescriptor<SeraphQoLServerConfig, T>
        {
            Id = id, JsonKey = id, TabId = "server", SubTabId = "fauna", SectionId = "fauna",
            Authority = SettingAuthority.Server, Order = order, IsVisible = false,
            Primitive = primitive, Default = defaultValue, Constraints = constraints, Get = get, Set = set
        });
    }

    private static HashSet<string> EmptySet() => new(StringComparer.OrdinalIgnoreCase);

    private static ISettingPrimitive<Dictionary<string, HashSet<int>>> CreateLockedSlotsCodec()
    {
        return SettingPrimitives.Codec<Dictionary<string, HashSet<int>>>(
            raw =>
            {
                if (raw.Token == null) return (true, new Dictionary<string, HashSet<int>>(StringComparer.OrdinalIgnoreCase));
                try
                {
                    Dictionary<string, HashSet<int>>? value = raw.Token.ToObject<Dictionary<string, HashSet<int>>>();
                    return value == null
                        ? (false, new Dictionary<string, HashSet<int>>(StringComparer.OrdinalIgnoreCase))
                        : (true, value);
                }
                catch
                {
                    return (false, new Dictionary<string, HashSet<int>>(StringComparer.OrdinalIgnoreCase));
                }
            },
            value => SettingRawValue.From(JToken.FromObject(value)),
            NormalizeLockedSlots);
    }

    private static Dictionary<string, HashSet<int>> NormalizeLockedSlots(Dictionary<string, HashSet<int>>? source)
    {
        var result = new Dictionary<string, HashSet<int>>(StringComparer.OrdinalIgnoreCase);
        if (source == null) return result;
        foreach ((string key, HashSet<int>? slots) in source)
        {
            if (string.IsNullOrWhiteSpace(key) || slots == null) continue;
            var clean = new HashSet<int>();
            foreach (int slot in slots)
            {
                if (slot >= 0) clean.Add(slot);
            }
            if (clean.Count > 0) result[key.Trim()] = clean;
        }
        return result;
    }

    private static ISettingPrimitive<Dictionary<string, int>> CreateIntMapCodec(int min, int max)
    {
        return SettingPrimitives.Codec<Dictionary<string, int>>(
            raw =>
            {
                if (raw.Token == null) return (true, new Dictionary<string, int>(StringComparer.OrdinalIgnoreCase));
                try
                {
                    Dictionary<string, int>? value = raw.Token.ToObject<Dictionary<string, int>>();
                    return value == null
                        ? (false, new Dictionary<string, int>(StringComparer.OrdinalIgnoreCase))
                        : (true, value);
                }
                catch
                {
                    return (false, new Dictionary<string, int>(StringComparer.OrdinalIgnoreCase));
                }
            },
            value => SettingRawValue.From(JToken.FromObject(value)),
            value => NormalizeIntMap(value, min, max));
    }

    private static Dictionary<string, int> NormalizeIntMap(Dictionary<string, int>? source, int min, int max)
    {
        var result = new Dictionary<string, int>(StringComparer.OrdinalIgnoreCase);
        if (source == null) return result;
        foreach ((string key, int value) in source)
        {
            if (string.IsNullOrWhiteSpace(key)) continue;
            result[key.Trim()] = Math.Clamp(value, min, max);
        }
        return result;
    }

    private static HashSet<string> NormalizeSet(HashSet<string>? source)
    {
        var result = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        if (source == null) return result;
        foreach (string value in source)
        {
            if (!string.IsNullOrWhiteSpace(value)) result.Add(value.Trim());
        }
        return result;
    }

    private SeraphQoLClientConfig ParseClient(JObject json)
    {
        var config = new SeraphQoLClientConfig();
        foreach (SettingDescriptor descriptor in _registry.Descriptors)
        {
            if (descriptor.ConfigType != typeof(SeraphQoLClientConfig) || descriptor.Authority != SettingAuthority.Client) continue;
            if (json.TryGetValue(descriptor.JsonKey, StringComparison.OrdinalIgnoreCase, out JToken? token))
            {
                descriptor.ApplyToConfig(config, SettingRawValue.From(token));
            }
        }
        return config;
    }

    private void WriteClient(JObject json, SeraphQoLClientConfig config)
    {
        foreach (SettingDescriptor descriptor in _registry.Descriptors)
        {
            if (descriptor.ConfigType != typeof(SeraphQoLClientConfig) || descriptor.Authority != SettingAuthority.Client) continue;
            json[descriptor.JsonKey] = descriptor.ExtractFromConfig(config).Token ?? JValue.CreateNull();
        }
    }

    private SeraphQoLServerConfig ParseServer(JObject json)
    {
        var config = new SeraphQoLServerConfig();
        foreach (SettingDescriptor descriptor in _registry.Descriptors)
        {
            if (descriptor.ConfigType != typeof(SeraphQoLServerConfig) || descriptor.Authority != SettingAuthority.Server) continue;
            if (json.TryGetValue(descriptor.JsonKey, StringComparison.OrdinalIgnoreCase, out JToken? token))
            {
                descriptor.ApplyToConfig(config, SettingRawValue.From(token));
            }
        }
        return config;
    }

    private void WriteServer(JObject json, SeraphQoLServerConfig config)
    {
        foreach (SettingDescriptor descriptor in _registry.Descriptors)
        {
            if (descriptor.ConfigType != typeof(SeraphQoLServerConfig) || descriptor.Authority != SettingAuthority.Server) continue;
            json[descriptor.JsonKey] = descriptor.ExtractFromConfig(config).Token ?? JValue.CreateNull();
        }
    }

    private static readonly HashSet<string> FaunaGroup = new(StringComparer.OrdinalIgnoreCase)
    {
        nameof(SeraphQoLServerConfig.EnableFaunaRebalance),
        nameof(SeraphQoLServerConfig.SmallPreyHealthMultiplier),
        nameof(SeraphQoLServerConfig.MediumLargePreyHealthMultiplier),
        nameof(SeraphQoLServerConfig.PredatorHealthMultiplier),
        nameof(SeraphQoLServerConfig.MeatDropMultiplier),
        nameof(SeraphQoLServerConfig.FatDropMultiplier),
        nameof(SeraphQoLServerConfig.HideDropMultiplier),
        nameof(SeraphQoLServerConfig.ByproductDropMultiplier),
        nameof(SeraphQoLServerConfig.ScaleDomesticatedHealth),
        nameof(SeraphQoLServerConfig.ScaleDomesticatedDrops),
        nameof(SeraphQoLServerConfig.IncludeAquaticFauna),
        nameof(SeraphQoLServerConfig.FaunaWhitelist),
        nameof(SeraphQoLServerConfig.FaunaBlacklist)
    };

    private static readonly HashSet<string> StackGroup = new(StringComparer.OrdinalIgnoreCase)
    {
        nameof(SeraphQoLServerConfig.EnableStackSizeModifier),
        nameof(SeraphQoLServerConfig.GlobalStackMultiplier),
        nameof(SeraphQoLServerConfig.BuildingBlocksStackMultiplier),
        nameof(SeraphQoLServerConfig.ResourcesStackMultiplier),
        nameof(SeraphQoLServerConfig.FoodStackMultiplier),
        nameof(SeraphQoLServerConfig.MiscStackMultiplier),
        nameof(SeraphQoLServerConfig.AllowUnstackableContainersAndFurniture),
        nameof(SeraphQoLServerConfig.EmptyContainersMaxStack),
        nameof(SeraphQoLServerConfig.FurnitureUtilityMaxStack),
        nameof(SeraphQoLServerConfig.ClothingMaxStack),
        nameof(SeraphQoLServerConfig.MaxStackSizeCap),
        nameof(SeraphQoLServerConfig.StackSizeBlacklist),
        nameof(SeraphQoLServerConfig.StackSizeOverrides)
    };

    private static readonly HashSet<string> BackpackGroup = new(StringComparer.OrdinalIgnoreCase)
    {
        nameof(SeraphQoLServerConfig.EnableBackpackExpansion),
        nameof(SeraphQoLServerConfig.GlobalBackpackMultiplier),
        nameof(SeraphQoLServerConfig.StandardBackpacksMultiplier),
        nameof(SeraphQoLServerConfig.SpecializedBagsMultiplier),
        nameof(SeraphQoLServerConfig.SaddlebagsMultiplier),
        nameof(SeraphQoLServerConfig.ModdedBackpacksMultiplier),
        nameof(SeraphQoLServerConfig.MaxBackpackSlotsCap),
        nameof(SeraphQoLServerConfig.BackpackBlacklist),
        nameof(SeraphQoLServerConfig.BackpackOverrides)
    };

    public JObject Normalize(JObject fullJson, string? changedKey, SettingAuthority authority, SettingHookContext context)
    {
        if (authority == SettingAuthority.Client)
        {
            SeraphQoLClientConfig config = ParseClient(fullJson);
            config.RefillBlacklist = NormalizeSet(config.RefillBlacklist);
            config.ItemActivityAdditionalTrackedInventories = NormalizeSet(config.ItemActivityAdditionalTrackedInventories);
            config.ItemActivityIgnoredInventories = NormalizeSet(config.ItemActivityIgnoredInventories);
            config.LockedSlots = NormalizeLockedSlots(config.LockedSlots);
            config.ItemActivityTrackContainers = true;
            config.Normalize();
            config.ItemActivityTrackContainers = true;
            WriteClient(fullJson, config);
            return fullJson;
        }

        SeraphQoLServerConfig server = ParseServer(fullJson);
        server.FaunaWhitelist = NormalizeSet(server.FaunaWhitelist);
        server.FaunaBlacklist = NormalizeSet(server.FaunaBlacklist);
        server.AutoLootBlacklist = NormalizeSet(server.AutoLootBlacklist);
        server.AdditionalContainerWhitelist = NormalizeSet(server.AdditionalContainerWhitelist);
        server.ContainerBlacklist = NormalizeSet(server.ContainerBlacklist);
        server.StackSizeBlacklist = NormalizeSet(server.StackSizeBlacklist);
        server.BackpackBlacklist = NormalizeSet(server.BackpackBlacklist);
        server.StackSizeOverrides = NormalizeIntMap(server.StackSizeOverrides, 1, 20000);
        server.BackpackOverrides = NormalizeIntMap(server.BackpackOverrides, 1, 256);
        if (changedKey != null)
        {
            if (string.Equals(changedKey, nameof(SeraphQoLServerConfig.FaunaPreset), StringComparison.OrdinalIgnoreCase) &&
                server.FaunaPreset != FaunaPreset.Custom)
            {
                server.ApplyPreset(server.FaunaPreset);
            }
            else if (string.Equals(changedKey, nameof(SeraphQoLServerConfig.StackSizePreset), StringComparison.OrdinalIgnoreCase) &&
                     server.StackSizePreset != StackSizePreset.Custom)
            {
                server.ApplyStackPreset(server.StackSizePreset);
            }
            else if (string.Equals(changedKey, nameof(SeraphQoLServerConfig.BackpackPreset), StringComparison.OrdinalIgnoreCase) &&
                     server.BackpackPreset != BackpackPreset.Custom)
            {
                server.ApplyBackpackPreset(server.BackpackPreset);
            }
        }
        server.Normalize();
        if (changedKey != null)
        {
            if (FaunaGroup.Contains(changedKey)) server.FaunaPreset = server.DetectMatchingPreset();
            else if (StackGroup.Contains(changedKey)) server.StackSizePreset = server.DetectMatchingStackPreset();
            else if (BackpackGroup.Contains(changedKey)) server.BackpackPreset = server.DetectMatchingBackpackPreset();
        }
        WriteServer(fullJson, server);
        return fullJson;
    }

    public JObject MigrateLayer(JObject json, int fromVersion, int toVersion, SettingAuthority authority) => json;

    public void OnCommitted(JObject fullJson, SettingAuthority authority, SettingCommitContext context)
    {
    }
}

