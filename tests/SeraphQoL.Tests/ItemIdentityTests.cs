using SeraphQoL.Inventory;
using Xunit;

namespace SeraphQoL.Tests;

public class ItemIdentityTests
{
    private static readonly ItemIdentity CopperLantern =
        new(301, "block", "game:lantern-small-up", "Copper Lantern");

    private static readonly ItemIdentity BrassLantern =
        new(301, "block", "game:lantern-small-up", "Brass Lantern");

    [Fact]
    public void ItemIdentity_WithDifferentDisplayName_IsNotEqual()
    {
        Assert.NotEqual(CopperLantern, BrassLantern);
    }

    [Fact]
    public void ItemIdentity_WithSameDisplayName_IsEqual()
    {
        var sameLantern = new ItemIdentity(301, "block", "game:lantern-small-up", "Copper Lantern");

        Assert.Equal(CopperLantern, sameLantern);
    }

    [Fact]
    public void Reconcile_WhenLanternVariantsShareCodeButDifferInDisplayName_TreatsThemAsDistinct()
    {
        var reconciler = new ItemActivityReconciler();
        var previous = new Dictionary<string, int> { ["hotbar:0"] = 1 };
        var previousItems = new Dictionary<string, ItemIdentity> { ["hotbar:0"] = CopperLantern };
        var current = new Dictionary<string, int> { ["hotbar:0"] = 1 };
        var currentItems = new Dictionary<string, ItemIdentity> { ["hotbar:0"] = BrassLantern };

        var deltas = reconciler.ComputeDeltas(previous, previousItems, current, currentItems, isExternalContainerOpen: false);

        Assert.Equal(2, deltas.Count);
        Assert.Contains(deltas, delta =>
            delta.Item == CopperLantern &&
            delta.QuantityDelta == 1 &&
            delta.ActivityType == ItemActivityType.Dropped);
        Assert.Contains(deltas, delta =>
            delta.Item == BrassLantern &&
            delta.QuantityDelta == 1 &&
            delta.ActivityType == ItemActivityType.PickedUp);
    }
}
