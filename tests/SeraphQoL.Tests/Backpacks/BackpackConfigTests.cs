using SeraphQoL.Config;
using Xunit;

namespace SeraphQoL.Tests;

public sealed class BackpackConfigTests
{
    [Fact]
    public void ServerConfig_BackpackDefaultsAreVanilla()
    {
        var cfg = new SeraphQoLServerConfig();

        Assert.Equal(BackpackPreset.Vanilla, cfg.BackpackPreset);
        Assert.False(cfg.EnableBackpackExpansion);
        Assert.Equal(1.0, cfg.GlobalBackpackMultiplier);
        Assert.Equal(1.0, cfg.StandardBackpacksMultiplier);
        Assert.Equal(1.0, cfg.SpecializedBagsMultiplier);
        Assert.Equal(1.0, cfg.SaddlebagsMultiplier);
        Assert.Equal(1.0, cfg.ModdedBackpacksMultiplier);
        Assert.Equal(64, cfg.MaxBackpackSlotsCap);
    }

    [Fact]
    public void ServerConfig_Normalize_ClampsMultipliersAndSlotCap()
    {
        var cfg = new SeraphQoLServerConfig
        {
            GlobalBackpackMultiplier = 99.0,
            SaddlebagsMultiplier = 0.05,
            MaxBackpackSlotsCap = 9999
        };

        cfg.Normalize();

        Assert.Equal(SeraphQoLServerConfig.MaxBackpackMultiplier, cfg.GlobalBackpackMultiplier);
        Assert.Equal(SeraphQoLServerConfig.MinBackpackMultiplier, cfg.SaddlebagsMultiplier);
        Assert.Equal(SeraphQoLServerConfig.MaxBackpackSlotsCapValue, cfg.MaxBackpackSlotsCap);
    }
}
