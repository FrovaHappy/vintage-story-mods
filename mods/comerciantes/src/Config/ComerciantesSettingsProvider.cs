using Modules.Setting;
using Newtonsoft.Json;
using Newtonsoft.Json.Linq;

namespace Comerciantes;

/// <summary>
/// Schema and mutation hooks for Trader Overhaul settings.
/// </summary>
public sealed class ComerciantesSettingsProvider : SettingsProvider<ComerciantesConfig>
{
    private const string TabId = "main";
    private const string EconomySubTab = "economy";
    private const string SaturationSubTab = "saturation";
    private const string RulesSubTab = "rules";
    private const string DebugSubTab = "debug";

    public override string ModId => "tradersoverhaul";
    public override string DisplayName => "Trader Overhaul";
    public override string LogoAsset => "tradersoverhaul:textures/gui/modicon.png";
    public override string RequiredApiRange => "[1.0,2.0)";

    protected override ComerciantesConfig CreateConfig() => new();

    protected override void RegisterDescriptors(ISettingRegistry registry)
    {
        registry.AddTab(TabId, "config-tab-general", 0);
        registry.AddSubTab(TabId, EconomySubTab, "config-section-economy", 0);
        registry.AddSubTab(TabId, SaturationSubTab, "config-section-saturation", 1);
        registry.AddSubTab(TabId, RulesSubTab, "config-section-rules", 2);
        registry.AddSubTab(TabId, DebugSubTab, "config-section-debug", 3);
        registry.AddSection(TabId, EconomySubTab, EconomySubTab, "config-section-economy", 0);
        registry.AddSection(TabId, SaturationSubTab, SaturationSubTab, "config-section-saturation", 1);
        registry.AddSection(TabId, RulesSubTab, RulesSubTab, "config-section-rules", 2);
        registry.AddSection(TabId, DebugSubTab, DebugSubTab, "config-section-debug", 3);

        Add(registry, EconomySubTab, 10, "EconomyMode", "EconomyMode", SettingAuthority.Server,
            new EnumSettingPrimitive<EconomyMode>(), EconomyMode.Balanced,
            SettingConstraints.Choice(Enum.GetNames<EconomyMode>()),
            v => v.EconomyMode, (v, val) => v.EconomyMode = val, "config-economy-mode");
        Add(registry, EconomySubTab, 20, "BuyPriceMultiplier", "BuyPriceMultiplier", SettingAuthority.Server,
            new FloatSettingPrimitive(), 1.0, SettingConstraints.Range(0.1, 20.0, 0.05),
            v => v.BuyPriceMultiplier, (v, val) => v.BuyPriceMultiplier = val, "config-buy-price-multiplier");
        Add(registry, EconomySubTab, 30, "SellPayoutMultiplier", "SellPayoutMultiplier", SettingAuthority.Server,
            new FloatSettingPrimitive(), 1.0, SettingConstraints.Range(0.1, 20.0, 0.05),
            v => v.SellPayoutMultiplier, (v, val) => v.SellPayoutMultiplier = val, "config-sell-payout-multiplier");
        Add(registry, EconomySubTab, 40, "DirectorySyncMode", "DirectorySyncMode", SettingAuthority.Server,
            new EnumSettingPrimitive<DirectorySyncMode>(), DirectorySyncMode.LastVisitedSnapshot,
            SettingConstraints.Choice(Enum.GetNames<DirectorySyncMode>()),
            v => v.DirectorySyncMode, (v, val) => v.DirectorySyncMode = val, "config-directory-sync-mode");
        Add(registry, EconomySubTab, 50, "EnableInstantTrade", "EnableInstantTrade", SettingAuthority.Server,
            new BoolSettingPrimitive(), false, SettingConstraints.None,
            v => v.EnableInstantTrade, (v, val) => v.EnableInstantTrade = val, "config-enable-instant-trade");
        Add(registry, EconomySubTab, 60, "ShowValuationInInventoryTooltip", "ShowValuationInInventoryTooltip",
            SettingAuthority.Client, new BoolSettingPrimitive(), false, SettingConstraints.None,
            v => v.ShowValuationInInventoryTooltip, (v, val) => v.ShowValuationInInventoryTooltip = val,
            "config-show-valuation-tooltip");

        Add(registry, SaturationSubTab, 110, "SaturationScope", "SaturationScope", SettingAuthority.Server,
            new EnumSettingPrimitive<SaturationScope>(), SaturationScope.NearbyPartial,
            SettingConstraints.Choice(Enum.GetNames<SaturationScope>()),
            v => v.SaturationScope, (v, val) => v.SaturationScope = val, "config-saturation-scope");
        Add(registry, SaturationSubTab, 120, "SaturationSpilloverRadius", "SaturationSpilloverRadius", SettingAuthority.Server,
            new FloatSettingPrimitive(), 1500.0, SettingConstraints.Range(100, 10000, 100),
            v => v.SaturationSpilloverRadius, (v, val) => v.SaturationSpilloverRadius = val, "config-saturation-spillover-radius");
        Add(registry, SaturationSubTab, 130, "SaturationSpilloverFactor", "SaturationSpilloverFactor", SettingAuthority.Server,
            new FloatSettingPrimitive(), 0.35, SettingConstraints.Range(0, 1, 0.05),
            v => v.SaturationSpilloverFactor, (v, val) => v.SaturationSpilloverFactor = val, "config-saturation-spillover-factor");
        Add(registry, SaturationSubTab, 140, "SaturationS50", "SaturationS50", SettingAuthority.Server,
            new FloatSettingPrimitive(), 15.0, SettingConstraints.Range(5, 200, 5),
            v => v.SaturationS50, (v, val) => v.SaturationS50 = val, "config-saturation-s50");
        Add(registry, SaturationSubTab, 145, "SaturationCurvePower", "SaturationCurvePower", SettingAuthority.Server,
            new FloatSettingPrimitive(), 1.6, SettingConstraints.Range(0.5, 3, 0.05),
            v => v.SaturationCurvePower, (v, val) => v.SaturationCurvePower = val, "config-saturation-curve-power");
        Add(registry, SaturationSubTab, 150, "SaturationMinFloor", "SaturationMinFloor", SettingAuthority.Server,
            new FloatSettingPrimitive(), 0.10, SettingConstraints.Range(0.05, 1, 0.05),
            v => v.SaturationMinFloor, (v, val) => v.SaturationMinFloor = val, "config-saturation-min-floor");
        Add(registry, SaturationSubTab, 160, "SaturationRecoveryPerDay", "SaturationRecoveryPerDay", SettingAuthority.Server,
            new FloatSettingPrimitive(), 8.0, SettingConstraints.Range(0.5, 50, 0.5),
            v => v.SaturationRecoveryPerDay, (v, val) => v.SaturationRecoveryPerDay = val, "config-saturation-recovery-per-day");
        Add(registry, SaturationSubTab, 170, "SaturationMaxUnits", "SaturationMaxUnits", SettingAuthority.Server,
            new IntSettingPrimitive(), 2, SettingConstraints.Range(0, 20, 1),
            v => v.SaturationMaxUnits, (v, val) => v.SaturationMaxUnits = val, "config-saturation-max-units");
        Add(registry, SaturationSubTab, 175, "SaturationCapWindowDays", "SaturationCapWindowDays", SettingAuthority.Server,
            new FloatSettingPrimitive(), 3.0, SettingConstraints.Range(1, 30, 0.5),
            v => v.SaturationCapWindowDays, (v, val) => v.SaturationCapWindowDays = val, "config-saturation-cap-window-days");

        AddCodec(registry, SaturationSubTab, 180, "SaturationGroups", "SaturationGroups", "config-saturation-groups",
            v => v.SaturationGroups, (v, val) => v.SaturationGroups = val,
            CreateGroupsCodec());
        AddCodec(registry, SaturationSubTab, 190, "SaturationCaps", "SaturationCaps", "config-saturation-caps",
            v => v.SaturationCaps, (v, val) => v.SaturationCaps = val,
            CreateCapsCodec());

        Add(registry, RulesSubTab, 210, "DailyDemandMinPct", "DailyDemandMinPct", SettingAuthority.Server,
            new FloatSettingPrimitive(), 20.0, SettingConstraints.Range(0, 100, 5),
            v => v.DailyDemandMinPct, (v, val) => v.DailyDemandMinPct = val, "config-daily-demand-min-pct");
        Add(registry, RulesSubTab, 220, "DailyDemandMaxPct", "DailyDemandMaxPct", SettingAuthority.Server,
            new FloatSettingPrimitive(), 50.0, SettingConstraints.Range(0, 150, 5),
            v => v.DailyDemandMaxPct, (v, val) => v.DailyDemandMaxPct = val, "config-daily-demand-max-pct");
        Add(registry, RulesSubTab, 230, "MinDurabilityRatio", "MinDurabilityRatio", SettingAuthority.Server,
            new FloatSettingPrimitive(), 0.80, SettingConstraints.Range(0, 1, 0.05),
            v => v.MinDurabilityRatio, (v, val) => v.MinDurabilityRatio = val, "config-min-durability-ratio");
        Add(registry, RulesSubTab, 240, "AntiArbitrageCapFactor", "AntiArbitrageCapFactor", SettingAuthority.Server,
            new FloatSettingPrimitive(), 0.85, SettingConstraints.Range(0.3, 1, 0.05),
            v => v.AntiArbitrageCapFactor, (v, val) => v.AntiArbitrageCapFactor = val, "config-anti-arbitrage-cap-factor");
        Add(registry, RulesSubTab, 250, "MaxPhysicalTradeDistance", "MaxPhysicalTradeDistance", SettingAuthority.Server,
            new FloatSettingPrimitive(), 6.0, SettingConstraints.Range(2, 20, 1),
            v => v.MaxPhysicalTradeDistance, (v, val) => v.MaxPhysicalTradeDistance = val, "config-max-physical-trade-distance");
        AddCodec(registry, RulesSubTab, 260, "ItemValueOverrides", "ItemValueOverrides", "config-item-value-overrides",
            v => v.ItemValueOverrides, (v, val) => v.ItemValueOverrides = val,
            CreateValueOverridesCodec());

        Add(registry, DebugSubTab, 910, "EnableDebugLogging", "EnableDebugLogging", SettingAuthority.Server,
            new BoolSettingPrimitive(), false, SettingConstraints.None,
            v => v.EnableDebugLogging, (v, val) => v.EnableDebugLogging = val, "config-enable-debug-logging");
    }

