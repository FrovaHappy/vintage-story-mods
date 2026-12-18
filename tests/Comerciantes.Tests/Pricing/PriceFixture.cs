namespace Comerciantes.Tests;

internal static class PriceFixture
{
    internal static (PriceCalculator Calc, WorldSaturationRegistry Sat) CreateCalculator(
        SaturationGroupRegistry? groups = null,
        SaturationCapRegistry? caps = null,
        SaturationCapLedger? capLedger = null)
    {
        var val = new ItemValuationRegistry();
        val.ApplyExplicitConfig(TestRepoPaths.LoadItemValuesFile());

        var aff = new TraderAffinityMatrix();
        aff.Load(TestRepoPaths.LoadTraderAffinitiesFile());

        var sat = new WorldSaturationRegistry();
        return (new PriceCalculator(val, aff, sat, groups, caps, capLedger), sat);
    }
}
