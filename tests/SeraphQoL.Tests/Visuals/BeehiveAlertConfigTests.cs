using SeraphQoL.Config;
using Xunit;

namespace SeraphQoL.Tests;

public sealed class BeehiveAlertConfigTests
{
    [Fact]
    public void ClientConfig_BeehiveDefaultsAreSafe()
    {
        var cfg = new SeraphQoLClientConfig();

        Assert.True(cfg.EnableBeehiveAlert);
        Assert.Equal(12, cfg.BeehiveAlertRadius);
        Assert.Equal(5, cfg.BeehiveAlertVerticalRange);
        Assert.Equal(20, cfg.BeehiveAlertIconSize);
        Assert.Equal(14, cfg.BeehiveAlertFontSize);
        Assert.Equal(3000, cfg.BeehiveAlertCooldownMs);
        Assert.False(cfg.BeehiveAlertShowDistance);
    }
}
