namespace Comerciantes;

public sealed class TraderCash
{
    public int Balance { get; set; }
    public int BaseCapital { get; set; }
    public double LastDay { get; set; }
    public double Fraction { get; set; }
    public long Issued { get; set; }
    // Unpaid portions of bids in millionths. Personal credits survive replenishment.
    public double Reserved { get; set; }

    internal static long Remaining(double reserved, double surplus) =>
        (long)Math.Round(Math.Max(0, reserved - Math.Max(0, surplus) * PriceCalculator.Scale));

    public void Transfer(int delta)
    {
        int next = checked(Balance + delta);
        if (next < 0) throw new InvalidOperationException("Insufficient trader funds");
        Balance = next;
    }

    public int Target(TraderProsperity progress, ComerciantesConfig config) =>
        (int)Math.Ceiling(BaseCapital * progress.CapitalMultiplier * config.CapitalMultiplier);

    internal void Recover(double day, TraderProsperity progress, ComerciantesConfig config)
    {
        if (!double.IsFinite(day) || day <= LastDay) return;
        int target = Target(progress, config);
        double credit = (day - LastDay) * target * config.RecoveryMultiplier / progress.Rules.CycleDays;
        LastDay = day;
        double deficit = Math.Max(0, target - Balance);
        Reserved = Math.Max(0, Reserved - Math.Max(0, Fraction + credit - deficit) * PriceCalculator.Scale);
        double available = Math.Min(deficit, Fraction + credit);
        int whole = (int)Math.Floor(available + 1e-10);
        Fraction = Math.Max(0, available - whole);
        Transfer(whole);
        Issued += whole;
    }
}
