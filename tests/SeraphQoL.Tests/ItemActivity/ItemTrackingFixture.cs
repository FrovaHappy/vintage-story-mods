using SeraphQoL.Inventory.ItemEvents;

namespace SeraphQoL.Tests;

internal static class ItemTrackingFixture
{
    internal static (ItemTrackingSystem Tracking, ItemEventLedger Ledger, PossessionTracker Possession) Create(
        int ledgerCapacity = 50)
    {
        var ledger = new ItemEventLedger(ledgerCapacity);
        var possession = new PossessionTracker();
        return (new ItemTrackingSystem(ledger, possession), ledger, possession);
    }

    internal static ItemEvent Event(long timestampMs, ItemEventKind kind, ItemEndpoint source, ItemEndpoint destination, int quantity) =>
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
}
