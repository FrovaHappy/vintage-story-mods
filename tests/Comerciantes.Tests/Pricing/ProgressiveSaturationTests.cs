using Vintagestory.API.Common;
using Vintagestory.API.MathTools;
using Xunit;
using static Comerciantes.Tests.PriceFixture;

namespace Comerciantes.Tests;

public sealed class ProgressiveSaturationTests
{
    [Fact]
    public void EvaluateSellSlot_ComputesPartialAndProgressiveSaturationAcrossSlots()
    {
        (PriceCalculator calc, _) = CreateCalculator();
        var config = new ComerciantesConfig
        {
            EconomyMode = EconomyMode.Balanced,
            SaturationS50 = 10.0,
            SaturationCurvePower = 1.0,
            SaturationMinFloor = 0.20,
            SaturationMaxUnits = 0
        };

        var leather = new TestItem("game:leather-normal-plain", maxStackSize: 64); // base=0.5, commodities=1.0 -> 2u = 1 gear
        var simulatedGev = new Dictionary<string, double>(StringComparer.OrdinalIgnoreCase);

        // 1..3 units is below standardized 4u lot -> 0 payout, 0 consumed
        SellSlotValuationEntry partial = calc.EvaluateSellSlot(
            0,
            new ItemStack(leather, 3),
            1,
            "commodities",
            new BlockPos(0, 100, 0),
            1.0,
            new HashSet<string>(),
            new Dictionary<string, double>(),
            config,
            1.0,
            simulatedGev);

        Assert.True(partial.IsTradeable);
        Assert.Equal(0, partial.TotalPayoutGears);
        Assert.Equal(0, partial.ConsumedUnits);
        Assert.Equal(4, partial.CurrentLotSize);
        Assert.Equal(2, partial.LotGearPayout);

        // Large stack in slot 1 saturates progressively so payout < unsaturated 32 gears
        SellSlotValuationEntry slot1 = calc.EvaluateSellSlot(
            1,
            new ItemStack(leather, 64),
            1,
            "commodities",
            new BlockPos(0, 100, 0),
            1.0,
            new HashSet<string>(),
            new Dictionary<string, double>(),
            config,
            1.0,
            simulatedGev);

        Assert.True(slot1.IsTradeable);
        Assert.InRange(slot1.TotalPayoutGears, 1, 31);
        Assert.True(slot1.ConsumedUnits > 0);
        Assert.True(simulatedGev["game:leather-normal-plain"] > 0);

        // Second identical stack in slot 2 pays strictly less than slot 1 due to simulatedGev
        SellSlotValuationEntry slot2 = calc.EvaluateSellSlot(
            2,
            new ItemStack(leather, 64),
            1,
            "commodities",
            new BlockPos(0, 100, 0),
            1.0,
            new HashSet<string>(),
            new Dictionary<string, double>(),
            config,
            1.0,
            simulatedGev);

        Assert.True(slot2.TotalPayoutGears < slot1.TotalPayoutGears);
    }

    [Fact]
    public void EvaluateSellSlot_DistinguishesOverstockedFromIntrinsicNoValueAndTracksConsumedLots()
    {
        (PriceCalculator calc, WorldSaturationRegistry sat) = CreateCalculator();
        var config = new ComerciantesConfig
        {
            EconomyMode = EconomyMode.Balanced,
            SaturationScope = SaturationScope.LocalOnly,
            SaturationS50 = 10.0,
            SaturationCurvePower = 1.0,
            SaturationMinFloor = 0.20,
            SaturationMaxUnits = 0
        };
        var pos = new BlockPos(0, 100, 0);

        // 12 leather (4x3) with S50=10.0: Lot 1 pays 2 gears, Lots 2 & 3 pay 1 gear each -> 4 gears
        var leather = new TestItem("game:leather-normal-plain", maxStackSize: 64);
        SellSlotValuationEntry leatherEntry = calc.EvaluateSellSlot(
            0, new ItemStack(leather, 12), 1, "commodities", pos, 1.0,
            new HashSet<string>(), new Dictionary<string, double>(), config);
        Assert.True(leatherEntry.IsTradeable);
        Assert.Equal(4, leatherEntry.CurrentLotSize);
        Assert.Equal(3, leatherEntry.ConsumedLots);
        Assert.Equal(4, leatherEntry.TotalPayoutGears);

        // Blacklisted dirt -> IsTradeable=false, IsOverstocked=false ("Sin Valor")
        var dirt = new TestBlock("game:soil-medium-none");
        SellSlotValuationEntry dirtEntry = calc.EvaluateSellSlot(
            1, new ItemStack(dirt, 16), 1, "commodities", pos, 1.0,
            new HashSet<string>(), new Dictionary<string, double>(), config);
        Assert.False(dirtEntry.IsTradeable);
        Assert.False(dirtEntry.IsOverstocked);

        // Over-saturated feather -> IsTradeable=false, IsOverstocked=true ("Sobre Stock")
        var feather = new TestItem("game:feather", maxStackSize: 64);
        sat.RecordSale(1, pos, 1.0, "game:feather", 40.0, config);
        SellSlotValuationEntry overFeather = calc.EvaluateSellSlot(
            2, new ItemStack(feather, 64), 1, "commodities", pos, 1.0,
            new HashSet<string>(), new Dictionary<string, double>(), config);
        Assert.False(overFeather.IsTradeable);
        Assert.True(overFeather.IsOverstocked);
    }

