namespace SeraphQoL.Inventory.ItemEvents;

/// <summary>
/// One inventoried slot reduced to stable identity plus quantity. Mutable
/// per-stack state is intentionally absent: a state-only rewrite (for
/// example a backpack whose contents changed) diffs to nothing.
/// </summary>
public sealed record ObservedSlot(ItemEndpoint Endpoint, ItemKey? Item, int Quantity);

/// <summary>
/// Pure observation sources. Inventory snapshots become observation legs by
/// diffing consecutive states per endpoint; world despawns, direct drops and
/// mod transfers enqueue their legs directly in the client monitor.
/// </summary>
public static class ItemObservationSources
{
    /// <summary>
    /// Diffs two snapshots matched by endpoint. Quantity grows emit an
    /// EnteringPlayer leg for the delta, shrinks a LeavingPlayer leg, and a
    /// replaced key emits both legs at full quantity.
    /// </summary>
    public static IReadOnlyList<ItemObservation> Diff(
        IReadOnlyList<ObservedSlot> previous,
        IReadOnlyList<ObservedSlot> current,
        long timestampMs,
        ItemObservationOrigin origin = ItemObservationOrigin.Inferred)
    {
        ArgumentNullException.ThrowIfNull(previous);
        ArgumentNullException.ThrowIfNull(current);

        var previousByEndpoint = new Dictionary<ItemEndpoint, ObservedSlot>();
        foreach (ObservedSlot slot in previous)
        {
            if (slot?.Endpoint != null)
            {
                previousByEndpoint[slot.Endpoint] = slot;
            }
        }

        var observations = new List<ItemObservation>();
        var seen = new HashSet<ItemEndpoint>();

        foreach (ObservedSlot slot in current)
        {
            if (slot?.Endpoint == null || !seen.Add(slot.Endpoint))
            {
                continue;
            }

            previousByEndpoint.TryGetValue(slot.Endpoint, out ObservedSlot? before);
            DiffSlot(before, slot, timestampMs, origin, observations);
        }

        foreach (ObservedSlot slot in previous)
        {
            if (slot?.Endpoint == null || !seen.Add(slot.Endpoint))
            {
                continue;
            }

            DiffSlot(slot, null, timestampMs, origin, observations);
        }

        return observations;
    }

    /// <summary>Sums possession totals per item across the given possession slots.</summary>
    public static Dictionary<ItemKey, int> ComputeTotals(IEnumerable<ObservedSlot> slots)
    {
        ArgumentNullException.ThrowIfNull(slots);

        var totals = new Dictionary<ItemKey, int>();
        foreach (ObservedSlot slot in slots)
        {
            if (slot?.Item is { IsValid: true } && slot.Quantity > 0)
            {
                totals[slot.Item] = totals.GetValueOrDefault(slot.Item) + slot.Quantity;
            }
        }

        return totals;
    }

    internal static void DiffSlot(
        ObservedSlot? before,
        ObservedSlot? after,
        long timestampMs,
        ItemObservationOrigin origin,
        List<ItemObservation> observations)
    {
        ItemKey? beforeItem = ValidItem(before);
        ItemKey? afterItem = ValidItem(after);
        ItemEndpoint endpoint = (after ?? before)!.Endpoint;

        if (beforeItem != null && beforeItem.Equals(afterItem))
        {
            int delta = after!.Quantity - before!.Quantity;
            if (delta > 0)
            {
                observations.Add(new ItemObservation(timestampMs, afterItem, delta, endpoint,
                    ItemObservationDirection.EnteringPlayer, origin, null, null));
            }
            else if (delta < 0)
            {
                observations.Add(new ItemObservation(timestampMs, beforeItem, -delta, endpoint,
                    ItemObservationDirection.LeavingPlayer, origin, null, null));
            }

            return;
        }

        if (beforeItem != null)
        {
            observations.Add(new ItemObservation(timestampMs, beforeItem, before!.Quantity, endpoint,
                ItemObservationDirection.LeavingPlayer, origin, null, null));
        }

        if (afterItem != null)
        {
            observations.Add(new ItemObservation(timestampMs, afterItem, after!.Quantity, endpoint,
                ItemObservationDirection.EnteringPlayer, origin, null, null));
        }
    }

    private static ItemKey? ValidItem(ObservedSlot? slot) =>
        slot?.Item is { IsValid: true } && slot.Quantity > 0 ? slot.Item : null;
}
