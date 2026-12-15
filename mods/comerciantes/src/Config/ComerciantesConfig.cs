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
    Stingy,
    Balanced,
    Businessman,
    Custom
}

/// <summary>
/// Configuracion del mod (reglas de servidor/mundo y preferencias de cliente).
/// </summary>
public sealed class ComerciantesConfig
{
    private EconomyMode _economyMode = EconomyMode.Balanced;

    [JsonConverter(typeof(StringEnumConverter))]
    [JsonProperty(Order = -2)]
    public EconomyMode EconomyMode
    {
        get => _economyMode;
        set
        {
            if (!Enum.IsDefined(typeof(EconomyMode), value))
            {
                ApplyPreset(EconomyMode.Balanced);
                return;
            }

            if (value == EconomyMode.Custom)
            {
                _economyMode = value;
                return;
            }

            ApplyPreset(value);
        }
    }

    [JsonProperty(Order = -1)]
    public double BuyPriceMultiplier { get; set; } = 1.0;

    [JsonProperty(Order = -1)]
    public double SellPayoutMultiplier { get; set; } = 1.0;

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
    public int SaturationMaxUnits { get; set; } = 2;
    public double SaturationCapWindowDays { get; set; } = 3.0;
    public Dictionary<string, List<string>> SaturationGroups { get; set; } = new(StringComparer.OrdinalIgnoreCase);
    public Dictionary<string, SaturationCapOverride> SaturationCaps { get; set; } = new(StringComparer.OrdinalIgnoreCase);

    public double DailyDemandMinPct { get; set; } = 20.0;
    public double DailyDemandMaxPct { get; set; } = 50.0;
    public double MinDurabilityRatio { get; set; } = 0.80;
    public double AntiArbitrageCapFactor { get; set; } = 0.85;
    public double MaxPhysicalTradeDistance { get; set; } = 6.0;

    public Dictionary<string, double> ItemValueOverrides { get; set; } = new(StringComparer.OrdinalIgnoreCase);

    public bool ShowValuationInInventoryTooltip { get; set; } = false;
    public bool EnableInstantTrade { get; set; } = false;
    public bool EnableDebugLogging { get; set; } = false;

    public bool IsWithinTradeDistance(double distance) =>
        EnableInstantTrade || distance <= MaxPhysicalTradeDistance;

    public double GetBuyPriceMultiplier() => BuyPriceMultiplier;

    public double GetSellPayoutMultiplier() => SellPayoutMultiplier;

    public bool ApplyPreset(EconomyMode preset)
    {
        if (!Enum.IsDefined(typeof(EconomyMode), preset))
        {
            preset = EconomyMode.Balanced;
        }

        _economyMode = preset;
        switch (preset)
        {
            case EconomyMode.Stingy:
                BuyPriceMultiplier = 1.25;
                SellPayoutMultiplier = 0.75;
                return true;
            case EconomyMode.Balanced:
                BuyPriceMultiplier = 1.00;
                SellPayoutMultiplier = 1.00;
                return true;
            case EconomyMode.Businessman:
                BuyPriceMultiplier = 1.00;
                SellPayoutMultiplier = 1.20;
                return true;
            case EconomyMode.Custom:
                return true;
            default:
                return false;
        }
    }

    public EconomyMode DetectMatchingPreset()
    {
        foreach (EconomyMode candidate in new[]
        {
            EconomyMode.Stingy,
            EconomyMode.Balanced,
            EconomyMode.Businessman
        })
        {
            var probe = new ComerciantesConfig();
            probe.ApplyPreset(candidate);
            if (Math.Abs(BuyPriceMultiplier - probe.BuyPriceMultiplier) < 0.0001
                && Math.Abs(SellPayoutMultiplier - probe.SellPayoutMultiplier) < 0.0001)
            {
                return candidate;
            }
        }

        return EconomyMode.Custom;
    }

