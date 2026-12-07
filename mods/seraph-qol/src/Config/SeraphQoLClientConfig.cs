using Modules.Utils.Config;
using Newtonsoft.Json;
using Newtonsoft.Json.Converters;
using Vintagestory.API.Datastructures;

namespace SeraphQoL.Config;

public enum SortOrder
{
    Category,
    Name,
    Code,
    StackCount
}

public enum OverlayAnchor
{
    BottomRight,
    BottomLeft,
    TopRight,
    TopLeft
}

/// <summary>
/// Preferencias personales del jugador (cliente) para inventario, botones y overlays.
/// </summary>
public sealed class SeraphQoLClientConfig
{
    public const int MinToolDurabilityThreshold = 1;
    public const int MaxToolDurabilityThreshold = 50;
    public const int MinRefillDelayMs = 0;
    public const int MaxRefillDelayMs = 2000;
    public const int MinRadialOuterRadius = 90;
    public const int MaxRadialOuterRadius = 240;
    public const int MinGroundHighlightRadius = 4;
    public const int MaxGroundHighlightRadius = 48;
    public const double MinGroundHighlightDurationSeconds = 0.0;
    public const double MaxGroundHighlightDurationSeconds = 60.0;
    public const int MinProjectileWaypointTimeoutSeconds = 0;
    public const int MaxProjectileWaypointTimeoutSeconds = 3600;
    public const int MinAlloyUnitsPerNugget = 1;
    public const int MaxAlloyUnitsPerNugget = 20;
    public const int MinAlloySearchRadius = 4;
    public const int MaxAlloySearchRadius = 10;
    public const int MinHandbookSearchRadius = 4;
    public const int MaxHandbookSearchRadius = 10;
    public const int MinAnimalIndicatorRange = 2;
    public const int MaxAnimalIndicatorRange = 24;
    public const double MinAnimalIndicatorOpacity = 0.2;
    public const double MaxAnimalIndicatorOpacity = 1.0;
    public const double MinAnimalIndicatorScale = 0.5;
    public const double MaxAnimalIndicatorScale = 2.0;
    public const int MinHealthBarRange = 4;
    public const int MaxHealthBarRange = 32;
    public const double MinHealthBarLingerSeconds = 0.0;
    public const double MaxHealthBarLingerSeconds = 30.0;
    public const int MinActivityDisplayDurationMs = 1000;
    public const int MaxActivityDisplayDurationMs = 10000;
    public const int MinActivityHistoryCapacity = 10;
    public const int MaxActivityHistoryCapacity = 200;
    public const int MinActivityOverlayOffset = -1000;
    public const int MaxActivityOverlayOffset = 1000;
    public const int MinActivityMaxVisibleEntries = 1;
    public const int MaxActivityMaxVisibleEntries = 20;
    public const int MinActivityScanIntervalMs = 50;
    public const int MaxActivityScanIntervalMs = 500;
    public const int MinWorldCorrelationRadius = 2;
    public const int MaxWorldCorrelationRadius = 32;
    public const int MinWorldCorrelationWindowMs = 5000;
    public const int MaxWorldCorrelationWindowMs = 10000;
    public const int MinWorldCorrelationGraceMs = 3000;
    public const int MaxWorldCorrelationGraceMs = 8000;
    public const int MinBeehiveAlertRadius = 4;
    public const int MaxBeehiveAlertRadius = 40;
    public const int MinBeehiveAlertVerticalRange = 1;
    public const int MaxBeehiveAlertVerticalRange = 16;
    public const int MinBeehiveAlertFontSize = 10;
    public const int MaxBeehiveAlertFontSize = 40;
    public const int MinBeehiveAlertIconSize = 12;
    public const int MaxBeehiveAlertIconSize = 96;
    public const int MinBeehiveAlertCooldownMs = 0;
    public const int MaxBeehiveAlertCooldownMs = 30000;
    public const int MinCompassVerticalOffset = 32;
    public const int MaxCompassVerticalOffset = 400;
    public const int MinCompassHorizontalMargin = 0;
    public const int MaxCompassHorizontalMargin = 45;
    public const int MinCompassMaxWaypointDistance = 0;
    public const int MaxCompassMaxWaypointDistance = 100000;
    public const double MinCompassScale = 0.6;
    public const double MaxCompassScale = 2.0;
    public const double MinCompassOpacity = 0.2;
    public const double MaxCompassOpacity = 1.0;

    [JsonConverter(typeof(StringEnumConverter))]
    public SortOrder SortOrder { get; set; } = SortOrder.Category;

    public bool SortHotbarWithBackpack { get; set; } = false;
    public bool StackPerishables { get; set; } = false;
    public bool SkipFavoritesWhenSorting { get; set; } = false;

    public bool HideFavoritesOverlay { get; set; } = false;
    public bool HideLockedSlotOverlay { get; set; } = false;
    public bool HideSortButton { get; set; } = false;
    public bool HideQuickStoreButton { get; set; } = false;
    public bool HideStoreNearbyButton { get; set; } = false;
    public bool HideStackPerishablesButton { get; set; } = false;

