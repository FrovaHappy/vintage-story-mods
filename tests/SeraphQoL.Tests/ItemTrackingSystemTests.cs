using SeraphQoL.Inventory.ItemEvents;
using Xunit;

namespace SeraphQoL.Tests;

public class ItemTrackingSystemTests
{
    private static (ItemTrackingSystem Tracking, ItemEventLedger Ledger, PossessionTracker Possession) Create(
        int ledgerCapacity = 50)
    {
        var ledger = new ItemEventLedger(ledgerCapacity);
        var possession = new PossessionTracker();
        return (new ItemTrackingSystem(ledger, possession), ledger, possession);
    }

    [Fact]
    public void Flush_CompletePair_EmitsImmediatelyWithoutWaiting()
    {
        var (tracking, ledger, _) = Create();
        foreach (ItemObservation obs in ItemEventFixtures.WorldPickup())
        {
            tracking.Enqueue(obs);
        }

        // The pair is complete, so the very first flush emits it: no settle
        // delay stands between the change and the event.
        IReadOnlyList<ItemEvent> flushed = tracking.Flush(110);

        Assert.Single(flushed);
        Assert.Single(ledger.Snapshot());
        Assert.Equal(0, tracking.PendingCount);
    }

    [Fact]
    public void Flush_CompletePair_AppendsCanonicalEvents()
    {
        var (tracking, ledger, _) = Create();
        IReadOnlyList<ItemEvent>? raised = null;
        tracking.EventsAppended += events => raised = events;

        foreach (ItemObservation obs in ItemEventFixtures.WorldPickup())
        {
            tracking.Enqueue(obs);
        }

        IReadOnlyList<ItemEvent> flushed = tracking.Flush(210);

        var appended = Assert.Single(flushed);
        Assert.Equal(ItemEventKind.Pickup, appended.Kind);
        Assert.Equal(5, appended.Quantity);
        Assert.Equal(0, tracking.PendingCount);
        Assert.Equal(appended, Assert.Single(ledger.Snapshot()));
        Assert.NotNull(raised);
        Assert.Equal(appended, Assert.Single(raised));
    }

    [Fact]
    public void Flush_DirectDropShadow_DiffLegDoesNotBlockLaterPickup()
    {
        var (tracking, ledger, _) = Create();

        // Session sequence: a drop produces the authoritative direct leg
        // from the hook, and the slot diff also produces an inferred
        // Leaving leg for the same physical drop. The inferred leg must
        // not linger and skew per-item quantity conservation against the
        // next pickup of that item (overlay stayed empty on mass pickups
        // right after dropping).
        tracking.Enqueue(ItemEventFixtures.Obs(1_000, ItemEventFixtures.Flint, 2,
            ItemEventFixtures.Hotbar0, ItemObservationDirection.LeavingPlayer, ItemObservationOrigin.Direct));
        tracking.Enqueue(ItemEventFixtures.Obs(1_000, ItemEventFixtures.Flint, 2,
            ItemEventFixtures.Hotbar0, ItemObservationDirection.LeavingPlayer, ItemObservationOrigin.Inferred));

        IReadOnlyList<ItemEvent> dropped = tracking.Flush(1_000);

        var drop = Assert.Single(dropped);
        Assert.Equal(ItemEventKind.Drop, drop.Kind);
        Assert.Equal(2, drop.Quantity);
        Assert.Equal(0, tracking.PendingCount);

        tracking.Enqueue(ItemEventFixtures.Obs(1_500, ItemEventFixtures.Flint, 2,
            ItemEventFixtures.World, ItemObservationDirection.LeavingPlayer));
        tracking.Enqueue(ItemEventFixtures.Obs(1_500, ItemEventFixtures.Flint, 2,
            ItemEventFixtures.Hotbar0, ItemObservationDirection.EnteringPlayer));

        IReadOnlyList<ItemEvent> picked = tracking.Flush(1_500);

        var pickup = Assert.Single(picked);
        Assert.Equal(ItemEventKind.Pickup, pickup.Kind);
        Assert.Equal(2, pickup.Quantity);
        Assert.Equal(2, ledger.Count);
    }

    [Fact]
    public void Flush_EmptyQueue_RaisesNothing()
    {
        var (tracking, ledger, _) = Create();
        bool raised = false;
        tracking.EventsAppended += _ => raised = true;

        Assert.Empty(tracking.Flush(10_000));
        Assert.False(raised);
        Assert.Equal(0, ledger.Count);
    }

    [Fact]
    public void Flush_TwoPickups_KeepsBothEventsUnmerged()
    {
        var (tracking, ledger, _) = Create();
        foreach (ItemObservation obs in ItemEventFixtures.TwoPickups())
        {
            tracking.Enqueue(obs);
        }

        IReadOnlyList<ItemEvent> flushed = tracking.Flush(1_000);

        Assert.Equal(2, flushed.Count);
        Assert.Equal(2, ledger.Count);
        Assert.Equal(5, flushed[0].Quantity);
        Assert.Equal(2, flushed[1].Quantity);
        Assert.NotEqual(flushed[0].EventId, flushed[1].EventId);
    }

    [Fact]
    public void Flush_StructuralFixture_ProducesNoEvents()
    {
        var (tracking, ledger, _) = Create();
        foreach (ItemObservation obs in ItemEventFixtures.CreativeOpenClose())
        {
            tracking.Enqueue(obs);
        }

        IReadOnlyList<ItemEvent> flushed = tracking.Flush(1_000);

        Assert.Empty(flushed);
        Assert.Equal(0, ledger.Count);
        // Unmatched structural legs are discarded immediately.
        Assert.Equal(0, tracking.PendingCount);
    }

