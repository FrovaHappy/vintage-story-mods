namespace Comerciantes;

public sealed record RequestRules
{
    public int OrderDays { get; init; }
    public double OrderTargetShare { get; init; } = .5;
    public double OrderBudgetShare { get; init; } = .5;
    public int EventDays { get; init; } = 7;
    public double EventUnits { get; init; } = 160;
    public double EventFunds { get; init; } = 24;

    [Newtonsoft.Json.JsonIgnore]
    public bool Valid => OrderDays is >= 0 and <= 365 && OrderTargetShare is > 0 and <= 1
        && OrderBudgetShare is > 0 and <= 1 && EventDays is > 0 and <= 365
        && EventUnits is > 0 and <= 1e6 && EventFunds is >= 1 and <= 1e6;
}

public sealed record MarketRequest
{
    public double Units { get; set; }
    public double Funds { get; set; }
    public double Expires { get; init; }
    public double Resets { get; init; }
    public string Category { get; init; } = "";
    public bool SizedAtIssue { get; set; }
    public bool Active => Units > 0 && Funds >= 1;
    public void Fill(double units, double funds)
    {
        if (units < 0 || funds < 0 || units > Units + 1e-7 || funds > Funds + 1e-7)
            throw new InvalidOperationException("Order changed");
        Units = Math.Max(0, Units - units);
        Funds = Math.Max(0, Funds - funds);
    }
}

public sealed partial class TraderSaturationState
{
    public Dictionary<string, MarketRequest> Orders { get; set; } = new();
}

public sealed partial class WorldSaturationRegistry
{
    private Dictionary<string, MarketRequest> _events = new();
    private static string EventKey(TraderSaturationState state)
    {
        var (d, x, z) = Zone(state.LastPos);
        return $"{d}:{x}:{z}";
    }

    public MarketRequest Request(long id, string family, double day, double end, double units, double funds, bool regional,
        int duration = 0, bool fullFamily = false)
    {
        var state = Market(id);
        day = Math.Max(state.MarketDay, day);
        if (!double.IsFinite(end) || end <= day) return new();
        var requests = regional ? _events : state.Orders;
        string key = regional ? EventKey(state) : family;
        double scale = fullFamily ? 2 : 1;
        if (!requests.TryGetValue(key, out var existing) || existing.Resets <= day)
            requests[key] = existing = new() { Units = units * scale, Funds = funds * scale, Resets = end, Category = family,
                SizedAtIssue = true,
                Expires = duration > 0 ? Math.Min(day + duration, end) : end };
        else if (!existing.SizedAtIssue)
        {
            // Upgrade only the remaining fraction of a legacy half-size order, once.
            if (fullFamily && existing.Active)
            {
                existing.Units = Math.Min(units * scale, existing.Units * scale);
                existing.Funds = Math.Min(funds * scale, existing.Funds * scale);
            }
            existing.SizedAtIssue = true;
        }
        return existing;
    }

    public MarketRequest? RegionalRequest(long id, string category, ComerciantesConfig cfg)
    {
        if (!cfg.EnableRegionalEvents) return null;
        var state = Market(id);
        var (d, x, z) = Zone(state.LastPos);
        if (_events.TryGetValue(EventKey(state), out var current) && current.Expires > state.MarketDay)
            return current.Category == category ? current : null;
        var rules = cfg.Requests;
        double period = Math.Floor(state.MarketDay / rules.EventDays);
        int phase = (int)Math.Abs((period + x + 3L * z + d) % 4);
        if (category != (phase switch { 0 => "fuel", 1 => "food", 2 => "grain", _ => "farming" })) return null;
        return Request(id, category, state.MarketDay, (period + 1) * rules.EventDays,
            rules.EventUnits, rules.EventFunds, true);
    }
}
