using Modules.Utils;
using SeraphQoL.Config;
using SeraphQoL.Inventory;
using Vintagestory.API.Client;

namespace SeraphQoL.Client;

public sealed class ItemActivityOverlayRenderer : IRenderer
{
    private const long MergeWindowMs = 3000;
    private const int MaxActiveEntries = 32;

    private readonly ICoreClientAPI _capi;
    private readonly SeraphQoLClientConfig _config;
    private readonly ItemActivityTracker _tracker;
    private readonly ItemActivityCardRenderer _cards;
    private readonly List<ActiveOverlayEntry> _activeEntries = new();
    private readonly List<OverlayRenderItem> _renderBuffer = new();
    private readonly List<ItemActivityCardModel> _cardModels = new();
    private readonly List<ItemActivityRowMetrics> _rowMetrics = new();
    private readonly object _lock = new();
    private long _lastStatsLogMs;
    private long _lastCacheHits;
    private long _lastCacheMisses;
    private long _lastCacheEvictions;

    public ItemActivityOverlayRenderer(
        ICoreClientAPI capi,
        SeraphQoLClientConfig config,
        ItemActivityTracker tracker)
    {
        _capi = capi;
        _config = config;
        _tracker = tracker;
        _cards = new ItemActivityCardRenderer(capi);
        _tracker.ActivityRecorded += OnActivityRecorded;
        _tracker.HistoryCleared += OnHistoryCleared;
    }

    public double RenderOrder => 0.99;
    public int RenderRange => 1;

    private void OnActivityRecorded(ItemActivityRecord record)
    {
        if (!_config.ItemActivityNotifierEnabled)
        {
            if (ModDebug.Enabled)
            {
                ModDebug.LogThrottled(
                    "ItemActivity/Overlay",
                    "master-switch-disabled",
                    1000,
                    "event=#{0} name='{1}' reason=master-switch-disabled",
                    record.EventId,
                    record.DisplayName);
            }
            return;
        }

        if (!_config.ItemActivityTrackDrops && record.ActivityType == ItemActivityType.Dropped)
        {
            int queued;
            lock (_lock)
            {
                queued = _activeEntries.Count;
            }

            if (ModDebug.Enabled)
            {
                ModDebug.LogThrottled(
                    "ItemActivity/Overlay",
                    "ignored-drop",
                    1000,
                    "{0}",
                    ItemActivityLogFormatter.FormatHistory("ignored-drop", record.EventId, queued));
            }
            return;
        }

        double duration = _config.ItemActivityDisplayDurationMs / 1000.0;
        bool queueDrop = false;
        bool queueMerge = false;
        int queueCount;

        lock (_lock)
        {
            ActiveOverlayEntry? target = FindMergeTarget(record);
            if (target != null)
            {
                ItemActivityRecord merged = target.Record.EventId == record.EventId
                    ? record
                    : record with { Quantity = target.Record.Quantity + record.Quantity };

                target.Update(merged, duration);
                _activeEntries.Remove(target);
                _activeEntries.Insert(0, target);
                queueMerge = true;
            }
            else
            {
                _activeEntries.Insert(0, new ActiveOverlayEntry(record, duration));
                if (_activeEntries.Count > MaxActiveEntries)
                {
                    _activeEntries.RemoveAt(_activeEntries.Count - 1);
                    queueDrop = true;
                }
            }

            queueCount = _activeEntries.Count;
        }

        if (queueMerge)
        {
            if (ModDebug.Enabled)
            {
                ModDebug.LogThrottled(
                    "ItemActivity/Overlay",
                    "queue-merge",
                    1000,
                    "event=#{0} queue={1}",
                    record.EventId,
                    queueCount);
            }
            return;
        }

        if (ModDebug.Enabled && queueDrop)
        {
            ModDebug.LogThrottled(
                "ItemActivity/Overlay",
                "queue-limit",
                1000,
                "event=#{0} queueLimit={1} action=drop-oldest",
                record.EventId,
                MaxActiveEntries);
        }
    }

    private ActiveOverlayEntry? FindMergeTarget(ItemActivityRecord record)
    {
        foreach (ActiveOverlayEntry entry in _activeEntries)
        {
            if (entry.Record.EventId == record.EventId)
            {
                return entry;
            }

            bool sameItem = entry.Record.Item == record.Item;
            bool sameType = entry.Record.ActivityType == record.ActivityType;
            long ageMs = Math.Abs(record.TimestampMs - entry.Record.TimestampMs);
            if (sameItem && sameType && ageMs <= MergeWindowMs)
            {
                return entry;
            }
        }

        return null;
    }

    private void OnHistoryCleared()
    {
        lock (_lock)
        {
            _activeEntries.Clear();
        }
    }

