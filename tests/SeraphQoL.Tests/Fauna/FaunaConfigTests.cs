using SeraphQoL.Config;
using Xunit;

namespace SeraphQoL.Tests;

public sealed class FaunaConfigTests
{
    [Fact]
    public void ServerConfig_FaunaDefaultsAreVanilla()
    {
        var cfg = new SeraphQoLServerConfig();

        Assert.Equal(FaunaPreset.Vanilla, cfg.FaunaPreset);
        Assert.False(cfg.EnableFaunaRebalance);
        Assert.Equal(1.0, cfg.SmallPreyHealthMultiplier);
        Assert.Equal(1.0, cfg.MediumLargePreyHealthMultiplier);
        Assert.Equal(1.0, cfg.PredatorHealthMultiplier);

        Assert.Equal(1.0, cfg.MeatDropMultiplier);
        Assert.Equal(1.0, cfg.FatDropMultiplier);
        Assert.Equal(1.0, cfg.HideDropMultiplier);
        Assert.Equal(1.0, cfg.ByproductDropMultiplier);

        Assert.False(cfg.ScaleDomesticatedHealth);
        Assert.False(cfg.ScaleDomesticatedDrops);
        Assert.False(cfg.IncludeAquaticFauna);
    }

    [Fact]
    public void ServerConfig_Normalize_ClampsHealthAndDropMultipliers()
    {
        var cfg = new SeraphQoLServerConfig
        {
            SmallPreyHealthMultiplier = 0.0,
            MeatDropMultiplier = -2.0
        };

        cfg.Normalize();

        Assert.Equal(SeraphQoLServerConfig.MinMultiplier, cfg.SmallPreyHealthMultiplier);
        Assert.Equal(SeraphQoLServerConfig.MinMultiplier, cfg.MeatDropMultiplier);
    }
}
