namespace Comerciantes;

internal static class ConversionGroups
{
    // A packing edge is valid only when the inverse returns exactly the original quantity.
    public static Dictionary<string, ProductDefinition> Build(IEnumerable<ProcessCost> routes,
        Func<string, Appraisal> resolve)
    {
        var edges = new Dictionary<(string From, string To), double>();
        foreach (var route in routes)
        {
            if (route.Inputs.Count != 1 || route.Outputs.Count != 1 || route.Returns != null ||
                route.Wear != null || route.FuelCost != 0 || route.WorkCost != 0) continue;
            var (a, quantity) = route.Inputs.First();
            var (b, output) = route.Outputs.First();
            if (a == b) continue;
            var ratio = quantity / output;
            if (!edges.TryAdd((a, b), ratio) && edges[(a, b)] != ratio) edges[(a, b)] = 0;
        }
        var graph = edges.Where(p => Math.Abs(p.Value * edges.GetValueOrDefault((p.Key.To, p.Key.From)) - 1) < 1e-9)
            .ToLookup(p => p.Key.From);
        var seen = new HashSet<string>();
        var groups = new Dictionary<string, ProductDefinition>();
        foreach (string start in graph.Select(g => g.Key).Order(StringComparer.Ordinal))
        {
            if (!seen.Add(start)) continue;
            var pending = new Queue<string>();
            pending.Enqueue(start);
            var weights = new Dictionary<string, double> { [start] = 1 };
            bool valid = true;
            while (pending.TryDequeue(out string? code))
            {
                foreach (var edge in graph[code])
                {
                    string other = edge.Key.To;
                    double weight = weights[code] * edge.Value;
                    if (!weights.TryAdd(other, weight))
                    {
                        if (Math.Abs(weights[other] - weight) > 1e-9 * weight) valid = false;
                        continue;
                    }
                    seen.Add(other);
                    pending.Enqueue(other);
                }
            }
            if (!valid) continue;
            var known = weights.Keys.Select(code => (Code: code, Value: resolve(code)))
                .Where(p => p.Value.Value > 0)
                .OrderByDescending(p => p.Value.Definition?.EconomicGroup != null)
                .ThenBy(p => p.Value.Source == "recipe").ThenBy(p => weights[p.Code])
                .ThenBy(p => p.Code, StringComparer.Ordinal).ToArray();
            if (known.Length < 2) continue;
            var (root, anchor) = known[0];
            var policy = anchor.Definition;
            string category = policy?.Category ?? TraderAffinityMatrix.ClassifyPath(root.Split(':')[^1]);
            foreach (var (code, appraisal) in known)
            {
                double units = weights[code] / weights[root] * (policy?.EquivalentUnits ?? 1);
                if (units is not (>= .000001 and <= 1e6)) continue;
                groups[code] = new(code, appraisal.Value, category, policy?.EconomicGroup ?? category,
                    units, policy?.DemandCapacity, policy?.DailyConsumption, PreviousGroup: policy?.PreviousGroup);
            }
        }
        return groups;
    }
}
