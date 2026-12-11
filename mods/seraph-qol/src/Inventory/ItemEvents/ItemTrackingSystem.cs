namespace SeraphQoL.Inventory.ItemEvents;

/// <summary>
/// Feeds queued observations into <see cref="ItemEventReconciler"/> as soon
/// as they arrive and appends the resulting canonical events to the ledger.
/// A pair is emitted in the first flush that completes it; legs without a
/// counterpart in the same flush are discarded. Nothing is merged here either.
/// </summary>
public sealed class ItemTrackingSystem
{
    private readonly ItemEventLedger _ledger;
    private readonly PossessionTracker _possession;
    private readonly List<ItemObservation> _pending = new();
    private readonly List<DirectDropShadow> _directDropShadows = new();

    private sealed class DirectDropShadow
    {
        public required ItemKey Item { get; init; }
        public required ItemEndpointKind Kind { get; init; }
        public string? InventoryId { get; init; }
        public int Remaining { get; set; }
    }

    public ItemTrackingSystem(ItemEventLedger ledger, PossessionTracker possession)
    {
        _ledger = ledger ?? throw new ArgumentNullException(nameof(ledger));
        _possession = possession ?? throw new ArgumentNullException(nameof(possession));
    }

    public int PendingCount => _pending.Count;

    /// <summary>
    /// Optional display-name resolver used to compute ready-shaped
    /// notifications. Totals and grouping are always computed here so
    /// presentation layers only format and show them.
    /// </summary>
    public Func<ItemKey, string>? NotificationNameResolver { get; set; }

    public event Action<IReadOnlyList<ItemEvent>>? EventsAppended;

    public event Action<IReadOnlyList<ItemEvent>>? EventsPruned;

    public event Action? HistoryCleared;

    /// <summary>
    /// Raised with the full, ready-to-show notification list after events
    /// are appended or pruned, and with an empty list when history clears.
    /// </summary>
    public event Action<IReadOnlyList<ItemNotification>>? NotificationsChanged;

    public void Enqueue(ItemObservation observation)
    {
        ArgumentNullException.ThrowIfNull(observation);

        _pending.Add(observation);
    }

    /// <summary>
    /// Reconciles everything queued since the last attempt right away and
    /// appends the resulting canonical events to the ledger, so a change is
    /// visible as soon as its pair completes. Returns the events
    /// appended by this call. Legs without a counterpart in this flush are
    /// discarded.
    /// </summary>
    public IReadOnlyList<ItemEvent> Flush(long nowMs, IReadOnlyDictionary<ItemKey, int>? currentTotals = null)
    {
        if (_pending.Count == 0)
        {
            return Array.Empty<ItemEvent>();
        }

        var batchList = _pending.ToList();
        _pending.Clear();
        RemoveDirectDropShadows(batchList);
        ItemObservation[] batch = batchList.ToArray();

        var result = ItemEventReconciler.ReconcileBatch(batch);
        IReadOnlyList<ItemEvent> events = result.Events;

        var evictedAll = new List<ItemEvent>();
        foreach (ItemEvent itemEvent in events)
        {
            evictedAll.AddRange(_ledger.Append(itemEvent));
        }

        // Capacity evictions lose their delta like age pruning would, so fold
        // them into the baseline to keep retained entries' totals correct.
        foreach (ItemEvent itemEvent in evictedAll)
        {
            int delta = ItemHistoryProjection.SignedDelta(itemEvent);
            if (delta != 0)
            {
                _possession.ApplyDelta(itemEvent.Item, delta);
            }
        }

        // Anchor the baseline to the caller's current possession snapshot
        // (minus every retained ledger delta) before notifying, so totals
        // shown for this flush already account for transfers that produced
        // no canonical event (secondary-hotbar switches, structural gains).
        if (currentTotals != null)
        {
            ResyncBaseline(currentTotals);
        }

        if (evictedAll.Count > 0)
        {
            EventsPruned?.Invoke(evictedAll);
        }

        if (events.Count > 0)
        {
            EventsAppended?.Invoke(events);
        }

        if (events.Count > 0 || evictedAll.Count > 0)
        {
            NotificationsChanged?.Invoke(ComputeNotifications());
        }

        return events;
    }

