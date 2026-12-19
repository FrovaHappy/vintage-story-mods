using Modules.Utils.Config;
using Newtonsoft.Json;
using Newtonsoft.Json.Converters;

namespace Comerciantes;

public enum DirectorySyncMode
{
    LastVisitedSnapshot,
    LiveKnownTraders
}

public enum SaturationScope
{
    LocalOnly,
    NearbyPartial,
    Global
}

public enum EconomyMode
{
    // Keep persisted IDs stable. Values 0–2 belonged to retired profiles.
    Custom = 3,
    VeryEasy,
    Easy,
    Normal,
    Hard,
    Extreme
}

/// <summary>
/// Configuracion del mod (reglas de servidor/mundo y preferencias de cliente).
/// </summary>
public sealed class ComerciantesConfig
{
    private EconomyMode _economyMode = EconomyMode.Normal;

    [JsonProperty(nameof(EconomyMode), Order = -2)]
    private string StoredMode
    {
        get => EconomyMode.ToString();
        set => EconomyMode = Enum.TryParse<EconomyMode>(value, true, out var mode) ? mode : EconomyMode.Normal;
    }

    [JsonIgnore]
    public EconomyMode EconomyMode
    {
        get => _economyMode;
        set => ApplyPreset(value);
    }

    [JsonProperty(Order = -1)]
    public double BuyPriceMultiplier { get; set; } = 1.0;

    [JsonProperty(Order = -1)]
    public double SellPayoutMultiplier { get; set; } = 1.0;
    public double CapitalMultiplier { get; set; } = 1;
    public double CapacityMultiplier { get; set; } = 1;
    public double RecoveryMultiplier { get; set; } = 1;
    public double MaxDemandRecoveryDays { get; set; }

    [JsonConverter(typeof(StringEnumConverter))]
    public DirectorySyncMode DirectorySyncMode { get; set; } = DirectorySyncMode.LastVisitedSnapshot;

    [JsonConverter(typeof(StringEnumConverter))]
    public SaturationScope SaturationScope { get; set; } = SaturationScope.NearbyPartial;

    public double SaturationSpilloverRadius { get; set; } = 1500.0;
    public double SaturationSpilloverFactor { get; set; } = 0.35;
    public double SaturationMinFloor { get; set; } = 0.10;
    public double SaturationS50 { get; set; } = 15.0;
    public double SaturationCurvePower { get; set; } = 1.6;
    public double SaturationRecoveryPerDay { get; set; } = 8.0;
    public int SaturationMaxUnits { get; set; }
    public double SaturationCapWindowDays { get; set; } = 3.0;
    public Dictionary<string, List<string>> SaturationGroups { get; set; } = new(StringComparer.OrdinalIgnoreCase);
    public Dictionary<string, SaturationCapOverride> SaturationCaps { get; set; } = new(StringComparer.OrdinalIgnoreCase);

    public double DailyDemandMinPct { get; set; } = 20.0;
    public double DailyDemandMaxPct { get; set; } = 50.0;
    public double MinDurabilityRatio { get; set; } = 0.50;
    public double AntiArbitrageCapFactor { get; set; } = 0.75;
    public double MaxPhysicalTradeDistance { get; set; } = 6.0;
    public double TransportRate { get; set; } = .01;

    public Dictionary<string, double> ItemValueOverrides { get; set; } = new(StringComparer.OrdinalIgnoreCase);

    public bool ShowValuationInInventoryTooltip { get; set; } = false;
    public bool EnableInstantTrade { get; set; } = false;
    public bool PreserveProsperityOnInactivity { get; set; } = true;
    public bool ProsperityEnabled { get; set; } = true;
    public ProsperityRules Prosperity { get; set; } = new();
    public RequestRules Requests { get; set; } = new();
    public bool EnableOrders { get; set; } = true;
    public bool AllowInferredValues { get; set; } = true;
    public bool EnableRegionalEvents { get; set; } = true;
    public double SeasonStrength { get; set; } = 1;
    public bool EnableDebugLogging { get; set; } = false;

    public bool IsWithinTradeDistance(double distance) =>
        EnableInstantTrade || distance <= MaxPhysicalTradeDistance;

    public bool ApplyPreset(EconomyMode preset)
    {
        if (!Enum.IsDefined(typeof(EconomyMode), preset))
        {
            preset = EconomyMode.Normal;
        }

        _economyMode = preset;
        if (preset == EconomyMode.Custom) return true;
        (BuyPriceMultiplier, SellPayoutMultiplier, CapitalMultiplier, CapacityMultiplier,
            AntiArbitrageCapFactor, SaturationSpilloverFactor, MinDurabilityRatio) = preset switch
        {
            EconomyMode.VeryEasy => (.75, 1.35, 2d, 2d, .90, .10, .30),
            EconomyMode.Easy => (.90, 1.15, 1.5, 1.5, .85, .20, .40),
            EconomyMode.Hard => (1.20, .80, .80, .75, .65, .50, .65),
            EconomyMode.Extreme => (1.50, .60, .60, .50, .55, .65, .80),
            _ => (1d, 1d, 1d, 1d, .75, .35, .50)
        };
        RecoveryMultiplier = CapacityMultiplier;
        return true;
    }

