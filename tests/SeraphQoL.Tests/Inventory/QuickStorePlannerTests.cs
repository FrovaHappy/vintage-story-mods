using SeraphQoL.Inventory;
using Xunit;

namespace SeraphQoL.Tests;

public sealed class QuickStorePlannerTests
{
    [Fact]
    public void QuickStorePlanner_TransfersOnlyMatchingNonProtectedSlots()
    {
        var source = new[]
        {
            new SortSlotSnapshot(0, "backpack", true, false, false, "game:stone-granite", "Granite", "blocks", 16, 64, false, 1.0, 0),
            new SortSlotSnapshot(1, "backpack", true, true, false, "game:stone-granite", "Granite", "blocks", 16, 64, false, 1.0, 1),
            new SortSlotSnapshot(2, "backpack", true, false, true, "game:charcoal", "Charcoal", "resources", 12, 64, false, 1.0, 2),
            new SortSlotSnapshot(3, "backpack", true, false, false, "game:stick", "Stick", "resources", 8, 64, false, 1.0, 3),
            new SortSlotSnapshot(4, "hotbar", true, false, false, "game:stone-granite", "Granite", "blocks", 4, 64, false, 1.0, 4)
        };

        var destMatchingCodes = new HashSet<string>(StringComparer.OrdinalIgnoreCase)
        {
            "game:stone-granite",
            "game:charcoal"
        };

        IReadOnlyList<int> eligibleWithoutHotbar = QuickStorePlanner.FindEligibleSourceIndices(
            source,
            destMatchingCodes,
            includeHotbar: false);

        // Slot 0 matches and is unprotected; Slot 1 is locked; Slot 2 is favorite; Slot 3 doesn't match; Slot 4 is hotbar
        Assert.Equal([0], eligibleWithoutHotbar);

        IReadOnlyList<int> eligibleWithHotbar = QuickStorePlanner.FindEligibleSourceIndices(
            source,
            destMatchingCodes,
            includeHotbar: true);
        Assert.Equal([0, 4], eligibleWithHotbar);
    }
}
