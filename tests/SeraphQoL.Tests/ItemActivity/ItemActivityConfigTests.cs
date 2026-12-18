using SeraphQoL.Config;
using Xunit;

namespace SeraphQoL.Tests;

public sealed class ItemActivityConfigTests
{
    [Fact]
    public void ClientConfig_ActivityDefaults()
    {
        var cfg = new SeraphQoLClientConfig();

        Assert.True(cfg.ItemActivityNotifierEnabled);
        Assert.True(cfg.ItemActivityTrackDrops);
        Assert.True(cfg.ItemActivityTrackContainers);
        Assert.Equal(3000, cfg.ItemActivityDisplayDurationMs);
        Assert.Equal(50, cfg.ItemActivityHistoryCapacity);
        Assert.Equal(OverlayAnchor.BottomRight, cfg.ItemActivityOverlayAnchor);
        Assert.True(cfg.ItemActivityShowTotalInPossession);
        Assert.Equal(0, cfg.ItemActivityOverlayOffsetX);
        Assert.Equal(0, cfg.ItemActivityOverlayOffsetY);
        Assert.Equal(10, cfg.ItemActivityMaxVisibleEntries);
        Assert.Equal(8, cfg.ItemActivityWorldCorrelationRadius);
    }

    [Fact]
    public void ClientConfig_Normalize_ClampsHistoryAndOverlayBounds()
    {
        var cfg = new SeraphQoLClientConfig
        {
            ItemActivityDisplayDurationMs = 50000,
            ItemActivityHistoryCapacity = 1,
            ItemActivityOverlayOffsetX = 5000,
            ItemActivityOverlayOffsetY = -5000,
            ItemActivityMaxVisibleEntries = 99,
            ItemActivityTrackContainers = false,
            ItemActivityWorldCorrelationRadius = 999
        };

        cfg.Normalize();

        Assert.Equal(SeraphQoLClientConfig.MaxActivityDisplayDurationMs, cfg.ItemActivityDisplayDurationMs);
        Assert.Equal(SeraphQoLClientConfig.MinActivityHistoryCapacity, cfg.ItemActivityHistoryCapacity);
        Assert.Equal(SeraphQoLClientConfig.MaxActivityOverlayOffset, cfg.ItemActivityOverlayOffsetX);
        Assert.Equal(SeraphQoLClientConfig.MinActivityOverlayOffset, cfg.ItemActivityOverlayOffsetY);
        Assert.Equal(SeraphQoLClientConfig.MaxActivityMaxVisibleEntries, cfg.ItemActivityMaxVisibleEntries);
        Assert.True(cfg.ItemActivityTrackContainers);
        Assert.Equal(SeraphQoLClientConfig.MaxWorldCorrelationRadius, cfg.ItemActivityWorldCorrelationRadius);
    }
}