    public EconomyMode DetectMatchingPreset()
    {
        foreach (EconomyMode candidate in Enum.GetValues<EconomyMode>())
        {
            if (candidate == EconomyMode.Custom) continue;
            var probe = new ComerciantesConfig();
            probe.ApplyPreset(candidate);
            if (Math.Abs(BuyPriceMultiplier - probe.BuyPriceMultiplier) < 0.0001
                && Math.Abs(SellPayoutMultiplier - probe.SellPayoutMultiplier) < 0.0001
                && CapitalMultiplier == probe.CapitalMultiplier && CapacityMultiplier == probe.CapacityMultiplier
                && RecoveryMultiplier == probe.RecoveryMultiplier && MinDurabilityRatio == probe.MinDurabilityRatio
                && AntiArbitrageCapFactor == probe.AntiArbitrageCapFactor
                && SaturationSpilloverFactor == probe.SaturationSpilloverFactor)
            {
                return candidate;
            }
        }

        return EconomyMode.Custom;
    }

    public void Normalize()
    {
        if (Prosperity?.Valid != true) Prosperity = new();
        if (Requests?.Valid != true) Requests = new();
        SeasonStrength = NormalizeFinite(SeasonStrength, 0, 2, 1);
        if (!Enum.IsDefined(typeof(DirectorySyncMode), DirectorySyncMode)) DirectorySyncMode = DirectorySyncMode.LastVisitedSnapshot;
        if (!Enum.IsDefined(typeof(SaturationScope), SaturationScope)) SaturationScope = SaturationScope.NearbyPartial;

        BuyPriceMultiplier = NormalizeFinite(BuyPriceMultiplier, 0.10, 20.0, 1.0);
        SellPayoutMultiplier = NormalizeFinite(SellPayoutMultiplier, 0.10, 20.0, 1.0);

        CapitalMultiplier = NormalizeFinite(CapitalMultiplier, .1, 10, 1);
        CapacityMultiplier = NormalizeFinite(CapacityMultiplier, .1, 10, 1);
        RecoveryMultiplier = NormalizeFinite(RecoveryMultiplier, .1, 10, 1);
        MaxDemandRecoveryDays = NormalizeFinite(MaxDemandRecoveryDays, 0, 365, 0);
        SaturationSpilloverRadius = NormalizeFinite(SaturationSpilloverRadius, 0, 100_000.0, 1500.0);
        SaturationSpilloverFactor = NormalizeFinite(SaturationSpilloverFactor, 0.0, 1.0, 0.35);
        SaturationMinFloor = NormalizeFinite(SaturationMinFloor, 0.0, 1.0, 0.10);
        SaturationS50 = NormalizeFinite(SaturationS50, 0.01, 100_000.0, 15.0);
        SaturationCurvePower = NormalizeFinite(SaturationCurvePower, 0.1, 10.0, 1.6);
        SaturationRecoveryPerDay = NormalizeFinite(SaturationRecoveryPerDay, 0.0, 100_000.0, 8.0);
        SaturationMaxUnits = Math.Clamp(SaturationMaxUnits, 0, 20);
        SaturationCapWindowDays = NormalizeFinite(SaturationCapWindowDays, 1.0, 30.0, 3.0);
        SaturationGroups = SaturationGroupRegistry.NormalizeGroups(SaturationGroups);
        SaturationCaps = SaturationCapRegistry.NormalizeCaps(SaturationCaps);
        DailyDemandMinPct = NormalizeFinite(DailyDemandMinPct, 0, 60, 20.0);
        DailyDemandMaxPct = NormalizeFinite(DailyDemandMaxPct, 0, 60, 50.0);
        MinDurabilityRatio = NormalizeFinite(MinDurabilityRatio, 0.0, 1.0, 0.50);
        AntiArbitrageCapFactor = NormalizeFinite(AntiArbitrageCapFactor, 0.0, 1.0, 0.75);
        MaxPhysicalTradeDistance = NormalizeFinite(MaxPhysicalTradeDistance, 0.0, 256.0, 6.0);
        TransportRate = NormalizeFinite(TransportRate, .001, 10, .01);

        ItemValueOverrides = NormalizeOverrides(ItemValueOverrides);

        _economyMode = DetectMatchingPreset();
    }

    private static double NormalizeFinite(double value, double min, double max, double fallback)
    {
        if (double.IsNaN(value) || double.IsInfinity(value)) return fallback;
        return Math.Clamp(value, min, max);
    }

    internal static Dictionary<string, double> NormalizeOverrides(Dictionary<string, double>? source)
    {
        var result = new Dictionary<string, double>(StringComparer.OrdinalIgnoreCase);
        if (source == null) return result;

        foreach ((string key, double value) in source)
        {
            if (!ProductDefinition.Code(key.Trim()) || !double.IsFinite(value) || value > 1e6) continue;
            result[key.Trim()] = Math.Max(value, 0);
        }

        return result;
    }

}