    public void Normalize()
    {
        if (!Enum.IsDefined(typeof(DirectorySyncMode), DirectorySyncMode)) DirectorySyncMode = DirectorySyncMode.LastVisitedSnapshot;
        if (!Enum.IsDefined(typeof(SaturationScope), SaturationScope)) SaturationScope = SaturationScope.NearbyPartial;

        BuyPriceMultiplier = NormalizeFinite(BuyPriceMultiplier, 0.10, 20.0, 1.0);
        SellPayoutMultiplier = NormalizeFinite(SellPayoutMultiplier, 0.10, 20.0, 1.0);

        SaturationSpilloverRadius = NormalizeFinite(SaturationSpilloverRadius, 1.0, 100_000.0, 1500.0);
        SaturationSpilloverFactor = NormalizeFinite(SaturationSpilloverFactor, 0.0, 10.0, 0.35);
        SaturationMinFloor = NormalizeFinite(SaturationMinFloor, 0.0, 1.0, 0.10);
        SaturationS50 = NormalizeFinite(SaturationS50, 0.01, 100_000.0, 15.0);
        SaturationCurvePower = NormalizeFinite(SaturationCurvePower, 0.1, 10.0, 1.6);
        SaturationRecoveryPerDay = NormalizeFinite(SaturationRecoveryPerDay, 0.0, 100_000.0, 8.0);
        SaturationMaxUnits = Math.Clamp(SaturationMaxUnits, 0, 20);
        SaturationCapWindowDays = NormalizeFinite(SaturationCapWindowDays, 1.0, 30.0, 3.0);
        SaturationGroups = NormalizeGroups(SaturationGroups);
        SaturationCaps = NormalizeCaps(SaturationCaps);
        DailyDemandMinPct = NormalizeFinite(DailyDemandMinPct, -100.0, 1000.0, 20.0);
        DailyDemandMaxPct = NormalizeFinite(DailyDemandMaxPct, -100.0, 1000.0, 50.0);
        MinDurabilityRatio = NormalizeFinite(MinDurabilityRatio, 0.0, 1.0, 0.80);
        AntiArbitrageCapFactor = NormalizeFinite(AntiArbitrageCapFactor, 0.0, 10.0, 0.85);
        MaxPhysicalTradeDistance = NormalizeFinite(MaxPhysicalTradeDistance, 0.0, 256.0, 6.0);

        ItemValueOverrides = NormalizeOverrides(ItemValueOverrides);

        EconomyMode = DetectMatchingPreset();
    }

    private static double NormalizeFinite(double value, double min, double max, double fallback)
    {
        if (double.IsNaN(value) || double.IsInfinity(value)) return fallback;
        return Math.Clamp(value, min, max);
    }

    private static Dictionary<string, double> NormalizeOverrides(Dictionary<string, double>? source)
    {
        var result = new Dictionary<string, double>(StringComparer.OrdinalIgnoreCase);
        if (source == null) return result;

        foreach ((string key, double value) in source)
        {
            if (string.IsNullOrWhiteSpace(key) || double.IsNaN(value) || double.IsInfinity(value)) continue;
            result[key] = Math.Clamp(value, 0.0, 1_000_000_000.0);
        }

        return result;
    }

    private static Dictionary<string, List<string>> NormalizeGroups(
        Dictionary<string, List<string>>? source)
    {
        var result = new Dictionary<string, List<string>>(StringComparer.OrdinalIgnoreCase);
        if (source == null) return result;

        foreach ((string id, List<string> patterns) in source)
        {
            if (string.IsNullOrWhiteSpace(id) || patterns == null) continue;

            List<string> clean = patterns
                .Where(pattern => !string.IsNullOrWhiteSpace(pattern))
                .Select(pattern => pattern.Trim())
                .Distinct(StringComparer.OrdinalIgnoreCase)
                .Take(256)
                .ToList();

            if (clean.Count > 0)
            {
                result[id.Trim()] = clean;
            }
        }

        return result;
    }

    private static Dictionary<string, SaturationCapOverride> NormalizeCaps(
        Dictionary<string, SaturationCapOverride>? source)
    {
        var result = new Dictionary<string, SaturationCapOverride>(StringComparer.OrdinalIgnoreCase);
        if (source == null) return result;

        foreach ((string pattern, SaturationCapOverride cap) in source)
        {
            if (string.IsNullOrWhiteSpace(pattern) || cap == null) continue;

            int? maxUnits = null;
            if (cap.MaxUnits.HasValue && cap.MaxUnits.Value >= 0)
            {
                maxUnits = Math.Clamp(cap.MaxUnits.Value, 0, 20);
            }

            double? maxGev = null;
            if (cap.MaxVolumeGev.HasValue
                && !double.IsNaN(cap.MaxVolumeGev.Value)
                && !double.IsInfinity(cap.MaxVolumeGev.Value))
            {
                maxGev = Math.Clamp(cap.MaxVolumeGev.Value, 0.0, 1_000_000_000.0);
            }

            var clean = new SaturationCapOverride
            {
                MaxUnits = maxUnits,
                MaxVolumeGev = maxGev
            };

            if (clean.MaxUnits.HasValue || clean.MaxVolumeGev.HasValue)
            {
                result[pattern.Trim()] = clean;
            }
        }

        return result;
    }
}
