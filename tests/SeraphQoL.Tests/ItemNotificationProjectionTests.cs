using SeraphQoL.Inventory.ItemEvents;
using Xunit;

namespace SeraphQoL.Tests;

public class ItemNotificationProjectionTests
{
    private static ItemEvent Ev(
        Guid id,
        long ts,
        ItemKey item,
        int qty,
        ItemEndpoint source,
        ItemEndpoint destination,
        ItemEventKind kind,
        bool visible = true) =>
        new(id, ts, item, qty, source, destination, kind, ItemEventOrigin.Inferred, null, null, null, null, visible);

    private static ItemEventLedger LedgerWith(params ItemEvent[] events)
    {
        var ledger = new ItemEventLedger(100);
        foreach (ItemEvent e in events) ledger.Append(e);
        return ledger;
    }

    private static PossessionTracker PossessionWith(params (ItemKey Item, int Total)[] totals)
    {
        var tracker = new PossessionTracker();
        tracker.Seed(totals.ToDictionary(t => t.Item, t => t.Total));
        return tracker;
    }

    [Fact]
    public void SinglePickup_ProducesOneNotification()
    {
        var id = Guid.NewGuid();
        var ledger = LedgerWith(Ev(id, 1000, ItemEventFixtures.Flint, 2, ItemEventFixtures.World, ItemEventFixtures.Hotbar0, ItemEventKind.Pickup));
        var projection = new ItemNotificationProjection(ledger, PossessionWith((ItemEventFixtures.Flint, 3)));

        IReadOnlyList<ItemNotification> result = projection.GetNotifications();

        var n = Assert.Single(result);
        Assert.Equal(id, n.EventId);
        Assert.Equal(2, n.Quantity);
        Assert.Equal(5, n.TotalAfter);
        Assert.Equal("+", n.Sign);
        Assert.Equal(ItemEventKind.Pickup, n.Kind);
    }

    [Fact]
    public void TwoPickupsWithinWindow_GroupVisuallyOnly()
    {
        var first = Guid.NewGuid();
        var second = Guid.NewGuid();
        var ledger = LedgerWith(
            Ev(first, 1000, ItemEventFixtures.Flint, 2, ItemEventFixtures.World, ItemEventFixtures.Hotbar0, ItemEventKind.Pickup),
            Ev(second, 2000, ItemEventFixtures.Flint, 3, ItemEventFixtures.World, ItemEventFixtures.Hotbar0, ItemEventKind.Pickup));
        var projection = new ItemNotificationProjection(ledger, PossessionWith((ItemEventFixtures.Flint, 3)));

        IReadOnlyList<ItemNotification> result = projection.GetNotifications();

        var n = Assert.Single(result);
        Assert.Equal(5, n.Quantity);
        Assert.Equal(second, n.EventId);
        Assert.Equal(2000, n.TimestampMs);
        Assert.Equal(8, n.TotalAfter);
        Assert.Equal(2, ledger.Snapshot().Count);
    }

    [Fact]
    public void ChainedPickups_SpanBeyondWindowButGroupByConsecutiveGaps()
    {
        var ledger = LedgerWith(
            Ev(Guid.NewGuid(), 1000, ItemEventFixtures.Flint, 1, ItemEventFixtures.World, ItemEventFixtures.Hotbar0, ItemEventKind.Pickup),
            Ev(Guid.NewGuid(), 3000, ItemEventFixtures.Flint, 2, ItemEventFixtures.World, ItemEventFixtures.Hotbar0, ItemEventKind.Pickup),
            Ev(Guid.NewGuid(), 5000, ItemEventFixtures.Flint, 3, ItemEventFixtures.World, ItemEventFixtures.Hotbar0, ItemEventKind.Pickup));
        var projection = new ItemNotificationProjection(ledger, PossessionWith());

        var n = Assert.Single(projection.GetNotifications());

        Assert.Equal(6, n.Quantity);
        Assert.Equal(5000, n.TimestampMs);
        Assert.Equal(6, n.TotalAfter);
    }

    [Fact]
    public void TwoPickupsOutsideWindow_StaySeparateNewestFirst()
    {
        var first = Guid.NewGuid();
        var second = Guid.NewGuid();
        var ledger = LedgerWith(
            Ev(first, 1000, ItemEventFixtures.Flint, 2, ItemEventFixtures.World, ItemEventFixtures.Hotbar0, ItemEventKind.Pickup),
            Ev(second, 5000, ItemEventFixtures.Flint, 3, ItemEventFixtures.World, ItemEventFixtures.Hotbar0, ItemEventKind.Pickup));
        var projection = new ItemNotificationProjection(ledger, PossessionWith());

        IReadOnlyList<ItemNotification> result = projection.GetNotifications();

        Assert.Equal(2, result.Count);
        Assert.Equal(second, result[0].EventId);
        Assert.Equal(first, result[1].EventId);
    }

    [Fact]
    public void OppositeSigns_DoNotGroup()
    {
        var pickup = Guid.NewGuid();
        var drop = Guid.NewGuid();
        var ledger = LedgerWith(
            Ev(pickup, 1000, ItemEventFixtures.Flint, 4, ItemEventFixtures.World, ItemEventFixtures.Hotbar0, ItemEventKind.Pickup),
            Ev(drop, 1500, ItemEventFixtures.Flint, 1, ItemEventFixtures.Hotbar0, ItemEventFixtures.World, ItemEventKind.Drop));
        var projection = new ItemNotificationProjection(ledger, PossessionWith());

        IReadOnlyList<ItemNotification> result = projection.GetNotifications();

        Assert.Equal(2, result.Count);
        Assert.Equal("-", result[0].Sign);
        Assert.Equal("+", result[1].Sign);
    }

    [Fact]
    public void InvisibleEvents_AreExcluded()
    {
        var ledger = LedgerWith(Ev(Guid.NewGuid(), 1000, ItemEventFixtures.Flint, 1, ItemEventFixtures.Hotbar0, ItemEventFixtures.Backpack0, ItemEventKind.InternalMove, visible: false));
        var projection = new ItemNotificationProjection(ledger, PossessionWith((ItemEventFixtures.Flint, 4)));

        Assert.Empty(projection.GetNotifications());
    }

    [Fact]
    public void Entries_AreCappedAtMaxEntries()
    {
        var events = new List<ItemEvent>();
        for (int i = 0; i < 35; i++)
        {
            var key = new ItemKey((200 + i).ToString(), "item", $"game:item{i}", "");
            events.Add(Ev(Guid.NewGuid(), 1000 + i * 4000L, key, 1, ItemEventFixtures.World, ItemEventFixtures.Hotbar0, ItemEventKind.Pickup));
        }

        var projection = new ItemNotificationProjection(LedgerWith(events.ToArray()), PossessionWith());
        IReadOnlyList<ItemNotification> result = projection.GetNotifications();

        Assert.Equal(32, result.Count);
        Assert.Equal("game:item34", result[0].Item.Code);
    }

    [Fact]
    public void DisplayName_FromInjectedResolver_AndEmptyLedger()
    {
        var ledger = LedgerWith(Ev(Guid.NewGuid(), 1000, ItemEventFixtures.Flint, 1, ItemEventFixtures.World, ItemEventFixtures.Hotbar0, ItemEventKind.Pickup));
        var projection = new ItemNotificationProjection(ledger, PossessionWith(), key => "Flinty");

        Assert.Equal("Flinty", projection.GetNotifications()[0].DisplayName);
        Assert.Empty(new ItemNotificationProjection(new ItemEventLedger(), PossessionWith()).GetNotifications());
    }

}
