using SeraphQoL.Inventory.ItemEvents;
using Xunit;

namespace SeraphQoL.Tests;

public class ItemEventLedgerTests
{
    private static ItemEvent Event(long timestampMs, int quantity = 1) =>
        new(
            Guid.NewGuid(),
            timestampMs,
            ItemEventFixtures.Flint,
            quantity,
            ItemEventFixtures.World,
            ItemEventFixtures.Hotbar0,
            ItemEventKind.Pickup,
            ItemEventOrigin.Inferred,
            null, null, null, null,
            Visible: true);

    [Fact]
    public void Append_PreservesInsertionOrder()
    {
        var ledger = new ItemEventLedger(capacity: 10);
        var first = Event(300);
        var second = Event(100);
        var third = Event(200);

        ledger.Append(first);
        ledger.Append(second);
        ledger.Append(third);

        Assert.Equal(3, ledger.Count);
        Assert.Equal(new[] { first, second, third }, ledger.Snapshot());
    }

    [Fact]
    public void Append_NeverMergesSameItemSameKind()
    {
        var ledger = new ItemEventLedger(capacity: 10);

        ledger.Append(Event(100, quantity: 2));
        ledger.Append(Event(110, quantity: 3));

        Assert.Equal(2, ledger.Count);
        Assert.Equal(new[] { 2, 3 }, ledger.Snapshot().Select(e => e.Quantity).ToArray());
    }

    [Fact]
    public void Append_WhenAtCapacity_DropsOldest()
    {
        var ledger = new ItemEventLedger(capacity: 2);
        var first = Event(100);
        var second = Event(200);
        var third = Event(300);

        ledger.Append(first);
        ledger.Append(second);
        ledger.Append(third);

        Assert.Equal(2, ledger.Count);
        Assert.Equal(new[] { second, third }, ledger.Snapshot());
    }

    [Fact]
    public void Append_WhenOverCapacity_ReturnsEvictedOldest()
    {
        var ledger = new ItemEventLedger(capacity: 2);
        var first = Event(100);
        var second = Event(200);
        var third = Event(300);

        Assert.Empty(ledger.Append(first));
        Assert.Empty(ledger.Append(second));
        Assert.Equal(new[] { first }, ledger.Append(third));
        Assert.Equal(new[] { second, third }, ledger.Snapshot());
    }

    [Fact]
    public void Constructor_WhenCapacityZero_ClampsToOne()
    {
        var ledger = new ItemEventLedger(capacity: 0);

        ledger.Append(Event(100));
        ledger.Append(Event(200));

        Assert.Equal(1, ledger.Count);
    }

    [Fact]
    public void Clear_EmptiesLedgerAndRaisesCleared()
    {
        var ledger = new ItemEventLedger(capacity: 10);
        ledger.Append(Event(100));
        var cleared = false;
        ledger.Cleared += () => cleared = true;

        ledger.Clear();

        Assert.True(cleared);
        Assert.Equal(0, ledger.Count);
        Assert.Empty(ledger.Snapshot());
    }

    [Fact]
    public void Snapshot_IsCopyUnaffectedByLaterAppends()
    {
        var ledger = new ItemEventLedger(capacity: 10);
        ledger.Append(Event(100));

        var snapshot = ledger.Snapshot();
        ledger.Append(Event(200));

        Assert.Single(snapshot);
        Assert.Equal(2, ledger.Count);
    }

    [Fact]
    public void Append_Null_Throws()
    {
        var ledger = new ItemEventLedger(capacity: 10);

        Assert.Throws<ArgumentNullException>(() => ledger.Append(null!));
    }

    [Fact]
    public void Append_IncrementsVersion()
    {
        var ledger = new ItemEventLedger(capacity: 10);
        long initial = ledger.Version;

        ledger.Append(Event(100));

        Assert.Equal(initial + 1, ledger.Version);
    }

    [Fact]
    public void PruneExpired_BrokenChain_RemovesAgedSegmentKeepsBoundarySegment()
    {
        var ledger = new ItemEventLedger(capacity: 10);
        var expired = Event(100);
        var expiredTail = Event(1_000);
        var boundary = Event(5_000);
        ledger.Append(expired);
        ledger.Append(expiredTail);
        ledger.Append(boundary);

        IReadOnlyList<ItemEvent> removed = ledger.PruneExpired(nowMs: 8_000, retentionMs: 3_000);

        Assert.Equal(new[] { expired, expiredTail }, removed);
        Assert.Equal(new[] { boundary }, ledger.Snapshot());
    }

    [Fact]
    public void PruneExpired_RollingChain_StaysAliveUntilLatestEventAgesOutThenVanishesTogether()
    {
        var ledger = new ItemEventLedger(capacity: 10);
        var first = Event(0);
        var second = Event(2_000);
        var third = Event(4_000);
        ledger.Append(first);
        ledger.Append(second);
        ledger.Append(third);

        // Oldest event is far older than the retention, but every gap is
        // within it, so the accumulated chain is still alive.
        Assert.Empty(ledger.PruneExpired(nowMs: 7_000, retentionMs: 3_000));
        Assert.Equal(3, ledger.Count);

        // Once no new event arrives, the whole chain expires together.
        IReadOnlyList<ItemEvent> removed = ledger.PruneExpired(nowMs: 7_001, retentionMs: 3_000);

        Assert.Equal(new[] { first, second, third }, removed);
        Assert.Equal(0, ledger.Count);
    }

    [Fact]
    public void PruneExpired_NothingExpired_ReturnsEmptyAndKeepsVersion()
    {
        var ledger = new ItemEventLedger(capacity: 10);
        ledger.Append(Event(5_000));
        long version = ledger.Version;

        IReadOnlyList<ItemEvent> removed = ledger.PruneExpired(nowMs: 6_000, retentionMs: 3_000);

        Assert.Empty(removed);
        Assert.Single(ledger.Snapshot());
        Assert.Equal(version, ledger.Version);
    }
}
