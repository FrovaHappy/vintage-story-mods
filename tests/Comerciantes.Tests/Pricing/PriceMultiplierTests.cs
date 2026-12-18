using Vintagestory.API.Common;
using Vintagestory.API.MathTools;
using Xunit;
using static Comerciantes.Tests.PriceFixture;

namespace Comerciantes.Tests;

public sealed class PriceMultiplierTests
{
    [Theory]
    [InlineData(10, EconomyMode.Balanced, 10)]
    [InlineData(10, EconomyMode.Stingy, 13)]      // 10 * 1.25 = 12.5 -> AwayFromZero = 13
    [InlineData(10, EconomyMode.Businessman, 10)] // standard buy price; better deals only on selling
    [InlineData(1, EconomyMode.Businessman, 1)]
    public void GetEffectiveBuyPrice_AppliesModeMultiplierAndMinimum(int rawPrice, EconomyMode mode, int expected)
    {
        var config = new ComerciantesConfig { EconomyMode = mode };
        Assert.Equal(expected, PriceCalculator.GetEffectiveBuyPrice(rawPrice, config));
    }

    [Fact]
    public void Evaluate_EconomyModes_CompareStingyBalancedAndBusinessman()
    {
        (PriceCalculator calc, _) = CreateCalculator();
        var goldIngot = new TestItem("game:ingot-gold", maxStackSize: 64); // base=4.0, commodities=1.0
        var pos = new BlockPos(0, 100, 0);

        var stingy = new ComerciantesConfig { EconomyMode = EconomyMode.Stingy };
        var balanced = new ComerciantesConfig { EconomyMode = EconomyMode.Balanced };
        var businessman = new ComerciantesConfig { EconomyMode = EconomyMode.Businessman };

        // Buy price: Stingy expensive, Balanced and Businessman standard
        Assert.Equal(13, PriceCalculator.GetEffectiveBuyPrice(10, stingy));
        Assert.Equal(10, PriceCalculator.GetEffectiveBuyPrice(10, balanced));
        Assert.Equal(10, PriceCalculator.GetEffectiveBuyPrice(10, businessman));

        // Sell payout: Stingy < Balanced < Businessman
        ItemValuationResult stingySell = calc.Evaluate(new ItemStack(goldIngot, 1), 1, "commodities", pos, 1.0, new HashSet<string>(), new Dictionary<string, double>(), stingy);
        ItemValuationResult balancedSell = calc.Evaluate(new ItemStack(goldIngot, 1), 1, "commodities", pos, 1.0, new HashSet<string>(), new Dictionary<string, double>(), balanced);
        ItemValuationResult bizSell = calc.Evaluate(new ItemStack(goldIngot, 1), 1, "commodities", pos, 1.0, new HashSet<string>(), new Dictionary<string, double>(), businessman);

        Assert.Equal(3, stingySell.LotGearPayout);
        Assert.Equal(4, balancedSell.LotGearPayout);
        Assert.Equal(5, bizSell.LotGearPayout);

        // Businessman still respects anti-arbitrage cap (retail=5 * 0.85 = Floor(4.25) = 4)
        ItemValuationResult bizCapped = calc.Evaluate(
            new ItemStack(goldIngot, 1), 1, "commodities", pos, 1.0,
            new HashSet<string>(), new Dictionary<string, double> { ["game:ingot-gold"] = 5.0 }, businessman);
        Assert.Equal(4, bizCapped.LotGearPayout);
    }

    [Fact]
    public void Evaluate_SellMultiplier_IsCappedByEffectiveBuyPrice()
    {
        (PriceCalculator calc, _) = CreateCalculator();
        var pos = new BlockPos(0, 100, 0);
        var gold = new TestItem("game:ingot-gold", maxStackSize: 64);

        var cheapBuy = new ComerciantesConfig
        {
            EconomyMode = EconomyMode.Balanced,
            BuyPriceMultiplier = 1.0,
            SellPayoutMultiplier = 5.0,
            AntiArbitrageCapFactor = 0.85,
            SaturationMaxUnits = 0
        };
        ItemValuationResult capped = calc.Evaluate(
            new ItemStack(gold, 1), 1, "commodities", pos, 1.0,
            new HashSet<string>(),
            new Dictionary<string, double> { ["game:ingot-gold"] = 5.0 },
            cheapBuy);

        // Base payout 4 * 5 = 20; effective buy 5 * 0.85 = 4.25 -> cap 4.
        Assert.Equal(4, capped.LotGearPayout);

        var expensiveBuy = new ComerciantesConfig
        {
            EconomyMode = EconomyMode.Balanced,
            BuyPriceMultiplier = 5.0,
            SellPayoutMultiplier = 5.0,
            AntiArbitrageCapFactor = 0.85,
            SaturationMaxUnits = 0
        };
        ItemValuationResult allowed = calc.Evaluate(
            new ItemStack(gold, 1), 1, "commodities", pos, 1.0,
            new HashSet<string>(),
            new Dictionary<string, double> { ["game:ingot-gold"] = 5.0 },
            expensiveBuy);

        // Base payout 4 * 5 = 20; effective buy 25 * 0.85 = 21.25 -> 20 is allowed.
        Assert.Equal(20, allowed.LotGearPayout);
    }

    [Fact]
    public void EvaluateSellSlot_SellMultiplier_AppliesToTotalSlot()
    {
        (PriceCalculator calc, _) = CreateCalculator();
        var config = new ComerciantesConfig
        {
            EconomyMode = EconomyMode.Balanced,
            SellPayoutMultiplier = 5.0,
            SaturationScope = SaturationScope.LocalOnly,
            SaturationS50 = 10.0,
            SaturationCurvePower = 1.0,
            SaturationMinFloor = 0.20,
            SaturationMaxUnits = 0
        };
        var pos = new BlockPos(0, 100, 0);
        var leather = new TestItem("game:leather-normal-plain", maxStackSize: 64);

        SellSlotValuationEntry entry = calc.EvaluateSellSlot(
            0, new ItemStack(leather, 12), 1, "commodities", pos, 1.0,
            new HashSet<string>(), new Dictionary<string, double>(), config);

        Assert.True(entry.IsTradeable);
        Assert.Equal(12, entry.ConsumedUnits);
        Assert.Equal(20, entry.TotalPayoutGears); // 4 base * 5
    }
}
