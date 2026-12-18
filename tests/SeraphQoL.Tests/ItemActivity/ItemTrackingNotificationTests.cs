using SeraphQoL.Inventory.ItemEvents;
using Xunit;
using static SeraphQoL.Tests.ItemTrackingFixture;

namespace SeraphQoL.Tests;

public sealed class ItemTrackingNotificationTests
{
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
            tracking.Flush();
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

        tracking.Flush();

        IReadOnlyList<ItemNotification>? raised = null;
        tracking.NotificationsChanged += notifications => raised = notifications;
        tracking.ClearHistory();

        Assert.NotNull(raised);
        Assert.Empty(raised);
    }
}
