using Xunit;

namespace Comerciantes.Tests;

public class TradeReviewTests
{
    [Fact]
    public void CalendarRefreshOnlyCrossesDaysOrRotationOutsideReview()
    {
        var state = new TraderStateSyncPacket { CurrentTotalDays = 1.25, NextRefreshTotalDays = 1.75 };
        Assert.False(state.NeedsRefresh(1.5));
        Assert.True(state.NeedsRefresh(1.75));
        Assert.True(state.NeedsRefresh(19.25));
        state.OperationId = 4;
        Assert.False(state.NeedsRefresh(19.25));
    }

    [Fact]
    public void LegacyPacketsCannotConfirmReviewedTransactions()
    {
        Assert.NotEqual(TradeReview.Protocol, new TradeRequestPacket().Protocol);
        var state = new TraderStateSyncPacket { Protocol = TradeReview.Protocol, OperationId = 42, Revision = 7, TransportFee = 6 };
        var request = new TradeRequestPacket { Protocol = state.Protocol, OperationId = state.OperationId, Revision = state.Revision };
        Assert.Equal(42, request.OperationId);
        Assert.Equal(7, request.Revision);
        Assert.Equal(6, state.TransportFee);
    }

    private static readonly ComerciantesConfig Rules = new() { EnableInstantTrade = true, TransportRate = .1 };
    private static readonly TradeRoute Route = new(1000, true, true, true);
    private static readonly TradeProduct Grain = new(0, "game:grain", "dry", 10, 1, 10, 5, 1);

    private static TradeReview Review(TradeRoute route, int stock = 2) =>
        TradeReview.Create(17, 3, route, Rules, [Grain], [Grain with { Stock = stock }], [new(0, 1)]);

    [Fact]
    public void TwoDirectionsPayOnGrossVolumeAndOnlyCarrierReceivesFee()
    {
        var trade = Review(Route);
        Assert.True(trade.Success);
        Assert.Equal(2, trade.Fee);
        Assert.Equal(-2, trade.PlayerDelta);
        Assert.Equal(0, trade.TraderDelta);
        Assert.Equal(0, Review(Route with { Distance = 6 }).Fee);
        Assert.Equal(1, Review(Route with { Distance = 6.01 }).Fee);
    }

    [Fact]
    public void InvalidDestinationsCannotBeConfirmed()
    {
        Assert.False(Review(Route with { SameDimension = false }).Success);
        Assert.False(Review(Route with { Distance = double.NaN }).Success);
        Assert.False(Review(Route with { Known = false }).Success);
        Assert.False(Review(Route with { Valid = false }).Success);
        Assert.False(Review(Route, 0).Success);
        Assert.False(TradeReview.Create(17, 3, Route, new(), [Grain], [], []).Success);
    }

    [Fact]
    public void OnlyIssuingPlayerCanConfirmOnceAndChangesInvalidateReview()
    {
        var book = new TradeReviewBook();
        long id = book.Issue("a", Review(Route));
        Assert.False(book.Confirm("b", id, Review(Route), out _));
        Assert.True(book.Confirm("a", id, Review(Route), out _));
        Assert.False(book.Confirm("a", id, Review(Route), out _));
        foreach (var change in new[] { Review(Route, 1), Review(Route with { Distance = 900 }),
            Review(Route) with { Revision = 4 }, Review(Route) with { EntityId = 8 },
            Review(Route) with { Sales = [Grain with { Attributes = "wet" }] } })
        {
            id = book.Issue("a", Review(Route));
            Assert.False(book.Confirm("a", id, change, out _));
            Assert.False(book.Confirm("a", id, Review(Route), out _));
        }
    }

    [Fact]
    public void CalendarDriftKeepsTheReviewedFractionOnlyWhileTermsAndAmountsStillMatch()
    {
        var book = new TradeReviewBook();
        var first = Review(Route) with { Day = 10, Sales = [Grain with { Credit = 123, Spent = 5.000123 }] };
        var later = first with { Day = 10.001, Sales = [Grain with { Credit = 422, Spent = 5.000422 }] };
        Assert.True(book.Confirm("a", book.Issue("a", first), later, out var locked));
        Assert.Equal(123, locked.Sales.Single().Credit);
        foreach (var changed in new[] { later with { Day = 10.1 }, later with { Day = 9 },
            later with { Sales = [Grain with { Price = 6 }] }, later with { Sales = [Grain with { Level = 1 }] },
            later with { Sales = [Grain with { Condition = .8 }] }, later with { Sales = [Grain with { Request = 1.2 }] },
            later with { Purchases = [Grain with { Expires = 12 }] } })
            Assert.False(book.Confirm("a", book.Issue("a", first), changed, out _));
    }

    [Fact]
    public void RoundingIsOncePerShipmentAndInvalidAmountsFailClosed()
    {
        TradeProduct single = Grain with { Size = 1, Weight = 1.5 };
        var trade = TradeReview.Create(17, 3, Route, Rules, [single, single with { Slot = 1 }], [], []);
        Assert.Equal(1, trade.Fee);
        Assert.Equal(-trade.Fee, trade.PlayerDelta + trade.TraderDelta);
        Assert.False(TradeReview.Create(17, 3, Route, Rules, [Grain with { Weight = double.PositiveInfinity }], [], []).Success);
        Assert.False(TradeReview.Create(17, 3, Route, Rules, [], [Grain with { Price = 0 }], [new(0, 1)]).Success);
    }
}
