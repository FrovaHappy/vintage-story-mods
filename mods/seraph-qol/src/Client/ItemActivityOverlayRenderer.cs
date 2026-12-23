using SeraphQoL.Config;
using SeraphQoL.Inventory.ItemEvents;
using Vintagestory.API.Client;

namespace SeraphQoL.Client;

public sealed class ItemActivityOverlayRenderer : IRenderer
{
    private readonly ICoreClientAPI _capi;
    private SeraphQoLClientConfig _config;
    internal void ApplySettings(SeraphQoLClientConfig config) => _config = config;
    private readonly NotificationService _notifications;
    private readonly ItemActivityCardRenderer _cards;
    private readonly List<ItemActivityCardModel> _models = new();
    private readonly List<ItemActivityRowMetrics> _metrics = new();

    public ItemActivityOverlayRenderer(ICoreClientAPI capi, SeraphQoLClientConfig config,
        NotificationService notifications, SystemUI.SystemUITheme theme)
    {
        _capi = capi;
        _config = config;
        _notifications = notifications;
        _cards = new ItemActivityCardRenderer(capi, theme);
    }

    public double RenderOrder => 0.99;
    public int RenderRange => 1;

    public void OnRenderFrame(float deltaTime, EnumRenderStage stage)
    {
#if SERAPH_INSTRUMENTATION
        using var timing = Modules.Diagnostics.Probe.For(_capi, "qol.client").Time("activity.ms");
#endif
        if (stage != EnumRenderStage.Ortho || !_config.ItemActivityNotifierEnabled ||
            !_config.ItemActivityOverlayEnabled || _capi.World?.Player?.Entity == null || _notifications.Count == 0) return;

        var frame = _notifications.Frame(_capi.World.ElapsedMilliseconds,
            _config.ItemActivityMaxVisibleEntries, _config.ItemActivityDisplayDurationMs);
        if (frame.Count == 0) return;
        _models.Clear();
        _metrics.Clear();
        double width = _cards.MaxRowWidthScaled;
        foreach (var view in frame)
        {
            var model = _cards.MeasureCard(view.Notification, _config.ItemActivityShowTotalInPossession, width);
            _models.Add(model);
            _metrics.Add(model.Metrics);
        }
        var layout = ItemActivityLayoutCalculator.Calculate(_config.ItemActivityOverlayAnchor,
            _capi.Render.FrameWidth, _capi.Render.FrameHeight, GuiElement.scaled(_config.ItemActivityOverlayOffsetX),
            GuiElement.scaled(_config.ItemActivityOverlayOffsetY), _metrics, _cards.RowHeight, frame.Count,
            _cards.HorizontalPaddingScaled, _cards.SegmentGapScaled, _cards.IconGapScaled, _cards.RowSpacingScaled,
            GuiElement.scaled(ItemActivityLayoutCalculator.DefaultScreenMargin),
            GuiElement.scaled(ItemActivityLayoutCalculator.DefaultMinScreenMargin), width);
        for (int i = 0; i < layout.Rows.Count; i++)
            _cards.RenderCard(layout.Rows[i], _models[i], frame[i].Alpha);
    }

    public void Reset()
    {
        _notifications.Clear();
        _models.Clear();
        _cards.Clear();
    }

    public void Dispose() => _cards.Dispose();
}
