using Vintagestory.API.MathTools;
using Xunit;

namespace Comerciantes.Tests;

public class TraderCashTests
{
    [Fact]
    public void RemoteAndPhysicalShareFractionalRecoveryAcrossReload()
    {
        var registry = new WorldSaturationRegistry();
        var config = new ComerciantesConfig();
        TraderCash Get(double day, int observed) =>
            registry.Cash(1, new BlockPos(0), day, "artisan", observed, config);
        Assert.Equal(0, Get(0, 0).Balance);
        Assert.Equal(0, Get(.1, 45).Balance);
        var json = registry.ExportStateJson();
        registry = new();
        registry.ImportStateJson(json);
        Assert.Equal(1, Get(.2, 20).Balance);
        Assert.Equal(40, Get(14, 0).Balance);
        Assert.Equal(40, Get(14, 0).Issued);
        Get(14, 0).Transfer(10);
        Assert.Equal(50, Get(28, 0).Balance);
        Get(28, 0).Transfer(-50);
        Assert.Equal(0, Get(28, 50).Balance);
    }

    [Fact]
    public void DifficultyOnlyAffectsFutureRecovery()
    {
        var registry = new WorldSaturationRegistry();
        var before = new ComerciantesConfig();
        var after = new ComerciantesConfig { CapitalMultiplier = 2 };
        var cash = registry.Cash(1, new BlockPos(0), 0, "artisan", 0, before);
        registry.ChangeRules(3.5, before, after);
        Assert.Equal(20, cash.Balance);
        Assert.Equal(60, registry.Cash(1, new BlockPos(0), 7, "artisan", 0, after).Balance);
    }
}
