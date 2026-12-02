namespace Comerciantes;

public readonly record struct TradeCartRequestLine(int SellingSlotIndex, int PackCount);

public readonly record struct TradeCartOffer(int SellingSlotIndex, int Stock, int UnitPrice);

public readonly record struct TradeCartLine(int SellingSlotIndex, int PackCount, int UnitPrice);

public enum TradeCartRejection
{
    None,
    InvalidRequest,
    TooManyLines,
    UnknownOffer,
    InsufficientStock,
    AmountOverflow
}

public sealed record TradeCartPlan(
    bool Success,
    TradeCartRejection Rejection,
    IReadOnlyList<TradeCartLine> Lines,
    long TotalCost);

public static class TradeCartPlanner
{
    public const int MaxLines = 32;

    public static TradeCartPlan Build(
        IReadOnlyList<TradeCartRequestLine>? request,
        IReadOnlyDictionary<int, TradeCartOffer>? offers,
        int maxLines = MaxLines)
    {
        if (offers == null) return Fail(TradeCartRejection.InvalidRequest);
        if (request == null || request.Count == 0)
        {
            return new TradeCartPlan(true, TradeCartRejection.None, Array.Empty<TradeCartLine>(), 0);
        }

        if (maxLines <= 0 || request.Count > maxLines)
        {
            return Fail(TradeCartRejection.TooManyLines);
        }

        var packsBySlot = new Dictionary<int, int>();
        foreach (TradeCartRequestLine line in request)
        {
            if (line.PackCount < 0 || line.SellingSlotIndex < 0)
            {
                return Fail(TradeCartRejection.InvalidRequest);
            }

            if (line.PackCount == 0) continue;

            if (packsBySlot.TryGetValue(line.SellingSlotIndex, out int current))
            {
                if (current > int.MaxValue - line.PackCount)
                {
                    return Fail(TradeCartRejection.AmountOverflow);
                }

                packsBySlot[line.SellingSlotIndex] = current + line.PackCount;
            }
            else
            {
                packsBySlot[line.SellingSlotIndex] = line.PackCount;
            }
        }

        var lines = new List<TradeCartLine>(packsBySlot.Count);
        long totalCost = 0;
        foreach ((int slotIndex, int packs) in packsBySlot)
        {
            if (!offers.TryGetValue(slotIndex, out TradeCartOffer offer))
            {
                return Fail(TradeCartRejection.UnknownOffer);
            }

            if (offer.UnitPrice < 0)
            {
                return Fail(TradeCartRejection.InvalidRequest);
            }

            if (offer.Stock < packs)
            {
                return Fail(TradeCartRejection.InsufficientStock);
            }

            long lineCost = (long)offer.UnitPrice * packs;
            if (totalCost > long.MaxValue - lineCost)
            {
                return Fail(TradeCartRejection.AmountOverflow);
            }

            totalCost += lineCost;
            lines.Add(new TradeCartLine(slotIndex, packs, offer.UnitPrice));
        }

        lines.Sort(static (a, b) => a.SellingSlotIndex.CompareTo(b.SellingSlotIndex));
        return new TradeCartPlan(true, TradeCartRejection.None, lines, totalCost);
    }

    private static TradeCartPlan Fail(TradeCartRejection rejection) =>
        new(false, rejection, Array.Empty<TradeCartLine>(), 0);
}
