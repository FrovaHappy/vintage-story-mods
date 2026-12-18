using Vintagestory.API.Common;
using Vintagestory.API.MathTools;
using Xunit;
using static Comerciantes.Tests.PriceFixture;

namespace Comerciantes.Tests;

public sealed class LotSizeTests
{
    [Fact]
    public void Evaluate_LowValueStackable_ComputesLotSize()
    {
        (PriceCalculator calc, _) = CreateCalculator();
        var config = new ComerciantesConfig { EconomyMode = EconomyMode.Balanced };
        var clay = new TestItem("game:clay-blue", maxStackSize: 64); // base=0.015625 (artisan_raw)

        // survivalgoods has artisan_raw=1.0 -> 0.015625 -> 64u = 1 gear
        ItemValuationResult neutralRes = calc.Evaluate(
            new ItemStack(clay, 1),
            traderEntityId: 1,
            traderArchetype: "survivalgoods",
            traderPos: new BlockPos(0, 100, 0),
            currentTotalDays: 1.0,
            dailyWantedCodes: new HashSet<string>(),
            traderSellingPrices: new Dictionary<string, double>(),
            config);

        Assert.True(neutralRes.IsTradeable);
        Assert.Equal(64, neutralRes.MinLotSize);
        Assert.Equal(1, neutralRes.LotGearPayout);

        // commodities has artisan_raw=1.15 -> 0.015625 * 1.15 = 0.01796875 -> Ceil(55.65) = 56u = 1 gear
        ItemValuationResult affRes = calc.Evaluate(
            new ItemStack(clay, 1),
            traderEntityId: 1,
            traderArchetype: "commodities",
            traderPos: new BlockPos(0, 100, 0),
            currentTotalDays: 1.0,
            dailyWantedCodes: new HashSet<string>(),
            traderSellingPrices: new Dictionary<string, double>(),
            config);

        Assert.True(affRes.IsTradeable);
        Assert.Equal(56, affRes.MinLotSize);
        Assert.Equal(1, affRes.LotGearPayout);
    }

    [Fact]
    public void Evaluate_LotExceedingMaxStackSize_IsUntradeable()
    {
        (PriceCalculator calc, WorldSaturationRegistry sat) = CreateCalculator();
        var config = new ComerciantesConfig
        {
            EconomyMode = EconomyMode.Balanced,
            SaturationScope = SaturationScope.LocalOnly,
            SaturationS50 = 0.01,
            SaturationCurvePower = 1.0,
            SaturationMinFloor = 0.01,
            SaturationMaxUnits = 0
        };
        var pos = new BlockPos(0, 100, 0);
        var clay = new TestItem("game:clay-blue", maxStackSize: 64);
        sat.RecordSale(1, pos, 1.0, "game:clay-blue", 1000.0, config);

        ItemValuationResult res = calc.Evaluate(
            new ItemStack(clay, 1),
            traderEntityId: 1,
            traderArchetype: "commodities",
            traderPos: pos,
            currentTotalDays: 1.0,
            dailyWantedCodes: new HashSet<string>(),
            traderSellingPrices: new Dictionary<string, double>(),
            config);

        Assert.False(res.IsTradeable);
    }

    [Fact]
    public void Evaluate_StandardizedLotSizes_MinimumFourAndMultiplesOfFour()
    {
        (PriceCalculator calc, _) = CreateCalculator();
        var config = new ComerciantesConfig { EconomyMode = EconomyMode.Balanced };

        // 0.50/u -> standardized minimum 4x for 2 gears
        var leather = new TestItem("game:leather-normal-plain", maxStackSize: 64);
        ItemValuationResult leatherRes = calc.Evaluate(
            new ItemStack(leather, 1),
            1,
            "commodities",
            new BlockPos(0, 100, 0),
            1.0,
            new HashSet<string>(),
            new Dictionary<string, double>(),
            config);

        Assert.True(leatherRes.IsTradeable);
        Assert.Equal(4, leatherRes.MinLotSize);
        Assert.Equal(2, leatherRes.LotGearPayout);

        // 0.50 * 0.70 (buildmaterials affinity for leather) = 0.35 -> 4x for 1 gear
        ItemValuationResult lowAffLeather = calc.Evaluate(
            new ItemStack(leather, 1),
            1,
            "buildmaterials",
            new BlockPos(0, 100, 0),
            1.0,
            new HashSet<string>(),
            new Dictionary<string, double>(),
            config);

        Assert.True(lowAffLeather.IsTradeable);
        Assert.Equal(4, lowAffLeather.MinLotSize);
        Assert.Equal(1, lowAffLeather.LotGearPayout);
    }

    [Fact]
    public void Evaluate_FeathersProgressionAndBlocksPastMaxStackLimit()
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
        var feather = new TestItem("game:feather", maxStackSize: 64); // 0.0625 -> 16x = 1 gear

