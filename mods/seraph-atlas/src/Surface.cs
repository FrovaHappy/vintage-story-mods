namespace SeraphAtlas;

// The client hands off ownership after capture. No engine objects cross the thread boundary.
internal sealed class Surface
{
    public readonly ushort[] Heights = new ushort[1024];
    public readonly ushort[] West = new ushort[32];
    public readonly ushort[] North = new ushort[32];
    public readonly int[] Colors = new int[1024];
    public readonly Deposit[] Materials = new Deposit[1024];
    private bool[]? missing;
    public int Missing { get; private set; }

    public void Skip(int index)
    {
        missing ??= new bool[1024];
        if (!missing[index]) Missing++;
        missing[index] = true;
    }

    public ChunkImage Draw()
    {
        Span<int> pixels = stackalloc int[1024];
        for (int i = 0; i < pixels.Length; i++)
        {
            if (missing?[i] == true)
            {
                pixels[i] = 0;
                continue;
            }
            int west = i % 32 == 0 ? West[i / 32] : Heights[i - 1];
            int north = i < 32 ? North[i] : Heights[i - 32];
            if (i % 32 != 0 && missing?[i - 1] == true) west = Heights[i];
            if (i >= 32 && missing?[i - 32] == true) north = Heights[i];
            int slope = Math.Clamp(2 * Heights[i] - west - north, -6, 6);
            pixels[i] = Tint.Mix(Colors[i], slope < 0 ? 0 : 0xffffff, Math.Abs(slope) * 6);
        }
        return ChunkImage.Observe(pixels, Materials);
    }
}

internal readonly record struct Tint(bool Clay, bool Peat, byte Opacity, bool Sepia = false)
{
    public int Apply(int color, Deposit deposit)
    {
        if (Sepia) color = MapStyle.Sepia(color);
        return deposit switch
        {
            Deposit.Clay when Clay => Mix(color, 0x426ce3, Opacity),
            Deposit.Peat when Peat => Mix(color, 0x392546, Opacity),
            _ => color
        };
    }

    public static int Mix(int color, int target, int amount)
    {
        amount = Math.Clamp(amount, 0, 100);
        int result = unchecked((int)0xff000000);
        for (int shift = 0; shift < 24; shift += 8)
            result |= (((color >> shift & 255) * (100 - amount) + (target >> shift & 255) * amount) / 100) << shift;
        return result;
    }
}

// One initial capture and at most four delayed attempts per loaded chunk.
// Only the client tick polls heights. Missing metadata costs no surface attempts.
internal sealed class HeightWait(int capacity)
{
    private readonly Queue<(ChunkAddress Key, long Until)> queue = new();
    private readonly HashSet<ChunkAddress> pending = [];

    public bool Contains(ChunkAddress key) => pending.Contains(key);

    public void Add(ChunkAddress key, long now)
    {
        if (queue.Count < capacity && pending.Add(key)) queue.Enqueue((key, now + 45000));
    }

    public void Poll(long now, Func<ChunkAddress, bool> loaded, ChunkQueue ready)
    {
        int checks = Math.Min(32, queue.Count);
        while (checks-- > 0)
        {
            var item = queue.Dequeue();
            if ((loaded(item.Key) && ready.Add(item.Key)) || now >= item.Until)
                pending.Remove(item.Key);
            else queue.Enqueue(item);
        }
    }
}

internal sealed class CaptureRetries(int capacity)
{
    private const int Limit = 5;
    private readonly PriorityQueue<ChunkAddress, long> queue = new();
    private readonly Dictionary<ChunkAddress, int> failures = [];
    public int Exhausted { get; private set; }

    public bool Blocked(ChunkAddress key) => failures.ContainsKey(key);

    public void Failed(ChunkAddress key, long now)
    {
        int count = failures.GetValueOrDefault(key) + 1;
        if (count > Limit) return;
        if (count == Limit || queue.Count >= capacity)
        {
            failures[key] = Limit;
            Exhausted++;
            return;
        }
        failures[key] = count;
        queue.Enqueue(key, now + (3000L << (count - 1)));
    }

    public void Reset(ChunkAddress key) => failures.Remove(key);

    public void ForgetUnloaded(Func<ChunkAddress, bool> unloaded)
    {
        foreach (var (key, count) in failures)
            if (count == Limit && unloaded(key)) failures.Remove(key);
    }

    public bool Take(long now, out ChunkAddress key)
    {
        if (queue.TryPeek(out key, out long due) && due <= now)
        {
            queue.Dequeue();
            return true;
        }
        key = default;
        return false;
    }
}

internal sealed class ChunkQueue(int capacity)
{
    private readonly Queue<ChunkAddress> queue = new(capacity);
    private readonly HashSet<ChunkAddress> pending = new(capacity);
    public bool Empty => queue.Count == 0;

    public bool Add(ChunkAddress address)
    {
        if (pending.Contains(address)) return true;
        if (queue.Count >= capacity) return false;
        pending.Add(address);
        queue.Enqueue(address);
        return true;
    }

    public bool Take(out ChunkAddress address) => queue.TryDequeue(out address) && pending.Remove(address);
}
