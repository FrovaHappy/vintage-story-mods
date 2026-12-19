namespace Comerciantes;

public static class MarketCurve
{
    private static readonly double[] Knots = [0, .25, .5, 1, 1.5, 2, 3, 4];
    private static readonly double[] Values = [1.6, 1.35, 1.2, 1, .7, .4, .15, 0];

    public static double Need(double ratio)
    {
        if (ratio <= 0) return Values[0];
        for (int i = 1; i < Knots.Length; i++)
            if (ratio <= Knots[i])
                return Values[i - 1] + (Values[i] - Values[i - 1])
                    * (ratio - Knots[i - 1]) / (Knots[i] - Knots[i - 1]);
        return 0;
    }

    // Integrate piecewise linear demand, splitting segments at both price bounds.
    public static double Mean(double start, double amount, double target, bool retail,
        double multiplier = 1, double ceiling = double.PositiveInfinity)
    {
        if (!(target > 0 && amount > 0)) return 0;
        double a = start / target, b = (start + amount) / target;
        double lower = retail ? .6 : 0, upper = retail ? 1.6 : ceiling;
        double integral = 0;
        void Add(double next)
        {
            double high = Need(a) * multiplier, low = Need(next) * multiplier;
            double avg = (high + low) / 2;
            if (high <= lower) avg = lower;
            else if (low >= upper) avg = upper;
            else
            {
                if (high > upper) avg -= (high - upper) * (high - upper) / (2 * (high - low));
                if (low < lower) avg += (lower - low) * (lower - low) / (2 * (high - low));
            }
            integral += avg * (next - a);
            a = next;
        }
        foreach (double knot in Knots)
            if (a < knot && knot < b) Add(knot);
        Add(b);
        return integral * target / amount;
    }

    // Integrate the lesser of the bid, the local offer and the prospective shelf price.
    // Below the retail floor the bid can still fall all the way to zero.
    public static double Acquisition(double start, double amount, double target, double bid,
        double limit, double shelf, double retailFactor)
    {
        double upper = Math.Min(limit, 1.6 * shelf);
        double lower = Math.Min(upper, .6 * shelf);
        double slope = shelf * retailFactor;
        if (slope >= bid || upper == lower) return Mean(start, amount, target, false, bid, upper);
        return Mean(start, amount, target, false, bid, lower)
            + Mean(start, amount, target, false, slope, upper)
            - Mean(start, amount, target, false, slope, lower);
    }
}

public sealed class FamilyReserve(double target, double rate, double reference)
{
    public double Target { get; set; } = target;
    public double Rate { get; set; } = rate;
    public double Reference { get; set; } = reference;
    public double Deviation { get; set; }
    public double Spent { get; set; }
    public double DeadlineRate { get; set; }
    public bool AutomaticFamilyOverride { get; set; }
    public double Pending { get; set; }
    public double Outstanding { get; set; }

    public void Move(double amount, double cost, double capacity, double deadline)
    {
        double prior = Math.Max(0, Deviation);
        Deviation = Math.Max(-Target * capacity, Deviation + amount);
        if (amount < 0 && prior > 0) Spent *= Math.Max(0, Deviation) / prior;
        Spent += cost;
        SetDeadline(deadline);
    }

    public void SetDeadline(double deadline)
    {
        DeadlineRate = deadline > 0 ? Math.Abs(Deviation) / deadline : 0;
    }

    public double Daily(double capacity, ComerciantesConfig cfg)
    {
        // At 4T the surplus is 3T. Clear it in at most 12 normal days, including
        // reserves saved before automatic recovery. Explicit deadlines keep their own pace.
        double rate = DeadlineRate > 0 ? Rate : Math.Max(.25, Rate);
        return Math.Max(DeadlineRate, Target * capacity * rate * cfg.RecoveryMultiplier);
    }

    public double Recover(double days, double capacity, ComerciantesConfig cfg)
    {
        if (days <= 0) return 0;
        double amount = days * Daily(capacity, cfg);
        double consumed = Math.Min(Math.Max(0, Deviation), amount);
        if (Deviation > 0) Spent *= 1 - consumed / Deviation;
        else if (Spent > 0) Spent = Math.Max(0, Spent - amount * Reference);
        Deviation = Math.CopySign(Math.Max(0, Math.Abs(Deviation) - amount), Deviation);
        if (Deviation == 0) DeadlineRate = 0;
        return consumed;
    }
}