        ItemValuationResult baseRes = calc.Evaluate(
            new ItemStack(feather, 1), 1, "commodities", pos, 1.0,
            new HashSet<string>(), new Dictionary<string, double>(), config);
        Assert.True(baseRes.IsTradeable);
        Assert.Equal(16, baseRes.MinLotSize);
        Assert.Equal(1, baseRes.LotGearPayout);

        // S = 5.0 -> satMod = 1/(1+0.5) = 0.6667 -> unitPrice = 0.04167 -> 24x = 1 gear
        sat.RecordSale(1, pos, 1.0, "game:feather", 5.0, config);
        ItemValuationResult midSatRes = calc.Evaluate(
            new ItemStack(feather, 1), 1, "commodities", pos, 1.0,
            new HashSet<string>(), new Dictionary<string, double>(), config);
        Assert.True(midSatRes.IsTradeable);
        Assert.Equal(24, midSatRes.MinLotSize);
        Assert.Equal(1, midSatRes.LotGearPayout);

        // S = 30.0 -> satMod = 1/(1+3) = 0.25 -> unitPrice = 0.015625 -> 64x = 1 gear
        sat.RecordSale(1, pos, 1.0, "game:feather", 25.0, config);
        ItemValuationResult capSatRes = calc.Evaluate(
            new ItemStack(feather, 1), 1, "commodities", pos, 1.0,
            new HashSet<string>(), new Dictionary<string, double>(), config);
        Assert.True(capSatRes.IsTradeable);
        Assert.Equal(64, capSatRes.MinLotSize);
        Assert.Equal(1, capSatRes.LotGearPayout);

        // S = 40.0 -> satMod = 0.20 -> unitPrice = 0.0125 -> needs 80 > 64 -> blocked
        sat.RecordSale(1, pos, 1.0, "game:feather", 10.0, config);
        ItemValuationResult blockedRes = calc.Evaluate(
            new ItemStack(feather, 1), 1, "commodities", pos, 1.0,
            new HashSet<string>(), new Dictionary<string, double>(), config);
        Assert.False(blockedRes.IsTradeable);
    }

    [Fact]
    public void Evaluate_RespectsStackCap16ForLimitedItemsAnd64ForOversizedStacks()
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

        // Quicklime = 0.0625 (16x) but limited to MaxStackSize = 16
        var limited16 = new TestItem("game:quicklime", maxStackSize: 16);
        ItemValuationResult ok16 = calc.Evaluate(
            new ItemStack(limited16, 1), 1, "commodities", pos, 1.0,
            new HashSet<string>(), new Dictionary<string, double>(), config);
        Assert.True(ok16.IsTradeable);
        Assert.Equal(16, ok16.MinLotSize);

        // Slight saturation pushes required lot to 20 > 16 -> blocked
        sat.RecordSale(1, pos, 1.0, "game:quicklime", 2.0, config);
        ItemValuationResult blocked16 = calc.Evaluate(
            new ItemStack(limited16, 1), 1, "commodities", pos, 1.0,
            new HashSet<string>(), new Dictionary<string, double>(), config);
        Assert.False(blocked16.IsTradeable);

        // Oversized stack item (MaxStackSize = 128) requiring > 64 is still capped at 64 -> blocked
        var oversized = new TestItem("game:feather", maxStackSize: 128);
        sat.RecordSale(1, pos, 1.0, "game:feather", 40.0, config);
        ItemValuationResult blocked64 = calc.Evaluate(
            new ItemStack(oversized, 1), 1, "commodities", pos, 1.0,
            new HashSet<string>(), new Dictionary<string, double>(), config);
        Assert.False(blocked64.IsTradeable);
    }

    [Fact]
    public void EvaluateSellSlot_FeathersConsumeExactMultipleOfFourLotsUntilBlocked()
    {
        (PriceCalculator calc, _) = CreateCalculator();
        var config = new ComerciantesConfig
        {
            EconomyMode = EconomyMode.Balanced,
            SaturationScope = SaturationScope.LocalOnly,
            SaturationS50 = 1.5, // tight S50 so progressive lot steps are visible inside one 64-stack
            SaturationCurvePower = 1.0,
            SaturationMinFloor = 0.20,
            SaturationMaxUnits = 0
        };
        var pos = new BlockPos(0, 100, 0);
        var feather = new TestItem("game:feather", maxStackSize: 64);

        SellSlotValuationEntry entry = calc.EvaluateSellSlot(
            0, new ItemStack(feather, 64), 1, "commodities", pos, 1.0,
            new HashSet<string>(), new Dictionary<string, double>(), config);

        Assert.True(entry.IsTradeable);
        Assert.Equal(16, entry.CurrentLotSize);
        Assert.InRange(entry.TotalPayoutGears, 1, 3);
        Assert.Equal(0, entry.ConsumedUnits % 4);
        Assert.InRange(entry.ConsumedUnits, 16, 64);
    }
}
