namespace SeraphQoL.Inventory.ItemEvents;

/// <summary>
/// Pure batch reconciler: receives a settled batch of observations and
/// returns canonical item events. It has no game APIs and makes no timing
/// decisions; grouping observations into a batch (settle delay) belongs to
/// the tracking system (Phase 2).
///
/// Rules (odd/tasks/archive/item-event-history.md):
/// - No credible pair means no event. Structural changes are discarded,
///   never turned into probable events.
/// - Legs pair only with the same stable <see cref="ItemKey"/> and agreeing
///   CorrelationId/TransactionId. A destination leg may be covered by
///   several source legs and a source leg may split across destinations,
///   but the total paired quantity per item must match exactly; a mismatch
///   invalidates the transfer entirely and partial events are never
///   synthesized. This absorbs the granularity gap between per-entity
///   world legs (quantity 1 each) and scan-aggregated inventory legs
///   (the total gained between monitor scans).
/// - Legs not consumed are returned as unmatched so callers can retain
///   them briefly for late counterparts; see <see cref="ReconcileBatch"/>.
/// - A same-endpoint pair (GUI rewrite/no-op) is consumed and discarded.
/// - The only single-leg event is a direct drop: an unpaired direct
///   LeavingPlayer observation at a player endpoint, because the drop hook
///   is the authoritative World destination.
/// - Internal inventory moves are retained as not-visible events.
/// - Craft legs are not visible here; the craft projection (future) is the
///   only visible craft row, grouped by TransactionId.
/// </summary>
public static class ItemEventReconciler
{
    private static readonly ItemEndpoint WorldDestination = new(ItemEndpointKind.World, null, null, null, null);

    /// <summary>Result of <see cref="ReconcileBatch"/>: canonical events plus the legs none of them consumed.</summary>
    public sealed record ReconcileResult(IReadOnlyList<ItemEvent> Events, IReadOnlyList<ItemObservation> Unmatched);

    public static IReadOnlyList<ItemEvent> Reconcile(IReadOnlyList<ItemObservation> observations)
        => ReconcileBatch(observations).Events;

