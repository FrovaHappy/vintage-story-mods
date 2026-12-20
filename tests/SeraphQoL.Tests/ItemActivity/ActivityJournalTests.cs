using SeraphQoL.Inventory.ItemEvents;
using Xunit;
using static SeraphQoL.Tests.ItemEventFixtures;

namespace SeraphQoL.Tests;

public class ActivityJournalTests
{
    private readonly ItemActivityJournal _journal = new(100);
    private readonly NotificationService _queue = new();
    private static readonly ItemEvent Pickup = ItemEventReconciler.Reconcile(WorldPickup()).Single();
    private static readonly ItemEvent Drop = ItemEventReconciler.Reconcile(DirectDrop()).Single();
    private static string Name(ItemKey item) => "name:" + item.Code;

    [Fact]
    public void FrozenTotals_NewestFirst_FilterByDirection()
    {
        var history = new HistoryService(_journal, Name);
        Assert.Empty(history.GetEntries());
        _journal.Append(Pickup, 5);
        _journal.Append(Drop, 0);
        _journal.Append(Pickup, null);
        Assert.Equal(new int?[] { null, 0, 5 }, history.GetEntries().Select(x => x.TotalAfter));
        Assert.Equal(2, history.GetEntries(ItemHistoryFilter.Pickups).Count);
        var loss = Assert.Single(history.GetEntries(ItemHistoryFilter.Drops));
        Assert.Equal("-", loss.Sign);
        Assert.Equal(Name(Flint), loss.DisplayName);
    }

    [Theory]
    [InlineData(0, 1)]
    [InlineData(1, 1)]
    [InlineData(2, 2)]
    public void Capacity_DoesNotMutateSnapshotOrResetSequence(int capacity, int expected)
    {
        var journal = new ItemActivityJournal(capacity);
        journal.Append(Pickup, 5);
        var first = journal.Snapshot();
        journal.Append(Pickup, 10);
        journal.Append(Pickup, 15);
        Assert.Equal(expected, journal.Count);
        Assert.Equal(5, Assert.Single(first).PossessionAfter);
        Assert.Equal(3, journal.Snapshot()[^1].Sequence);
        journal.Clear(false);
        journal.Append(Drop, 13);
        Assert.Equal(4, Assert.Single(journal.Snapshot()).Sequence);
    }

    [Fact]
    public void SubscriberFailure_IsolatedAfterCommit()
    {
        int observed = 0;
        _journal.ActivityCommitted += _ => throw new InvalidOperationException();
        _journal.ActivityCommitted += _ => observed = _journal.Count;
        _journal.Append(Pickup, 5);
        Assert.Equal(1, observed);
        Assert.Equal(1, _journal.ConsumerFailures);
    }

    [Fact]
    public void Burst100_14Groups_10Visible_WaitersGetFullDuration()
    {
        _journal.ActivityCommitted += e => _queue.Accept(e, 10, 10, 1000, Name, "more");
        for (int i = 0; i < 100; i++)
            _journal.Append(Pickup with { Item = Flint with { Code = $"item:{i % 14}" } }, i);
        Assert.Equal(14, _queue.Count);
        var first = _queue.Frame(5000, 10, 1000);
        Assert.Equal(10, first.Count);
        Assert.Equal(40, first[0].Notification.Quantity);
        Assert.Equal(98, first[0].Notification.TotalAfter);
        var next = _queue.Frame(6000, 10, 1000);
        Assert.Equal(4, next.Count);
        Assert.All(next, row => Assert.Equal(1, row.Alpha));
        Assert.Equal(4, _queue.Frame(6999, 10, 1000).Count);
        Assert.Empty(_queue.Frame(7000, 10, 1000));
        Assert.Equal(100, _journal.Count);
    }

    [Fact]
    public void Grouping_SeparatesSignsAndTimeWindows()
    {
        long now = 0;
        _journal.ActivityCommitted += e => _queue.Accept(e, now, 10, 3000, Name, "more");
        _journal.Append(Pickup, 10);
        _journal.Append(Drop, 8);
        now = 600;
        _journal.Append(Pickup, 13);
        Assert.Equal(new[] { "+", "-", "+" }, _queue.Frame(now, 10, 3000).Select(x => x.Notification.Sign));
        _queue.Clear();
        Assert.Empty(_queue.Frame(now, 10, 3000));
        Assert.Equal(3, _journal.Count);
    }

    [Fact]
    public void Overflow_SummarizesActivityCount_NotItemQuantity()
    {
        var queue = new NotificationService(1);
        _journal.ActivityCommitted += e => queue.Accept(e, 0, 1, 1000, Name, "more");
        for (int i = 0; i < 20; i++)
            _journal.Append(Pickup with { Item = Flint with { Code = $"item:{i}" } }, 5);
        Assert.Equal(3, queue.Count);
        queue.Frame(0, 1, 1000);
        queue.Frame(1000, 1, 1000);
        var summary = Assert.Single(queue.Frame(2000, 1, 1000)).Notification;
        Assert.True(summary.IsSummary);
        Assert.Equal(18, summary.Quantity);
        Assert.Equal(20, _journal.Count);
    }
}