    // Fase 2: Hotbar Refill
    public bool EnableHotbarRefill { get; set; } = true;
    public bool RefillConsumables { get; set; } = true;
    public bool RefillBlocks { get; set; } = true;
    public bool RefillToolsBeforeBreak { get; set; } = false;
    public int ToolDurabilityThreshold { get; set; } = 5;
    public int RefillDelayMs { get; set; } = 150;
    public bool PreferSmallestStackForRefill { get; set; } = true;
    public HashSet<string> RefillBlacklist { get; set; } = new(StringComparer.OrdinalIgnoreCase);

    // Fase 2: Menu Radial de Herramientas (tecla F)
    public bool EnableRadialToolModeMenu { get; set; } = true;
    public bool ToolModeSelectOnKeyRelease { get; set; } = false;
    public int RadialToolModeOuterRadius { get; set; } = 135;

    // Fase 2: Resaltado y Exploracion
    public bool EnableMatchingItemHighlight { get; set; } = true;
    public bool EnableGroundItemHighlight { get; set; } = true;
    public bool AlwaysHighlightGroundItems { get; set; } = false;
    public bool ShowGroundItemNamesOnSneak { get; set; } = true;
    public int GroundItemHighlightRadius { get; set; } = 16;
    public double GroundItemHighlightDurationSeconds { get; set; } = 2.5;
    public bool EnableProjectileTracker { get; set; } = true;
    public int ProjectileWaypointTimeoutSeconds { get; set; } = 300;

    // Fase 3: Calculadora de Aleaciones y Quick-Swap
    public bool EnableAlloyCalculator { get; set; } = true;
    public int AlloyUnitsPerNugget { get; set; } = 5;
    public bool AlloySearchNearbyContainers { get; set; } = false;
    public int AlloySearchRadius { get; set; } = 6;
    public bool EnableQuickSwapRadial { get; set; } = true;
    public bool QuickSwapSelectOnKeyRelease { get; set; } = true;

    // Fase 3: Indicadores en Slots
    public bool EnableSlotIndicators { get; set; } = true;
    public bool ShowSlotFreshnessIndicator { get; set; } = true;
    public bool ShowSlotDurabilityIndicator { get; set; } = true;
    public bool ShowSlotPreparationIndicator { get; set; } = true;
    public bool ShowSlotLiquidIndicator { get; set; } = true;
    public bool ShowSlotCrucibleIndicator { get; set; } = true;
    public bool ShowSlotFoodContainerIndicator { get; set; } = true;
    public bool ShowSlotNightVisionIndicator { get; set; } = true;

    // Fase 3: Indicadores de Sexo/Prenez Animal, Barra de Vida y Particulas de Recursos
    public bool EnableAnimalSexIndicators { get; set; } = true;
    public bool AnimalIndicatorIncludeWild { get; set; } = false;
    public int AnimalIndicatorRange { get; set; } = 12;
    public double AnimalIndicatorOpacity { get; set; } = 0.90;
    public double AnimalIndicatorScale { get; set; } = 1.0;

    public bool EnableEntityHealthBars { get; set; } = true;
    public bool HealthBarShowHostiles { get; set; } = true;
    public bool HealthBarShowPassiveFauna { get; set; } = true;
    public bool HealthBarShowTradersAndNpcs { get; set; } = false;
    public bool HealthBarShowPlayers { get; set; } = false;
    public bool HealthBarOnlyWhenDamaged { get; set; } = false;
    public bool HealthBarRequireSneak { get; set; } = false;
    public bool HealthBarAlwaysShow { get; set; } = false;
    public double HealthBarLingerSeconds { get; set; } = 2.5;
    public int HealthBarRange { get; set; } = 18;

    public bool EnableResourceParticles { get; set; } = true;
    public bool HighlightResinParticles { get; set; } = true;
    public bool HighlightTerraPretaParticles { get; set; } = true;
    public bool HighlightMeteoricIronParticles { get; set; } = true;
    public bool HighlightRuinedChestParticles { get; set; } = true;
    public bool HighlightCrackedVesselParticles { get; set; } = true;
    public bool HighlightBonySoilParticles { get; set; } = false;

    // Fase 4: Improved Handbook Recipes
    public bool EnableHandbookRecipeHelpers { get; set; } = true;
    public bool EnableHandbookVariantScroll { get; set; } = true;
    public bool EnableHandbookGridAutoFill { get; set; } = true;
    public bool HandbookAutoFillSkipLockedSlots { get; set; } = true;
    public bool HandbookAutoFillIncludeOpenChests { get; set; } = true;
    public bool ShowHandbookToolWrenchAndDurability { get; set; } = true;
    public bool ShowItemMaxStackTooltip { get; set; } = true;
    public bool HighlightMissingHandbookIngredients { get; set; } = true;
    public bool HandbookSearchNearbyContainers { get; set; } = true;
    public int HandbookSearchRadius { get; set; } = 6;

