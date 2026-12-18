using SeraphQoL.Config;
using Xunit;

namespace SeraphQoL.Tests;

public sealed class LootConfigTests
{
    [Fact]
    public void ServerConfig_AutoLootAndLootProfileDefaultsAreOptIn()
    {
        var cfg = new SeraphQoLServerConfig();

        Assert.False(cfg.EnableAutoLoot);
        Assert.False(cfg.AutoLootRequireSneak);
        Assert.True(cfg.AutoLootSkipPlayerCorpses);
        Assert.Equal(6, cfg.AutoLootMaxDistance);
        Assert.False(cfg.EnableLootProfile);
        Assert.Equal("betterloot-inspired", cfg.LootProfileId);
    }
}
