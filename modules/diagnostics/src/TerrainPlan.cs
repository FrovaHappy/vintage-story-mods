namespace Modules.Diagnostics;

internal sealed record TourStop(int X, int Z, int NewColumns, List<(int X, int Z)> Points);

internal sealed class TerrainPlan
{
    private readonly int centerX, centerZ;
    private const double RadiusChunks = 1200.0 / 32;
    private const int Radius = (int)RadiusChunks;
    private const int BatchSize = 16;
    private readonly List<(int Left, int Right, int Z)> batches = new();
    private readonly List<int> totals = new() { 0 };
    private int batch;
    public int BatchIndex => Volatile.Read(ref batch);
    public int Completed => totals[BatchIndex];
    public int Count => totals[^1];
    public bool Done => BatchIndex == batches.Count;
    public (int Left, int Right, int Z) Current => batches[BatchIndex];

    public TerrainPlan(int x, int z, int width, int depth)
    {
        centerX = x;
        centerZ = z;
        if (x < Radius || x >= width - Radius) throw new ArgumentOutOfRangeException(nameof(x));
        if (z < Radius || z >= depth - Radius) throw new ArgumentOutOfRangeException(nameof(z));
        // Visit rows outwards from the centre. The engine takes inclusive bounds.
        for (int dz = 0; dz <= Radius; dz++)
        {
            int half = (int)Math.Sqrt(RadiusChunks * RadiusChunks - dz * dz);
            AddRow(z + dz, half);
            if (dz != 0) AddRow(z - dz, half);
        }

        void AddRow(int row, int half)
        {
            int middle = x - half % BatchSize;
            for (int left = middle; left <= x + half; left += BatchSize)
                Add(left, Math.Min(x + half, left + BatchSize - 1), row);
            for (int end = middle - 1; end >= x - half; end -= BatchSize)
                Add(end - BatchSize + 1, end, row);
        }
        void Add(int left, int right, int row)
        {
            batches.Add((left, right, row));
            totals.Add(totals[^1] + right - left + 1);
        }
    }

    public List<TourStop> Tour()
    {
        var all = new List<(int X, int Z)>(Count);
        foreach (var (left, right, z) in batches)
            for (int x = left; x <= right; x++) all.Add((x, z));
        var stops = new List<TourStop>();
        var tiles = all.GroupBy(p => (X: (int)Math.Round((p.X-centerX)/11d), Z: (int)Math.Round((p.Z-centerZ)/11d)));
        foreach (var tile in tiles.OrderBy(t => t.Key.Z).ThenBy(t => t.Key.Z % 2 == 0 ? t.Key.X : -t.Key.X))
        {
            var points = tile.ToList();
            int x = (int)Math.Round(points.Average(p => p.X) - centerX) + centerX;
            int z = (int)Math.Round(points.Average(p => p.Z) - centerZ) + centerZ;
            int count = points.Count;
            // Pad clipped edge tiles with nearby in-circle columns to trigger vanilla's disk write.
            if (count < 112)
            {
                var extra = all.Except(points).OrderBy(p => (p.X-x)*(p.X-x) + (p.Z-z)*(p.Z-z)).Take(112-count).ToArray();
                points.AddRange(extra);
            }
            stops.Add(new TourStop(x, z, count, points));
        }
        return stops;
    }

    // Vanilla writes when more than 100 distinct images are pending. Keep rows intact.
    public List<(int X, int Z)> DiscoveryGroup()
    {
        var result = new List<(int, int)>(128);
        for (int i = BatchIndex; i < batches.Count && result.Count < 112; i++)
        {
            var (left, right, z) = batches[i];
            for (int x = left; x <= right; x++) result.Add((x, z));
        }
        return result;
    }

    public void Complete(int index)
    {
        if ((uint)index < batches.Count) Interlocked.CompareExchange(ref batch, index + 1, index);
    }
}
