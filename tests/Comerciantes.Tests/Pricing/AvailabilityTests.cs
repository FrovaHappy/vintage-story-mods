using Xunit;

namespace Comerciantes.Tests;

public class AvailabilityTests
{
    private readonly ComerciantesConfig _cfg = new();
    private readonly MarketItem _item = new("pot", "clay", 3.1, 1, 1, 1, new(100, 0, 30, 1, 1, 0));

    [Theory]
    [InlineData(2, 0, 1)]
    [InlineData(0, 9, 1.5)]
    [InlineData(2, 9, 1.5)]
    public void ForecastUsesFirstSufficientReleaseWithoutConsumingTheWindow(int units, double volume, double expected)
    {
        var ledger = new SaturationCapLedger();
        ledger.Record(1, "clay", 0, 1, 1, 3);
        ledger.Record(2, "clay", .5, 1, 3, 3);
        ledger.Record(1, "clay", 1, 1, 4, 3);
        var capped = _item with { MaxUnits = units, MaxGev = volume, Sold = 2, Volume = 8 };
        double days = Availability.Estimate(capped, 1, [], 28, 28, 4, 30, _cfg,
            window: ledger.Project(1, "clay", 2, 3));
        Assert.Equal(expected, days, 5);
        Assert.Equal(2, ledger.GetUnits(1, "clay", 2, 3));
        Assert.Equal(8, ledger.GetGev("clay", 2, 3));
    }

    [Fact]
    public void LiquidityThresholdAndImpossibleLot()
    {
        double Days(MarketItem item) => Availability.Estimate(item, 1, [], 0, 28, 4, 30, _cfg);
        Assert.Equal(.75, Days(_item), 5);
        Assert.Equal(-1, Days(_item with { Value = 40 }));
        Assert.Equal(-1, Days(_item with { Affinity = 0 }));
        Assert.Equal(-1, Days(_item with { Units = 400 }));
    }

    [Fact]
    public void WaitForDemandAndBudgetTogether()
    {
        var blocked = _item with { View = _item.View with { Deviation = 300, Spent = 30 } };
        double days = Availability.Estimate(blocked, 1, [], 0, 28, 4, 30, _cfg);
        Assert.InRange(days, 0.1, 10);
        int Quote(double d)
        {
            var projected = blocked with { View = blocked.View with { Deviation = 300 - d * 30, Spent = 30 - d * 3 } };
            return PriceCalculator.Plan([new(0, projected, 1)], [], (int)(4 * d), _cfg).Payout;
        }
        Assert.True(Quote(days) > 0);
        Assert.Equal(0, Quote(days - .0001));
    }
}