    public static ReconcileResult ReconcileBatch(IReadOnlyList<ItemObservation> observations)
    {
        ArgumentNullException.ThrowIfNull(observations);

        var valid = observations
            .Where(o => o is not null
                && o.Quantity > 0
                && o.Item?.IsValid == true
                && o.Endpoint is not null
                && o.Endpoint.Kind != ItemEndpointKind.Unknown)
            .ToList();

        var events = new List<ItemEvent>();

        // Complementary boundary legs: LeavingPlayer supplies the source
        // endpoint, EnteringPlayer supplies the destination endpoint,
        // regardless of endpoint kinds.
        var sources = valid
            .Where(o => o.Direction == ItemObservationDirection.LeavingPlayer)
            .OrderBy(o => o.TimestampMs)
            .ToList();
        var destinations = valid
            .Where(o => o.Direction == ItemObservationDirection.EnteringPlayer)
            .OrderBy(o => o.TimestampMs)
            .ToList();

        // remaining[i] tracks how much of sources[i] is still available.
        // Direct legs at player endpoints never pair: their counterpart is
        // the authoritative World destination (direct-drop exception), so
        // they are excluded from pairing and from the quantity totals.
        var remaining = sources.Select(s => s.Quantity).ToArray();
        var pairingSource = sources
            .Select(s => s.Origin != ItemObservationOrigin.Direct || !IsPossession(s.Endpoint.Kind))
            .ToArray();

        // Per-item quantity conservation: if the pairing sources and the
        // destinations of an item do not account for the same total, the
        // batch cannot credibly pair that item at all (quantity mismatch
        // invalidates the transfer; never synthesize partial events).
        var sourceTotals = new Dictionary<ItemKey, long>();
        for (var i = 0; i < sources.Count; i++)
        {
            if (pairingSource[i])
            {
                sourceTotals[sources[i].Item] = sourceTotals.GetValueOrDefault(sources[i].Item) + sources[i].Quantity;
            }
        }

        var destinationTotals = new Dictionary<ItemKey, long>();
        foreach (var destination in destinations)
        {
            destinationTotals[destination.Item] = destinationTotals.GetValueOrDefault(destination.Item) + destination.Quantity;
        }

        var blockedItems = new HashSet<ItemKey>();
        foreach (var item in destinationTotals.Keys)
        {
            if (sourceTotals.GetValueOrDefault(item) != destinationTotals[item])
            {
                blockedItems.Add(item);
            }
        }

        var destinationConsumed = new bool[destinations.Count];

        for (var d = 0; d < destinations.Count; d++)
        {
            var destination = destinations[d];
            if (blockedItems.Contains(destination.Item))
            {
                continue;
            }

            // Candidates: pairing sources of the same item with agreeing
            // ids, excluding same-endpoint legs (GUI rewrites), best
            // credibility first, then earliest.
            var candidates = new List<(int Index, int Score)>();
            for (var i = 0; i < sources.Count; i++)
            {
                if (!pairingSource[i] || remaining[i] <= 0)
                {
                    continue;
                }

                var source = sources[i];
                if (source.Endpoint.Equals(destination.Endpoint) || !AreMatchable(source, destination))
                {
                    continue;
                }

                candidates.Add((i, MatchScore(source, destination) + CredibilityBonus(source, destination)));
            }

            candidates.Sort((a, b) =>
            {
                var byScore = b.Score.CompareTo(a.Score);
                if (byScore != 0) return byScore;
                var byTime = sources[a.Index].TimestampMs.CompareTo(sources[b.Index].TimestampMs);
                return byTime != 0 ? byTime : a.Index.CompareTo(b.Index);
            });

            // Tentative coverage: roll back completely when the candidates
            // cannot fully cover this destination.
            var needed = destination.Quantity;
            var tentative = new List<(int Index, int Take)>();
            foreach (var (index, _) in candidates)
            {
                if (needed <= 0) break;
                var take = Math.Min(remaining[index], needed);
                tentative.Add((index, take));
                needed -= take;
            }

            if (needed == 0)
            {
                var consumed = new List<ItemObservation>(tentative.Count);
                foreach (var (index, take) in tentative)
                {
                    remaining[index] -= take;
                    consumed.Add(sources[index]);
                }

                destinationConsumed[d] = true;
                AddCoverageEvent(events, consumed, destination);
                continue;
            }

            // Same-endpoint fallback: an exact GUI rewrite leg is consumed
            // and discarded without an event.
            for (var i = 0; i < sources.Count; i++)
            {
                if (!pairingSource[i] || remaining[i] != destination.Quantity)
                {
                    continue;
                }

                var source = sources[i];
                if (source.Endpoint.Equals(destination.Endpoint) && AreMatchable(source, destination))
                {
                    remaining[i] = 0;
                    destinationConsumed[d] = true;
                    break;
                }
            }
        }

        var unmatched = new List<ItemObservation>();

        // Direct-drop exception: only an authoritative direct hook may emit
        // alone, and only from a player-possession endpoint.
        for (var i = 0; i < sources.Count; i++)
        {
            var source = sources[i];
            if (remaining[i] <= 0)
            {
                continue;
            }

            if (!pairingSource[i])
            {
                remaining[i] = 0;
                events.Add(new ItemEvent(
                    Guid.NewGuid(),
                    source.TimestampMs,
                    source.Item,
                    sources[i].Quantity,
                    source.Endpoint,
                    WorldDestination,
                    ItemEventKind.Drop,
                    ItemEventOrigin.Direct,
                    NormalizeId(source.CorrelationId),
                    NormalizeId(source.TransactionId),
                    RecipeId: null,
                    AudienceId: null,
                    Visible: true));
                continue;
            }

            unmatched.Add(source with { Quantity = remaining[i] });
        }

        for (var d = 0; d < destinations.Count; d++)
        {
            if (!destinationConsumed[d])
            {
                unmatched.Add(destinations[d]);
            }
        }

        // Internal legs pair with each other: earlier leg is the source,
        // later leg is the destination. Unpaired internal legs are returned
        // unmatched so callers can retain them briefly.
        var internals = valid
            .Where(o => o.Direction == ItemObservationDirection.Internal)
            .OrderBy(o => o.TimestampMs)
            .ToList();
        var pendingInternal = new List<ItemObservation>();
        foreach (var leg in internals)
        {
            var index = pendingInternal.FindIndex(p => AreCompatibleExact(p, leg));
            if (index < 0)
            {
                pendingInternal.Add(leg);
                continue;
            }

            var source = pendingInternal[index];
            pendingInternal.RemoveAt(index);
            AddPairEvent(events, source, leg);
        }

        unmatched.AddRange(pendingInternal);

        // Stable ordering by timestamp; equal timestamps keep creation order.
        return new ReconcileResult(
            events.OrderBy(e => e.TimestampMs).ToList(),
            unmatched.OrderBy(o => o.TimestampMs).ToList());
    }

