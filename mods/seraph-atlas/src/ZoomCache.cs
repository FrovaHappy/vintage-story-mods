namespace SeraphAtlas;

// All zoom levels share one eviction budget. Only the current view pins tiles.
internal sealed class ZoomCache<T>(int limit, Func<int, int, int, T> create, Action<T> release)
    where T : class
{
    private readonly Dictionary<(int X, int Z, int Size), (T Tile, long Used)> pages = [];
    private readonly HashSet<(int X, int Z, int Size)> visible = [];
    private long generation;
    public int Size { get; private set; } = 256;
    public int Count => pages.Count;

    public void SetView(TerrainView? view)
    {
        visible.Clear();
        if (view is not { } next) return;
        Size = next.Size;
        generation++;
        foreach (var (x, z) in next.Pages())
        {
            var key = (x, z, Size);
            visible.Add(key);
            if (pages.TryGetValue(key, out var entry)) pages[key] = (entry.Tile, generation);
        }
    }

    private static (int, int, int) Key(ChunkAddress address, int size)
    {
        var (x, z) = address.Page(size);
        return (x, z, size);
    }

    public bool InView(ChunkAddress address) => visible.Contains(Key(address, Size));
    public T? Find(ChunkAddress address, int size) =>
        pages.TryGetValue(Key(address, size), out var entry) ? entry.Tile : null;

    public int SumBuffers(Func<T, int> bytes)
    {
        int total = 0;
        foreach (var entry in pages.Values) total += bytes(entry.Tile);
        return total;
    }

    // Speculative pages never displace visible or previously visited terrain.
    public T? Prepare(ChunkAddress address, int size)
    {
        var key = Key(address, size);
        if (pages.TryGetValue(key, out var existing)) return existing.Tile;
        if (pages.Count >= limit) return null;
        var tile = create(key.Item1, key.Item2, size);
        pages.Add(key, (tile, 0));
        return tile;
    }

    public T? Get(ChunkAddress address)
    {
        var key = Key(address, Size);
        if (!visible.Contains(key)) return null;
        if (pages.TryGetValue(key, out var existing)) return existing.Tile;
        if (pages.Count == limit)
        {
            long oldest = long.MaxValue;
            (int, int, int) victim = default;
            foreach (var pair in pages)
                if (!visible.Contains(pair.Key) && pair.Value.Used < oldest)
                    (victim, oldest) = (pair.Key, pair.Value.Used);
            if (oldest == long.MaxValue) return null;
            release(pages[victim].Tile);
            pages.Remove(victim);
        }
        var tile = create(key.Item1, key.Item2, Size);
        pages.Add(key, (tile, generation));
        return tile;
    }

    public IEnumerable<T> Visible()
    {
        foreach (var key in visible)
            if (pages.TryGetValue(key, out var entry)) yield return entry.Tile;
    }

    public void Clear()
    {
        foreach (var entry in pages.Values) release(entry.Tile);
        pages.Clear();
        visible.Clear();
    }
}

// Only publish negative results after the full scan. Include writes behind the scan cursor.
internal sealed class OverviewScan
{
    private readonly Dictionary<(int X, int Z), ulong> absent = [];

    public OverviewScan(ChunkAddress center)
    {
        var area = new TerrainView(new(center.X - 76, center.Z - 51),
            new(center.X + 76, center.Z + 51), 512);
        foreach (var section in area.SectionsToLoad((_, _) => 0))
            absent[(section.X, section.Z)] = ulong.MaxValue;
    }

    public bool Include(ChunkAddress key)
    {
        var section = (key.X & ~7, key.Z & ~7);
        if (!absent.TryGetValue(section, out ulong mask)) return false;
        absent[section] = mask & ~(1UL << ((key.Z & 7) * 8 + (key.X & 7)));
        return true;
    }

    public void Publish(KnownGaps gaps)
    {
        foreach (var (section, mask) in absent)
            if (mask != 0) gaps.Remember(section.X, section.Z, mask);
    }
}

// Access under the read queue lock. Forgetting a mask only costs another SQL read.
internal sealed class KnownGaps
{
    private readonly Dictionary<(int, int), ulong> masks = [];

    public ulong ToRead(int x, int z, ulong requested) => requested & ~masks.GetValueOrDefault((x, z));

    public void Remember(int x, int z, ulong absent)
    {
        if (masks.Count >= 8192) masks.Clear();
        masks[(x, z)] = masks.GetValueOrDefault((x, z)) | absent;
    }

    public void Filled(ChunkAddress address)
    {
        var key = (address.X & ~7, address.Z & ~7);
        if (!masks.TryGetValue(key, out ulong mask)) return;
        mask &= ~(1UL << ((address.Z & 7) * 8 + (address.X & 7)));
        if (mask == 0) masks.Remove(key);
        else masks[key] = mask;
    }
}
