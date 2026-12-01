using SeraphQoL.Client;
using SeraphQoL.Config;
using Xunit;

namespace SeraphQoL.Tests;

public sealed class ItemActivityLayoutTests
{
    private static readonly ItemActivityRowMetrics SampleMetrics = new(
        LeadingWidth: 0.0,
        QuantityWidth: 20.0,
        TotalWidth: 30.0,
        NameWidth: 100.0,
        IconSize: 22.0);

    private static ItemActivityOverlayLayout Calculate(
        OverlayAnchor anchor,
        double offsetX = 0.0,
        double offsetY = 0.0,
        int rowCount = 1,
        int maxVisible = 10,
        double maxRowWidth = 360.0)
    {
        var rows = Enumerable.Repeat(SampleMetrics, rowCount).ToArray();
        return ItemActivityLayoutCalculator.Calculate(
            anchor,
            screenWidth: 1000.0,
            screenHeight: 800.0,
            offsetX: offsetX,
            offsetY: offsetY,
            rows: rows,
            rowHeight: 30.0,
            maxVisibleEntries: maxVisible,
            horizontalPadding: 10.0,
            verticalPadding: 4.0,
            segmentGap: 6.0,
            iconGap: 10.0,
            rowSpacing: 4.0,
            screenMargin: 24.0,
            minScreenMargin: 8.0,
            maxRowWidth: maxRowWidth);
    }

    [Fact]
    public void BottomRight_PlacesQuantityThenTotalThenNameThenIcon()
    {
        ItemActivityRowLayout row = Assert.Single(Calculate(OverlayAnchor.BottomRight).Rows);

        Assert.Equal(762.0, row.BackgroundX, 3);
        Assert.Equal(746.0, row.BackgroundY, 3);
        Assert.Equal(214.0, row.BackgroundWidth, 3);
        Assert.Equal(30.0, row.BackgroundHeight, 3);
        Assert.Equal(772.0, row.Quantity.X, 3);
        Assert.Equal(798.0, row.Total.X, 3);
        Assert.Equal(834.0, row.Name.X, 3);
        Assert.Equal(944.0, row.Icon.X, 3);
        Assert.Equal(966.0, row.Icon.Right, 3);
        Assert.Equal(10.0, row.Icon.X - row.Name.Right, 3);
        Assert.True(row.Quantity.X < row.Total.X);
        Assert.True(row.Total.X < row.Name.X);
        Assert.True(row.Name.X < row.Icon.X);
    }

    [Fact]
    public void TopLeft_PlacesIconThenNameThenQuantityThenTotal()
    {
        ItemActivityRowLayout row = Assert.Single(Calculate(OverlayAnchor.TopLeft).Rows);

        Assert.Equal(24.0, row.BackgroundX, 3);
        Assert.Equal(24.0, row.BackgroundY, 3);
        Assert.Equal(34.0, row.Icon.X, 3);
        Assert.Equal(56.0, row.Icon.Right, 3);
        Assert.Equal(66.0, row.Name.X, 3);
        Assert.Equal(172.0, row.Quantity.X, 3);
        Assert.Equal(198.0, row.Total.X, 3);
        Assert.Equal(228.0, row.Total.Right, 3);
        Assert.Equal(10.0, row.Name.X - row.Icon.Right, 3);
        Assert.True(row.Icon.X < row.Name.X);
        Assert.True(row.Name.X < row.Quantity.X);
        Assert.True(row.Quantity.X < row.Total.X);
    }

    [Theory]
    [InlineData(OverlayAnchor.TopRight, 24.0, 944.0)]
    [InlineData(OverlayAnchor.BottomLeft, 746.0, 34.0)]
    public void MixedAnchors_PlaceIconAtOuterEdge(OverlayAnchor anchor, double expectedTop, double expectedIconX)
    {
        ItemActivityRowLayout row = Assert.Single(Calculate(anchor).Rows);

        Assert.Equal(expectedTop, row.BackgroundY, 3);
        Assert.Equal(expectedIconX, row.Icon.X, 3);
    }

    [Theory]
    [InlineData(1000.0, 992.0)]
    [InlineData(-1000.0, 222.0)]
    public void RightAnchor_HorizontalOffsetIsClampedInsideScreen(double offsetX, double expectedRightEdge)
    {
        ItemActivityRowLayout row = Assert.Single(Calculate(OverlayAnchor.BottomRight, offsetX: offsetX).Rows);

        Assert.Equal(expectedRightEdge, row.BackgroundX + row.BackgroundWidth, 3);
    }

    [Theory]
    [InlineData(1000.0, 762.0)]
    [InlineData(-1000.0, 8.0)]
    public void BottomAnchor_VerticalOffsetIsClampedInsideScreen(double offsetY, double expectedTop)
    {
        ItemActivityRowLayout row = Assert.Single(Calculate(OverlayAnchor.BottomRight, offsetY: offsetY).Rows);

        Assert.Equal(expectedTop, row.BackgroundY, 3);
    }

    [Fact]
    public void TopAnchor_StacksRowsDownwards()
    {
        IReadOnlyList<ItemActivityRowLayout> rows = Calculate(OverlayAnchor.TopLeft, rowCount: 2).Rows;

        Assert.Equal(24.0, rows[0].BackgroundY, 3);
        Assert.Equal(58.0, rows[1].BackgroundY, 3);
    }

    [Fact]
    public void BottomAnchor_StacksRowsUpwards()
    {
        IReadOnlyList<ItemActivityRowLayout> rows = Calculate(OverlayAnchor.BottomRight, rowCount: 2).Rows;

        Assert.Equal(746.0, rows[0].BackgroundY, 3);
        Assert.Equal(712.0, rows[1].BackgroundY, 3);
    }

    [Fact]
    public void MaxVisibleEntries_LimitsReturnedRows()
    {
        IReadOnlyList<ItemActivityRowLayout> rows = Calculate(OverlayAnchor.TopRight, rowCount: 5, maxVisible: 3).Rows;

        Assert.Equal(3, rows.Count);
    }

    [Fact]
    public void LongName_IsClampedToMaximumRowWidth()
    {
        var metrics = new ItemActivityRowMetrics(0.0, 20.0, 30.0, 1000.0, 22.0);
        ItemActivityOverlayLayout layout = ItemActivityLayoutCalculator.Calculate(
            OverlayAnchor.BottomRight,
            screenWidth: 1000.0,
            screenHeight: 800.0,
            offsetX: 0.0,
            offsetY: 0.0,
            rows: [metrics],
            rowHeight: 30.0,
            maxVisibleEntries: 10,
            horizontalPadding: 10.0,
            verticalPadding: 4.0,
            segmentGap: 6.0,
            iconGap: 10.0,
            rowSpacing: 4.0,
            screenMargin: 24.0,
            minScreenMargin: 8.0,
            maxRowWidth: 360.0);

        ItemActivityRowLayout row = Assert.Single(layout.Rows);

        Assert.Equal(360.0, row.BackgroundWidth, 3);
        Assert.True(row.Name.Right <= row.Icon.X - 10.0);
        Assert.True(row.Icon.Right <= row.BackgroundX + row.BackgroundWidth - 10.0);
    }
}