    private static void AddCoverageEvent(List<ItemEvent> events, List<ItemObservation> consumed, ItemObservation destination)
    {
        var first = consumed[0];
        var classified = Classify(first.Endpoint, destination.Endpoint);
        if (classified is null)
        {
            return;
        }

        var (kind, visible) = classified.Value;

        var strongest = destination.Origin;
        foreach (var source in consumed)
        {
            if (Rank(source.Origin) > Rank(strongest))
            {
                strongest = source.Origin;
            }
        }

        events.Add(new ItemEvent(
            Guid.NewGuid(),
            destination.TimestampMs,
            destination.Item,
            destination.Quantity,
            first.Endpoint,
            destination.Endpoint,
            kind,
            ToEventOrigin(strongest),
            PickId(destination, consumed, o => o.CorrelationId),
            PickId(destination, consumed, o => o.TransactionId),
            RecipeId: null,
            AudienceId: null,
            Visible: visible));
    }

    private static string? PickId(ItemObservation destination, List<ItemObservation> consumed, Func<ItemObservation, string?> select)
    {
        var value = select(destination);
        if (!string.IsNullOrWhiteSpace(value))
        {
            return value;
        }

        foreach (var source in consumed)
        {
            value = select(source);
            if (!string.IsNullOrWhiteSpace(value))
            {
                return value;
            }
        }

        return null;
    }

    private static void AddPairEvent(List<ItemEvent> events, ItemObservation source, ItemObservation destination)
    {
        if (CreatePair(source, destination) is { } activity) events.Add(activity);
    }

    internal static ItemEvent? CreatePair(ItemObservation source, ItemObservation destination)
    {
        // Same-endpoint pair: GUI rewrite/no-op, consumed without an event.
        if (source.Endpoint.Equals(destination.Endpoint))
        {
            return null;
        }

        var classified = Classify(source.Endpoint, destination.Endpoint);
        if (classified is null)
        {
            return null;
        }

        var (kind, visible) = classified.Value;
        return new ItemEvent(
            Guid.NewGuid(),
            destination.TimestampMs,
            destination.Item,
            destination.Quantity,
            source.Endpoint,
            destination.Endpoint,
            kind,
            StrongestOrigin(source.Origin, destination.Origin),
            FirstNonEmpty(destination.CorrelationId, source.CorrelationId),
            FirstNonEmpty(destination.TransactionId, source.TransactionId),
            RecipeId: null,
            AudienceId: null,
            Visible: visible);
    }

    private static (ItemEventKind Kind, bool Visible)? Classify(ItemEndpoint source, ItemEndpoint destination)
    {
        var sourceIsPlayer = IsPossession(source.Kind);
        var destinationIsPlayer = IsPossession(destination.Kind);

        if (sourceIsPlayer && destinationIsPlayer)
        {
            return (ItemEventKind.InternalMove, false);
        }

        if (source.Kind == ItemEndpointKind.Crafting || destination.Kind == ItemEndpointKind.Crafting)
        {
            return (ItemEventKind.Craft, false);
        }

        if (source.Kind == ItemEndpointKind.World && destinationIsPlayer)
        {
            return (ItemEventKind.Pickup, true);
        }

        if (sourceIsPlayer && destination.Kind == ItemEndpointKind.World)
        {
            return (ItemEventKind.Drop, true);
        }

        if (sourceIsPlayer && destination.Kind == ItemEndpointKind.Container)
        {
            return (ItemEventKind.Store, true);
        }

        if (source.Kind == ItemEndpointKind.Container && destinationIsPlayer)
        {
            return (ItemEventKind.Retrieve, true);
        }

        if ((source.Kind == ItemEndpointKind.Trade && destinationIsPlayer)
            || (sourceIsPlayer && destination.Kind == ItemEndpointKind.Trade))
        {
            return (ItemEventKind.Trade, true);
        }

        if (source.Kind == ItemEndpointKind.Mod || destination.Kind == ItemEndpointKind.Mod)
        {
            return (ItemEventKind.ModTransfer, true);
        }

        return null;
    }

