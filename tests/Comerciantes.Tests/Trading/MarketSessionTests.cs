using Vintagestory.API.Common;
using Vintagestory.API.MathTools;
using Xunit;

namespace Comerciantes.Tests;

public class MarketSessionTests
{
    private readonly WorldSaturationRegistry _world = new();
    private readonly ComerciantesConfig _cfg = new();
    private readonly BlockPos _pos = new(0);
    private readonly ItemStack _fuel = new(new TestItem("game:charcoal"), 8);
    private MarketSession Session(string uid, params ProductDefinition[] products)
    {
        _world.Catalog.Categories["fuel"] = new(160, .2, true);
        var values = new ItemValuationRegistry();
        values.ApplyExplicitConfig(TestRepoPaths.LoadItemValuesFile());
        values.Index([KeyValuePair.Create("pack", new EconomyPack { Products = products })], Assert.Fail);
        _cfg.ItemValueOverrides["game:charcoal"] = .7;
        values.ApplyConfigOverrides(_cfg.ItemValueOverrides);
        _world.Cash(1, _pos, 2, "unknown", 30, _cfg);
        return new MarketSession(_world, values, new(), new(), new(), new(), _cfg, uid, _pos, "",
            new() { EntityId = 1, TraderMoney = 30, Archetype = "unknown", CurrentTotalDays = 2, NextRefreshTotalDays = 7 });
    }

    [Fact]
    public void PhysicalPriceSetsHalfPerUnitWithoutDiscountingAnotherTool()
    {
        _world.Catalog.Categories["weapons_mining"] = new(32, .15, true);
        var session = Session("a");
        var bronze = new ItemStack(new TestItem("game:pickaxe-tinbronze"), 2);
        session.Offer(new() { SellingSlotIndex = 2, StackSize = 2, Stock = 1, RawUnitPrice = 5 }, bronze, 1);
        session.Sell(0, bronze, 1, true);
        session.Sell(1, new ItemStack(new TestItem("game:pickaxe-iron"), 1), 1, true);
        var quotes = session.Quote([]).SellSlotQuotes;
        Assert.Equal(2.5, quotes[0].BaseValue);
        Assert.Equal(8, quotes[1].BaseValue);
        Assert.True(quotes[1].TotalPayoutGears >= 7);
    }

    [Fact]
    public void PreviewCannotSetThePriceAtAnotherTraderAndPurchasedOfferSurvivesReloadUntilRefresh()
    {
        _cfg.EnableRegionalEvents = false;
        var session = Session("a");
        var single = _fuel.Clone();
        single.StackSize = 1;
        session.Offer(new() { SellingSlotIndex = 2, StackSize = 1, Stock = 1, RawUnitPrice = 1 }, single, 1);
        var neighbor = new BlockPos(20, 0, 0, 0);
        _world.Cash(2, neighbor, 2, "unknown", 30, _cfg);
        var result = session.Quote([new() { SellingSlotIndex = 2, PackCount = 1 }]);
        Assert.True(double.IsPositiveInfinity(_world.LowestAnchor(2, "game:charcoal", 2, _cfg)));
        session.Commit();
        _world.ImportStateJson(_world.ExportStateJson());
        Assert.Equal(result.SellingOffers[0].PriceGears, _world.LowestAnchor(2, "game:charcoal", 2, _cfg));
        Assert.True(double.IsPositiveInfinity(_world.LowestAnchor(2, "game:charcoal", 7, _cfg)));
    }

    [Fact]
    public void RequestSettingsApplyOnceAtIssueAndChangingPeriodCannotRefillAnEvent()
    {
        _cfg.Requests = new() { EventDays = 4, EventUnits = 12, EventFunds = 3,
            OrderDays = 2, OrderTargetShare = .2, OrderBudgetShare = .25 };
        var session = Session("a");
        session.Want(new() { ItemCode = "game:charcoal" }, _fuel, 1);
        var order = _world.Market(1).Orders["fuel"];
        Assert.Equal(4, order.Expires);
        Assert.Equal(32, order.Units);
        Assert.Equal(4, order.Funds);
        var local = _world.RegionalRequest(1, "fuel", _cfg)!;
        Assert.Equal(4, local.Expires);
        Assert.Equal(3, local.Funds);
        local.Fill(12, 3);
        _cfg.Requests = new() { EventDays = 2 };
        Assert.Null(_world.RegionalRequest(1, "food", _cfg));
        Assert.False(_world.RegionalRequest(1, "fuel", _cfg)!.Active);
    }

    [Fact]
    public void EmptyOrSuspendedOfferCannotCreateUnbackedReserve()
    {
        var session = Session("a");
        session.Offer(new() { SellingSlotIndex = 1000, StackSize = 1, Stock = 1, RawUnitPrice = 50 },
            new ItemStack(new TestItem("gone:charcoal")), 1);
        Assert.Empty(session.Quote([]).SellingOffers);
        Assert.Empty(_world.Market(1).Families);
    }

    [Fact]
    public void FilledBoundAndSpoiledProductsHaveNoInventoryOrTraderValue()
    {
        var registry = new ItemValuationRegistry();
        registry.ApplyConfigOverrides(new Dictionary<string, double> { ["game:charcoal"] = 1 });
        foreach (string key in new[] { "contents", "inventory", "ownerUID", "boundTo" })
        {
            var stack = _fuel.Clone();
            stack.Attributes.SetString(key, "some data");
            Assert.False(registry.GetInventoryValuationHint(stack).IsValuable);
            var sale = Session("a");
            sale.Sell(0, stack, 1, true);
            Assert.Equal("condition", sale.Quote([]).SellSlotQuotes.Single().Reason);
        }
        var expired = Session("b");
        expired.Sell(0, _fuel, 0, false);
        Assert.Equal(0, expired.Quote([]).SellSlotQuotes.Single().ConsumedUnits);
    }

