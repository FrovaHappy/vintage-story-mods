using SeraphQoL.Config;
using SeraphQoL.Inventory.ItemEvents;
using Vintagestory.API.Client;

namespace SeraphQoL.Client;

internal sealed class ItemActivityHistoryListElement : GuiElement
{
    private const float RenderZ = 50f;

    private readonly ItemActivityCardRenderer _cards;
    private readonly IReadOnlyList<ItemHistoryEntry> _records;
    private readonly long _nowMs;
    private readonly bool _showTotal;

    public ItemActivityHistoryListElement(
        ICoreClientAPI capi,
        ElementBounds bounds,
        ItemActivityCardRenderer cards,
        IReadOnlyList<ItemHistoryEntry> records,
        long nowMs,
        bool showTotal) : base(capi, bounds)
    {
        _cards = cards;
        _records = records;
        _nowMs = nowMs;
        _showTotal = showTotal;
    }

    public override bool IsPositionInside(int posX, int posY) => false;

    public override void OnMouseDownOnElement(ICoreClientAPI api, MouseEvent args)
    {
    }

    public override void OnMouseUpOnElement(ICoreClientAPI api, MouseEvent args)
    {
    }

    public override void ComposeElements(Cairo.Context ctxStatic, Cairo.ImageSurface surfaceStatic)
    {
    }

    public override void RenderInteractiveElements(float deltaTime)
    {
        if (_records.Count == 0) return;
        if (InsideClipBounds != null && !Bounds.PartiallyInside(InsideClipBounds)) return;

        double width = Bounds.InnerWidth;
        double height = Bounds.InnerHeight;
        if (width <= 0.0 || height <= 0.0) return;

        double listMargin = GuiElement.scaled(8.0);
        double maxRowWidth = Math.Min(_cards.MaxRowWidthScaled, Math.Max(1.0, width - listMargin * 2.0));
        double rowStep = _cards.RowHeight + _cards.RowSpacingScaled;
        double availableHeight = Math.Max(0.0, height - listMargin);
        int maxRows = Math.Max(0, (int)Math.Floor((availableHeight + _cards.RowSpacingScaled) / rowStep));
        int count = Math.Min(maxRows, _records.Count);
        if (count <= 0) return;

        var models = new List<ItemActivityCardModel>(count);
        var metrics = new List<ItemActivityRowMetrics>(count);
        for (int i = 0; i < count; i++)
        {
            ItemHistoryEntry record = _records[i];
            string leading = $"[{FormatRelativeTime(record.TimestampMs, _nowMs)}]";
            ItemActivityCardModel model = _cards.MeasureCard(record, _showTotal, maxRowWidth, leading);
            models.Add(model);
            metrics.Add(model.Metrics);
        }

        ItemActivityOverlayLayout layout = ItemActivityLayoutCalculator.Calculate(
            OverlayAnchor.TopRight,
            width,
            height,
            0.0,
            0.0,
            metrics,
            _cards.RowHeight,
            count,
            _cards.HorizontalPaddingScaled,
            GuiElement.scaled(ItemActivityCardRenderer.VerticalPadding),
            _cards.SegmentGapScaled,
            _cards.IconGapScaled,
            _cards.RowSpacingScaled,
            listMargin,
            0.0,
            maxRowWidth);

        for (int i = 0; i < layout.Rows.Count; i++)
        {
            _cards.RenderCard(
                layout.Rows[i],
                models[i],
                1.0,
                Bounds.absX,
                Bounds.absY,
                drawBackground: true,
                z: RenderZ);
        }
    }

    private static string FormatRelativeTime(long eventTimeMs, long nowMs)
    {
        long diffSec = Math.Max(0, (nowMs - eventTimeMs) / 1000);
        if (diffSec < 60) return $"{diffSec}s";
        long diffMin = diffSec / 60;
        if (diffMin < 60) return $"{diffMin}m";
        long diffHours = diffMin / 60;
        return $"{diffHours}h";
    }
}
