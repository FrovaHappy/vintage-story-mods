using SeraphQoL.Config;
using Xunit;

namespace SeraphQoL.Tests;

public sealed class AlloyConfigTests
{
    [Fact]
    public void ClientConfig_AlloyDefaults()
    {
        var cfg = new SeraphQoLClientConfig();

        Assert.True(cfg.EnableAlloyCalculator);
        Assert.Equal(5, cfg.AlloyUnitsPerNugget);
        Assert.False(cfg.AlloySearchNearbyContainers);
        Assert.Equal(6, cfg.AlloySearchRadius);
    }

    [Fact]
    public void ClientConfig_Normalize_ClampsNuggetUnitsAndSearchRadius()
    {
        var cfg = new SeraphQoLClientConfig
        {
            AlloyUnitsPerNugget = 99,
            AlloySearchRadius = 25
        };

        cfg.Normalize();

        Assert.Equal(SeraphQoLClientConfig.MaxAlloyUnitsPerNugget, cfg.AlloyUnitsPerNugget);
        Assert.Equal(SeraphQoLClientConfig.MaxAlloySearchRadius, cfg.AlloySearchRadius);
        cfg.AlloySearchRadius = 1;
        cfg.Normalize();
        Assert.Equal(SeraphQoLClientConfig.MinAlloySearchRadius, cfg.AlloySearchRadius);
    }
}
