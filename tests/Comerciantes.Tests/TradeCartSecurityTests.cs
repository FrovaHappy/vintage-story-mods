using Xunit;

namespace Comerciantes.Tests;

public sealed class TradeCartSecurityTests
{
    private static Dictionary<int, TradeCartOffer> Offers(params TradeCartOffer[] offers) =>
        offers.ToDictionary(offer => offer.SellingSlotIndex);

    [Fact]
    public void Build_AggregatesDuplicateLinesBySlot()
    {
        TradeCartPlan plan = TradeCartPlanner.Build(
            [new TradeCartRequestLine(0, 2), new TradeCartRequestLine(0, 3)],
            Offers(new TradeCartOffer(0, 10, 50)));

        Assert.True(plan.Success);
        TradeCartLine line = Assert.Single(plan.Lines);
        Assert.Equal(0, line.SellingSlotIndex);
        Assert.Equal(5, line.PackCount);
        Assert.Equal(250, plan.TotalCost);
    }

    [Fact]
    public void Build_RejectsWhenAggregatedAmountExceedsStock()
    {
        TradeCartPlan plan = TradeCartPlanner.Build(
            [new TradeCartRequestLine(0, 6), new TradeCartRequestLine(0, 6)],
            Offers(new TradeCartOffer(0, 10, 50)));

        Assert.False(plan.Success);
        Assert.Equal(TradeCartRejection.InsufficientStock, plan.Rejection);
        Assert.Empty(plan.Lines);
    }

    [Fact]
    public void Build_RejectsUnknownSlot()
    {
        TradeCartPlan plan = TradeCartPlanner.Build(
            [new TradeCartRequestLine(7, 1)],
            Offers(new TradeCartOffer(0, 10, 50)));

        Assert.False(plan.Success);
        Assert.Equal(TradeCartRejection.UnknownOffer, plan.Rejection);
    }

    [Fact]
    public void Build_RejectsNegativePackCount()
    {
        TradeCartPlan plan = TradeCartPlanner.Build(
            [new TradeCartRequestLine(0, -1)],
            Offers(new TradeCartOffer(0, 10, 50)));

        Assert.False(plan.Success);
        Assert.Equal(TradeCartRejection.InvalidRequest, plan.Rejection);
    }

    [Fact]
    public void Build_IgnoresZeroPackLines()
    {
        TradeCartPlan plan = TradeCartPlanner.Build(
            [new TradeCartRequestLine(0, 0)],
            Offers(new TradeCartOffer(0, 10, 50)));

        Assert.True(plan.Success);
        Assert.Empty(plan.Lines);
        Assert.Equal(0, plan.TotalCost);
    }

    [Fact]
    public void Build_RejectsTooManyLines()
    {
        TradeCartRequestLine[] request = Enumerable.Range(0, TradeCartPlanner.MaxLines + 1)
            .Select(index => new TradeCartRequestLine(index, 1))
            .ToArray();
        Dictionary<int, TradeCartOffer> offers = Enumerable.Range(0, TradeCartPlanner.MaxLines + 1)
            .ToDictionary(index => index, index => new TradeCartOffer(index, 10, 1));

        TradeCartPlan plan = TradeCartPlanner.Build(request, offers);

        Assert.False(plan.Success);
        Assert.Equal(TradeCartRejection.TooManyLines, plan.Rejection);
    }

    [Fact]
    public void Build_RejectsNegativePrice()
    {
        TradeCartPlan plan = TradeCartPlanner.Build(
            [new TradeCartRequestLine(0, 1)],
            Offers(new TradeCartOffer(0, 10, -1)));

        Assert.False(plan.Success);
        Assert.Equal(TradeCartRejection.InvalidRequest, plan.Rejection);
    }

    [Fact]
    public void Build_AccumulatesCostWithoutIntOverflow()
    {
        TradeCartPlan plan = TradeCartPlanner.Build(
            [
                new TradeCartRequestLine(0, int.MaxValue),
                new TradeCartRequestLine(1, int.MaxValue),
                new TradeCartRequestLine(2, int.MaxValue)
            ],
            Offers(
                new TradeCartOffer(0, int.MaxValue, int.MaxValue),
                new TradeCartOffer(1, int.MaxValue, int.MaxValue),
                new TradeCartOffer(2, int.MaxValue, int.MaxValue)));

        Assert.False(plan.Success);
        Assert.Equal(TradeCartRejection.AmountOverflow, plan.Rejection);
    }

    [Fact]
    public void Build_SortsLinesBySlot()
    {
        TradeCartPlan plan = TradeCartPlanner.Build(
            [new TradeCartRequestLine(2, 1), new TradeCartRequestLine(0, 1)],
            Offers(
                new TradeCartOffer(0, 10, 1),
                new TradeCartOffer(2, 10, 1)));

        Assert.True(plan.Success);
        Assert.Equal([0, 2], plan.Lines.Select(line => line.SellingSlotIndex));
    }

    [Fact]
    public void Build_RejectsNullOffers()
    {
        TradeCartPlan plan = TradeCartPlanner.Build(
            [new TradeCartRequestLine(0, 1)],
            null);

        Assert.False(plan.Success);
        Assert.Equal(TradeCartRejection.InvalidRequest, plan.Rejection);
    }
}
