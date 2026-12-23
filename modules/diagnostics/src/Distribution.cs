namespace Modules.Diagnostics;

// Nearest rank in 0.1 ms bins; preserve the actual sum even in the overflow bin.
internal sealed class Distribution
{
    private readonly int[] bins = new int[10001];
    private double sum, overflow;
    public int Count { get; private set; }
    public int[] Over { get; } = new int[4];
    public double Fps => sum > 0 ? Count * 1000 / sum : 0;

    public void Add(double ms)
    {
        if (!double.IsFinite(ms) || ms <= 0) return;
        Count++;
        sum += ms;
        int index = (int)Math.Min(Math.Round(ms * 10), 10000);
        bins[index]++;
        if (index == 10000) overflow += ms;
        if (ms > 16.67) Over[0]++;
        if (ms > 33.33) Over[1]++;
        if (ms > 50) Over[2]++;
        if (ms > 100) Over[3]++;
    }

    public double Percentile(double fraction)
    {
        int rank = (int)Math.Ceiling(Count * fraction);
        for (int i = 0; i < bins.Length; i++)
            if ((rank -= bins[i]) <= 0) return i / 10d;
        return 0;
    }

    public double LowFps
    {
        get
        {
            int tail = (Count + 99) / 100, remaining = tail;
            double duration = 0;
            for (int i = bins.Length - 1; remaining > 0 && i >= 0; i--)
            {
                int n = Math.Min(remaining, bins[i]);
                if (n == 0) continue;
                duration += n * (i == 10000 ? overflow / bins[i] : i / 10d);
                remaining -= n;
            }
            return duration > 0 ? 1000 * tail / duration : 0;
        }
    }
}
