using Newtonsoft.Json;
using Newtonsoft.Json.Converters;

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
    public const int MinWorldCorrelationRadius = 2;
    public const int MaxWorldCorrelationRadius = 32;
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
    public bool ItemActivityOverlayEnabled { get; set; } = true;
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

    // Inventarios moddeados que deben contar como posesion aunque no hereden de InventoryBasePlayer.
    [System.ComponentModel.EditorBrowsable(System.ComponentModel.EditorBrowsableState.Never)]
    public HashSet<string> ItemActivityAdditionalTrackedInventories { get; set; } = new(StringComparer.OrdinalIgnoreCase);

    // Inventarios que deben ignorarse aunque hereden de InventoryBasePlayer (transitorios/de sistema).
    [System.ComponentModel.EditorBrowsable(System.ComponentModel.EditorBrowsableState.Never)]
    public HashSet<string> ItemActivityIgnoredInventories { get; set; } = new(StringComparer.OrdinalIgnoreCase);

    // Radio alrededor del jugador para reconocer ítems del mundo recogidos del suelo.
    [System.ComponentModel.EditorBrowsable(System.ComponentModel.EditorBrowsableState.Never)]
    public int ItemActivityWorldCorrelationRadius { get; set; } = 8;

    // Fase 6: HUD de colmenas (accesibilidad)
    public bool EnableInteractionIndicator { get; set; } = true;
    public bool InteractionProgress { get; set; } = true;
    public bool InteractionName { get; set; } = true;
    public bool InteractionWarnings { get; set; } = true;
    public bool InteractionWarningsOnly { get; set; }
    public int InteractionSize { get; set; } = 24;
    public int InteractionOpacity { get; set; } = 95;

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
    public bool LockedSlotsMigratedToServer { get; set; }

    public void Normalize()
    {
        var normalizedLocks = new Dictionary<string, HashSet<int>>(StringComparer.OrdinalIgnoreCase);
        if (LockedSlots != null)
        {
            foreach (KeyValuePair<string, HashSet<int>> entry in LockedSlots)
            {
                if (string.IsNullOrWhiteSpace(entry.Key) || entry.Value == null || entry.Value.Count == 0)
                {
                    continue;
                }

                var slots = new HashSet<int>(entry.Value.Where(index => index >= 0));
                if (slots.Count > 0)
                {
                    normalizedLocks[entry.Key] = slots;
                }
            }
        }
        LockedSlots = normalizedLocks;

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
        InteractionSize = Math.Clamp(InteractionSize, 16, 48);
        InteractionOpacity = Math.Clamp(InteractionOpacity, 20, 100);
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
}
