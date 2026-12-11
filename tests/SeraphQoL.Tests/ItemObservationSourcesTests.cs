using SeraphQoL.Inventory.ItemEvents;
using Xunit;

namespace SeraphQoL.Tests;

public class ItemObservationSourcesTests
{
    private static ObservedSlot Slot(ItemEndpoint endpoint, ItemKey? item, int quantity) => new(endpoint, item, quantity);

    [Fact]
    public void Diff_NoChange_ReturnsEmpty()
    {
        var previous = new[] { Slot(ItemEventFixtures.Hotbar0, ItemEventFixtures.Flint, 5) };
        var current = new[] { Slot(ItemEventFixtures.Hotbar0, ItemEventFixtures.Flint, 5) };

        Assert.Empty(ItemObservationSources.Diff(previous, current, timestampMs: 100));
    }

    [Fact]
    public void Diff_GainInEmptySlot_EmitsEnteringLeg()
    {
        var previous = new[] { Slot(ItemEventFixtures.Hotbar0, null, 0) };
        var current = new[] { Slot(ItemEventFixtures.Hotbar0, ItemEventFixtures.Flint, 5) };

        ItemObservation obs = Assert.Single(ItemObservationSources.Diff(previous, current, 100));

        Assert.Equal(ItemObservationDirection.EnteringPlayer, obs.Direction);
        Assert.Equal(5, obs.Quantity);
        Assert.Equal(ItemEventFixtures.Hotbar0, obs.Endpoint);
        Assert.Equal(100, obs.TimestampMs);
    }

    [Fact]
    public void Diff_LossFromSlot_EmitsLeavingLeg()
    {
        var previous = new[] { Slot(ItemEventFixtures.Hotbar0, ItemEventFixtures.Flint, 5) };
        var current = new[] { Slot(ItemEventFixtures.Hotbar0, null, 0) };

        ItemObservation obs = Assert.Single(ItemObservationSources.Diff(previous, current, 100));

        Assert.Equal(ItemObservationDirection.LeavingPlayer, obs.Direction);
        Assert.Equal(5, obs.Quantity);
    }

    [Fact]
    public void Diff_SameSlotQuantityChange_EmitsOnlyDelta()
    {
        var previous = new[] { Slot(ItemEventFixtures.Hotbar0, ItemEventFixtures.Flint, 3) };
        var gained = new[] { Slot(ItemEventFixtures.Hotbar0, ItemEventFixtures.Flint, 5) };
        var lost = new[] { Slot(ItemEventFixtures.Hotbar0, ItemEventFixtures.Flint, 2) };

        ItemObservation gain = Assert.Single(ItemObservationSources.Diff(previous, gained, 100));
        Assert.Equal(ItemObservationDirection.EnteringPlayer, gain.Direction);
        Assert.Equal(2, gain.Quantity);

        ItemObservation loss = Assert.Single(ItemObservationSources.Diff(previous, lost, 100));
        Assert.Equal(ItemObservationDirection.LeavingPlayer, loss.Direction);
        Assert.Equal(1, loss.Quantity);
    }

    [Fact]
    public void Diff_KeyReplacedInSlot_EmitsBothLegs()
    {
        var previous = new[] { Slot(ItemEventFixtures.Hotbar0, ItemEventFixtures.Flint, 4) };
        var current = new[] { Slot(ItemEventFixtures.Hotbar0, ItemEventFixtures.Stick, 2) };

        var obs = ItemObservationSources.Diff(previous, current, 100);

        Assert.Equal(2, obs.Count);
        Assert.Contains(obs, o => o.Direction == ItemObservationDirection.LeavingPlayer
            && o.Item == ItemEventFixtures.Flint && o.Quantity == 4);
        Assert.Contains(obs, o => o.Direction == ItemObservationDirection.EnteringPlayer
            && o.Item == ItemEventFixtures.Stick && o.Quantity == 2);
    }

    [Fact]
    public void Diff_InternalMove_EmitsComplementaryLegs()
    {
        var previous = new[]
        {
            Slot(ItemEventFixtures.Hotbar0, ItemEventFixtures.Stick, 1),
            Slot(ItemEventFixtures.Backpack0, null, 0),
        };
        var current = new[]
        {
            Slot(ItemEventFixtures.Hotbar0, null, 0),
            Slot(ItemEventFixtures.Backpack0, ItemEventFixtures.Stick, 1),
        };

        var obs = ItemObservationSources.Diff(previous, current, 100);

        Assert.Equal(2, obs.Count);
        Assert.Contains(obs, o => o.Direction == ItemObservationDirection.LeavingPlayer
            && o.Endpoint == ItemEventFixtures.Hotbar0);
        Assert.Contains(obs, o => o.Direction == ItemObservationDirection.EnteringPlayer
            && o.Endpoint == ItemEventFixtures.Backpack0);

        // The reconciler turns the complementary legs into one invisible InternalMove.
        var events = ItemEventReconciler.Reconcile(obs);
        var moved = Assert.Single(events);
        Assert.Equal(ItemEventKind.InternalMove, moved.Kind);
        Assert.False(moved.Visible);
    }

    [Fact]
    public void ComputeTotals_SumsValidSlotsAndIgnoresEmpty()
    {
        var slots = new[]
        {
            Slot(ItemEventFixtures.Hotbar0, ItemEventFixtures.Flint, 5),
            Slot(ItemEventFixtures.Backpack0, ItemEventFixtures.Flint, 3),
            Slot(ItemEventFixtures.Character, ItemEventFixtures.Shirt, 1),
            Slot(ItemEventFixtures.Hotbar1, null, 0),
        };

        IReadOnlyDictionary<ItemKey, int> totals = ItemObservationSources.ComputeTotals(slots);

        Assert.Equal(8, totals[ItemEventFixtures.Flint]);
        Assert.Equal(1, totals[ItemEventFixtures.Shirt]);
        Assert.Equal(2, totals.Count);
    }
}
