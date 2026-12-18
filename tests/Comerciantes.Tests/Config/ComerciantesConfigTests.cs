using Xunit;

namespace Comerciantes.Tests;

public sealed class ComerciantesConfigTests
{
    [Fact]
    public void Defaults_MinDurabilityRatio_IsEightyPercent()
    {
        var config = new ComerciantesConfig();
        Assert.Equal(0.80, config.MinDurabilityRatio, 4);
        Assert.Equal(2, config.SaturationMaxUnits);
        Assert.Equal(3.0, config.SaturationCapWindowDays, 4);
    }

    [Fact]
    public void Normalize_ClampsOutOfRangeAndNonFiniteValues()
    {
        var config = new ComerciantesConfig
        {
            SaturationSpilloverRadius = -5.0,
            SaturationSpilloverFactor = double.NaN,
            SaturationMinFloor = 5.0,
            SaturationS50 = 0.0,
            SaturationCurvePower = double.PositiveInfinity,
            SaturationRecoveryPerDay = -1.0,
            SaturationMaxUnits = 25,
            DailyDemandMinPct = double.NaN,
            DailyDemandMaxPct = 5000.0,
            MinDurabilityRatio = 2.0,
            AntiArbitrageCapFactor = -1.0,
            MaxPhysicalTradeDistance = double.PositiveInfinity,
            ItemValueOverrides = new Dictionary<string, double>(StringComparer.OrdinalIgnoreCase)
            {
                ["game:bad-nan"] = double.NaN,
                ["game:bad-negative"] = -10.0,
                ["game:good"] = 3.5
            }
        };

        config.Normalize();

        Assert.Equal(1.0, config.SaturationSpilloverRadius, 4);
        Assert.Equal(0.35, config.SaturationSpilloverFactor, 4);
        Assert.Equal(1.0, config.SaturationMinFloor, 4);
        Assert.Equal(0.01, config.SaturationS50, 4);
        Assert.Equal(1.6, config.SaturationCurvePower, 4);
        Assert.Equal(0.0, config.SaturationRecoveryPerDay, 4);
        Assert.Equal(20, config.SaturationMaxUnits);
        Assert.Equal(20.0, config.DailyDemandMinPct, 4);
        Assert.Equal(1000.0, config.DailyDemandMaxPct, 4);
        Assert.Equal(1.0, config.MinDurabilityRatio, 4);
        Assert.Equal(0.0, config.AntiArbitrageCapFactor, 4);
        Assert.Equal(6.0, config.MaxPhysicalTradeDistance, 4);
        Assert.False(config.ItemValueOverrides.ContainsKey("game:bad-nan"));
        Assert.Equal(0.0, config.ItemValueOverrides["game:bad-negative"], 4);
        Assert.Equal(3.5, config.ItemValueOverrides["game:good"], 4);
    }

    [Fact]
    public void Normalize_ClampsEconomyValuesAndGroups()
    {
        var config = new ComerciantesConfig
        {
            BuyPriceMultiplier = -1.0,
            SellPayoutMultiplier = 100.0,
            SaturationMaxUnits = -5,
            SaturationCapWindowDays = double.NaN,
            SaturationGroups = new Dictionary<string, List<string>>(StringComparer.OrdinalIgnoreCase)
            {
                [""] = ["game:ignored-*"],
                ["planks"] = [" game:planks-* ", ""]
            },
            SaturationCaps = new Dictionary<string, SaturationCapOverride>(StringComparer.OrdinalIgnoreCase)
            {
                ["bad"] = new SaturationCapOverride { MaxUnits = -1, MaxVolumeGev = double.NaN },
                ["game:good"] = new SaturationCapOverride { MaxUnits = 2, MaxVolumeGev = 40 }
            }
        };

        config.Normalize();

        Assert.Equal(0.1, config.BuyPriceMultiplier, 4);
        Assert.Equal(20.0, config.SellPayoutMultiplier, 4);
        Assert.Equal(0, config.SaturationMaxUnits);
        Assert.Equal(3.0, config.SaturationCapWindowDays, 4);
        Assert.False(config.SaturationGroups.ContainsKey(""));
        Assert.Equal(["game:planks-*"], config.SaturationGroups["planks"]);
        Assert.False(config.SaturationCaps.ContainsKey("bad"));
        Assert.Equal(2, config.SaturationCaps["game:good"].MaxUnits);
        Assert.Equal(40.0, config.SaturationCaps["game:good"].MaxVolumeGev!.Value, 4);
    }
}
