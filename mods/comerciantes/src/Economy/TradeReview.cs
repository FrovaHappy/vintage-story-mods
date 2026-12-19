namespace Comerciantes;

public readonly record struct TradeRoute(double Distance, bool SameDimension, bool Known, bool Valid)
{
    public bool Allows(ComerciantesConfig rules) =>
        Valid && SameDimension && double.IsFinite(Distance) && Distance >= 0
        && rules.IsWithinTradeDistance(Distance) && (Distance <= rules.MaxPhysicalTradeDistance || Known);
}

public sealed record TradeProduct(int Slot, string Code, string Attributes, int Size, int Packs,
    int Stock, int Price, double Weight, int? Total = null, int Credit = 0, int Level = 0, double Expires = 0,
    double Spent = 0, double Condition = 1, double Request = 1, double Season = 1, double Anchor = 0,
    double OrderEnd = 0, double EventEnd = 0, double OfferEnd = 0)
{
    public static double CargoWeight(string category) => category switch
    {
        "base_metals" or "furniture_glass" => 2,
        "building_materials" or "weapons_mining" => 1.5,
        "pelts_textiles" or "luxuries_relics" => .5,
        _ => 1
    };

    public bool Valid => Slot >= 0 && Size > 0 && Packs > 0 && Packs <= Stock && Price >= 0
        && (long)Size * Packs <= 1_000_000 && !string.IsNullOrWhiteSpace(Code)
        && double.IsFinite(Weight) && Weight > 0 && Credit is >= 0 and < PriceCalculator.Scale
        && Condition is > 0 and <= 1 && double.IsFinite(Spent) && Spent >= 0;
}

public sealed record TradeReview(long EntityId, long Revision, TradeRoute Route,
    TradeProduct[] Sales, TradeProduct[] Purchases, int Fee, int TraderDelta, string Error, double Day = 0)
{
    public const int Protocol = 2;
    public bool Success => Error.Length == 0;
    public int PlayerDelta => -TraderDelta - Fee;

    public static TradeReview Create(long id, long revision, TradeRoute route, ComerciantesConfig rules,
        TradeProduct[] sales, TradeProduct[] offers, IReadOnlyList<TradeCartRequestLine> request)
    {
        TradeReview Fail(string key) => new(id, revision, route, [], [], 0, 0, key);
        if (!route.Allows(rules)) return Fail("msg-too-far");
        if (sales.Length > 5 || sales.Any(s => !s.Valid) || offers.Length > 256)
            return Fail("msg-invalid-offer");
        var bySlot = new Dictionary<int, TradeProduct>();
        foreach (var offer in offers)
            if (!bySlot.TryAdd(offer.Slot, offer)) return Fail("msg-invalid-offer");
        var cart = TradeCartPlanner.Build(request, bySlot.ToDictionary(p => p.Key,
            p => new TradeCartOffer(p.Key, p.Value.Stock, p.Value.Price)));
        if (!cart.Success) return Fail(cart.Rejection == TradeCartRejection.InsufficientStock
            ? "msg-insufficient-stock" : "msg-invalid-offer");

        var purchases = cart.Lines.Select(line => bySlot[line.SellingSlotIndex] with { Packs = line.PackCount }).ToArray();
        if (purchases.Any(p => !p.Valid || p.Price == 0 || p.Total <= 0)) return Fail("msg-invalid-offer");
        long cost = purchases.Sum(p => p.Total ?? (long)p.Price * p.Packs);
        long payout = sales.Sum(s => (long)s.Price);
        if (payout == 0 && (sales.Length > 0 || purchases.Length == 0)) return Fail("msg-empty-trade");
        double cargo = purchases.Concat(sales).Sum(p => p.Weight * p.Size * p.Packs);
        double fee = route.Distance <= rules.MaxPhysicalTradeDistance ? 0
            : Math.Max(1, Math.Ceiling(cargo * (route.Distance / 1000) * rules.TransportRate));
        if (!double.IsFinite(fee) || fee > int.MaxValue || cost > int.MaxValue - fee || payout > int.MaxValue)
            return Fail("msg-invalid-offer");
        return new(id, revision, route, sales, purchases, (int)fee, (int)(cost - payout), "");
    }
}

public sealed class TradeReviewBook
{
    private readonly Dictionary<string, (long Id, TradeReview Value)> _pending = new();
    private long _nextId;

    public long Issue(string uid, TradeReview review)
    {
        if (!review.Success) throw new ArgumentException("Invalid review");
        _pending[uid] = (++_nextId, review);
        return _nextId;
    }

    public void Cancel(string uid) => _pending.Remove(uid);

    public bool Confirm(string uid, long id, TradeReview current, out TradeReview locked)
    {
        locked = current;
        if (!_pending.Remove(uid, out var ticket) || ticket.Id != id || !current.Success) return false;
        TradeReview previous = ticket.Value;
        double elapsed = current.Day - previous.Day;
        if (!(elapsed is >= 0 and <= .01)) return false;
        // Keep the exact reviewed fractions during ordinary calendar recovery. Revalidate
        // integer prices, quantities, condition, stock, route and all contract boundaries.
        bool Same(TradeProduct[] before, TradeProduct[] after)
        {
            if (before.Length != after.Length) return false;
            for (int i = 0; i < before.Length; i++)
            {
                var line = after[i];
                if (elapsed > 0) line = line with { Credit = before[i].Credit, Spent = before[i].Spent };
                if (before[i] != line) return false;
            }
            return true;
        }
        if (!(previous.EntityId == current.EntityId && previous.Revision == current.Revision
            && previous.Route == current.Route && previous.Fee == current.Fee
            && previous.TraderDelta == current.TraderDelta
            && Same(previous.Sales, current.Sales) && Same(previous.Purchases, current.Purchases))) return false;
        locked = previous;
        return true;
    }
}
