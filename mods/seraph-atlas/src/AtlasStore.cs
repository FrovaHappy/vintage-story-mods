using System.Buffers.Binary;
using System.Runtime.InteropServices;
using System.Security.Cryptography;
using Microsoft.Data.Sqlite;

namespace SeraphAtlas;

internal readonly record struct ChunkWrite(ChunkAddress Address, long Revision, ChunkImage Image);
internal enum AtlasFormat { Bitmap = 1, Png = 2, Lz4 = 3 }

// One owner on the map worker. Revision numbers order snapshots within this session.
internal sealed class AtlasStore : IDisposable
{
    private readonly SqliteConnection db;
    private readonly Dictionary<ChunkAddress, long> accepted = [];
    private readonly byte[] identity;

    private readonly AtlasFormat format;

    internal AtlasFormat Format => format;

    public AtlasStore(string root, AtlasIdentity id, AtlasFormat? format = null)
        : this(Path.Combine(root, id.Key + ".db"), Convert.FromHexString(id.Key), format) { }

    internal AtlasStore(string file, byte[] owner, AtlasFormat? requested)
        : this(CreateConnection(file), owner, requested) { }

    private static SqliteConnection CreateConnection(string file)
    {
        Directory.CreateDirectory(Path.GetDirectoryName(Path.GetFullPath(file))!);
        return new SqliteConnection(new SqliteConnectionStringBuilder
        {
            DataSource = file, Pooling = false
        }.ToString());
    }

    internal AtlasStore(SqliteConnection connection, byte[] owner, AtlasFormat? requested)
    {
        identity = owner.ToArray();
        db = connection;
        try
        {
            db.Open();
            using var transaction = db.BeginTransaction();
            using var schema = db.CreateCommand();
            schema.Transaction = transaction;
            schema.CommandText = "SELECT count(*) FROM sqlite_schema";
            if ((long)schema.ExecuteScalar()! == 0)
            {
                schema.CommandText = """
                    CREATE TABLE atlas(version INTEGER PRIMARY KEY, owner BLOB NOT NULL);
                    CREATE TABLE chunks(
                        x INTEGER NOT NULL, z INTEGER NOT NULL, payload BLOB NOT NULL, digest BLOB NOT NULL,
                        PRIMARY KEY(x,z)) WITHOUT ROWID;
                    INSERT INTO atlas VALUES($version,$owner);
                    """;
                schema.Parameters.AddWithValue("$owner", identity);
                schema.Parameters.AddWithValue("$version", (int)(requested ?? AtlasFormat.Lz4));
                schema.ExecuteNonQuery();
                schema.Parameters.Clear();
            }
            schema.CommandText = "SELECT count(*) FROM sqlite_schema WHERE type='table' AND name IN ('atlas','chunks')";
            if ((long)schema.ExecuteScalar()! != 2) throw new InvalidDataException("Unexpected Atlas schema.");
            schema.CommandText = "SELECT version FROM atlas WHERE owner=$owner AND (SELECT count(*) FROM atlas)=1";
            schema.Parameters.AddWithValue("$owner", identity);
            if (schema.ExecuteScalar() is not long version || version is not (1 or 2 or 3) ||
                (requested.HasValue && version != (long)requested.Value))
                throw new InvalidDataException("Atlas identity or format mismatch.");
            format = (AtlasFormat)version;
            transaction.Commit();
        }
        catch
        {
            db.Dispose();
            throw;
        }
    }

    public ulong ReadSection(int x, int z, ulong missing, Action<ChunkAddress, ChunkImage> publish,
        Action<ChunkAddress> damaged)
    {
        using var command = Command(new(x,z), """
            SELECT x,z,substr(payload,1,6001),substr(digest,1,33) FROM chunks
            WHERE x IN ($x,$x+1,$x+2,$x+3,$x+4,$x+5,$x+6,$x+7) AND z BETWEEN $z AND $z+7
            """);
        using var rows = command.ExecuteReader();
        while (rows.Read())
        {
            var address = new ChunkAddress(rows.GetInt32(0), rows.GetInt32(1));
            ulong bit = 1UL << ((address.Z-z)*8 + address.X-x);
            if ((missing & bit) == 0) continue;
            missing &= ~bit;
            try { publish(address, Decode(address, rows[2], rows[3])); }
            catch (InvalidDataException) { damaged(address); }
        }
        return missing;
    }

    public IEnumerable<(ChunkAddress Address, bool Empty, ChunkImage? Image)> Inspect(ChunkAddress? after, int limit)
    {
        using var command = db.CreateCommand();
        command.CommandText = """
            SELECT x,z,substr(payload,1,6001),substr(digest,1,33) FROM chunks
            """ + (after.HasValue ? " WHERE (x,z) > ($x,$z)" : "") + " ORDER BY x,z LIMIT $limit";
        if (after is { } cursor)
        {
            command.Parameters.AddWithValue("$x", cursor.X);
            command.Parameters.AddWithValue("$z", cursor.Z);
        }
        command.Parameters.AddWithValue("$limit", limit);
        using var rows = command.ExecuteReader();
        while (rows.Read())
        {
            var address = new ChunkAddress(rows.GetInt32(0), rows.GetInt32(1));
            var payload = rows[2];
            ChunkImage? image;
            try { image = Decode(address, payload, rows[3]); }
            catch (InvalidDataException) { image = null; }
            yield return (address, payload is DBNull or byte[] { Length: 0 }, image);
        }
    }