    [Fact]
    public void Evaluate_Tier3ToolWithMaxSaturation_FallsBelowFloorAndBecomesUntradeable()
    {
        (PriceCalculator calc, WorldSaturationRegistry sat) = CreateCalculator();
        var config = new ComerciantesConfig { SaturationMaxUnits = 0 }; // isolate the price curve from the volume cap
        var pos = new BlockPos(0, 100, 0);

        // game:axe-felling-tinbronze has base value 4.0, maxStackSize = 1
        // In "buildmaterials" trader (affinity 1.15):
        // Fresh price: 4.0 * 1.15 = 4.6 -> 5 gears
        var tinAxe = new TestItem("game:axe-felling-tinbronze", maxStackSize: 1);
        ItemValuationResult fresh = calc.Evaluate(
            new ItemStack(tinAxe, 1), 1, "buildmaterials", pos, 1.0,
            new HashSet<string>(), new Dictionary<string, double>(), config);
        Assert.True(fresh.IsTradeable);
        Assert.Equal(5, fresh.LotGearPayout);

        // Heavily saturate this trader with tinbronze axes (500 GEV)
        sat.RecordSale(1, pos, 1.0, "game:axe-felling-tinbronze", 500.0, config);

        // At min floor 0.10: unit price = 4.0 * 1.15 * 0.10 = 0.46 < 0.50
        // Because maxStackSize is 1 and unitPrice < 0.50, TryComputeStandardizedLot returns false (untradeable).
        ItemValuationResult saturated = calc.Evaluate(
            new ItemStack(tinAxe, 1), 1, "buildmaterials", pos, 1.0,
            new HashSet<string>(), new Dictionary<string, double>(), config);
        Assert.False(saturated.IsTradeable);
        Assert.Equal(0, saturated.LotGearPayout);

        // Also test a base 3.0 tool (game:pickaxe-copper, maxStackSize: 1) even in high affinity "survivalgoods" (1.35)
        // Unit price = 3.0 * 1.35 * 0.10 = 0.405 < 0.50 -> untradeable
        var copperPick = new TestItem("game:pickaxe-copper", maxStackSize: 1);
        sat.RecordSale(1, pos, 1.0, "game:pickaxe-copper", 500.0, config);
        ItemValuationResult saturatedPick = calc.Evaluate(
            new ItemStack(copperPick, 1), 1, "survivalgoods", pos, 1.0,
            new HashSet<string>(), new Dictionary<string, double>(), config);
        Assert.False(saturatedPick.IsTradeable);
        Assert.Equal(0, saturatedPick.LotGearPayout);
    }

    [Fact]
    public void Evaluate_SaturationGroups_SharePriceSaturationAcrossItems()
    {
        var groups = new SaturationGroupRegistry();
        groups.ApplyConfigGroups(new Dictionary<string, List<string>>(StringComparer.OrdinalIgnoreCase)
        {
            ["ingots"] = ["game:ingot-*"]
        });
        (PriceCalculator calc, WorldSaturationRegistry sat) = CreateCalculator(groups);
        var config = new ComerciantesConfig
        {
            EconomyMode = EconomyMode.Balanced,
            SaturationScope = SaturationScope.LocalOnly,
            SaturationS50 = 10.0,
            SaturationCurvePower = 1.0,
            SaturationMinFloor = 0.10,
            SaturationMaxUnits = 0
        };
        var pos = new BlockPos(0, 100, 0);
        var gold = new TestItem("game:ingot-gold", maxStackSize: 64);
        var silver = new TestItem("game:ingot-silver", maxStackSize: 64);

        sat.RecordSale(1, pos, 1.0, "group:ingots", 20.0, config);

        ItemValuationResult goldResult = calc.Evaluate(
            new ItemStack(gold, 1), 1, "commodities", pos, 1.0,
            new HashSet<string>(), new Dictionary<string, double>(), config);
        ItemValuationResult silverResult = calc.Evaluate(
            new ItemStack(silver, 1), 1, "commodities", pos, 1.0,
            new HashSet<string>(), new Dictionary<string, double>(), config);

        Assert.True(goldResult.SaturationMod < 1.0);
        Assert.True(silverResult.SaturationMod < 1.0);
        Assert.False(goldResult.IsVolumeCapped);
        Assert.False(silverResult.IsVolumeCapped);
    }
}