    public void OnRenderFrame(float deltaTime, EnumRenderStage stage)
    {
        if (stage != EnumRenderStage.Ortho) return;
        if (!_config.ItemActivityNotifierEnabled) return;
        if (_capi.World?.Player?.Entity == null) return;

        _renderBuffer.Clear();
        int queueCount;
        int maxVisible;
        lock (_lock)
        {
            for (int i = _activeEntries.Count - 1; i >= 0; i--)
            {
                _activeEntries[i].AgeSeconds += deltaTime;
                if (_activeEntries[i].IsExpired)
                {
                    _activeEntries.RemoveAt(i);
                }
            }

            queueCount = _activeEntries.Count;
            maxVisible = Math.Clamp(
                _config.ItemActivityMaxVisibleEntries,
                SeraphQoLClientConfig.MinActivityMaxVisibleEntries,
                SeraphQoLClientConfig.MaxActivityMaxVisibleEntries);
            int visible = Math.Min(maxVisible, queueCount);
            for (int i = 0; i < visible; i++)
            {
                ActiveOverlayEntry entry = _activeEntries[i];
                double alpha = entry.CalculateAlpha();
                if (alpha > 0.01)
                {
                    _renderBuffer.Add(new OverlayRenderItem(entry.Record, alpha));
                }
            }
        }

        if (_renderBuffer.Count == 0)
        {
            LogOverlayStats(queueCount, 0, maxVisible);
            return;
        }

        double maxRowWidth = _cards.MaxRowWidthScaled;
        _cardModels.Clear();
        _rowMetrics.Clear();
        foreach (OverlayRenderItem item in _renderBuffer)
        {
            ItemActivityCardModel model = _cards.MeasureCard(
                item.Record,
                _config.ItemActivityShowTotalInPossession,
                maxRowWidth);
            _cardModels.Add(model);
            _rowMetrics.Add(model.Metrics);
        }

        ItemActivityOverlayLayout layout = ItemActivityLayoutCalculator.Calculate(
            _config.ItemActivityOverlayAnchor,
            _capi.Render.FrameWidth,
            _capi.Render.FrameHeight,
            GuiElement.scaled(_config.ItemActivityOverlayOffsetX),
            GuiElement.scaled(_config.ItemActivityOverlayOffsetY),
            _rowMetrics,
            _cards.RowHeight,
            _renderBuffer.Count,
            _cards.HorizontalPaddingScaled,
            GuiElement.scaled(ItemActivityCardRenderer.VerticalPadding),
            _cards.SegmentGapScaled,
            _cards.IconGapScaled,
            _cards.RowSpacingScaled,
            GuiElement.scaled(ItemActivityLayoutCalculator.DefaultScreenMargin),
            GuiElement.scaled(ItemActivityLayoutCalculator.DefaultMinScreenMargin),
            maxRowWidth);

        for (int i = 0; i < layout.Rows.Count; i++)
        {
            _cards.RenderCard(layout.Rows[i], _cardModels[i], _renderBuffer[i].Alpha);
        }

        LogOverlayStats(queueCount, _renderBuffer.Count, maxVisible);
    }

    public void Reset()
    {
        lock (_lock)
        {
            _activeEntries.Clear();
        }

        _cards.Clear();
        _lastStatsLogMs = Environment.TickCount64;
        _lastCacheHits = _cards.TextureCacheHits;
        _lastCacheMisses = _cards.TextureCacheMisses;
        _lastCacheEvictions = _cards.TextureCacheEvictions;
    }

    public void Dispose()
    {
        _tracker.ActivityRecorded -= OnActivityRecorded;
        _tracker.HistoryCleared -= OnHistoryCleared;
        _cards.Dispose();
    }

    private void LogOverlayStats(int queueCount, int visibleCount, int maxVisible)
    {
        long nowMs = Environment.TickCount64;
        if (!ModDebug.Enabled || nowMs - _lastStatsLogMs < 5000) return;

        long hits = _cards.TextureCacheHits;
        long misses = _cards.TextureCacheMisses;
        long evictions = _cards.TextureCacheEvictions;
        string stats = ItemActivityLogFormatter.FormatOverlay(
            queueCount,
            visibleCount,
            hits - _lastCacheHits,
            misses - _lastCacheMisses,
            evictions - _lastCacheEvictions,
            _cards.CachedTextureCount,
            queueCount > maxVisible);

        _lastStatsLogMs = nowMs;
        _lastCacheHits = hits;
        _lastCacheMisses = misses;
        _lastCacheEvictions = evictions;
        ModDebug.LogThrottled("ItemActivity/Overlay", "render-stats", 5000, "{0}", stats);
    }

    private readonly record struct OverlayRenderItem(ItemActivityRecord Record, double Alpha);

    private sealed class ActiveOverlayEntry
    {
        public ItemActivityRecord Record { get; private set; }
        public double AgeSeconds { get; set; }
        public double MaxDurationSeconds { get; private set; }

        public bool IsExpired => AgeSeconds >= MaxDurationSeconds;

        public ActiveOverlayEntry(ItemActivityRecord record, double duration)
        {
            Record = record;
            MaxDurationSeconds = duration;
            AgeSeconds = 0.0;
        }

        public void Update(ItemActivityRecord record, double duration)
        {
            Record = record;
            MaxDurationSeconds = duration;
            AgeSeconds = 0.0;
        }

        public double CalculateAlpha()
        {
            if (MaxDurationSeconds <= 0.0) return 1.0;
            double progress = AgeSeconds / MaxDurationSeconds;
            if (progress >= 1.0) return 0.0;

            if (progress > 0.75)
            {
                return (1.0 - progress) / 0.25;
            }

            return 1.0;
        }
    }
}
