using Modules.Utils;

namespace SeraphQoL.Inventory;

/// <summary>
/// Service that stores, merges, and notifies observers about player item activities.
/// </summary>
public sealed class ItemActivityTracker
{
    private readonly int _capacity;
    private readonly long _mergeWindowMs;
    private readonly List<ItemActivityRecord> _records = new();
    private readonly object _lock = new();
    private long _nextEventId = 1;

    /// <summary>
    /// Event fired whenever a new or merged activity record is registered.
    /// </summary>
    public event Action<ItemActivityRecord>? ActivityRecorded;

    /// <summary>
    /// Event fired whenever the history is cleared.
    /// </summary>
    public event Action? HistoryCleared;

    public ItemActivityTracker(int capacity = 50, long mergeWindowMs = 3000)
    {
        _capacity = Math.Max(1, capacity);
        _mergeWindowMs = Math.Max(0, mergeWindowMs);
    }

    /// <summary>
    /// Records an item activity event, automatically merging with the most recent entry if within the merge window.
    /// </summary>
    public ItemActivityRecord RecordActivity(
        ItemIdentity item,
        string displayName,
        int quantity,
        ItemActivityType activityType,
        long timestampMs,
        int totalInPossession)
    {
        return RecordActivity(
            item,
            displayName,
            quantity,
            activityType,
            timestampMs,
            totalInPossession,
            out _);
    }

    public ItemActivityRecord RecordActivity(
        ItemIdentity item,
        string displayName,
        int quantity,
        ItemActivityType activityType,
        long timestampMs,
        int totalInPossession,
        out bool merged)
    {
        if (quantity <= 0 || !item.IsValid)
        {
            throw new ArgumentException("Item must be valid and quantity must be positive.", nameof(quantity));
        }

        ItemActivityRecord resultRecord;
        bool capacityDrop = false;
        long droppedEventId = 0;
        int recordCount;
        merged = false;

        lock (_lock)
        {
            // Check if top record can be merged (same item, same activity type, within merge window)
            if (_records.Count > 0)
            {
                var top = _records[0];
                if (top.Item == item &&
                    top.ActivityType == activityType &&
                    (timestampMs - top.TimestampMs) <= _mergeWindowMs)
                {
                    merged = true;
                    resultRecord = new ItemActivityRecord(
                        top.EventId,
                        item,
                        displayName,
                        top.Quantity + quantity,
                        activityType,
                        timestampMs,
                        totalInPossession);

                    _records[0] = resultRecord;
                }
                else
                {
                    resultRecord = CreateRecord(item, displayName, quantity, activityType, timestampMs, totalInPossession);
                }
            }
            else
            {
                resultRecord = CreateRecord(item, displayName, quantity, activityType, timestampMs, totalInPossession);
            }

            if (!merged && _records.Count > _capacity)
            {
                capacityDrop = true;
                droppedEventId = _records[^1].EventId;
                _records.RemoveAt(_records.Count - 1);
            }

            recordCount = _records.Count;
        }

        ActivityRecorded?.Invoke(resultRecord);
        if (ModDebug.Enabled && merged)
        {
            ModDebug.LogThrottled(
                "ItemActivity/History",
                "merge",
                1000,
                "{0}",
                ItemActivityLogFormatter.FormatHistory("merge", resultRecord.EventId, recordCount));
        }

        if (ModDebug.Enabled && capacityDrop)
        {
            ModDebug.LogThrottled(
                "ItemActivity/History",
                "capacity-drop",
                1000,
                "{0}",
                ItemActivityLogFormatter.FormatHistory("capacity-drop", droppedEventId, recordCount));
        }

        return resultRecord;
    }

    /// <summary>
    /// Returns an immutable snapshot of current history (newest first).
    /// </summary>
    public IReadOnlyList<ItemActivityRecord> GetHistory()
    {
        lock (_lock)
        {
            return _records.ToArray();
        }
    }

    /// <summary>
    /// Clears all recorded activity history.
    /// </summary>
    public void Clear()
    {
        int removed;
        lock (_lock)
        {
            removed = _records.Count;
            _records.Clear();
        }

        HistoryCleared?.Invoke();
        if (ModDebug.Enabled)
        {
            ModDebug.Log(
                "ItemActivity/History",
                ItemActivityLogFormatter.FormatHistory("clear", null, removed),
                echoToChat: false);
        }
    }

    private ItemActivityRecord CreateRecord(
        ItemIdentity item,
        string displayName,
        int quantity,
        ItemActivityType activityType,
        long timestampMs,
        int totalInPossession)
    {
        var record = new ItemActivityRecord(
            _nextEventId++,
            item,
            displayName,
            quantity,
            activityType,
            timestampMs,
            totalInPossession);

        _records.Insert(0, record);
        return record;
    }
}
