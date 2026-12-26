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
    private const string AdvancedSubTab = "advanced";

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
        registry.AddSubTab(TabId, AdvancedSubTab, "config-section-debug", 3);
        registry.AddSection(TabId, EconomySubTab, EconomySubTab, "config-section-economy", 0);
        registry.AddSection(TabId, SaturationSubTab, SaturationSubTab, "config-section-saturation", 1);
        registry.AddSection(TabId, RulesSubTab, RulesSubTab, "config-section-rules", 2);
        registry.AddSection(TabId, AdvancedSubTab, AdvancedSubTab, "config-section-debug", 3);

        Add(registry, EconomySubTab, 10, "EconomyMode", "EconomyMode", SettingAuthority.Server,
            new EnumSettingPrimitive<EconomyMode>(), EconomyMode.Normal,
            SettingConstraints.Choice(Enum.GetNames<EconomyMode>()),
            v => v.EconomyMode, (v, val) => v.EconomyMode = val, "config-economy-mode");
        Add(registry, EconomySubTab, 20, "BuyPriceMultiplier", "BuyPriceMultiplier", SettingAuthority.Server,
            new FloatSettingPrimitive(), 1.0, SettingConstraints.Range(0.1, 20.0, 0.05),
            v => v.BuyPriceMultiplier, (v, val) => v.BuyPriceMultiplier = val, "config-buy-price-multiplier");
        Add(registry, EconomySubTab, 30, "SellPayoutMultiplier", "SellPayoutMultiplier", SettingAuthority.Server,
            new FloatSettingPrimitive(), 1.0, SettingConstraints.Range(0.1, 20.0, 0.05),
            v => v.SellPayoutMultiplier, (v, val) => v.SellPayoutMultiplier = val, "config-sell-payout-multiplier");
        Add(registry, RulesSubTab, 40, "DirectorySyncMode", "DirectorySyncMode", SettingAuthority.Server,
            new EnumSettingPrimitive<DirectorySyncMode>(), DirectorySyncMode.LastVisitedSnapshot,
            SettingConstraints.Choice(Enum.GetNames<DirectorySyncMode>()),
            v => v.DirectorySyncMode, (v, val) => v.DirectorySyncMode = val, "config-directory-sync-mode");
        Add(registry, RulesSubTab, 50, "EnableInstantTrade", "EnableInstantTrade", SettingAuthority.Server,
            new BoolSettingPrimitive(), false, SettingConstraints.None,
            v => v.EnableInstantTrade, (v, val) => v.EnableInstantTrade = val, "config-enable-instant-trade");
        Add(registry, RulesSubTab, 10, "ShowValuationInInventoryTooltip", "ShowValuationInInventoryTooltip",
            SettingAuthority.Client, new BoolSettingPrimitive(), false, SettingConstraints.None,
            v => v.ShowValuationInInventoryTooltip, (v, val) => v.ShowValuationInInventoryTooltip = val,
            "config-show-valuation-tooltip");
        Add(registry, EconomySubTab, 61, "CapitalMultiplier", "CapitalMultiplier", SettingAuthority.Server,
            new FloatSettingPrimitive(), 1.0, SettingConstraints.Range(.1, 10, .05),
            v => v.CapitalMultiplier, (v, value) => v.CapitalMultiplier = value, "config-capital");
        Add(registry, EconomySubTab, 62, "CapacityMultiplier", "CapacityMultiplier", SettingAuthority.Server,
            new FloatSettingPrimitive(), 1.0, SettingConstraints.Range(.1, 10, .05),
            v => v.CapacityMultiplier, (v, value) => v.CapacityMultiplier = value, "config-capacity");
        Add(registry, EconomySubTab, 63, "RecoveryMultiplier", "RecoveryMultiplier", SettingAuthority.Server,
            new FloatSettingPrimitive(), 1.0, SettingConstraints.Range(.1, 10, .05),
            v => v.RecoveryMultiplier, (v, value) => v.RecoveryMultiplier = value, "config-recovery");
        Add(registry, SaturationSubTab, 100, "MaxDemandRecoveryDays", "MaxDemandRecoveryDays", SettingAuthority.Server,
            new FloatSettingPrimitive(), 0.0, SettingConstraints.Range(0, 365, .5),
            v => v.MaxDemandRecoveryDays, (v, value) => v.MaxDemandRecoveryDays = value, "config-recovery-days");
        Add(registry, EconomySubTab, 72, "PreserveProsperityOnInactivity", "PreserveProsperityOnInactivity",
            SettingAuthority.Server, new BoolSettingPrimitive(), true, SettingConstraints.None,
            v => v.PreserveProsperityOnInactivity, (v, val) => v.PreserveProsperityOnInactivity = val,
            "config-preserve-prosperity");
        Add(registry, EconomySubTab, 71, "ProsperityEnabled", "ProsperityEnabled", SettingAuthority.Server,
            new BoolSettingPrimitive(), true, SettingConstraints.None,
            v => v.ProsperityEnabled, (v, value) => v.ProsperityEnabled = value, "config-progress");
        AddCodec(registry, AdvancedSubTab, 72, "Prosperity", "Prosperity", "config-levels",
            v => v.Prosperity, (v, value) => v.Prosperity = value,
            RulesCodec<ProsperityRules>(v => v.Valid));
        Add(registry, SaturationSubTab, 10, "EnableOrders", "EnableOrders", SettingAuthority.Server,
            new BoolSettingPrimitive(), true, SettingConstraints.None,
            v => v.EnableOrders, (v, value) => v.EnableOrders = value, "config-orders");
        Add(registry, SaturationSubTab, 30, "EnableRegionalEvents", "EnableRegionalEvents", SettingAuthority.Server,
            new BoolSettingPrimitive(), true, SettingConstraints.None,
            v => v.EnableRegionalEvents, (v, value) => v.EnableRegionalEvents = value, "config-events");
        Add(registry, SaturationSubTab, 50, "SeasonStrength", "SeasonStrength", SettingAuthority.Server,
            new FloatSettingPrimitive(), 1.0, SettingConstraints.Range(0, 2, .05),
            v => v.SeasonStrength, (v, value) => v.SeasonStrength = value, "config-season");
        Add(registry, AdvancedSubTab, 76, "AllowInferredValues", "AllowInferredValues", SettingAuthority.Server,
            new BoolSettingPrimitive(), true, SettingConstraints.None,
            v => v.AllowInferredValues, (v, value) => v.AllowInferredValues = value, "config-inferred");
        AddCodec(registry, AdvancedSubTab, 73, "Requests", "Requests", "config-requests",
            v => v.Requests, (v, value) => v.Requests = value, RulesCodec<RequestRules>(v => v.Valid));

        Add(registry, SaturationSubTab, 110, "SaturationScope", "SaturationScope", SettingAuthority.Server,
            new EnumSettingPrimitive<SaturationScope>(), SaturationScope.NearbyPartial,
            SettingConstraints.Choice(Enum.GetNames<SaturationScope>()),
            v => v.SaturationScope, (v, val) => v.SaturationScope = val, "config-saturation-scope");
        Add(registry, SaturationSubTab, 120, "SaturationSpilloverRadius", "SaturationSpilloverRadius", SettingAuthority.Server,
            new FloatSettingPrimitive(), 1500.0, SettingConstraints.Range(0, 10000, 100),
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
            new IntSettingPrimitive(), 0, SettingConstraints.Range(0, 20, 1),
            v => v.SaturationMaxUnits, (v, val) => v.SaturationMaxUnits = val, "config-saturation-max-units");
        Add(registry, SaturationSubTab, 175, "SaturationCapWindowDays", "SaturationCapWindowDays", SettingAuthority.Server,
            new FloatSettingPrimitive(), 3.0, SettingConstraints.Range(1, 30, 0.5),
            v => v.SaturationCapWindowDays, (v, val) => v.SaturationCapWindowDays = val, "config-saturation-cap-window-days");

        AddCodec(registry, AdvancedSubTab, 180, "SaturationGroups", "SaturationGroups", "config-saturation-groups",
            v => v.SaturationGroups, (v, val) => v.SaturationGroups = val,
            MapCodec<List<string>>(SaturationGroupRegistry.NormalizeGroups, groups =>
            {
                var seen = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
                return groups.All(p => p.Value is { Count: > 0 and <= 256 }
                    && p.Value.All(s => ProductDefinition.Code(s) && seen.Add(s)));
            }));
        AddCodec(registry, AdvancedSubTab, 190, "SaturationCaps", "SaturationCaps", "config-saturation-caps",
            v => v.SaturationCaps, (v, val) => v.SaturationCaps = val,
            MapCodec<SaturationCapOverride>(SaturationCapRegistry.NormalizeCaps, caps =>
                caps.Values.All(c => c?.Valid == true)));

        Add(registry, SaturationSubTab, 20, "DailyDemandMinPct", "DailyDemandMinPct", SettingAuthority.Server,
            new FloatSettingPrimitive(), 20.0, SettingConstraints.Range(0, 60, 5),
            v => v.DailyDemandMinPct, (v, val) => v.DailyDemandMinPct = val, "config-daily-demand-min-pct");
        Add(registry, SaturationSubTab, 40, "DailyDemandMaxPct", "DailyDemandMaxPct", SettingAuthority.Server,
            new FloatSettingPrimitive(), 50.0, SettingConstraints.Range(0, 60, 5),
            v => v.DailyDemandMaxPct, (v, val) => v.DailyDemandMaxPct = val, "config-daily-demand-max-pct");
        Add(registry, EconomySubTab, 65, "MinDurabilityRatio", "MinDurabilityRatio", SettingAuthority.Server,
            new FloatSettingPrimitive(), 0.50, SettingConstraints.Range(0, 1, 0.05),
            v => v.MinDurabilityRatio, (v, val) => v.MinDurabilityRatio = val, "config-min-durability-ratio");
        Add(registry, EconomySubTab, 64, "AntiArbitrageCapFactor", "AntiArbitrageCapFactor", SettingAuthority.Server,
            new FloatSettingPrimitive(), 0.75, SettingConstraints.Range(0.3, 1, 0.05),
            v => v.AntiArbitrageCapFactor, (v, val) => v.AntiArbitrageCapFactor = val, "config-anti-arbitrage-cap-factor");
        Add(registry, RulesSubTab, 250, "MaxPhysicalTradeDistance", "MaxPhysicalTradeDistance", SettingAuthority.Server,
            new FloatSettingPrimitive(), 6.0, SettingConstraints.Range(2, 20, 1),
            v => v.MaxPhysicalTradeDistance, (v, val) => v.MaxPhysicalTradeDistance = val, "config-max-physical-trade-distance");
        Add(registry, RulesSubTab, 255, "TransportRate", "TransportRate", SettingAuthority.Server,
            new FloatSettingPrimitive(), .01, SettingConstraints.Range(.001, 10, .001),
            v => v.TransportRate, (v, val) => v.TransportRate = val, "config-transport-rate");
        AddCodec(registry, AdvancedSubTab, 80, "ItemValueOverrides", "ItemValueOverrides", "config-item-value-overrides",
            v => v.ItemValueOverrides, (v, val) => v.ItemValueOverrides = val,
            MapCodec<double>(ComerciantesConfig.NormalizeOverrides, prices => prices.Values.All(v => v is >= 0 and <= 1e6)));

        Add(registry, AdvancedSubTab, 910, "EnableDebugLogging", "EnableDebugLogging", SettingAuthority.Server,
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
            Applies = SettingApplication.Save,
            Requires = id == "PreserveProsperityOnInactivity" ? "ProsperityEnabled" : null,
            Advanced = subTab == AdvancedSubTab,
            Unit = id.EndsWith("Multiplier", StringComparison.Ordinal) ? "x" : null,
            Example = id is "BuyPriceMultiplier" or "SellPayoutMultiplier"
                ? value => PriceCalculator.BasePriceExample(value).ToString("0.##") : null,
            // Global-only curve parameters remain readable for existing server configurations.
            IsVisible = id is not ("SaturationS50" or "SaturationCurvePower" or "SaturationMinFloor" or "SaturationRecoveryPerDay"),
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
            Editor = TraderEditors.For(id),
            Advanced = true,
            Applies = SettingApplication.Save,
            Requires = id == "Prosperity" ? "ProsperityEnabled" : null,
            Default = Activator.CreateInstance<T>()!,
            Constraints = SettingConstraints.None,
            Get = get,
            Set = set
        });
    }

    private static JToken? ObjectToken(SettingRawValue raw) => raw.Token?.Type == JTokenType.String
        ? JObject.Parse(raw.Token.Value<string>() ?? "", new JsonLoadSettings
            { DuplicatePropertyNameHandling = DuplicatePropertyNameHandling.Error }) : raw.Token;

    private static ISettingPrimitive<T> RulesCodec<T>(Func<T, bool> valid) where T : class, new() =>
        SettingPrimitives.Codec<T>(raw =>
        {
            try
            {
                if (ObjectToken(raw) is JObject token && token.ToObject<T>() is { } value && valid(value))
                    return (true, value);
            }
            catch (Exception ex) when (ex is JsonException or FormatException or OverflowException or ArgumentException) { }
            return (false, new());
        }, value => SettingRawValue.From(JToken.FromObject(value)), value => value);

    private static ISettingPrimitive<Dictionary<string, T>> MapCodec<T>(
        Func<Dictionary<string, T>, Dictionary<string, T>> normalize, Func<Dictionary<string, T>, bool> valid)
    {
        return SettingPrimitives.Codec<Dictionary<string, T>>(
            raw =>
            {
                if (raw.Token == null) return (true, new(StringComparer.OrdinalIgnoreCase));
                try
                {
                    var token = ObjectToken(raw);
                    if (token is JObject { Count: <= 4096 } && token.ToObject<Dictionary<string, T>>() is { } map
                        && map.Keys.All(ProductDefinition.Key) && valid(map) && normalize(map).Count == map.Count)
                        return (true, map);
                }
                catch (Exception ex) when (ex is JsonException or FormatException or OverflowException or ArgumentException) { }
                return (false, new());
            },
            value => SettingRawValue.From(JToken.FromObject(value)),
            normalize);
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
