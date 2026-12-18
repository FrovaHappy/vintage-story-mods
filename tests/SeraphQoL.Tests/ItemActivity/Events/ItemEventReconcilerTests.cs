using SeraphQoL.Inventory.ItemEvents;
using Xunit;

namespace SeraphQoL.Tests;

public class ItemEventReconcilerTests
{
    [Fact]
    public void Reconcile_EmptyInput_ReturnsNoEvents()
    {
        Assert.Empty(ItemEventReconciler.Reconcile([]));
    }

    [Fact]
    public void Reconcile_NullInput_Throws()
    {
        Assert.Throws<ArgumentNullException>(() => ItemEventReconciler.Reconcile(null!));
    }

    [Theory]
    [InlineData(0)]
    [InlineData(-1)]
    public void Reconcile_InvalidQuantitiesAreFiltered(int quantity)
    {
        var events = ItemEventReconciler.Reconcile([
            ItemEventFixtures.Obs(100, ItemEventFixtures.Flint, quantity, ItemEventFixtures.World, ItemObservationDirection.LeavingPlayer, ItemObservationOrigin.Direct),
            ItemEventFixtures.Obs(110, ItemEventFixtures.Flint, quantity, ItemEventFixtures.Hotbar0, ItemObservationDirection.EnteringPlayer),
        ]);

        Assert.Empty(events);
    }

    [Fact]
    public void Reconcile_InvalidItemIsFiltered()
    {
        var invalid = new ItemKey("101", "item", "", "");

        var events = ItemEventReconciler.Reconcile([
            ItemEventFixtures.Obs(100, invalid, 1, ItemEventFixtures.World, ItemObservationDirection.LeavingPlayer, ItemObservationOrigin.Direct),
            ItemEventFixtures.Obs(110, invalid, 1, ItemEventFixtures.Hotbar0, ItemObservationDirection.EnteringPlayer),
        ]);

        Assert.Empty(events);
    }

    [Fact]
    public void Reconcile_NullItemIsFiltered()
    {
        var events = ItemEventReconciler.Reconcile([
            ItemEventFixtures.Obs(100, null!, 1, ItemEventFixtures.World, ItemObservationDirection.LeavingPlayer, ItemObservationOrigin.Direct),
            ItemEventFixtures.Obs(110, null!, 1, ItemEventFixtures.Hotbar0, ItemObservationDirection.EnteringPlayer),
        ]);

        Assert.Empty(events);
    }

    [Fact]
    public void Reconcile_UnknownEndpointKindIsFiltered()
    {
        var unknown = new ItemEndpoint(ItemEndpointKind.Unknown, "unknown", null, null, null);

        var events = ItemEventReconciler.Reconcile([
            ItemEventFixtures.Obs(100, ItemEventFixtures.Flint, 1, unknown, ItemObservationDirection.LeavingPlayer, ItemObservationOrigin.Direct),
            ItemEventFixtures.Obs(110, ItemEventFixtures.Flint, 1, ItemEventFixtures.Hotbar0, ItemObservationDirection.EnteringPlayer),
        ]);

        Assert.Empty(events);
    }

    [Fact]
    public void Reconcile_UnpairedEnteringLeg_IsDiscarded()
    {
        var events = ItemEventReconciler.Reconcile([
            ItemEventFixtures.Obs(100, ItemEventFixtures.Flint, 1, ItemEventFixtures.Hotbar0, ItemObservationDirection.EnteringPlayer),
        ]);

        Assert.Empty(events);
    }

    [Theory]
    [InlineData(ItemObservationOrigin.Inferred)]
    [InlineData(ItemObservationOrigin.Mod)]
    [InlineData(ItemObservationOrigin.Server)]
    public void Reconcile_SingleNonDirectLeavingLeg_IsNotADrop(ItemObservationOrigin origin)
    {
        var events = ItemEventReconciler.Reconcile([
            ItemEventFixtures.Obs(100, ItemEventFixtures.Flint, 1, ItemEventFixtures.Hotbar0, ItemObservationDirection.LeavingPlayer, origin),
        ]);

        Assert.Empty(events);
    }

    [Fact]
    public void Reconcile_DirectLeavingLeg_EmitsSingleDropToWorld()
    {
        var events = ItemEventReconciler.Reconcile(ItemEventFixtures.DirectDrop());

        var drop = Assert.Single(events);
        Assert.Equal(ItemEventKind.Drop, drop.Kind);
        Assert.True(drop.Visible);
        Assert.Equal(ItemEventFixtures.Hotbar0, drop.Source);
        Assert.Equal(ItemEndpointKind.World, drop.Destination.Kind);
        Assert.Equal(2, drop.Quantity);
        Assert.Equal(100, drop.TimestampMs);
        Assert.Equal(ItemEventOrigin.Direct, drop.Origin);
        Assert.NotEqual(Guid.Empty, drop.EventId);
    }

