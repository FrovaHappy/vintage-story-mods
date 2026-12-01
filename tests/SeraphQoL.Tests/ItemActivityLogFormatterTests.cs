using SeraphQoL.Inventory;
using Xunit;

namespace SeraphQoL.Tests;

public sealed class ItemActivityLogFormatterTests
{
    private static readonly ItemIdentity Flint = new(101, "item", "game:flint");

    [Fact]
    public void FormatScan_IncludesTickScopeContainerAndDuration()
    {
        string formatted = ItemActivityLogFormatter.FormatScan(
            tick: 1234,
            dirty: 6,
            scanned: 6,
            totalSlots: 42,
            container: "chest@12,64,-3",
            elapsedMs: 0.8,
            deltaCount: 2,
            fullScan: false);

        Assert.Equal(
            "tick=1234 dirty=6 scanned=6 totalSlots=42 fullScan=false container=chest@12,64,-3 elapsed=0.80ms deltas=2",
            formatted);
    }

    [Fact]
    public void FormatDelta_IncludesSignIdentitySourceAndMergeState()
    {
        var record = new ItemActivityRecord(
            EventId: 42,
            Item: Flint,
            DisplayName: "Flint",
            Quantity: 5,
            ActivityType: ItemActivityType.PickedUp,
            TimestampMs: 1234,
            TotalInPossession: 26);

        Assert.Equal(
            "event=#42 +5 'Flint' code=game:flint total=26 source=PickedUp slots=backpack:3 merged=true",
            ItemActivityLogFormatter.FormatDelta(record, merged: true, slots: "backpack:3"));
    }

    [Fact]
    public void FormatOverlayAndHistory_IncludeCacheAndActionDetails()
    {
        Assert.Equal(
            "queue=12 visible=10 cacheHits=14 cacheMisses=1 evictions=2 textures=8 limitReached=true",
            ItemActivityLogFormatter.FormatOverlay(12, 10, 14, 1, 2, 8, limitReached: true));
        Assert.Equal(
            "action=capacity-drop event=#7 records=50",
            ItemActivityLogFormatter.FormatHistory("capacity-drop", 7, 50));
    }
}
