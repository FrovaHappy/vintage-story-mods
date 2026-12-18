using SeraphQoL.Inventory.ItemEvents;
using Xunit;
using static SeraphQoL.Tests.ItemTrackingFixture;

namespace SeraphQoL.Tests;

public sealed class ItemTrackingFlushTests
{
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
        IReadOnlyList<ItemEvent> flushed = tracking.Flush();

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

        IReadOnlyList<ItemEvent> flushed = tracking.Flush();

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

        IReadOnlyList<ItemEvent> dropped = tracking.Flush();

        var drop = Assert.Single(dropped);
        Assert.Equal(ItemEventKind.Drop, drop.Kind);
        Assert.Equal(2, drop.Quantity);
        Assert.Equal(0, tracking.PendingCount);

        tracking.Enqueue(ItemEventFixtures.Obs(1_500, ItemEventFixtures.Flint, 2,
            ItemEventFixtures.World, ItemObservationDirection.LeavingPlayer));
        tracking.Enqueue(ItemEventFixtures.Obs(1_500, ItemEventFixtures.Flint, 2,
            ItemEventFixtures.Hotbar0, ItemObservationDirection.EnteringPlayer));

        IReadOnlyList<ItemEvent> picked = tracking.Flush();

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

        Assert.Empty(tracking.Flush());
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

        IReadOnlyList<ItemEvent> flushed = tracking.Flush();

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

        IReadOnlyList<ItemEvent> flushed = tracking.Flush();

        Assert.Empty(flushed);
        Assert.Equal(0, ledger.Count);
        // Unmatched structural legs are discarded immediately.
        Assert.Equal(0, tracking.PendingCount);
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

        Assert.Empty(tracking.Flush());
        Assert.Equal(0, tracking.PendingCount);
        Assert.Equal(0, ledger.Count);

        tracking.Enqueue(ItemEventFixtures.Obs(
            1_500, ItemEventFixtures.Flint, 1, ItemEventFixtures.Hotbar0, ItemObservationDirection.EnteringPlayer));

        Assert.Empty(tracking.Flush());
        Assert.Equal(0, ledger.Count);
        Assert.Equal(0, tracking.PendingCount);
    }
}