    public ChunkImage Resolve(ChunkAddress address, ChunkImage image, ChunkImage? previous = null)
    {
        if (!image.Incomplete) return image;
        try { previous ??= Read(address); }
        catch (InvalidDataException) { return image; }
        return previous == null ? image : image.PreserveKnown(previous);
    }

    public ChunkImage? Read(ChunkAddress address)
    {
        using var command = Command(address, """
            SELECT substr(payload,1,6001),substr(digest,1,33) FROM chunks WHERE x=$x AND z=$z
            """);
        using var row = command.ExecuteReader();
        if (!row.Read()) return null;
        return Decode(address, row[0], row[1]);
    }

    private ChunkImage Decode(ChunkAddress address, object payload, object checksum)
    {
        if (payload is not byte[] bytes || checksum is not byte[] digest ||
            !Digest(address, bytes).AsSpan().SequenceEqual(digest))
            throw new InvalidDataException("Damaged Atlas chunk.");
        if (format == AtlasFormat.Png) bytes = AtlasPng.Decode(bytes);
        else if (format == AtlasFormat.Lz4) bytes = AtlasLz4.Decode(bytes);
        const int end = 1 + ChunkAddress.Area * sizeof(int);
        if (bytes.Length is not (end or end + ChunkAddress.Area))
            throw new InvalidDataException("Invalid Atlas payload length.");
        var pixels = MemoryMarshal.Cast<byte, int>(bytes.AsSpan(1, end - 1));
        if (bytes[0] == (byte)Coverage.Imported && bytes.Length == end) return ChunkImage.Import(pixels);
        if (bytes[0] != (byte)Coverage.Observed || bytes.Length == end)
            throw new InvalidDataException("Invalid Atlas coverage.");
        return ChunkImage.Observe(pixels, MemoryMarshal.Cast<byte, Deposit>(bytes.AsSpan(end)));
    }

    public int Commit(IEnumerable<ChunkWrite> changes)
    {
        var latest = new Dictionary<ChunkAddress, ChunkWrite>();
        foreach (var item in changes)
        {
            if (item.Revision <= accepted.GetValueOrDefault(item.Address)) continue;
            if (!latest.TryGetValue(item.Address, out var old) || old.Revision < item.Revision)
                latest[item.Address] = item;
        }
        if (latest.Count == 0) return 0;

        int written = 0;
        using var transaction = db.BeginTransaction();
        foreach (var (address, item) in latest)
        {
            var pixels = MemoryMarshal.AsBytes(item.Image.Pixels.Span);
            var deposits = MemoryMarshal.AsBytes(item.Image.Deposits.Span);
            var payload = new byte[1 + pixels.Length + deposits.Length];
            payload[0] = (byte)item.Image.Coverage;
            pixels.CopyTo(payload.AsSpan(1));
            deposits.CopyTo(payload.AsSpan(1 + pixels.Length));
            if (format == AtlasFormat.Png) payload = AtlasPng.Encode(payload);
            else if (format == AtlasFormat.Lz4) payload = AtlasLz4.Encode(payload);
            using var command = Command(address, """
                INSERT INTO chunks VALUES($x,$z,$data,$digest)
                ON CONFLICT(x,z) DO UPDATE SET payload=excluded.payload,digest=excluded.digest
                WHERE chunks.digest<>excluded.digest OR chunks.payload<>excluded.payload
                """);
            command.Transaction = transaction;
            command.Parameters.AddWithValue("$data", payload);
            command.Parameters.AddWithValue("$digest", Digest(address, payload));
            written += command.ExecuteNonQuery();
        }
        transaction.Commit();
        foreach (var (address, item) in latest) accepted[address] = item.Revision;
        return written;
    }

    private SqliteCommand Command(ChunkAddress address, string sql)
    {
        var command = db.CreateCommand();
        command.CommandText = sql;
        command.Parameters.AddWithValue("$x", address.X);
        command.Parameters.AddWithValue("$z", address.Z);
        return command;
    }

    private byte[] Digest(ChunkAddress address, byte[] payload)
    {
        using var hash = IncrementalHash.CreateHash(HashAlgorithmName.SHA256);
        Span<byte> key = stackalloc byte[8];
        BinaryPrimitives.WriteInt32LittleEndian(key, address.X);
        BinaryPrimitives.WriteInt32LittleEndian(key[4..], address.Z);
        hash.AppendData(identity);
        hash.AppendData(key);
        hash.AppendData(payload);
        return hash.GetHashAndReset();
    }

    public void Dispose() => db.Dispose();
}
