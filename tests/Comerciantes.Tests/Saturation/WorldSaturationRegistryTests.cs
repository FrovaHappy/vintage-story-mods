using Vintagestory.API.MathTools;
using Xunit;

namespace Comerciantes.Tests;

public sealed class WorldSaturationRegistryTests
{
    [Fact]
    public void LegacyRotationUsesResetInsteadOfShortOrderExpiryAndSettlesBeforeLaterDays()
    {
        var world = new WorldSaturationRegistry();
        var cfg = new ComerciantesConfig();
        world.Cash(1, new(0), 1, "artisan", 40, cfg);
        world.Request(1, "gems", 1, 3, 4, 20, false, 1);
        world.Move(1, new(0), 1, "artisan", "gems", new(10, .01, 2), 30, 36, 0, false, cfg);
        world.Move(1, new(0), 1, "artisan", "tools", new(10, .01, 2), -10, 0, 0, false, cfg);
        world.ImportStateJson(world.ExportStateJson());
        world.Progress(1, 2, cfg);
        Assert.Equal(27.5, world.Market(1).Families["gems"].Deviation);
        world.AdvanceProsperity(3.2, cfg);
        Assert.Equal(.5, world.Market(1).Families["gems"].Deviation, 6);
        Assert.Equal(-4.5, world.Market(1).Families["tools"].Deviation, 6);
        Assert.Equal(0, world.Market(1).NextRotation);
    }

    [Fact]
    public void WorldDeadlineAtReloadAppliesToAnEarlierDefaultSale()
    {
        var world = new WorldSaturationRegistry();
        world.Move(1, new(0), 1, "artisan", "gems", new(5, .01, 5), 15, 24, 0, false, new());
        world.ImportStateJson(world.ExportStateJson());
        world.Progress(1, 2, new() { MaxDemandRecoveryDays = 1 });
        Assert.Equal(0, world.Market(1).Families["gems"].Spent);
    }

    [Fact]
    public void AutomaticFamilyOverrideSurvivesReloadWithOneDayWorldDeadline()
    {
        var cfg = new ComerciantesConfig { MaxDemandRecoveryDays = 1 };
        var world = new WorldSaturationRegistry();
        world.Move(1, new(0), 1, "artisan", "gems", new(5, .01, 5), 15, 24, 0, false, cfg, recoveryDays: 0);
        world.ImportStateJson(world.ExportStateJson());
        world.Progress(1, 2, cfg);
        Assert.Equal(22, world.Market(1).Families["gems"].Spent, 6);
        world.Progress(1, 13, cfg);
        Assert.Equal(0, world.Market(1).Families["gems"].Spent, 6);
    }

    [Theory]
    [InlineData(SaturationScope.LocalOnly)]
    [InlineData(SaturationScope.NearbyPartial)]
    [InlineData(SaturationScope.Global)]
    public void DeadlineSurvivesQueriesRewindAndReload(SaturationScope scope)
    {
        var cfg = new ComerciantesConfig { SaturationScope = scope, SaturationRecoveryPerDay = 1, ProsperityEnabled = false,
            MaxDemandRecoveryDays = 100, SaturationCaps = new() { ["tools"] = new() { MaxDemandRecoveryDays = 30 } } };
        var world = new WorldSaturationRegistry();
        void Supply(string family, double day)
        {
            if (scope == SaturationScope.Global) world.RecordGlobal(day, family, 60, cfg);
            else world.Move(1, new(0), day, "artisan", family, new(100, .01, 1), 60, 0, 0, false, cfg);
        }
        double Read(string family, double day)
        {
            if (scope == SaturationScope.Global) return world.GlobalVolume(day, family, cfg);
            world.Progress(1, day, cfg);
            return world.Market(1).Families[family].Deviation;
        }
        Supply("tools", 0);
        Assert.Equal(59, Read("tools", .5), 8);
        Supply("food", 10);
        var json = world.ExportStateJson();
        world = new();
        world.ImportStateJson(json);
        Assert.Equal(40, Read("tools", 0), 8);
        Assert.Equal(0, Read("tools", 30), 8);
        Assert.Equal(40, Read("food", 30), 8);
    }

    [Theory]
    [InlineData(0, 0, .5)]
    [InlineData(50, 0, .75)]
    [InlineData(99, 0, .995)]
    [InlineData(100, 0, 1)]
    [InlineData(101, 0, 1)]
    [InlineData(50, 1, 1)]
    public void OnlyDirectNeighborsInRadiusAndDimension(int distance, int dimension, double expected)
    {
        var world = new WorldSaturationRegistry();
        var cfg = new ComerciantesConfig { SaturationSpilloverRadius = 100, SaturationSpilloverFactor = .5 };
        world.Move(1, new(-1, 100, 0, 0), 0, "artisan", "tools", new(40, .1, 1), 40, 0, 0, false, cfg);
        var pos = new BlockPos(distance - 1, 100, 0, dimension);
        Assert.Equal(expected, world.Region(2, pos, 0, "tools", cfg), 8);
        cfg.SaturationSpilloverRadius = 0;
        Assert.Equal(1, world.Region(2, pos, 0, "tools", cfg));
        cfg.SaturationSpilloverRadius = 100;
        cfg.SaturationScope = SaturationScope.LocalOnly;
        Assert.Equal(1, world.Region(2, pos, 0, "tools", cfg));
    }

    [Fact]
    public void GlobalCurveRecoversOnlyOnceAndIgnoresInvalidInputs()
    {
        var world = new WorldSaturationRegistry();
        var cfg = new ComerciantesConfig { SaturationScope = SaturationScope.Global, SaturationRecoveryPerDay = 6 };
        world.RecordGlobal(10, "fuel", 27, cfg);
        world.RecordGlobal(10, "fuel", -1, cfg);
        world.RecordGlobal(10, "fuel", double.NaN, cfg);
        world.ImportStateJson(world.ExportStateJson());
        Assert.Equal(.5, world.EvaluateMultiplier(world.GlobalVolume(12, "fuel", cfg), cfg));
        Assert.Equal(15, world.GlobalVolume(12, "fuel", cfg));
        Assert.Equal(0, world.GlobalVolume(15, "fuel", cfg));
        Assert.Equal(.1, world.EvaluateMultiplier(500, cfg));
        Assert.Equal(1, world.EvaluateMultiplier(0, cfg));
    }
}