    [Fact]
    public void AliasedFamilyKeepsOneBudgetForIndependentVariants()
    {
        var first = Session("a", new ProductDefinition("mod:coal-*", 1, "fuel", "old", 2, 20, .12));
        first.Sell(0, new ItemStack(new TestItem("mod:coal-a"), 6), 1, true);
        var quote = first.Quote([]).SellSlotQuotes.Single();
        Assert.Equal("integration", quote.Source);
        Assert.Equal("verified", quote.Confidence);
        first.Commit();
        var saved = _world.ExportStateJson();
        _world.ImportStateJson(saved);
        var absent = Session("a");
        absent.Sell(0, new ItemStack(new TestItem("mod:coal-a"), 6), 1, true);
        Assert.Equal("unknown", absent.Quote([]).SellSlotQuotes.Single().Reason);
        Assert.Equal(12, _world.Market(1).Families["old"].Deviation);
        Assert.Equal(1, Assert.Single(_world.Market(1).Shelf).Stock);
        var second = Session("b", new ProductDefinition("mod:coal-*", 1, "fuel", "new", 2, 20, .12, PreviousGroup: "old"));
        second.Sell(0, new ItemStack(new TestItem("mod:coal-b"), 6), 1, true);
        Assert.Equal("old", second.Quote([]).SellSlotQuotes.Single().SaturationKey);
        second.Commit();
        var family = Assert.Single(_world.Market(1).Families).Value;
        Assert.Equal(24, family.Deviation);
        Assert.Equal(20, family.Target);
        Assert.Equal(.12, family.Rate);
    }

    [Fact]
    public void ReviewSurvivesFractionalDayAndSettlesOnlyItsOriginalBudgetAndCredit()
    {
        var first = Session("a");
        first.Sell(0, _fuel, 1, false);
        first.Quote([]);
        first.Commit();
        var book = new TradeReviewBook();
        TradeReview Review(MarketSession s, double day)
        {
            s.Sell(0, _fuel, 1, false);
            var q = s.Quote([]).SellSlotQuotes.Single();
            return TradeReview.Create(1, 1, new(1, true, true, true), _cfg,
                [s.Line(0, false, q.ConsumedUnits, 8, q.TotalPayoutGears, q.Credit)], [], []) with { Day = day };
        }
        var reviewed = Review(Session("a"), 2);
        var id = book.Issue("a", reviewed);
        _world.Cash(1, _pos, 2.002, "unknown", 30, _cfg);
        var current = Session("a");
        var fresh = Review(current, 2.002);
        Assert.NotEqual(fresh.Sales[0].Credit, reviewed.Sales[0].Credit);
        Assert.True(book.Confirm("a", id, fresh, out var locked));
        var state = _world.Market(1);
        double before = state.Families["fuel"].Spent;
        current.Commit(locked);
        Assert.Equal(before + reviewed.Sales[0].Spent, state.Families["fuel"].Spent, 7);
        Assert.Equal(reviewed.Sales[0].Credit, state.Credits.Single().Value);
    }

    [Fact]
    public void SupplyCreatesRealShelfAndSharedScarcityButPrivateCredit()
    {
        var session = Session("a");
        session.Sell(0, _fuel, 1, true);
        var quote = session.Quote([]);
        var line = Assert.Single(quote.SellSlotQuotes);
        Assert.True(line.Credit > 0);
        session.Commit();
        var state = _world.Market(1);
        Assert.Equal(2, Assert.Single(state.Shelf).Stock);
        var reserve = Assert.Single(state.Families).Value;
        Assert.Equal(8, reserve.Deviation);
        Assert.Equal(6, reserve.Pending);
        Assert.True(reserve.Spent > line.TotalPayoutGears);
        var other = Session("b");
        other.Sell(0, _fuel, 1, true);
        var owner = Session("a");
        owner.Sell(0, _fuel, 1, true);
        Assert.NotEqual(other.Quote([]).SellSlotQuotes.Single().Credit, owner.Quote([]).SellSlotQuotes.Single().Credit);
        var resale = Session("b");
        var one = _fuel.Clone();
        one.StackSize = 1;
        resale.Offer(new() { SellingSlotIndex = 1000, StackSize = 1, Stock = 2, RawUnitPrice = 1.4 }, one, 1);
        var offer = Assert.Single(resale.Quote([new() { SellingSlotIndex = 1000, PackCount = 2 }]).SellingOffers);
        Assert.True(offer.Total > 0);
        resale.Commit();
        Assert.Empty(state.Shelf);
        Assert.Equal(6, reserve.Deviation);
        Assert.Equal(6, reserve.Pending);
    }

    [Fact]
    public void UnrelatedJobRequiresLiveOrderAndDoesNotDisplayExceptionalGoods()
    {
        _world.Catalog.Categories["artisan_raw"] = new(10, .15);
        _cfg.ItemValueOverrides["game:clay-blue"] = 1;
        var item = new ItemStack(new TestItem("game:clay-blue"), 5);
        var first = Session("a");
        first.Sell(0, item, 1, true);
        Assert.Equal("interest", first.Quote([]).SellSlotQuotes.Single().Reason);
        var ordered = Session("a");
        ordered.Want(new() { ItemCode = "game:clay-blue" }, item, 1);
        ordered.Sell(0, item, 1, true);
        Assert.True(ordered.Quote([]).SellSlotQuotes.Single().IsTradeable);
        ordered.Commit();
        Assert.Empty(_world.Market(1).Shelf);
    }
}
