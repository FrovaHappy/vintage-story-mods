using SeraphQoL.Inventory.ItemEvents;
using Xunit;
using static SeraphQoL.Tests.ItemTrackingFixture;

namespace SeraphQoL.Tests;

public sealed class ItemTrackingHistoryTests
{
    [Fact]
    public void ClearHistory_ClearsQueueAndLedgerAndResetsBaseline()
    {
        var (tracking, ledger, possession) = Create();
        possession.Seed(new Dictionary<ItemKey, int> { [ItemEventFixtures.Flint] = 1 });
        foreach (ItemObservation obs in ItemEventFixtures.WorldPickup())
        {
            tracking.Enqueue(obs);
        }

        tracking.Flush();
        Assert.Single(ledger.Snapshot());

        bool cleared = false;
        tracking.HistoryCleared += () => cleared = true;
        tracking.ClearHistory(new Dictionary<ItemKey, int> { [ItemEventFixtures.Flint] = 6 });

        Assert.Equal(0, ledger.Count);
        Assert.Equal(0, tracking.PendingCount);
        Assert.Equal(6, possession.GetTotal(ItemEventFixtures.Flint));
        Assert.True(cleared);
    }

    [Fact]
    public void ClearHistory_WithoutBaseline_KeepsPossessionBaseline()
    {
        var (tracking, _, possession) = Create();
        possession.Seed(new Dictionary<ItemKey, int> { [ItemEventFixtures.Flint] = 4 });

        tracking.ClearHistory();

        Assert.Equal(4, possession.GetTotal(ItemEventFixtures.Flint));
    }

    [Fact]
    public void PruneExpired_RemovesAgedEventsAndFoldsDeltaIntoBaseline()
    {
        var (tracking, ledger, possession) = Create();
        possession.Seed(new Dictionary<ItemKey, int> { [ItemEventFixtures.Flint] = 10 });

        ItemEvent pickup = Event(1_000, ItemEventKind.Pickup, ItemEventFixtures.World, ItemEventFixtures.Hotbar0, 5);
        ItemEvent drop = Event(9_000, ItemEventKind.Drop, ItemEventFixtures.Hotbar0, ItemEventFixtures.World, 2);
        ledger.Append(pickup);
        ledger.Append(drop);

        IReadOnlyList<ItemEvent>? raised = null;
        tracking.EventsPruned += events => raised = events;

        IReadOnlyList<ItemEvent> removed = tracking.PruneExpired(nowMs: 10_000, retentionMs: 3_000);

        Assert.Equal(new[] { pickup }, removed);
        Assert.Equal(new[] { pickup }, raised);
        Assert.Equal(15, possession.GetTotal(ItemEventFixtures.Flint));
        Assert.Equal(new[] { drop }, ledger.Snapshot());

        ItemHistoryEntry entry = Assert.Single(new ItemHistoryProjection(ledger, possession).GetEntries());
        Assert.Equal(13, entry.TotalAfter);
        Assert.Equal("-", entry.Sign);

        Assert.Empty(tracking.PruneExpired(nowMs: 10_000, retentionMs: 3_000));
        Assert.Equal(15, possession.GetTotal(ItemEventFixtures.Flint));
    }

    [Fact]
    public void Flush_WhenCapacityEvicts_FoldsDeltaIntoBaselineAndRaisesPruned()
    {
        var (tracking, ledger, possession) = Create(ledgerCapacity: 1);
        possession.Seed(new Dictionary<ItemKey, int> { [ItemEventFixtures.Flint] = 10 });

        ItemEvent existing = Event(1_000, ItemEventKind.Pickup, ItemEventFixtures.World, ItemEventFixtures.Hotbar0, 5);
        ledger.Append(existing);

        IReadOnlyList<ItemEvent>? raised = null;
        tracking.EventsPruned += events => raised = events;

        foreach (ItemObservation obs in ItemEventFixtures.WorldPickup())
        {
            tracking.Enqueue(obs);
        }

        IReadOnlyList<ItemEvent> flushed = tracking.Flush();

        ItemEvent appended = Assert.Single(flushed);
        Assert.Equal(new[] { existing }, raised);
        Assert.Equal(new[] { appended }, ledger.Snapshot());
        Assert.Equal(15, possession.GetTotal(ItemEventFixtures.Flint));

        ItemHistoryEntry entry = Assert.Single(new ItemHistoryProjection(ledger, possession).GetEntries());
        Assert.Equal(20, entry.TotalAfter);
    }

    [Fact]
    public void ResyncBaseline_DerivesBaselineFromCurrentTotalsMinusLedgerDeltas()
    {
        var (tracking, ledger, possession) = Create();
        ItemEvent drop = Event(1_000, ItemEventKind.Drop, ItemEventFixtures.Hotbar0, ItemEventFixtures.World, 1);
        ledger.Append(drop);

        // The item reached tracked possession without a canonical event
        // (e.g. switching back from a secondary hotbar): current tracked
        // total is 4 after dropping 1, so the baseline must become 5.
        tracking.ResyncBaseline(new Dictionary<ItemKey, int> { [ItemEventFixtures.Flint] = 4 });

        Assert.Equal(5, possession.GetTotal(ItemEventFixtures.Flint));
        ItemHistoryEntry entry = Assert.Single(new ItemHistoryProjection(ledger, possession).GetEntries());
        Assert.Equal(4, entry.TotalAfter);
        Assert.Equal("-", entry.Sign);
    }

    [Fact]
    public void Flush_WithCurrentTotals_ResyncsBaselineBeforeRaisingAppended()
    {
        var (tracking, ledger, possession) = Create();
        int? totalWhenAppended = null;
        tracking.EventsAppended += _ =>
        {
            totalWhenAppended = new ItemHistoryProjection(ledger, possession).GetEntries()[0].TotalAfter;
        };

        foreach (ItemObservation obs in ItemEventFixtures.DirectDrop())
        {
            tracking.Enqueue(obs);
        }

        IReadOnlyList<ItemEvent> flushed = tracking.Flush(
            new Dictionary<ItemKey, int> { [ItemEventFixtures.Flint] = 3 });

        Assert.Single(flushed);
        Assert.Equal(3, totalWhenAppended);
        Assert.Equal(5, possession.GetTotal(ItemEventFixtures.Flint));
    }
}
