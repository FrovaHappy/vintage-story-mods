using SeraphQoL.Compass;
using Xunit;

namespace SeraphQoL.Tests;

public sealed class CompassPlannerTests
{
    [Theory]
    [InlineData(72, 1, 128)]
    [InlineData(32, 2, 174)]
    [InlineData(32, 0, 88)]
    public void BlockInfoClearsCompassAtConfiguredScale(int offset, double scale, double expected)
    {
        Assert.Equal(expected, CompassGeometry.ComputeBlockInfoMargin(offset, scale), 6);
    }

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

    [Fact]
    public void FillPlacements_FiltersUnpinnedDistanceAndOffSpanAndSortsFarFirst()
    {
        var waypoints = new List<CompassWaypointCandidate>
        {
            new(0.0, 0.0, -100.0, "spiral", unchecked((int)0xFF00FF00), Pinned: true),
            new(100.0, 0.0, 0.0, "spiral", unchecked((int)0xFFFF0000), Pinned: true),
            new(0.0, 0.0, -50.0, "spiral", unchecked((int)0xFF00FFFF), Pinned: false)
        };

        var output = new List<CompassWaypointPlacement>();
        CompassPlanner.FillPlacements(
            waypoints,
            playerX: 0.0,
            playerY: 0.0,
            playerZ: 0.0,
            headingDegrees: 0.0,
            spanDegrees: 91.0,
            stripLeft: 0f,
            stripWidth: 910f,
            showUnpinned: false,
            maxWaypointDistance: 0,
            output);

        CompassWaypointPlacement only = Assert.Single(output);
        Assert.Equal(100, only.DistanceMeters);
        Assert.Equal(0.0, only.DeltaDegrees, 6);

        CompassPlanner.FillPlacements(
            waypoints,
            playerX: 0.0,
            playerY: 0.0,
            playerZ: 0.0,
            headingDegrees: 0.0,
            spanDegrees: 91.0,
            stripLeft: 0f,
            stripWidth: 910f,
            showUnpinned: true,
            maxWaypointDistance: 60,
            output);

        only = Assert.Single(output);
        Assert.Equal(50, only.DistanceMeters);
        Assert.True(only.Waypoint.Pinned == false);
    }

    [Fact]
    public void SelectCenterWaypoint_UsesThresholdThenDistanceTieBreak()
    {
        var placements = new List<CompassWaypointPlacement>
        {
            MakePlacement(delta: 10.0, meters: 50),
            MakePlacement(delta: 5.0, meters: 200),
            MakePlacement(delta: 5.0, meters: 150),
            MakePlacement(delta: -2.0, meters: 400)
        };

        CompassWaypointPlacement? center = CompassPlanner.SelectCenterWaypoint(placements, 6.0);

        Assert.NotNull(center);
        Assert.Equal(-2.0, center.Value.DeltaDegrees, 6);

        var tie = new List<CompassWaypointPlacement>
        {
            MakePlacement(delta: 5.0, meters: 200),
            MakePlacement(delta: -5.0, meters: 150)
        };

        CompassWaypointPlacement? tied = CompassPlanner.SelectCenterWaypoint(tie, 6.0);
        Assert.NotNull(tied);
        Assert.Equal(150, tied.Value.DistanceMeters);

        var none = new List<CompassWaypointPlacement> { MakePlacement(delta: 20.0, meters: 10) };
        Assert.Null(CompassPlanner.SelectCenterWaypoint(none, 6.0));
    }

    [Theory]
    [InlineData(512.4, 512)]
    [InlineData(512.5, 513)]
    [InlineData(-3.0, 0)]
    [InlineData(double.NaN, 0)]
    public void RoundDistance_UsesAwayFromZero(double distance, int expected)
    {
        Assert.Equal(expected, CompassPlanner.RoundDistance(distance));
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

    private static CompassWaypointPlacement MakePlacement(double delta, int meters) =>
        new(
            new CompassWaypointCandidate(0.0, 0.0, -meters, "spiral", 0, true),
            BearingDegrees: CompassPlanner.NormalizeDegrees(delta),
            DeltaDegrees: delta,
            X: 0f,
            DistanceMeters: meters);
}
