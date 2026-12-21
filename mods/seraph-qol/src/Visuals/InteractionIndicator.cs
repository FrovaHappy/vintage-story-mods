using SeraphQoL.Config;

namespace SeraphQoL.Visuals;

internal struct IndicatorBounds
{
    private double left, right;
    public bool HasPoints { get; private set; }
    public double Center => (left + right) / 2;
    public double Top { get; private set; }

    public void Include(double x, double y)
    {
        if (!double.IsFinite(x) || !double.IsFinite(y)) return;
        left = HasPoints ? Math.Min(left, x) : x;
        right = HasPoints ? Math.Max(right, x) : x;
        Top = HasPoints ? Math.Min(Top, y) : y;
        HasPoints = true;
    }
}

internal readonly record struct InteractionIndicator(bool Visible, bool Gear, bool Warning, float Progress)
{
    internal static float WarningBottom(int frameHeight, float height, float gap)
        => frameHeight * .5f + gap + height;

    // Shape coordinates are in sixteenths. The pose already includes the element's origin.
    internal static (double X, double Y, double Z) Corner(float[] m, double width, double height, double depth, int index)
    {
        double x = (index & 1) == 0 ? 0 : width / 16;
        double y = (index & 2) == 0 ? 0 : height / 16;
        double z = (index & 4) == 0 ? 0 : depth / 16;
        return (m[12] + m[0] * x + m[4] * y + m[8] * z,
            m[13] + m[1] * x + m[5] * y + m[9] * z,
            m[14] + m[2] * x + m[6] * y + m[10] * z);
    }

    // Vanilla ItemKnife applies stability and consumes the gear at 1.95 s.
    public static InteractionIndicator Plan(SeraphQoLClientConfig config, bool harvestable,
        bool gear, bool active, long elapsedMs, float harvestSeconds)
    {
        bool warning = gear && config.InteractionWarnings;
        if (!config.EnableInteractionIndicator || (!harvestable && !warning && !(gear && active))
            || (config.InteractionWarningsOnly && !warning)) return default;

        float duration = gear ? 1950f : harvestSeconds * 1000f;
        float progress = active && config.InteractionProgress && duration > 0 && float.IsFinite(duration)
            ? Math.Clamp(elapsedMs / duration, 0f, 1f) : 0;
        return new(true, gear, warning, progress);
    }
}
