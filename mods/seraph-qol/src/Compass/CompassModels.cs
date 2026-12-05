namespace SeraphQoL.Compass;

/// <summary>
/// Fixed cardinal and ordinal bearings shown by the compass strip, in clockwise order.
/// </summary>
public enum CompassDirection
{
    North = 0,
    NorthEast = 1,
    East = 2,
    SouthEast = 3,
    South = 4,
    SouthWest = 5,
    West = 6,
    NorthWest = 7
}

public static class CompassDirections
{
    public static readonly CompassDirection[] All =
    [
        CompassDirection.North,
        CompassDirection.NorthEast,
        CompassDirection.East,
        CompassDirection.SouthEast,
        CompassDirection.South,
        CompassDirection.SouthWest,
        CompassDirection.West,
        CompassDirection.NorthWest
    ];

    public static double BearingDegrees(this CompassDirection direction) => (int)direction * 45.0;

    public static bool IsOrdinal(this CompassDirection direction) => ((int)direction & 1) == 1;

    public static string LabelKey(this CompassDirection direction) => direction switch
    {
        CompassDirection.North => "compass-dir-n",
        CompassDirection.NorthEast => "compass-dir-ne",
        CompassDirection.East => "compass-dir-e",
        CompassDirection.SouthEast => "compass-dir-se",
        CompassDirection.South => "compass-dir-s",
        CompassDirection.SouthWest => "compass-dir-sw",
        CompassDirection.West => "compass-dir-w",
        _ => "compass-dir-nw"
    };
}

/// <summary>
/// Immutable copy of the waypoint data needed by the HUD, so rendering never reads the live layer list.
/// </summary>
public readonly record struct CompassWaypointCandidate(
    double X,
    double Y,
    double Z,
    string Icon,
    int Color,
    bool Pinned);

public readonly record struct CompassWaypointPlacement(
    CompassWaypointCandidate Waypoint,
    double BearingDegrees,
    double DeltaDegrees,
    float X,
    int DistanceMeters);

/// <summary>
/// Result of projecting the visible waypoints for one frame.
/// </summary>
public sealed class CompassPlan
{
    public double HeadingDegrees { get; init; }
    public double SpanDegrees { get; init; }
    public float StripLeft { get; init; }
    public float StripWidth { get; init; }
    public List<CompassWaypointPlacement> Waypoints { get; } = [];
    public CompassWaypointPlacement? CenterWaypoint { get; set; }
}
