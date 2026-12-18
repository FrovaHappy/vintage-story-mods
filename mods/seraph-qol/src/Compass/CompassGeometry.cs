namespace SeraphQoL.Compass;

/// <summary>
/// Shared layout math for the compass HUD and for the block-info HUD margin patch.
/// All values are expressed in unscaled GUI units; callers apply <see cref="Vintagestory.API.Client.GuiElement.scaled(double)"/>.
/// </summary>
public static class CompassGeometry
{
    public const double LabelOffset = 22.0;
    public const double WaypointOffset = 22.0;
    public const double DistanceOffset = 42.0;
    private const double BlockInfoClearance = 56.0;
    public const double HorizontalInset = 10.0;
    public const double MinimumStripWidth = 120.0;

    public static double NormalizeScale(double scale) =>
        double.IsNaN(scale) || scale <= 0.0 ? 1.0 : scale;

    public static double ComputeBlockInfoMargin(int verticalOffset, double scale) =>
        ComputeLineY(verticalOffset, scale) + BlockInfoClearance * NormalizeScale(scale);

    /// <summary>
    /// Vertical center of the strip line. The offset compensation keeps the label at the same
    /// distance from the top edge when the scale changes, and the minimum keeps it on screen.
    /// </summary>
    public static double ComputeLineY(int verticalOffset, double scale)
    {
        double s = NormalizeScale(scale);
        return Math.Max(verticalOffset + (LabelOffset * (s - 1.0)), (30.0 * s) + 2.0);
    }

    /// <summary>
    /// Usable horizontal strip, in the same units as <paramref name="frameWidth"/>.
    /// <paramref name="margin"/> is the margin per side in those units (the renderer derives it from a percentage).
    /// The inset leaves room for the outward arrowheads inside the configured margin.
    /// </summary>
    public static (float Left, float Right, float Width) ComputeHorizontalStrip(
        float frameWidth,
        double margin,
        double scale)
    {
        double s = NormalizeScale(scale);
        double inset = HorizontalInset * s;
        float left = (float)(margin + inset);
        float right = (float)(frameWidth - margin - inset);
        return (left, right, Math.Max(0f, right - left));
    }
}
