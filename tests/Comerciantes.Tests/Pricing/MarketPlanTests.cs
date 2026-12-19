using Xunit;

namespace Comerciantes.Tests;

public class MarketPlanTests
{
    private static readonly ComerciantesConfig Rules = new();
    private static readonly MarketItem Item = new("game:clay", "clay", .01, 1, 1, 1,
        new MarketView(10000, 0, 100, 1, 1, 0));

    [Theory]
    [InlineData(1)]
    [InlineData(2)]
    [InlineData(3)]
    [InlineData(4)]
    [InlineData(63)]
    [InlineData(64)]
    [InlineData(65)]
    [InlineData(128)]
    public void JointLotPreservesOriginAndDoesNotConsumeUnpayableStacks(int count)
    {
        var slots = Enumerable.Range(0, 5).Select(i => new MarketSlot(i, Item, count / 5 + (i < count % 5 ? 1 : 0))).Where(s => s.Count > 0).ToArray();
        var plan = PriceCalculator.Plan(slots, [], 100, Rules);
        Assert.Equal(count == 128 ? 1 : 0, plan.Payout);
        Assert.Equal(count == 128 ? count : 0, plan.Sales.Sum(s => s.Quantity));
        Assert.Equal(plan.Sales, PriceCalculator.Plan(slots.Reverse().ToArray(), [], 100, Rules).Sales);
        Assert.All(plan.Sales, line => Assert.Equal(101, line.Minimum));
    }

    [Theory]
    [InlineData(0)]
    [InlineData(-1)]
    [InlineData(double.NaN)]
    [InlineData(double.PositiveInfinity)]
    [InlineData(double.MaxValue)]
    public void InvalidPricesCannotSettle(double value)
    {
        Assert.Equal(0, PriceCalculator.Plan([new(0, Item with { Value = value }, 128)], [], 50, Rules).Payout);
    }

    [Fact]
    public void PrivateCreditsIncreaseSettlementButDoNotCreateExtraDemandForSmallLots()
    {
        var item = Item with { Value = .6, Credit = 900000 };
        var small = PriceCalculator.Plan([new(0, item, 1)], [], 10, Rules).Sales.Single();
        Assert.Equal(0, small.Quantity);
        Assert.Equal(item.Credit, small.Credit);
        Assert.Equal(2, small.Minimum);
        Assert.Equal(2, PriceCalculator.Plan([new(0, item, 2)], [], 10, Rules).Payout);
    }

    [Fact]
    public void OtherSellersCannotSpendTheCollateralForExistingCredits()
    {
        var item = Item with { Value = 1.6 };
        var first = PriceCalculator.Plan([new(0, item, 1)], [], 2, Rules);
        var debt = first.Sales.Single().Credit;
        Assert.Equal(1, first.Payout);
        Assert.Equal(0, PriceCalculator.Plan([new(0, item, 1)], [], 1, Rules, debt).Payout);
        var cash = new TraderCash { Balance = 1, BaseCapital = 7, Reserved = debt };
        cash.Recover(6, new(), Rules);
        Assert.Equal(debt, cash.Reserved);
        cash.Recover(7, new(), Rules);
        Assert.Equal(0, cash.Reserved);
        Assert.Equal(6, cash.Issued);
    }

    [Fact]
    public void SameFamilyAndFundsReservedOnceEvenForDifferentIdentities()
    {
        var a = Item with { Value = 2, View = Item.View with { Budget = 5 } };
        var b = a with { Identity = "other" };
        var plan = PriceCalculator.Plan([new(0, a, 2), new(1, b, 2)], [], 100, Rules);
        Assert.Equal(2, plan.Sales.Sum(s => s.Quantity));
        Assert.Equal("budget", plan.Sales.Last().Reason);
        Assert.Equal(0, PriceCalculator.Plan([new(0, a, 1)], [], 0, Rules).Payout);
        var mixed = PriceCalculator.Plan([new(0, a, 1)], [new(1, b, 1, 2, 3)], 0, Rules);
        Assert.True(mixed.Payout > 0 && mixed.Cost >= 6);
    }

    [Fact]
    public void FractionAndReserveAreAdditiveAcrossSeparateSettlements()
    {
        var item = Item with { Value = .21 };
        var whole = PriceCalculator.Plan([new(0, item, 120)], [], 100, Rules);
        var first = PriceCalculator.Plan([new(0, item, 45)], [], 100, Rules);
        var rest = item with { View = item.View with { Deviation = 45 }, Credit = first.Sales.Single().Credit };
        var second = PriceCalculator.Plan([new(0, rest, 75)], [], 100, Rules);
        Assert.Equal(whole.Payout, first.Payout + second.Payout);
        Assert.Equal(whole.Sales.Single().Credit, second.Sales.Single().Credit);
    }

    [Fact]
    public void CheapestExhaustedEquivalentLimitsSaleAndDoesNotUseMixedCartScarcity()
    {
        var sale = Item with { Value = 10 };
        var cheap = new MarketOffer(0, sale with { Identity = "equivalent" }, 4, 0, 1);
        var offers = new[] { cheap, new MarketOffer(1, sale, 2, 1, 10) };
        var plan = PriceCalculator.Plan([new(0, sale, 20)], offers, 100, Rules);
        Assert.InRange(plan.Payout, 1, 15);
        Assert.Equal(plan.Payout, PriceCalculator.Plan([new(0, sale, 20)], [cheap], 100, Rules).Payout);
        Assert.Equal(0, PriceCalculator.Plan([new(0, sale, 1)], [cheap], 100, Rules).Payout);
    }

    [Fact]
    public void HardLimitsAndConditionApplyBeforeConsumption()
    {
        var sale = Item with { MaxUnits = 2 };
        Assert.Equal("units", PriceCalculator.Plan([new(0, sale, 128)], [], 100, Rules).Sales.Single().Reason);
        Assert.Equal(0, PriceCalculator.Plan([new(0, sale, 128)], [], 100, Rules).Payout);
        Assert.Equal(0, PriceCalculator.Plan([new(0, Item with { MaxGev = .5 }, 128)], [], 100, Rules).Payout);
        Assert.Equal(0, PriceCalculator.Plan([new(0, Item with { Condition = 0 }, 128)], [], 100, Rules).Payout);
    }
}
