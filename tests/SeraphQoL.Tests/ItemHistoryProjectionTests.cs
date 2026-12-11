using SeraphQoL.Inventory.ItemEvents;
using Xunit;

namespace SeraphQoL.Tests;

public sealed class ItemHistoryProjectionTests
{
    private static ItemEvent Event(
        long ts,
        int qty,
        ItemEndpoint source,
        ItemEndpoint destination,
        ItemEventKind kind,
        bool visible = true,
        ItemKey? item = null) =>
        new(Guid.NewGuid(), ts, item ?? ItemEventFixtures.Flint, qty, source, destination, kind,
            ItemEventOrigin.Inferred, null, null, null, null, visible);

    private static (ItemEventLedger Ledger, PossessionTracker Possession) Setup(int baselineFlint = 2)
    {
        var possession = new PossessionTracker();
        possession.Seed(new Dictionary<ItemKey, int> { [ItemEventFixtures.Flint] = baselineFlint });
        return (new ItemEventLedger(), possession);
    }

    [Fact]
    public void Pickup_ComputesTotalAfterFromBaseline()
    {
        (ItemEventLedger ledger, PossessionTracker possession) = Setup();
        ledger.Append(Event(100, 5, ItemEventFixtures.World, ItemEventFixtures.Hotbar0, ItemEventKind.Pickup));

        ItemHistoryEntry entry = Assert.Single(new ItemHistoryProjection(ledger, possession).GetEntries());

        Assert.Equal(7, entry.TotalAfter);
        Assert.Equal("+", entry.Sign);
        Assert.Equal(5, entry.Quantity);
        Assert.Equal("game:flint", entry.DisplayName);
    }

    [Fact]
    public void RunningTotals_FollowLedgerOrder_NewestFirst()
    {
        (ItemEventLedger ledger, PossessionTracker possession) = Setup();
        ledger.Append(Event(100, 5, ItemEventFixtures.World, ItemEventFixtures.Hotbar0, ItemEventKind.Pickup));
        ledger.Append(Event(200, 3, ItemEventFixtures.Hotbar0, ItemEventFixtures.World, ItemEventKind.Drop));

        IReadOnlyList<ItemHistoryEntry> entries = new ItemHistoryProjection(ledger, possession).GetEntries();

        Assert.Equal(2, entries.Count);
        Assert.Equal(ItemEventKind.Drop, entries[0].Kind);
        Assert.Equal(4, entries[0].TotalAfter);
        Assert.Equal("-", entries[0].Sign);
        Assert.Equal(ItemEventKind.Pickup, entries[1].Kind);
        Assert.Equal(7, entries[1].TotalAfter);
    }

    [Fact]
    public void InvisibleInternalMove_HasNoRow_AndDoesNotChangeTotals()
    {
        (ItemEventLedger ledger, PossessionTracker possession) = Setup();
        ledger.Append(Event(100, 2, ItemEventFixtures.Hotbar0, ItemEventFixtures.Backpack0, ItemEventKind.InternalMove, visible: false));
        ledger.Append(Event(200, 3, ItemEventFixtures.World, ItemEventFixtures.Hotbar0, ItemEventKind.Pickup));

        ItemHistoryEntry entry = Assert.Single(new ItemHistoryProjection(ledger, possession).GetEntries());
        Assert.Equal(5, entry.TotalAfter);
    }

    [Fact]
    public void Filters_SplitBySign()
    {
        (ItemEventLedger ledger, PossessionTracker possession) = Setup(baselineFlint: 10);
        ledger.Append(Event(100, 5, ItemEventFixtures.World, ItemEventFixtures.Hotbar0, ItemEventKind.Pickup));
        ledger.Append(Event(200, 4, ItemEventFixtures.Backpack0, ItemEventFixtures.ContainerChest, ItemEventKind.Store));
        ledger.Append(Event(300, 2, ItemEventFixtures.ContainerChest, ItemEventFixtures.Backpack0, ItemEventKind.Retrieve));

        var projection = new ItemHistoryProjection(ledger, possession);

        Assert.Equal(3, projection.GetEntries(ItemHistoryFilter.All).Count);
        Assert.Equal(2, projection.GetEntries(ItemHistoryFilter.Pickups).Count);
        ItemHistoryEntry drop = Assert.Single(projection.GetEntries(ItemHistoryFilter.Drops));
        Assert.Equal(ItemEventKind.Store, drop.Kind);
        Assert.Equal(11, drop.TotalAfter);
    }

    [Fact]
    public void DisplayName_UsesInjectedResolver()
    {
        (ItemEventLedger ledger, PossessionTracker possession) = Setup();
        ledger.Append(Event(100, 1, ItemEventFixtures.World, ItemEventFixtures.Hotbar0, ItemEventKind.Pickup));

        var projection = new ItemHistoryProjection(ledger, possession, _ => "Flint");
        Assert.Equal("Flint", Assert.Single(projection.GetEntries()).DisplayName);
    }

    [Fact]
    public void Baseline_FollowsPossessionReset()
    {
        (ItemEventLedger ledger, PossessionTracker possession) = Setup();
        ledger.Append(Event(100, 5, ItemEventFixtures.World, ItemEventFixtures.Hotbar0, ItemEventKind.Pickup));
        var projection = new ItemHistoryProjection(ledger, possession);

        possession.ResetTo(new Dictionary<ItemKey, int> { [ItemEventFixtures.Flint] = 100 });

        Assert.Equal(105, Assert.Single(projection.GetEntries()).TotalAfter);
    }

    [Fact]
    public void EmptyLedger_ReturnsEmpty()
    {
        (ItemEventLedger ledger, PossessionTracker possession) = Setup();
        Assert.Empty(new ItemHistoryProjection(ledger, possession).GetEntries());
    }
}