    private static void Add<T>(
        ISettingRegistry registry,
        string subTab,
        int order,
        string id,
        string jsonKey,
        SettingAuthority authority,
        ISettingPrimitive<T> primitive,
        T defaultValue,
        SettingConstraints constraints,
        Func<ComerciantesConfig, T> get,
        Action<ComerciantesConfig, T> set,
        string labelKey)
    {
        registry.AddDescriptor(new SettingDescriptor<ComerciantesConfig, T>
        {
            Id = id,
            JsonKey = jsonKey,
            TabId = TabId,
            SubTabId = subTab,
            SectionId = subTab,
            Authority = authority,
            Order = order,
            LabelKey = labelKey,
            HelpKey = $"{labelKey}-comment",
            Primitive = primitive,
            Default = defaultValue,
            Constraints = constraints,
            Get = get,
            Set = set
        });
    }

    private static void AddCodec<T>(
        ISettingRegistry registry,
        string subTab,
        int order,
        string id,
        string jsonKey,
        string labelKey,
        Func<ComerciantesConfig, T> get,
        Action<ComerciantesConfig, T> set,
        ISettingPrimitive<T> primitive)
    {
        registry.AddDescriptor(new SettingDescriptor<ComerciantesConfig, T>
        {
            Id = id,
            JsonKey = jsonKey,
            TabId = TabId,
            SubTabId = subTab,
            SectionId = subTab,
            Authority = SettingAuthority.Server,
            Order = order,
            LabelKey = labelKey,
            HelpKey = $"{labelKey}-comment",
            Primitive = primitive,
            Default = Activator.CreateInstance<T>()!,
            Constraints = SettingConstraints.None,
            Get = get,
            Set = set
        });
    }

