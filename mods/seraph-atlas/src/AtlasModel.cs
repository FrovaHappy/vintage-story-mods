using System.Security.Cryptography;
using System.Text;

namespace SeraphAtlas;

internal sealed class AtlasIdentity
{
    public string Key { get; }

    public AtlasIdentity(string server, string world, string profile)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(server);
        ArgumentException.ThrowIfNullOrWhiteSpace(world);
        ArgumentException.ThrowIfNullOrWhiteSpace(profile);
        using var buffer = new MemoryStream();
        using var writer = new BinaryWriter(buffer, new UTF8Encoding(false, true));
        writer.Write(server);
        writer.Write(world);
        writer.Write(profile);
        Key = Convert.ToHexString(SHA256.HashData(buffer.ToArray()));
    }
}

internal readonly record struct AtlasStartup(bool Allowed, bool Identified, bool Consented,
    bool VanillaOwnsLayer, bool StorageVerified)
{
    public bool CanReplace => Allowed && Identified && Consented && VanillaOwnsLayer && StorageVerified;
}

internal readonly record struct ChunkAddress(int X, int Z)
{
    public const int Side = 32;
    public const int Area = Side * Side;
    public const int MaxMissing = Area / 10; // At least 90% observed, rounded up.
    public static ChunkAddress At(int x, int z) => new(x >> 5, z >> 5);

    public (int X, int Z) Page(int size)
    {
        int shift = size switch
        {
            256 => 3, 512 => 4, 1024 => 5,
            _ => throw new ArgumentOutOfRangeException(nameof(size))
        };
        return (X >> shift, Z >> shift);
    }

    public (int X, int Z) Offset(int size) => (X * Side & (size - 1), Z * Side & (size - 1));
}

internal enum Coverage : byte { Unknown, Imported, Observed }
internal enum Deposit : byte { None, Clay, Peat }

internal sealed class ChunkImage
{
    public Coverage Coverage { get; }
    public ReadOnlyMemory<int> Pixels { get; }
    public ReadOnlyMemory<Deposit> Deposits { get; }
    // Draw always emits opaque colors for observed columns. Zero means unresolved.
    public int Missing { get; }
    public bool Incomplete => Missing != 0;
    public bool Usable => Missing <= ChunkAddress.MaxMissing;

    public ChunkImage PreserveKnown(ChunkImage previous)
    {
        if (!Incomplete) return this;
        if (previous.Coverage == Coverage.Imported) return previous;
        Span<int> pixels = stackalloc int[ChunkAddress.Area];
        Span<Deposit> deposits = stackalloc Deposit[ChunkAddress.Area];
        for (int i = 0; i < pixels.Length; i++)
        {
            var source = Pixels.Span[i] == 0 ? previous : this;
            pixels[i] = source.Pixels.Span[i];
            deposits[i] = source.Deposits.Span[i];
        }
        if (pixels.SequenceEqual(previous.Pixels.Span) && deposits.SequenceEqual(previous.Deposits.Span))
            return previous;
        return Observe(pixels, deposits);
    }

    private ChunkImage(ReadOnlySpan<int> pixels, Coverage coverage, ReadOnlySpan<Deposit> deposits)
    {
        if (pixels.Length != ChunkAddress.Area || deposits.Length != (coverage == Coverage.Observed ? pixels.Length : 0))
            throw new ArgumentException("Invalid chunk dimensions.");
        Coverage = coverage;
        if (coverage == Coverage.Observed) Missing = pixels.Count(0);
        Pixels = pixels.ToArray();
        Deposits = deposits.ToArray();
    }

    public static ChunkImage Import(ReadOnlySpan<int> pixels) => new(pixels, Coverage.Imported, []);
    public static ChunkImage Observe(ReadOnlySpan<int> pixels, ReadOnlySpan<Deposit> deposits) =>
        new(pixels, Coverage.Observed, deposits);
}
