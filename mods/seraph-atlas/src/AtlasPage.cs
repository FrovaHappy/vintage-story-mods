namespace SeraphAtlas;

internal sealed class AtlasPage
{
    public const int MissingColor = unchecked((int)0xff292725);
    private readonly Coverage[] coverage;
    private readonly ulong[] sections;
    private readonly int scale;
    public int Size { get; }
    public int[] Pixels { get; }
    public int BufferBytes => Pixels.Length * sizeof(int) + coverage.Length + sections.Length * sizeof(ulong);

    public AtlasPage(int size, int scale = 1)
    {
        if (size is not (256 or 512 or 1024)) throw new ArgumentOutOfRangeException(nameof(size));
        Size = size;
        if (scale is not (1 or 2 or 4) || size * scale > 1024) throw new ArgumentOutOfRangeException(nameof(scale));
        this.scale = scale;
        Pixels = new int[size * size];
        coverage = new Coverage[Pixels.Length * scale * scale / ChunkAddress.Area];
        sections = new ulong[coverage.Length / 64];
    }

    private int Index(int x, int z) => (z * scale >> 5) * (Size * scale >> 5) + (x * scale >> 5);
    public Coverage At(int x, int z) => coverage[Index(x, z)];

    private int Section(int x, int z)
    {
        int side = Size * scale / 256;
        return ((z >> 3) & (side - 1)) * side + ((x >> 3) & (side - 1));
    }

    public ulong Covered(int x, int z) => sections[Section(x, z)];

    public void Apply(ChunkAddress address, ChunkImage image, Tint tint = default)
    {
        if (!image.Usable) return;
        var (x, z) = address.Offset(Size * scale);
        x /= scale;
        z /= scale;
        coverage[Index(x, z)] = image.Coverage;
        sections[Section(address.X, address.Z)] |= 1UL << ((address.Z & 7) * 8 + (address.X & 7));
        if (scale > 1)
        {
            for (int row = 0; row < 32; row += scale)
            for (int col = 0; col < 32; col += scale)
            {
                int r = 0, g = 0, b = 0, a = 0;
                for (int dz = 0; dz < scale; dz++)
                for (int dx = 0; dx < scale; dx++)
                {
                    int i = (row + dz) * 32 + col + dx;
                    int pixel = image.Pixels.Span[i];
                    if (image.Incomplete && pixel == 0) pixel = MissingColor;
                    else if (tint.Sepia || !image.Deposits.IsEmpty && image.Deposits.Span[i] != Deposit.None)
                        pixel = tint.Apply(pixel, image.Deposits.IsEmpty ? Deposit.None : image.Deposits.Span[i]);
                    r += pixel & 255;
                    g += pixel >> 8 & 255;
                    b += pixel >> 16 & 255;
                    a += pixel >>> 24;
                }
                int n = scale * scale;
                Pixels[(z + row / scale) * Size + x + col / scale] =
                    r / n | g / n << 8 | b / n << 16 | a / n << 24;
            }
            return;
        }
        for (int row = 0; row < ChunkAddress.Side; row++)
        {
            int start = row * ChunkAddress.Side;
            var output = Pixels.AsSpan((z + row) * Size + x, ChunkAddress.Side);
            image.Pixels.Span.Slice(start, ChunkAddress.Side).CopyTo(output);
            if (!tint.Sepia && (image.Deposits.IsEmpty || !image.Incomplete && tint.Opacity == 0)) continue;
            for (int i = 0; i < output.Length; i++)
                output[i] = image.Incomplete && output[i] == 0 ? MissingColor :
                    tint.Apply(output[i], image.Deposits.IsEmpty ? Deposit.None : image.Deposits.Span[start + i]);
        }
    }
}
