using Xunit;

namespace Comerciantes.Tests;

public class FamilyReserveTests
{
    [Theory]
    [InlineData(0, 1.6)]
    [InlineData(.25, 1.35)]
    [InlineData(.5, 1.2)]
    [InlineData(1, 1)]
    [InlineData(1.25, .85)]
    [InlineData(1.5, .7)]
    [InlineData(2, .4)]
    [InlineData(3, .15)]
    [InlineData(4, 0)]
    public void Need(double ratio, double expected) =>
        Assert.Equal(expected, MarketCurve.Need(ratio), 9);

    [Fact]
    public void MarginalValueIsAdditiveEvenAcrossKnotsAndRetailBounds()
    {
        foreach (bool retail in new[] { true, false })
        {
            var whole = MarketCurve.Mean(10, 390, 100, retail);
            double sum = 0;
            for (int i = 10; i < 400; i++)
                sum += MarketCurve.Mean(i, 1, 100, retail);
            Assert.Equal(sum, whole * 390, 8);
        }
        Assert.Equal(0, MarketCurve.Mean(1, 1, 0, false));
    }

    [Fact]
    public void ConsumptionFreesBudgetAndDoesNotAccrueTimeOrResetDeadline()
    {
        var rules = new ComerciantesConfig();
        var reserve = new FamilyReserve(100, .3, 1);
        reserve.Move(60, 12, 1, 0);
        Assert.Equal(15, reserve.Recover(.5, 1, rules));
        Assert.Equal(45, reserve.Deviation);
        Assert.Equal(9, reserve.Spent);
        reserve.Recover(.5, 1, rules);
        reserve.Move(15, 3, 1, 0);
        Assert.Equal(45, reserve.Deviation);
        reserve.Recover(1.5, 1, rules);
        Assert.Equal(0, reserve.Spent);
        Assert.Equal(0, reserve.Deviation);
        reserve.Move(-120, 0, 1, 0);
        Assert.Equal(-100, reserve.Deviation);
        reserve.Recover(365, 1, rules);
        Assert.Equal(0, reserve.Deviation);
        var slow = new FamilyReserve(100, .01, 1);
        slow.Move(60, 10, 1, 30);
        for (int i = 0; i < 30; i++) Assert.Equal(2, slow.Recover(1, 1, rules), 7);
        Assert.Equal(0, slow.Deviation);
    }

    [Fact]
    public void ReturningOriginalGoodsCancelsThisCyclesSalesEvenWithShelfStock()
    {
        var world = new WorldSaturationRegistry();
        var cfg = new ComerciantesConfig();
        var pos = new Vintagestory.API.MathTools.BlockPos(0);
        foreach (var key in new[] { "fuel", "food" })
        {
            var f = new FamilyReserve(100, .1, 1);
            world.Move(1, pos, 0, "artisan", key, f, -20, 0, 0, false, cfg);
            world.Move(1, pos, 1, "artisan", key, f, 20, 10, 5, false, cfg);
            Assert.Equal(0, f.Outstanding);
            Assert.Equal(0, f.Pending);
        }
        Assert.Equal(0, world.Progress(1, 7, cfg).Points);
    }

    [Fact]
    public void ExpiredShelfWithNoExcessDoesNotLeavePermanentPendingSupply()
    {
        var world = new WorldSaturationRegistry();
        var cfg = new ComerciantesConfig();
        var pos = new Vintagestory.API.MathTools.BlockPos(0);
        world.Cash(1, pos, 0, "artisan", 40, cfg);
        foreach (var key in new[] { "fuel", "food" })
        {
            var f = new FamilyReserve(100, .3, 1);
            int held = world.Market(1).Display(new(0, key, key, [1], 1, 2, 7, 0), 16, 64);
            world.Move(1, pos, 0, "artisan", key, f, 16, 5, held, false, cfg);
        }
        Assert.Equal(2, world.Progress(1, 7, cfg).Points);
        Assert.Empty(world.Market(1).Shelf);
        Assert.Equal(4, world.Progress(1, 14, cfg).Points);
        world.Prune(365, cfg);
        Assert.Empty(world.Market(1).Families);
    }

    [Fact]
    public void DisabledProgressDoesNotCarryPendingIntoTheNextEnabledCycle()
    {
        var cfg = new ComerciantesConfig { ProsperityEnabled = false };
        var world = new WorldSaturationRegistry();
        var pos = new Vintagestory.API.MathTools.BlockPos(0);
        world.Move(1, pos, 0, "artisan", "fuel", new(100, .1, 1), 20, 10, 0, false, cfg);
        Assert.Equal(0, world.Market(1).Families["fuel"].Pending);
    }

    [Fact]
    public void OnlyAbsorbedSupplyCountsAndWithdrawalsCancelBeforeScoring()
    {
        var world = new WorldSaturationRegistry();
        var cfg = new ComerciantesConfig();
        var pos = new Vintagestory.API.MathTools.BlockPos(0);
        foreach (string family in new[] { "grain", "wood", "tools" })
        {
            world.Move(1, pos, 0, "artisan", family, new(100, .01, 1), 8, 4, 0, false, cfg);
            world.Move(1, pos, 1, "artisan", family, new(100, .01, 1), -4, 0, 0, false, cfg);
        }
        Assert.Equal(0, world.Progress(1, 1, cfg).Points);
        Assert.Equal(3, world.Progress(1, 7, cfg).Points);
        Assert.Equal(3, world.Progress(1, 14, cfg).Points);
        foreach (string family in new[] { "grain", "wood", "tools" })
            world.Move(1, pos, 14, "artisan", family, new(100, .01, 1), -8, 0, 0, false, cfg);
        Assert.Equal(6, world.Progress(1, 21, cfg).Points);
        foreach (string family in new[] { "grain", "wood", "tools" })
            world.Move(1, pos, 21, "artisan", family, new(100, .01, 1), 8, 4, 0, false, cfg);
        Assert.Equal(6, world.Progress(1, 365, cfg).Points);
    }
}
