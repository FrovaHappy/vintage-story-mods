using SeraphQoL.Config;
using Xunit;

namespace SeraphQoL.Tests;

public sealed class CompassConfigTests
{
    [Fact]
    public void ClientConfig_CompassDefaultsAreSafe()
    {
        var cfg = new SeraphQoLClientConfig();

        Assert.True(cfg.EnableCompass);
        Assert.True(cfg.CompassShowOrdinals);
        Assert.True(cfg.CompassShowWaypoints);
        Assert.True(cfg.CompassShowDistance);
        Assert.False(cfg.CompassShowUnpinned);
        Assert.Equal(0, cfg.CompassMaxWaypointDistance);
        Assert.Equal(72, cfg.CompassVerticalOffset);
        Assert.Equal(25, cfg.CompassHorizontalMargin);
        Assert.Equal(1.0, cfg.CompassScale, 3);
        Assert.Equal(0.92, cfg.CompassOpacity, 3);
    }

    [Fact]
    public void ClientConfig_Normalize_ClampsCompassBounds()
    {
        var cfg = new SeraphQoLClientConfig
        {
            CompassMaxWaypointDistance = -10,
            CompassVerticalOffset = 9999,
            CompassHorizontalMargin = -1,
            CompassScale = 99.0,
            CompassOpacity = 0.0
        };

        cfg.Normalize();

        Assert.Equal(SeraphQoLClientConfig.MinCompassMaxWaypointDistance, cfg.CompassMaxWaypointDistance);
        Assert.Equal(SeraphQoLClientConfig.MaxCompassVerticalOffset, cfg.CompassVerticalOffset);
        Assert.Equal(SeraphQoLClientConfig.MinCompassHorizontalMargin, cfg.CompassHorizontalMargin);
        cfg.CompassHorizontalMargin = 9999;
        cfg.Normalize();
        Assert.Equal(SeraphQoLClientConfig.MaxCompassHorizontalMargin, cfg.CompassHorizontalMargin);
        Assert.Equal(SeraphQoLClientConfig.MaxCompassScale, cfg.CompassScale, 3);
        Assert.Equal(SeraphQoLClientConfig.MinCompassOpacity, cfg.CompassOpacity, 3);
    }
}