    [Fact]
    public void ClearHistory_ClearsQueueAndLedgerAndResetsBaseline()
    {
        var (tracking, ledger, possession) = Create();
        possession.Seed(new Dictionary<ItemKey, int> { [ItemEventFixtures.Flint] = 1 });
        foreach (ItemObservation obs in ItemEventFixtures.WorldPickup())
        {
            tracking.Enqueue(obs);
        }

        tracking.Flush(1_000);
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

    private static ItemEvent Event(long timestampMs, ItemEventKind kind, ItemEndpoint source, ItemEndpoint destination, int quantity) =>
        new(
            Guid.NewGuid(),
            timestampMs,
            ItemEventFixtures.Flint,
            quantity,
            source,
            destination,
            kind,
            ItemEventOrigin.Inferred,
            null, null, null, null,
            Visible: true);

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

        IReadOnlyList<ItemEvent> flushed = tracking.Flush(10_000);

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
            1_000,
            new Dictionary<ItemKey, int> { [ItemEventFixtures.Flint] = 3 });

        Assert.Single(flushed);
        Assert.Equal(3, totalWhenAppended);
        Assert.Equal(5, possession.GetTotal(ItemEventFixtures.Flint));
    }

    [Fact]
    public void Enqueue_Null_Throws()
    {
        var (tracking, _, _) = Create();

        Assert.Throws<ArgumentNullException>(() => tracking.Enqueue(null!));
    }

    [Fact]
    public void Flush_UnmatchedLeg_DiscardedImmediately_CounterpartInLaterFlushDoesNotPair()
    {
        var (tracking, ledger, _) = Create();
        tracking.Enqueue(ItemEventFixtures.Obs(
            1_000, ItemEventFixtures.Flint, 1, ItemEventFixtures.World, ItemObservationDirection.LeavingPlayer));

        Assert.Empty(tracking.Flush(1_200));
        Assert.Equal(0, tracking.PendingCount);
        Assert.Equal(0, ledger.Count);

        tracking.Enqueue(ItemEventFixtures.Obs(
            1_500, ItemEventFixtures.Flint, 1, ItemEventFixtures.Hotbar0, ItemObservationDirection.EnteringPlayer));

        Assert.Empty(tracking.Flush(1_700));
        Assert.Equal(0, ledger.Count);
        Assert.Equal(0, tracking.PendingCount);
    }

    [Fact]
    public void Flush_ChainPickups_RaisesGroupedNotificationsWithTrackerTotals()
    {
        var (tracking, _, _) = Create();
        tracking.NotificationNameResolver = _ => "Resolved Flint";
        var payloads = new List<IReadOnlyList<ItemNotification>>();
        tracking.NotificationsChanged += notifications => payloads.Add(notifications);

        void Pickup(long ts, int qty)
        {
            tracking.Enqueue(ItemEventFixtures.Obs(ts, ItemEventFixtures.Flint, qty,
                ItemEventFixtures.World, ItemObservationDirection.LeavingPlayer));
            tracking.Enqueue(ItemEventFixtures.Obs(ts, ItemEventFixtures.Flint, qty,
                ItemEventFixtures.Hotbar0, ItemObservationDirection.EnteringPlayer));
            tracking.Flush(ts);
        }

        Pickup(1_000, 1);
        IReadOnlyList<ItemNotification> first = payloads[^1];
        ItemNotification only = Assert.Single(first);
        Assert.Equal(1, only.Quantity);
        Assert.Equal(1, only.TotalAfter);
        Assert.Equal("Resolved Flint", only.DisplayName);

        // Consecutive-gap chain: the accumulated group restarts its
        // lifetime on each addition and stays a single notification.
        Pickup(2_000, 2);
        only = Assert.Single(payloads[^1]);
        Assert.Equal(3, only.Quantity);
        Assert.Equal(3, only.TotalAfter);

        // A gap larger than the merge window breaks the chain: two groups,
        // newest first, totals computed by the tracker.
        Pickup(6_000, 3);
        IReadOnlyList<ItemNotification> split = payloads[^1];
        Assert.Equal(2, split.Count);
        Assert.Equal(3, split[0].Quantity);
        Assert.Equal(6, split[0].TotalAfter);
        Assert.Equal(3, split[1].Quantity);
        Assert.Equal(3, split[1].TotalAfter);
    }

    [Fact]
    public void PruneExpired_RaisesNotificationsWithoutExpiredGroup()
    {
        var (tracking, ledger, possession) = Create();
        possession.Seed(new Dictionary<ItemKey, int> { [ItemEventFixtures.Flint] = 10 });
        ledger.Append(Event(1_000, ItemEventKind.Pickup, ItemEventFixtures.World, ItemEventFixtures.Hotbar0, 5));
        ledger.Append(Event(9_000, ItemEventKind.Drop, ItemEventFixtures.Hotbar0, ItemEventFixtures.World, 2));

        IReadOnlyList<ItemNotification>? raised = null;
        tracking.NotificationsChanged += notifications => raised = notifications;

        tracking.PruneExpired(nowMs: 10_000, retentionMs: 3_000);

        ItemNotification only = Assert.Single(raised!);
        Assert.Equal(ItemEventKind.Drop, only.Kind);
        Assert.Equal(2, only.Quantity);
        Assert.Equal(13, only.TotalAfter);
    }

    [Fact]
    public void ClearHistory_RaisesEmptyNotifications()
    {
        var (tracking, _, _) = Create();
        foreach (ItemObservation obs in ItemEventFixtures.WorldPickup())
        {
            tracking.Enqueue(obs);
        }

        tracking.Flush(1_000);

        IReadOnlyList<ItemNotification>? raised = null;
        tracking.NotificationsChanged += notifications => raised = notifications;
        tracking.ClearHistory();

        Assert.NotNull(raised);
        Assert.Empty(raised);
    }

}