    /// <summary>
    /// Removes inferred possession Leaving legs that only shadow an
    /// authoritative direct drop of the same item from the same inventory:
    /// dropping an item produces both the direct hook leg and a slot-diff
    /// Leaving leg for one physical drop. Leaving the inferred leg queued
    /// would skew per-item quantity conservation and block the next pickup
    /// of that item from pairing.
    /// </summary>
    private void RemoveDirectDropShadows(List<ItemObservation> legs)
    {
        foreach (ItemObservation leg in legs)
        {
            if (leg.Direction == ItemObservationDirection.LeavingPlayer
                && leg.Origin == ItemObservationOrigin.Direct
                && ItemEventReconciler.IsPossession(leg.Endpoint.Kind))
            {
                _directDropShadows.Add(new DirectDropShadow
                {
                    Item = leg.Item,
                    Kind = leg.Endpoint.Kind,
                    InventoryId = leg.Endpoint.InventoryId,
                    Remaining = leg.Quantity,
                });
            }
        }

        for (int i = legs.Count - 1; i >= 0; i--)
        {
            ItemObservation leg = legs[i];
            if (leg.Direction != ItemObservationDirection.LeavingPlayer
                || leg.Origin != ItemObservationOrigin.Inferred
                || !ItemEventReconciler.IsPossession(leg.Endpoint.Kind))
            {
                continue;
            }

            int remaining = leg.Quantity;
            foreach (DirectDropShadow shadow in _directDropShadows)
            {
                if (remaining <= 0) break;
                if (shadow.Remaining <= 0
                    || !shadow.Item.Equals(leg.Item)
                    || shadow.Kind != leg.Endpoint.Kind
                    || !string.Equals(shadow.InventoryId, leg.Endpoint.InventoryId, StringComparison.Ordinal))
                {
                    continue;
                }

                int take = Math.Min(shadow.Remaining, remaining);
                shadow.Remaining -= take;
                remaining -= take;
            }

            if (remaining == leg.Quantity) continue;
            if (remaining <= 0)
            {
                legs.RemoveAt(i);
            }
            else
            {
                legs[i] = leg with { Quantity = remaining };
            }
        }

        _directDropShadows.RemoveAll(s => s.Remaining <= 0);
    }

    /// <summary>
    /// Deletes every rolling chain of same item/kind/sign events whose latest
    /// event is older than <paramref name="retentionMs"/> relative to
    /// <paramref name="nowMs"/>, folding each removed event's
    /// possession delta into the baseline first-class: projections compute
    /// totals as baseline plus remaining events, so retained entries keep
    /// the same totals after pruning. Returns the removed events.
    /// </summary>
    public IReadOnlyList<ItemEvent> PruneExpired(long nowMs, long retentionMs)
    {
        IReadOnlyList<ItemEvent> removed = _ledger.PruneExpired(nowMs, retentionMs);
        if (removed.Count == 0) return removed;

        foreach (ItemEvent itemEvent in removed)
        {
            int delta = ItemHistoryProjection.SignedDelta(itemEvent);
            if (delta != 0)
            {
                _possession.ApplyDelta(itemEvent.Item, delta);
            }
        }

        EventsPruned?.Invoke(removed);
        NotificationsChanged?.Invoke(ComputeNotifications());
        return removed;
    }

    /// <summary>
    /// Re-derives the possession baseline so that baseline plus the retained
    /// ledger deltas equals the caller's current possession totals. This
    /// silently absorbs possession changes that produced no canonical event
    /// (secondary hotbar switches, structural gains/losses) without
    /// synthesizing events. Baseline entries that would be zero or negative
    /// are omitted (clamped to absent).
    /// </summary>
    public void ResyncBaseline(IReadOnlyDictionary<ItemKey, int> currentTotals)
    {
        ArgumentNullException.ThrowIfNull(currentTotals);

        var ledgerDeltas = new Dictionary<ItemKey, int>();
        foreach (ItemEvent itemEvent in _ledger.Snapshot())
        {
            int delta = ItemHistoryProjection.SignedDelta(itemEvent);
            if (delta != 0)
            {
                ledgerDeltas[itemEvent.Item] = ledgerDeltas.GetValueOrDefault(itemEvent.Item) + delta;
            }
        }

        var baseline = new Dictionary<ItemKey, int>();
        foreach ((ItemKey item, int quantity) in currentTotals)
        {
            if (item is not { IsValid: true } || quantity <= 0) continue;

            int value = quantity - ledgerDeltas.GetValueOrDefault(item);
            if (value > 0)
            {
                baseline[item] = value;
            }
        }

        _possession.ResetTo(baseline);
    }

    /// <summary>
    /// Drops pending observations, empties the ledger and, when a baseline
    /// is supplied, reseeds possession totals to it.
    /// </summary>
    public void ClearHistory(IReadOnlyDictionary<ItemKey, int>? baseline = null)
    {
        _pending.Clear();
        _directDropShadows.Clear();
        _ledger.Clear();

        if (baseline != null)
        {
            _possession.ResetTo(baseline);
        }

        HistoryCleared?.Invoke();
        NotificationsChanged?.Invoke(Array.Empty<ItemNotification>());
    }

    private IReadOnlyList<ItemNotification> ComputeNotifications() =>
        new ItemNotificationProjection(_ledger, _possession, NotificationNameResolver).GetNotifications();
}
