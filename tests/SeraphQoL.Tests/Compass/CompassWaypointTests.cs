using SeraphQoL.Compass;
using Xunit;

namespace SeraphQoL.Tests;

public sealed class CompassWaypointTests
{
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

    private static CompassWaypointPlacement MakePlacement(double delta, int meters) =>
        new(
            new CompassWaypointCandidate(0.0, 0.0, -meters, "spiral", 0, true),
            BearingDegrees: CompassPlanner.NormalizeDegrees(delta),
            DeltaDegrees: delta,
            X: 0f,
            DistanceMeters: meters);
}
