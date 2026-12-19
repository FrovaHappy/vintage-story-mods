namespace Comerciantes;

public static class Availability
{
    // Estimate one payable lot, independently of the other lines in a mixed trade.
    // Hold current market factors fixed and never promise an extension of a request.
    public static double Estimate(MarketItem item, int count, IReadOnlyList<MarketOffer> offers,
        double balance, int target, double cashPerDay, double consumption, ComerciantesConfig cfg,
        double expires = double.PositiveInfinity, CapWindow window = default, double reference = 0, double reserved = 0)
    {
        if (!item.Valid || item.Affinity <= 0 || count <= 0 || consumption <= 0 || cashPerDay <= 0) return -1;
        var view = item.View;
        reference = reference > 0 ? reference : item.Value / item.Units;
        bool CanSell(double days)
        {
            double amount = days * consumption;
            double deviation = Math.CopySign(Math.Max(0, Math.Abs(view.Deviation) - amount), view.Deviation);
            double spent = view.Deviation > 0 ? view.Spent * deviation / view.Deviation
                : Math.Max(0, view.Spent - amount * reference);
            var (sold, volume) = window.At(item, days);
            var projected = item with
            {
                View = view with { Deviation = deviation, Spent = spent },
                Sold = sold, Volume = volume
            };
            int funds = (int)Math.Floor(Math.Max(balance, Math.Min(target, balance + days * cashPerDay)) + 1e-10);
            var held = TraderCash.Remaining(reserved, days * cashPerDay - Math.Max(0, target - balance));
            return PriceCalculator.Plan([new(0, projected, count)], offers, funds, cfg, held).Payout > 0;
        }
        if (CanSell(0)) return 0;
        double last = Math.Max(window.Horizon(item), Math.Max((Math.Max(0, target - balance) + reserved / PriceCalculator.Scale) / cashPerDay,
            Math.Max(Math.Abs(view.Deviation), view.Spent / reference) / consumption));
        last = Math.Min(last, expires - 1e-8);
        if (!double.IsFinite(last) || last <= 0) return -1;
        // Price and liquidity can rise together. Bracket before refining the first threshold.
        double low = 0;
        for (int step = 1; step <= 16; step++)
        {
            double high = last * step / 16;
            if (!CanSell(high)) { low = high; continue; }
            for (int i = 0; i < 36; i++)
            {
                double mid = (low + high) / 2;
                if (CanSell(mid)) high = mid;
                else low = mid;
            }
            return high;
        }
        return -1;
    }
}
