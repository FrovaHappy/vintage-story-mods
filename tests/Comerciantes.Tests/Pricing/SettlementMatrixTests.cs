using Vintagestory.API.Common;
using Xunit;

namespace Comerciantes.Tests;

public class SettlementMatrixTests
{
    private static readonly EconomyMode[] Modes =
        [EconomyMode.VeryEasy, EconomyMode.Easy, EconomyMode.Normal, EconomyMode.Hard, EconomyMode.Extreme];
    private static MarketItem Product(double price) =>
        new("ore", "metal", price, 1, 1, 1, new(100, 0, 10000, 1, 1, 0));

    [Fact]
    public void PriceCeilingFollowsNewResaleOfferForEveryMarginalUnit()
    {
        var rules = new ComerciantesConfig();
        rules.ApplyPreset(EconomyMode.VeryEasy);
        var item = Product(2) with { Affinity = 1.35, Request = 1.6 };
        SaleQuote Sell(MarketItem p, int n) => PriceCalculator.Plan([new(0, p, n)], [], 1000, rules).Sales.Single();
        var all = Sell(item, 100);
        var first = Sell(item, 50);
        var rest = Sell(item with { Credit = first.Credit, View = item.View with { Deviation = 50 } }, 50);
        Assert.Equal(all.Payout, first.Payout + rest.Payout);
        Assert.Equal(all.Credit, rest.Credit);
        var resale = item with { View = item.View with { Deviation = 100 } };
        double price = PriceCalculator.Plan([], [new(0, resale, 1, 100, 4)], 0, rules).Cost;
        Assert.True(all.Payout <= price * rules.AntiArbitrageCapFactor);
    }

    [Theory]
    [InlineData(.85)]
    [InlineData(1)]
    [InlineData(1.01)]
    public void FractionNeverDefeatsMinimumMargin(double ceiling)
    {
        var p = Product(5) with { Credit = 999999 };
        p = p with { View = p.View with { Anchor = ceiling / .75 } };
        var sale = PriceCalculator.Plan([new(0, p, 1)], [], 10, new()).Sales.Single();
        Assert.Equal((int)ceiling, sale.Payout);
        Assert.Equal((int)ceiling, sale.Quantity);
    }

    [Fact]
    public void GeneratedCartsPreserveStockMoneyAndLocalMargin()
    {
        foreach (var mode in Modes)
        {
            var rules = new ComerciantesConfig { EnableInstantTrade = true };
            rules.ApplyPreset(mode);
            var random = new Random(24601);
            for (int index = 0; index < 200; index++)
            {
                var item = Product(1 + random.NextDouble() * 10);
                item = item with { View = item.View with { Deviation = random.Next(-99, 250) } };
                int quantity = random.Next(1, 32);
                var offer = new MarketOffer(1, item, quantity, 1, 1 + random.NextDouble() * 3);
                var buy = PriceCalculator.Plan([], [offer], 1000, rules);
                var returned = item with { View = item.View with
                    { Deviation = Math.Max(-100, item.View.Deviation - quantity), Anchor = (double)buy.Cost / quantity } };
                var slots = Enumerable.Range(0, 5).Select(i => new MarketSlot(i, returned,
                    quantity / 5 + (i < quantity % 5 ? 1 : 0))).Where(s => s.Count > 0).ToArray();
                var sale = PriceCalculator.Plan(slots, [], buy.Cost, rules);
                Assert.True(sale.Payout <= buy.Cost * rules.AntiArbitrageCapFactor + 1e-8);
                Assert.Equal(sale.Sales, PriceCalculator.Plan(slots.Reverse().ToArray(), [], buy.Cost, rules).Sales);
                Assert.InRange(sale.Sales.Sum(s => s.Quantity), 0, quantity);
                Assert.Equal(sale.Payout, sale.Sales.Sum(s => s.Payout));
                Assert.All(sale.Sales, s => Assert.InRange(s.Credit, 0, PriceCalculator.Scale - 1));
            }
        }
    }

    [Fact]
    public void MixedCartsReconcileEveryShipmentAcrossProfilesAndRoutes()
    {
        foreach (var mode in Modes)
        foreach (var remote in new[] { false, true })
        {
            var cfg = new ComerciantesConfig { EconomyMode = mode, EnableInstantTrade = true };
            var random = new Random(24601);
            for (int i = 0; i < 100; i++)
            {
                int money = random.Next(30);
                int packs = random.Next(1, 6);
                int stock = packs + random.Next(5);
                int size = random.Next(1, 9);
                var item = Product(1.2);
                var offer = new MarketOffer(0, item, size, packs, 2);
                var slots = Enumerable.Range(0, 5).Select(j => new MarketSlot(j, item, random.Next(1, 65))).ToArray();
                var plan = PriceCalculator.Plan(slots, [offer], money, cfg);
                var purchase = Assert.Single(plan.Purchases);
                var shipments = plan.Sales.Where(s => s.Quantity > 0).Select(s =>
                    new TradeProduct(s.Index, "ore", "", s.Quantity, 1, slots[s.Index].Count, s.Payout,
                        2, Credit: s.Credit, Spent: s.Spent)).ToArray();
                var review = TradeReview.Create(1, 0, new(remote ? 3000 : 1, true, true, true), cfg, shipments,
                    [new(0, "ore", "", size, 1, stock, purchase.PackPrice, 2, purchase.Total, purchase.Credit)],
                    [new(0, packs)]);
                Assert.True(review.Success);
                Assert.Equal(plan.Cost - plan.Payout, review.TraderDelta);
                Assert.Equal(0, review.PlayerDelta + review.TraderDelta + review.Fee);
                Assert.InRange(money + review.TraderDelta, 0, money + plan.Cost);
                Assert.Equal(remote, review.Fee > 0);
                var bought = Assert.Single(review.Purchases);
                Assert.Equal((stock - packs) * size, (bought.Stock - bought.Packs) * bought.Size);
                Assert.Equal(slots.Sum(s => s.Count), shipments.Sum(s => s.Size)
                    + plan.Sales.Sum(s => slots[s.Index].Count - s.Quantity));
                Assert.All(plan.Sales, s => Assert.InRange(s.Quantity, 0, slots[s.Index].Count));
                Assert.Equal(plan.Payout + plan.Sales[0].Credit / 1e6, plan.Sales.Sum(s => s.Spent), 6);
            }
        }
    }

    [Fact]
    public void DurabilityThresholdIsInclusiveForEveryProfile()
    {
        var values = new ItemValuationRegistry();
        var rules = new ComerciantesConfig();
        foreach (var mode in Modes)
        {
            rules.ApplyPreset(mode);
            int min = (int)Math.Round(rules.MinDurabilityRatio * 100);
            double Condition(int n) => values.GetConditionMultiplier(new ItemStack(new TestItem("game:tool", 1, 100, n)), rules);
            Assert.Equal(0, Condition(min - 1));
            Assert.Equal(rules.MinDurabilityRatio, Condition(min));
            Assert.True(Condition(min + 1) > rules.MinDurabilityRatio);
        }
    }
}
