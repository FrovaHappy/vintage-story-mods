using SeraphQoL.Config;
using Xunit;

namespace SeraphQoL.Tests;

public sealed class RadialMenuConfigTests
{
    [Fact]
    public void ClientConfig_ToolModeDefaults()
    {
        var cfg = new SeraphQoLClientConfig();

        Assert.True(cfg.EnableRadialToolModeMenu);
        Assert.False(cfg.ToolModeSelectOnKeyRelease);
        Assert.Equal(135, cfg.RadialToolModeOuterRadius);
    }

    [Fact]
    public void ClientConfig_QuickSwapDefaults()
    {
        var cfg = new SeraphQoLClientConfig();

        Assert.True(cfg.EnableQuickSwapRadial);
        Assert.True(cfg.QuickSwapSelectOnKeyRelease);
    }

    [Fact]
    public void ClientConfig_Normalize_ClampsToolModeRadius()
    {
        var cfg = new SeraphQoLClientConfig
        {
            RadialToolModeOuterRadius = 500
        };

        cfg.Normalize();

        Assert.Equal(SeraphQoLClientConfig.MaxRadialOuterRadius, cfg.RadialToolModeOuterRadius);
    }
}
