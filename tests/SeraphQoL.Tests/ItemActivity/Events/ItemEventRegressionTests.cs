using SeraphQoL.Inventory.ItemEvents;
using Xunit;

namespace SeraphQoL.Tests;

/// <summary>Regression scenarios from odd/tasks/archive/item-event-history.md, exercised through synthetic fixtures.</summary>
public class ItemEventRegressionTests
{
    [Fact]
    public void Regression1_CreativeOpenClose_ProducesNoEvents()
    {
        Assert.Empty(ItemEventReconciler.Reconcile(ItemEventFixtures.CreativeOpenClose()));
    }

    [Fact]
    public void Regression2_VendorOpenClose_ProducesNoEvents()
    {
        Assert.Empty(ItemEventReconciler.Reconcile(ItemEventFixtures.VendorOpenClose()));
    }

    [Fact]
    public void Regression3_TradePair_ProducesSingleTradeEvent()
    {
        var events = ItemEventReconciler.Reconcile(ItemEventFixtures.TradePair());

        var trade = Assert.Single(events);
        Assert.Equal(ItemEventKind.Trade, trade.Kind);
        Assert.True(trade.Visible);
        Assert.Equal(ItemEventFixtures.TradeVendor, trade.Source);
        Assert.Equal(ItemEventFixtures.Backpack0, trade.Destination);
    }

    [Fact]
    public void Regression4_WorldPickup_ProducesSinglePickupWithPositiveQuantity()
    {
        var events = ItemEventReconciler.Reconcile(ItemEventFixtures.WorldPickup());

        var pickup = Assert.Single(events);
        Assert.Equal(ItemEventKind.Pickup, pickup.Kind);
        Assert.True(pickup.Visible);
        Assert.Equal(5, pickup.Quantity);
        Assert.Equal(ItemEventFixtures.World, pickup.Source);
        Assert.Equal(ItemEventFixtures.Hotbar0, pickup.Destination);
        Assert.Equal("pickup-1", pickup.CorrelationId);
    }

    [Fact]
    public void Regression5_DropAndRepickup_ProducesOneDropAndOnePickup()
    {
        var events = ItemEventReconciler.Reconcile(ItemEventFixtures.DropAndRepickup());

        Assert.Equal(2, events.Count);
        Assert.Equal(ItemEventKind.Drop, events[0].Kind);
        Assert.Equal(ItemEventKind.Pickup, events[1].Kind);
        Assert.All(events, e => Assert.Equal(2, e.Quantity));
        Assert.NotEqual(events[0].EventId, events[1].EventId);
    }

    [Fact]
    public void Regression6_InternalMove_IsRetainedButNotVisible()
    {
        var events = ItemEventReconciler.Reconcile(ItemEventFixtures.InternalMove());

        var move = Assert.Single(events);
        Assert.Equal(ItemEventKind.InternalMove, move.Kind);
        Assert.False(move.Visible);
    }

    [Fact]
    public void Regression7_ContainerStore_UsesPlayerAndContainerEndpoints()
    {
        var events = ItemEventReconciler.Reconcile(ItemEventFixtures.ContainerStore());

        var store = Assert.Single(events);
        Assert.Equal(ItemEventKind.Store, store.Kind);
        Assert.True(store.Visible);
        Assert.Equal(ItemEventFixtures.Backpack0, store.Source);
        Assert.Equal(ItemEventFixtures.ContainerChest, store.Destination);
    }

    [Fact]
    public void Regression7_ContainerRetrieve_UsesContainerAndPlayerEndpoints()
    {
        var events = ItemEventReconciler.Reconcile(ItemEventFixtures.ContainerRetrieve());

        var retrieve = Assert.Single(events);
        Assert.Equal(ItemEventKind.Retrieve, retrieve.Kind);
        Assert.True(retrieve.Visible);
        Assert.Equal(ItemEventFixtures.ContainerChest, retrieve.Source);
        Assert.Equal(ItemEventFixtures.Backpack0, retrieve.Destination);
    }

    [Fact]
    public void Regression8_BackpackRewriteSameEndpoint_ProducesNoRemoveAddEvents()
    {
        Assert.Empty(ItemEventReconciler.Reconcile(ItemEventFixtures.BackpackRewrite()));
    }

    [Fact]
    public void Regression9_TwoPickups_StayTwoCanonicalEvents()
    {
        var events = ItemEventReconciler.Reconcile(ItemEventFixtures.TwoPickups());

        Assert.Equal(2, events.Count(e => e.Kind == ItemEventKind.Pickup));
    }
}
