using SeraphQoL.Config;
using Xunit;

namespace SeraphQoL.Tests;

public sealed class IndicatorConfigTests
{
    [Fact]
    public void ClientConfig_SlotIndicatorsEnabled()
    {
        var cfg = new SeraphQoLClientConfig();

        Assert.True(cfg.EnableSlotIndicators);
    }

    [Fact]
    public void ClientConfig_AnimalIndicatorDefaults()
    {
        var cfg = new SeraphQoLClientConfig();

        Assert.True(cfg.EnableAnimalSexIndicators);
        Assert.False(cfg.AnimalIndicatorIncludeWild);
        Assert.Equal(12, cfg.AnimalIndicatorRange);
        Assert.Equal(0.90, cfg.AnimalIndicatorOpacity, 3);
        Assert.Equal(1.0, cfg.AnimalIndicatorScale, 3);
    }

    [Fact]
    public void ClientConfig_Normalize_ClampsAnimalRangeOpacityAndScale()
    {
        var cfg = new SeraphQoLClientConfig
        {
            AnimalIndicatorRange = 999,
            AnimalIndicatorOpacity = 5.0,
            AnimalIndicatorScale = 0.05
        };

        cfg.Normalize();

        Assert.Equal(SeraphQoLClientConfig.MaxAnimalIndicatorRange, cfg.AnimalIndicatorRange);
        Assert.Equal(SeraphQoLClientConfig.MaxAnimalIndicatorOpacity, cfg.AnimalIndicatorOpacity);
        Assert.Equal(SeraphQoLClientConfig.MinAnimalIndicatorScale, cfg.AnimalIndicatorScale);
    }

    [Fact]
    public void ClientConfig_HealthBarDefaults()
    {
        var cfg = new SeraphQoLClientConfig();

        Assert.True(cfg.EnableEntityHealthBars);
        Assert.True(cfg.HealthBarShowHostiles);
        Assert.True(cfg.HealthBarShowPassiveFauna);
        Assert.False(cfg.HealthBarShowTradersAndNpcs);
        Assert.False(cfg.HealthBarShowPlayers);
        Assert.False(cfg.HealthBarOnlyWhenDamaged);
        Assert.False(cfg.HealthBarRequireSneak);
        Assert.False(cfg.HealthBarAlwaysShow);
        Assert.Equal(2.5, cfg.HealthBarLingerSeconds, 3);
        Assert.Equal(18, cfg.HealthBarRange);
    }

    [Fact]
    public void ClientConfig_Normalize_ClampsHealthBarLingerTime()
    {
        var cfg = new SeraphQoLClientConfig
        {
            HealthBarLingerSeconds = 99.0
        };

        cfg.Normalize();

        Assert.Equal(SeraphQoLClientConfig.MaxHealthBarLingerSeconds, cfg.HealthBarLingerSeconds, 3);
    }

    [Fact]
    public void ClientConfig_ResourceParticleDefaults()
    {
        var cfg = new SeraphQoLClientConfig();

        Assert.True(cfg.EnableResourceParticles);
        Assert.True(cfg.HighlightRuinedChestParticles);
        Assert.True(cfg.HighlightCrackedVesselParticles);
        Assert.False(cfg.HighlightBonySoilParticles);
    }
}
