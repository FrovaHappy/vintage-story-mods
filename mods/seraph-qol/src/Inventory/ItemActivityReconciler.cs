namespace SeraphQoL.Inventory;

/// <summary>
/// Domain reconciler that computes net inventory possession changes,
/// neutralizing internal movements, stack splits, swaps, and mouse cursor holding.
/// </summary>
public sealed class ItemActivityReconciler
{
    /// <summary>
    /// Computes net activity deltas between two player possession snapshots.
    /// </summary>
    /// <param name="previousQuantities">Map of slot key (e.g. "backpack:3", "mouse:0") to stack count.</param>
    /// <param name="previousItems">Map of slot key to item identity.</param>
    /// <param name="currentQuantities">Current map of slot key to stack count.</param>
    /// <param name="currentItems">Current map of slot key to item identity.</param>
    /// <param name="isExternalContainerOpen">Whether an external container (chest, etc.) is currently open.</param>
    /// <returns>List of reconciled net activity deltas.</returns>
    public IReadOnlyList<ItemActivityDelta> ComputeDeltas(
        IReadOnlyDictionary<string, int> previousQuantities,
        IReadOnlyDictionary<string, ItemIdentity> previousItems,
        IReadOnlyDictionary<string, int> currentQuantities,
        IReadOnlyDictionary<string, ItemIdentity> currentItems,
        bool isExternalContainerOpen)
    {
        // 1. Calculate previous total possession count per ItemIdentity
        var prevTotals = AggregatePossession(previousQuantities, previousItems);

        // 2. Calculate current total possession count per ItemIdentity
        var currTotals = AggregatePossession(currentQuantities, currentItems);

        var deltas = new List<ItemActivityDelta>();

        // Check for items present in either snapshot
        var allKeys = new HashSet<ItemIdentity>(prevTotals.Keys);
        allKeys.UnionWith(currTotals.Keys);

        foreach (var item in allKeys)
        {
            if (!item.IsValid) continue;

            prevTotals.TryGetValue(item, out int prevCount);
            currTotals.TryGetValue(item, out int currCount);

            int netDelta = currCount - prevCount;
            if (netDelta == 0) continue;

            if (netDelta > 0)
            {
                var type = isExternalContainerOpen
                    ? ItemActivityType.RetrievedFromContainer
                    : ItemActivityType.PickedUp;

                deltas.Add(new ItemActivityDelta(item, netDelta, type, currCount));
            }
            else
            {
                int quantityRemoved = -netDelta;
                var type = isExternalContainerOpen
                    ? ItemActivityType.StoredInContainer
                    : ItemActivityType.Dropped;

                deltas.Add(new ItemActivityDelta(item, quantityRemoved, type, currCount));
            }
        }

        return deltas;
    }

    private static Dictionary<ItemIdentity, int> AggregatePossession(
        IReadOnlyDictionary<string, int> quantities,
        IReadOnlyDictionary<string, ItemIdentity> items)
    {
        var totals = new Dictionary<ItemIdentity, int>();

        foreach (var (slotKey, qty) in quantities)
        {
            if (qty <= 0) continue;
            if (!items.TryGetValue(slotKey, out var item) || !item.IsValid) continue;

            if (totals.TryGetValue(item, out int existing))
            {
                totals[item] = existing + qty;
            }
            else
            {
                totals[item] = qty;
            }
        }

        return totals;
    }
}