    // Fase 5: Item Activity & Pickup/Drop History
    public bool ItemActivityNotifierEnabled { get; set; } = true;
    public bool ItemActivityTrackDrops { get; set; } = true;
    [System.ComponentModel.EditorBrowsable(System.ComponentModel.EditorBrowsableState.Never)]
    public bool ItemActivityTrackContainers { get; set; } = true;
    public int ItemActivityDisplayDurationMs { get; set; } = 3000;
    public int ItemActivityHistoryCapacity { get; set; } = 50;
    [JsonConverter(typeof(StringEnumConverter))]
    public OverlayAnchor ItemActivityOverlayAnchor { get; set; } = OverlayAnchor.BottomRight;
    public bool ItemActivityShowTotalInPossession { get; set; } = true;
    public int ItemActivityOverlayOffsetX { get; set; } = 0;
    public int ItemActivityOverlayOffsetY { get; set; } = 0;
    public int ItemActivityMaxVisibleEntries { get; set; } = 10;
    public int ItemActivityScanIntervalMs { get; set; } = 100;

    // Inventarios moddeados que deben contar como posesion aunque no hereden de InventoryBasePlayer.
    [System.ComponentModel.EditorBrowsable(System.ComponentModel.EditorBrowsableState.Never)]
    public HashSet<string> ItemActivityAdditionalTrackedInventories { get; set; } = new(StringComparer.OrdinalIgnoreCase);

    // Inventarios que deben ignorarse aunque hereden de InventoryBasePlayer (transitorios/de sistema).
    [System.ComponentModel.EditorBrowsable(System.ComponentModel.EditorBrowsableState.Never)]
    public HashSet<string> ItemActivityIgnoredInventories { get; set; } = new(StringComparer.OrdinalIgnoreCase);

    // Corroboracion con entidades de item del mundo: solo se registra un drop/pickup si hay
    // una entidad compatible apareciendo/desapareciendo cerca del jugador.
    [System.ComponentModel.EditorBrowsable(System.ComponentModel.EditorBrowsableState.Never)]
    public bool ItemActivityWorldCorrelationEnabled { get; set; } = true;
    [System.ComponentModel.EditorBrowsable(System.ComponentModel.EditorBrowsableState.Never)]
    public int ItemActivityWorldCorrelationRadius { get; set; } = 8;
    [System.ComponentModel.EditorBrowsable(System.ComponentModel.EditorBrowsableState.Never)]
    public int ItemActivityWorldCorrelationWindowMs { get; set; } = 5000;
    [System.ComponentModel.EditorBrowsable(System.ComponentModel.EditorBrowsableState.Never)]
    public int ItemActivityWorldCorrelationGraceMs { get; set; } = 3000;
    [System.ComponentModel.EditorBrowsable(System.ComponentModel.EditorBrowsableState.Never)]
    public bool ItemActivityUncorroboratedPickups { get; set; } = false;
    [System.ComponentModel.EditorBrowsable(System.ComponentModel.EditorBrowsableState.Never)]
    public bool ItemActivityUncorroboratedDrops { get; set; } = false;

    // Fase 6: HUD de colmenas (accesibilidad)
    public bool EnableBeehiveAlert { get; set; } = true;
    public int BeehiveAlertRadius { get; set; } = 12;
    public int BeehiveAlertVerticalRange { get; set; } = 5;
    public int BeehiveAlertIconSize { get; set; } = 20;
    public int BeehiveAlertFontSize { get; set; } = 14;
    public int BeehiveAlertCooldownMs { get; set; } = 3000;
    public bool BeehiveAlertShowDistance { get; set; } = false;

    // Fase 7: Brújula HUD
    public bool EnableCompass { get; set; } = true;
    public bool CompassShowOrdinals { get; set; } = true;
    public bool CompassShowWaypoints { get; set; } = true;
    public bool CompassShowDistance { get; set; } = true;
    public bool CompassShowUnpinned { get; set; } = false;
    public int CompassMaxWaypointDistance { get; set; } = 0;
    public int CompassVerticalOffset { get; set; } = 72;
    public int CompassHorizontalMargin { get; set; } = 25;
    public double CompassScale { get; set; } = 1.0;
    public double CompassOpacity { get; set; } = 0.92;

    // Diagnostico y depuracion
    public bool EnableDebugLogging { get; set; } = false;

    public Dictionary<string, HashSet<int>> LockedSlots { get; set; } = new(StringComparer.OrdinalIgnoreCase);

