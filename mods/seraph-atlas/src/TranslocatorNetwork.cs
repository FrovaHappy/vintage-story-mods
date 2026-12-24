namespace SeraphAtlas;

internal readonly record struct Gate(int X, int Y, int Z);

// Store only visited positions. A destination from the server is not a discovery.
internal sealed class TranslocatorNetwork
{
    private const int Limit = 16384;
    private readonly Dictionary<Gate, Gate?> sites = [];
    public Dictionary<Gate, Gate?>.KeyCollection Sites => sites.Keys;
    public Gate? Destination(Gate site) => sites.GetValueOrDefault(site);

    public bool Observe(Gate site, Gate? target)
    {
        if (target == site || target is { } other && !sites.ContainsKey(other)) target = null;
        if (sites.TryGetValue(site, out var old))
        {
            if (target == old) return false;
            if (old is { } previous) sites[previous] = null;
        }
        else if (sites.Count >= Limit) return false;
        sites[site] = target;
        if (target is { } end)
        {
            if (Destination(end) is { } replaced) sites[replaced] = null;
            sites[end] = site;
        }
        return true;
    }

    public static TranslocatorNetwork Load(string path)
    {
        var result = new TranslocatorNetwork();
        if (!File.Exists(path)) return result;
        using var input = new BinaryReader(File.OpenRead(path));
        if (!input.ReadBytes(4).AsSpan().SequenceEqual("STL1"u8)) throw new InvalidDataException();
        int count = input.ReadInt32();
        if (count is < 0 or > Limit) throw new InvalidDataException();
        Gate Read() => new(input.ReadInt32(), input.ReadInt32(), input.ReadInt32());
        for (int i = 0; i < count; i++)
            if (!result.sites.TryAdd(Read(), input.ReadBoolean() ? Read() : null))
                throw new InvalidDataException();
        if (input.BaseStream.Position != input.BaseStream.Length) throw new InvalidDataException();
        foreach (var (site, target) in result.sites)
            if (target is { } end && (site == end || result.Destination(end) != site))
                throw new InvalidDataException();
        return result;
    }

    public void Save(string path)
    {
        string draft = path + "." + Guid.NewGuid().ToString("N");
        try
        {
            using (var output = new BinaryWriter(File.Open(draft, FileMode.CreateNew)))
            {
                void Write(Gate gate)
                {
                    output.Write(gate.X);
                    output.Write(gate.Y);
                    output.Write(gate.Z);
                }
                output.Write("STL1"u8);
                output.Write(sites.Count);
                foreach (var (site, target) in sites)
                {
                    Write(site);
                    output.Write(target.HasValue);
                    if (target is { } end) Write(end);
                }
            }
            File.Move(draft, path, true);
        }
        finally { File.Delete(draft); }
    }
}
