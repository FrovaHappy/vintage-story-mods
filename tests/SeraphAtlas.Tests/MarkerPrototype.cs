namespace SeraphAtlas.Tests;

// Reference model for the projection and repaint experiments only.

internal readonly record struct Marker(int Id, double X, double Z, bool Visible, bool Pinned = false);
internal readonly record struct MarkerView(double OriginX, double OriginZ, double BlocksX, double BlocksZ,
    double Width, double Height, double Left, double Top, double Scale)
{
    public (double X, double Y) Project(Marker marker)
    {
        double x = (float)((marker.X - OriginX) / BlocksX * Width);
        double y = (float)((marker.Z - OriginZ) / BlocksZ * Height);
        // Match the game's two-pixel inset and preserve direction for pinned icons.
        if (marker.Pinned && (x < 2 || y < 2 || x > Width - 2 || y > Height - 2))
        {
            double w = Width / 2 - 2, h = Height / 2 - 2;
            double ratio = Math.Max(Math.Abs((x - w) / w), Math.Abs((y - h) / h));
            x = Math.Clamp(w + (x - w) / ratio, 2, Width - 2);
            y = Math.Clamp(h + (y - h) / ratio, 2, Height - 2);
        }
        return (Left + x, Top + y);
    }

    public List<int> Hits(ReadOnlySpan<Marker> markers, double x, double y, bool layerVisible = true)
    {
        List<int> hits = [];
        if (!layerVisible || Width <= 4 || Height <= 4 || BlocksX <= 0 || BlocksZ <= 0 ||
            x < Left || x >= Left + Width || y < Top || y >= Top + Height) return hits;
        double halfSize = 8 * Scale;
        foreach (var marker in markers)
        {
            if (!marker.Visible) continue;
            var center = Project(marker);
            if (Math.Abs(center.X - x) < halfSize && Math.Abs(center.Y - y) < halfSize)
                hits.Add(marker.Id);
        }
        return hits;
    }
}

internal readonly record struct Preset(string Name, string Icon, int Color);

internal sealed class RecentMarkers
{
    private readonly List<Preset> entries = [];

    public void Confirm(Preset preset, bool remember)
    {
        if (!remember) return;
        entries.Remove(preset);
        entries.Insert(0, preset);
    }

    public List<Preset> Window(int offset)
    {
        int start = Math.Clamp(offset, 0, entries.Count);
        return entries.GetRange(start, Math.Min(5, entries.Count - start));
    }
}
