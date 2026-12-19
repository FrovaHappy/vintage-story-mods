using Newtonsoft.Json;

namespace Comerciantes;

public sealed record ProsperityRules
{
    public int CycleDays { get; init; } = 7;
    public int[] Levels { get; init; } = [6, 18, 36];
    public double[] Capital { get; init; } = [1.25, 1.5, 2];
    public double[] Capacity { get; init; } = [1.15, 1.3, 1.5];
    public double Contribution { get; init; } = .1;
    public int RequiredFamilies { get; init; } = 2;
    public int MaxPerCycle { get; init; } = 3;

    [JsonIgnore]
    public bool Valid => CycleDays is >= 1 and <= 365 && Levels is { Length: 3 }
        && Levels[0] > 0 && Levels[0] < Levels[1] && Levels[1] < Levels[2] && Levels[2] <= 1000
        && Ordered(Capital) && Ordered(Capacity) && Contribution is > 0 and <= 1
        && RequiredFamilies >= 2 && RequiredFamilies <= MaxPerCycle && MaxPerCycle <= 9;

    private static bool Ordered(double[] values) => values is { Length: 3 } && values[0] >= 1
        && values[1] >= values[0] && values[2] >= values[1] && values[2] <= 10;
}

public sealed class TraderProsperity
{
    public ProsperityRules Rules { get; set; } = new();
    public bool Enabled { get; set; } = true;
    public double? CycleStart { get; set; }
    public bool PreserveIdle { get; set; } = true;
    public int Points { get; set; }
    public double Threshold { get; set; }
    public Dictionary<string, double> NetVolume { get; set; } = new(StringComparer.OrdinalIgnoreCase);

    [JsonIgnore]
    public double Closes => CycleStart.GetValueOrDefault() + Rules.CycleDays;
    [JsonIgnore] public int Level => Enabled ? Rules.Levels.Count(t => Points >= t) : 0;
    [JsonIgnore] public double CapacityMultiplier => Level == 0 ? 1 : Rules.Capacity[Level - 1];
    [JsonIgnore] public double CapitalMultiplier => Level == 0 ? 1 : Rules.Capital[Level - 1];
    [JsonIgnore] public int Qualified => NetVolume.Values.Count(f => double.IsFinite(f) && Math.Abs(f) >= Threshold);

    public void Record(double day, string family, double signedGev, double baseCapital, ComerciantesConfig config)
    {
        if (!double.IsFinite(day) || !double.IsFinite(signedGev) || string.IsNullOrWhiteSpace(family)) return;
        Advance(day, config);
        if (!Enabled) return;
        if (NetVolume.Count == 0)
            Threshold = (double.IsFinite(baseCapital) && baseCapital > 0 ? baseCapital : 30) * Rules.Contribution;
        // A zero net balance still means the trader was active.
        NetVolume.TryGetValue(family, out double previous);
        NetVolume[family] = previous + signedGev;
    }

    public void Advance(double day, ComerciantesConfig config)
    {
        if (!double.IsFinite(day)) return;
        if (CycleStart is not double start || Enabled != config.ProsperityEnabled)
        {
            NetVolume.Clear();
            Enabled = config.ProsperityEnabled;
            Rules = config.Prosperity;
            CycleStart = day;
            PreserveIdle = config.PreserveProsperityOnInactivity;
            return;
        }

        if (!Enabled || day < Closes) return;
        double next = Closes;

        if (NetVolume.Count == 0)
        {
            if (!PreserveIdle) Points = Math.Max(0, Points - 1);
        }
        else
        {
            int qualified = Math.Min(Rules.MaxPerCycle, Qualified);
            if (qualified >= Rules.RequiredFamilies) Points = Math.Min(Rules.Levels[2], Points + qualified);
            NetVolume.Clear();
        }

        // All remaining complete cycles were empty. Avoid iterating over skipped years.
        PreserveIdle = config.PreserveProsperityOnInactivity;
        Rules = config.Prosperity;
        double idle = Math.Floor((day - next) / Rules.CycleDays);
        if (!PreserveIdle) Points -= (int)Math.Min(Points, idle);
        CycleStart = next + idle * Rules.CycleDays;
    }
}
