using SeraphQoL.Config;
using SeraphQoL.Inventory.ItemEvents;
using Vintagestory.API.Client;

namespace SeraphQoL.Client;

/// <summary>
/// Formats ready-made <see cref="ItemNotification"/> cards in Ortho stage.
/// The tracking system owns totals and grouping and pushes finished
/// notifications; this renderer only formats and shows them, with no
/// calculation of its own.
/// </summary>
public sealed class ItemActivityOverlayRenderer : IRenderer
{
    private const int MaxActiveEntries = ItemNotificationProjection.DefaultMaxEntries;

    private readonly ICoreClientAPI _capi;
    private readonly SeraphQoLClientConfig _config;
    private readonly ItemTrackingSystem _tracking;
    private readonly ItemActivityCardRenderer _cards;
    private readonly List<ActiveOverlayEntry> _activeEntries = new();
    private readonly List<OverlayRenderItem> _renderBuffer = new();
    private readonly List<ItemActivityCardModel> _cardModels = new();
    private readonly List<ItemActivityRowMetrics> _rowMetrics = new();
    private readonly object _lock = new();

    public ItemActivityOverlayRenderer(
        ICoreClientAPI capi,
        SeraphQoLClientConfig config,
        ItemTrackingSystem tracking)
    {
        _capi = capi;
        _config = config;
        _tracking = tracking;
        _cards = new ItemActivityCardRenderer(capi);
        _tracking.NotificationsChanged += OnNotificationsChanged;
        _tracking.HistoryCleared += OnHistoryCleared;
    }

    public double RenderOrder => 0.99;
    public int RenderRange => 1;

    private void OnNotificationsChanged(IReadOnlyList<ItemNotification> notifications)
    {
        lock (_lock)
        {
            _activeEntries.Clear();
            foreach (ItemNotification notification in notifications)
            {
                if (!_config.ItemActivityTrackDrops && notification.Kind == ItemEventKind.Drop) continue;

                _activeEntries.Add(new ActiveOverlayEntry(notification));
                if (_activeEntries.Count >= MaxActiveEntries) break;
            }
        }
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
        int maxVisible;
        lock (_lock)
        {
            if (_activeEntries.Count == 0) return;

            long nowMs = _capi.World?.ElapsedMilliseconds ?? 0;
            double durationSeconds = _config.ItemActivityDisplayDurationMs / 1000.0;

            for (int i = _activeEntries.Count - 1; i >= 0; i--)
            {
                if (_activeEntries[i].IsExpired(nowMs, durationSeconds))
                {
                    _activeEntries.RemoveAt(i);
                }
            }

            maxVisible = Math.Clamp(
                _config.ItemActivityMaxVisibleEntries,
                SeraphQoLClientConfig.MinActivityMaxVisibleEntries,
                SeraphQoLClientConfig.MaxActivityMaxVisibleEntries);
            int visible = Math.Min(maxVisible, _activeEntries.Count);
            for (int i = 0; i < visible; i++)
            {
                ActiveOverlayEntry entry = _activeEntries[i];
                double alpha = entry.CalculateAlpha(nowMs, durationSeconds);
                if (alpha > 0.01)
                {
                    _renderBuffer.Add(new OverlayRenderItem(entry.Notification, alpha));
                }
            }
        }

        if (_renderBuffer.Count == 0)
        {
            return;
        }

        double maxRowWidth = _cards.MaxRowWidthScaled;
        _cardModels.Clear();
        _rowMetrics.Clear();
        foreach (OverlayRenderItem item in _renderBuffer)
        {
            ItemActivityCardModel model = _cards.MeasureCard(
                item.Notification,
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
    }

    public void Reset()
    {
        lock (_lock)
        {
            _activeEntries.Clear();
        }

        _cards.Clear();
    }

    public void Dispose()
    {
        _tracking.NotificationsChanged -= OnNotificationsChanged;
        _tracking.HistoryCleared -= OnHistoryCleared;
        _cards.Dispose();
    }

    private readonly record struct OverlayRenderItem(ItemNotification Notification, double Alpha);

    // Age is derived from the notification timestamp at render time; no per-tick
    // accumulation happens. The tracker replaces entries with the newest grouped
    // notification, which restarts the rolling lifetime automatically.
    private sealed class ActiveOverlayEntry
    {
        public ItemNotification Notification { get; }

        public ActiveOverlayEntry(ItemNotification notification)
        {
            Notification = notification;
        }

        private static double AgeSeconds(ItemNotification notification, long nowMs) =>
            Math.Max(0.0, (nowMs - notification.TimestampMs) / 1000.0);

        public bool IsExpired(long nowMs, double durationSeconds) =>
            durationSeconds > 0.0 && AgeSeconds(Notification, nowMs) >= durationSeconds;

        public double CalculateAlpha(long nowMs, double durationSeconds)
        {
            if (durationSeconds <= 0.0) return 1.0;
            double progress = AgeSeconds(Notification, nowMs) / durationSeconds;
            if (progress >= 1.0) return 0.0;

            if (progress > 0.75)
            {
                return (1.0 - progress) / 0.25;
            }

            return 1.0;
        }
    }
}
