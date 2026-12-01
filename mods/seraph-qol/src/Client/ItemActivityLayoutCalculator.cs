using SeraphQoL.Config;

namespace SeraphQoL.Client;

public readonly record struct ItemActivitySegmentLayout(double X, double Y, double Width, double Height)
{
    public double Right => X + Width;
    public double Bottom => Y + Height;
}

public readonly record struct ItemActivityRowMetrics(
    double LeadingWidth,
    double QuantityWidth,
    double TotalWidth,
    double NameWidth,
    double IconSize);

public sealed record ItemActivityRowLayout(
    double BackgroundX,
    double BackgroundY,
    double BackgroundWidth,
    double BackgroundHeight,
    ItemActivitySegmentLayout Leading,
    ItemActivitySegmentLayout Quantity,
    ItemActivitySegmentLayout Total,
    ItemActivitySegmentLayout Name,
    ItemActivitySegmentLayout Icon)
{
    public bool HasLeading => Leading.Width > 0;
    public bool HasTotal => Total.Width > 0;
}

public sealed record ItemActivityOverlayLayout(IReadOnlyList<ItemActivityRowLayout> Rows);

public static class ItemActivityLayoutCalculator
{
    public const double DefaultHorizontalPadding = 10.0;
    public const double DefaultVerticalPadding = 4.0;
    public const double DefaultSegmentGap = 6.0;
    public const double DefaultIconGap = 10.0;
    public const double DefaultRowSpacing = 4.0;
    public const double DefaultScreenMargin = 24.0;
    public const double DefaultMinScreenMargin = 8.0;
    public const double DefaultMaxRowWidth = 360.0;

    public static ItemActivityOverlayLayout Calculate(
        OverlayAnchor anchor,
        double screenWidth,
        double screenHeight,
        double offsetX,
        double offsetY,
        IReadOnlyList<ItemActivityRowMetrics> rows,
        double rowHeight,
        int maxVisibleEntries,
        double horizontalPadding = DefaultHorizontalPadding,
        double verticalPadding = DefaultVerticalPadding,
        double segmentGap = DefaultSegmentGap,
        double iconGap = DefaultIconGap,
        double rowSpacing = DefaultRowSpacing,
        double screenMargin = DefaultScreenMargin,
        double minScreenMargin = DefaultMinScreenMargin,
        double maxRowWidth = DefaultMaxRowWidth)
    {
        if (rows.Count == 0 || maxVisibleEntries <= 0 || rowHeight <= 0)
        {
            return new ItemActivityOverlayLayout(Array.Empty<ItemActivityRowLayout>());
        }

        bool rightAnchored = anchor is OverlayAnchor.TopRight or OverlayAnchor.BottomRight;
        bool topAnchored = anchor is OverlayAnchor.TopLeft or OverlayAnchor.TopRight;
        int count = Math.Min(maxVisibleEntries, rows.Count);
        var layouts = new List<ItemActivityRowLayout>(count);

        for (int i = 0; i < count; i++)
        {
            ItemActivityRowMetrics metrics = rows[i];
            double leadingWidth = Math.Max(0.0, metrics.LeadingWidth);
            double quantityWidth = Math.Max(0.0, metrics.QuantityWidth);
            double totalWidth = Math.Max(0.0, metrics.TotalWidth);
            double nameWidth = Math.Max(0.0, metrics.NameWidth);
            double iconSize = Math.Max(0.0, metrics.IconSize);

            double fixedWidth = horizontalPadding * 2.0
                + leadingWidth
                + (leadingWidth > 0.0 ? segmentGap : 0.0)
                + quantityWidth
                + (totalWidth > 0.0 ? segmentGap + totalWidth : 0.0)
                + segmentGap
                + iconGap
                + iconSize;

            double availableNameWidth = maxRowWidth - fixedWidth;
            if (nameWidth > availableNameWidth)
            {
                nameWidth = Math.Max(0.0, availableNameWidth);
            }

            double rowWidth = fixedWidth + nameWidth;
            double horizontalOrigin = CalculateHorizontalOrigin(
                rightAnchored,
                screenWidth,
                offsetX,
                rowWidth,
                screenMargin,
                minScreenMargin);

            double rowTop = CalculateRowTop(
                topAnchored,
                screenHeight,
                offsetY,
                i,
                rowHeight,
                rowSpacing,
                screenMargin,
                minScreenMargin);

            layouts.Add(BuildRowLayout(
                horizontalOrigin,
                rowTop,
                rowWidth,
                rowHeight,
                leadingWidth,
                quantityWidth,
                totalWidth,
                nameWidth,
                iconSize,
                rightAnchored,
                horizontalPadding,
                segmentGap,
                iconGap));
        }

        return new ItemActivityOverlayLayout(layouts);
    }

