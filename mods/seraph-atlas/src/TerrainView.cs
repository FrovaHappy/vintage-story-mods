namespace SeraphAtlas;

internal readonly record struct TerrainView(ChunkAddress Min, ChunkAddress Max, int Size)
{
    public static TerrainView From(double left, double top, double right, double bottom)
    {
        var min = ChunkAddress.At((int)Math.Floor(left), (int)Math.Floor(top));
        var max = ChunkAddress.At((int)Math.Ceiling(right) - 1, (int)Math.Ceiling(bottom) - 1);
        int size = 256;
        while (size < 1024)
        {
            // Allow one extra page per axis for unaligned views, even while panning.
            int side = size / 32;
            if (((max.X - min.X + side) / side + 1) * ((max.Z - min.Z + side) / side + 1) <= 128) break;
            size *= 2;
        }
        return new(min, max, size);
    }

    public bool Contains(ChunkAddress address) => address.X >= Min.X && address.X <= Max.X &&
        address.Z >= Min.Z && address.Z <= Max.Z;

    // Each bit requests one chunk. Off-screen parts of edge pages are cache reads only.
    public IEnumerable<(int X, int Z, ulong Missing)> SectionsToLoad(Func<int, int, ulong> covered)
    {
        int side = Size / 32;
        foreach (var page in Pages())
        for (int z = page.Z * side; z < (page.Z + 1) * side; z += 8)
        for (int x = page.X * side; x < (page.X + 1) * side; x += 8)
        {
            ulong mask = ~covered(x, z);
            if (mask != 0) yield return (x, z, mask);
        }
    }

    public IEnumerable<(int X, int Z)> Pages()
    {
        var a = Min.Page(Size);
        var b = Max.Page(Size);
        for (int z = a.Z; z <= b.Z; z++)
        for (int x = a.X; x <= b.X; x++)
            yield return (x, z);
    }
}
