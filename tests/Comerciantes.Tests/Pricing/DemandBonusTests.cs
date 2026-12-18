using Vintagestory.API.Common;
using Vintagestory.API.MathTools;
using Xunit;
using static Comerciantes.Tests.PriceFixture;

namespace Comerciantes.Tests;

public sealed class DemandBonusTests
{
    [Fact]
    public void Evaluate_AppliesDemandBonusAndAntiArbitrageCap()
    {
        (PriceCalculator calc, _) = CreateCalculator();
        var config = new ComerciantesConfig
        {
            EconomyMode = EconomyMode.Balanced,
            AntiArbitrageCapFactor = 0.80
        };
        var goldIngot = new TestItem("game:ingot-gold", maxStackSize: 64); // explicit 4.0, luxuries affinity 1.35 -> 5.4

        ItemValuationResult withDemand = calc.Evaluate(
            new ItemStack(goldIngot, 1),
            1,
            "luxuries",
            new BlockPos(0, 100, 0),
            1.0,
            new HashSet<string> { "game:ingot-gold" },
            new Dictionary<string, double>(),
            config,
            traderDemandMultiplier: 1.5);

        // 4.0 * 1.35 * 1.5 = 8.1 -> rounded 8
        Assert.True(withDemand.IsTradeable);
        Assert.Equal(8, withDemand.LotGearPayout);

        ItemValuationResult capped = calc.Evaluate(
            new ItemStack(goldIngot, 1),
            1,
            "luxuries",
            new BlockPos(0, 100, 0),
            1.0,
            new HashSet<string> { "game:ingot-gold" },
            new Dictionary<string, double> { ["game:ingot-gold"] = 5.0 }, // cap = Floor(5 * 0.80) = 4
            config,
            traderDemandMultiplier: 1.5);

        Assert.True(capped.IsTradeable);
        Assert.Equal(4, capped.LotGearPayout);
    }

    [Fact]
    public void ComputeTraderDemandBonusPct_IsDeterministicAndBounded()
    {
        var config = new ComerciantesConfig { DailyDemandMinPct = 20.0, DailyDemandMaxPct = 50.0 };

        double first = PriceCalculator.ComputeTraderDemandBonusPct(42L, 14.5, config);
        double second = PriceCalculator.ComputeTraderDemandBonusPct(42L, 14.5, config);
        Assert.Equal(first, second);
        Assert.InRange(first, 20.0, 50.0);

        var fixedConfig = new ComerciantesConfig { DailyDemandMinPct = 35.0, DailyDemandMaxPct = 35.0 };
        Assert.Equal(35.0, PriceCalculator.ComputeTraderDemandBonusPct(99L, 7.0, fixedConfig));
    }
}