    private static double CalculateHorizontalOrigin(
        bool rightAnchored,
        double screenWidth,
        double offsetX,
        double rowWidth,
        double screenMargin,
        double minScreenMargin)
    {
        if (rightAnchored)
        {
            double rightEdge = ClampSafe(
                screenWidth - screenMargin + offsetX,
                minScreenMargin + rowWidth,
                screenWidth - minScreenMargin);
            return rightEdge - rowWidth;
        }

        return ClampSafe(
            screenMargin + offsetX,
            minScreenMargin,
            screenWidth - minScreenMargin - rowWidth);
    }

    private static double CalculateRowTop(
        bool topAnchored,
        double screenHeight,
        double offsetY,
        int index,
        double rowHeight,
        double rowSpacing,
        double screenMargin,
        double minScreenMargin)
    {
        double step = rowHeight + rowSpacing;
        double rowTop;

        if (topAnchored)
        {
            double baseTop = ClampSafe(
                screenMargin + offsetY,
                minScreenMargin,
                screenHeight - minScreenMargin - rowHeight);
            rowTop = baseTop + index * step;
        }
        else
        {
            double baseBottom = ClampSafe(
                screenHeight - screenMargin + offsetY,
                minScreenMargin + rowHeight,
                screenHeight - minScreenMargin);
            rowTop = baseBottom - rowHeight - index * step;
        }

        return ClampSafe(rowTop, minScreenMargin, screenHeight - minScreenMargin - rowHeight);
    }

    private static ItemActivityRowLayout BuildRowLayout(
        double left,
        double top,
        double rowWidth,
        double rowHeight,
        double leadingWidth,
        double quantityWidth,
        double totalWidth,
        double nameWidth,
        double iconSize,
        bool rightAnchored,
        double horizontalPadding,
        double segmentGap,
        double iconGap)
    {
        double iconY = top + (rowHeight - iconSize) / 2.0;

        if (rightAnchored)
        {
            double x = left + horizontalPadding;
            var leading = new ItemActivitySegmentLayout(x, top, leadingWidth, rowHeight);
            if (leadingWidth > 0.0) x += leadingWidth + segmentGap;

            var quantity = new ItemActivitySegmentLayout(x, top, quantityWidth, rowHeight);
            x += quantityWidth + segmentGap;

            ItemActivitySegmentLayout total = totalWidth > 0.0
                ? new ItemActivitySegmentLayout(x, top, totalWidth, rowHeight)
                : default;
            if (totalWidth > 0.0) x += totalWidth + segmentGap;

            var name = new ItemActivitySegmentLayout(x, top, nameWidth, rowHeight);
            x += nameWidth + iconGap;

            var icon = new ItemActivitySegmentLayout(x, iconY, iconSize, iconSize);

            return new ItemActivityRowLayout(
                left,
                top,
                rowWidth,
                rowHeight,
                leading,
                quantity,
                total,
                name,
                icon);
        }

        double cursor = left + horizontalPadding;
        var iconLeft = new ItemActivitySegmentLayout(cursor, iconY, iconSize, iconSize);
        cursor += iconSize + iconGap;

        var nameLeft = new ItemActivitySegmentLayout(cursor, top, nameWidth, rowHeight);
        cursor += nameWidth + segmentGap;

        var quantityLeft = new ItemActivitySegmentLayout(cursor, top, quantityWidth, rowHeight);
        cursor += quantityWidth + segmentGap;

        ItemActivitySegmentLayout totalLeft = totalWidth > 0.0
            ? new ItemActivitySegmentLayout(cursor, top, totalWidth, rowHeight)
            : default;
        if (totalWidth > 0.0) cursor += totalWidth + segmentGap;

        ItemActivitySegmentLayout leadingLeft = leadingWidth > 0.0
            ? new ItemActivitySegmentLayout(cursor, top, leadingWidth, rowHeight)
            : default;

        return new ItemActivityRowLayout(
            left,
            top,
            rowWidth,
            rowHeight,
            leadingLeft,
            quantityLeft,
            totalLeft,
            nameLeft,
            iconLeft);
    }

    private static double ClampSafe(double value, double min, double max)
    {
        if (max < min) return min;
        return Math.Clamp(value, min, max);
    }
}
