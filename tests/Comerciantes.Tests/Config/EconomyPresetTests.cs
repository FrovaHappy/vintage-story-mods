using Newtonsoft.Json;
using Xunit;

namespace Comerciantes.Tests;

public sealed class EconomyPresetTests
{
    [Theory]
    [InlineData(EconomyMode.VeryEasy, .75, 1.35, 2, 2, .90, .10, .30)]
    [InlineData(EconomyMode.Easy, .90, 1.15, 1.5, 1.5, .85, .20, .40)]
    [InlineData(EconomyMode.Normal, 1, 1, 1, 1, .75, .35, .50)]
    [InlineData(EconomyMode.Hard, 1.20, .80, .80, .75, .65, .50, .65)]
    [InlineData(EconomyMode.Extreme, 1.50, .60, .60, .50, .55, .65, .80)]
    public void ProfileCopiesAllParameters(EconomyMode mode, double buy, double sell, double capital,
        double capacity, double ceiling, double influence, double durability)
    {
        var config = new ComerciantesConfig { EnableInstantTrade = true, EconomyMode = mode };
        config.Normalize();
        Assert.Equal(mode, config.EconomyMode);
        Assert.Equal((buy, sell, capital, capacity), (config.BuyPriceMultiplier, config.SellPayoutMultiplier,
            config.CapitalMultiplier, config.CapacityMultiplier));
        Assert.Equal((capacity, ceiling, influence, durability), (config.RecoveryMultiplier,
            config.AntiArbitrageCapFactor, config.SaturationSpilloverFactor, config.MinDurabilityRatio));
        config.CapacityMultiplier += .1;
        config.Normalize();
        Assert.Equal(EconomyMode.Custom, config.EconomyMode);
        Assert.True(config.EnableInstantTrade);
        Assert.Equal(capital, config.CapitalMultiplier);
    }

    [Theory]
    [InlineData("Stingy")]
    [InlineData("Balanced")]
    [InlineData("Businessman")]
    public void RetiredModesCannotBeSelectedAndDefaultToNormal(string name)
    {
        Assert.DoesNotContain(name, Enum.GetNames<EconomyMode>());
        var config = JsonConvert.DeserializeObject<ComerciantesConfig>($"{{\"EconomyMode\":\"{name}\"}}")!;
        Assert.Equal(EconomyMode.Normal, config.EconomyMode);
        Assert.Contains("\"EconomyMode\":\"Normal\"", JsonConvert.SerializeObject(config));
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
        Assert.Equal(5.0, config.BuyPriceMultiplier, 4);
        Assert.Equal(5.0, config.SellPayoutMultiplier, 4);
    }

    [Fact]
    public void PresetSwitch_UpdatesLinkedMultipliers()
    {
        var config = new ComerciantesConfig();

        config.EconomyMode = EconomyMode.Hard;
        Assert.Equal(1.2, config.BuyPriceMultiplier, 4);
        Assert.Equal(0.8, config.SellPayoutMultiplier, 4);

        config.EconomyMode = EconomyMode.Custom;
        Assert.Equal(EconomyMode.Custom, config.EconomyMode);
        Assert.Equal(1.2, config.BuyPriceMultiplier, 4);
        Assert.Equal(0.8, config.SellPayoutMultiplier, 4);
    }

    [Fact]
    public void Deserialize_ManualMultipliers_AreRespected()
    {
        ComerciantesConfig? config = JsonConvert.DeserializeObject<ComerciantesConfig>(
            """{"EconomyMode":"Balanced","BuyPriceMultiplier":5.0,"SellPayoutMultiplier":5.0}""");

        Assert.NotNull(config);
        config.Normalize();
        Assert.Equal(5.0, config.BuyPriceMultiplier, 4);
        Assert.Equal(5.0, config.SellPayoutMultiplier, 4);
        Assert.Equal(EconomyMode.Custom, config.EconomyMode);
    }
}