    private static ISettingPrimitive<Dictionary<string, List<string>>> CreateGroupsCodec()
    {
        return SettingPrimitives.Codec<Dictionary<string, List<string>>>(
            raw =>
            {
                if (raw.Token == null) return (true, new Dictionary<string, List<string>>(StringComparer.OrdinalIgnoreCase));
                try
                {
                    Dictionary<string, List<string>>? value = raw.Token.ToObject<Dictionary<string, List<string>>>();
                    return value == null
                        ? (false, new Dictionary<string, List<string>>(StringComparer.OrdinalIgnoreCase))
                        : (true, value);
                }
                catch
                {
                    return (false, new Dictionary<string, List<string>>(StringComparer.OrdinalIgnoreCase));
                }
            },
            value => SettingRawValue.From(JToken.FromObject(value)),
            value => NormalizeGroups(value));
    }

    private static ISettingPrimitive<Dictionary<string, SaturationCapOverride>> CreateCapsCodec()
    {
        return SettingPrimitives.Codec<Dictionary<string, SaturationCapOverride>>(
            raw =>
            {
                if (raw.Token == null) return (true, new Dictionary<string, SaturationCapOverride>(StringComparer.OrdinalIgnoreCase));
                try
                {
                    Dictionary<string, SaturationCapOverride>? value = raw.Token.ToObject<Dictionary<string, SaturationCapOverride>>();
                    return value == null
                        ? (false, new Dictionary<string, SaturationCapOverride>(StringComparer.OrdinalIgnoreCase))
                        : (true, value);
                }
                catch
                {
                    return (false, new Dictionary<string, SaturationCapOverride>(StringComparer.OrdinalIgnoreCase));
                }
            },
            value => SettingRawValue.From(JToken.FromObject(value)),
            value => NormalizeCaps(value));
    }

