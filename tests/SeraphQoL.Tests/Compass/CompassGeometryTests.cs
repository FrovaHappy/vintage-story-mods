using SeraphQoL.Compass;
using Xunit;

namespace SeraphQoL.Tests;

public sealed class CompassGeometryTests
{
    [Theory]
    [InlineData(72, 1, 128)]
    [InlineData(32, 2, 174)]
    [InlineData(32, 0, 88)]
    public void BlockInfoClearsCompassAtConfiguredScale(int offset, double scale, double expected)
    {
        Assert.Equal(expected, CompassGeometry.ComputeBlockInfoMargin(offset, scale), 6);
    }

    [Fact]
    public void ComputeLineY_CompensatesScaleAndKeepsLabelsOnScreen()
    {
        Assert.Equal(72.0, CompassGeometry.ComputeLineY(72, 1.0), 6);
        Assert.Equal(62.0, CompassGeometry.ComputeLineY(32, 2.0), 6);
        Assert.Equal(32.0, CompassGeometry.ComputeLineY(32, 1.0), 6);
    }

    [Fact]
    public void ComputeHorizontalStrip_LeavesRoomForArrowheads()
    {
        (float left, float right, float width) = CompassGeometry.ComputeHorizontalStrip(1920f, 1920f * 0.25, 1.0);

        Assert.Equal(490f, left, 3);
        Assert.Equal(1430f, right, 3);
        Assert.Equal(940f, width, 3);
    }
}