    public void Normalize()
    {
        ToolDurabilityThreshold = Math.Clamp(ToolDurabilityThreshold, MinToolDurabilityThreshold, MaxToolDurabilityThreshold);
        RefillDelayMs = Math.Clamp(RefillDelayMs, MinRefillDelayMs, MaxRefillDelayMs);
        RadialToolModeOuterRadius = Math.Clamp(RadialToolModeOuterRadius, MinRadialOuterRadius, MaxRadialOuterRadius);
        GroundItemHighlightRadius = Math.Clamp(GroundItemHighlightRadius, MinGroundHighlightRadius, MaxGroundHighlightRadius);
        GroundItemHighlightDurationSeconds = Math.Clamp(double.IsNaN(GroundItemHighlightDurationSeconds) ? 2.5 : GroundItemHighlightDurationSeconds, MinGroundHighlightDurationSeconds, MaxGroundHighlightDurationSeconds);
        ProjectileWaypointTimeoutSeconds = Math.Clamp(ProjectileWaypointTimeoutSeconds, MinProjectileWaypointTimeoutSeconds, MaxProjectileWaypointTimeoutSeconds);
        AlloyUnitsPerNugget = Math.Clamp(AlloyUnitsPerNugget, MinAlloyUnitsPerNugget, MaxAlloyUnitsPerNugget);
        AlloySearchRadius = Math.Clamp(AlloySearchRadius, MinAlloySearchRadius, MaxAlloySearchRadius);
        HandbookSearchRadius = Math.Clamp(HandbookSearchRadius, MinHandbookSearchRadius, MaxHandbookSearchRadius);
        AnimalIndicatorRange = Math.Clamp(AnimalIndicatorRange, MinAnimalIndicatorRange, MaxAnimalIndicatorRange);
        AnimalIndicatorOpacity = Math.Clamp(double.IsNaN(AnimalIndicatorOpacity) ? 0.90 : AnimalIndicatorOpacity, MinAnimalIndicatorOpacity, MaxAnimalIndicatorOpacity);
        AnimalIndicatorScale = Math.Clamp(double.IsNaN(AnimalIndicatorScale) ? 1.0 : AnimalIndicatorScale, MinAnimalIndicatorScale, MaxAnimalIndicatorScale);
        HealthBarLingerSeconds = Math.Clamp(double.IsNaN(HealthBarLingerSeconds) ? 2.5 : HealthBarLingerSeconds, MinHealthBarLingerSeconds, MaxHealthBarLingerSeconds);
        HealthBarRange = Math.Clamp(HealthBarRange, MinHealthBarRange, MaxHealthBarRange);
        ItemActivityDisplayDurationMs = Math.Clamp(ItemActivityDisplayDurationMs, MinActivityDisplayDurationMs, MaxActivityDisplayDurationMs);
        ItemActivityHistoryCapacity = Math.Clamp(ItemActivityHistoryCapacity, MinActivityHistoryCapacity, MaxActivityHistoryCapacity);
        ItemActivityOverlayOffsetX = Math.Clamp(ItemActivityOverlayOffsetX, MinActivityOverlayOffset, MaxActivityOverlayOffset);
        ItemActivityOverlayOffsetY = Math.Clamp(ItemActivityOverlayOffsetY, MinActivityOverlayOffset, MaxActivityOverlayOffset);
        ItemActivityMaxVisibleEntries = Math.Clamp(ItemActivityMaxVisibleEntries, MinActivityMaxVisibleEntries, MaxActivityMaxVisibleEntries);
        ItemActivityScanIntervalMs = Math.Clamp(ItemActivityScanIntervalMs, MinActivityScanIntervalMs, MaxActivityScanIntervalMs);
        ItemActivityTrackContainers = true;
        ItemActivityAdditionalTrackedInventories = new HashSet<string>(
            ItemActivityAdditionalTrackedInventories ?? new HashSet<string>(),
            StringComparer.OrdinalIgnoreCase);
        ItemActivityIgnoredInventories = new HashSet<string>(
            ItemActivityIgnoredInventories ?? new HashSet<string>(),
            StringComparer.OrdinalIgnoreCase);
        ItemActivityWorldCorrelationRadius = Math.Clamp(
            ItemActivityWorldCorrelationRadius,
            MinWorldCorrelationRadius,
            MaxWorldCorrelationRadius);
        ItemActivityWorldCorrelationWindowMs = Math.Clamp(
            ItemActivityWorldCorrelationWindowMs,
            MinWorldCorrelationWindowMs,
            MaxWorldCorrelationWindowMs);
        ItemActivityWorldCorrelationGraceMs = Math.Clamp(
            ItemActivityWorldCorrelationGraceMs,
            MinWorldCorrelationGraceMs,
            MaxWorldCorrelationGraceMs);
        BeehiveAlertRadius = Math.Clamp(BeehiveAlertRadius, MinBeehiveAlertRadius, MaxBeehiveAlertRadius);
        BeehiveAlertVerticalRange = Math.Clamp(BeehiveAlertVerticalRange, MinBeehiveAlertVerticalRange, MaxBeehiveAlertVerticalRange);
        BeehiveAlertIconSize = Math.Clamp(BeehiveAlertIconSize, MinBeehiveAlertIconSize, MaxBeehiveAlertIconSize);
        BeehiveAlertFontSize = Math.Clamp(BeehiveAlertFontSize, MinBeehiveAlertFontSize, MaxBeehiveAlertFontSize);
        BeehiveAlertCooldownMs = Math.Clamp(BeehiveAlertCooldownMs, MinBeehiveAlertCooldownMs, MaxBeehiveAlertCooldownMs);
        CompassMaxWaypointDistance = Math.Clamp(CompassMaxWaypointDistance, MinCompassMaxWaypointDistance, MaxCompassMaxWaypointDistance);
        CompassVerticalOffset = Math.Clamp(CompassVerticalOffset, MinCompassVerticalOffset, MaxCompassVerticalOffset);
        CompassHorizontalMargin = Math.Clamp(CompassHorizontalMargin, MinCompassHorizontalMargin, MaxCompassHorizontalMargin);
        CompassScale = Math.Clamp(double.IsNaN(CompassScale) ? 1.0 : CompassScale, MinCompassScale, MaxCompassScale);
        CompassOpacity = Math.Clamp(double.IsNaN(CompassOpacity) ? 0.92 : CompassOpacity, MinCompassOpacity, MaxCompassOpacity);
    }