    // Boundary legs: quantities may differ (coverage/splitting handles the
    // amounts); item and ids must agree.
    private static bool AreMatchable(ItemObservation source, ItemObservation destination)
    {
        return source.Item.Equals(destination.Item)
            && IdsCompatible(source.CorrelationId, destination.CorrelationId)
            && IdsCompatible(source.TransactionId, destination.TransactionId);
    }

    // Internal legs pair exactly: both legs come from the same slot diff.
    private static bool AreCompatibleExact(ItemObservation source, ItemObservation destination)
    {
        return source.Item.Equals(destination.Item)
            && source.Quantity == destination.Quantity
            && IdsCompatible(source.CorrelationId, destination.CorrelationId)
            && IdsCompatible(source.TransactionId, destination.TransactionId);
    }

    // A source that forms a credible, classifiable transfer beats a
    // same-endpoint rewrite leg: in a drop+repickup batch the direct-drop
    // leg must not steal the pickup destination leg.
    private static int CredibilityBonus(ItemObservation source, ItemObservation destination)
        => !source.Endpoint.Equals(destination.Endpoint)
            && Classify(source.Endpoint, destination.Endpoint) is not null
            ? 4
            : 0;

    private static int MatchScore(ItemObservation source, ItemObservation destination)
    {
        var score = 0;
        if (IdsMatchExactly(source.CorrelationId, destination.CorrelationId))
        {
            score += 2;
        }

        if (IdsMatchExactly(source.TransactionId, destination.TransactionId))
        {
            score += 1;
        }

        return score;
    }

    private static bool IdsCompatible(string? a, string? b)
        => string.IsNullOrWhiteSpace(a) || string.IsNullOrWhiteSpace(b) || string.Equals(a, b, StringComparison.Ordinal);

    private static bool IdsMatchExactly(string? a, string? b)
        => !string.IsNullOrWhiteSpace(a) && string.Equals(a, b, StringComparison.Ordinal);

    private static string? FirstNonEmpty(string? preferred, string? fallback)
        => !string.IsNullOrWhiteSpace(preferred) ? preferred : NormalizeId(fallback);

    private static string? NormalizeId(string? id)
        => string.IsNullOrWhiteSpace(id) ? null : id;

    private static ItemEventOrigin StrongestOrigin(ItemObservationOrigin a, ItemObservationOrigin b)
        => Rank(a) >= Rank(b) ? ToEventOrigin(a) : ToEventOrigin(b);

    private static int Rank(ItemObservationOrigin origin) => origin switch
    {
        ItemObservationOrigin.Server => 4,
        ItemObservationOrigin.Mod => 3,
        ItemObservationOrigin.Direct => 2,
        _ => 1,
    };

    private static ItemEventOrigin ToEventOrigin(ItemObservationOrigin origin) => origin switch
    {
        ItemObservationOrigin.Server => ItemEventOrigin.Server,
        ItemObservationOrigin.Mod => ItemEventOrigin.Mod,
        ItemObservationOrigin.Direct => ItemEventOrigin.Direct,
        _ => ItemEventOrigin.Inferred,
    };

    internal static bool IsPossession(ItemEndpointKind kind) => kind is
        ItemEndpointKind.PlayerInventory
        or ItemEndpointKind.Hotbar
        or ItemEndpointKind.Backpack
        or ItemEndpointKind.Character;
}
