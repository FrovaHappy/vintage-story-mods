namespace SeraphQoL.Visuals;

public readonly record struct WorldPoint3(double X, double Y, double Z);

public sealed record BeehiveAlert(double Distance, double Intensity);

/// <summary>
/// Aggregates nearby beehives into a single alert for the closest one. Pure domain.
/// </summary>
public static class BeehiveAlertPlanner
{
    public const double MinIntensity = 0.25;
    public const double MaxIntensity = 1.0;

    public static BeehiveAlert? FindNearest(
        WorldPoint3 player,
        IEnumerable<WorldPoint3> hives,
        double radius,
        double verticalRange)
    {
        if (radius <= 0) return null;

        double bestSquared = double.MaxValue;
        foreach (WorldPoint3 hive in hives)
        {
            double dy = Math.Abs(hive.Y - player.Y);
            if (dy > verticalRange) continue;

            double dx = hive.X - player.X;
            double dz = hive.Z - player.Z;
            double squared = (dx * dx) + (dz * dz);
            if (squared > radius * radius) continue;

            if (squared < bestSquared) bestSquared = squared;
        }

        if (bestSquared == double.MaxValue) return null;

        double distance = Math.Sqrt(bestSquared);
        double intensity = MinIntensity + ((MaxIntensity - MinIntensity) * (1.0 - Math.Clamp(distance / radius, 0.0, 1.0)));
        return new BeehiveAlert(distance, Math.Clamp(intensity, MinIntensity, MaxIntensity));
    }
}

/// <summary>
/// Proximity pulse timing: slow far away, faster as the hive gets closer.
/// </summary>
public static class BeehiveAlertPulse
{
    public const double FarPeriodMs = 1500.0;
    public const double NearPeriodMs = 450.0;

    public static double PeriodMs(double intensity)
    {
        double range = BeehiveAlertPlanner.MaxIntensity - BeehiveAlertPlanner.MinIntensity;
        double proximity = range <= 0.0
            ? 0.0
            : Math.Clamp((intensity - BeehiveAlertPlanner.MinIntensity) / range, 0.0, 1.0);

        return FarPeriodMs + ((NearPeriodMs - FarPeriodMs) * proximity);
    }
}

public readonly record struct BeehivePulseFrame(
    double BeeAlpha,
    double PulseScale,
    double PulseAlpha);

/// <summary>
/// Drives the beehive HUD animation. The phase accumulates independently of
/// distance changes, so movement never restarts or freezes the pulse.
/// </summary>
public sealed class BeehiveHudAnimator
{
    public const double MinBeeAlpha = 0.05;
    public const double PulseStartScale = 0.50;
    public const double PulseEndScale = 2.0;
    public const double PulseStartAlpha = 0.70;

    private bool _initialized;
    private long _lastMs;
    private double _phase;

    internal double Phase => _phase;

    public BeehivePulseFrame Advance(long nowMs, double intensity)
    {
        if (!_initialized)
        {
            _initialized = true;
            _lastMs = nowMs;
        }

        double period = BeehiveAlertPulse.PeriodMs(intensity);
        double elapsed = Math.Max(0, nowMs - _lastMs);
        _lastMs = nowMs;
        _phase = Wrap01(_phase + (elapsed / period));

        double wave = 0.5 + (0.5 * Math.Cos(_phase * Math.PI * 2.0));
        double beeAlpha = MinBeeAlpha + ((1.0 - MinBeeAlpha) * wave);
        double pulseScale = PulseStartScale + ((PulseEndScale - PulseStartScale) * _phase);
        double pulseAlpha = _phase >= 0.999 ? 0.0 : PulseStartAlpha * (1.0 - _phase);

        return new BeehivePulseFrame(beeAlpha, pulseScale, pulseAlpha);
    }

    public void Reset()
    {
        _initialized = false;
        _lastMs = 0;
        _phase = 0.0;
    }

    private static double Wrap01(double value)
    {
        value %= 1.0;
        return value < 0.0 ? value + 1.0 : value;
    }
}

/// <summary>
/// Keeps the aggregated beehive alert visible for a linger period after leaving the radius.
/// </summary>
public sealed class BeehiveAlertState
{
    private long _lastSeenMs;

    public BeehiveAlert? Current { get; private set; }
    public bool IsVisible { get; private set; }

    public bool Update(long nowMs, BeehiveAlert? detected, int lingerMs)
    {
        if (detected != null)
        {
            Current = detected;
            IsVisible = true;
            _lastSeenMs = nowMs;
            return true;
        }

        if (!IsVisible) return false;

        if (nowMs - _lastSeenMs >= Math.Max(0, lingerMs))
        {
            Reset();
            return false;
        }

        return true;
    }

    public void Reset()
    {
        Current = null;
        IsVisible = false;
        _lastSeenMs = 0;
    }
}
