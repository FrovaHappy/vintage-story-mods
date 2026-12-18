using SeraphQoL.Alloy;
using Xunit;

namespace SeraphQoL.Tests;

public sealed class AlloyFuelPlanTests
{
    [Fact]
    public void CalculateFuelPlan_RejectsColdFuelAndCountsPrewarmAndMeltTime()
    {
        var firewood = new FuelOptionSpec("game:firewood", "Firewood", BurnTemperatureC: 700, BurnDurationSeconds: 24, AvailableCount: 32);
        var charcoal = new FuelOptionSpec("game:charcoal", "Charcoal", BurnTemperatureC: 1300, BurnDurationSeconds: 40, AvailableCount: 16);

        FuelRequirementResult coldResult = AlloyCalculatorLogic.CalculateFuelRequirement(
            firewood,
            currentFurnaceTempC: 20,
            requiredMeltTempC: 1084,
            crucibleStackFactor: 1,
            baseMeltDurationSeconds: 45);

        FuelRequirementResult hotResult = AlloyCalculatorLogic.CalculateFuelRequirement(
            charcoal,
            currentFurnaceTempC: 20,
            requiredMeltTempC: 1084,
            crucibleStackFactor: 1,
            baseMeltDurationSeconds: 45);

        Assert.False(coldResult.ReachesRequiredTemperature);
        Assert.True(coldResult.PiecesNeeded >= 1);
        Assert.True(hotResult.ReachesRequiredTemperature);
        Assert.True(hotResult.PiecesNeeded >= 2);
        Assert.True(hotResult.TotalSecondsNeeded > 45);
    }
}