    private static ISettingPrimitive<Dictionary<string, double>> CreateValueOverridesCodec()
    {
        return SettingPrimitives.Codec<Dictionary<string, double>>(
            raw =>
            {
                if (raw.Token == null) return (true, new Dictionary<string, double>(StringComparer.OrdinalIgnoreCase));
                try
                {
                    if (raw.Token.Type == JTokenType.String)
                    {
                        string? json = raw.Token.Value<string>();
                        if (string.IsNullOrWhiteSpace(json)) return (false, new Dictionary<string, double>(StringComparer.OrdinalIgnoreCase));
                        Dictionary<string, double>? parsed = JsonConvert.DeserializeObject<Dictionary<string, double>>(json);
                        return parsed == null
                            ? (false, new Dictionary<string, double>(StringComparer.OrdinalIgnoreCase))
                            : (true, parsed);
                    }
                    Dictionary<string, double>? value = raw.Token.ToObject<Dictionary<string, double>>();
                    return value == null
                        ? (false, new Dictionary<string, double>(StringComparer.OrdinalIgnoreCase))
                        : (true, value);
                }
                catch
                {
                    return (false, new Dictionary<string, double>(StringComparer.OrdinalIgnoreCase));
                }
            },
            value => SettingRawValue.From(JToken.FromObject(value)),
            value => NormalizeOverrides(value));
    }

    private static Dictionary<string, List<string>> NormalizeGroups(Dictionary<string, List<string>>? source)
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
            if (clean.Count > 0) result[id.Trim()] = clean;
        }
        return result;
    }

    private static Dictionary<string, SaturationCapOverride> NormalizeCaps(Dictionary<string, SaturationCapOverride>? source)
    {
        var result = new Dictionary<string, SaturationCapOverride>(StringComparer.OrdinalIgnoreCase);
        if (source == null) return result;
        foreach ((string pattern, SaturationCapOverride cap) in source)
        {
            if (string.IsNullOrWhiteSpace(pattern) || cap == null) continue;
            int? maxUnits = cap.MaxUnits.HasValue && cap.MaxUnits.Value >= 0
                ? Math.Clamp(cap.MaxUnits.Value, 0, 20)
                : null;
            double? maxGev = cap.MaxVolumeGev.HasValue && double.IsFinite(cap.MaxVolumeGev.Value)
                ? Math.Clamp(cap.MaxVolumeGev.Value, 0, 1_000_000_000)
                : null;
            var clean = new SaturationCapOverride { MaxUnits = maxUnits, MaxVolumeGev = maxGev };
            if (clean.MaxUnits.HasValue || clean.MaxVolumeGev.HasValue) result[pattern.Trim()] = clean;
        }
        return result;
    }

    private static Dictionary<string, double> NormalizeOverrides(Dictionary<string, double>? source)
    {
        var result = new Dictionary<string, double>(StringComparer.OrdinalIgnoreCase);
        if (source == null) return result;
        foreach ((string key, double value) in source)
        {
            if (string.IsNullOrWhiteSpace(key) || !double.IsFinite(value)) continue;
            result[key.Trim()] = Math.Clamp(value, 0, 1_000_000_000);
        }
        return result;
    }

    protected override void ApplyDomainChange(string? changedKey, ComerciantesConfig config, SettingAuthority authority)
    {
        if (authority != SettingAuthority.Server) return;
        if (string.Equals(changedKey, nameof(ComerciantesConfig.EconomyMode), StringComparison.OrdinalIgnoreCase) &&
            config.EconomyMode != EconomyMode.Custom)
        {
            config.ApplyPreset(config.EconomyMode);
        }
    }

    protected override void NormalizeConfig(ComerciantesConfig config)
    {
        config.Normalize();
    }
}
