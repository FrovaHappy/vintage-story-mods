namespace Comerciantes;

public sealed record ProductDefinition(string Pattern, double BaseValue, string? Category = null,
    string? EconomicGroup = null, double EquivalentUnits = 1, double? DemandCapacity = null,
    double? DailyConsumption = null, bool Tradeable = true, string? PreviousGroup = null)
{
    // Use property initializers for omitted JSON fields, including tradeability and unit weight.
    public ProductDefinition() : this("", 0) { }

    internal static bool Key(string? key) => key is { Length: > 0 and <= 256 }
        && !key.Any(char.IsWhiteSpace) && !key[..^1].Contains('*');

    internal static bool Code(string? key) => Key(key) && key!.IndexOf(':') > 0
        && key.IndexOf(':') == key.LastIndexOf(':') && key[^1] != ':';

    private static bool Id(string? id) => Key(id) && id!.Length <= 128 && !id.Contains('*');
    internal bool Valid => Code(Pattern) && (!Tradeable || BaseValue is > 0 and <= 1e6)
        && EquivalentUnits is >= .000001 and <= 1e6 && DemandCapacity is null or >= 0 and <= 1e6
        && DailyConsumption is null or > 0 and <= 1 && (EconomicGroup == null || Id(EconomicGroup))
        && (Category == null || Id(Category)) && (PreviousGroup == null || EconomicGroup != null && Id(PreviousGroup));
}

public sealed record Appraisal(double Value, string Source, ProductDefinition? Definition = null, string Rule = "")
{
    public string Confidence => Source switch { "recipe" => "derived", "unknown" or "excluded" => "none", _ => "verified" };
}

public sealed class EconomyPack
{
    public ProductDefinition[] Products { get; set; } = [];
    public ProcessCost[] Processes { get; set; } = [];
    public Dictionary<string, Dictionary<string, double>> Affinities { get; set; } = [];
    public Dictionary<string, List<string>> Groups { get; set; } = [];
    public Dictionary<string, SaturationCapOverride> Caps { get; set; } = [];

    public static void ApplyPolicies(IEnumerable<KeyValuePair<string, EconomyPack>> files, MarketCatalog catalog,
        TraderAffinityMatrix matrix, SaturationGroupRegistry groups, SaturationCapRegistry caps,
        Action<string, object[]> report)
    {
        var winners = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
        var patterns = new Dictionary<string, List<string>>(StringComparer.OrdinalIgnoreCase);
        var limits = new Dictionary<string, SaturationCapOverride>(StringComparer.OrdinalIgnoreCase);
        foreach (var (source, pack) in files.OrderBy(p => p.Key, StringComparer.Ordinal))
        {
            bool Accept(string id, bool valid)
            {
                if (!valid) report("market-invalid-rule", [source, id]);
                else if (!winners.TryAdd(id, source)) report("market-conflict", [id, winners[id], source]);
                else return true;
                return false;
            }
            foreach (var (job, entries) in pack?.Affinities ?? [])
            foreach (var (category, value) in entries ?? [])
                if (Accept($"affinity:{job}/{category}", catalog.Traders.ContainsKey(job) &&
                        catalog.Categories.ContainsKey(category) && value is >= 0 and <= 10))
                    matrix.Set(job, category, value);
            foreach (var (id, entries) in (pack?.Groups ?? []).OrderBy(p => p.Key, StringComparer.Ordinal))
            foreach (string pattern in entries ?? [])
            {
                if (!Accept($"group:{pattern}", ProductDefinition.Key(id) && !id.Contains('*') &&
                        ProductDefinition.Code(pattern))) continue;
                if (!patterns.TryGetValue(id, out var list)) patterns[id] = list = [];
                list.Add(pattern);
            }
            foreach (var (pattern, cap) in pack?.Caps ?? [])
                if (Accept($"cap:{pattern}", ProductDefinition.Key(pattern) && cap?.Valid == true) && cap != null)
                    limits[pattern] = cap;
        }
        groups.Merge(patterns);
        caps.Merge(limits);
    }
}

public sealed record ProcessCost(string Kind, Dictionary<string, double> Inputs, Dictionary<string, double> Outputs,
    Dictionary<string, double>? Returns = null, Dictionary<string, double>? Wear = null,
    double FuelCost = 0, double WorkCost = 0)
{
    private static bool Valid(Dictionary<string, double>? items) => items is { Count: > 0 and <= 256 }
        && items.All(p => ProductDefinition.Code(p.Key) && !p.Key.Contains('*') && p.Value is > 0 and <= 1e6);

    public bool Complete => (Kind is "grid" or "cook" or "smelt" or "forge" || Kind?.Contains(':') == true)
        && Valid(Inputs) && Valid(Outputs) && (Returns == null || Valid(Returns)) && (Wear == null || Valid(Wear))
        && FuelCost is >= 0 and <= 1e6 && WorkCost is >= 0 and <= 1e6;

    public static Dictionary<string, double> Calculate(IEnumerable<ProcessCost> processes, Func<string, double> anchor)
    {
        var routes = processes.Where(p => p.Complete).ToArray();
        var fixedValues = new Dictionary<string, double>();
        var costs = new Dictionary<string, double>();
        double Fixed(string code) => fixedValues.TryGetValue(code, out var value) ? value : fixedValues[code] = anchor(code);
        // Evaluate one depth at a time. Reject recursive paths, including value-reducing cycles.
        var inputs = new Dictionary<string, HashSet<string>>();
        for (int depth = 0; depth < Math.Min(routes.Length, 64); depth++)
        {
            var next = new Dictionary<string, double>(costs);
            var paths = new Dictionary<string, HashSet<string>>(inputs);
            foreach (var route in routes)
            {
                double sum = route.FuelCost + route.WorkCost;
                var used = new HashSet<string>();
                bool Add(Dictionary<string, double>? parts, int sign)
                {
                    if (parts == null) return true;
                    foreach (var (code, quantity) in parts)
                    {
                        double price = Fixed(code);
                        if (price == 0) price = costs.GetValueOrDefault(code);
                        if (!(price is > 0 and <= 1e6)) return false;
                        used.Add(code);
                        if (inputs.TryGetValue(code, out var origin)) used.UnionWith(origin);
                        sum += sign * price * quantity;
                    }
                    return true;
                }
                if (!Add(route.Inputs, 1) || !Add(route.Wear, 1) || !Add(route.Returns, -1)) continue;
                double remaining = 0;
                foreach (var (code, quantity) in route.Outputs)
                    if (Fixed(code) > 0) sum -= Fixed(code) * quantity;
                    else remaining += quantity;
                double unit = sum / remaining;
                if (!(unit is > 0 and <= 1e6)) continue;
                foreach (string code in route.Outputs.Keys)
                {
                    if (Fixed(code) != 0 || used.Contains(code) || next.GetValueOrDefault(code, double.PositiveInfinity) <= unit) continue;
                    next[code] = unit;
                    paths[code] = used;
                }
            }
            if (next.Count == costs.Count && next.All(p => costs[p.Key] == p.Value)) break;
            costs = next;
            inputs = paths;
        }
        return costs;
    }
}
