namespace Comerciantes;

public sealed record MarketView(double Target, double Deviation, double Budget, double Region,
    double Season, double Spent, double Anchor = double.PositiveInfinity)
{
    public double Reserve => Math.Max(0, Target + Deviation);
}

public sealed record MarketItem(string Identity, string Family, double Value, double Units,
    double Condition, double Affinity, MarketView View, int Credit = 0, int MaxUnits = 0,
    double MaxGev = 0, int Sold = 0, double Volume = 0, double Request = 1,
    double Quota = double.PositiveInfinity, double Funds = double.PositiveInfinity,
    bool Regional = false, double RegionalUnits = 0, double RegionalFunds = 0, string? Comparable = null)
{
    public string PriceKey => Comparable ?? Family;
    public bool Valid => Value is > 0 and <= 1_000_000 && Units is >= .000001 and <= 1_000_000
        && Condition is > 0 and <= 1 && View.Target is > 0 and <= 1e10
        && Credit is >= 0 and < PriceCalculator.Scale && !string.IsNullOrWhiteSpace(Identity);
}

public sealed record MarketSlot(int Index, MarketItem Item, int Count);
public sealed record MarketOffer(int Index, MarketItem Item, int Size, int Packs, double Anchor);
public sealed record PurchaseQuote(int Index, int PackPrice, int Total, int Credit, int Packs = 0);
public sealed record SaleQuote(int Index, int Quantity, int Payout, int Credit, int Minimum,
    int LotPayout, string Reason, double Spent = 0);
public sealed record MarketPlan(List<SaleQuote> Sales, List<PurchaseQuote> Purchases, int Payout, int Cost);

public static class PriceCalculator
{
    public const int Scale = 1_000_000;
    private const int MaxQuantity = 1_000_000;

    private static long Fixed(double gears) => double.IsFinite(gears) && gears is >= 0 and <= int.MaxValue
        ? (long)Math.Round(gears * Scale) : long.MaxValue;

    internal static double BasePriceExample(double multiplier) => (double)Fixed(10 * multiplier) / Scale;