    public SortOrder CycleSortOrder(int step = 1)
    {
        SortOrder[] values = Enum.GetValues<SortOrder>();
        int idx = Array.IndexOf(values, SortOrder);
        int next = ((idx + step) % values.Length + values.Length) % values.Length;
        SortOrder = values[next];
        return SortOrder;
    }

    public bool IsSlotLocked(string inventoryClass, int slotIndex)
    {
        if (string.IsNullOrWhiteSpace(inventoryClass) || slotIndex < 0) return false;
        return LockedSlots.TryGetValue(inventoryClass, out HashSet<int>? set) && set.Contains(slotIndex);
    }

    public bool ToggleLockedSlot(string inventoryClass, int slotIndex)
    {
        if (string.IsNullOrWhiteSpace(inventoryClass) || slotIndex < 0) return false;

        if (!LockedSlots.TryGetValue(inventoryClass, out HashSet<int>? set))
        {
            set = new HashSet<int>();
            LockedSlots[inventoryClass] = set;
        }

        bool added = set.Add(slotIndex);
        if (!added)
        {
            set.Remove(slotIndex);
            if (set.Count == 0)
            {
                LockedSlots.Remove(inventoryClass);
            }
        }

        return added;
    }

    public IReadOnlyCollection<int> GetLockedSlots(string inventoryClass)
    {
        if (string.IsNullOrWhiteSpace(inventoryClass)) return Array.Empty<int>();
        return LockedSlots.TryGetValue(inventoryClass, out HashSet<int>? set)
            ? set
            : Array.Empty<int>();
    }

