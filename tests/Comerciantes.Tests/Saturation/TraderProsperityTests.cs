using Xunit;

namespace Comerciantes.Tests;

public sealed class TraderProsperityTests
{
    [Fact]
    public void NewRulesWaitUntilCloseAndDisablingCancelsPartialCycle()
    {
        var cfg = new ComerciantesConfig();
        var p = new TraderProsperity { Points = 6 };
        p.Record(0, "grain", 4, 40, cfg);
        p.Record(0, "wood", 4, 40, cfg);
        cfg.Prosperity = new() { CycleDays = 2, RequiredFamilies = 3 };
        p.Advance(3, cfg);
        Assert.Equal(6, p.Points);
        p.Advance(7, cfg);
        Assert.Equal(8, p.Points);
        Assert.Equal(9, p.Closes);
        p.Record(8, "grain", 8, 40, cfg);
        cfg.ProsperityEnabled = false;
        p.Advance(8, cfg);
        Assert.Empty(p.NetVolume);
        Assert.Equal(1, p.CapacityMultiplier);
        cfg.ProsperityEnabled = true;
        p.Advance(300, cfg);
        Assert.Equal(8, p.Points);
        Assert.Equal(302, p.Closes);
    }
    [Fact]
    public void SavedProgressIsLocalAndChangingPolicyDoesNotChargePastIdleCycles()
    {
        var config = new ComerciantesConfig();
        var pos = new Vintagestory.API.MathTools.BlockPos(0);
        var market = new WorldSaturationRegistry();
        for (int i = 0; i < 2; i++)
            foreach (string family in new[] { "grain", "fuel", "tools" })
                market.Move(42, pos, i * 7, "artisan", family, new(40, .1, 1), 4, 4, 0, false, config, true);
        var restored = new WorldSaturationRegistry();
        restored.ImportStateJson(market.ExportStateJson());
        restored.AdvanceProsperity(99, config);
        config.PreserveProsperityOnInactivity = false;
        Assert.Equal(1.15, restored.Capacity(42, 105, config));
        Assert.Equal(1, restored.Capacity(43, 105, config));
        Assert.Equal(1, restored.Capacity(42, 112, config));
    }

    [Fact]
    public void OppositeTradesCancelAndVariantsDoNotMultiplyPoints()
    {
        var config = new ComerciantesConfig();
        var state = new TraderProsperity();
        state.Record(0, "grain", 10, 40, config);
        state.Record(1, "GRAIN", 10, 40, config);
        state.Record(2, "tools", -4, 40, config);
        state.Record(3, "tools", 4, 40, config);
        state.Advance(7, config);
        Assert.Equal(0, state.Points);
    }

    [Fact]
    public void DefaultPreservesProgressAcrossIdleCycles()
    {
        var config = new ComerciantesConfig();
        Assert.True(config.PreserveProsperityOnInactivity);
        var state = new TraderProsperity();
        for (int i = 0; i < 2; i++)
            foreach (string family in new[] { "grain", "fuel", "tools", "other" })
                state.Record(i * 7, family, 4, 40, config);
        state.Advance(365, config);
        Assert.Equal(6, state.Points);
        Assert.Equal(1.15, state.CapacityMultiplier);
    }

    [Fact]
    public void InactivityStartsNextCycleAndNeverReplays()
    {
        var config = new ComerciantesConfig();
        var state = new TraderProsperity();
        state.Record(0, "grain", 4, 40, config);
        state.Record(0, "fuel", 4, 40, config);
        config.PreserveProsperityOnInactivity = false;
        state.Advance(7, config);
        Assert.Equal(2, state.Points);
        state.Record(8, "fuel", 0.1, 40, config);
        state.Advance(14, config);
        Assert.Equal(2, state.Points);
        state.Advance(21, config);
        state.Advance(7, config);
        state.Advance(21, config);
        Assert.Equal(1, state.Points);
        state.Advance(365, config);
        Assert.Equal(0, state.Points);
    }
}
