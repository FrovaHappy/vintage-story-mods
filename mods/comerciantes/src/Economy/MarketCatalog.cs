namespace Comerciantes;

public sealed record TraderPolicy(int Capital = 30, double Budget = 16, double Capacity = 1);
public sealed record CategoryPolicy(double Target, double Rate, bool General = false,
    double Spring = 0, double Fall = 0, double Winter = 0);
public sealed record FamilyPolicy(double Target, double Rate, double Budget, double Affinity);

public sealed class MarketCatalog
{
    public Dictionary<string, TraderPolicy> Traders { get; set; } = new();
    public Dictionary<string, CategoryPolicy> Categories { get; set; } = new();

    public TraderPolicy Trader(string job) => Traders.GetValueOrDefault(job) is
        { Capital: > 0 and <= 100000, Budget: > 0 and <= 100000, Capacity: > 0 and <= 100 } policy
            ? policy : new();

    private CategoryPolicy? Category(string category) => Categories.GetValueOrDefault(category) is
        { Target: >= 0 and <= 1e6, Rate: > 0 and <= 1, Spring: >= -1 and <= 1, Fall: >= -1 and <= 1,
            Winter: >= -1 and <= 1 } policy ? policy : null;

    public FamilyPolicy Resolve(TraderAffinityMatrix matrix, string job, string category)
    {
        var trader = Trader(job);
        var policy = Category(category) ?? new CategoryPolicy(64, .15);
        string related = category switch
        {
            "grain" => "food", "fuel" => "artisan_raw", "jewelry" => "luxuries_relics", _ => category
        };
        double affinity = matrix.Affinity(job, category, related);
        if (!Traders.ContainsKey(job)) affinity = policy.General ? 1 : 0;
        if (affinity < 1 && !policy.General) affinity = 0;
        double scale = trader.Capacity * Math.Max(1, affinity);
        return new(policy.Target * scale, policy.Rate, trader.Budget * Math.Max(1, affinity), affinity);
    }

    public double Season(string category, string season, double strength)
    {
        if (Category(category) is not { } policy) return 1;
        double change = season switch
        {
            "Spring" => policy.Spring, "Fall" or "Autumn" => policy.Fall,
            "Winter" => policy.Winter, _ => 0
        };
        return Math.Clamp(1 + change * strength, .6, 1.6);
    }
}
