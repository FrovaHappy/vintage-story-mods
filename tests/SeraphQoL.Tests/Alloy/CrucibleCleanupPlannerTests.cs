using SeraphQoL.Alloy;
using Xunit;

namespace SeraphQoL.Tests;

public sealed class CrucibleCleanupPlannerTests
{
    [Fact]
    public void CrucibleCleanupPlanner_ExtractsWrongAndExcessNuggetsAndKeepsValidTargetAmount()
    {
        var crucibleSlots = new List<CrucibleSlotItemSnapshot>
        {
            new(0, "game:ingot-copper", 12),
            new(1, "game:ingot-bismuth", 5),
            new(2, "game:ingot-copper", 10),
            new(3, "game:ingot-tin", 2)
        };
        var maxByMetal = new Dictionary<string, int>(StringComparer.OrdinalIgnoreCase)
        {
            ["game:ingot-copper"] = 18,
            ["game:ingot-tin"] = 2
        };

        CrucibleCleanupPlan cleanup = CrucibleCleanupPlanner.PlanExtractions(crucibleSlots, maxByMetal);

        Assert.Equal(2, cleanup.Extractions.Count);
        Assert.Equal((1, 5), cleanup.Extractions[0]); // all 5 bismuth removed
        Assert.Equal((2, 4), cleanup.Extractions[1]); // 12 + 10 copper -> keep 18, extract 4
        Assert.Equal(18, cleanup.KeptItemsByMetal["game:ingot-copper"]);
        Assert.Equal(2, cleanup.KeptItemsByMetal["game:ingot-tin"]);
    }
}
