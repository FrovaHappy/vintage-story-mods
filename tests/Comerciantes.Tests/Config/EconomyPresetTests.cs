using Newtonsoft.Json;
using Xunit;

namespace Comerciantes.Tests;

public sealed class EconomyPresetTests
{
    [Theory]
    [InlineData(EconomyMode.Stingy, 1.25, 0.75)]
    [InlineData(EconomyMode.Balanced, 1.00, 1.00)]
    [InlineData(EconomyMode.Businessman, 1.00, 1.20)]
    public void EconomyModeMultipliers_MatchExpectedBalance(EconomyMode mode, double expectedBuy, double expectedSell)
    {
        var config = new ComerciantesConfig { EconomyMode = mode };

        Assert.Equal(expectedBuy, config.GetBuyPriceMultiplier(), 4);
        Assert.Equal(expectedSell, config.GetSellPayoutMultiplier(), 4);
    }

    [Fact]
    public void CustomPreset_PreservesManualMultipliersAndDetectsCustom()
    {
        var config = new ComerciantesConfig
        {
            BuyPriceMultiplier = 5.0,
            SellPayoutMultiplier = 5.0
        };

        config.Normalize();

        Assert.Equal(EconomyMode.Custom, config.EconomyMode);
        Assert.Equal(5.0, config.GetBuyPriceMultiplier(), 4);
        Assert.Equal(5.0, config.GetSellPayoutMultiplier(), 4);
    }

    [Fact]
    public void PresetSwitch_UpdatesLinkedMultipliers()
    {
        var config = new ComerciantesConfig();

        config.EconomyMode = EconomyMode.Stingy;
        Assert.Equal(1.25, config.GetBuyPriceMultiplier(), 4);
        Assert.Equal(0.75, config.GetSellPayoutMultiplier(), 4);

        config.EconomyMode = EconomyMode.Custom;
        Assert.Equal(EconomyMode.Custom, config.EconomyMode);
        Assert.Equal(1.25, config.GetBuyPriceMultiplier(), 4);
        Assert.Equal(0.75, config.GetSellPayoutMultiplier(), 4);
    }

    [Fact]
    public void Deserialize_OldPresetConfig_SeedsNewMultipliers()
    {
        ComerciantesConfig? config = JsonConvert.DeserializeObject<ComerciantesConfig>(
            """{"EconomyMode":"Businessman"}""");

        Assert.NotNull(config);
        Assert.Equal(1.0, config.GetBuyPriceMultiplier(), 4);
        Assert.Equal(1.2, config.GetSellPayoutMultiplier(), 4);
    }

    [Fact]
    public void Deserialize_ManualMultipliers_AreRespected()
    {
        ComerciantesConfig? config = JsonConvert.DeserializeObject<ComerciantesConfig>(
            """{"EconomyMode":"Balanced","BuyPriceMultiplier":5.0,"SellPayoutMultiplier":5.0}""");

        Assert.NotNull(config);
        config.Normalize();
        Assert.Equal(5.0, config.GetBuyPriceMultiplier(), 4);
        Assert.Equal(5.0, config.GetSellPayoutMultiplier(), 4);
        Assert.Equal(EconomyMode.Custom, config.EconomyMode);
    }
}
