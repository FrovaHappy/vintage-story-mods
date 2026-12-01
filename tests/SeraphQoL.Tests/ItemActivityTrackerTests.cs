using SeraphQoL.Inventory;
using Xunit;

namespace SeraphQoL.Tests;

public class ItemActivityTrackerTests
{
    private static readonly ItemIdentity CopperNugget = new(103, "item", "game:nugget-nativecopper");

    [Fact]
    public void RecordActivity_WhenSameItemRepeatedWithinMergeWindow_MergesQuantity()
    {
        // Arrange
        var tracker = new ItemActivityTracker(capacity: 20, mergeWindowMs: 3000);

        // Act: Pick up 2 nuggets at t=1000, then 3 nuggets at t=2000
        tracker.RecordActivity(CopperNugget, "Copper Nugget", 2, ItemActivityType.PickedUp, timestampMs: 1000, totalInPossession: 2);
        tracker.RecordActivity(CopperNugget, "Copper Nugget", 3, ItemActivityType.PickedUp, timestampMs: 2000, totalInPossession: 5);

        // Assert: Merged into 1 record of quantity 5
        var history = tracker.GetHistory();
        Assert.Single(history);
        Assert.Equal(5, history[0].Quantity);
        Assert.Equal(5, history[0].TotalInPossession);
        Assert.Equal(2000, history[0].TimestampMs);
    }

    [Fact]
    public void RecordActivity_ReportsWhetherTheRecordWasMerged()
    {
        var tracker = new ItemActivityTracker(capacity: 20, mergeWindowMs: 3000);

        ItemActivityRecord first = tracker.RecordActivity(
            CopperNugget,
            "Copper Nugget",
            2,
            ItemActivityType.PickedUp,
            1000,
            2,
            out bool firstMerged);
        ItemActivityRecord second = tracker.RecordActivity(
            CopperNugget,
            "Copper Nugget",
            3,
            ItemActivityType.PickedUp,
            2000,
            5,
            out bool secondMerged);

        Assert.False(firstMerged);
        Assert.True(secondMerged);
        Assert.Equal(first.EventId, second.EventId);
    }

    [Fact]
    public void RecordActivity_WhenOutsideMergeWindow_CreatesSeparateRecords()
    {
        // Arrange
        var tracker = new ItemActivityTracker(capacity: 20, mergeWindowMs: 2000);

        // Act: Pick up 2 at t=1000, then 3 at t=4000 (> 2000ms later)
        tracker.RecordActivity(CopperNugget, "Copper Nugget", 2, ItemActivityType.PickedUp, timestampMs: 1000, totalInPossession: 2);
        tracker.RecordActivity(CopperNugget, "Copper Nugget", 3, ItemActivityType.PickedUp, timestampMs: 4000, totalInPossession: 5);

        // Assert: 2 distinct records in reverse chronological order (newest first)
        var history = tracker.GetHistory();
        Assert.Equal(2, history.Count);
        Assert.Equal(3, history[0].Quantity);
        Assert.Equal(2, history[1].Quantity);
    }

    [Fact]
    public void RecordActivity_WhenCapacityExceeded_DropsOldestRecords()
    {
        // Arrange
        var tracker = new ItemActivityTracker(capacity: 3, mergeWindowMs: 500);

        // Act: 4 distinct events
        for (int i = 1; i <= 4; i++)
        {
            var item = new ItemIdentity(i, "item", $"item:{i}");
            tracker.RecordActivity(item, $"Item {i}", 1, ItemActivityType.PickedUp, timestampMs: i * 1000, totalInPossession: i);
        }

        // Assert: only 3 most recent entries retained
        var history = tracker.GetHistory();
        Assert.Equal(3, history.Count);
        Assert.Equal(4, history[0].Item.ItemId);
        Assert.Equal(3, history[1].Item.ItemId);
        Assert.Equal(2, history[2].Item.ItemId);
    }

    [Fact]
    public void ClearHistory_RemovesAllRecords()
    {
        // Arrange
        var tracker = new ItemActivityTracker(capacity: 10, mergeWindowMs: 1000);
        tracker.RecordActivity(CopperNugget, "Copper", 1, ItemActivityType.PickedUp, timestampMs: 1000, totalInPossession: 1);

        // Act
        tracker.Clear();

        // Assert
        Assert.Empty(tracker.GetHistory());
    }
}
