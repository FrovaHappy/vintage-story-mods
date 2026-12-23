using System.IO.Compression;
using System.Security.Cryptography;

namespace SeraphAtlas;

// Operates on closed snapshots only. Neither operation replaces an existing file.
internal static class AtlasBackup
{
    private const int Header = 4 + 32 + 32 + 8 + 8 + 1;
    private const long MaxLength = 64L << 30;

    public static string Create(string source, string directory, AtlasIdentity id)
    {
        Directory.CreateDirectory(directory);
        string destination = Path.Combine(directory, id.Key + ".backup");
        string temporary = destination + "." + Guid.NewGuid().ToString("N");
        string check = temporary + ".verify";
        try
        {
            using var input = new FileStream(source, FileMode.Open, FileAccess.Read, FileShare.None);
            if (input.Length is <= 0 or > MaxLength ||
                File.Exists(source + "-wal") || File.Exists(source + "-journal"))
                throw new InvalidDataException("Expected a closed map snapshot.");
            byte[] digest = SHA256.HashData(input);
            input.Position = 0;
            using (var output = File.Open(temporary, FileMode.CreateNew))
            {
                output.Position = Header;
                using (var zip = new GZipStream(output, CompressionLevel.Fastest, true))
                    input.CopyTo(zip);
                bool compressed = output.Length - Header < input.Length;
                if (!compressed)
                {
                    output.SetLength(Header);
                    output.Position = Header;
                    input.Position = 0;
                    input.CopyTo(output);
                }
                output.Position = 0;
                using var writer = new BinaryWriter(output);
                writer.Write("SAT1"u8);
                writer.Write(Convert.FromHexString(id.Key));
                writer.Write(digest);
                writer.Write(input.Length);
                writer.Write(output.Length - Header);
                writer.Write(compressed);
                output.Flush(true);
            }
            Restore(temporary, check, id);
            File.Move(temporary, destination);
            return destination;
        }
        finally
        {
            File.Delete(check);
            File.Delete(temporary);
        }
    }

    public static void Restore(string backup, string destination, AtlasIdentity id)
    {
        using var file = File.OpenRead(backup);
        using var reader = new BinaryReader(file);
        if (file.Length < Header || !reader.ReadBytes(4).AsSpan().SequenceEqual("SAT1"u8) ||
            !reader.ReadBytes(32).AsSpan().SequenceEqual(Convert.FromHexString(id.Key)))
            throw new InvalidDataException("Unexpected backup format or owner.");
        byte[] digest = reader.ReadBytes(32);
        long length = reader.ReadInt64();
        if (length is <= 0 or > MaxLength || reader.ReadInt64() != file.Length - Header)
            throw new InvalidDataException("Unexpected backup length.");
        using var zip = reader.ReadBoolean() ? new GZipStream(file, CompressionMode.Decompress) : null;
        Stream input = (Stream?)zip ?? file;
        string temporary = destination + "." + Guid.NewGuid().ToString("N");
        try
        {
            using (var output = File.Open(temporary, FileMode.CreateNew))
            {
                byte[] buffer = new byte[81920];
                int read;
                while ((read = input.Read(buffer)) != 0)
                {
                    if (output.Length + read > length) throw new InvalidDataException("Oversized map.");
                    output.Write(buffer, 0, read);
                }
                output.Flush(true);
                output.Position = 0;
                if (output.Length != length || !digest.AsSpan().SequenceEqual(SHA256.HashData(output)))
                    throw new InvalidDataException("Backup verification failed.");
            }
            File.Move(temporary, destination);
        }
        finally
        {
            File.Delete(temporary);
        }
    }
}
