using Vintagestory.API.Common;
using Vintagestory.API.MathTools;
using Xunit;
using static Comerciantes.Tests.PriceFixture;

namespace Comerciantes.Tests;

public sealed class SaleCapTests
{
    [Fact]
    public void EvaluateSellSlot_UnitsCap_StopsAtMaxUnits()
    {
        var caps = new SaturationCapRegistry();
        caps.ApplyConfigCaps(new Dictionary<string, SaturationCapOverride>(StringComparer.OrdinalIgnoreCase)
        {
            ["game:ingot-gold"] = new SaturationCapOverride { MaxUnits = 8, MaxVolumeGev = 0 }
        });
        (PriceCalculator calc, _) = CreateCalculator(caps: caps);
        var config = new ComerciantesConfig
        {
            EconomyMode = EconomyMode.Balanced,
            SaturationScope = SaturationScope.LocalOnly,
            SaturationS50 = 10.0,
            SaturationCurvePower = 1.0,
            SaturationMinFloor = 1.0
        };
        var pos = new BlockPos(0, 100, 0);
        var gold = new TestItem("game:ingot-gold", maxStackSize: 64); // base 4.0, commodities affinity 1.0

        SellSlotValuationEntry entry = calc.EvaluateSellSlot(
            0, new ItemStack(gold, 64), 1, "commodities", pos, 1.0,
            new HashSet<string>(), new Dictionary<string, double>(), config);

        Assert.True(entry.IsTradeable);
        Assert.True(entry.IsUnitCapped);
        Assert.False(entry.IsVolumeCapped);
        Assert.Equal(8, entry.ConsumedUnits);
        Assert.Equal(32, entry.TotalPayoutGears);
        Assert.Equal(8, entry.SaturationUnits);
        Assert.Equal(8, entry.MaxUnits);
        Assert.Equal(0.0, entry.VolumeCapGev, 4);
    }

    [Fact]
    public void EvaluateSellSlot_VolumeCap_UsesExplicitGevAndAllowsOneExtraLot()
    {
        var caps = new SaturationCapRegistry();
        caps.ApplyConfigCaps(new Dictionary<string, SaturationCapOverride>(StringComparer.OrdinalIgnoreCase)
        {
            ["game:ingot-gold"] = new SaturationCapOverride { MaxUnits = 8, MaxVolumeGev = 18 }
        });
        (PriceCalculator calc, _) = CreateCalculator(caps: caps);
        var config = new ComerciantesConfig
        {
            EconomyMode = EconomyMode.Balanced,
            SaturationScope = SaturationScope.LocalOnly,
            SaturationS50 = 10.0,
            SaturationCurvePower = 1.0,
            SaturationMinFloor = 1.0
        };
        var pos = new BlockPos(0, 100, 0);
        var gold = new TestItem("game:ingot-gold", maxStackSize: 64);

        SellSlotValuationEntry entry = calc.EvaluateSellSlot(
            0, new ItemStack(gold, 64), 1, "commodities", pos, 1.0,
            new HashSet<string>(), new Dictionary<string, double>(), config);

        Assert.True(entry.IsTradeable);
        Assert.True(entry.IsVolumeCapped);
        Assert.False(entry.IsUnitCapped);
        Assert.Equal(5, entry.ConsumedUnits);
        Assert.Equal(20, entry.TotalPayoutGears);
        Assert.Equal(18.0, entry.VolumeCapGev, 4);
        Assert.Equal(20.0, entry.SaturationVolumeGev, 4);
    }

    [Fact]
    public void EvaluateSellSlot_AutoGevUsesBaseValueUnitsAndSellMultiplier()
    {
        (PriceCalculator calc, _) = CreateCalculator();
        var config = new ComerciantesConfig
        {
            EconomyMode = EconomyMode.Stingy, // sell x0.75
            SaturationScope = SaturationScope.LocalOnly,
            SaturationS50 = 10.0,
            SaturationCurvePower = 1.0,
            SaturationMinFloor = 1.0,
            SaturationMaxUnits = 8
        };
        var pos = new BlockPos(0, 100, 0);
        var gold = new TestItem("game:ingot-gold", maxStackSize: 64); // base 4.0

        SellSlotValuationEntry entry = calc.EvaluateSellSlot(
            0, new ItemStack(gold, 64), 1, "commodities", pos, 1.0,
            new HashSet<string>(), new Dictionary<string, double>(), config);

        // Auto GEV = 4 * 8 * 0.75 = 24; 6 units reach it before the 8-unit cap.
        Assert.True(entry.IsTradeable);
        Assert.True(entry.IsVolumeCapped);
        Assert.False(entry.IsUnitCapped);
        Assert.Equal(6, entry.ConsumedUnits);
        Assert.Equal(24.0, entry.VolumeCapGev, 4);
        Assert.Equal(24.0, entry.SaturationVolumeGev, 4);
        Assert.Equal(18, entry.TotalPayoutGears); // 24 base * 0.75
    }

    [Fact]
    public void EvaluateSellSlot_UnitCap_AllowsOneExtraLotWhenCrossing()
    {
        var caps = new SaturationCapRegistry();
        caps.ApplyConfigCaps(new Dictionary<string, SaturationCapOverride>(StringComparer.OrdinalIgnoreCase)
        {
            ["game:leather-normal-plain"] = new SaturationCapOverride { MaxUnits = 2, MaxVolumeGev = 0 }
        });
        (PriceCalculator calc, _) = CreateCalculator(caps: caps);
        var config = new ComerciantesConfig
        {
            EconomyMode = EconomyMode.Balanced,
            SaturationScope = SaturationScope.LocalOnly,
            SaturationS50 = 10.0,
            SaturationCurvePower = 1.0,
            SaturationMinFloor = 1.0
        };
        var pos = new BlockPos(0, 100, 0);
        var leather = new TestItem("game:leather-normal-plain", maxStackSize: 64);

        SellSlotValuationEntry entry = calc.EvaluateSellSlot(
            0, new ItemStack(leather, 12), 1, "commodities", pos, 1.0,
            new HashSet<string>(), new Dictionary<string, double>(), config);

        Assert.True(entry.IsTradeable);
        Assert.True(entry.IsUnitCapped);
        Assert.Equal(4, entry.ConsumedUnits);
        Assert.Equal(4, entry.SaturationUnits);
        Assert.Equal(2, entry.MaxUnits);
    }
}