    public bool ApplySetting(string? code, IAttribute? valueAttr)
    {
        if (string.IsNullOrWhiteSpace(code) || valueAttr == null) return false;
        object? raw = valueAttr.GetValue();
        if (raw == null) return false;

        switch (code)
        {
            case nameof(SortOrder):
                if (Enum.TryParse(raw.ToString(), true, out SortOrder parsedOrder))
                {
                    SortOrder = parsedOrder;
                    return true;
                }
                return false;
            case nameof(SortHotbarWithBackpack):
                return ConfigValueParser.TryBool(raw, v => SortHotbarWithBackpack = v);
            case nameof(StackPerishables):
                return ConfigValueParser.TryBool(raw, v => StackPerishables = v);
            case nameof(SkipFavoritesWhenSorting):
                return ConfigValueParser.TryBool(raw, v => SkipFavoritesWhenSorting = v);
            case nameof(HideFavoritesOverlay):
                return ConfigValueParser.TryBool(raw, v => HideFavoritesOverlay = v);
            case nameof(HideLockedSlotOverlay):
                return ConfigValueParser.TryBool(raw, v => HideLockedSlotOverlay = v);
            case nameof(HideSortButton):
                return ConfigValueParser.TryBool(raw, v => HideSortButton = v);
            case nameof(HideQuickStoreButton):
                return ConfigValueParser.TryBool(raw, v => HideQuickStoreButton = v);
            case nameof(HideStoreNearbyButton):
                return ConfigValueParser.TryBool(raw, v => HideStoreNearbyButton = v);
            case nameof(HideStackPerishablesButton):
                return ConfigValueParser.TryBool(raw, v => HideStackPerishablesButton = v);
            case nameof(EnableHotbarRefill):
                return ConfigValueParser.TryBool(raw, v => EnableHotbarRefill = v);
            case nameof(RefillConsumables):
                return ConfigValueParser.TryBool(raw, v => RefillConsumables = v);
            case nameof(RefillBlocks):
                return ConfigValueParser.TryBool(raw, v => RefillBlocks = v);
            case nameof(RefillToolsBeforeBreak):
                return ConfigValueParser.TryBool(raw, v => RefillToolsBeforeBreak = v);
            case nameof(ToolDurabilityThreshold):
                if (ConfigValueParser.TryInt(raw, v => ToolDurabilityThreshold = v)) { Normalize(); return true; }
                return false;
            case nameof(RefillDelayMs):
                if (ConfigValueParser.TryInt(raw, v => RefillDelayMs = v)) { Normalize(); return true; }
                return false;
            case nameof(PreferSmallestStackForRefill):
                return ConfigValueParser.TryBool(raw, v => PreferSmallestStackForRefill = v);
            case nameof(EnableRadialToolModeMenu):
                return ConfigValueParser.TryBool(raw, v => EnableRadialToolModeMenu = v);
            case nameof(ToolModeSelectOnKeyRelease):
                return ConfigValueParser.TryBool(raw, v => ToolModeSelectOnKeyRelease = v);
            case nameof(RadialToolModeOuterRadius):
                if (ConfigValueParser.TryInt(raw, v => RadialToolModeOuterRadius = v)) { Normalize(); return true; }
                return false;
            case nameof(EnableMatchingItemHighlight):
                return ConfigValueParser.TryBool(raw, v => EnableMatchingItemHighlight = v);
            case nameof(EnableGroundItemHighlight):
                return ConfigValueParser.TryBool(raw, v => EnableGroundItemHighlight = v);
            case nameof(AlwaysHighlightGroundItems):
                return ConfigValueParser.TryBool(raw, v => AlwaysHighlightGroundItems = v);
            case nameof(ShowGroundItemNamesOnSneak):
                return ConfigValueParser.TryBool(raw, v => ShowGroundItemNamesOnSneak = v);
            case nameof(GroundItemHighlightRadius):
                if (ConfigValueParser.TryInt(raw, v => GroundItemHighlightRadius = v)) { Normalize(); return true; }
                return false;
            case nameof(GroundItemHighlightDurationSeconds):
                if (ConfigValueParser.TryDouble(raw, v => GroundItemHighlightDurationSeconds = v)) { Normalize(); return true; }
                return false;
            case nameof(EnableProjectileTracker):
                return ConfigValueParser.TryBool(raw, v => EnableProjectileTracker = v);
            case nameof(ProjectileWaypointTimeoutSeconds):
                if (ConfigValueParser.TryInt(raw, v => ProjectileWaypointTimeoutSeconds = v)) { Normalize(); return true; }
                return false;
            case nameof(EnableAlloyCalculator):
                return ConfigValueParser.TryBool(raw, v => EnableAlloyCalculator = v);
            case nameof(AlloyUnitsPerNugget):
                if (ConfigValueParser.TryInt(raw, v => AlloyUnitsPerNugget = v)) { Normalize(); return true; }
                return false;
            case nameof(AlloySearchNearbyContainers):
                return ConfigValueParser.TryBool(raw, v => AlloySearchNearbyContainers = v);
            case nameof(AlloySearchRadius):
                if (ConfigValueParser.TryInt(raw, v => AlloySearchRadius = v)) { Normalize(); return true; }
                return false;
            case nameof(EnableQuickSwapRadial):
                return ConfigValueParser.TryBool(raw, v => EnableQuickSwapRadial = v);
            case nameof(QuickSwapSelectOnKeyRelease):
                return ConfigValueParser.TryBool(raw, v => QuickSwapSelectOnKeyRelease = v);
            case nameof(EnableSlotIndicators):
                return ConfigValueParser.TryBool(raw, v => EnableSlotIndicators = v);
            case nameof(ShowSlotFreshnessIndicator):
                return ConfigValueParser.TryBool(raw, v => ShowSlotFreshnessIndicator = v);
            case nameof(ShowSlotDurabilityIndicator):
                return ConfigValueParser.TryBool(raw, v => ShowSlotDurabilityIndicator = v);
            case nameof(ShowSlotPreparationIndicator):
                return ConfigValueParser.TryBool(raw, v => ShowSlotPreparationIndicator = v);
            case nameof(ShowSlotLiquidIndicator):
                return ConfigValueParser.TryBool(raw, v => ShowSlotLiquidIndicator = v);
            case nameof(ShowSlotCrucibleIndicator):
                return ConfigValueParser.TryBool(raw, v => ShowSlotCrucibleIndicator = v);
            case nameof(ShowSlotFoodContainerIndicator):
                return ConfigValueParser.TryBool(raw, v => ShowSlotFoodContainerIndicator = v);
            case nameof(ShowSlotNightVisionIndicator):
                return ConfigValueParser.TryBool(raw, v => ShowSlotNightVisionIndicator = v);
            case nameof(EnableAnimalSexIndicators):
                return ConfigValueParser.TryBool(raw, v => EnableAnimalSexIndicators = v);
            case nameof(AnimalIndicatorIncludeWild):
                return ConfigValueParser.TryBool(raw, v => AnimalIndicatorIncludeWild = v);
            case nameof(AnimalIndicatorRange):
                if (ConfigValueParser.TryInt(raw, v => AnimalIndicatorRange = v)) { Normalize(); return true; }
                return false;
            case nameof(AnimalIndicatorOpacity):
                if (ConfigValueParser.TryDouble(raw, v => AnimalIndicatorOpacity = v)) { Normalize(); return true; }
                return false;
            case nameof(AnimalIndicatorScale):
                if (ConfigValueParser.TryDouble(raw, v => AnimalIndicatorScale = v)) { Normalize(); return true; }
                return false;
            case nameof(EnableEntityHealthBars):
                return ConfigValueParser.TryBool(raw, v => EnableEntityHealthBars = v);
            case nameof(HealthBarShowHostiles):
                return ConfigValueParser.TryBool(raw, v => HealthBarShowHostiles = v);
            case nameof(HealthBarShowPassiveFauna):
                return ConfigValueParser.TryBool(raw, v => HealthBarShowPassiveFauna = v);
            case nameof(HealthBarShowTradersAndNpcs):
                return ConfigValueParser.TryBool(raw, v => HealthBarShowTradersAndNpcs = v);
            case nameof(HealthBarShowPlayers):
                return ConfigValueParser.TryBool(raw, v => HealthBarShowPlayers = v);
            case nameof(HealthBarOnlyWhenDamaged):
                return ConfigValueParser.TryBool(raw, v => HealthBarOnlyWhenDamaged = v);
            case nameof(HealthBarRequireSneak):
                return ConfigValueParser.TryBool(raw, v => HealthBarRequireSneak = v);
            case nameof(HealthBarAlwaysShow):
                return ConfigValueParser.TryBool(raw, v => HealthBarAlwaysShow = v);
            case nameof(HealthBarLingerSeconds):
                if (ConfigValueParser.TryDouble(raw, v => HealthBarLingerSeconds = v)) { Normalize(); return true; }
                return false;
            case nameof(HealthBarRange):
                if (ConfigValueParser.TryInt(raw, v => HealthBarRange = v)) { Normalize(); return true; }
                return false;
            case nameof(EnableResourceParticles):
                return ConfigValueParser.TryBool(raw, v => EnableResourceParticles = v);
            case nameof(HighlightResinParticles):
                return ConfigValueParser.TryBool(raw, v => HighlightResinParticles = v);
            case nameof(HighlightTerraPretaParticles):
                return ConfigValueParser.TryBool(raw, v => HighlightTerraPretaParticles = v);
            case nameof(HighlightMeteoricIronParticles):
                return ConfigValueParser.TryBool(raw, v => HighlightMeteoricIronParticles = v);
            case nameof(HighlightRuinedChestParticles):
                return ConfigValueParser.TryBool(raw, v => HighlightRuinedChestParticles = v);
            case nameof(HighlightCrackedVesselParticles):
                return ConfigValueParser.TryBool(raw, v => HighlightCrackedVesselParticles = v);
            case nameof(HighlightBonySoilParticles):
                return ConfigValueParser.TryBool(raw, v => HighlightBonySoilParticles = v);
            case nameof(EnableHandbookRecipeHelpers):
                return ConfigValueParser.TryBool(raw, v => EnableHandbookRecipeHelpers = v);
            case nameof(EnableHandbookVariantScroll):
                return ConfigValueParser.TryBool(raw, v => EnableHandbookVariantScroll = v);
            case nameof(EnableHandbookGridAutoFill):
                return ConfigValueParser.TryBool(raw, v => EnableHandbookGridAutoFill = v);
            case nameof(HandbookAutoFillSkipLockedSlots):
                return ConfigValueParser.TryBool(raw, v => HandbookAutoFillSkipLockedSlots = v);
            case nameof(HandbookAutoFillIncludeOpenChests):
                return ConfigValueParser.TryBool(raw, v => HandbookAutoFillIncludeOpenChests = v);
            case nameof(ShowHandbookToolWrenchAndDurability):
                return ConfigValueParser.TryBool(raw, v => ShowHandbookToolWrenchAndDurability = v);
            case nameof(ShowItemMaxStackTooltip):
                return ConfigValueParser.TryBool(raw, v => ShowItemMaxStackTooltip = v);
            case nameof(HighlightMissingHandbookIngredients):
                return ConfigValueParser.TryBool(raw, v => HighlightMissingHandbookIngredients = v);
            case nameof(HandbookSearchNearbyContainers):
                return ConfigValueParser.TryBool(raw, v => HandbookSearchNearbyContainers = v);
            case nameof(HandbookSearchRadius):
                if (ConfigValueParser.TryInt(raw, v => HandbookSearchRadius = v)) { Normalize(); return true; }
                return false;
            case nameof(ItemActivityNotifierEnabled):
                return ConfigValueParser.TryBool(raw, v => ItemActivityNotifierEnabled = v);
            case nameof(ItemActivityTrackDrops):
                return ConfigValueParser.TryBool(raw, v => ItemActivityTrackDrops = v);
case nameof(ItemActivityTrackContainers):
                // Forzado a true; se ignora el valor entrante para compatibilidad.
                ItemActivityTrackContainers = true;
                return true;
            case nameof(ItemActivityDisplayDurationMs):
                if (ConfigValueParser.TryInt(raw, v => ItemActivityDisplayDurationMs = v)) { Normalize(); return true; }
                return false;
            case nameof(ItemActivityHistoryCapacity):
                if (ConfigValueParser.TryInt(raw, v => ItemActivityHistoryCapacity = v)) { Normalize(); return true; }
                return false;
            case nameof(ItemActivityOverlayAnchor):
                if (ConfigValueParser.TryEnum<OverlayAnchor>(raw, out OverlayAnchor anchor)) { ItemActivityOverlayAnchor = anchor; return true; }
                return false;
            case nameof(ItemActivityShowTotalInPossession):
                return ConfigValueParser.TryBool(raw, v => ItemActivityShowTotalInPossession = v);
            case nameof(ItemActivityOverlayOffsetX):
                if (ConfigValueParser.TryInt(raw, v => ItemActivityOverlayOffsetX = v)) { Normalize(); return true; }
                return false;
            case nameof(ItemActivityOverlayOffsetY):
                if (ConfigValueParser.TryInt(raw, v => ItemActivityOverlayOffsetY = v)) { Normalize(); return true; }
                return false;
            case nameof(ItemActivityMaxVisibleEntries):
                if (ConfigValueParser.TryInt(raw, v => ItemActivityMaxVisibleEntries = v)) { Normalize(); return true; }
                return false;
            case nameof(ItemActivityScanIntervalMs):
                if (ConfigValueParser.TryInt(raw, v => ItemActivityScanIntervalMs = v)) { Normalize(); return true; }
                return false;
            case nameof(EnableBeehiveAlert):
                return ConfigValueParser.TryBool(raw, v => EnableBeehiveAlert = v);
            case nameof(BeehiveAlertRadius):
                if (ConfigValueParser.TryInt(raw, v => BeehiveAlertRadius = v)) { Normalize(); return true; }
                return false;
            case nameof(BeehiveAlertVerticalRange):
                if (ConfigValueParser.TryInt(raw, v => BeehiveAlertVerticalRange = v)) { Normalize(); return true; }
                return false;
            case nameof(BeehiveAlertIconSize):
                if (ConfigValueParser.TryInt(raw, v => BeehiveAlertIconSize = v)) { Normalize(); return true; }
                return false;
            case nameof(BeehiveAlertFontSize):
                if (ConfigValueParser.TryInt(raw, v => BeehiveAlertFontSize = v)) { Normalize(); return true; }
                return false;
            case nameof(BeehiveAlertCooldownMs):
                if (ConfigValueParser.TryInt(raw, v => BeehiveAlertCooldownMs = v)) { Normalize(); return true; }
                return false;
            case nameof(BeehiveAlertShowDistance):
                return ConfigValueParser.TryBool(raw, v => BeehiveAlertShowDistance = v);
            case nameof(EnableCompass):
                return ConfigValueParser.TryBool(raw, v => EnableCompass = v);
            case nameof(CompassShowOrdinals):
                return ConfigValueParser.TryBool(raw, v => CompassShowOrdinals = v);
            case nameof(CompassShowWaypoints):
                return ConfigValueParser.TryBool(raw, v => CompassShowWaypoints = v);
            case nameof(CompassShowDistance):
                return ConfigValueParser.TryBool(raw, v => CompassShowDistance = v);
            case nameof(CompassShowUnpinned):
                return ConfigValueParser.TryBool(raw, v => CompassShowUnpinned = v);
            case nameof(CompassMaxWaypointDistance):
                if (ConfigValueParser.TryInt(raw, v => CompassMaxWaypointDistance = v)) { Normalize(); return true; }
                return false;
            case nameof(CompassVerticalOffset):
                if (ConfigValueParser.TryInt(raw, v => CompassVerticalOffset = v)) { Normalize(); return true; }
                return false;
            case nameof(CompassHorizontalMargin):
                if (ConfigValueParser.TryInt(raw, v => CompassHorizontalMargin = v)) { Normalize(); return true; }
                return false;
            case nameof(CompassScale):
                if (ConfigValueParser.TryDouble(raw, v => CompassScale = v)) { Normalize(); return true; }
                return false;
            case nameof(CompassOpacity):
                if (ConfigValueParser.TryDouble(raw, v => CompassOpacity = v)) { Normalize(); return true; }
                return false;
            case nameof(EnableDebugLogging):
                return ConfigValueParser.TryBool(raw, v => EnableDebugLogging = v);
            default:
                return false;
        }
    }
}
