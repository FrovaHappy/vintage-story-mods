namespace SeraphQoL.Inventory.ItemEvents;

/// <summary>
/// Visual-only projection of visible ledger events into notifications.
/// Grouping merges consecutive entries for display only; the ledger and
/// tracking never merge events. Totals are recomputed from the possession
/// baseline plus every event (including invisible ones) on each read.
/// </summary>
public sealed class ItemNotificationProjection
{
    public const int DefaultMergeWindowMs = 3000;
    public const int DefaultMaxEntries = 32;

    private sealed class Group
    {
        public required Guid EventId { get; init; }
        public required long TimestampMs { get; init; }
        public long OldestTimestampMs { get; set; }
        public required ItemKey Item { get; init; }
        public required string DisplayName { get; init; }
        public int Quantity { get; set; }
        public required int TotalAfter { get; init; }
        public required ItemEventKind Kind { get; init; }
        public required string Sign { get; init; }
    }

    private readonly ItemEventLedger _ledger;
    private readonly PossessionTracker _possession;
    private readonly Func<ItemKey, string>? _displayNameResolver;
    private readonly int _mergeWindowMs;
    private readonly int _maxEntries;

    public ItemNotificationProjection(
        ItemEventLedger ledger,
        PossessionTracker possession,
        Func<ItemKey, string>? displayNameResolver = null,
        int mergeWindowMs = DefaultMergeWindowMs,
        int maxEntries = DefaultMaxEntries)
    {
        _ledger = ledger ?? throw new ArgumentNullException(nameof(ledger));
        _possession = possession ?? throw new ArgumentNullException(nameof(possession));
        _displayNameResolver = displayNameResolver;
        _mergeWindowMs = Math.Max(0, mergeWindowMs);
        _maxEntries = Math.Max(1, maxEntries);
    }

    public IReadOnlyList<ItemNotification> GetNotifications()
    {
        Dictionary<ItemKey, int> totals = new(_possession.SnapshotTotals());
        IReadOnlyList<ItemEvent> events = _ledger.Snapshot();

        var computed = new List<(ItemEvent Event, int TotalAfter, string Sign)>(events.Count);
        foreach (ItemEvent e in events)
        {
            int delta = SignedDelta(e);
            int totalAfter = (totals.TryGetValue(e.Item, out int current) ? current : 0) + delta;
            totals[e.Item] = totalAfter;
            computed.Add((e, totalAfter, SignOf(delta)));
        }

        var groups = new List<Group>();
        for (int i = computed.Count - 1; i >= 0; i--)
        {
            (ItemEvent e, int totalAfter, string sign) = computed[i];
            if (!e.Visible) continue;

            Group? group = groups.FirstOrDefault(g =>
                g.Item.Equals(e.Item)
                && g.Kind == e.Kind
                && g.Sign == sign
                && g.OldestTimestampMs - e.TimestampMs <= _mergeWindowMs);

            if (group != null)
            {
                group.Quantity += e.Quantity;
                group.OldestTimestampMs = e.TimestampMs;
            }
            else
            {
                groups.Add(new Group
                {
                    EventId = e.EventId,
                    TimestampMs = e.TimestampMs,
                    OldestTimestampMs = e.TimestampMs,
                    Item = e.Item,
                    DisplayName = ResolveDisplayName(e.Item),
                    Quantity = e.Quantity,
                    TotalAfter = totalAfter,
                    Kind = e.Kind,
                    Sign = sign,
                });
            }
        }

        return groups
            .Take(_maxEntries)
            .Select(g => new ItemNotification(g.EventId, g.TimestampMs, g.Item, g.DisplayName, g.Quantity, g.TotalAfter, g.Kind, g.Sign))
            .ToArray();
    }

    private string ResolveDisplayName(ItemKey item)
    {
        string? resolved = _displayNameResolver?.Invoke(item);
        if (!string.IsNullOrWhiteSpace(resolved)) return resolved!;
        return string.IsNullOrWhiteSpace(item.Code) ? item.ItemId : item.Code;
    }

    private static int SignedDelta(ItemEvent e)
    {
        int delta = 0;
        if (ItemEventReconciler.IsPossession(e.Destination.Kind)) delta += e.Quantity;
        if (ItemEventReconciler.IsPossession(e.Source.Kind)) delta -= e.Quantity;
        return delta;
    }

    private static string SignOf(int delta) => delta > 0 ? "+" : delta < 0 ? "-" : " ";
}
