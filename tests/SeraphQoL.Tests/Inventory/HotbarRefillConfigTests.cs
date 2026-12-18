using SeraphQoL.Config;
using Xunit;

namespace SeraphQoL.Tests;

public sealed class HotbarRefillConfigTests
{
    [Fact]
    public void ClientConfig_RefillDefaults()
    {
        var cfg = new SeraphQoLClientConfig();

        Assert.True(cfg.EnableHotbarRefill);
        Assert.True(cfg.RefillConsumables);
        Assert.True(cfg.RefillBlocks);
        Assert.False(cfg.RefillToolsBeforeBreak);
        Assert.Equal(5, cfg.ToolDurabilityThreshold);
        Assert.Equal(150, cfg.RefillDelayMs);
        Assert.True(cfg.PreferSmallestStackForRefill);
    }

    [Fact]
    public void ClientConfig_Normalize_ClampsDurabilityAndDelay()
    {
        var cfg = new SeraphQoLClientConfig
        {
            ToolDurabilityThreshold = 999,
            RefillDelayMs = -50
        };

        cfg.Normalize();

        Assert.Equal(SeraphQoLClientConfig.MaxToolDurabilityThreshold, cfg.ToolDurabilityThreshold);
        Assert.Equal(0, cfg.RefillDelayMs);
    }
}
