using SeraphQoL.Compass;
using Xunit;

namespace SeraphQoL.Tests;

public sealed class CompassBearingTests
{
    [Theory]
    [InlineData(-10.0, 350.0)]
    [InlineData(370.0, 10.0)]
    [InlineData(0.0, 0.0)]
    [InlineData(360.0, 0.0)]
    [InlineData(-370.0, 350.0)]
    public void NormalizeDegrees_WrapsIntoZeroToThreeSixty(double input, double expected)
    {
        Assert.Equal(expected, CompassPlanner.NormalizeDegrees(input), 6);
    }

    [Theory]
    [InlineData(350.0, 10.0, -20.0)]
    [InlineData(10.0, 350.0, 20.0)]
    [InlineData(0.0, 0.0, 0.0)]
    [InlineData(180.0, 0.0, -180.0)]
    public void SignedDeltaDegrees_ReturnsShortestRotation(double a, double b, double expected)
    {
        Assert.Equal(expected, CompassPlanner.SignedDeltaDegrees(a, b), 6);
    }

    [Theory]
    [InlineData(0.0, 180.0)]
    [InlineData(Math.PI / 2.0, 90.0)]
    [InlineData(Math.PI, 0.0)]
    [InlineData(3.0 * Math.PI / 2.0, 270.0)]
    public void BearingFromCameraYaw_MapsVanillaCameraToCompass(double yaw, double expected)
    {
        Assert.Equal(expected, CompassPlanner.BearingFromCameraYaw(yaw), 6);
    }

    [Theory]
    [InlineData(0.0, -1.0, 0.0)]
    [InlineData(1.0, 0.0, 90.0)]
    [InlineData(0.0, 1.0, 180.0)]
    [InlineData(-1.0, 0.0, 270.0)]
    [InlineData(0.0, 0.0, 0.0)]
    public void BearingToPoint_UsesNorthMinusZAndEastPlusX(double dx, double dz, double expected)
    {
        Assert.Equal(expected, CompassPlanner.BearingToPoint(dx, dz), 6);
    }

    [Theory]
    [InlineData(70.0, 91.0)]
    [InlineData(0.0, 40.0)]
    [InlineData(200.0, 180.0)]
    [InlineData(double.NaN, 91.0)]
    public void VisibleSpanDegrees_AppliesPaddingAndClamps(double fov, double expected)
    {
        Assert.Equal(expected, CompassPlanner.VisibleSpanDegrees(fov), 6);
    }

    [Fact]
    public void ProjectX_MapsCenterAndBorders()
    {
        Assert.Equal(50f, CompassPlanner.ProjectX(0f, 100f, 0.0, 90.0), 3);
        Assert.Equal(100f, CompassPlanner.ProjectX(0f, 100f, 45.0, 90.0), 3);
        Assert.Equal(0f, CompassPlanner.ProjectX(0f, 100f, -45.0, 90.0), 3);

        float outside = CompassPlanner.ProjectX(0f, 100f, 60.0, 90.0);
        Assert.True(outside > 100f);
    }
}
