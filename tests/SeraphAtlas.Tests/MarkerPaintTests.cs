using System.Diagnostics;
using Xunit;

namespace SeraphAtlas.Tests;

// CPU reference only. Four 256 px tiles, translucent symbols and a shadow margin.
public class MarkerPaintTests
{
    private readonly record struct Rect(int Left, int Top, int Right, int Bottom)
    {
        public Rect Clip(Rect other) => new(Math.Max(Left, other.Left), Math.Max(Top, other.Top),
            Math.Min(Right, other.Right), Math.Min(Bottom, other.Bottom));
    }

    private static readonly MarkerView View = new(0, 0, 512, 512, 512, 512, 0, 0, 1);
    private static readonly Rect Full = new(0, 0, 512, 512);

    private static Rect Bounds(Marker marker)
    {
        var (x, y) = View.Project(marker);
        return new((int)x - 8, (int)y - 8, (int)x + 10, (int)y + 10);
    }

    private static void Paint(byte[][] tiles, Marker[] markers, Rect area)
    {
        for (int i = 0; i < 4; i++)
        {
            int x = i % 2 * 256, y = i / 2 * 256;
            var clip = area.Clip(new(x, y, x + 256, y + 256));
            if (clip.Left >= clip.Right || clip.Top >= clip.Bottom) continue;
            var tile = tiles[i];
            for (int row = clip.Top; row < clip.Bottom; row++)
                tile.AsSpan((row - y) * 256 + clip.Left - x, clip.Right - clip.Left).Clear();
            foreach (var marker in markers)
            {
                if (!marker.Visible) continue;
                var rect = Bounds(marker).Clip(clip);
                if (rect.Left >= rect.Right) continue;
                for (int row = rect.Top; row < rect.Bottom; row++)
                for (int col = rect.Left; col < rect.Right; col++)
                {
                    int offset = (row - y) * 256 + col - x;
                    tile[offset] = (byte)((tile[offset] + marker.Id) / 2);
                }
            }
        }
    }

    [Theory]
    [InlineData(false, 256, 256)]
    [InlineData(true, 261, 251)]
    [InlineData(true, 3, 509)]
    public void LocalEditMatchesAllFourTiles(bool visible, int x, int z)
    {
        var markers = Enumerable.Range(1, 200)
            .Select(i => new Marker(i, i * 71 % 512, i * 113 % 512, true)).ToArray();
        markers[0] = new(202, 243, 255, true); // Center outside the old area, edge underneath.
        markers[1] = new(204, 268, 256, true);
        var old = markers[^1] = new(250, 256, 256, true);
        var local = Enumerable.Range(0, 4).Select(_ => new byte[65536]).ToArray();
        var full = Enumerable.Range(0, 4).Select(_ => new byte[65536]).ToArray();
        Paint(local, markers, Full);
        var next = markers[^1] = old with { Visible = visible, X = x, Z = z };
        void Partial()
        {
            Paint(local, markers, Bounds(old));
            if (visible) Paint(local, markers, Bounds(next));
        }
        Partial();
        Paint(full, markers, Full);
        for (int i = 0; i < 4; i++) Assert.True(full[i].AsSpan().SequenceEqual(local[i]));
        static double Median(Action paint)
        {
            var times = new double[31];
            for (int i = 0; i < times.Length; i++)
            {
                long start = Stopwatch.GetTimestamp();
                paint();
                times[i] = Stopwatch.GetElapsedTime(start).TotalMicroseconds;
            }
            Array.Sort(times);
            return times[15];
        }
        Console.WriteLine($"Marker edit {visible} {x},{z}: partial/full µs {Median(Partial):F1}/{Median(() => Paint(full, markers, Full)):F1}");
    }
}
