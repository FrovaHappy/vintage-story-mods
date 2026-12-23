namespace SeraphAtlas;

// Main thread only. Keep immutable, untinted images independently of zoom and GPU pages.
internal sealed class RecentTerrain(int capacity)
{
    private sealed class Section
    {
        public readonly ChunkImage?[] Images = new ChunkImage?[64];
        public ulong Present;
    }

    private readonly Dictionary<(int, int), Section> sections = [];
    private readonly Queue<(int, int)> order = [];

    public void Remember(ChunkAddress address, ChunkImage image)
    {
        if (!image.Usable) return;
        var key = (address.X & ~7, address.Z & ~7);
        if (!sections.TryGetValue(key, out var section))
        {
            if (sections.Count == capacity) sections.Remove(order.Dequeue());
            sections.Add(key, section = new());
            order.Enqueue(key);
        }
        int bit = (address.Z & 7) * 8 + (address.X & 7);
        section.Images[bit] = image;
        section.Present |= 1UL << bit;
    }

    public ulong TakeHits(int x, int z, ulong requested, Queue<(ChunkAddress Address, ChunkImage Image)> hits)
    {
        if (!sections.TryGetValue((x, z), out var section)) return requested;
        for (ulong bits = requested & section.Present; bits != 0; bits &= bits - 1)
        {
            int bit = System.Numerics.BitOperations.TrailingZeroCount(bits);
            hits.Enqueue((new(x + bit % 8, z + bit / 8), section.Images[bit]!));
        }
        return requested & ~section.Present;
    }
}
