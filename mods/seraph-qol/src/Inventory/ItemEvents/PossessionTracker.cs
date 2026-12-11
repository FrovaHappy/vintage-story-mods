namespace SeraphQoL.Inventory.ItemEvents;

/// <summary>
/// Holds the possession baseline: total quantity per <see cref="ItemKey"/>
/// at the moment tracking started (or history was cleared). Projections use
/// this baseline plus the ledger events to compute running totals; the
/// ledger itself never stores totals.
/// </summary>
public sealed class PossessionTracker
{
    private readonly Dictionary<ItemKey, int> _totals = new();

    public void Seed(IReadOnlyDictionary<ItemKey, int> totals) => ResetTo(totals);

    public void ResetTo(IReadOnlyDictionary<ItemKey, int> totals)
    {
        ArgumentNullException.ThrowIfNull(totals);

        _totals.Clear();
        foreach ((ItemKey item, int quantity) in totals)
        {
            if (item is { IsValid: true } && quantity > 0)
            {
                _totals[item] = quantity;
            }
        }
    }

    /// <summary>
    /// Advances the baseline by a signed delta, e.g. when an aged event is
    /// pruned from the ledger. Entries that reach zero or below are removed
    /// (absent totals read as zero). Invalid keys and zero deltas are ignored.
    /// </summary>
    public void ApplyDelta(ItemKey item, int delta)
    {
        if (item is not { IsValid: true } || delta == 0) return;

        int total = GetTotal(item) + delta;
        if (total > 0)
        {
            _totals[item] = total;
        }
        else
        {
            _totals.Remove(item);
        }
    }

    public int GetTotal(ItemKey item) =>
        item != null && _totals.TryGetValue(item, out int quantity) ? quantity : 0;

    public IReadOnlyDictionary<ItemKey, int> SnapshotTotals() => new Dictionary<ItemKey, int>(_totals);
}
