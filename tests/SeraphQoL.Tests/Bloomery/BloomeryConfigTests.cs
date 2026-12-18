using SeraphQoL.Config;
using Xunit;

namespace SeraphQoL.Tests;

public sealed class BloomeryConfigTests
{
    [Fact]
    public void ServerConfig_BloomeryDefaultsAreSafe()
    {
        var cfg = new SeraphQoLServerConfig();

        Assert.True(cfg.EnableBloomeryCalculator);
        Assert.Equal(1, cfg.BloomeryCapacityMultiplier);
        Assert.True(cfg.BloomeryMixedFuelEnabled);
        Assert.False(cfg.BloomeryAllowMenuWhileBurning);
        Assert.False(cfg.BloomeryAllowEarlyExtinguish);
        Assert.False(cfg.BloomeryFastIgnition);
    }
}
