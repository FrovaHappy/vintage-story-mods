namespace SeraphQoL.Inventory.ItemEvents;

public sealed record JournalEntry(Guid SessionId, long Sequence, ItemEvent Activity, int? PossessionAfter);

public sealed class ItemActivityJournal(int capacity)
{
    private readonly Queue<JournalEntry> _entries = new();
    private long _sequence;
    public Guid SessionId { get; private set; } = Guid.NewGuid();
    public int Capacity { get; private set; } = Math.Max(1, capacity);
    public int Count => _entries.Count;
    public int ConsumerFailures { get; private set; }
    public event Action<JournalEntry>? ActivityCommitted;
    public event Action? Cleared;
    public JournalEntry[] Snapshot() => _entries.ToArray();

    internal void Resize(int capacity)
    {
        Capacity = Math.Max(1, capacity);
        while (_entries.Count > Capacity) _entries.Dequeue();
    }

    internal void Append(ItemEvent activity, int? total)
    {
        var entry = new JournalEntry(SessionId, ++_sequence, activity, total);
        if (_entries.Count == Capacity) _entries.Dequeue();
        _entries.Enqueue(entry);
        if (ActivityCommitted is not { } listeners) return;
        foreach (Action<JournalEntry> listener in listeners.GetInvocationList())
        {
            try { listener(entry); }
            catch (Exception) { ConsumerFailures++; }
        }
    }

    internal void Clear(bool endSession)
    {
        _entries.Clear();
        if (endSession)
        {
            SessionId = Guid.NewGuid();
            _sequence = 0;
            ConsumerFailures = 0;
        }
        if (Cleared is not { } listeners) return;
        foreach (Action listener in listeners.GetInvocationList())
        {
            try { listener(); }
            catch (Exception) { ConsumerFailures++; }
        }
    }
}

public enum ItemHistoryFilter { All, Pickups, Drops }

public sealed class HistoryService(ItemActivityJournal journal, Func<ItemKey, string> name)
{
    public IReadOnlyList<ItemHistoryEntry> GetEntries(ItemHistoryFilter filter = ItemHistoryFilter.All)
    {
        var rows = new List<ItemHistoryEntry>();
        var snapshot = journal.Snapshot();
        for (int i = snapshot.Length - 1; i >= 0; i--)
        {
            var entry = snapshot[i];
            var e = entry.Activity;
            bool gain = ItemEventReconciler.IsPossession(e.Destination.Kind);
            if (!e.Visible || (gain && filter == ItemHistoryFilter.Drops)
                || (!gain && filter == ItemHistoryFilter.Pickups)) continue;
            rows.Add(new(e.EventId, e.TimestampMs, e.Item, name(e.Item), e.Quantity, e.Kind,
                entry.PossessionAfter, e.Source, e.Destination, gain ? "+" : "-"));
        }
        return rows;
    }
}