    [Fact]
    public void Reconcile_CorrelationMismatchOnBothLegs_DoesNotPair()
    {
        var events = ItemEventReconciler.Reconcile([
            ItemEventFixtures.Obs(100, ItemEventFixtures.Flint, 1, ItemEventFixtures.World, ItemObservationDirection.LeavingPlayer, ItemObservationOrigin.Direct, correlationId: "a"),
            ItemEventFixtures.Obs(110, ItemEventFixtures.Flint, 1, ItemEventFixtures.Hotbar0, ItemObservationDirection.EnteringPlayer, correlationId: "b"),
        ]);

        Assert.Empty(events);
    }

    [Fact]
    public void Reconcile_PairPreservesIdsFromSourceWhenDestinationEmpty()
    {
        var events = ItemEventReconciler.Reconcile([
            ItemEventFixtures.Obs(100, ItemEventFixtures.Flint, 1, ItemEventFixtures.World, ItemObservationDirection.LeavingPlayer, ItemObservationOrigin.Direct, correlationId: "corr-1", transactionId: "tx-1"),
            ItemEventFixtures.Obs(110, ItemEventFixtures.Flint, 1, ItemEventFixtures.Hotbar0, ItemObservationDirection.EnteringPlayer),
        ]);

        var pickup = Assert.Single(events);
        Assert.Equal("corr-1", pickup.CorrelationId);
        Assert.Equal("tx-1", pickup.TransactionId);
    }

    [Fact]
    public void Reconcile_PairPreservesIdsFromDestinationWhenPresent()
    {
        var events = ItemEventReconciler.Reconcile([
            ItemEventFixtures.Obs(100, ItemEventFixtures.Flint, 1, ItemEventFixtures.World, ItemObservationDirection.LeavingPlayer, ItemObservationOrigin.Direct),
            ItemEventFixtures.Obs(110, ItemEventFixtures.Flint, 1, ItemEventFixtures.Hotbar0, ItemObservationDirection.EnteringPlayer, correlationId: "corr-2", transactionId: "tx-2"),
        ]);

        var pickup = Assert.Single(events);
        Assert.Equal("corr-2", pickup.CorrelationId);
        Assert.Equal("tx-2", pickup.TransactionId);
        Assert.Equal(110, pickup.TimestampMs);
    }

    [Fact]
    public void Reconcile_InputOrderDoesNotMatter_DestinationLegStillCompletesPickup()
    {
        var observations = ItemEventFixtures.WorldPickup().Reverse().ToList();

        var events = ItemEventReconciler.Reconcile(observations);

        var pickup = Assert.Single(events);
        Assert.Equal(ItemEventKind.Pickup, pickup.Kind);
        Assert.Equal(110, pickup.TimestampMs);
    }

    [Fact]
    public void Reconcile_QuantityMismatch_ProducesNoPartialEvent()
    {
        Assert.Empty(ItemEventReconciler.Reconcile(ItemEventFixtures.QuantityMismatch()));
    }

    [Fact]
    public void Reconcile_TwoPickups_AreNotMergedAndHaveDistinctIds()
    {
        var events = ItemEventReconciler.Reconcile(ItemEventFixtures.TwoPickups());

        Assert.Equal(2, events.Count);
        Assert.All(events, e => Assert.Equal(ItemEventKind.Pickup, e.Kind));
        Assert.Equal([5, 2], events.Select(e => e.Quantity).ToArray());
        Assert.NotEqual(events[0].EventId, events[1].EventId);
    }

    [Fact]
    public void Reconcile_InternalDirectionPair_IsInternalMoveNotVisible()
    {
        var events = ItemEventReconciler.Reconcile(ItemEventFixtures.InternalMoveInternalDirections());

        var move = Assert.Single(events);
        Assert.Equal(ItemEventKind.InternalMove, move.Kind);
        Assert.False(move.Visible);
        Assert.Equal(ItemEventFixtures.Hotbar0, move.Source);
        Assert.Equal(ItemEventFixtures.Backpack0, move.Destination);
    }

    [Fact]
    public void Reconcile_PairOrigin_UsesStrongestProvenance()
    {
        var events = ItemEventReconciler.Reconcile([
            ItemEventFixtures.Obs(100, ItemEventFixtures.Flint, 1, ItemEventFixtures.World, ItemObservationDirection.LeavingPlayer, ItemObservationOrigin.Server),
            ItemEventFixtures.Obs(110, ItemEventFixtures.Flint, 1, ItemEventFixtures.Hotbar0, ItemObservationDirection.EnteringPlayer, ItemObservationOrigin.Inferred),
        ]);

        var pickup = Assert.Single(events);
        Assert.Equal(ItemEventOrigin.Server, pickup.Origin);
    }

