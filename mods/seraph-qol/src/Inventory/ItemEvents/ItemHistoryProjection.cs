namespace SeraphQoL.Inventory.ItemEvents;

/// <summary>Domain filter for the item history view.</summary>
public enum ItemHistoryFilter
{
    All,
    Pickups,
    Drops
}

/// <summary>
/// Projects the canonical ledger into history rows. Running possession totals start
/// from the tracker's baseline (seeded at world init, reseeded when history is
/// cleared) and apply every ledger event in insertion order (invisible events
/// included, they net to zero for possession); only visible events produce rows.
/// </summary>
public sealed class ItemHistoryProjection
{
    private readonly ItemEventLedger _ledger;
    private readonly PossessionTracker _possession;
    private readonly Func<ItemKey, string>? _displayNameResolver;

    public ItemHistoryProjection(
        ItemEventLedger ledger,
        PossessionTracker possession,
        Func<ItemKey, string>? displayNameResolver = null)
    {
        _ledger = ledger ?? throw new ArgumentNullException(nameof(ledger));
        _possession = possession ?? throw new ArgumentNullException(nameof(possession));
        _displayNameResolver = displayNameResolver;
    }

    public IReadOnlyList<ItemHistoryEntry> GetEntries(ItemHistoryFilter filter = ItemHistoryFilter.All)
    {
        var running = new Dictionary<ItemKey, int>(_possession.SnapshotTotals());
        var entries = new List<ItemHistoryEntry>();

        foreach (ItemEvent itemEvent in _ledger.Snapshot())
        {
            int delta = SignedDelta(itemEvent);
            int totalAfter = running.GetValueOrDefault(itemEvent.Item) + delta;
            running[itemEvent.Item] = totalAfter;

            if (!itemEvent.Visible) continue;
            if (filter == ItemHistoryFilter.Pickups && delta <= 0) continue;
            if (filter == ItemHistoryFilter.Drops && delta >= 0) continue;

            entries.Add(new ItemHistoryEntry(
                itemEvent.EventId,
                itemEvent.TimestampMs,
                itemEvent.Item,
                ResolveDisplayName(itemEvent.Item),
                itemEvent.Quantity,
                itemEvent.Kind,
                totalAfter,
                itemEvent.Source,
                itemEvent.Destination,
                SignOf(delta)));
        }

        entries.Reverse();
        return entries;
    }

    /// <summary>
    /// Signed possession delta of an event: positive when it enters possession,
    /// negative when it leaves, zero for internal or non-possession transfers.
    /// </summary>
    internal static int SignedDelta(ItemEvent itemEvent)
    {
        bool sourceIsPossession = ItemEventReconciler.IsPossession(itemEvent.Source.Kind);
        bool destinationIsPossession = ItemEventReconciler.IsPossession(itemEvent.Destination.Kind);

        if (destinationIsPossession && !sourceIsPossession) return itemEvent.Quantity;
        if (sourceIsPossession && !destinationIsPossession) return -itemEvent.Quantity;
        return 0;
    }

    internal static string SignOf(int delta) => delta > 0 ? "+" : delta < 0 ? "-" : string.Empty;

    private string ResolveDisplayName(ItemKey item)
    {
        string? resolved = _displayNameResolver?.Invoke(item);
        if (!string.IsNullOrWhiteSpace(resolved)) return resolved;

        return !string.IsNullOrWhiteSpace(item.Code) ? item.Code : item.ItemId;
    }
}
