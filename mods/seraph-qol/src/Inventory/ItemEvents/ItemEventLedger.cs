namespace SeraphQoL.Inventory.ItemEvents;

/// <summary>
/// Append-only store of canonical <see cref="ItemEvent"/>s. It never merges,
/// reorders or computes totals: history and notifications are projections
/// over this ledger. Capacity is circular; the oldest events drop first.
/// Events older than a retention window can be pruned by age; callers that
/// compute totals from a possession baseline must fold pruned possession
/// deltas into that baseline (see <see cref="ItemTrackingSystem.PruneExpired"/>).
/// </summary>
public sealed class ItemEventLedger
{
    private readonly Queue<ItemEvent> _events = new();

    public ItemEventLedger(int capacity = 50)
    {
        Capacity = Math.Max(1, capacity);
    }

    public int Capacity { get; }

    public int Count => _events.Count;

    /// <summary>Monotonic change counter, bumped on every append/clear. Lets projections cache.</summary>
    public long Version { get; private set; }

    public event Action? Cleared;

    /// <summary>
    /// Appends an event, evicting the oldest events beyond capacity. Returns
    /// the evicted events in insertion order (empty when nothing was evicted)
    /// so callers computing totals from a possession baseline can fold their
    /// deltas into that baseline, exactly like <see cref="PruneExpired"/>.
    /// </summary>
    public IReadOnlyList<ItemEvent> Append(ItemEvent itemEvent)
    {
        ArgumentNullException.ThrowIfNull(itemEvent);

        _events.Enqueue(itemEvent);
        List<ItemEvent>? evicted = null;
        while (_events.Count > Capacity)
        {
            evicted ??= new List<ItemEvent>();
            evicted.Add(_events.Dequeue());
        }

        Version++;
        if (evicted == null) return Array.Empty<ItemEvent>();
        return evicted;
    }

    /// <summary>
    /// Removes expired accumulated chains. Events of the same item, kind and
    /// possession sign form a chain while consecutive events are at most
    /// <paramref name="retentionMs"/> apart: each new event restarts the
    /// chain's lifetime clock, the whole chain lives until the latest event
    /// is older than the retention (strictly), and then vanishes together.
    /// A gap larger than the retention breaks the chain, and the aged-out
    /// segment is removed on its own. Sign-less events never chain. Returns
    /// the removed events in insertion order; the version only advances
    /// when something was actually removed.
    /// </summary>
    public IReadOnlyList<ItemEvent> PruneExpired(long nowMs, long retentionMs)
    {
        long retention = Math.Max(0, retentionMs);
        long cutoffMs = nowMs - retention;

        var removedIds = new HashSet<Guid>();
        var openSegments = new Dictionary<RetentionGroup, List<ItemEvent>>();
        var lastTimestampByGroup = new Dictionary<RetentionGroup, long>();

        void CloseSegment(List<ItemEvent> segment)
        {
            if (segment[^1].TimestampMs >= cutoffMs) return;
            foreach (ItemEvent itemEvent in segment)
            {
                removedIds.Add(itemEvent.EventId);
            }
        }

        var ordered = _events
            .Select((itemEvent, index) => (itemEvent, index))
            .OrderBy(pair => pair.itemEvent.TimestampMs)
            .ThenBy(pair => pair.index);
        foreach ((ItemEvent itemEvent, _) in ordered)
        {
            RetentionGroup group = RetentionGroup.For(itemEvent);
            if (!openSegments.TryGetValue(group, out List<ItemEvent>? segment))
            {
                segment = new List<ItemEvent>();
                openSegments[group] = segment;
            }
            else if (itemEvent.TimestampMs - lastTimestampByGroup[group] > retention)
            {
                CloseSegment(segment);
                segment.Clear();
            }

            segment.Add(itemEvent);
            lastTimestampByGroup[group] = itemEvent.TimestampMs;
        }

        foreach (List<ItemEvent> segment in openSegments.Values)
        {
            CloseSegment(segment);
        }

        if (removedIds.Count == 0) return new List<ItemEvent>();

        var removed = new List<ItemEvent>();
        var remaining = new List<ItemEvent>(_events.Count);
        foreach (ItemEvent itemEvent in _events)
        {
            if (removedIds.Contains(itemEvent.EventId))
            {
                removed.Add(itemEvent);
            }
            else
            {
                remaining.Add(itemEvent);
            }
        }

        _events.Clear();
        foreach (ItemEvent itemEvent in remaining)
        {
            _events.Enqueue(itemEvent);
        }

        Version++;
        return removed;
    }

    private static int SignedDelta(ItemEvent itemEvent)
    {
        bool sourceIsPossession = ItemEventReconciler.IsPossession(itemEvent.Source.Kind);
        bool destinationIsPossession = ItemEventReconciler.IsPossession(itemEvent.Destination.Kind);

        if (destinationIsPossession && !sourceIsPossession) return itemEvent.Quantity;
        if (sourceIsPossession && !destinationIsPossession) return -itemEvent.Quantity;
        return 0;
    }

    private readonly record struct RetentionGroup(ItemKey Item, ItemEventKind Kind, int Sign, Guid Singleton)
    {
        public static RetentionGroup For(ItemEvent itemEvent)
        {
            int sign = Math.Sign(SignedDelta(itemEvent));
            return sign == 0
                ? new RetentionGroup(itemEvent.Item, itemEvent.Kind, sign, itemEvent.EventId)
                : new RetentionGroup(itemEvent.Item, itemEvent.Kind, sign, Guid.Empty);
        }
    }

    /// <summary>Insertion-ordered copy of the current events. Mutating the result cannot affect the ledger.</summary>
    public IReadOnlyList<ItemEvent> Snapshot() => _events.ToArray();

    public void Clear()
    {
        _events.Clear();
        Version++;
        Cleared?.Invoke();
    }
}