    public static MarketPlan Plan(IReadOnlyList<MarketSlot> slots, IReadOnlyList<MarketOffer> offers,
        int balance, ComerciantesConfig cfg, long reserved = 0)
    {
        var sales = new List<SaleQuote>();
        var purchases = new List<PurchaseQuote>();
        var anchors = new Dictionary<string, double>();
        var withdrawals = new Dictionary<string, double>();
        var prepaid = new Dictionary<string, int>();
        int cost = 0, payout = 0;
        double eventUnits = 0, eventSpent = 0;
        foreach (var offer in offers.OrderBy(o => o.Index))
        {
            var item = offer.Item;
            if (!item.Valid || offer.Size is < 1 or > MaxQuantity || offer.Packs < 0
                || (long)offer.Size * offer.Packs > MaxQuantity || !(offer.Anchor is > 0 and <= 1e6)) continue;
            var view = item.View;
            double pack = offer.Size * item.Units;
            double reserve = view.Reserve - withdrawals.GetValueOrDefault(item.Family);
            int credit = prepaid.GetValueOrDefault(item.Identity, item.Credit);
            long Retail(int packs)
            {
                double amount = pack * packs;
                double factor = MarketCurve.Mean(reserve - amount, amount, view.Target, true, view.Region * view.Season);
                return Fixed(offer.Anchor * factor * item.Condition * cfg.BuyPriceMultiplier * offer.Size * packs);
            }
            long first = Retail(1);
            long total = offer.Packs == 0 ? 0 : Retail(offer.Packs);
            if (first == long.MaxValue || total == long.MaxValue) continue;
            int price = (int)Math.Max(1, (first - credit + Scale - 1) / Scale);
            int charge = offer.Packs == 0 ? 0 : (int)Math.Max(1, (total - credit + Scale - 1) / Scale);
            if (charge > int.MaxValue - cost) continue;
            int remainder = (int)Math.Clamp(credit + (long)charge * Scale - total, 0, Scale - 1);
            double anchor = Math.Min(price / pack, first / (Scale * pack));
            if (offer.Packs > 0)
            {
                prepaid[item.Identity] = remainder;
                withdrawals[item.Family] = withdrawals.GetValueOrDefault(item.Family) + pack * offer.Packs;
                anchor = Math.Min(anchor, charge / (pack * offer.Packs));
            }
            anchors[item.PriceKey] = Math.Min(anchor, anchors.GetValueOrDefault(item.PriceKey, double.PositiveInfinity));
            cost += charge;
            purchases.Add(new(offer.Index, price, charge, remainder, offer.Packs));
        }

        var running = new Dictionary<string, (int Count, double Units, double Gev, double Spent)>();
        foreach (var group in slots.GroupBy(s => s.Item.Identity).OrderBy(g => g.Key, StringComparer.Ordinal))
        {
            var item = group.First().Item;
            var view = item.View;
            var prior = running.GetValueOrDefault(item.Family);
            long count = group.Sum(s => (long)s.Count);
            if (!item.Valid || count is < 1 or > MaxQuantity || group.Any(s => s.Count <= 0 || s.Item != item)
                || !(item.Affinity is > 0 and <= 10))
            {
                string error = item.Value <= 0 ? "unknown" : item.Condition <= 0 ? "condition" : "interest";
                foreach (var slot in group) sales.Add(new(slot.Index, 0, 0, item.Credit, 0, 0, error));
                continue;
            }
            double start = view.Reserve + prior.Units;
            double retail = Math.Min(view.Anchor, anchors.GetValueOrDefault(item.PriceKey, double.PositiveInfinity)) * item.Units;
            double reference = item.Value * 2 * cfg.BuyPriceMultiplier * item.Condition;
            double ceiling = cfg.AntiArbitrageCapFactor * retail;
            double shelf = cfg.AntiArbitrageCapFactor * reference;
            double basis = item.Value * item.Affinity * cfg.SellPayoutMultiplier * item.Condition;
            double multiplier = view.Region * Math.Min(1.6, view.Season * item.Request);
            long Value(int quantity)
            {
                if (quantity <= 0) return 0;
                double mean = MarketCurve.Acquisition(start, quantity * item.Units, view.Target,
                    basis * multiplier, ceiling, shelf, view.Region * view.Season);
                return Fixed(quantity * mean);
            }
            long Pay(int n)
            {
                long value = Value(n);
                if (value == long.MaxValue || n <= 0) return value;
                // The lot must be viable for the market before personal rounding credit is applied.
                if (value < Scale) return 0;
                long earned = (value + item.Credit) / Scale;
                // The shelf margin is already integrated in Value. Carry its earned remainder
                // across lots, while a concrete cheaper local offer is a hard cash ceiling.
                double margin = Math.Min(n * ceiling, item.Credit / (double)Scale + n * shelf
                    * MarketCurve.Mean(start, n * item.Units, view.Target, true, view.Region * view.Season));
                return margin >= earned ? earned : (long)Math.Floor(margin + 1e-10);
            }
            string Limit(int n)
            {
                if (item.MaxUnits > 0 && (long)item.Sold + prior.Count + n > item.MaxUnits) return "units";
                if (item.MaxGev > 0 && item.Volume + prior.Gev + n * item.Value > item.MaxGev) return "volume";
                if (start + n * item.Units > view.Target * 4)
                    return prior.Units > 0 && view.Reserve + n * item.Units <= view.Target * 4 ? "cart" : "capacity";
                if (n * item.Units + prior.Units > item.Quota || Value(n) > Fixed(Math.Max(0, item.Funds - prior.Spent))) return "order";
                if (item.Regional && (eventUnits + n * item.Units > item.RegionalUnits
                    || Value(n) > Fixed(Math.Max(0, item.RegionalFunds - eventSpent)))) return "order";
                if (Value(n) > Fixed(Math.Max(0, view.Budget - view.Spent - prior.Spent))) return "budget";
                if (reserved >= ((long)balance + cost) * Scale
                    || Pay(n) > Math.Min((long)balance + cost, int.MaxValue) - payout
                    || Value(n) >= ((long)balance + cost + 1) * Scale - reserved) return "cash";
                return "";
            }
            int available = (int)count;
            int units = LastTrue(available, n => Limit(n) == "");
            int minimum = LastTrue(MaxQuantity, n => Pay(n) == 0) + 1;
            if (minimum > MaxQuantity || Pay(minimum) > int.MaxValue) minimum = 0;
            var reason = units < available ? Limit(units + 1) : "";
            if (minimum == 0 || units < minimum)
            {
                if (reason == "") reason = minimum == 0 ? "capacity" : "lot";
                units = 0;
            }
            int paid = (int)Pay(units);
            int credit = (int)Math.Clamp(Value(units) + item.Credit - (long)paid * Scale, 0, Scale - 1);
            payout += paid;
            reserved += Value(units);
            running[item.Family] = (prior.Count + units, prior.Units + units * item.Units,
                prior.Gev + units * item.Value, prior.Spent + Value(units) / (double)Scale);
            int remaining = units;
            double spent = Value(units) / (double)Scale;
            if (item.Regional)
            {
                eventUnits += units * item.Units;
                eventSpent += spent;
            }
            foreach (var slot in group.OrderBy(s => s.Index))
            {
                int take = Math.Min(remaining, slot.Count);
                sales.Add(new(slot.Index, take, paid, credit, minimum, (int)Pay(minimum), reason, spent));
                remaining -= take;
                paid = 0;
                spent = 0;
            }
        }
        return new(sales, purchases, payout, cost);
    }

    private static int LastTrue(int max, Func<int, bool> test)
    {
        int lo = 0;
        while (lo < max)
        {
            int mid = lo + (max - lo + 1) / 2;
            if (test(mid)) lo = mid;
            else max = mid - 1;
        }
        return lo;
    }
}
