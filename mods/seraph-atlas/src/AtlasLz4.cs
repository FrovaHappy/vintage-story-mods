using K4os.Compression.LZ4;

namespace SeraphAtlas;

internal static class AtlasLz4
{
    public static byte[] Encode(byte[] raw)
    {
        Span<byte> buffer = stackalloc byte[LZ4Codec.MaximumOutputSize(raw.Length)];
        int length = LZ4Codec.Encode(raw, buffer, LZ4Level.L00_FAST);
        if (length <= 0) throw new InvalidDataException("Failed to compress Atlas block.");
        return buffer[..length].ToArray();
    }

    public static byte[] Decode(byte[] block)
    {
        // Never allocate based on a size supplied by the database.
        Span<byte> buffer = stackalloc byte[1 + ChunkAddress.Area * 5];
        int length = LZ4Codec.Decode(block, buffer);
        if (length is not (4097 or 5121)) throw new InvalidDataException("Invalid Atlas LZ4 block.");
        return buffer[..length].ToArray();
    }
}
