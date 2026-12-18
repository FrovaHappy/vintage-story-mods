using SeraphQoL.Inventory.ItemEvents;
using Xunit;

namespace SeraphQoL.Tests;

public class PossessionTrackerTests
{
    [Fact]
    public void GetTotal_UnknownItem_ReturnsZero()
    {
        var tracker = new PossessionTracker();

        Assert.Equal(0, tracker.GetTotal(ItemEventFixtures.Flint));
    }

    [Fact]
    public void Seed_StoresTotalsPerItemKey()
    {
        var tracker = new PossessionTracker();
        tracker.Seed(new Dictionary<ItemKey, int>
        {
            [ItemEventFixtures.Flint] = 5,
            [ItemEventFixtures.Stick] = 2,
        });

        Assert.Equal(5, tracker.GetTotal(ItemEventFixtures.Flint));
        Assert.Equal(2, tracker.GetTotal(ItemEventFixtures.Stick));
        Assert.Equal(0, tracker.GetTotal(ItemEventFixtures.Shirt));
    }

    [Fact]
    public void Seed_ReplacesPreviousBaseline()
    {
        var tracker = new PossessionTracker();
        tracker.Seed(new Dictionary<ItemKey, int> { [ItemEventFixtures.Flint] = 5 });
        tracker.ResetTo(new Dictionary<ItemKey, int> { [ItemEventFixtures.Flint] = 9 });

        Assert.Equal(9, tracker.GetTotal(ItemEventFixtures.Flint));
    }

    [Fact]
    public void SnapshotTotals_IsCopyUnaffectedByLaterReseed()
    {
        var tracker = new PossessionTracker();
        tracker.Seed(new Dictionary<ItemKey, int> { [ItemEventFixtures.Flint] = 5 });

        IReadOnlyDictionary<ItemKey, int> snapshot = tracker.SnapshotTotals();

        tracker.ResetTo(new Dictionary<ItemKey, int> { [ItemEventFixtures.Flint] = 9 });

        Assert.Equal(5, snapshot[ItemEventFixtures.Flint]);
    }

    [Fact]
    public void Seed_Null_Throws()
    {
        var tracker = new PossessionTracker();

        Assert.Throws<ArgumentNullException>(() => tracker.Seed(null!));
    }

    [Fact]
    public void ApplyDelta_AdjustsTotalsAndDropsNonPositiveEntries()
    {
        var tracker = new PossessionTracker();
        tracker.Seed(new Dictionary<ItemKey, int>
        {
            [ItemEventFixtures.Flint] = 5,
            [ItemEventFixtures.Stick] = 2,
        });

        tracker.ApplyDelta(ItemEventFixtures.Flint, +3);
        tracker.ApplyDelta(ItemEventFixtures.Stick, -2);
        tracker.ApplyDelta(ItemEventFixtures.Shirt, -1);
        tracker.ApplyDelta(new ItemKey("", "", "", ""), 5);

        Assert.Equal(8, tracker.GetTotal(ItemEventFixtures.Flint));
        Assert.Equal(0, tracker.GetTotal(ItemEventFixtures.Stick));
        Assert.Equal(0, tracker.GetTotal(ItemEventFixtures.Shirt));
        Assert.Single(tracker.SnapshotTotals());
    }

    [Fact]
    public void Seed_IgnoresNonPositiveAndInvalidEntries()
    {
        var tracker = new PossessionTracker();
        tracker.Seed(new Dictionary<ItemKey, int>
        {
            [ItemEventFixtures.Flint] = 5,
            [ItemEventFixtures.Stick] = 0,
            [ItemEventFixtures.Shirt] = -3,
            [new ItemKey("", "", "", "")] = 7,
        });

        Assert.Equal(5, tracker.GetTotal(ItemEventFixtures.Flint));
        Assert.Equal(0, tracker.GetTotal(ItemEventFixtures.Stick));
        Assert.Equal(0, tracker.GetTotal(ItemEventFixtures.Shirt));
        Assert.Single(tracker.SnapshotTotals());
    }
}
