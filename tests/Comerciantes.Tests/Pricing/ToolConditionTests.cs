using Vintagestory.API.Common;
using Vintagestory.API.MathTools;
using Xunit;
using static Comerciantes.Tests.PriceFixture;

namespace Comerciantes.Tests;

public sealed class ToolConditionTests
{
    [Fact]
    public void Evaluate_DamagedToolBelowThreshold_IsUntradeable()
    {
        (PriceCalculator calc, _) = CreateCalculator();
        var config = new ComerciantesConfig { MinDurabilityRatio = 0.25 };
        var pick = new TestItem("game:pickaxe-tinbronze", maxStackSize: 1, maxDurability: 100, remainingDurability: 10);

        ItemValuationResult res = calc.Evaluate(
            new ItemStack(pick, 1),
            1,
            "treasurehunter",
            new BlockPos(0, 100, 0),
            1.0,
            new HashSet<string>(),
            new Dictionary<string, double>(),
            config);

        Assert.False(res.IsTradeable);
    }

    [Fact]
    public void EvaluateSellSlot_NonStackable_HandlesTradeableAndUntradeableItems()
    {
        (PriceCalculator calc, _) = CreateCalculator();
        var config = new ComerciantesConfig { EconomyMode = EconomyMode.Balanced, MinDurabilityRatio = 0.15 };

        var pick = new TestItem("game:pickaxe-iron", maxStackSize: 1, maxDurability: 100, remainingDurability: 100);
        SellSlotValuationEntry valid = calc.EvaluateSellSlot(
            0,
            new ItemStack(pick, 1),
            1,
            "treasurehunter", // 1.35x -> 7.0 * 1.35 = 9.45 -> 9 gears
            new BlockPos(0, 100, 0),
            1.0,
            new HashSet<string>(),
            new Dictionary<string, double>(),
            config);

        Assert.True(valid.IsTradeable);
        Assert.Equal(1, valid.ConsumedUnits);
        Assert.Equal(9, valid.TotalPayoutGears);

        var brokenPick = new TestItem("game:pickaxe-iron", maxStackSize: 1, maxDurability: 100, remainingDurability: 5);
        SellSlotValuationEntry invalid = calc.EvaluateSellSlot(
            0,
            new ItemStack(brokenPick, 1),
            1,
            "treasurehunter",
            new BlockPos(0, 100, 0),
            1.0,
            new HashSet<string>(),
            new Dictionary<string, double>(),
            config);

        Assert.False(invalid.IsTradeable);
        Assert.Equal(0, invalid.TotalPayoutGears);
    }
}
