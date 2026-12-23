using System.Buffers.Binary;
using System.IO.Compression;

namespace SeraphAtlas;

// Fixed private PNG profile: RGBA8, no interlacing, filter 0. Eight extra rows
// carry the 1024 material bytes for observed terrain. Imported terrain has none.
internal static class AtlasPng
{
    private static ReadOnlySpan<byte> Signature => [137, 80, 78, 71, 13, 10, 26, 10];
    private static readonly uint[] Table = Enumerable.Range(0, 256).Select(i =>
    {
        uint c = (uint)i;
        for (int bit = 0; bit < 8; bit++) c = (c >> 1) ^ ((c & 1) == 0 ? 0u : 0xedb88320u);
        return c;
    }).ToArray();

    private static uint Crc(ReadOnlySpan<byte> bytes)
    {
        uint c = uint.MaxValue;
        foreach (byte b in bytes) c = Table[(c ^ b) & 255] ^ (c >> 8);
        return ~c;
    }

    private static void Write(Span<byte> dest, ReadOnlySpan<byte> type, ReadOnlySpan<byte> data)
    {
        BinaryPrimitives.WriteInt32BigEndian(dest, data.Length);
        type.CopyTo(dest[4..]);
        data.CopyTo(dest[8..]);
        BinaryPrimitives.WriteUInt32BigEndian(dest[(8 + data.Length)..], Crc(dest.Slice(4, data.Length + 4)));
    }

    private static ReadOnlySpan<byte> Read(ReadOnlySpan<byte> src, ReadOnlySpan<byte> type, int length)
    {
        if (BinaryPrimitives.ReadInt32BigEndian(src) != length || !src[4..8].SequenceEqual(type) ||
            BinaryPrimitives.ReadUInt32BigEndian(src[(8 + length)..]) != Crc(src.Slice(4, length + 4)))
            throw new InvalidDataException("Invalid Atlas PNG chunk.");
        return src.Slice(8, length);
    }

    public static byte[] Encode(byte[] raw)
    {
        int height = raw.Length == 4097 ? 32 : 40;
        Span<byte> rows = stackalloc byte[129 * height];
        for (int y = 0; y < height; y++)
        {
            rows[y * 129] = 0;
            raw.AsSpan(1 + 128 * y, 128).CopyTo(rows[(129 * y + 1)..]);
        }
        using var stream = new MemoryStream();
        using (var z = new ZLibStream(stream, CompressionLevel.Fastest, true)) z.Write(rows);
        var result = new byte[57 + stream.Length];
        Signature.CopyTo(result);
        Write(result.AsSpan(8), "IHDR"u8, [0,0,0,32,0,0,0,(byte)height,8,6,0,0,0]);
        Write(result.AsSpan(33), "IDAT"u8, stream.GetBuffer().AsSpan(0, (int)stream.Length));
        Write(result.AsSpan(^12), "IEND"u8, []);
        return result;
    }

    public static byte[] Decode(byte[] png)
    {
        if (png.Length is < 58 or > 6000 || !png.AsSpan(0, 8).SequenceEqual(Signature))
            throw new InvalidDataException("Invalid Atlas PNG.");
        var header = Read(png.AsSpan(8), "IHDR"u8, 13);
        int height = BinaryPrimitives.ReadInt32BigEndian(header[4..]);
        if (height is not (32 or 40) || BinaryPrimitives.ReadInt32BigEndian(header) != 32 ||
            !header[8..].SequenceEqual((ReadOnlySpan<byte>)[8,6,0,0,0]))
            throw new InvalidDataException("Unsupported Atlas PNG profile.");
        Read(png.AsSpan(33), "IDAT"u8, png.Length - 57);
        Read(png.AsSpan(^12), "IEND"u8, 0);
        using var stream = new MemoryStream(png, 41, png.Length - 57, false);
        using var z = new ZLibStream(stream, CompressionMode.Decompress);
        Span<byte> rows = stackalloc byte[129 * height];
        try { z.ReadExactly(rows); }
        catch (EndOfStreamException e) { throw new InvalidDataException("Short Atlas PNG.", e); }
        if (z.ReadByte() != -1) throw new InvalidDataException("Oversized Atlas PNG.");
        var raw = new byte[1 + height * 128];
        raw[0] = (byte)(height == 32 ? Coverage.Imported : Coverage.Observed);
        for (int y = 0; y < height; y++)
        {
            if (rows[y * 129] != 0) throw new InvalidDataException("Unexpected PNG filter.");
            rows.Slice(129 * y + 1, 128).CopyTo(raw.AsSpan(1 + y * 128));
        }
        return raw;
    }
}
