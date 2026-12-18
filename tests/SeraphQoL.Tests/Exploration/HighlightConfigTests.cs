using SeraphQoL.Config;
using Xunit;

namespace SeraphQoL.Tests;

public sealed class HighlightConfigTests
{
    [Fact]
    public void ClientConfig_HighlightDefaults()
    {
        var cfg = new SeraphQoLClientConfig();

        Assert.True(cfg.EnableMatchingItemHighlight);
        Assert.True(cfg.EnableGroundItemHighlight);
        Assert.False(cfg.AlwaysHighlightGroundItems);
        Assert.True(cfg.ShowGroundItemNamesOnSneak);
        Assert.Equal(16, cfg.GroundItemHighlightRadius);
        Assert.Equal(2.5, cfg.GroundItemHighlightDurationSeconds, 3);
    }

    [Fact]
    public void ClientConfig_Normalize_ClampsHighlightRadiusAndDuration()
    {
        var cfg = new SeraphQoLClientConfig
        {
            GroundItemHighlightRadius = 200,
            GroundItemHighlightDurationSeconds = -3
        };

        cfg.Normalize();

        Assert.Equal(SeraphQoLClientConfig.MaxGroundHighlightRadius, cfg.GroundItemHighlightRadius);
        Assert.Equal(0.0, cfg.GroundItemHighlightDurationSeconds, 3);
    }
}
