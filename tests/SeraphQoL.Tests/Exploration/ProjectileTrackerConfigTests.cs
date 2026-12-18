using SeraphQoL.Config;
using Xunit;

namespace SeraphQoL.Tests;

public sealed class ProjectileTrackerConfigTests
{
    [Fact]
    public void ClientConfig_WaypointDefaults()
    {
        var cfg = new SeraphQoLClientConfig();

        Assert.True(cfg.EnableProjectileTracker);
        Assert.Equal(300, cfg.ProjectileWaypointTimeoutSeconds);
    }

    [Fact]
    public void ClientConfig_Normalize_ClampsWaypointTimeout()
    {
        var cfg = new SeraphQoLClientConfig
        {
            ProjectileWaypointTimeoutSeconds = 99999
        };

        cfg.Normalize();

        Assert.Equal(SeraphQoLClientConfig.MaxProjectileWaypointTimeoutSeconds, cfg.ProjectileWaypointTimeoutSeconds);
    }
}
