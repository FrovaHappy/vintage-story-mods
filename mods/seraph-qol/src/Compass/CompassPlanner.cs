namespace SeraphQoL.Compass;

/// <summary>
/// Pure angular and projection math for the compass HUD. No game types, so it is fully unit-testable.
/// </summary>
public static class CompassPlanner
{
    public const double CenterThresholdDegrees = 6.0;
    public const double DefaultFieldOfViewDegrees = 70.0;
    public const double MinimumSpanDegrees = 40.0;
    public const double MaximumSpanDegrees = 180.0;
    public const double SpanPaddingDegrees = 21.0;

    private const double RadiansToDegrees = 180.0 / Math.PI;

    public static double NormalizeDegrees(double value)
    {
        double normalized = value % 360.0;
        if (normalized < 0.0)
        {
            normalized += 360.0;
        }
        return normalized;
    }

    /// <summary>
    /// Signed shortest rotation from <paramref name="b"/> to <paramref name="a"/>,
    /// normalized to [-180, 180). Positive values project to the right of the screen.
    /// </summary>
    public static double SignedDeltaDegrees(double a, double b)
    {
        double delta = (a - b) % 360.0;
        if (delta >= 180.0)
        {
            delta -= 360.0;
        }
        else if (delta < -180.0)
        {
            delta += 360.0;
        }
        return delta;
    }

    /// <summary>
    /// Compass heading in degrees from the camera yaw in radians.
    /// Vintage Story uses 0 = south and PI = north; north becomes 0 degrees.
    /// </summary>
    public static double BearingFromCameraYaw(double cameraYawRadians) =>
        NormalizeDegrees(180.0 - (cameraYawRadians * RadiansToDegrees));

    /// <summary>
    /// Compass bearing of a world offset. North is -Z and east is +X.
    /// </summary>
    public static double BearingToPoint(double dx, double dz)
    {
        if (Math.Abs(dx) < 0.000001 && Math.Abs(dz) < 0.000001)
        {
            return 0.0;
        }

        return NormalizeDegrees(180.0 - (Math.Atan2(dx, dz) * RadiansToDegrees));
    }

    public static double VisibleSpanDegrees(double fieldOfViewDegrees)
    {
        if (double.IsNaN(fieldOfViewDegrees)
            || double.IsInfinity(fieldOfViewDegrees)
            || fieldOfViewDegrees < 0.0)
        {
            fieldOfViewDegrees = DefaultFieldOfViewDegrees;
        }

        return Math.Clamp(
            fieldOfViewDegrees + SpanPaddingDegrees,
            MinimumSpanDegrees,
            MaximumSpanDegrees);
    }

    public static float ProjectX(
        float stripLeft,
        float stripWidth,
        double deltaDegrees,
        double spanDegrees)
    {
        if (spanDegrees <= 0.0)
        {
            return stripLeft + (stripWidth * 0.5f);
        }

        return stripLeft + (float)((0.5 + (deltaDegrees / spanDegrees)) * stripWidth);
    }

    public static CompassPlan BuildPlan(
        IReadOnlyList<CompassWaypointCandidate> waypoints,
        double playerX,
        double playerY,
        double playerZ,
        double cameraYawRadians,
        double fieldOfViewDegrees,
        float stripLeft,
        float stripWidth,
        bool showUnpinned,
        int maxWaypointDistance)
    {
        var plan = new CompassPlan
        {
            HeadingDegrees = BearingFromCameraYaw(cameraYawRadians),
            SpanDegrees = VisibleSpanDegrees(fieldOfViewDegrees),
            StripLeft = stripLeft,
            StripWidth = stripWidth
        };

        FillPlacements(
            waypoints,
            playerX,
            playerY,
            playerZ,
            plan.HeadingDegrees,
            plan.SpanDegrees,
            stripLeft,
            stripWidth,
            showUnpinned,
            maxWaypointDistance,
            plan.Waypoints);

        plan.CenterWaypoint = SelectCenterWaypoint(plan.Waypoints, CenterThresholdDegrees);
        return plan;
    }

    public static void FillPlacements(
        IReadOnlyList<CompassWaypointCandidate> waypoints,
        double playerX,
        double playerY,
        double playerZ,
        double headingDegrees,
        double spanDegrees,
        float stripLeft,
        float stripWidth,
        bool showUnpinned,
        int maxWaypointDistance,
        List<CompassWaypointPlacement> output)
    {
        output.Clear();
        double halfSpan = spanDegrees * 0.5;
        double maxDistance = maxWaypointDistance > 0 ? maxWaypointDistance : double.MaxValue;

        for (int i = 0; i < waypoints.Count; i++)
        {
            CompassWaypointCandidate waypoint = waypoints[i];
            if (!showUnpinned && !waypoint.Pinned)
            {
                continue;
            }

            double dx = waypoint.X - playerX;
            double dy = waypoint.Y - playerY;
            double dz = waypoint.Z - playerZ;
            double distance = Math.Sqrt((dx * dx) + (dy * dy) + (dz * dz));
            if (distance > maxDistance)
            {
                continue;
            }

            double bearing = BearingToPoint(dx, dz);
            double delta = SignedDeltaDegrees(bearing, headingDegrees);
            if (Math.Abs(delta) > halfSpan)
            {
                continue;
            }

            output.Add(new CompassWaypointPlacement(
                waypoint,
                bearing,
                delta,
                ProjectX(stripLeft, stripWidth, delta, spanDegrees),
                RoundDistance(distance)));
        }

        // Far waypoints first so nearby icons are drawn on top.
        output.Sort(static (a, b) => b.DistanceMeters.CompareTo(a.DistanceMeters));
    }

    public static CompassWaypointPlacement? SelectCenterWaypoint(
        IReadOnlyList<CompassWaypointPlacement> placements,
        double thresholdDegrees)
    {
        CompassWaypointPlacement? best = null;
        double bestAbsDelta = double.MaxValue;

        for (int i = 0; i < placements.Count; i++)
        {
            CompassWaypointPlacement placement = placements[i];
            double absDelta = Math.Abs(placement.DeltaDegrees);
            if (absDelta > thresholdDegrees)
            {
                continue;
            }

            bool closerToCenter = absDelta < bestAbsDelta - 0.000001;
            bool sameDeltaButNearer =
                Math.Abs(absDelta - bestAbsDelta) <= 0.000001
                && best != null
                && placement.DistanceMeters < best.Value.DistanceMeters;

            if (best == null || closerToCenter || sameDeltaButNearer)
            {
                best = placement;
                bestAbsDelta = absDelta;
            }
        }

        return best;
    }

    public static int RoundDistance(double distance)
    {
        if (double.IsNaN(distance) || double.IsInfinity(distance))
        {
            return 0;
        }

        return (int)Math.Round(Math.Max(0.0, distance), MidpointRounding.AwayFromZero);
    }
}