    [Fact]
    public void Reconcile_CraftPair_IsCraftNotVisible()
    {
        var events = ItemEventReconciler.Reconcile(ItemEventFixtures.CraftPair());

        var craft = Assert.Single(events);
        Assert.Equal(ItemEventKind.Craft, craft.Kind);
        Assert.False(craft.Visible);
        Assert.Equal("craft-1", craft.TransactionId);
    }

    [Fact]
    public void Reconcile_AggregatedDestination_CoveredByMultipleSourceLegs()
    {
        // World despawn legs arrive per entity (qty 1 each) while the
        // inventory gain leg is the total picked up between monitor scans.
        var observations = new[]
        {
            ItemEventFixtures.Obs(100, ItemEventFixtures.Flint, 1, ItemEventFixtures.World, ItemObservationDirection.LeavingPlayer),
            ItemEventFixtures.Obs(200, ItemEventFixtures.Flint, 1, ItemEventFixtures.World, ItemObservationDirection.LeavingPlayer),
            ItemEventFixtures.Obs(300, ItemEventFixtures.Flint, 1, ItemEventFixtures.World, ItemObservationDirection.LeavingPlayer),
            ItemEventFixtures.Obs(400, ItemEventFixtures.Flint, 3, ItemEventFixtures.Hotbar0, ItemObservationDirection.EnteringPlayer),
        };

        var events = ItemEventReconciler.Reconcile(observations);

        var pickup = Assert.Single(events);
        Assert.Equal(ItemEventKind.Pickup, pickup.Kind);
        Assert.Equal(3, pickup.Quantity);
        Assert.Equal(ItemEventFixtures.World, pickup.Source);
        Assert.Equal(ItemEventFixtures.Hotbar0, pickup.Destination);
        Assert.Equal(400, pickup.TimestampMs);
    }

    [Fact]
    public void Reconcile_SourceLeg_SplitsAcrossDestinations()
    {
        var observations = new[]
        {
            ItemEventFixtures.Obs(100, ItemEventFixtures.Flint, 3, ItemEventFixtures.World, ItemObservationDirection.LeavingPlayer),
            ItemEventFixtures.Obs(200, ItemEventFixtures.Flint, 1, ItemEventFixtures.Hotbar0, ItemObservationDirection.EnteringPlayer),
            ItemEventFixtures.Obs(300, ItemEventFixtures.Flint, 2, ItemEventFixtures.Hotbar1, ItemObservationDirection.EnteringPlayer),
        };

        var events = ItemEventReconciler.Reconcile(observations);

        Assert.Equal(2, events.Count);
        Assert.Equal(1, events[0].Quantity);
        Assert.Equal(ItemEventFixtures.Hotbar0, events[0].Destination);
        Assert.Equal(2, events[1].Quantity);
        Assert.Equal(ItemEventFixtures.Hotbar1, events[1].Destination);
    }

    [Fact]
    public void ReconcileBatch_InsufficientCoverage_NoEventAndLegsUnmatched()
    {
        var observations = new[]
        {
            ItemEventFixtures.Obs(100, ItemEventFixtures.Flint, 1, ItemEventFixtures.World, ItemObservationDirection.LeavingPlayer),
            ItemEventFixtures.Obs(200, ItemEventFixtures.Flint, 1, ItemEventFixtures.World, ItemObservationDirection.LeavingPlayer),
            ItemEventFixtures.Obs(300, ItemEventFixtures.Flint, 3, ItemEventFixtures.Hotbar0, ItemObservationDirection.EnteringPlayer),
        };

        var result = ItemEventReconciler.ReconcileBatch(observations);

        Assert.Empty(result.Events);
        Assert.Equal(3, result.Unmatched.Count);
    }

    [Fact]
    public void ReconcileBatch_GroupQuantityMismatch_NoEventAndLegsUnmatched()
    {
        var observations = new[]
        {
            ItemEventFixtures.Obs(100, ItemEventFixtures.Flint, 5, ItemEventFixtures.World, ItemObservationDirection.LeavingPlayer),
            ItemEventFixtures.Obs(200, ItemEventFixtures.Flint, 3, ItemEventFixtures.Hotbar0, ItemObservationDirection.EnteringPlayer),
        };

        var result = ItemEventReconciler.ReconcileBatch(observations);

        Assert.Empty(result.Events);
        Assert.Equal(2, result.Unmatched.Count);
        Assert.Contains(result.Unmatched, o => o.Direction == ItemObservationDirection.LeavingPlayer && o.Quantity == 5);
        Assert.Contains(result.Unmatched, o => o.Direction == ItemObservationDirection.EnteringPlayer && o.Quantity == 3);
    }
}
